namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>Linha da tabela <c>convites</c>. Modelo interno de persistência, sem regras.</summary>
internal sealed class ConviteRegistro
{
    public Guid Id { get; set; }

    public Guid VaquinhaId { get; set; }

    public string Nome { get; set; } = null!;

    public string Email { get; set; } = null!;

    public decimal Cota { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset ExpiraEm { get; set; }

    public DateTimeOffset? RevogadoEm { get; set; }

    public DateTimeOffset? AceitoEm { get; set; }

    public DateTimeOffset? RecusadoEm { get; set; }
}
