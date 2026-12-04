using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Pagamentos;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Pagamentos;

[Collection(ColecaoPostgresDaApi.Nome)]
public class PagamentosHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Davi = "davi@exemplo.com";
    private const string Eva = "eva@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Mundo : IDisposable
    {
        public required AmbienteHttp Ambiente { get; init; }

        public required ClienteWaca Ana { get; init; }

        public required ClienteWaca Davi { get; init; }

        public required ClienteWaca Eva { get; init; }

        public required Guid Vaquinha { get; init; }

        public void Dispose()
        {
            Ana.Dispose();
            Davi.Dispose();
            Eva.Dispose();
        }
    }

    /// <summary>Ana organiza "Viagem"; Davi (cota 100) e Eva (cota 50) aceitaram o convite.</summary>
    private async Task<Mundo> PrepararAsync(AmbienteHttp ambiente)
    {
        var api = ambiente.CriarApi();
        var ana = api.CriarCliente();
        var davi = api.CriarCliente();
        var eva = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        foreach (var (cliente, email, nome, cota) in new[] { (davi, Davi, "Davi", "100.00"), (eva, Eva, "Eva", "50.00") })
        {
            var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome, email, cota })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
            await cliente.EntrarAsync(email);
            await cliente.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        }

        return new Mundo { Ambiente = ambiente, Ana = ana, Davi = davi, Eva = eva, Vaquinha = vaquinha };
    }

    private static object Lancamento(string valor, Guid? participacaoId = null, string titulo = "Gelo") =>
        new { participacaoId, valor, titulo, data = "2024-01-10", categoria = "bebida" };

    private static string Rota(Guid vaquinha) => $"/api/waquinhas/{vaquinha}/pagamentos";

    private static async Task<RespostaDosRegistros> VerAsync(ClienteWaca cliente, Guid vaquinha) =>
        (await (await cliente.GetAsync(Rota(vaquinha))).Content.ReadFromJsonAsync<RespostaDosRegistros>(Ct))!;

    private static async Task<Guid> RegistrarAsync(ClienteWaca cliente, Guid vaquinha, string valor, string titulo = "Gelo")
    {
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostJsonAsync(Rota(vaquinha), Lancamento(valor, titulo: titulo))).StatusCode);
        return (await VerAsync(cliente, vaquinha)).Itens.Single(i => i.Titulo == titulo && i.ExcluidoEm is null).Id;
    }

    [Fact]
    public async Task Anonimo_recebe_401_em_todas_as_rotas_de_pagamentos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var anonimo = ambiente.CriarApi().CriarCliente();
        await anonimo.ObterCsrfAsync();
        var (v, p) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Rota(v))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync(Rota(v), Lancamento("1"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync($"{Rota(v)}/{p}/editar", Lancamento("1"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostJsonAsync($"{Rota(v)}/{p}/excluir", new { })).StatusCode);
    }

    [Fact]
    public async Task Registro_conta_na_hora_sem_aprovacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);

        await RegistrarAsync(m.Davi, m.Vaquinha, "60.00");

        var item = Assert.Single((await VerAsync(m.Ana, m.Vaquinha)).Itens);
        Assert.Equal(("60.00", "Gelo", "bebida", "Davi"), (item.Valor, item.Titulo, item.Categoria, item.Participante));
        Assert.Equal(new DateOnly(2024, 1, 10), item.Data);
        Assert.Equal("40.00", Assert.Single((await VerAsync(m.Davi, m.Vaquinha)).PodeRegistrarPara).Disponivel);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM pagamentos WHERE status = 'Confirmado'"));
    }

    [Fact]
    public async Task Corrigir_e_excluir_preservam_o_registro_antigo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);
        var id = await RegistrarAsync(m.Davi, m.Vaquinha, "60.00");

        Assert.Equal(HttpStatusCode.NoContent, (await m.Davi.PostJsonAsync($"{Rota(m.Vaquinha)}/{id}/editar", Lancamento("70.00", titulo: "Carvao"))).StatusCode);
        var novo = (await VerAsync(m.Ana, m.Vaquinha)).Itens.Single(i => i.ExcluidoEm is null);
        Assert.Equal(("70.00", true), (novo.Valor, novo.Corrigido));
        Assert.Equal(HttpStatusCode.NoContent, (await m.Ana.PostJsonAsync($"{Rota(m.Vaquinha)}/{novo.Id}/excluir", new { })).StatusCode);

        Assert.Equal(2, (await VerAsync(m.Ana, m.Vaquinha)).Itens.Count(i => i.ExcluidoEm is not null));
        Assert.Equal(2, await ambiente.Banco.ContarAsync("SELECT count(*) FROM pagamentos WHERE excluido_em IS NOT NULL"));
    }

    [Fact]
    public async Task Valor_acima_do_disponivel_devolve_409_e_nada_e_gravado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);
        await RegistrarAsync(m.Davi, m.Vaquinha, "70.00");

        var acima = await m.Davi.PostJsonAsync(Rota(m.Vaquinha), Lancamento("30.01"));

        Assert.Equal(HttpStatusCode.Conflict, acima.StatusCode);
        Assert.Equal("""{"erro":"valor_excede_disponivel"}""", await acima.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM pagamentos"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("10.001")]
    public async Task Valor_invalido_devolve_400(string valor)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);

        var resposta = await m.Davi.PostJsonAsync(Rota(m.Vaquinha), Lancamento(valor));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("""{"erro":"pagamento_invalido","campo":"valor"}""", await resposta.Content.ReadAsStringAsync(Ct));
        Assert.Equal(0, await ambiente.Banco.ContarAsync("SELECT count(*) FROM pagamentos"));
    }

    [Fact]
    public async Task Privacidade_cada_participante_ve_e_altera_so_os_proprios()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);
        var deDavi = await RegistrarAsync(m.Davi, m.Vaquinha, "25.00");

        Assert.Empty((await VerAsync(m.Eva, m.Vaquinha)).Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await m.Eva.PostJsonAsync($"{Rota(m.Vaquinha)}/{deDavi}/excluir", new { })).StatusCode);
        using var outro = ambiente.CriarApi().CriarCliente();
        await outro.EntrarAsync("outro@exemplo.com");
        Assert.Equal(HttpStatusCode.NotFound, (await outro.GetAsync(Rota(m.Vaquinha))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await m.Davi.PostJsonAsync(Rota(m.Vaquinha), Lancamento("1.00"), comCsrf: false)).StatusCode);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM pagamentos WHERE excluido_em IS NULL"));
    }

    [Fact]
    public async Task Somente_o_criador_registra_quando_a_waquinha_foi_criada_assim()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Fechada", somenteCriadorRegistra = true })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = Davi, cota = "100.00" })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.EntrarAsync(Davi);
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });

        var recusado = await davi.PostJsonAsync(Rota(vaquinha), Lancamento("10.00"));
        Assert.Equal(HttpStatusCode.Forbidden, recusado.StatusCode);
        Assert.Equal("""{"erro":"sem_permissao"}""", await recusado.Content.ReadAsStringAsync(Ct));

        var destino = Assert.Single((await VerAsync(ana, vaquinha)).PodeRegistrarPara);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(Rota(vaquinha), Lancamento("10.00", destino.ParticipacaoId))).StatusCode);
        var item = Assert.Single((await VerAsync(davi, vaquinha)).Itens);
        Assert.False(item.PossoAlterar);
        Assert.Equal(HttpStatusCode.Forbidden, (await davi.PostJsonAsync($"{Rota(vaquinha)}/{item.Id}/excluir", new { })).StatusCode);
    }

    [Fact]
    public async Task Registros_simultaneos_nunca_passam_da_cota()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var m = await PrepararAsync(ambiente);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => m.Eva.PostJsonAsync(Rota(m.Vaquinha), Lancamento("20.00"))));

        // Cota 50: só dois lançamentos de 20 cabem.
        Assert.Equal(2, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(40m, Convert.ToDecimal((await ambiente.Banco.ConsultarAsync("SELECT sum(valor) FROM pagamentos"))[0][0]));
    }
}

