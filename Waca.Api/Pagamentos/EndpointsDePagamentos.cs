using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Grupos;
using Waca.Application.Pagamentos;
using Waca.Domain.Participacoes;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Pagamentos;

/// <summary>Lançamento. Valor em texto decimal com ponto; quem registrou e quando nunca vêm do cliente.</summary>
public sealed record PedidoDeRegistro(Guid? ParticipacaoId, string? Valor, string? Titulo, DateOnly? Data, string? Categoria);

public sealed record RespostaDeRegistro(
    Guid Id,
    Guid ParticipacaoId,
    string Participante,
    string Valor,
    string Titulo,
    DateOnly Data,
    string Categoria,
    string RegistradoPor,
    DateTimeOffset RegistradoEm,
    DateTimeOffset? ExcluidoEm,
    bool Corrigido,
    bool EfetivadoPelaRegra,
    bool PossoAlterar,
    IReadOnlyList<RespostaDeVersaoAnterior> VersoesAnteriores,
    bool Substituido);

public sealed record RespostaDeVersaoAnterior(string Valor, string Titulo, DateOnly Data, string Categoria, string RegistradoPor, DateTimeOffset RegistradoEm);

public sealed record RespostaDeDestino(Guid ParticipacaoId, string Nome, string Disponivel);

public sealed record RespostaDosRegistros(bool SouCriador, bool SomenteCriadorRegistra, IReadOnlyList<RespostaDeDestino> PodeRegistrarPara, IReadOnlyList<RespostaDeRegistro> Itens, int Pagina, int Tamanho, int Total, int TotalDePaginas, string? Categoria, Guid? MinhaParticipacaoId);

/// <summary>Nova cota do participante, como texto decimal com ponto (por exemplo, "150.00").</summary>
public sealed record PedidoDeCota(string? Cota);

/// <summary>Resultado: alterada é falso quando a nova cota é igual à atual.</summary>
public sealed record RespostaDaCota(bool Alterada, string CotaAnterior, string Cota);

/// <summary>Pagamento. Estado: emAnalise, confirmado ou recusado.</summary>
public sealed record RespostaDePagamento(Guid Id, string Valor, string Estado, DateTimeOffset DeclaradoEm, DateTimeOffset? DecididoEm, string? Justificativa);

/// <summary>Situação financeira da própria participação (DEC-018: só os próprios valores).</summary>
public sealed record RespostaDosMeusPagamentos(string Cota, string Confirmado, string EmAnalise, string Disponivel, string Restante, IReadOnlyList<RespostaDePagamento> Itens);

/// <summary>Pagamento na fila do organizador, com o nome de quem o declarou.</summary>
public sealed record RespostaDePagamentoParaAnalise(RespostaDePagamento Pagamento, string Participante, string CotaDoParticipante);

/// <summary>Visão financeira da vaquinha para o organizador. O arrecadado soma só o confirmado.</summary>
public sealed record RespostaDosPagamentosDaVaquinha(IReadOnlyList<RespostaDePagamentoParaAnalise> Itens, string Arrecadado, string EmAnalise, string TotalCombinado);

/// <summary>Fato do histórico (tipo, instante, participante, valor da cota ou do pagamento e, na recusa, o motivo).</summary>
public sealed record RespostaDeEvento(string Tipo, DateTimeOffset Quando, string Participante, string? Valor, string? Motivo, string? ValorAnterior);

public sealed record RespostaDoHistorico(IReadOnlyList<RespostaDeEvento> Itens, int Pagina, int Tamanho, int Total, int TotalDePaginas);

