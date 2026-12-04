using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Convites;

[Collection(ColecaoPostgresDaApi.Nome)]
public class ConvitesHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Bruno = "bruno@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Guid> CriarVaquinhaAsync(ClienteWaca cliente, string nome = "Viagem")
    {
        var resposta = await cliente.PostJsonAsync("/api/vaquinhas", new { nome });
        return (await resposta.Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
    }

    private static Task<HttpResponseMessage> ConvidarAsync(ClienteWaca cliente, Guid vaquinha, object corpo) =>
        cliente.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", corpo);

    private static readonly object Davi = new { nome = "Davi", email = "davi@exemplo.com", cota = "120.00" };

    [Fact]
    public async Task Anonimo_recebe_401_em_todas_as_rotas_de_convites()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();
        await anonimo.ObterCsrfAsync();
        var vaquinha = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ConvidarAsync(anonimo, vaquinha, Davi)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{Guid.NewGuid()}/revogar", new { })).StatusCode);
    }

    [Fact]
    public async Task Organizador_emite_lista_e_revoga_o_convite()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);

        var emitido = await ConvidarAsync(ana, vaquinha, Davi);

        Assert.Equal(HttpStatusCode.Created, emitido.StatusCode);
        var convite = (await emitido.Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        Assert.Equal(("Davi", "davi@exemplo.com", "120.00", "pendente"), (convite.Nome, convite.Email, convite.Cota, convite.Estado));
        Assert.Equal(convite.CriadoEm.AddDays(7), convite.ExpiraEm);

        var lista = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).Content.ReadFromJsonAsync<RespostaDaListaDeConvites>(Ct))!;
        Assert.Equal(convite, Assert.Single(lista.Itens));

        var revogado = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{convite.Id}/revogar", new { });
        Assert.Equal(HttpStatusCode.NoContent, revogado.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{convite.Id}/revogar", new { })).StatusCode);

        var depois = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).Content.ReadFromJsonAsync<RespostaDaListaDeConvites>(Ct))!;
        Assert.Equal("revogado", Assert.Single(depois.Itens).Estado);
    }

    [Fact]
    public async Task Convite_nao_entra_em_nenhum_dado_da_vaquinha_e_nao_gera_participacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);

        await ConvidarAsync(ana, vaquinha, Davi);

        var corpo = await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}")).Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("davi", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Outra_pessoa_recebe_404_identico_ao_de_vaquinha_inexistente_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bruno = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await bruno.EntrarAsync(Bruno);
        var daAna = await CriarVaquinhaAsync(ana);
        var convite = (await (await ConvidarAsync(ana, daAna, Davi)).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;

        var alheia = await ConvidarAsync(bruno, daAna, new { nome = "X", email = "x@exemplo.com", cota = "10.00" });
        var inexistente = await ConvidarAsync(bruno, Guid.NewGuid(), new { nome = "X", email = "x@exemplo.com", cota = "10.00" });

        Assert.Equal(HttpStatusCode.NotFound, alheia.StatusCode);
        Assert.Equal(await inexistente.Content.ReadAsStringAsync(Ct), await alheia.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.GetAsync($"/api/vaquinhas/{daAna}/convites")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.PostJsonAsync($"/api/vaquinhas/{daAna}/convites/{convite.Id}/revogar", new { })).StatusCode);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites"));
        Assert.Null((await ambiente.Banco.ConsultarAsync("SELECT revogado_em FROM convites"))[0][0] as DateTimeOffset?);
    }

    [Fact]
    public async Task Convite_sem_csrf_e_recusado_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);

        var resposta = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", Davi, comCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites"));
    }

    [Theory]
    [InlineData("nome", "", "davi@exemplo.com", "10.00")]
    [InlineData("email", "Davi", "invalido", "10.00")]
    [InlineData("cota", "Davi", "davi@exemplo.com", "0")]
    [InlineData("cota", "Davi", "davi@exemplo.com", "10000.01")]
    [InlineData("cota", "Davi", "davi@exemplo.com", "10.001")]
    [InlineData("cota", "Davi", "davi@exemplo.com", "dez")]
    public async Task Dados_invalidos_indicam_o_campo_e_nao_gravam(string campo, string nome, string email, string cota)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);

        var resposta = await ConvidarAsync(ana, vaquinha, new { nome, email, cota });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal($$"""{"erro":"convite_invalido","campo":"{{campo}}"}""", await resposta.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites"));
    }

    [Fact]
    public async Task Cota_como_numero_json_e_recusada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);

        var resposta = await ConvidarAsync(ana, vaquinha, new { nome = "Davi", email = "davi@exemplo.com", cota = 120 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites"));
    }

    [Fact]
    public async Task Segundo_convite_pendente_para_o_mesmo_email_devolve_409_e_depois_de_revogar_e_aceito()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var primeiro = (await (await ConvidarAsync(ana, vaquinha, Davi)).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;

        var repetido = await ConvidarAsync(ana, vaquinha, new { nome = "Davi 2", email = "DAVI@exemplo.com", cota = "50.00" });

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal("""{"erro":"convite_pendente_existente"}""", await repetido.Content.ReadAsStringAsync(Ct));

        await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{primeiro.Id}/revogar", new { });
        Assert.Equal(HttpStatusCode.Created, (await ConvidarAsync(ana, vaquinha, Davi)).StatusCode);
    }

    [Fact]
    public async Task Convite_expirado_nao_pode_ser_revogado_e_libera_o_email()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var convite = (await (await ConvidarAsync(ana, vaquinha, Davi)).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;

        // Os convites expiram sozinhos; o relógio de teste só adianta 8 dias e mantém a sessão válida pelo teto de 7 dias.
        // Por isso a expiração é forçada no banco, deixando a validade no passado.
        await ambiente.Banco.ExecutarAsync($"UPDATE convites SET criado_em = now() - interval '9 days', expira_em = now() - interval '2 days' WHERE id = '{convite.Id}'");

        var revogar = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{convite.Id}/revogar", new { });
        var lista = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).Content.ReadFromJsonAsync<RespostaDaListaDeConvites>(Ct))!;

        Assert.Equal(HttpStatusCode.Conflict, revogar.StatusCode);
        Assert.Equal("""{"erro":"convite_expirado"}""", await revogar.Content.ReadAsStringAsync(Ct));
        Assert.Equal("expirado", Assert.Single(lista.Itens).Estado);
        Assert.Equal(HttpStatusCode.Created, (await ConvidarAsync(ana, vaquinha, Davi)).StatusCode);
    }

    [Fact]
    public async Task Logs_nao_expoem_o_email_nem_o_nome_do_convidado_em_falhas()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        await ambiente.Banco.ExecutarAsync("ALTER TABLE convites RENAME TO convites_x");

        var resposta = await ConvidarAsync(ana, vaquinha, new { nome = "Fulano Sigiloso", email = "sigiloso@exemplo.com", cota = "10.00" });

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal("""{"erro":"falha_interna"}""", await resposta.Content.ReadAsStringAsync(Ct));
        Assert.DoesNotContain(ambiente.Logs.Linhas, l => l.Contains("sigiloso@exemplo.com", StringComparison.Ordinal) || l.Contains("Fulano Sigiloso", StringComparison.Ordinal));
    }
}
