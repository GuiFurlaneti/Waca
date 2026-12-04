using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Convites;

[Collection(ColecaoPostgresDaApi.Nome)]
public class ConvidadoHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Davi = "davi@exemplo.com";
    private const string Eva = "eva@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Guid> CriarVaquinhaAsync(ClienteWaca cliente, string nome = "Viagem") =>
        (await (await cliente.PostJsonAsync("/api/vaquinhas", new { nome })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;

    private static async Task<RespostaDeConvite> ConvidarAsync(ClienteWaca organizador, Guid vaquinha, string email, string cota = "120.00", string nome = "Fulano") =>
        (await (await organizador.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome, email, cota })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;

    private static async Task<RespostaDosConvitesRecebidos> RecebidosAsync(ClienteWaca cliente) =>
        (await (await cliente.GetAsync("/api/convites/recebidos")).Content.ReadFromJsonAsync<RespostaDosConvitesRecebidos>(Ct))!;

    private static Task<HttpResponseMessage> AceitarAsync(ClienteWaca cliente, Guid convite) =>
        cliente.PostJsonAsync($"/api/convites/{convite}/aceitar", new { });

    [Fact]
    public async Task Anonimo_recebe_401_em_todas_as_rotas_do_convidado_e_dos_participantes()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();
        await anonimo.ObterCsrfAsync();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/convites/recebidos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AceitarAsync(anonimo, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync($"/api/convites/{id}/recusar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/participacoes/minhas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/vaquinhas/{id}/participantes")).StatusCode);
    }

    [Fact]
    public async Task Fluxo_completo_convidar_entrar_com_o_email_aceitar_e_aparecer_como_participante()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var convite = await ConvidarAsync(ana, vaquinha, Davi, "120.50", "Davi Souza");

        await davi.EntrarAsync(Davi);
        var recebidos = await RecebidosAsync(davi);
        var recebido = Assert.Single(recebidos.Itens);
        Assert.Equal((convite.Id, "Viagem", "120.50"), (recebido.Id, recebido.NomeDaVaquinha, recebido.Cota));

        var aceite = await AceitarAsync(davi, convite.Id);
        Assert.Equal(HttpStatusCode.OK, aceite.StatusCode);
        var participacao = (await aceite.Content.ReadFromJsonAsync<RespostaDeParticipacao>(Ct))!;
        Assert.Equal((vaquinha, "Viagem", "120.50"), (participacao.VaquinhaId, participacao.NomeDaVaquinha, participacao.Cota));

        Assert.Empty((await RecebidosAsync(davi)).Itens);
        var minhas = (await (await davi.GetAsync("/api/participacoes/minhas")).Content.ReadFromJsonAsync<RespostaDasParticipacoes>(Ct))!;
        Assert.Equal(participacao with { AtivadaEm = minhas.Itens[0].AtivadaEm }, Assert.Single(minhas.Itens));

        var participantes = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/participantes")).Content.ReadFromJsonAsync<RespostaDosParticipantes>(Ct))!;
        var p = Assert.Single(participantes.Itens);
        Assert.Equal(("Davi Souza", Davi, "120.50", "120.50"), (p.Nome, p.Email, p.Cota, participantes.TotalCombinado));

        var lista = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).Content.ReadFromJsonAsync<RespostaDaListaDeConvites>(Ct))!;
        Assert.Equal("aceito", Assert.Single(lista.Itens).Estado);
    }

    [Fact]
    public async Task Total_combinado_soma_so_os_aceitos_e_nao_os_pendentes()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var deDavi = await ConvidarAsync(ana, vaquinha, Davi, "100.00");
        await ConvidarAsync(ana, vaquinha, Eva, "900.00");
        await davi.EntrarAsync(Davi);
        await AceitarAsync(davi, deDavi.Id);

        var participantes = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/participantes")).Content.ReadFromJsonAsync<RespostaDosParticipantes>(Ct))!;

        Assert.Equal("100.00", participantes.TotalCombinado);
        Assert.Single(participantes.Itens);
    }

    [Fact]
    public async Task Outro_email_nao_ve_nem_aceita_nem_recusa_o_convite_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var eva = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var convite = await ConvidarAsync(ana, await CriarVaquinhaAsync(ana), Davi);
        await eva.EntrarAsync(Eva);

        Assert.Empty((await RecebidosAsync(eva)).Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await AceitarAsync(eva, convite.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eva.PostJsonAsync($"/api/convites/{convite.Id}/recusar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AceitarAsync(eva, Guid.NewGuid())).StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites WHERE aceito_em IS NOT NULL OR recusado_em IS NOT NULL"));
    }

    [Fact]
    public async Task Convidado_so_ve_os_proprios_dados_e_nao_acessa_a_administracao_da_vaquinha()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var convite = await ConvidarAsync(ana, vaquinha, Davi);
        await ConvidarAsync(ana, vaquinha, Eva, "77.00", "Eva Secreta");
        await davi.EntrarAsync(Davi);
        await AceitarAsync(davi, convite.Id);

        var corpos = new[]
        {
            await (await davi.GetAsync("/api/convites/recebidos")).Content.ReadAsStringAsync(Ct),
            await (await davi.GetAsync("/api/participacoes/minhas")).Content.ReadAsStringAsync(Ct),
        };
        Assert.All(corpos, c =>
        {
            Assert.DoesNotContain(Ana, c, StringComparison.Ordinal);
            Assert.DoesNotContain(Eva, c, StringComparison.Ordinal);
            Assert.DoesNotContain("Eva Secreta", c, StringComparison.Ordinal);
            Assert.DoesNotContain("77.00", c, StringComparison.Ordinal);
        });
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{vaquinha}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{vaquinha}/participantes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).StatusCode);
    }

    [Fact]
    public async Task Recusar_encerra_o_convite_sem_participacao_e_nao_pode_ser_aceito_depois()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var convite = await ConvidarAsync(ana, vaquinha, Davi);
        await davi.EntrarAsync(Davi);

        Assert.Equal(HttpStatusCode.NoContent, (await davi.PostJsonAsync($"/api/convites/{convite.Id}/recusar", new { })).StatusCode);

        var aceite = await AceitarAsync(davi, convite.Id);
        Assert.Equal(HttpStatusCode.Conflict, aceite.StatusCode);
        Assert.Equal("""{"erro":"convite_nao_pendente"}""", await aceite.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
        var lista = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/convites")).Content.ReadFromJsonAsync<RespostaDaListaDeConvites>(Ct))!;
        Assert.Equal("recusado", Assert.Single(lista.Itens).Estado);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = Davi, cota = "10" })).StatusCode);
    }

    [Fact]
    public async Task Convite_revogado_ou_expirado_nao_pode_ser_aceito()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var revogado = await ConvidarAsync(ana, vaquinha, Davi);
        await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{revogado.Id}/revogar", new { });
        var expirado = await ConvidarAsync(ana, vaquinha, Davi);
        await ambiente.Banco.ExecutarAsync($"UPDATE convites SET criado_em = now() - interval '9 days', expira_em = now() - interval '2 days' WHERE id = '{expirado.Id}'");
        await davi.EntrarAsync(Davi);

        var r1 = await AceitarAsync(davi, revogado.Id);
        var r2 = await AceitarAsync(davi, expirado.Id);

        Assert.Equal(HttpStatusCode.Conflict, r1.StatusCode);
        Assert.Equal("""{"erro":"convite_nao_pendente"}""", await r1.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.Conflict, r2.StatusCode);
        Assert.Equal("""{"erro":"convite_expirado"}""", await r2.Content.ReadAsStringAsync(Ct));
        Assert.Empty((await RecebidosAsync(davi)).Itens);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Organizador_nao_aceita_o_convite_da_propria_vaquinha()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var convite = await ConvidarAsync(ana, await CriarVaquinhaAsync(ana), Ana);

        var aceite = await AceitarAsync(ana, convite.Id);

        Assert.Equal(HttpStatusCode.Conflict, aceite.StatusCode);
        Assert.Equal("""{"erro":"organizador_nao_aceita"}""", await aceite.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Convite_aceito_nao_pode_ser_revogado_nem_reaceito_e_o_email_nao_recebe_novo_convite()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = await CriarVaquinhaAsync(ana);
        var convite = await ConvidarAsync(ana, vaquinha, Davi);
        await davi.EntrarAsync(Davi);
        await AceitarAsync(davi, convite.Id);

        var revogar = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites/{convite.Id}/revogar", new { });
        var reaceite = await AceitarAsync(davi, convite.Id);
        var novo = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = Davi, cota = "10" });

        Assert.Equal(HttpStatusCode.Conflict, revogar.StatusCode);
        Assert.Equal("""{"erro":"convite_nao_pendente"}""", await revogar.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.Conflict, reaceite.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, novo.StatusCode);
        Assert.Equal("""{"erro":"participacao_ja_existe"}""", await novo.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Aceitar_sem_csrf_e_recusado_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var convite = await ConvidarAsync(ana, await CriarVaquinhaAsync(ana), Davi);
        await davi.EntrarAsync(Davi);

        var resposta = await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { }, comCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Aceites_simultaneos_ativam_uma_unica_participacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var convite = await ConvidarAsync(ana, await CriarVaquinhaAsync(ana), Davi);
        var sessoes = new List<ClienteWaca>();
        for (var i = 0; i < 4; i++)
        {
            // A emissão de códigos tem intervalo e cota por e-mail; o relógio é controlado.
            ambiente.Relogio.Avancar(TimeSpan.FromMinutes(16));
            var c = api.CriarCliente();
            await c.EntrarAsync(Davi);
            sessoes.Add(c);
        }

        var respostas = await Task.WhenAll(sessoes.Select(c => AceitarAsync(c, convite.Id)));

        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM participacoes"));
        sessoes.ForEach(c => c.Dispose());
    }
}

