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
public class AlterarCotaHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Organizador_altera_a_cota_e_o_total_o_participante_e_o_historico_acompanham()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "100.00" })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.EntrarAsync("davi@exemplo.com");
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });
        await davi.PostJsonAsync($"/api/waquinhas/{vaquinha}/pagamentos", new { valor = "60.00", titulo = "Gelo", data = "2024-01-10", categoria = "bebida" });
        var participacao = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/participantes")).Content.ReadFromJsonAsync<RespostaDosParticipantes>(Ct))!.Itens.Single().Id;
        var rota = $"/api/vaquinhas/{vaquinha}/participantes/{participacao}/cota";

        var alterada = await ana.PostJsonAsync(rota, new { cota = "150.50" });
        var igual = await ana.PostJsonAsync(rota, new { cota = "150.50" });
        var abaixo = await ana.PostJsonAsync(rota, new { cota = "59.99" });
        var invalida = await ana.PostJsonAsync(rota, new { cota = "10000.01" });

        Assert.Equal(HttpStatusCode.OK, alterada.StatusCode);
        Assert.Equal(new RespostaDaCota(true, "100.00", "150.50"), await alterada.Content.ReadFromJsonAsync<RespostaDaCota>(Ct));
        Assert.Equal(new RespostaDaCota(false, "150.50", "150.50"), await igual.Content.ReadFromJsonAsync<RespostaDaCota>(Ct));
        Assert.Equal(HttpStatusCode.Conflict, abaixo.StatusCode);
        Assert.Equal("""{"erro":"cota_abaixo_do_comprometido"}""", await abaixo.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        Assert.Equal("""{"erro":"cota_invalida"}""", await invalida.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM alteracoes_cota"));

        var total = (await (await ana.GetAsync($"/api/vaquinhas/{vaquinha}/participantes")).Content.ReadFromJsonAsync<RespostaDosParticipantes>(Ct))!;
        Assert.Equal("150.50", total.TotalCombinado);
        var meus = (await (await davi.GetAsync($"/api/participacoes/{vaquinha}/pagamentos")).Content.ReadFromJsonAsync<RespostaDosMeusPagamentos>(Ct))!;
        Assert.Equal(("150.50", "90.50"), (meus.Cota, meus.Disponivel));
        var historico = (await (await davi.GetAsync($"/api/participacoes/{vaquinha}/historico")).Content.ReadFromJsonAsync<RespostaDoHistorico>(Ct))!;
        var evento = historico.Itens.Single(e => e.Tipo == "cotaAlterada");
        Assert.Equal(("150.50", "100.00"), (evento.Valor, evento.ValorAnterior));

        // Só o organizador da vaquinha altera cota; participante e estranho recebem 404.
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync(rota, new { cota = "1.00" })).StatusCode);
        await fora.EntrarAsync("fora@exemplo.com");
        Assert.Equal(HttpStatusCode.NotFound, (await fora.PostJsonAsync(rota, new { cota = "1.00" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/participantes/{Guid.NewGuid()}/cota", new { cota = "1.00" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(rota, new { cota = "1.00" }, comCsrf: false)).StatusCode);
    }
}
