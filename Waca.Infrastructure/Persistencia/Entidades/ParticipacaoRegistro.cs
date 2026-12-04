namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>
/// Linha da tabela <c>participacoes</c>: participação ativa, criada pela aceitação de um convite ou, para o organizador, junto com a vaquinha.
/// Modelo interno de persistência, sem regras. Cota e dados do convidado ficam no convite de origem.
/// </summary>
internal sealed class ParticipacaoRegistro
{
    public Guid Id { get; set; }

    public Guid VaquinhaId { get; set; }

    public Guid PessoaId { get; set; }

    /// <summary>Convite de origem; nulo na participação do organizador, que não é convidado.</summary>
    public Guid? ConviteId { get; set; }

    /// <summary>Cota vigente. Começa igual à do convite e só muda por alteração registrada em <c>alteracoes_cota</c>.</summary>
    public decimal Cota { get; set; }

    public DateTimeOffset AtivadaEm { get; set; }

    /// <summary>Preenchido quando a pessoa sai ou é removida. A linha e os pagamentos permanecem.</summary>
    public DateTimeOffset? SaiuEm { get; set; }
}
