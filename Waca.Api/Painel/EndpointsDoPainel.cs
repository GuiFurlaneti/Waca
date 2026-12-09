using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Painel;
using Waca.Application.Rats;

namespace Waca.Api.Painel;

public sealed record RespostaDeGrupoNoPainel(Guid Id, string Nome, string Tipo, string Saldo, string Gasto, bool SouCriador);

public sealed record RespostaDeGasto(string Descricao, string Grupo, string Valor, DateOnly Data, string Categoria);

public sealed record RespostaDeCategoria(string Categoria, string Valor);

public sealed record RespostaDeMovimento(DateTimeOffset Quando, Guid GrupoId, string Grupo, string Descricao, string Efeito);

public sealed record RespostaDePonto(DateOnly Data, string Saldo);

public sealed record RespostaDeOrigem(string Origem, string AReceber, string APagar);

public sealed record RespostaDeVencimento(Guid Id, string Tipo, string Nome, string Descricao, DateOnly Data, string Valor, int? Parcela = null, int? Parcelas = null);

public sealed record RespostaDosAcertosNoPainel(string AReceber, string APagar, bool Tem, DateOnly Hoje, DateOnly Ate, IReadOnlyList<RespostaDeVencimento> Vencimentos);

public sealed record RespostaDoPainel(
    string Saldo,
    string AReceber,
    string APagar,
    string Pago,
    IReadOnlyList<RespostaDeCategoria> Categorias,
    IReadOnlyList<RespostaDeGrupoNoPainel> Grupos,
    IReadOnlyList<RespostaDeGrupoNoPainel> TodosOsGrupos,
    IReadOnlyList<RespostaDeGasto> PrincipaisGastos,
    IReadOnlyList<RespostaDeMovimento> Movimentos,
    IReadOnlyList<RespostaDePonto> Evolucao,
    IReadOnlyList<RespostaDeOrigem> Origens,
    RespostaDosAcertosNoPainel Acertos);

/// <summary>Painel da própria pessoa (<c>GET /api/painel?grupo=…</c>).</summary>
public static class EndpointsDoPainel
{
    public static IEndpointRouteBuilder MapearPainel(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/api/painel", async (Guid? grupo, string? origem, ConsultarPainel consultar, ILoggerFactory logs, CancellationToken ct) =>
        {
            try
            {
                var p = await consultar.ExecutarAsync(grupo, ct, origem);
                return Results.Ok(new RespostaDoPainel(
                    D(p.Saldo), D(p.AReceber), D(p.APagar), D(p.Pago),
                    [.. p.Categorias.Select(c => new RespostaDeCategoria(c.Categoria, D(c.Valor)))],
                    [.. p.Grupos.Select(Grupo)],
                    [.. p.TodosOsGrupos.Select(Grupo)],
                    [.. p.PrincipaisGastos.Select(g => new RespostaDeGasto(g.Descricao, g.Grupo, D(g.Valor), g.Data, g.Categoria))],
                    [.. p.Movimentos.Select(m => new RespostaDeMovimento(m.Quando, m.GrupoId, m.Grupo, m.Descricao, D(m.Efeito)))],
                    [.. p.Evolucao.Select(e => new RespostaDePonto(e.Data, D(e.Saldo)))],
                    [.. p.Origens.Select(o => new RespostaDeOrigem(o.Origem, D(o.AReceber), D(o.APagar)))],
                    new RespostaDosAcertosNoPainel(D(p.Acertos.AReceber), D(p.Acertos.APagar), p.Acertos.Tem, p.Acertos.Hoje, p.Acertos.Ate,
                        [.. p.Acertos.Vencimentos.Select(a => new RespostaDeVencimento(a.Id, a.Conteudo.Tipo, a.Conteudo.Nome, a.Conteudo.Descricao, a.Conteudo.Data, D(a.Restante), a.Parcela?.Numero, a.Parcela?.Total))])));
            }
            catch (AtorNaoIdentificadoException)
            {
                return Results.Unauthorized();
            }
            catch (EntradaInvalidaException)
            {
                return Results.BadRequest(new { erro = "origem_invalida" });
            }
            catch (RatsNaoEncontradoException)
            {
                return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
            }
            catch (Exception falha) when (falha is not OperationCanceledException)
            {
                logs.CreateLogger(typeof(EndpointsDoPainel)).LogError("Falha ao montar o painel ({TipoDaFalha}).", falha.GetType().Name);
                return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
            }
        }).RequireAuthorization();
        return rotas;
    }

    private static RespostaDeGrupoNoPainel Grupo(GrupoNoPainel g) => new(g.Id, g.Nome, g.Tipo, D(g.Saldo), D(g.Gasto), g.SouCriador);

    private static string D(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
}
