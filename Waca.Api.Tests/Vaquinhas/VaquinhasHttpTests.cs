using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Vaquinhas;

[Collection(ColecaoPostgresDaApi.Nome)]
public class VaquinhasHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Bruno = "bruno@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anonimo_recebe_401_na_listagem_e_na_criacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();
        await anonimo.ObterCsrfAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/vaquinhas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Criacao_sem_token_csrf_e_recusada_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var resposta = await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" }, comCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Criacao_devolve_201_e_grava_com_o_organizador_da_sessao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var pessoa = (await ana.EuAsync())!.PessoaId;

        var resposta = await ana.PostJsonAsync("/api/vaquinhas", new { nome = "  Viagem da turma  " });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = (await resposta.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!;
        Assert.NotEqual(Guid.Empty, corpo.Id);
        Assert.Equal("Viagem Da Turma", corpo.Nome);
        Assert.Equal(TimeSpan.Zero, corpo.CriadaEm.Offset);

        var linha = Assert.Single(await ambiente.Banco.ConsultarAsync("SELECT id, nome, organizador_id FROM vaquinhas"));
        Assert.Equal(corpo.Id, linha[0]);
        Assert.Equal(pessoa, linha[2]);
    }

    [Fact]
    public async Task Corpo_cabecalhos_e_query_nao_substituem_o_organizador_nem_os_campos_do_servidor()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var pessoa = (await ana.EuAsync())!.PessoaId;
        var forjado = Guid.NewGuid();

        var resposta = await ana.PostJsonAsync(
            $"/api/vaquinhas?organizadorId={forjado}&pessoaId={forjado}",
            new { nome = "Presente", organizadorId = forjado, pessoaId = forjado, id = forjado, criadaEm = "2000-01-01T00:00:00Z" });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = (await resposta.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!;
        Assert.NotEqual(forjado, corpo.Id);
        Assert.True(corpo.CriadaEm.Year > 2000);
        var linha = Assert.Single(await ambiente.Banco.ConsultarAsync("SELECT organizador_id FROM vaquinhas"));
        Assert.Equal(pessoa, linha[0]);
    }

    [Fact]
    public async Task Listagem_isola_cada_organizador_e_ordena_da_mais_recente_para_a_mais_antiga()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bruno = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bruno.EntrarAsync(Bruno);

        await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Ana 1" });
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        await bruno.PostJsonAsync("/api/vaquinhas", new { nome = "Bruno 1" });
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Ana 2" });

        var deAna = (await (await ana.GetAsync("/api/vaquinhas")).Content.ReadFromJsonAsync<RespostaDaListaDeVaquinhas>(Ct))!;
        var deBruno = (await (await bruno.GetAsync("/api/vaquinhas")).Content.ReadFromJsonAsync<RespostaDaListaDeVaquinhas>(Ct))!;

        Assert.Equal(["Ana 2", "Ana 1"], deAna.Itens.Select(v => v.Nome));
        Assert.Equal(["Bruno 1"], deBruno.Itens.Select(v => v.Nome));
    }

    [Fact]
    public async Task Listagem_vazia_e_a_resposta_nao_tem_campos_alem_de_id_nome_e_criadaEm()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var vazia = await (await ana.GetAsync("/api/vaquinhas")).Content.ReadAsStringAsync(Ct);
        Assert.Equal("""{"itens":[]}""", vazia);

        await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" });
        using var json = JsonDocument.Parse(await (await ana.GetAsync("/api/vaquinhas")).Content.ReadAsStringAsync(Ct));
        var item = json.RootElement.GetProperty("itens")[0];
        Assert.Equal(["id", "nome", "criadaEm"], item.EnumerateObject().Select(p => p.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Nome_ausente_ou_em_branco_e_recusado_com_400(string? nome)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var resposta = await ana.PostJsonAsync("/api/vaquinhas", new { nome });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("""{"erro":"nome_invalido"}""", await resposta.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Nome_no_limite_e_aceito_e_acima_dele_e_recusado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var noLimite = await ana.PostJsonAsync("/api/vaquinhas", new { nome = new string('a', EndpointsDeVaquinhas.LimiteDoNome) });
        var acima = await ana.PostJsonAsync("/api/vaquinhas", new { nome = new string('a', EndpointsDeVaquinhas.LimiteDoNome + 1) });

        Assert.Equal(HttpStatusCode.Created, noLimite.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, acima.StatusCode);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    private static Task<HttpResponseMessage> CriarComChaveAsync(ClienteWaca cliente, string nome, string? chave)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Post, "/api/vaquinhas") { Content = JsonContent.Create(new { nome }) };
        requisicao.Headers.Add("X-XSRF-TOKEN", cliente.TokenCsrf!);
        if (chave is not null)
        {
            requisicao.Headers.Add(EndpointsDeVaquinhas.CabecalhoDaChave, chave);
        }

        return cliente.EnviarAsync(requisicao);
    }

    [Fact]
    public async Task Repetir_a_chave_devolve_a_mesma_vaquinha_e_grava_uma_so()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var primeira = await CriarComChaveAsync(ana, "Viagem", "pedido-1");
        var repetida = await CriarComChaveAsync(ana, "Viagem", "pedido-1");

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, repetida.StatusCode);
        var corpo1 = await primeira.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct);
        var corpo2 = await repetida.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct);
        Assert.Equal(corpo1, corpo2);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Repetir_a_chave_com_outro_nome_devolve_409_e_nao_altera_a_original()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        await CriarComChaveAsync(ana, "Viagem", "pedido-1");

        var conflito = await CriarComChaveAsync(ana, "Churrasco", "pedido-1");

        Assert.Equal(HttpStatusCode.Conflict, conflito.StatusCode);
        Assert.Equal("""{"erro":"chave_reutilizada"}""", await conflito.Content.ReadAsStringAsync(Ct));
        var linha = Assert.Single(await ambiente.Banco.ConsultarAsync("SELECT nome FROM vaquinhas"));
        Assert.Equal("Viagem", linha[0]);
    }

    [Fact]
    public async Task A_mesma_chave_de_outra_pessoa_nao_devolve_a_vaquinha_dela()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bruno = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bruno.EntrarAsync(Bruno);

        var deAna = await (await CriarComChaveAsync(ana, "Viagem", "pedido-1")).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct);
        var deBruno = await (await CriarComChaveAsync(bruno, "Viagem", "pedido-1")).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct);

        Assert.NotEqual(deAna!.Id, deBruno!.Id);
        Assert.Equal(2, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Theory]
    // Cabeçalho vazio não é testado aqui: o servidor de testes o descarta antes de chegar à API.
    [InlineData("com espaco")]
    [InlineData("acentuação")]
    [InlineData("a/b")]
    public async Task Chave_invalida_e_recusada_com_400_sem_gravar(string chave)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var resposta = await CriarComChaveAsync(ana, "Viagem", chave);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("""{"erro":"chave_invalida"}""", await resposta.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Chave_com_mais_de_64_caracteres_e_recusada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);

        var resposta = await CriarComChaveAsync(ana, "Viagem", new string('k', 65));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Detalhe_devolve_a_propria_vaquinha_e_404_identico_para_a_alheia_e_a_inexistente()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bruno = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bruno.EntrarAsync(Bruno);
        var daAna = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!;

        var propria = await ana.GetAsync($"/api/vaquinhas/{daAna.Id}");
        var alheia = await bruno.GetAsync($"/api/vaquinhas/{daAna.Id}");
        var inexistente = await bruno.GetAsync($"/api/vaquinhas/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, propria.StatusCode);
        Assert.Equal(daAna, await propria.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct));
        Assert.Equal(HttpStatusCode.NotFound, alheia.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(await inexistente.Content.ReadAsStringAsync(Ct), await alheia.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Detalhe_anonimo_recebe_401()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/vaquinhas/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Falha_do_banco_vira_500_generico_sem_detalhes_e_sem_o_nome_nos_logs()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        await ambiente.Banco.ConsultarAsync("ALTER TABLE vaquinhas RENAME TO vaquinhas_x");

        var resposta = await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Nome sigiloso 123" });

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        Assert.Equal("""{"erro":"falha_interna"}""", corpo);
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains("Nome sigiloso 123", StringComparison.Ordinal) || l.Contains(Ana, StringComparison.Ordinal));
    }
}
