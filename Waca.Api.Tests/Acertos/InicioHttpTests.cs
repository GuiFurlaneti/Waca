using System.Net;
using System.Net.Http.Json;
using Waca.Api.Grupos;
using Waca.Api.Painel;
using Waca.Api.Tests.Infraestrutura;
using Waca.Application.Comum;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Acertos;

/// <summary>Dados que o Início usa: próximos vencimentos, totais pessoais e a lista só de grupos.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class InicioHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Vencimentos_sao_ate_tres_ate_sete_dias_do_mais_antigo_e_so_do_dono()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");

        var vazio = (await PainelAsync(ana)).Acertos;
        Assert.False(vazio.Tem);
        Assert.Empty(vazio.Vencimentos);

        var hoje = Calendario.Dia(ambiente.Relogio.GetUtcNow());
        await CriarAsync(ana, "longe", hoje.AddDays(8));
        await CriarAsync(ana, "no limite", hoje.AddDays(7));
        await CriarAsync(ana, "hoje", hoje);
        await CriarAsync(ana, "vencida", hoje.AddDays(-3));
        await CriarAsync(ana, "amanha", hoje.AddDays(1));

        var acertos = (await PainelAsync(ana)).Acertos;
        Assert.True(acertos.Tem);
        Assert.Equal((hoje, hoje.AddDays(7)), (acertos.Hoje, acertos.Ate));
        Assert.Equal(["Vencida", "Hoje", "Amanha"], acertos.Vencimentos.Select(v => v.Nome));
        Assert.Equal(("450.00", "0.00"), (acertos.AReceber, acertos.APagar));

        // Pagamento em parte aparece no valor da parcela; a quitada sai e dá lugar à seguinte.
        var (vencida, primeiraDeHoje) = (acertos.Vencimentos[0].Id, acertos.Vencimentos[1].Id);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync($"/api/acertos/{vencida}/pagamentos", new { valor = "40.00", data = "2024-01-10" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{primeiraDeHoje}/baixar", new { })).StatusCode);
        var depois = (await PainelAsync(ana)).Acertos;
        Assert.Equal([("Vencida", "50.00"), ("Amanha", "90.00"), ("No Limite", "90.00")], depois.Vencimentos.Select(v => (v.Nome, v.Valor)));

        Assert.Empty((await PainelAsync(davi)).Acertos.Vencimentos);
    }

    [Fact]
    public async Task Vencimento_parcelado_informa_o_numero_da_parcela()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var hoje = Calendario.Dia(ambiente.Relogio.GetUtcNow());
        await CriarAsync(ana, "avulso", hoje.AddDays(1));
        var corpo = new { tipo = "pagar", nome = "carne", descricao = "compra", data = hoje.ToString("yyyy-MM-dd"), categoria = "outros", valor = "90.00", frequencia = "mensal", parcelas = 3 };
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", corpo)).StatusCode);

        var vencimentos = (await PainelAsync(ana)).Acertos.Vencimentos;

        Assert.Equal([("Carne", (int?)1, (int?)3), ("Avulso", null, null)], vencimentos.Select(v => (v.Nome, v.Parcela, v.Parcelas)));
    }

    [Fact]
    public async Task Lista_de_grupos_nunca_traz_acertos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await CriarAsync(ana, "joão", Calendario.Dia(ambiente.Relogio.GetUtcNow()));
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/vaquinhas", new { nome = "Viagem" })).StatusCode);

        var todos = await GruposAsync(ana, "");

        Assert.Equal("Viagem", Assert.Single(todos.Itens).Nome);
        Assert.Equal(1, todos.Total);
        Assert.Equal("Viagem", Assert.Single((await GruposAsync(ana, "?tipo=waquinha")).Itens).Nome);
        Assert.Empty((await GruposAsync(ana, "?tipo=rats")).Itens);
        Assert.Equal(1, (await GruposAsync(ana, "?tipo=acerto")).Total);
        Assert.Empty((await GruposAsync(ana, "?busca=jo")).Itens);
    }

    [Fact]
    public async Task Busca_dos_acertos_olha_nome_e_descricao_sem_tratar_curinga()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        var hoje = Calendario.Dia(ambiente.Relogio.GetUtcNow());
        await CriarAsync(ana, "joão", hoje);
        await CriarAsync(ana, "marina", hoje);

        async Task<int> Total(string busca) =>
            (await (await ana.GetAsync($"/api/acertos?busca={Uri.EscapeDataString(busca)}")).Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).GetProperty("total").GetInt32();

        Assert.Equal(1, await Total("mari"));
        Assert.Equal(2, await Total("VENDA"));
        Assert.Equal(0, await Total("%"));
    }

    private static async Task CriarAsync(ClienteWaca cliente, string nome, DateOnly data)
    {
        var corpo = new { tipo = "receber", nome, descricao = "venda", data = data.ToString("yyyy-MM-dd"), categoria = "outros", valor = "90.00" };
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostJsonAsync("/api/acertos", corpo)).StatusCode);
    }

    private static async Task<RespostaDoPainel> PainelAsync(ClienteWaca cliente) =>
        (await (await cliente.GetAsync("/api/painel")).Content.ReadFromJsonAsync<RespostaDoPainel>(Ct))!;

    private static async Task<RespostaPaginada<RespostaDeGrupo>> GruposAsync(ClienteWaca cliente, string consulta) =>
        (await (await cliente.GetAsync("/api/grupos" + consulta)).Content.ReadFromJsonAsync<RespostaPaginada<RespostaDeGrupo>>(Ct))!;
}
