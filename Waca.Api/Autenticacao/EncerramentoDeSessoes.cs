using Microsoft.AspNetCore.Identity;
using Waca.Infrastructure.Identidade;
using Waca.Infrastructure.Identidade.Sessoes;

namespace Waca.Api.Autenticacao;

/// <summary>
/// Encerramento de sessões da identidade já validada: só a sessão atual, ou todas as sessões da conta.
/// </summary>
/// <remarks>
/// <para>
/// A sessão e a pessoa vêm exclusivamente de <see cref="ISessaoValidada"/>; nada que o cliente envie é usado.
/// A revogação é persistida (e confirmada) antes de o chamador apagar o cookie; uma falha de banco propaga a
/// exceção e nada é dado como encerrado.
/// </para>
/// <para>
/// As gravações não são canceladas pelo abandono da requisição: o pedido de encerramento é concluído (ou desfeito
/// pela transação) mesmo que o cliente feche a conexão.
/// </para>
/// </remarks>
public sealed class EncerramentoDeSessoes(
    WacaIdentidadeDbContext contexto,
    SessoesPersistidas sessoes,
    UserManager<UsuarioWaca> usuarios,
    TimeProvider relogio,
    ILogger<EncerramentoDeSessoes> log)
{
    /// <summary>
    /// Revoga a sessão atual da pessoa. Devolve se esta chamada a revogou; falso quando outra chamada simultânea já
    /// o fez (a sessão continua revogada e nunca é reaberta).
    /// </summary>
    public async Task<bool> EncerrarAtualAsync(ISessaoValidada sessao)
    {
        ArgumentNullException.ThrowIfNull(sessao);

        var revogada = await sessoes.RevogarDaPessoaAsync(contexto, sessao.SessaoId, sessao.PessoaId, relogio.GetUtcNow(), CancellationToken.None);
        log.LogInformation(
            revogada ? "Sessão {SessaoId} encerrada." : "Sessão {SessaoId} já estava encerrada.",
            sessao.SessaoId);
        return revogada;
    }

    /// <summary>
    /// Em uma única transação PostgreSQL: bloqueia a conta, revoga todas as sessões abertas dela (inclusive a atual)
    /// e troca o security stamp pelo <see cref="UserManager{TUser}"/>, que usa este mesmo contexto. Nada é confirmado
    /// antes das duas operações. Devolve quantas sessões foram revogadas, ou nulo se a conta não existir mais.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Ponto de consistência: o commit desta transação. Toda sessão criada antes dele deixa de autenticar na
    /// requisição seguinte, porque (a) as linhas visíveis são revogadas e (b) o cookie de qualquer sessão emitida
    /// antes carrega um security stamp diferente do novo, que o <see cref="ValidadorDeSessao"/> compara com o banco
    /// a cada requisição.
    /// </para>
    /// <para>
    /// Um login simultâneo que leu o stamp antigo, mas só confirma sua sessão depois deste commit, não é visto pelo
    /// UPDATE das sessões: a linha dele fica sem <c>revogada_em</c>, mas o cookie emitido carrega o stamp antigo e é
    /// recusado já na primeira requisição. Logins que leem o stamp depois do commit autenticam normalmente.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">O Identity recusou a troca do security stamp (transação desfeita).</exception>
    public async Task<int?> EncerrarTodasAsync(ISessaoValidada sessao)
    {
        ArgumentNullException.ThrowIfNull(sessao);

        // Nenhuma instância lida antes do bloqueio (por exemplo, pelo SecurityStampValidator) pode ser reaproveitada.
        contexto.ChangeTracker.Clear();

        await using var transacao = await contexto.Database.BeginTransactionAsync(CancellationToken.None);

        var conta = await sessoes.BloquearContaAsync(contexto, sessao.PessoaId, CancellationToken.None);
        if (conta is null)
        {
            await transacao.RollbackAsync(CancellationToken.None);
            return null;
        }

        // Lido depois do bloqueio, como nas demais operações serializadas.
        var agora = relogio.GetUtcNow();
        var revogadas = await sessoes.RevogarTodasAsync(contexto, conta.Id, agora, CancellationToken.None);

        var troca = await usuarios.UpdateSecurityStampAsync(conta);
        if (!troca.Succeeded)
        {
            throw new InvalidOperationException(
                $"Não foi possível trocar o security stamp: {string.Join(", ", troca.Errors.Select(e => e.Code))}.");
        }

        await transacao.CommitAsync(CancellationToken.None);
        log.LogInformation("Todas as sessões da conta foram encerradas ({Quantidade}).", revogadas);
        return revogadas;
    }
}