/// <summary>Declaração e análise de pagamentos.</summary>
public static class EndpointsDePagamentos
{
    public static WebApplicationBuilder AdicionarPagamentosWaca(this WebApplicationBuilder builder)
    {
        var servicos = builder.Services;
        servicos.AddScoped<IRepositorioFinanceiro, RepositorioFinanceiro>();
        servicos.AddScoped<IRepositorioDeRegistros, RepositorioFinanceiro>();
        servicos.AddScoped<RegistrosDePagamento>();
        servicos.AddScoped<ConsultarMeusPagamentos>();
        servicos.AddScoped<ListarPagamentosDaVaquinha>();
        servicos.AddScoped<AlterarCotaDoParticipante>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearPagamentos(this IEndpointRouteBuilder rotas)
    {
        // Participante: só a própria participação. A identidade vem sempre da sessão.
        var participante = rotas.MapGroup("/api/participacoes/{vaquinhaId:guid}/pagamentos").RequireAuthorization();
        participante.MapGet("", MeusAsync);
        rotas.MapGet("/api/participacoes/{vaquinhaId:guid}/historico", MeuHistoricoAsync).RequireAuthorization();

        // Organizador: só a própria vaquinha.
        var organizador = rotas.MapGroup("/api/vaquinhas/{vaquinhaId:guid}/pagamentos").RequireAuthorization();
        organizador.MapGet("", ListarAsync);
        rotas.MapGet("/api/vaquinhas/{vaquinhaId:guid}/historico", HistoricoAsync).RequireAuthorization();

        // Lançamentos sem aprovação; a permissão é decidida no caso de uso conforme a configuração da Waquinha.
        var lancamentos = rotas.MapGroup("/api/waquinhas/{vaquinhaId:guid}/pagamentos").RequireAuthorization();
        lancamentos.MapGet("", (Guid vaquinhaId, string? busca, string? categoria, int? pagina, int? tamanho, RegistrosDePagamento casos, ILoggerFactory logs, CancellationToken ct) => Protegido(logs, async () =>
        {
            var v = await casos.ListarAsync(vaquinhaId, ct, busca, categoria, Paginacao.De(pagina, tamanho));
            return Results.Ok(new RespostaDosRegistros(
                v.SouCriador,
                v.SomenteCriadorRegistra,
                [.. v.PodeRegistrarPara.Select(p => new RespostaDeDestino(p.ParticipacaoId, p.Nome, Dinheiro(p.Disponivel)))],
                [.. v.Itens.Select(i => new RespostaDeRegistro(
                    i.Registro.Id, i.Registro.ParticipacaoId, i.Registro.Participante, Dinheiro(i.Registro.Valor), i.Registro.Titulo,
                    i.Registro.Data, i.Registro.Categoria, i.RegistradoPorNome, i.Registro.RegistradoEm, i.Registro.ExcluidoEm,
                    i.Registro.SubstituiId is not null, i.Registro.EfetivadoPelaRegra, i.PossoAlterar,
                    [.. i.VersoesAnteriores.Select(a => new RespostaDeVersaoAnterior(Dinheiro(a.Valor), a.Titulo, a.Data, a.Categoria, a.RegistradoPorNome, a.RegistradoEm))],
                    i.Substituido))],
                v.Pagina, v.Tamanho, v.Total, v.TotalDePaginas, v.Categoria, v.MinhaParticipacaoId));
        }));
        lancamentos.MapPost("", (Guid vaquinhaId, PedidoDeRegistro? p, HttpRequest http, RegistrosDePagamento casos, ILoggerFactory logs, CancellationToken ct) => Protegido(logs, async () =>
        {
            string? chave = http.Headers.TryGetValue("Idempotency-Key", out var v) && v.Count == 1 && v[0] is { Length: > 0 and <= 64 } k ? k : null;
            await casos.RegistrarAsync(vaquinhaId, Dados(p), chave, ct);
            return Results.StatusCode(StatusCodes.Status201Created);
        }));
        lancamentos.MapPost("{pagamentoId:guid}/editar", (Guid vaquinhaId, Guid pagamentoId, PedidoDeRegistro? p, RegistrosDePagamento casos, ILoggerFactory logs, CancellationToken ct) => Protegido(logs, async () =>
        {
            await casos.CorrigirAsync(vaquinhaId, pagamentoId, Dados(p), ct);
            return Results.NoContent();
        }));
        lancamentos.MapPost("{pagamentoId:guid}/excluir", (Guid vaquinhaId, Guid pagamentoId, RegistrosDePagamento casos, ILoggerFactory logs, CancellationToken ct) => Protegido(logs, async () =>
        {
            await casos.ExcluirAsync(vaquinhaId, pagamentoId, ct);
            return Results.NoContent();
        }));
        rotas.MapPost("/api/vaquinhas/{vaquinhaId:guid}/participantes/{participacaoId:guid}/cota", AlterarCotaAsync).RequireAuthorization();

        return rotas;
    }

    private static DadosDoRegistro Dados(PedidoDeRegistro? p) => new(p?.ParticipacaoId, p?.Valor, p?.Titulo, p?.Data, p?.Categoria);

    private static async Task<IResult> Protegido(ILoggerFactory logs, Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> MeusAsync(Guid vaquinhaId, ConsultarMeusPagamentos consultar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var m = await consultar.ExecutarAsync(vaquinhaId, cancellationToken);
            return Results.Ok(new RespostaDosMeusPagamentos(Dinheiro(m.Cota), Dinheiro(m.Confirmado), Dinheiro(m.EmAnalise), Dinheiro(m.Disponivel), Dinheiro(m.Restante), [.. m.Itens.Select(Converter)]));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> ListarAsync(Guid vaquinhaId, ListarPagamentosDaVaquinha listar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var r = await listar.ExecutarAsync(vaquinhaId, cancellationToken);
            return Results.Ok(new RespostaDosPagamentosDaVaquinha(
                [.. r.Itens.Select(i => new RespostaDePagamentoParaAnalise(Converter(i.Pagamento), i.Participante, Dinheiro(i.CotaDoParticipante)))],
                Dinheiro(r.Arrecadado),
                Dinheiro(r.EmAnalise),
                Dinheiro(r.TotalCombinado)));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static Task<IResult> HistoricoAsync(Guid vaquinhaId, int? pagina, int? tamanho, GruposCasosDeUso casos, ILoggerFactory logs, CancellationToken cancellationToken) =>
        PaginaDoHistoricoAsync(vaquinhaId, true, Paginacao.De(pagina, tamanho), casos, logs, cancellationToken);

    internal static Task<IResult> MeuHistoricoAsync(Guid vaquinhaId, int? pagina, int? tamanho, GruposCasosDeUso casos, ILoggerFactory logs, CancellationToken cancellationToken) =>
        PaginaDoHistoricoAsync(vaquinhaId, false, Paginacao.De(pagina, tamanho), casos, logs, cancellationToken);

    private static Task<IResult> PaginaDoHistoricoAsync(Guid vaquinhaId, bool comoOrganizador, Paginacao paginacao, GruposCasosDeUso casos, ILoggerFactory logs, CancellationToken ct) =>
        Protegido(logs, async () =>
        {
            var p = await casos.HistoricoAsync(vaquinhaId, comoOrganizador, paginacao, ct);
            return Results.Ok(new RespostaDoHistorico([.. p.Itens.Select(Evento)], p.Numero, p.Tamanho, p.Total, p.TotalDePaginas));
        });

    private static RespostaDeEvento Evento(EventoDoHistorico e) => new(e.Tipo, e.Quando, e.Participante, e.Valor is { } v ? Dinheiro(v) : null, e.Motivo, e.ValorAnterior is { } a ? Dinheiro(a) : null);

    internal static async Task<IResult> AlterarCotaAsync(Guid vaquinhaId, Guid participacaoId, PedidoDeCota? pedido, AlterarCotaDoParticipante alterar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var r = await alterar.ExecutarAsync(vaquinhaId, participacaoId, pedido?.Cota, cancellationToken);
            return Results.Ok(new RespostaDaCota(r.Alterada, Dinheiro(r.CotaAnterior), Dinheiro(r.Cota)));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    private static string Dinheiro(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static RespostaDePagamento Converter(PagamentoResumo p) => new(
        p.Id,
        Dinheiro(p.Valor),
        p.Status switch
        {
            StatusPagamento.AguardandoConfirmacao => "emAnalise",
            StatusPagamento.Confirmado => "confirmado",
            _ => "recusado",
        },
        p.DeclaradoEm,
        p.DecididoEm,
        p.Justificativa);

    /// <summary>Erros da Application para HTTP, sem detalhes internos na resposta e sem dados pessoais no log.</summary>
    private static IResult Traduzir(Exception falha, ILoggerFactory logs)
    {
        switch (falha)
        {
            case AtorNaoIdentificadoException:
                return Results.Unauthorized();
            case VaquinhaNaoEncontradaException:
                return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
            case PagamentoNaoEncontradoException:
                return Results.Json(new { erro = "pagamento_nao_encontrado" }, statusCode: StatusCodes.Status404NotFound);
            case EntradaInvalidaException entrada:
                return entrada.Campo == "Cota"
                    ? Results.BadRequest(new { erro = "cota_invalida" })
                    : Results.BadRequest(new { erro = "pagamento_invalido", campo = entrada.Campo.ToLowerInvariant() });
            case ParticipanteNaoEncontradoException:
                return Results.Json(new { erro = "participante_nao_encontrado" }, statusCode: StatusCodes.Status404NotFound);
            case CotaAbaixoDoComprometidoException:
                return Results.Json(new { erro = "cota_abaixo_do_comprometido" }, statusCode: StatusCodes.Status409Conflict);
            case SemPermissaoException:
                return Results.Json(new { erro = "sem_permissao" }, statusCode: StatusCodes.Status403Forbidden);
            case ValorExcedeDisponivelException:
                return Results.Json(new { erro = "valor_excede_disponivel" }, statusCode: StatusCodes.Status409Conflict);
            case PagamentoNaoPendenteException:
                return Results.Json(new { erro = "pagamento_nao_pendente" }, statusCode: StatusCodes.Status409Conflict);
            default:
                logs.CreateLogger(typeof(EndpointsDePagamentos)).LogError(falha, "Falha ao processar pagamentos ({TipoDaFalha}).", falha.GetType().Name);
                return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
