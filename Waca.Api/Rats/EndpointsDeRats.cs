using System.Globalization;
using System.Text.RegularExpressions;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Rats;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Rats;

public sealed record PedidoDeRats(string? Nome, string? Descricao, bool SomenteCriadorRegistra = false);

public sealed record PedidoDeConviteRats(string? Email)
{
    public override string ToString() => nameof(PedidoDeConviteRats);
}

public sealed record PedidoDeDespesa(string? Descricao, string? Valor, Guid? PagadorId, DateOnly? Data, Guid[]? Participantes, string? Observacao, string? Justificativa, string? Categoria = null);

public sealed record PedidoDeEstorno(string? Justificativa);

public sealed record RespostaDeResumoRats(Guid Id, string Nome, string? Descricao, int Membros, string MeuSaldo, string TotalDeDespesas, DateTimeOffset CriadoEm);

public sealed record RespostaDosRats(IReadOnlyList<RespostaDeResumoRats> Itens);

public sealed record RespostaDeConviteDeRats(Guid Id, string NomeDoRats, DateTimeOffset CriadoEm);

public sealed record RespostaDosConvitesDeRats(IReadOnlyList<RespostaDeConviteDeRats> Itens);

public sealed record RespostaDeConviteAcompanhado(Guid Id, string Nome, string Estado, DateTimeOffset CriadoEm);

public sealed record RespostaDosConvitesAcompanhados(IReadOnlyList<RespostaDeConviteAcompanhado> Itens);

public sealed record RespostaDePixDoRats(string Tipo, string Valor);

public sealed record RespostaDeMembroDoRats(Guid PessoaId, string Nome, bool SouEu, string Saldo, bool TemFoto, IReadOnlyList<RespostaDePixDoRats> ChavesPix, bool Administrador);

public sealed record RespostaDeSugestao(Guid De, Guid Para, string Valor);

public sealed record RespostaDeParcela(Guid PessoaId, string Valor);

public sealed record RespostaDeLancamento(Guid PessoaId, string Variacao, string SaldoAnterior, string SaldoDepois);

public sealed record RespostaDeOperacao(
    Guid Id,
    string Tipo,
    Guid AutorId,
    DateTimeOffset CriadaEm,
    string? Descricao,
    string Valor,
    Guid? De,
    Guid? Para,
    DateOnly? Data,
    string? Observacao,
    string? Justificativa,
    Guid? EstornaId,
    bool Estornada,
    IReadOnlyList<RespostaDeParcela> Parcelas,
    IReadOnlyList<RespostaDeLancamento> Lancamentos,
    string? Categoria);

public sealed record RespostaDoRats(
    Guid Id,
    string Nome,
    string? Descricao,
    IReadOnlyList<RespostaDeMembroDoRats> Membros,
    IReadOnlyList<RespostaDeSugestao> Sugestoes,
    bool SouCriador,
    bool SomenteCriadorRegistra,
    Guid CriadorId,
    string TotalDeDespesas,
    string MinhaParte,
    string JaAdiantei,
    IReadOnlyList<Guid> Pagadores);

/// <summary>Rats (<c>/api/rats</c>): despesas compartilhadas com livro-razão imutável.</summary>
public static partial class EndpointsDeRats
{
    public static WebApplicationBuilder AdicionarRatsWaca(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IRepositorioRats, RepositorioRats>();
        builder.Services.AddScoped<ILocalizadorDeContas, LocalizadorDeContas>();
        builder.Services.AddScoped<RatsCasosDeUso>();
        builder.Services.AddScoped<Waca.Application.Grupos.AcompanharConvitesDeRats>();
        builder.Services.AddScoped<Waca.Application.Painel.ConsultarPainel>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearRats(this IEndpointRouteBuilder rotas)
    {
        var g = rotas.MapGroup("/api/rats").RequireAuthorization();

        g.MapGet("", (RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(new RespostaDosRats([.. (await c.ListarAsync(ct)).Select(r => new RespostaDeResumoRats(r.Id, r.Nome, r.Descricao, r.Membros, D(r.MeuSaldo), D(r.TotalDeDespesas), r.CriadoEm))]))));

        g.MapPost("", (PedidoDeRats? p, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Json(new { id = await c.CriarAsync(p?.Nome, p?.Descricao, ct, p?.SomenteCriadorRegistra ?? false) }, statusCode: StatusCodes.Status201Created)));

        g.MapGet("convites", (RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(new RespostaDosConvitesDeRats([.. (await c.MeusConvitesAsync(ct)).Select(x => new RespostaDeConviteDeRats(x.Id, x.NomeDoRats, x.CriadoEm))]))));

        g.MapPost("convites/{conviteId:guid}/aceitar", (Guid conviteId, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.ResponderAsync(conviteId, true, ct))));
        g.MapPost("convites/{conviteId:guid}/recusar", (Guid conviteId, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.ResponderAsync(conviteId, false, ct))));

        g.MapGet("{id:guid}", (Guid id, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(Converter(await c.ObterAsync(id, ct)))));

