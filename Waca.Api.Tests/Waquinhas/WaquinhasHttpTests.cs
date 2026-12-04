using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Api.Waquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Waquinhas;

[Collection(ColecaoPostgresDaApi.Nome)]
public class WaquinhasHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Membros_veem_o_grupo_e_quem_esta_fora_nao_ve_nada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        using var fora = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        await fora.EntrarAsync("fora@exemplo.com");
        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        await ana.PostJsonAsync($"/api/waquinhas/{id}/descricao", new { descricao = "Praia" });
        await ana.PostJsonAsync("/api/perfil/chaves-pix", new { tipo = "email", valor = "ana@exemplo.com" });
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" })).Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });

        var cartao = Assert.Single((await (await davi.GetAsync("/api/waquinhas")).Content.ReadFromJsonAsync<RespostaDosCartoes>(Ct))!.Itens);
        var membros = (await (await davi.GetAsync($"/api/waquinhas/{id}/membros")).Content.ReadFromJsonAsync<RespostaDosMembros>(Ct))!;

        Assert.Equal(("Praia", "80.00", "80.00", false), (cartao.Descricao, cartao.MinhaCota, cartao.APagar, cartao.SouOrganizador));
        Assert.Equal(2, membros.Itens.Count);
        Assert.Equal("ana@exemplo.com", Assert.Single(membros.Itens[0].ChavesPix).Valor);
        Assert.Empty((await (await fora.GetAsync("/api/waquinhas")).Content.ReadFromJsonAsync<RespostaDosCartoes>(Ct))!.Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"/api/waquinhas/{id}/membros")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync($"/api/waquinhas/{id}/detalhes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/waquinhas/{id}/descricao", new { descricao = "x" })).StatusCode);
    }
}
