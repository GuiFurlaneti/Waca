namespace Waca.Domain.Convites;

/// <summary>
/// Situação de um convite em um instante. <see cref="Expirado"/> é derivado da validade e não é gravado;
/// os demais estados finais são gravados com o instante em que ocorreram.
/// </summary>
public enum EstadoDoConvite
{
    Pendente = 1,
    Expirado = 2,
    Revogado = 3,
    Aceito = 4,
    Recusado = 5,
}