        g.MapGet("{id:guid}/operacoes", (Guid id, string? busca, Guid? pessoa, DateOnly? de, DateOnly? ate, int? pagina, int? tamanho, Waca.Application.Grupos.GruposCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            var r = await c.OperacoesAsync(id, new Waca.Application.Grupos.FiltroDeOperacoes(busca, pessoa, de, ate), Waca.Application.Grupos.Paginacao.De(pagina, tamanho), ct);
            var porOperacao = r.Lancamentos.ToLookup(l => l.OperacaoId);
            return Results.Ok(Waca.Api.Grupos.EndpointsDeGrupos.Paginada(r.Operacoes, o => Resposta(o, porOperacao, r.Estornadas)));
        }));

        g.MapGet("{id:guid}/membros/{membroId:guid}/foto", (Guid id, Guid membroId, HttpContext http, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
        {
            if (await c.FotoDeMembroAsync(id, membroId, ct) is not { } foto)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, no-store";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(foto.Conteudo, foto.Tipo);
        }));

        g.MapGet("{id:guid}/convites", (Guid id, Waca.Application.Grupos.AcompanharConvitesDeRats c, ILoggerFactory logs, CancellationToken ct) => Executar(logs, async () =>
            Results.Ok(new RespostaDosConvitesAcompanhados([.. (await c.ExecutarAsync(id, ct)).Select(x => new RespostaDeConviteAcompanhado(x.Id, x.Nome, x.Estado, x.CriadoEm))]))));

        g.MapPost("{id:guid}/convites", (Guid id, PedidoDeConviteRats? p, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.ConvidarAsync(id, p?.Email, ct))));

        g.MapPost("{id:guid}/despesas", (Guid id, PedidoDeDespesa? p, HttpRequest http, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.RegistrarDespesaAsync(id, Dados(p), Chave(http), ct))));

        g.MapPost("{id:guid}/despesas/{despesaId:guid}/editar", (Guid id, Guid despesaId, PedidoDeDespesa? p, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.EditarDespesaAsync(id, despesaId, Dados(p), p?.Justificativa, ct))));

        g.MapPost("{id:guid}/operacoes/{operacaoId:guid}/estornar", (Guid id, Guid operacaoId, PedidoDeEstorno? p, RatsCasosDeUso c, ILoggerFactory logs, CancellationToken ct) =>
            Executar(logs, () => SemConteudo(c.EstornarAsync(id, operacaoId, p?.Justificativa, ct))));

        return rotas;
    }

    private static DadosDaDespesa Dados(PedidoDeDespesa? p) => new(p?.Descricao, p?.Valor, p?.PagadorId, p?.Data, p?.Participantes, p?.Observacao, p?.Categoria);

    /// <summary>Idempotency-Key opcional; formato inválido é recusado.</summary>
    private static string? Chave(HttpRequest http) =>
        !http.Headers.TryGetValue("Idempotency-Key", out var v) ? null
        : v.Count == 1 && v[0] is { } chave && ChaveValida().IsMatch(chave) ? chave
        : throw new EntradaInvalidaException("Chave", "Chave inválida.", new FormatException());

    private static async Task<IResult> SemConteudo(Task acao)
    {
        await acao;
        return Results.NoContent();
    }

    private static string D(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    private static RespostaDoRats Converter(VisaoDoRats v)
    {
        var despesas = RatsCasosDeUso.DespesasVigentes(v.Livro).ToList();
        var eu = v.Membros.First(m => m.SouEu).PessoaId;
        return new(
        v.Grupo.Id,
        v.Grupo.Nome,
        v.Grupo.Descricao,
        [.. v.Membros.Select(m => new RespostaDeMembroDoRats(m.PessoaId, m.Nome, m.SouEu, D(m.Saldo), m.TemFoto, [.. m.ChavesPix.Select(c => new RespostaDePixDoRats(c.Tipo.ToString().ToLowerInvariant(), c.Valor))], v.Grupo.Administra(m.PessoaId)))],
        [.. v.Sugestoes.Select(s => new RespostaDeSugestao(s.De, s.Para, D(s.Valor)))],
        v.Membros.Any(m => m.SouEu && v.Grupo.Administra(m.PessoaId)),
        v.Grupo.SomenteCriadorRegistra,
        v.Grupo.CriadoPor,
        D(despesas.Sum(o => o.Valor)),
        D(despesas.SelectMany(o => o.Parcelas).Where(p => p.PessoaId == eu).Sum(p => p.Valor)),
        D(despesas.Where(o => o.De == eu).Sum(o => o.Valor)),
        [.. despesas.Where(o => o.De is not null).Select(o => o.De!.Value).Distinct()]);
    }

    private static RespostaDeOperacao Resposta(Operacao o, ILookup<Guid, Lancamento> lancamentos, IReadOnlySet<Guid> estornadas) => new(
        o.Id, o.Tipo.ToString().ToLowerInvariant(), o.AutorId, o.CriadaEm, o.Descricao, D(o.Valor), o.De, o.Para, o.Data, o.Observacao,
        o.Justificativa, o.EstornaId, estornadas.Contains(o.Id),
        [.. o.Parcelas.Select(p => new RespostaDeParcela(p.PessoaId, D(p.Valor)))],
        [.. lancamentos[o.Id].Select(l => new RespostaDeLancamento(l.PessoaId, D(l.Variacao), D(l.SaldoAnterior), D(l.SaldoDepois)))],
        o.Categoria);

    private static async Task<IResult> Executar(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (AtorNaoIdentificadoException)
        {
            return Results.Unauthorized();
        }
        catch (RatsNaoEncontradoException)
        {
            return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
        }
        catch (EntradaInvalidaException e)
        {
            return Results.BadRequest(new { erro = "rats_invalido", campo = e.Campo.ToLowerInvariant() });
        }
        catch (UsuarioNaoCadastradoException)
        {
            return Results.Json(new { erro = "usuario_nao_cadastrado" }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (OperacaoRecusadaException e) when (e.Codigo == "sem_permissao")
        {
            return Results.Json(new { erro = e.Codigo }, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (OperacaoRecusadaException e)
        {
            return Results.Json(new { erro = e.Codigo }, statusCode: StatusCodes.Status409Conflict);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            logs.CreateLogger(typeof(EndpointsDeRats)).LogError("Falha ao processar o Rats ({TipoDaFalha}).", falha.GetType().Name);
            return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ChaveValida();
}
