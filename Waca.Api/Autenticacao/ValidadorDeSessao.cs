using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Waca.Application.Comum;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Sessoes;

namespace Waca.Api.Autenticacao;

/// <summary>
/// Validação assíncrona do cookie em toda requisição autenticada, antes dos endpoints.
/// </summary>
/// <remarks>
/// <para>
/// Primeiro executa o <see cref="SecurityStampValidator"/> do Identity. Depois, com uma consulta por chave primária,
/// confere que a sessão existe, não foi revogada, está dentro do teto absoluto, pertence à pessoa do cookie, que a
/// conta está ativa e confirmada e que o security stamp do cookie é o atual. Qualquer falha rejeita o principal e
/// apaga o cookie: o endpoint protegido responde 401.
/// </para>
/// <para>
/// Só com tudo válido a identidade é publicada como <see cref="ISessaoValidada"/>. Falha de banco não vira acesso
/// anônimo bem-sucedido: a exceção interrompe a requisição.
/// </para>
/// </remarks>
public sealed class ValidadorDeSessao(
    SessoesPersistidas sessoes,
    WacaIdentidadeDbContext contexto,
    TimeProvider relogio,
    IOptions<IdentityOptions> opcoesDaIdentidade,
    ILogger<ValidadorDeSessao> log) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);

        var principal = context.Principal;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            await RejeitarAsync(context);
            return;
        }

        var tiposDeClaim = opcoesDaIdentidade.Value.ClaimsIdentity;
        var stamp = principal.FindFirst(tiposDeClaim.SecurityStampClaimType)?.Value;
        if (!Guid.TryParse(principal.FindFirst(tiposDeClaim.UserIdClaimType)?.Value, out var pessoaId)
            || !Guid.TryParse(principal.FindFirst(ClaimsDaSessao.Sessao)?.Value, out var sessaoId)
            || principal.FindFirst(ClaimsDaSessao.Metodo)?.Value is not (ClaimsDaSessao.CodigoPorEmail or ClaimsDaSessao.CpfESenha)
            || string.IsNullOrEmpty(stamp))
        {
            await RejeitarAsync(context);
            return;
        }

        var estado = await sessoes.ObterAsync(contexto, sessaoId, pessoaId, context.HttpContext.RequestAborted);
        if (estado is null
            || !estado.PermiteAcessoEm(relogio.GetUtcNow())
            || !string.Equals(estado.SecurityStamp, stamp, StringComparison.Ordinal))
        {
            await RejeitarAsync(context);
            return;
        }

        var claimDeGeracao = principal.FindFirst(ClaimsDaSessao.Geracao)?.Value;
        var geracaoDoCookie = 0;
        if (claimDeGeracao is not null && !int.TryParse(claimDeGeracao, NumberStyles.None, CultureInfo.InvariantCulture, out geracaoDoCookie))
        {
            await RejeitarAsync(context);
            return;
        }

        var geracao = await sessoes.ConferirGeracaoAsync(contexto, estado, geracaoDoCookie, relogio.GetUtcNow(), context.HttpContext.RequestAborted);
        if (geracao is null)
        {
            log.LogWarning("Sessão {SessaoId} revogada: um cookie já substituído foi apresentado.", sessaoId);
            await RejeitarAsync(context);
            return;
        }

        if (geracao != geracaoDoCookie)
        {
            Substituir(context, principal, geracao.Value);
        }

        context.HttpContext.Features.Set<ISessaoValidada>(new SessaoValidada(estado.PessoaId, estado.SessaoId, estado.Email ?? ContaSemEmail.Para(estado.PessoaId), estado.TrocarSenha));
    }

    /// <summary>API: sem redirecionamento para página de login.</summary>
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    /// <summary>Reemite o cookie com a geração em vigor, mantendo a validade e a persistência escolhidas na entrada.</summary>
    private static void Substituir(CookieValidatePrincipalContext context, ClaimsPrincipal principal, int geracao)
    {
        var identidade = (ClaimsIdentity)principal.Identity!;
        foreach (var antiga in identidade.FindAll(ClaimsDaSessao.Geracao).ToArray())
        {
            identidade.RemoveClaim(antiga);
        }

        identidade.AddClaim(new Claim(ClaimsDaSessao.Geracao, geracao.ToString(CultureInfo.InvariantCulture)));
        context.ReplacePrincipal(principal);
        context.ShouldRenew = true;
    }

    private static async Task RejeitarAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    }
}
