using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Grupos;
using Waca.Application.Perfis;
using Waca.Application.Waquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Waquinhas;

public sealed record PedidoDeDescricao(string? Descricao);

/// <summary>Imagem em Base64; <see cref="Remover"/> apaga a atual.</summary>
public sealed record PedidoDeImagem(string? Conteudo, bool Remover)
{
    public override string ToString() => nameof(PedidoDeImagem);
}

public sealed record RespostaDeCartao(
    Guid Id,
    string Nome,
    string? Descricao,
    bool TemImagem,
    bool SouOrganizador,
    string Situacao,
    string Arrecadado,
    string TotalCombinado,
    int Participantes,
    string? MinhaCota,
    string? APagar,
    DateTimeOffset CriadaEm);

public sealed record RespostaDosCartoes(IReadOnlyList<RespostaDeCartao> Itens);

public sealed record RespostaDeChaveDoMembro(string Tipo, string Valor);

public sealed record RespostaDaCotaDoMembro(string Cota, string Pago, string Restante);

public sealed record RespostaDeMembro(Guid PessoaId, string Nome, bool Organizador, bool SouEu, bool TemFoto, IReadOnlyList<RespostaDeChaveDoMembro> ChavesPix,
    RespostaDaCotaDoMembro? Cota, bool Administrador, string? Falta);

public sealed record RespostaDosMembros(IReadOnlyList<RespostaDeMembro> Itens);

public sealed record RespostaDosDetalhes(string? Descricao, bool TemImagem);

/// <summary>Waquinhas vistas por quem faz parte delas (<c>/api/waquinhas</c>).</summary>
public static class EndpointsDeWaquinhas
{
    public static WebApplicationBuilder AdicionarWaquinhasWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioWaquinhas, RepositorioWaquinhas>();
        builder.Services.AddScoped<WaquinhasCasosDeUso>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearWaquinhas(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/waquinhas").RequireAuthorization();

        grupo.MapGet("", (WaquinhasCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(new RespostaDosCartoes(
            [
                .. (await casos.ListarAsync(ct)).Select(c => new RespostaDeCartao(
                    c.Id, c.Nome, c.Descricao, c.TemImagem, c.SouOrganizador, c.Situacao, Dinheiro(c.Arrecadado), Dinheiro(c.TotalCombinado),
                    c.Participantes, c.MinhaCota is { } m ? Dinheiro(m) : null, c.APagar is { } a ? Dinheiro(a) : null, c.CriadaEm)),
            ]))));

        grupo.MapGet("{id:guid}/detalhes", (Guid id, WaquinhasCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                var d = await casos.ObterDetalhesAsync(id, ct);
                return Results.Ok(new RespostaDosDetalhes(d.Descricao, d.TipoDaImagem is not null));
            }));

        grupo.MapPost("{id:guid}/descricao", (Guid id, PedidoDeDescricao? p, WaquinhasCasosDeUso casos, EdicaoDeGrupoCasosDeUso auditoria, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.DefinirDescricaoAsync(id, p?.Descricao, ct);
                await auditoria.AnotarAsync(TipoDeGrupo.Waquinha, id, "Descrição alterada", ct);
                return Results.NoContent();
            }));

        grupo.MapPost("{id:guid}/imagem", (Guid id, PedidoDeImagem? p, WaquinhasCasosDeUso casos, EdicaoDeGrupoCasosDeUso auditoria, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () =>
            {
                await casos.DefinirImagemAsync(id, Decodificar(p?.Conteudo), p?.Remover == true, ct);
                await auditoria.AnotarAsync(TipoDeGrupo.Waquinha, id, p?.Remover == true ? "Imagem removida" : "Imagem alterada", ct);
                return Results.NoContent();
            }));

        grupo.MapGet("{id:guid}/imagem", (Guid id, HttpContext http, WaquinhasCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Arquivo(http, await casos.ObterImagemAsync(id, ct))));

        grupo.MapGet("{id:guid}/membros", (Guid id, WaquinhasCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Results.Ok(new RespostaDosMembros(
            [
                .. (await casos.ListarMembrosAsync(id, ct)).Select(m => new RespostaDeMembro(
                    m.PessoaId, m.Nome, m.Organizador, m.SouEu, m.TemFoto,
                    [.. m.ChavesPix.Select(c => new RespostaDeChaveDoMembro(c.Tipo.ToString().ToLowerInvariant(), c.Valor))],
                    m.Cota is { } q ? new RespostaDaCotaDoMembro(Dinheiro(q.Cota), Dinheiro(q.Pago), Dinheiro(q.Restante)) : null,
                    m.Administrador, m.Falta is { } f ? Dinheiro(f) : null)),
            ]))));

        grupo.MapGet("{id:guid}/membros/{membroId:guid}/foto", (Guid id, Guid membroId, HttpContext http, WaquinhasCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
            ExecutarAsync(logs, async () => Arquivo(http, await casos.ObterFotoDeMembroAsync(id, membroId, ct))));

        return rotas;
    }

    private static IResult Arquivo(HttpContext http, Foto? foto)
    {
        if (foto is null)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.Bytes(foto.Conteudo, foto.Tipo);
    }

    private static byte[]? Decodificar(string? texto)
    {
        if (string.IsNullOrEmpty(texto) || texto.Length > 1_500_000)
        {
            return null;
        }

        var destino = new byte[texto.Length * 3 / 4 + 3];
        return Convert.TryFromBase64String(texto, destino, out var lidos) ? destino[..lidos] : null;
    }

    private static string Dinheiro(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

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
        catch (VaquinhaNaoEncontradaException)
        {
            return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "waquinha_invalida", campo = e.Campo.ToLowerInvariant() });
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            var causa = falha.GetBaseException();
            logs.CreateLogger(typeof(EndpointsDeWaquinhas)).LogError("Falha ao processar Waquinhas ({TipoDaFalha}; causa {TipoDaCausa}; banco {EstadoDoBanco}).",
                falha.GetType().Name, causa.GetType().Name, (causa as System.Data.Common.DbException)?.SqlState ?? "-");
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
