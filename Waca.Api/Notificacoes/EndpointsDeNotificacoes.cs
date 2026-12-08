using Waca.Application.Comum;
using Waca.Application.Notificacoes;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Notificacoes;

public sealed record PedidoDePreferencias(IReadOnlyList<string>? Desligadas);

public sealed record RespostaDePreferencias(IReadOnlyList<string> Desligadas);

/// <summary>Central da própria pessoa (<c>/api/notificacoes</c>). A identidade vem sempre da sessão.</summary>
public static class EndpointsDeNotificacoes
{
    public static WebApplicationBuilder AdicionarNotificacoesWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioDeNotificacoes, RepositorioDeNotificacoes>();
        builder.Services.AddScoped<NotificacoesCasosDeUso>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearNotificacoes(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/notificacoes").RequireAuthorization();

        grupo.MapGet("", (NotificacoesCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(await casos.ListarAsync(ct))));

        grupo.MapPost("lidas", (NotificacoesCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.MarcarLidoAsync(null, ct);
                return Results.NoContent();
            }));

        // Aviso de outra pessoa ou inexistente: nada muda e a resposta é "não encontrado".
        grupo.MapPost("{id:guid}/lida", (Guid id, NotificacoesCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                return await casos.MarcarLidoAsync(id, ct) ? Results.NoContent() : Results.NotFound();
            }));

        grupo.MapGet("preferencias", (NotificacoesCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(new RespostaDePreferencias(await casos.DesligadasAsync(ct)))));

        grupo.MapPost("preferencias", (PedidoDePreferencias? p, NotificacoesCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.SalvarDesligadasAsync(p?.Desligadas, ct);
                return Results.NoContent();
            }));

        return rotas;
    }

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
        catch (EntradaInvalidaException)
        {
            return Results.BadRequest(new { erro = "preferencia_invalida" });
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            logs.CreateLogger("Waca.Notificacoes").LogError(falha, "Falha nas notificações.");
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
