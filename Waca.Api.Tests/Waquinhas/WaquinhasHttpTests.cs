using System.Net;
using System.Net.Http.Json;
using Waca.Api.Convites;
using Waca.Api.Grupos;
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
    public async Task Meta_e_cota_sao_gravadas_editadas_e_nao_mexem_no_que_ja_existe()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");

        foreach (var invalido in new[] { "-1.00", "0", "1.001", "abc" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "x", valorProspectado = invalido })).StatusCode);
        }

        var id = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "viagem para a praia", valorProspectado = "1200.00", cotaPorParticipante = "100.50" }))
            .Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;
        var convite = (await (await ana.PostJsonAsync($"/api/vaquinhas/{id}/convites", new { nome = "Davi", email = "davi@exemplo.com", cota = "80.00" }))
            .Content.ReadFromJsonAsync<RespostaDeConvite>(Ct))!;
        await davi.PostJsonAsync($"/api/convites/{convite.Id}/aceitar", new { });

        var antes = await CabecalhoAsync(ana, id);
        // O total inclui a cota do criador, que entra com a cota por participante.
        Assert.Equal(("Viagem para a praia", "1200.00", "100.50", "0.00", "180.50"),
            (antes.Nome, antes.ValorProspectado, antes.CotaPorParticipante, antes.Arrecadado, antes.Total));
        Assert.Null((await CabecalhoAsync(davi, id)).CotaPorParticipante);

        var edicao = new { nome = antes.Nome, valorProspectado = "1500.00", cotaPorParticipante = "" };
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/grupos/waquinha/{id}/edicao", edicao)).StatusCode);
        var depois = await CabecalhoAsync(ana, id);
        Assert.Equal(("1500.00", null, "180.50"), (depois.ValorProspectado, depois.CotaPorParticipante, depois.Total));

        // Sem os campos no pedido, os valores ficam como estão.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/grupos/waquinha/{id}/edicao", new { nome = "Outro nome" })).StatusCode);
        Assert.Equal("1500.00", (await CabecalhoAsync(ana, id)).ValorProspectado);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ana.PostJsonAsync($"/api/grupos/waquinha/{id}/edicao", new { nome = "Outro nome", valorProspectado = "-5" })).StatusCode);
    }

    private static async Task<RespostaDoCabecalho> CabecalhoAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/grupos/waquinha/{id}/cabecalho")).Content.ReadFromJsonAsync<RespostaDoCabecalho>(Ct))!;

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
