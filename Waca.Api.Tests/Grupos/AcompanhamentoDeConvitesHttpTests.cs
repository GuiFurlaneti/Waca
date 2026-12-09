using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Waca.Api.Rats;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Grupos;

/// <summary>Situação dos convites de Rateio e destino de quem abre o link de um grupo em que já está.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class AcompanhamentoDeConvitesHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Quem_administra_ve_todos_os_convites_e_os_demais_so_os_que_enviaram()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var pedro = api.CriarCliente();
        using var bia = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await pedro.EntrarAsync("pedro@exemplo.com");
        await bia.EntrarAsync("bia@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        var id = await IdAsync(await ana.PostJsonAsync("/api/rats", new { nome = "Casa" }));

        await ana.PostJsonAsync($"/api/rats/{id}/convites", new { email = "pedro@exemplo.com" });
        await ana.PostJsonAsync($"/api/rats/{id}/convites", new { email = "bia@exemplo.com" });
        await ResponderAsync(pedro, "aceitar");
        await ResponderAsync(bia, "recusar");
        await pedro.PostJsonAsync($"/api/rats/{id}/convites", new { email = "davi@exemplo.com" });

        var daAna = await ConvitesAsync(ana, id);
        Assert.Equal(["aceito", "pendente", "recusado"], daAna.Select(c => c.Estado).Order());
        Assert.Equal("pendente", Assert.Single(await ConvitesAsync(pedro, id)).Estado);
        // Quem não é membro não descobre nem que o grupo existe.
        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/api/rats/{id}/convites")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/rats/{id}/convites")).StatusCode);
    }

    [Fact]
    public async Task Link_informa_se_quem_ja_participa_administra()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var bia = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await bia.EntrarAsync("bia@exemplo.com");
        var id = await IdAsync(await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" }));
        Assert.True((await ana.PostJsonAsync($"/api/vaquinhas/{id}/minha-cota", new { cota = "50.00" })).IsSuccessStatusCode);
        var link = (await (await ana.PostJsonAsync($"/api/grupos/waquinha/{id}/link", new { cota = "50.00" })).Content.ReadFromJsonAsync<JsonElement>(Ct))
            .GetProperty("link").GetProperty("token").GetString()!;

        Assert.Equal((false, false), await VerAsync(bia, link));
        Assert.Equal(HttpStatusCode.OK, (await bia.PostJsonAsync($"/api/links/{link}/aceitar", new { })).StatusCode);

        Assert.Equal((true, false), await VerAsync(bia, link));
        Assert.Equal((true, true), await VerAsync(ana, link));
    }

    private static async Task<(bool JaParticipo, bool Administro)> VerAsync(ClienteWaca cliente, string link)
    {
        var visto = await (await cliente.GetAsync($"/api/links/{link}")).Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (visto.GetProperty("jaParticipo").GetBoolean(), visto.GetProperty("administro").GetBoolean());
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage resposta) =>
        (await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

    private static async Task ResponderAsync(ClienteWaca cliente, string resposta)
    {
        var meus = (await (await cliente.GetAsync("/api/rats/convites")).Content.ReadFromJsonAsync<RespostaDosConvitesDeRats>(Ct))!;
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PostJsonAsync($"/api/rats/convites/{Assert.Single(meus.Itens).Id}/{resposta}", new { })).StatusCode);
    }

    private static async Task<IReadOnlyList<RespostaDeConviteAcompanhado>> ConvitesAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/rats/{id}/convites")).Content.ReadFromJsonAsync<RespostaDosConvitesAcompanhados>(Ct))!.Itens;
}