[Collection(ColecaoPostgresDaApi.Nome)]
public class VisaoDoParticipanteHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Participante_ve_total_e_nomes_do_grupo_mas_nenhum_dado_financeiro_de_terceiros()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var eva = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        foreach (var (cliente, email, nome, cota) in new[] { (davi, "davi@exemplo.com", "Davi", "100.00"), (eva, "eva@exemplo.com", "Eva Reservada", "40.50") })
        {
            var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome, email, cota })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
            await cliente.EntrarAsync(email);
            await cliente.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        }

        var resposta = await davi.GetAsync($"/api/participacoes/{vaquinha}");
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        var visao = System.Text.Json.JsonSerializer.Deserialize<RespostaDaVisaoDoParticipante>(corpo, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(("Viagem", "100.00", "140.50"), (visao.NomeDaVaquinha, visao.MinhaCota, visao.TotalCombinado));
        Assert.Equal(["Davi", "Eva Reservada"], visao.Participantes);
        // Entre aspas: o total combinado ("140.50") contém a cota alheia como parte do texto.
        Assert.DoesNotContain("\"40.50\"", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("eva@exemplo.com", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("ana@exemplo.com", corpo, StringComparison.Ordinal);

        await fora.EntrarAsync("fora@exemplo.com");
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"/api/participacoes/{vaquinha}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ana.GetAsync($"/api/participacoes/{vaquinha}")).StatusCode);
        using var anonimo = api.CriarCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/participacoes/{vaquinha}")).StatusCode);
    }
}
