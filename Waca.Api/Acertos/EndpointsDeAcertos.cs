using System.Globalization;
using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Acertos;

/// <summary>Valor em texto decimal com ponto; dono e instantes nunca vêm do cliente.</summary>
public sealed record PedidoDeAcerto(string? Tipo, string? Nome, string? Descricao, DateOnly? Data, string? Categoria, string? Valor, string? ChavePix, int? Parcelas = null)
{
    public override string ToString() => nameof(PedidoDeAcerto);
}

public sealed record RespostaDeAcerto(
    Guid Id, string Tipo, string Nome, string Descricao, DateOnly Data, string Categoria, string Valor, string? ChavePix,
    DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, DateTimeOffset? BaixadoEm,
    Guid? ParcelamentoId = null, int? Parcela = null, int? Parcelas = null, int? ParcelasBaixadas = null)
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

        grupo.MapGet("", (string? filtro, int? pagina, int? tamanho, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var (p, totais) = await casos.ListarAsync(filtro, Paginacao.De(pagina, tamanho), ct);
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

        grupo.MapPost("parcelamentos/{id:guid}/excluir", (Guid id, MeusAcertos casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.ExcluirParcelamentoAsync(id, ct);
                return Results.NoContent();
            }));

        return rotas;
    }

    private static DadosDoAcerto Dados(PedidoDeAcerto? p) => new(p?.Tipo, p?.Nome, p?.Descricao, p?.Data, p?.Categoria, p?.Valor, p?.ChavePix, p?.Parcelas);

    private static RespostaDeAcerto Converter(Acerto a) => new(
        a.Id, a.Conteudo.Tipo, a.Conteudo.Nome, a.Conteudo.Descricao, a.Conteudo.Data, a.Conteudo.Categoria, D(a.Conteudo.Valor), a.Conteudo.ChavePix,
        a.CriadoEm, a.AtualizadoEm, a.BaixadoEm,
        a.Parcela?.ParcelamentoId, a.Parcela?.Numero, a.Parcela?.Total, a.Parcela?.Baixadas);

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
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            // Só o tipo: a mensagem de uma falha de banco poderia conter dados pessoais.
            logs.CreateLogger(typeof(EndpointsDeAcertos)).LogError("Falha ao processar um acerto ({TipoDaFalha}).", falha.GetType().Name);
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
