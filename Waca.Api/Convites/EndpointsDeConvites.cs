using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Infrastructure.Persistencia.Repositorios;

namespace Waca.Api.Convites;

/// <summary>Pedido de convite. A cota é um texto decimal com ponto (por exemplo, "150.00").</summary>
public sealed record PedidoDeConvite(string? Nome, string? Email, string? Cota);

/// <summary>Convite devolvido ao organizador. Estado: pendente, expirado ou revogado.</summary>
public sealed record RespostaDeConvite(Guid Id, string Nome, string Email, string Cota, string Estado, DateTimeOffset CriadoEm, DateTimeOffset ExpiraEm);

public sealed record RespostaDaListaDeConvites(IReadOnlyList<RespostaDeConvite> Itens);

/// <summary>Convite pendente visto pelo convidado: só o nome da vaquinha, a cota proposta e a validade.</summary>
public sealed record RespostaDeConviteRecebido(Guid Id, string NomeDaVaquinha, string Cota, DateTimeOffset ExpiraEm);

public sealed record RespostaDosConvitesRecebidos(IReadOnlyList<RespostaDeConviteRecebido> Itens);

/// <summary>Participação vista pela própria pessoa: só a própria cota.</summary>
public sealed record RespostaDeParticipacao(Guid VaquinhaId, string NomeDaVaquinha, string Cota, DateTimeOffset AtivadaEm);

/// <summary>Visão do participante (DEC-018): a própria cota, o total do grupo e só os nomes de quem participa.</summary>
public sealed record RespostaDaVisaoDoParticipante(
    Guid VaquinhaId,
    string NomeDaVaquinha,
    string MinhaCota,
    DateTimeOffset AtivadaEm,
    string TotalCombinado,
    IReadOnlyList<string> Participantes,
    string MeuPago);

public sealed record RespostaDasParticipacoes(IReadOnlyList<RespostaDeParticipacao> Itens);

/// <summary>Participante visto pelo organizador.</summary>
public sealed record RespostaDeParticipante(Guid Id, string Nome, string Email, string Cota, DateTimeOffset AtivadoEm, bool Administrador);

public sealed record RespostaDosParticipantes(IReadOnlyList<RespostaDeParticipante> Itens, string TotalCombinado);

/// <summary>Convites individuais do organizador (<c>/api/vaquinhas/{id}/convites</c>). Só emissão, listagem e revogação.</summary>
public static class EndpointsDeConvites
{
    public static WebApplicationBuilder AdicionarConvitesWaca(this WebApplicationBuilder builder)
    {
        var opcoes = builder.Configuration.GetSection("Waca:Convites").Get<OpcoesDeConvites>() ?? new();
        opcoes.Validar();

        var servicos = builder.Services;
        servicos.AddSingleton(opcoes);
        servicos.AddScoped<IRepositorioConvites, RepositorioConvites>();
        servicos.AddScoped<IConsultaDeContas, Waca.Infrastructure.Identidade.ConsultaDeContas>();
        servicos.AddScoped<ConvidarParticipante>();
        servicos.AddScoped<ListarConvitesDaVaquinha>();
        servicos.AddScoped<RevogarConvite>();
        servicos.AddScoped<IRepositorioParticipacoes, RepositorioParticipacoes>();
        servicos.AddScoped<ListarConvitesRecebidos>();
        servicos.AddScoped<AceitarConvite>();
        servicos.AddScoped<RecusarConvite>();
        servicos.AddScoped<ListarParticipantesDaVaquinha>();
        servicos.AddScoped<ListarMinhasParticipacoes>();
        servicos.AddScoped<ConsultarParticipacao>();
        return builder;
    }

    public static IEndpointRouteBuilder MapearConvites(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/vaquinhas/{vaquinhaId:guid}/convites").RequireAuthorization();

        grupo.MapPost("", EmitirAsync);
        grupo.MapGet("", ListarAsync);
        grupo.MapPost("{conviteId:guid}/revogar", RevogarAsync);

        // Organizador: participantes ativos e total combinado (soma das cotas ativas, D-07).
        rotas.MapGet("/api/vaquinhas/{vaquinhaId:guid}/participantes", ParticipantesAsync).RequireAuthorization();

        // Convidado: só o que é dele. A identidade (e o e-mail verificado por código) vem sempre da sessão.
        var convidado = rotas.MapGroup("/api/convites").RequireAuthorization();
        convidado.MapGet("recebidos", RecebidosAsync);
        convidado.MapPost("{conviteId:guid}/aceitar", AceitarAsync);
        convidado.MapPost("{conviteId:guid}/recusar", RecusarAsync);
        rotas.MapGet("/api/participacoes/minhas", MinhasParticipacoesAsync).RequireAuthorization();
        rotas.MapGet("/api/participacoes/{vaquinhaId:guid}", ParticipacaoAsync).RequireAuthorization();

        return rotas;
    }

