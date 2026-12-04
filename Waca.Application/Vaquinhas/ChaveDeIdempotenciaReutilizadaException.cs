namespace Waca.Application.Vaquinhas;

/// <summary>
/// A chave de idempotência já foi usada pelo mesmo organizador para criar uma vaquinha com outro nome.
/// </summary>
public sealed class ChaveDeIdempotenciaReutilizadaException : Exception
{
    public ChaveDeIdempotenciaReutilizadaException()
        : base("A chave de idempotência já foi usada com outro pedido.")
    {
    }
}
