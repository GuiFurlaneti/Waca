using System.Net;
using System.Net.Http.Json;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Convites;

[Collection(ColecaoPostgresDaApi.Nome)]
public class ConviteSomenteParaContaHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task So_convida_quem_ja_tem_conta_e_o_convite_nao_cria_conta()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi(exigirContaNoConvite: true);
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        var vaquinha = (await (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).Content.ReadFromJsonAsync<RespostaDeVaquinha>(Ct))!.Id;

        var semConta = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "X", email = "ninguem@exemplo.com", cota = "10.00" });
        var comConta = await ana.PostJsonAsync($"/api/vaquinhas/{vaquinha}/convites", new { nome = "Davi", email = "DAVI@exemplo.com", cota = "10.00" });

        Assert.Equal(HttpStatusCode.Conflict, semConta.StatusCode);
        Assert.Equal("""{"erro":"usuario_nao_cadastrado"}""", await semConta.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.Created, comConta.StatusCode);
        Assert.Equal(1, await ambiente.Banco.ContarAsync("SELECT count(*) FROM convites"));
        Assert.Equal(2, await ambiente.Banco.ContarAsync("SELECT count(*) FROM identidade.\"AspNetUsers\""));
    }
}