    internal static async Task<IResult> EmitirAsync(Guid vaquinhaId, PedidoDeConvite? pedido, ConvidarParticipante convidar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var convite = await convidar.ExecutarAsync(new ConvidarParticipanteComando(vaquinhaId, pedido?.Nome, pedido?.Email, pedido?.Cota), cancellationToken);
            return Results.Json(Converter(convite), statusCode: StatusCodes.Status201Created);
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> ListarAsync(Guid vaquinhaId, ListarConvitesDaVaquinha listar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var convites = await listar.ExecutarAsync(vaquinhaId, cancellationToken);
            return Results.Ok(new RespostaDaListaDeConvites([.. convites.Select(Converter)]));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> RevogarAsync(Guid vaquinhaId, Guid conviteId, RevogarConvite revogar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            await revogar.ExecutarAsync(vaquinhaId, conviteId, cancellationToken);
            return Results.NoContent();
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> ParticipantesAsync(Guid vaquinhaId, ListarParticipantesDaVaquinha listar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var r = await listar.ExecutarAsync(vaquinhaId, cancellationToken);
            return Results.Ok(new RespostaDosParticipantes([.. r.Itens.Select(p => new RespostaDeParticipante(p.Id, p.Nome, ContaSemEmail.Visivel(p.Email), Dinheiro(p.Cota), p.AtivadoEm, p.Administrador))], Dinheiro(r.TotalCombinado)));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> RecebidosAsync(ListarConvitesRecebidos listar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var itens = await listar.ExecutarAsync(cancellationToken);
            return Results.Ok(new RespostaDosConvitesRecebidos([.. itens.Select(c => new RespostaDeConviteRecebido(c.Id, c.NomeDaVaquinha, Dinheiro(c.Cota), c.ExpiraEm))]));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> AceitarAsync(Guid conviteId, AceitarConvite aceitar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var p = await aceitar.ExecutarAsync(conviteId, cancellationToken);
            return Results.Ok(new RespostaDeParticipacao(p.VaquinhaId, p.NomeDaVaquinha, Dinheiro(p.Cota), p.AtivadaEm));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> RecusarAsync(Guid conviteId, RecusarConvite recusar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            await recusar.ExecutarAsync(conviteId, cancellationToken);
            return Results.NoContent();
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> MinhasParticipacoesAsync(ListarMinhasParticipacoes listar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var itens = await listar.ExecutarAsync(cancellationToken);
            return Results.Ok(new RespostaDasParticipacoes([.. itens.Select(p => new RespostaDeParticipacao(p.VaquinhaId, p.NomeDaVaquinha, Dinheiro(p.Cota), p.AtivadaEm))]));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    internal static async Task<IResult> ParticipacaoAsync(Guid vaquinhaId, ConsultarParticipacao consultar, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            var v = await consultar.ExecutarAsync(vaquinhaId, cancellationToken);
            return Results.Ok(new RespostaDaVisaoDoParticipante(v.VaquinhaId, v.NomeDaVaquinha, Dinheiro(v.MinhaCota), v.AtivadaEm, Dinheiro(v.TotalCombinado), v.NomesDosParticipantes, Dinheiro(v.MeuPago)));
        }
        catch (Exception falha) when (falha is not OperationCanceledException)
        {
            return Traduzir(falha, logs);
        }
    }

    private static string Dinheiro(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static RespostaDeConvite Converter(ConviteResumo c) => new(
        c.Id,
        c.Nome,
        ContaSemEmail.Visivel(c.Email),
        c.Cota.ToString("0.00", CultureInfo.InvariantCulture),
        c.Estado.ToString().ToLowerInvariant(),
        c.CriadoEm,
        c.ExpiraEm);

    /// <summary>Erros da Application para HTTP, sem detalhes internos na resposta e sem dados pessoais no log.</summary>
    private static IResult Traduzir(Exception falha, ILoggerFactory logs)
    {
        switch (falha)
        {
            case AtorNaoIdentificadoException:
                return Results.Unauthorized();
            case VaquinhaNaoEncontradaException:
                return Results.Json(new { erro = "nao_encontrada" }, statusCode: StatusCodes.Status404NotFound);
            case ConviteNaoEncontradoException:
                return Results.Json(new { erro = "convite_nao_encontrado" }, statusCode: StatusCodes.Status404NotFound);
            case EntradaInvalidaException entrada:
                return Results.BadRequest(new { erro = "convite_invalido", campo = entrada.Campo.ToLowerInvariant() });
            case ConvitePendenteExistenteException:
                return Results.Json(new { erro = "convite_pendente_existente" }, statusCode: StatusCodes.Status409Conflict);
            case UsuarioNaoCadastradoException:
                return Results.Json(new { erro = "usuario_nao_cadastrado" }, statusCode: StatusCodes.Status409Conflict);
            case ConviteNaoPendenteException:
                return Results.Json(new { erro = "convite_nao_pendente" }, statusCode: StatusCodes.Status409Conflict);
            case ParticipacaoJaExisteException:
                return Results.Json(new { erro = "participacao_ja_existe" }, statusCode: StatusCodes.Status409Conflict);
            case OrganizadorNaoPodeAceitarException:
                return Results.Json(new { erro = "organizador_nao_aceita" }, statusCode: StatusCodes.Status409Conflict);
            case ConviteExpiradoException:
                return Results.Json(new { erro = "convite_expirado" }, statusCode: StatusCodes.Status409Conflict);
            default:
                logs.CreateLogger(typeof(EndpointsDeConvites)).LogError(falha, "Falha ao processar convites ({TipoDaFalha}).", falha.GetType().Name);
                return Results.Json(new { erro = "falha_interna" }, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
