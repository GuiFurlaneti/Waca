using Waca.Domain.Convites;

namespace Waca.Application.Convites;

/// <summary>Convite devolvido ao organizador da vaquinha. Nunca contém dados de outras vaquinhas.</summary>
public sealed record ConviteResumo(
    Guid Id,
    string Nome,
    string Email,
    decimal Cota,
    EstadoDoConvite Estado,
    DateTimeOffset CriadoEm,
    DateTimeOffset ExpiraEm)
{
    internal static ConviteResumo De(Convite convite, DateTimeOffset agora) =>
        new(convite.Id, convite.Nome, convite.Email, convite.Cota.Valor, convite.EstadoEm(agora), convite.CriadoEm, convite.ExpiraEm);
}
