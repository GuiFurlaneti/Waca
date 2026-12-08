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
    public async Task Acertos_ficam_fora_da_lista_de_grupos_e_continuam_na_area_propria()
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

        // Só a Waquinha: Acertos não entram em itens, contagem, busca nem paginação.
        var lista = await GruposAsync(ana);
        Assert.Equal("Viagem", Assert.Single(lista.Itens).Nome);
        Assert.Equal((1, 1), (lista.Total, lista.TotalDePaginas));
        Assert.Empty((await GruposAsync(ana, "?busca=mari")).Itens);
        Assert.Empty((await GruposAsync(davi)).Itens);

        // Eles continuam intactos na própria consulta, só para o dono.
        var depois = (await (await ana.GetAsync("/api/acertos")).Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct))!.Itens;
        Assert.Contains(depois, a => a.Nome == "Maria");
        Assert.Contains(depois, a => a.Nome == "João");
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync($"/api/acertos/{Id("Maria")}")).StatusCode);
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
