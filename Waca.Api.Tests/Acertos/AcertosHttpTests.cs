using System.Net;
using System.Net.Http.Json;
using Waca.Api.Acertos;
using Waca.Api.Tests.Infraestrutura;
using Waca.Api.Tests.Vaquinhas;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Acertos;

[Collection(ColecaoPostgresDaApi.Nome)]
public class AcertosHttpTests(ServidorPostgres servidor)
{
    private const string Ana = "ana@exemplo.com";
    private const string Davi = "davi@exemplo.com";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Corpo(string tipo = "receber", string valor = "150.00", string nome = "joão") =>
        new { tipo, nome, descricao = "empréstimo", data = "2026-12-01", categoria = "outros", valor, chavePix = "Chave@Exemplo.com" };

    [Fact]
    public async Task Dono_cria_edita_baixa_e_exclui_e_ninguem_mais_alcanca()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await davi.EntrarAsync(Davi);

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("pagar", "80.00", "maria"))).StatusCode);

        var lista = await ListarAsync(ana);
        Assert.Equal(("150.00", "80.00", "70.00", 2), (lista.AReceber, lista.APagar, lista.Liquido, lista.Total));
        var joao = lista.Itens.Single(i => i.Nome == "João");
        Assert.Equal("Chave@Exemplo.com", joao.ChavePix);

        Assert.Empty((await ListarAsync(davi)).Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/{joao.Id}", Corpo())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/{joao.Id}/baixar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/{joao.Id}/excluir", new { })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{joao.Id}", Corpo(valor: "100.00"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{joao.Id}/baixar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{joao.Id}/baixar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{joao.Id}", Corpo())).StatusCode);

        var baixados = await ListarAsync(ana, "baixados");
        Assert.Equal(("0.00", "80.00"), (baixados.AReceber, baixados.APagar));
        Assert.NotNull(Assert.Single(baixados.Itens).BaixadoEm);

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{joao.Id}/excluir", new { })).StatusCode);
        Assert.Empty((await ListarAsync(ana, "baixados")).Itens);
        Assert.Equal(1, (await ListarAsync(ana)).Total);
    }

    private static async Task<RespostaDosAcertos> ListarAsync(ClienteWaca cliente, string filtro = "todos") =>
        (await cliente.GetAsync($"/api/acertos?filtro={filtro}").ContinueWith(t => t.Result.Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct), Ct).Unwrap())!;
}
