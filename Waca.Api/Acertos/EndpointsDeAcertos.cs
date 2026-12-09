using System.Globalization;
using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Acertos;

/// <summary>Valor em texto decimal com ponto; dono e instantes nunca vêm do cliente.</summary>
public sealed record PedidoDeAcerto(string? Tipo, string? Nome, string? Descricao, DateOnly? Data, string? Categoria, string? Valor, string? ChavePix, int? Parcelas = null,
    string? Frequencia = null, int? IntervaloDias = null, string? Entrada = null)
{
    public override string ToString() => nameof(PedidoDeAcerto);
}

public sealed record PedidoDePagamentoDeAcerto(string? Valor, DateOnly? Data, string? Observacao)
{
    public override string ToString() => nameof(PedidoDePagamentoDeAcerto);
}

public sealed record RespostaDePagamentoDeAcerto(Guid Id, string Valor, DateOnly Data, string? Observacao, DateTimeOffset RegistradoEm, DateTimeOffset? CanceladoEm,
    string? MotivoDoCancelamento = null)
{
    public override string ToString() => nameof(RespostaDePagamentoDeAcerto);
}

public sealed record PedidoParaDesfazerQuitacao(string? Operacao)
{
    public override string ToString() => nameof(PedidoParaDesfazerQuitacao);
}

/// <summary><c>Operacao</c> volta no pedido de desfazer, para só a operação mostrada ser revertida.</summary>
public sealed record RespostaDaQuitacao(bool Disponivel, string? Valor = null, DateTimeOffset? Operacao = null, int? Pagamentos = null);

public sealed record RespostaDosPagamentosDeAcerto(IReadOnlyList<RespostaDePagamentoDeAcerto> Itens);

public sealed record RespostaDoCompromisso(string Total, string Pago, string Restante, int Parcelas, int Quitadas);

public sealed record RespostaDeAcerto(
    Guid Id, string Tipo, string Nome, string Descricao, DateOnly Data, string Categoria, string Valor, string? ChavePix,
    DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, DateTimeOffset? BaixadoEm,
    Guid? ParcelamentoId = null, int? Parcela = null, int? Parcelas = null, int? ParcelasBaixadas = null,
    string Pago = "0.00", string Restante = "0.00", string? Frequencia = null, int? IntervaloDias = null, RespostaDoCompromisso? Compromisso = null)
{
    public override string ToString() => nameof(RespostaDeAcerto);
}

public sealed record RespostaDasParcelas(IReadOnlyList<RespostaDeAcerto> Itens);

public sealed record RespostaDosAcertos(
    string AReceber, string APagar, string Liquido, IReadOnlyList<RespostaDeAcerto> Itens, int Pagina, int Tamanho, int Total, int TotalDePaginas);

/// <summary>Acertos da própria pessoa (<c>/api/acertos</c>).</summary>
public static class EndpointsDeAcertos
{
    public static WebApplicationBuilder AdicionarAcertosWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioDeAcertos, RepositorioDeAcertos>();
        builder.Services.AddScoped<MeusAcertos>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearAcertos(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/acertos").RequireAuthorization();

        grupo.MapGet("", (string? filtro, string? busca, int? pagina, int? tamanho, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var (p, totais) = await casos.ListarAsync(filtro, Paginacao.De(pagina, tamanho), ct, busca);
                return Results.Ok(new RespostaDosAcertos(
                    D(totais.AReceber), D(totais.APagar), D(totais.Liquido), [.. p.Itens.Select(Converter)], p.Numero, p.Tamanho, p.Total, p.TotalDePaginas));
            }));

