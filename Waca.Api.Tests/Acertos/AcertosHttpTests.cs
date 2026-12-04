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

    [Fact]
    public async Task Parcelamento_gera_baixa_edita_e_exclui_sem_perder_o_que_foi_quitado()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await davi.EntrarAsync(Davi);

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Parcelado("1000.00", 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Parcelado("100.00", 3, "pagar"))).StatusCode);

        var lista = (await ListarAsync(ana)).Itens;
        var receber = lista.Where(i => i.Tipo == "receber").ToList();
        var parcelamento = receber[0].ParcelamentoId!.Value;
        var totais = await ListarAsync(ana);
        Assert.Equal(("1000.00", "100.00", 13), (totais.AReceber, totais.APagar, totais.Total));

        var parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal(Enumerable.Range(1, 10), parcelas.Select(p => p.Parcela!.Value));
        Assert.All(parcelas, p => Assert.Equal("100.00", p.Valor));
        Assert.Equal(new DateOnly(2027, 9, 1), parcelas[9].Data);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/acertos/parcelamentos/{parcelamento}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", Parcelado("1.00", 10))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}/excluir", new { })).StatusCode);

        // Baixar uma não baixa as outras.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{parcelas[0].Id}/baixar", new { })).StatusCode);
        parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Single(parcelas, p => p.BaixadoEm is not null);
        Assert.All(parcelas, p => Assert.Equal(1, p.ParcelasBaixadas));
        Assert.Equal("900.00", (await ListarAsync(ana)).AReceber);

        // Editar uma parcela não muda as demais.
        var segunda = new { tipo = "receber", nome = "joão", descricao = "só esta", data = "2027-01-01", categoria = "outros", valor = "50.00" };
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{parcelas[1].Id}", segunda)).StatusCode);
        parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal(("50.00", "100.00"), (parcelas[1].Valor, parcelas[2].Valor));

        // O total do conjunto muda: a baixada fica como estava e o restante é redividido.
        var conjunto = new { tipo = "receber", nome = "maria", descricao = "venda", data = "2027-01-01", categoria = "outros", valor = "1000.00" };
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", conjunto)).StatusCode);
        parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal(("João", "100.00"), (parcelas[0].Nome, parcelas[0].Valor));
        Assert.All(parcelas.Skip(1), p => Assert.Equal(("Maria", "100.00"), (p.Nome, p.Valor)));
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}",
            conjunto with { valor = "100.00" })).StatusCode);

        // Excluir o conjunto tira só as em aberto.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}/excluir", new { })).StatusCode);
        Assert.Equal(parcelas[0].Id, Assert.Single(await ParcelasAsync(ana, parcelamento)).Id);
        Assert.Equal("0.00", (await ListarAsync(ana)).AReceber);
        Assert.Single((await ListarAsync(ana, "baixados")).Itens);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}/excluir", new { })).StatusCode);
    }

    private static object Parcelado(string valor, int parcelas, string tipo = "receber") =>
        new { tipo, nome = "joão", descricao = "empréstimo", data = "2026-12-01", categoria = "outros", valor, parcelas };

    private static async Task<IReadOnlyList<RespostaDeAcerto>> ParcelasAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/acertos/parcelamentos/{id}")).Content.ReadFromJsonAsync<RespostaDasParcelas>(Ct))!.Itens;

    private static async Task<RespostaDosAcertos> ListarAsync(ClienteWaca cliente, string filtro = "todos") =>
        (await cliente.GetAsync($"/api/acertos?filtro={filtro}").ContinueWith(t => t.Result.Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct), Ct).Unwrap())!;
}
