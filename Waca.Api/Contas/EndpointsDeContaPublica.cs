using System.Diagnostics;
using Waca.Api.Autenticacao;
using Waca.Infrastructure.Identidade.Contas;

namespace Waca.Api.Contas;

/// <summary>Formulário de cadastro. Só estes campos: papel, estado e identificadores são definidos pelo servidor.</summary>
public sealed record PedidoDeCadastro(
    string? Nome,
    string? Email,
    string? Senha,
    string? ConfirmacaoDaSenha,
    string? Cpf = null,
    string? Telefone = null,
    string? TipoDaChavePix = null,
    string? ChavePix = null)
{
    public override string ToString() => nameof(PedidoDeCadastro);
}

public sealed record PedidoPorEmail(string? Email)
{
    public override string ToString() => nameof(PedidoPorEmail);
}

/// <summary><c>Finalidade</c>: <c>confirmacao</c> ou <c>redefinicao</c>.</summary>
public sealed record PedidoDeSituacaoDoLink(string? Token, string? Finalidade)
{
    public override string ToString() => nameof(PedidoDeSituacaoDoLink);
}

public sealed record PedidoDeConfirmacaoDeEmail(string? Token, string? Senha)
{
    public override string ToString() => nameof(PedidoDeConfirmacaoDeEmail);
}

public sealed record PedidoDeRedefinicao(string? Token, string? NovaSenha, string? ConfirmacaoDaSenha)
{
    public override string ToString() => nameof(PedidoDeRedefinicao);
}

public sealed record PedidoDeAssociacaoDeEmail(string? Email, string? SenhaAtual)
{
    public override string ToString() => nameof(PedidoDeAssociacaoDeEmail);
}

/// <summary>
/// Endpoints públicos do ciclo da conta, em <c>/api/autenticacao</c>. Só existem quando a respectiva chave está ligada
/// (com ela desligada, a rota responde 404). Todos os POST exigem o token CSRF, como o restante da API.
/// </summary>
/// <remarks>
/// Cadastro, reenvio e "esqueci minha senha" respondem 202 com o mesmo corpo vazio exista ou não a conta, e levam
/// sempre pelo menos <see cref="TempoMinimo"/>, para a demora não revelar nada.
/// </remarks>
public static class EndpointsDeContaPublica
{
    public static readonly TimeSpan TempoMinimo = TimeSpan.FromMilliseconds(400);

    public static IEndpointRouteBuilder MapearContasPublicas(this IEndpointRouteBuilder rotas)
    {
        var acesso = rotas.ServiceProvider.GetRequiredService<OpcoesDeAcesso>();
        var grupo = rotas.MapGroup(EndpointsDeAutenticacao.Prefixo);

        grupo.MapGet("/recursos", () => Results.Ok(new { cadastroPublico = acesso.CadastroPublico, recuperacaoDeSenha = acesso.RecuperacaoDeSenha }))
            .AllowAnonymous()
            .RequireRateLimiting(ConfiguracaoDasContas.PoliticaDeConsulta);

        var publico = grupo.MapGroup(string.Empty)
            .AllowAnonymous()
            .RequireRateLimiting(ConfiguracaoDasContas.PoliticaPorIp)
            .AddEndpointFilter(LimiteGlobalAsync);

        // Endpoints que só agem com um token de 256 bits (e têm limite de tentativas por link) não enviam e-mail nem
        // criam conta: ficam no limite de consulta, para que abrir o link de novo ou errar a senha não esgote a cota
        // do IP usada pelo cadastro e pelos pedidos de e-mail.
        var porToken = grupo.MapGroup(string.Empty)
            .AllowAnonymous()
            .RequireRateLimiting(ConfiguracaoDasContas.PoliticaDeConsulta)
            .AddEndpointFilter(LimiteGlobalAsync);

        if (acesso.CadastroPublico)
        {
            publico.MapPost("/cadastro", CadastrarAsync);
            publico.MapPost("/confirmacao/reenviar", ReenviarAsync);
        }

        if (acesso.CadastroPublico || acesso.RecuperacaoDeSenha)
        {
            porToken.MapPost("/link", SituacaoDoLinkAsync);
            porToken.MapPost("/confirmacao", ConfirmarAsync);
        }

        if (acesso.RecuperacaoDeSenha)
        {
            publico.MapPost("/senha/esqueci", EsqueciAsync);
            porToken.MapPost("/senha/redefinir", RedefinirAsync);
            grupo.MapPost("/email", AssociarEmailAsync)
                .RequireAuthorization()
                .RequireRateLimiting(ConfiguracaoDasContas.PoliticaPorIp);
        }

        return rotas;
    }

