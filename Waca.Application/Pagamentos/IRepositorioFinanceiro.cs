using Waca.Domain.Participacoes;

namespace Waca.Application.Pagamentos;

/// <summary>Participação financeira reconstituída do banco, com o nome do participante (o do convite).</summary>
public sealed record ParticipacaoFinanceira(Participacao Participacao, string Nome);

/// <summary>
/// Porta de persistência das participações financeiras (cota e pagamentos). A implementação fica fora da Application.
/// </summary>
public interface IRepositorioFinanceiro
{
    /// <summary>A participação da pessoa na vaquinha, ou <see langword="null"/>.</summary>
    Task<ParticipacaoFinanceira?> ObterDaPessoaAsync(Guid vaquinhaId, Guid pessoaId, CancellationToken cancellationToken);

    /// <summary>A participação da vaquinha que contém o pagamento, ou <see langword="null"/>.</summary>
    Task<ParticipacaoFinanceira?> ObterPorPagamentoAsync(Guid vaquinhaId, Guid pagamentoId, CancellationToken cancellationToken);

    /// <summary>Todas as participações da vaquinha (do mais antigo para o mais recente).</summary>
    Task<IReadOnlyList<ParticipacaoFinanceira>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    /// <summary>
    /// Em uma única transação: bloqueia a participação, a reconstitui com os pagamentos gravados, aplica
    /// <paramref name="mutacao"/> (as regras do domínio) e grava o resultado. Qualquer exceção da mutação desfaz tudo,
    /// de modo que pedidos simultâneos nunca ultrapassam a cota (Confirmado + Em análise ≤ Cota).
    /// </summary>
    Task ModificarAsync(Guid participacaoId, Action<Participacao> mutacao, CancellationToken cancellationToken);
}
