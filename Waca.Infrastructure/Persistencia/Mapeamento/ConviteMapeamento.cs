using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Mapeamento;

/// <summary>Conversão explícita entre <see cref="Convite"/> e <see cref="ConviteRegistro"/>.</summary>
internal static class ConviteMapeamento
{
    public static ConviteRegistro ParaRegistro(Convite convite) => new()
    {
        Id = convite.Id,
        VaquinhaId = convite.VaquinhaId,
        Nome = convite.Nome,
        Email = convite.Email,
        Cota = convite.Cota.Valor,
        CriadoEm = convite.CriadoEm,
        ExpiraEm = convite.ExpiraEm,
        RevogadoEm = convite.RevogadoEm,
        AceitoEm = convite.AceitoEm,
        RecusadoEm = convite.RecusadoEm,
    };

    /// <exception cref="InvalidOperationException">A linha não representa um convite válido.</exception>
    public static Convite ParaDominio(ConviteRegistro registro)
    {
        try
        {
            return Convite.Reconstituir(
                registro.Id,
                registro.VaquinhaId,
                registro.Nome,
                registro.Email,
                ValorMonetario.Criar(registro.Cota),
                registro.CriadoEm,
                registro.ExpiraEm,
                registro.RevogadoEm,
                registro.AceitoEm,
                registro.RecusadoEm);
        }
        catch (ArgumentException excecao)
        {
            throw new InvalidOperationException($"O registro de convite {registro.Id} é inválido: {excecao.Message}", excecao);
        }
    }
}
