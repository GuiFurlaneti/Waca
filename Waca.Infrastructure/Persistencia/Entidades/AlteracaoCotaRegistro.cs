namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha da tabela <c>alteracoes_cota</c>: histórico imutável das mudanças de cota de uma participação.</summary>
internal sealed class AlteracaoCotaRegistro
{
    public Guid Id { get; set; }

    public Guid ParticipacaoId { get; set; }

    public decimal ValorAnterior { get; set; }

    public decimal NovoValor { get; set; }

    public Guid AlteradoPor { get; set; }

    public DateTimeOffset AlteradoEm { get; set; }
}