[Collection(ColecaoPostgresDaApi.Nome)]
public class HistoricoHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Historico_do_organizador_e_do_participante_mostram_cada_um_o_que_lhes_cabe()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var eva = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "100.00" })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Eva Reservada", email = "eva@exemplo.com", cota = "70.00" });
        await davi.EntrarAsync("davi@exemplo.com");
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        // Com o relógio parado, todos os fatos teriam o mesmo instante e a ordem seria a do nome do tipo.
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        await davi.PostJsonAsync($"/api/waquinhas/{vaquinha}/pagamentos", new { valor = "40.00", titulo = "Gelo", data = "2024-01-10", categoria = "bebida" });

        var doOrganizador = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/historico")).Content.ReadFromJsonAsync<RespostaDoHistorico>(Ct))!;
        var doParticipante = (await (await davi.GetAsync($"/api/participacoes/{vaquinha}/historico")).Content.ReadFromJsonAsync<RespostaDoHistorico>(Ct))!;

        Assert.Equal("pagamentoRegistrado", doOrganizador.Itens[0].Tipo);
        Assert.Contains(doOrganizador.Itens, e => e.Tipo == "conviteEmitido" && e.Participante == "Eva Reservada");
        Assert.Equal(["pagamentoRegistrado", "participacaoAtivada"], doParticipante.Itens.Select(e => e.Tipo));
        var corpo = System.Text.Json.JsonSerializer.Serialize(doParticipante);
        Assert.DoesNotContain("Eva", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("70.00", corpo, StringComparison.Ordinal);

        // Quem não é o organizador ou o participante recebe 404, igual ao de vaquinha inexistente.
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/vaquinhas/{vaquinha}/historico")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ana.GetAsync($"/api/participacoes/{vaquinha}/historico")).StatusCode);
        await eva.EntrarAsync("eva@exemplo.com");
        Assert.Equal(HttpStatusCode.NotFound, (await eva.GetAsync($"/api/participacoes/{vaquinha}/historico")).StatusCode);
        using var anonimo = api.CriarCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/vaquinhas/{vaquinha}/historico")).StatusCode);
    }
}
