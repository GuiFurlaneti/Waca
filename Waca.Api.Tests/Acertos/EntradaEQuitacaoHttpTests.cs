using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Waca.Api.Acertos;
using Waca.Api.Autenticacao;
using Waca.Api.Tests.Infraestrutura;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Api.Tests.Acertos;

/// <summary>Entrada inicial na criação do acerto e o desfazer da última quitação.</summary>
[Collection(ColecaoPostgresDaApi.Nome)]
public class EntradaEQuitacaoHttpTests(ServidorPostgres servidor)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Corpo(string valor, string? entrada = null, int? parcelas = null) =>
        new { tipo = "receber", nome = "joão", descricao = "venda", data = "2026-12-01", categoria = "outros", valor, entrada, parcelas, frequencia = parcelas is null ? null : "mensal" };

    [Fact]
    public async Task Entrada_na_criacao_vira_pagamento_real_e_abate_o_saldo()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("1000.00", "200.00"))).StatusCode);

        var acerto = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(("1000.00", "200.00", "800.00"), (acerto.Valor, acerto.Pago, acerto.Restante));
        Assert.Equal("800.00", (await ListarAsync(ana)).AReceber);
        var pagamento = Assert.Single(await PagamentosAsync(ana, acerto.Id));
        Assert.Equal(("200.00", "Entrada inicial", null), (pagamento.Valor, pagamento.Observacao, pagamento.CanceladoEm));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("0.00")]
    public async Task Sem_entrada_nenhum_pagamento_e_registrado(string? entrada)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("1000.00", entrada))).StatusCode);

        var acerto = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(("0.00", "1000.00"), (acerto.Pago, acerto.Restante));
        Assert.Empty(await PagamentosAsync(ana, acerto.Id));
    }

    [Theory]
    [InlineData("-1.00")]
    [InlineData("abc")]
    [InlineData("10.001")]
    [InlineData("1000.00")]
    [InlineData("1500.00")]
    public async Task Entrada_invalida_ou_que_cobre_o_total_nao_cria_nada(string entrada)
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        var resposta = await ana.PostJsonAsync("/api/acertos", Corpo("1000.00", entrada));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("entrada", (await resposta.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("campo").GetString());
        Assert.Empty((await ListarAsync(ana)).Itens);
    }

    [Fact]
    public async Task Entrada_no_parcelamento_preserva_o_total_e_a_soma_exata_dos_centavos()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        // 100,00 em 3 parcelas: 33,34 + 33,33 + 33,33. A entrada de 50,01 quita a primeira e abate a segunda.
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("100.00", "50.01", parcelas: 3))).StatusCode);

        var compromisso = Assert.Single((await ListarAsync(ana)).Itens);
        var parcelas = await ParcelasAsync(ana, compromisso.ParcelamentoId!.Value);
        Assert.Equal(["33.34", "33.33", "33.33"], parcelas.Select(p => p.Valor));
        Assert.Equal(["33.34", "16.67", "0.00"], parcelas.Select(p => p.Pago));
        Assert.Equal(["0.00", "16.66", "33.33"], parcelas.Select(p => p.Restante));
        Assert.NotNull(parcelas[0].BaixadoEm);
        Assert.Null(parcelas[1].BaixadoEm);
        Assert.Equal(new RespostaDoCompromisso("100.00", "50.01", "49.99", 3, 1), compromisso.Compromisso);
        Assert.Equal("49.99", (await ListarAsync(ana)).AReceber);
        Assert.Equal("Entrada inicial", Assert.Single(await PagamentosAsync(ana, parcelas[1].Id)).Observacao);
    }

    [Fact]
    public async Task Repetir_a_mesma_criacao_nao_duplica_a_entrada()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");

        for (var i = 0; i < 2; i++)
        {
            var envio = new HttpRequestMessage(HttpMethod.Post, "/api/acertos") { Content = JsonContent.Create(Corpo("1000.00", "200.00")) };
            envio.Headers.Add(ProtecaoContraCsrf.CabecalhoDoToken, ana.TokenCsrf);
            envio.Headers.Add("Idempotency-Key", "mesma-criacao");
            Assert.Equal(HttpStatusCode.Created, (await ana.EnviarAsync(envio)).StatusCode);
        }

        var acerto = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Single(await PagamentosAsync(ana, acerto.Id));
        Assert.Equal("200.00", acerto.Pago);
    }

    [Fact]
    public async Task Desfazer_a_quitacao_de_um_acerto_reverte_so_a_ultima_operacao_e_preserva_o_historico()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        await davi.EntrarAsync("davi@exemplo.com");
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("1000.00", "300.00"))).StatusCode);
        var id = Assert.Single((await ListarAsync(ana)).Itens).Id;

        // Em aberto, não há o que desfazer.
        Assert.False((await QuitacaoAsync(ana, $"/api/acertos/{id}")).GetProperty("disponivel").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao = DateTimeOffset.UtcNow })).StatusCode);

        // A operação de quitação é identificada pelo instante em que foi registrada: a entrada da criação é outra.
        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{id}/baixar", new { })).StatusCode);
        Assert.Empty((await ListarAsync(ana)).Itens);
        var quitacao = await QuitacaoAsync(ana, $"/api/acertos/{id}");
        Assert.True(quitacao.GetProperty("disponivel").GetBoolean());
        Assert.Equal("700.00", quitacao.GetProperty("valor").GetString());
        var operacao = quitacao.GetProperty("operacao").GetString()!;

        // Quem não é o dono não alcança; uma operação diferente da mostrada é recusada.
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao = "ontem" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao = "2020-01-01T00:00:00+00:00" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await ana.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao })).StatusCode);

        var reaberto = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(("300.00", "700.00", null), (reaberto.Pago, reaberto.Restante, reaberto.BaixadoEm));
        Assert.Equal("700.00", (await ListarAsync(ana)).AReceber);
        Assert.Empty((await ListarAsync(ana, "baixados")).Itens);
        var pagamentos = await PagamentosAsync(ana, id);
        Assert.Equal(2, pagamentos.Count);
        Assert.Null(pagamentos[0].CanceladoEm);
        Assert.NotNull(pagamentos[1].CanceladoEm);
        Assert.Equal(("700.00", "quitacao_desfeita"), (pagamentos[1].Valor, pagamentos[1].MotivoDoCancelamento));

        // A mesma operação não é desfeita duas vezes.
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{id}/desfazer-quitacao", new { operacao })).StatusCode);
        Assert.False((await QuitacaoAsync(ana, $"/api/acertos/{id}")).GetProperty("disponivel").GetBoolean());
        Assert.Equal(2, (await PagamentosAsync(ana, id)).Count);
    }

    [Fact]
    public async Task Desfazer_a_quitacao_de_um_parcelamento_reabre_so_o_que_a_ultima_operacao_baixou()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        await ana.EntrarAsync("ana@exemplo.com");
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo("400.00", "100.00", parcelas: 2))).StatusCode);
        var parcelamento = Assert.Single((await ListarAsync(ana)).Itens).ParcelamentoId!.Value;
        var rota = $"/api/acertos/parcelamentos/{parcelamento}";

        ambiente.Relogio.Avancar(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"{rota}/quitar", new { })).StatusCode);
        Assert.Equal(new RespostaDoCompromisso("400.00", "400.00", "0.00", 2, 2), Assert.Single((await ListarAsync(ana, "baixados")).Itens).Compromisso);
        var quitacao = await QuitacaoAsync(ana, rota);
        Assert.Equal("300.00", quitacao.GetProperty("valor").GetString());

        Assert.Equal(HttpStatusCode.OK, (await ana.PostJsonAsync($"{rota}/desfazer-quitacao", new { operacao = quitacao.GetProperty("operacao").GetString() })).StatusCode);

        var compromisso = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(new RespostaDoCompromisso("400.00", "100.00", "300.00", 2, 0), compromisso.Compromisso);
        Assert.Equal("300.00", (await ListarAsync(ana)).AReceber);
        Assert.Empty((await ListarAsync(ana, "baixados")).Itens);
        Assert.All(await ParcelasAsync(ana, parcelamento), p => Assert.Null(p.BaixadoEm));
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"{rota}/desfazer-quitacao", new { operacao = quitacao.GetProperty("operacao").GetString() })).StatusCode);
    }

    private static async Task<JsonElement> QuitacaoAsync(ClienteWaca cliente, string rota) =>
        await (await cliente.GetAsync($"{rota}/ultima-quitacao")).Content.ReadFromJsonAsync<JsonElement>(Ct);

    private static async Task<IReadOnlyList<RespostaDePagamentoDeAcerto>> PagamentosAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/acertos/{id}/pagamentos")).Content.ReadFromJsonAsync<RespostaDosPagamentosDeAcerto>(Ct))!.Itens;

    private static async Task<IReadOnlyList<RespostaDeAcerto>> ParcelasAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/acertos/parcelamentos/{id}")).Content.ReadFromJsonAsync<RespostaDasParcelas>(Ct))!.Itens;

    private static async Task<RespostaDosAcertos> ListarAsync(ClienteWaca cliente, string filtro = "todos") =>
        (await (await cliente.GetAsync($"/api/acertos?filtro={filtro}")).Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct))!;
}