    private static async ValueTask<object?> LimiteGlobalAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        if (!contexto.HttpContext.RequestServices.GetRequiredService<LimiteGlobalDasContas>().Permitir())
        {
            contexto.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointsDeContaPublica))
                .LogWarning("Limite global dos pedidos públicos de conta atingido.");
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        return await proximo(contexto);
    }

    internal static async Task<IResult> CadastrarAsync(PedidoDeCadastro? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        var inicio = Stopwatch.GetTimestamp();
        if (pedido is null)
        {
            return Results.BadRequest(new { erro = "cadastro_invalido", campo = "nome", motivo = "invalido" });
        }

        var recusa = await ciclo.CadastrarAsync(
            new NovoCadastro(pedido.Nome, pedido.Email, pedido.Senha, pedido.ConfirmacaoDaSenha, pedido.Cpf, pedido.Telefone, pedido.TipoDaChavePix, pedido.ChavePix),
            ct);
        await EsperarAsync(inicio, ct);
        return recusa is null
            ? Results.Accepted()
            : Results.BadRequest(new { erro = "cadastro_invalido", campo = recusa.Campo, motivo = recusa.Motivo });
    }

    internal static async Task<IResult> ReenviarAsync(PedidoPorEmail? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        var inicio = Stopwatch.GetTimestamp();
        var valido = await ciclo.ReenviarConfirmacaoAsync(pedido?.Email, ct);
        await EsperarAsync(inicio, ct);
        return valido ? Results.Accepted() : Results.BadRequest(new { erro = "email_invalido" });
    }

    internal static async Task<IResult> SituacaoDoLinkAsync(PedidoDeSituacaoDoLink? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        var finalidade = pedido?.Finalidade switch
        {
            "confirmacao" => FinalidadeDoToken.ConfirmacaoDeEmail,
            "redefinicao" => FinalidadeDoToken.RedefinicaoDeSenha,
            _ => null,
        };
        var situacao = finalidade is null ? SituacaoDoLink.Invalido : await ciclo.SituacaoAsync(pedido!.Token, finalidade, ct);
        return Results.Ok(new { situacao = situacao.ToString().ToLowerInvariant() });
    }

    internal static async Task<IResult> ConfirmarAsync(PedidoDeConfirmacaoDeEmail? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        var resultado = await ciclo.ConfirmarEmailAsync(pedido?.Token, pedido?.Senha, ct);
        return Resposta(resultado, null);
    }

    internal static async Task<IResult> EsqueciAsync(PedidoPorEmail? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        var inicio = Stopwatch.GetTimestamp();
        var valido = await ciclo.SolicitarRedefinicaoAsync(pedido?.Email, ct);
        await EsperarAsync(inicio, ct);
        return valido ? Results.Accepted() : Results.BadRequest(new { erro = "email_invalido" });
    }

    internal static async Task<IResult> RedefinirAsync(PedidoDeRedefinicao? pedido, CicloDaConta ciclo, CancellationToken ct)
    {
        if (pedido is null || !string.Equals(pedido.NovaSenha, pedido.ConfirmacaoDaSenha, StringComparison.Ordinal))
        {
            return Results.BadRequest(new { erro = "senha_recusada", motivo = "diferente" });
        }

        var (resultado, requisito) = await ciclo.RedefinirSenhaAsync(pedido.Token, pedido.NovaSenha, ct);
        return Resposta(resultado, requisito);
    }

    internal static async Task<IResult> AssociarEmailAsync(PedidoDeAssociacaoDeEmail? pedido, HttpContext contexto, CicloDaConta ciclo, CancellationToken ct)
    {
        if (contexto.Features.Get<ISessaoValidada>() is not { } sessao)
        {
            return Results.Unauthorized();
        }

        var inicio = Stopwatch.GetTimestamp();
        var recusa = await ciclo.SolicitarAssociacaoAsync(sessao.PessoaId, pedido?.Email, pedido?.SenhaAtual, ct);
        await EsperarAsync(inicio, ct);
        return recusa is null ? Results.Accepted() : Results.BadRequest(new { erro = recusa });
    }

    private static IResult Resposta(ResultadoDoToken resultado, string? requisito) => resultado switch
    {
        ResultadoDoToken.Feito => Results.NoContent(),
        _ when requisito is not null => Results.BadRequest(new { erro = "senha_recusada", motivo = requisito }),
        ResultadoDoToken.Expirado => Results.BadRequest(new { erro = "link_expirado" }),
        ResultadoDoToken.SenhaIncorreta => Results.BadRequest(new { erro = "senha_incorreta" }),
        _ => Results.BadRequest(new { erro = "link_invalido" }),
    };

    private static async Task EsperarAsync(long inicio, CancellationToken ct)
    {
        var restante = TempoMinimo - Stopwatch.GetElapsedTime(inicio);
        if (restante > TimeSpan.Zero)
        {
            await Task.Delay(restante, ct);
        }
    }
}
