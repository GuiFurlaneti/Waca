using Waca.Domain.Participacoes;

namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha da tabela <c>pagamentos</c>. Modelo interno de persistência, sem regras (elas ficam no domínio).</summary>
internal sealed class PagamentoRegistro
{
    public Guid Id { get; set; }

    public Guid ParticipacaoId { get; set; }

    public decimal Valor { get; set; }

    public StatusPagamento Status { get; set; }

    public Guid DeclaradoPor { get; set; }

    public DateTimeOffset DeclaradoEm { get; set; }

    public Guid? DecididoPor { get; set; }

    public DateTimeOffset? DecididoEm { get; set; }

    public string? Justificativa { get; set; }

    // Dados do lançamento. Nulos nos pagamentos anteriores à mudança de regra.
    public string? Titulo { get; set; }

    public DateOnly? Data { get; set; }

    public string? Categoria { get; set; }

    public string? Chave { get; set; }

    public Guid? SubstituiId { get; set; }

    public DateTimeOffset? ExcluidoEm { get; set; }

    public Guid? ExcluidoPor { get; set; }

    public bool EfetivadoPelaRegra { get; set; }
}
