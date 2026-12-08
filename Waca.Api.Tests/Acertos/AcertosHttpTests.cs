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

        // Cada parcelamento é um compromisso só na lista.
        var lista = (await ListarAsync(ana)).Itens;
        var receber = Assert.Single(lista, i => i.Tipo == "receber");
        var parcelamento = receber.ParcelamentoId!.Value;
        Assert.Equal(new RespostaDoCompromisso("1000.00", "0.00", "1000.00", 10, 0), receber.Compromisso);
        var totais = await ListarAsync(ana);
        Assert.Equal(("1000.00", "100.00", 2), (totais.AReceber, totais.APagar, totais.Total));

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
        Assert.Equal(new RespostaDoCompromisso("100.00", "100.00", "0.00", 1, 1), Assert.Single((await ListarAsync(ana, "baixados")).Itens).Compromisso);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}/excluir", new { })).StatusCode);
    }

    [Fact]
    public async Task Pagamentos_parciais_abatem_o_restante_quitam_e_podem_ser_cancelados_sem_apagar()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await davi.EntrarAsync(Davi);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Corpo())).StatusCode);
        var id = Assert.Single((await ListarAsync(ana)).Itens).Id;
        var rota = $"/api/acertos/{id}/pagamentos";
        object Pago(string valor, string? observacao = null) => new { valor, data = "2024-01-10", observacao };

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(rota, Pago("0"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(rota, Pago("-10"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(rota, Pago("150.01"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync(rota, Pago("10.00"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.GetAsync(rota)).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Pago("50.00", "  em dinheiro "))).StatusCode);
        var parcial = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(("150.00", "50.00", "100.00"), (parcial.Valor, parcial.Pago, parcial.Restante));
        Assert.Null(parcial.BaixadoEm);
        Assert.Equal("100.00", (await ListarAsync(ana)).AReceber);

        // Com pagamento feito, o valor não pode ficar menor ou igual ao pago, e o tipo não muda.
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/{id}", Corpo(valor: "50.00"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync($"/api/acertos/{id}", Corpo("pagar"))).StatusCode);

        // A baixa quita só o que falta, como mais um movimento.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{id}/baixar", new { })).StatusCode);
        var movimentos = await PagamentosAsync(ana, id);
        Assert.Equal(["50.00", "100.00"], movimentos.Select(m => m.Valor));
        Assert.Equal("em dinheiro", movimentos[0].Observacao);
        Assert.Equal("0.00", (await ListarAsync(ana)).AReceber);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(rota, Pago("1.00"))).StatusCode);

        // Cancelar reabre, sem apagar o movimento.
        var cancelar = $"{rota}/{movimentos[1].Id}/cancelar";
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync(cancelar, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync(cancelar, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(cancelar, new { })).StatusCode);
        var reaberto = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(("50.00", "100.00"), (reaberto.Pago, reaberto.Restante));
        Assert.Null(reaberto.BaixadoEm);
        Assert.Equal(2, (await PagamentosAsync(ana, id)).Count);

        // Pagar exatamente o que falta quita.
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync(rota, Pago("100.00"))).StatusCode);
        Assert.NotNull(Assert.Single((await ListarAsync(ana, "baixados")).Itens).BaixadoEm);
        Assert.Equal("0.00", (await ListarAsync(ana)).AReceber);
    }

    [Fact]
    public async Task Parcela_paga_em_parte_soma_uma_vez_no_compromisso_e_o_reenvio_nao_duplica()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        var pedido = new { tipo = "receber", nome = "joão", descricao = "venda", data = "2027-01-10", categoria = "outros", valor = "100.00", parcelas = 3, frequencia = "trimestral" };
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", pedido)).StatusCode);
        var parcelamento = Assert.Single((await ListarAsync(ana)).Itens).ParcelamentoId!.Value;
        var parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal(["33.34", "33.33", "33.33"], parcelas.Select(p => p.Valor));
        Assert.Equal([new DateOnly(2027, 1, 10), new DateOnly(2027, 4, 10), new DateOnly(2027, 7, 10)], parcelas.Select(p => p.Data));
        Assert.All(parcelas, p => Assert.Equal("trimestral", p.Frequencia));

        var rota = $"/api/acertos/{parcelas[0].Id}/pagamentos";
        for (var i = 0; i < 2; i++)
        {
            var envio = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(new { valor = "10.00", data = "2024-01-10" }) };
            envio.Headers.Add(Waca.Api.Autenticacao.ProtecaoContraCsrf.CabecalhoDoToken, ana.TokenCsrf);
            envio.Headers.Add("Idempotency-Key", "mesma-tentativa");
            Assert.Equal(HttpStatusCode.Created, (await ana.EnviarAsync(envio)).StatusCode);
        }

        Assert.Single(await PagamentosAsync(ana, parcelas[0].Id));
        var compromisso = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(new RespostaDoCompromisso("100.00", "10.00", "90.00", 3, 0), compromisso.Compromisso);
        Assert.Equal(("33.34", "10.00", "23.34"), (compromisso.Valor, compromisso.Pago, compromisso.Restante));
        Assert.Equal("90.00", (await ListarAsync(ana)).AReceber);

        // Mudar a data do conjunto remarca no mesmo intervalo, de três em três meses.
        var remarcado = new { tipo = "receber", nome = "joão", descricao = "venda", data = "2027-02-05", categoria = "outros", valor = "100.00" };
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", remarcado)).StatusCode);
        Assert.Equal([new DateOnly(2027, 2, 5), new DateOnly(2027, 5, 5), new DateOnly(2027, 8, 5)], (await ParcelasAsync(ana, parcelamento)).Select(p => p.Data));

        // Redividir um total que deixaria a primeira abaixo do que já recebeu é recusado, sem mudar nada.
        var menor = new { tipo = "receber", nome = "joão", descricao = "venda", data = "2027-02-05", categoria = "outros", valor = "24.00" };
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", menor)).StatusCode);
        Assert.Equal(["33.34", "33.33", "33.33"], (await ParcelasAsync(ana, parcelamento)).Select(p => p.Valor));

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{parcelas[0].Id}/baixar", new { })).StatusCode);
        var depois = Assert.Single((await ListarAsync(ana)).Itens);
        Assert.Equal(new RespostaDoCompromisso("100.00", "33.34", "66.66", 3, 1), depois.Compromisso);
        Assert.Equal(2, depois.Parcela);
    }

    [Fact]
    public async Task Entrada_no_conjunto_abate_em_ordem_e_quitar_o_contrato_tira_dos_pendentes()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        var api = ambiente.CriarApi();
        using var ana = api.CriarCliente();
        using var davi = api.CriarCliente();
        await ana.EntrarAsync(Ana);
        await davi.EntrarAsync(Davi);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Parcelado("300.00", 3, "pagar"))).StatusCode);
        var parcelamento = Assert.Single((await ListarAsync(ana)).Itens).ParcelamentoId!.Value;
        var entradas = $"/api/acertos/parcelamentos/{parcelamento}/entradas";
        var quitar = $"/api/acertos/parcelamentos/{parcelamento}/quitar";
        object Entrada(string valor) => new { valor, data = "2024-01-10", observacao = "adiantamento" };

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync(entradas, Entrada("0"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(entradas, Entrada("300.01"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync(entradas, Entrada("10.00"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await davi.PostJsonAsync(quitar, new { })).StatusCode);

        // A mesma chave não grava duas vezes.
        for (var i = 0; i < 2; i++)
        {
            var envio = new HttpRequestMessage(HttpMethod.Post, entradas) { Content = JsonContent.Create(Entrada("150.00")) };
            envio.Headers.Add(Waca.Api.Autenticacao.ProtecaoContraCsrf.CabecalhoDoToken, ana.TokenCsrf);
            envio.Headers.Add("Idempotency-Key", "entrada-unica");
            Assert.Equal(HttpStatusCode.Created, (await ana.EnviarAsync(envio)).StatusCode);
        }

        var parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal(["100.00", "50.00", "0.00"], parcelas.Select(p => p.Pago));
        Assert.NotNull(parcelas[0].BaixadoEm);
        Assert.Null(parcelas[1].BaixadoEm);
        var parcial = await ListarAsync(ana);
        Assert.Equal(("0.00", "150.00", 1), (parcial.AReceber, parcial.APagar, parcial.Total));

        // Quitar registra só o que falta; repetir não muda nada.
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync(quitar, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync(quitar, new { })).StatusCode);
        parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.All(parcelas, p => Assert.NotNull(p.BaixadoEm));
        Assert.Equal(["50.00", "50.00"], (await PagamentosAsync(ana, parcelas[1].Id)).Select(m => m.Valor));
        Assert.Equal(["100.00"], (await PagamentosAsync(ana, parcelas[2].Id)).Select(m => m.Valor));
        Assert.Single(await PagamentosAsync(ana, parcelas[0].Id));

        // Quitado aparece só em "Quitados".
        foreach (var filtro in new[] { "todos", "pagar", "receber" })
        {
            var abertos = await ListarAsync(ana, filtro);
            Assert.Empty(abertos.Itens);
            Assert.Equal(0, abertos.Total);
        }

        Assert.Equal(new RespostaDoCompromisso("300.00", "300.00", "0.00", 3, 3), Assert.Single((await ListarAsync(ana, "baixados")).Itens).Compromisso);
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostJsonAsync(entradas, Entrada("1.00"))).StatusCode);
    }

    [Fact]
    public async Task Mudar_a_frequencia_remarca_so_as_parcelas_em_aberto()
    {
        await using var ambiente = await AmbienteHttp.CriarAsync(servidor);
        using var ana = ambiente.CriarApi().CriarCliente();
        await ana.EntrarAsync(Ana);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostJsonAsync("/api/acertos", Parcelado("300.00", 3))).StatusCode);
        var parcelamento = Assert.Single((await ListarAsync(ana)).Itens).ParcelamentoId!.Value;
        var primeira = (await ParcelasAsync(ana, parcelamento))[0];
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/{primeira.Id}/baixar", new { })).StatusCode);

        var edicao = new { tipo = "receber", nome = "joão", descricao = "empréstimo", data = "2027-01-01", categoria = "outros", valor = "300.00", frequencia = "trimestral" };
        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", edicao)).StatusCode);

        var parcelas = await ParcelasAsync(ana, parcelamento);
        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 4, 1)], parcelas.Select(p => p.Data));
        Assert.Equal(["trimestral", "trimestral"], parcelas.Skip(1).Select(p => p.Frequencia));
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostJsonAsync($"/api/acertos/parcelamentos/{parcelamento}", edicao with { frequencia = "avista" })).StatusCode);
    }

    private static async Task<IReadOnlyList<RespostaDePagamentoDeAcerto>> PagamentosAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/acertos/{id}/pagamentos")).Content.ReadFromJsonAsync<RespostaDosPagamentosDeAcerto>(Ct))!.Itens;

    private static object Parcelado(string valor, int parcelas, string tipo = "receber") =>
        new { tipo, nome = "joão", descricao = "empréstimo", data = "2026-12-01", categoria = "outros", valor, parcelas };

    private static async Task<IReadOnlyList<RespostaDeAcerto>> ParcelasAsync(ClienteWaca cliente, Guid id) =>
        (await (await cliente.GetAsync($"/api/acertos/parcelamentos/{id}")).Content.ReadFromJsonAsync<RespostaDasParcelas>(Ct))!.Itens;

    private static async Task<RespostaDosAcertos> ListarAsync(ClienteWaca cliente, string filtro = "todos") =>
        (await cliente.GetAsync($"/api/acertos?filtro={filtro}").ContinueWith(t => t.Result.Content.ReadFromJsonAsync<RespostaDosAcertos>(Ct), Ct).Unwrap())!;
}
