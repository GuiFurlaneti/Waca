using System.Net;
using System.Net.Http.Json;
using Waca.Api.Acertos;
using Waca.Api.Grupos;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Acertos;

[Collection(ColecaoPostgresDaApi.Nome)]
public class AcertosNaListaHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Acertos_em_aberto_entram_na_lista_unica_uma_vez_por_compromisso_so_para_o_dono()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");

        // O relógio dos testes é parado: sem avançar, não há "mais recente".
        void Passar() => ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        await CriarAsync(ana, "joão", 1);
        Passar();
        await CriarAsync(ana, "maria", 3);
        Passar();
        await CriarAsync(ana, "quitado", 1);
        await CriarAsync(ana, "apagado", 1);
        var acertos = (await (await ana.GetAsync("/api/acertos")).Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct))!.Itens;
        Guid Id(string nome) => acertos.Single(a => a.Nome == nome).Id;
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{Id("Quitado")}/baixar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{Id("Apagado")}/excluir", new { })).StatusCode);
        Passar();
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).StatusCode);

        // A mais recente é a Waquinha; baixados e excluídos não aparecem; o parcelamento é um item só.
        var lista = await GruposAsync(ana);
        Assert.Equal(["waquinha", "acerto", "acerto"], lista.Itens.Select(i => i.Tipo));
        Assert.Equal(["Viagem", "Maria", "João"], lista.Itens.Select(i => i.Nome));
        Assert.Equal(3, lista.Total);
        Assert.Null(lista.Itens[0].Acerto);
        var maria = lista.Itens[1];
        Assert.Equal(new RespostaDeAcertoNaLista("receber", "Venda", new DateOnly(2027, 1, 10), "90.00", "90.00", 3, 0), maria.Acerto);
        Assert.Equal(new RespostaDeAcertoNaLista("receber", "Venda", new DateOnly(2027, 1, 10), "90.00", "90.00", null, null), lista.Itens[2].Acerto);
        Assert.Empty((await GruposAsync(davi)).Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/acertos/{maria.Id}")).StatusCode);

        // Um pagamento conta como atividade recente e abate o restante.
        var joao = lista.Itens[2].Id;
        Passar();
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync($"/api/acertos/{joao}/pagamentos", new { valor = "40.00", data = "2024-01-10" })).StatusCode);
        var depois = await GruposAsync(ana);
        Assert.Equal("João", depois.Itens[0].Nome);
        Assert.Equal("50.00", depois.Itens[0].Acerto!.Restante);

        // Quitar a primeira parcela passa o cartão para a próxima, sem duplicar.
        Passar();
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{maria.Id}/baixar", new { })).StatusCode);
        var proxima = (await GruposAsync(ana)).Itens[0];
        Assert.NotEqual(maria.Id, proxima.Id);
        Assert.Equal(new RespostaDeAcertoNaLista("receber", "Venda", new DateOnly(2027, 2, 10), "90.00", "60.00", 3, 1), proxima.Acerto);

        // Busca e paginação continuam valendo.
        var busca = await GruposAsync(ana, "?busca=mari");
        Assert.Equal("Maria", Assert.Single(busca.Itens).Nome);
        var pagina = await GruposAsync(ana, "?tamanho=10&pagina=1&ordem=nome&direcao=asc");
        Assert.Equal(["João", "Maria", "Viagem"], pagina.Itens.Select(i => i.Nome));
    }

    private static async Task CriarAsync(ClienteWaca cliente, string nome, int parcelas)
    {
        var corpo = new { tipo = "receber", nome, descricao = "venda", data = "2027-01-10", categoria = "outros", valor = "90.00", parcelas, frequencia = parcelas == 1 ? "avista" : "mensal" };
        var avulso = new { tipo = "receber", nome, descricao = "venda", data = "2027-01-10", categoria = "outros", valor = "90.00" };
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostJsonAsync("/api/acertos", parcelas == 1 ? avulso : corpo)).StatusCode);
    }

    private static async Task<RespostaPaginada<RespostaDeGrupo>> GruposAsync(ClienteWaca cliente, string consulta = "") =>
        (await (await cliente.GetAsync("/api/grupos" + consulta)).Content.ReadFromJsonAsync<RespostaPaginada<RespostaDeGrupo>>(Ct))!;
}
