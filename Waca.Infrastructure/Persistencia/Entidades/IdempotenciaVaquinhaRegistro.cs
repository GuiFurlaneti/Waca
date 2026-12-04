namespace Waca.Infrastructure.Persistencia.Entidades;

/// <summary>
/// Linha da tabela <c>idempotencia_vaquinhas</c>: associa a chave de idempotência de um organizador à vaquinha criada.
/// </summary>
/// <remarks>Modelo interno de persistência, sem regras. Gravada na mesma transação da vaquinha.</remarks>
internal sealed class IdempotenciaVaquinhaRegistro
{
    public Guid OrganizadorId { get; set; }

    public string Chave { get; set; } = null!;

    public Guid VaquinhaId { get; set; }

    public DateTimeOffset CriadaEm { get; set; }
}
