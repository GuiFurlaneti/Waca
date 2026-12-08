namespace Waca.Application.Convites;

/// <summary>Participante ativo de uma vaquinha, visto pelo organizador (DEC-018: o organizador vê o necessário para administrar).</summary>
public sealed record ParticipanteResumo(Guid Id, string Nome, string Email, decimal Cota, DateTimeOffset AtivadoEm, bool Administrador = false);

/// <summary>Participação de uma pessoa, vista por ela mesma: só os próprios dados (DEC-018).</summary>
public sealed record MinhaParticipacaoResumo(Guid VaquinhaId, string NomeDaVaquinha, decimal Cota, DateTimeOffset AtivadaEm, decimal Pago = 0m, bool SouCriador = false);

/// <summary>Porta de consulta das participações ativas (criadas pela aceitação de um convite).</summary>
public interface IRepositorioParticipacoes
{
    /// <summary>Participantes ativos da vaquinha, do mais antigo para o mais recente.</summary>
    Task<IReadOnlyList<ParticipanteResumo>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    /// <summary>Participações ativas da pessoa, da mais recente para a mais antiga.</summary>
    Task<IReadOnlyList<MinhaParticipacaoResumo>> ListarPorPessoaAsync(Guid pessoaId, CancellationToken cancellationToken);
}
