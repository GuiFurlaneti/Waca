using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Pagamentos;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Waquinhas;

[Collection(ColecaoPostgresDaApi.Nome)]
public class SituacaoDaCotaHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<T> LerAsync<T>(ClienteWaca cliente, string rota)
    {
        var resposta = await cliente.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static async Task<(bool Organizador, string? Cota, string? Pago, string? Restante)[]> CotasAsync(ClienteWaca cliente, Guid id) =>
        [.. (await LerAsync<RespostaDosMembros>(cliente, $"/api/waquinhas/{id}/membros")).Itens
            .Select(m => (m.Organizador, m.Cota?.Cota, m.Cota?.Pago, m.Cota?.Restante))];

    [Fact]
    public async Task Organizador_ve_a_cota_de_todos_participante_so_a_propria_e_ela_acompanha_os_pagamentos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem", minhaCota = "100.00", categoria = "viagem" }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var rota = $"/api/waquinhas/{id}/pagamentos";
        async Task PagarAsync(string valor) => Assert.Equal(
            HttpStatusCode.Created,
            (await ana.PostJsonAsync(rota, new { participacaoId = (Guid?)null, valor, titulo = "Parte", data = "2024-01-10" })).StatusCode);

        // Antes do convite só existe o organizador, então o pagamento é dele.
        await PagarAsync("40.00");
        Assert.Equal([(true, "100.00", "40.00", "60.00")], await CotasAsync(ana, id));

        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });

        Assert.Equal([(true, "100.00", "40.00", "60.00"), (false, "80.00", "0.00", "80.00")], await CotasAsync(ana, id));
        // DEC-018: quem participa não recebe os valores dos outros, nem os do organizador.
        Assert.Equal([(true, null, null, null), (false, "80.00", "0.00", "80.00")], await CotasAsync(davi, id));

        var primeiro = Assert.Single((await LerAsync<RespostaDosRegistros>(ana, rota)).Itens);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{primeiro.Id}/editar",
            new { participacaoId = (Guid?)null, valor = "100.00", titulo = "Parte", data = "2024-01-10" })).StatusCode);
        Assert.Equal((true, "100.00", "100.00", "0.00"), (await CotasAsync(ana, id))[0]);

        var vigente = Assert.Single((await LerAsync<RespostaDosRegistros>(ana, rota)).Itens, i => i.ExcluidoEm is null);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/{vigente.Id}/excluir", new { })).StatusCode);
        Assert.Equal((true, "100.00", "0.00", "100.00"), (await CotasAsync(ana, id))[0]);
    }

    [Fact]
    public async Task Organizador_sem_cota_aparece_sem_situacao()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Antiga" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;

        Assert.Equal([(true, null, null, null)], await CotasAsync(ana, id));
    }
}