        grupo.MapGet("{id:guid}", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Converter(await casos.ObterAsync(id, ct)))));

        grupo.MapPost("", (PedidoDeAcerto? p, HttpContext http, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var chave = http.Request.Headers["Idempotency-Key"].ToString();
                var id = await casos.CriarAsync(Dados(p), chave.Length == 0 ? null : chave, ct);
                return Results.Json(new { id }, statusCode: StatusCodes.Status201Created);
            }));

        grupo.MapPost("{id:guid}", (Guid id, PedidoDeAcerto? p, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.EditarAsync(id, Dados(p), ct);
                return Results.NoContent();
            }));

        grupo.MapPost("{id:guid}/baixar", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.BaixarAsync(id, ct);
                return Results.NoContent();
            }));

        grupo.MapGet("{id:guid}/pagamentos", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(new RespostaDosPagamentosDeAcerto(
                [.. (await casos.ListarPagamentosAsync(id, ct)).Select(p => new RespostaDePagamentoDeAcerto(p.Id, D(p.Valor), p.Data, p.Observacao, p.RegistradoEm, p.CanceladoEm, p.MotivoDoCancelamento))]))));

        grupo.MapPost("{id:guid}/pagamentos", (Guid id, PedidoDePagamentoDeAcerto? p, HttpContext http, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var chave = http.Request.Headers["Idempotency-Key"].ToString();
                await casos.RegistrarPagamentoAsync(id, new DadosDoPagamento(p?.Valor, p?.Data, p?.Observacao), chave.Length == 0 ? null : chave, ct);
                return Results.StatusCode(StatusCodes.Status201Created);
            }));

        grupo.MapPost("{id:guid}/pagamentos/{pagamentoId:guid}/cancelar", (Guid id, Guid pagamentoId, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.CancelarPagamentoAsync(id, pagamentoId, ct);
                return Results.NoContent();
            }));

        grupo.MapGet("{id:guid}/ultima-quitacao", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Quitacao(await casos.UltimaQuitacaoAsync(id, ct)))));

        grupo.MapPost("{id:guid}/desfazer-quitacao", (Guid id, PedidoParaDesfazerQuitacao? p, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Quitacao(await casos.DesfazerUltimaQuitacaoAsync(id, p?.Operacao, ct)))));

        grupo.MapPost("{id:guid}/excluir", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.ExcluirAsync(id, ct);
                return Results.NoContent();
            }));

        grupo.MapGet("parcelamentos/{id:guid}", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(new RespostaDasParcelas([.. (await casos.ListarParcelasAsync(id, ct)).Select(Converter)]))));

        grupo.MapPost("parcelamentos/{id:guid}", (Guid id, PedidoDeAcerto? p, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.EditarParcelamentoAsync(id, Dados(p), ct);
                return Results.NoContent();
            }));

        grupo.MapPost("parcelamentos/{id:guid}/quitar", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.QuitarParcelamentoAsync(id, ct);
                return Results.NoContent();
            }));

        grupo.MapPost("parcelamentos/{id:guid}/entradas", (Guid id, PedidoDePagamentoDeAcerto? p, HttpContext http, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var chave = http.Request.Headers["Idempotency-Key"].ToString();
                await casos.RegistrarEntradaAsync(id, new DadosDoPagamento(p?.Valor, p?.Data, p?.Observacao), chave.Length == 0 ? null : chave, ct);
                return Results.StatusCode(StatusCodes.Status201Created);
            }));

        grupo.MapGet("parcelamentos/{id:guid}/ultima-quitacao", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Quitacao(await casos.UltimaQuitacaoAsync(id, ct)))));

        grupo.MapPost("parcelamentos/{id:guid}/desfazer-quitacao", (Guid id, PedidoParaDesfazerQuitacao? p, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(Quitacao(await casos.DesfazerUltimaQuitacaoAsync(id, p?.Operacao, ct)))));

        grupo.MapPost("parcelamentos/{id:guid}/excluir", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.ExcluirParcelamentoAsync(id, ct);
                return Results.NoContent();
            }));

        return rotas;
    }

    private static DadosDoAcerto Dados(PedidoDeAcerto? p) => new(p?.Tipo, p?.Nome, p?.Descricao, p?.Data, p?.Categoria, p?.Valor, p?.ChavePix, p?.Parcelas, p?.Frequencia, p?.IntervaloDias, p?.Entrada);

    private static RespostaDaQuitacao Quitacao(QuitacaoDesfazivel? q) => q is null ? new(false) : new(true, D(q.Valor), q.Operacao, q.Pagamentos);

    private static RespostaDeAcerto Converter(Acerto a) => new(
        a.Id, a.Conteudo.Tipo, a.Conteudo.Nome, a.Conteudo.Descricao, a.Conteudo.Data, a.Conteudo.Categoria, D(a.Conteudo.Valor), a.Conteudo.ChavePix,
        a.CriadoEm, a.AtualizadoEm, a.BaixadoEm,
        a.Parcela?.ParcelamentoId, a.Parcela?.Numero, a.Parcela?.Total, a.Parcela?.Baixadas,
        D(a.Pago), D(a.Restante), a.Parcela?.Frequencia, a.Parcela?.IntervaloDias,
        a.Compromisso is { } c ? new RespostaDoCompromisso(D(c.Total), D(c.Pago), D(c.Restante), c.Parcelas, c.Quitadas) : null);

    private static string D(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    private static async Task<IResult> ExecutarAsync(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (AtorNaoIdentificadoException)
        {
            return Results.Unauthorized();
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "acerto_invalido", campo = e.Campo.ToLowerInvariant() });
        }
        catch (AcertoNaoEncontradoException)
        {
            return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (AcertoBaixadoException)
        {
            return Results.Json(new { erro = "acerto_baixado" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (ValorAcimaDoRestanteException)
        {
            return Results.Json(new { erro = "acerto_acima_do_restante" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (ValorAbaixoDoPagoException)
        {
            return Results.Json(new { erro = "acerto_abaixo_do_pago" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (PagamentoJaCanceladoException)
        {
            return Results.Json(new { erro = "ja_estornada" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (AcertoEmAbertoException)
        {
            return Results.Json(new { erro = "acerto_em_aberto" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (QuitacaoNaoDesfazivelException)
        {
            return Results.Json(new { erro = "quitacao_nao_desfazivel" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (QuitacaoMudouException)
        {
            return Results.Json(new { erro = "quitacao_mudou" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            // Só o tipo: a mensagem de uma falha de banco poderia conter dados pessoais.
            logs.CreateLogger(typeof(EndpointsDeAcertos)).LogError("Falha ao processar um acerto ({TipoDaFalha}).", falha.GetType().Name);
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
