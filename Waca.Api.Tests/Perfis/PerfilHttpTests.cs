using System.Net;
using System.Net.Http.Json;
using Waca.Api.Perfis;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Perfis;

[Collection(ColecaoPostgresDaApi.Nome)]
public class PerfilHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // CPF fictício, só para satisfazer os dígitos verificadores.
    private const string Cpf = "52998224725";
    private static readonly string Png = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);

    private static async Task<RespostaDoPerfil> PerfilAsync(ClienteWaca cliente) =>
        (await (await cliente.GetAsync("/api/perfil")).Content.ReadFromJsonAsync<RespostaDoPerfil>(Ct))!;

    [Fact]
    public async Task Anonimo_recebe_401_e_escrita_sem_csrf_e_recusada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var anonimo = api.CriarCliente();
        await anonimo.ObterCsrfAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/perfil")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/perfil/foto")).StatusCode);

        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil", new { nome = "Ana" }, comCsrf: false)).StatusCode);
    }

    [Fact]
    public async Task Tema_e_gravado_por_pessoa_sem_alterar_os_outros_dados()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        Assert.Null((await PerfilAsync(ana)).Tema);

        await ana.PostJsonAsync("/api/perfil", new { nome = "Ana Souza" });
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/perfil/tema", new { tema = "escuro" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil/tema", new { tema = "azul" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil/tema", new { tema = "claro" }, comCsrf: false)).StatusCode);
        // Salvar os dados do perfil não apaga a escolha.
        await ana.PostJsonAsync("/api/perfil", new { telefone = "11912345678" });

        var perfil = await PerfilAsync(ana);
        Assert.Equal(("escuro", "Ana Souza"), (perfil.Tema, perfil.Nome));
        Assert.Null((await PerfilAsync(davi)).Tema);
    }

    [Fact]
    public async Task Primeiro_acesso_e_gravado_por_pessoa_e_so_aceita_os_estados_previstos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        Assert.Null((await PerfilAsync(ana)).PrimeiroAcesso);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/perfil/primeiro-acesso", new { estado = "em_andamento" })).StatusCode);
        Assert.Equal("em_andamento", (await PerfilAsync(ana)).PrimeiroAcesso);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync("/api/perfil/primeiro-acesso", new { estado = "ignorado" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil/primeiro-acesso", new { estado = "outro" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/perfil/primeiro-acesso", new { estado = "concluido" }, comCsrf: false)).StatusCode);
        // Salvar os dados do perfil não apaga o registro.
        await ana.PostJsonAsync("/api/perfil", new { nome = "Ana Souza" });

        Assert.Equal("ignorado", (await PerfilAsync(ana)).PrimeiroAcesso);
        Assert.Null((await PerfilAsync(davi)).PrimeiroAcesso);
    }

    [Fact]
    public async Task Cpf_e_chaves_pix_sao_cifrados_no_banco_e_o_cpf_sai_mascarado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        var resposta = await ana.PostJsonAsync("/api/perfil", new { nome = "Ana Souza", telefone = "11912345678", cpf = Cpf });
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.DoesNotContain(Cpf, corpo, StringComparison.Ordinal);
        Assert.Contains("***.982.247-**", corpo, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/perfil/chaves-pix", new { tipo = "cpf", valor = Cpf })).StatusCode);

        var linha = Assert.Single(await ambiente.Banco.ConsultarAsync("SELECT cpf_cifrado, valor_cifrado FROM perfis JOIN chaves_pix USING (pessoa_id)"));
        Assert.DoesNotContain(Cpf, (string)linha[0]!, StringComparison.Ordinal);
        Assert.DoesNotContain(Cpf, (string)linha[1]!, StringComparison.Ordinal);
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains(Cpf, StringComparison.Ordinal));
        Assert.Equal(Cpf, Assert.Single((await PerfilAsync(ana)).ChavesPix).Valor);
    }

    [Fact]
    public async Task Cada_pessoa_ve_e_remove_somente_o_que_e_seu()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bruno = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await bruno.EntrarAsync("bruno@exemplo.com");
        await ana.PostJsonAsync("/api/perfil", new { nome = "Ana Souza" });
        var chave = (await (await ana.PostJsonAsync("/api/perfil/chaves-pix", new { tipo = "email", valor = "ana@exemplo.com" })).Content.ReadFromJsonAsync<RespostaDeChavePix>(Ct))!;
        await ana.PostJsonAsync("/api/perfil/foto", new { conteudo = Png });

        var doBruno = await PerfilAsync(bruno);
        Assert.Null(doBruno.Nome);
        Assert.Empty(doBruno.ChavesPix);
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.GetAsync("/api/perfil/foto")).StatusCode);
        await bruno.PostJsonAsync($"/api/perfil/chaves-pix/{chave.Id}/remover", new { });

        Assert.Single((await PerfilAsync(ana)).ChavesPix);
        var foto = await ana.GetAsync("/api/perfil/foto");
        Assert.Equal("image/png", foto.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Entradas_invalidas_indicam_o_campo_e_nao_gravam()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        var cpf = await ana.PostJsonAsync("/api/perfil", new { cpf = "11111111111" });
        var foto = await ana.PostJsonAsync("/api/perfil/foto", new { conteudo = Convert.ToBase64String("<svg/>"u8.ToArray()) });

        Assert.Equal("""{"erro":"perfil_invalido","campo":"cpf"}""", await cpf.Content.ReadAsStringAsync(Ct));
        Assert.Equal("""{"erro":"perfil_invalido","campo":"foto"}""", await foto.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM perfis"));
    }
}
