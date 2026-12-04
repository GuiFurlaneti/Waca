using Microsoft.EntityFrameworkCore;
using Waca.Application.Convites;

namespace Waca.Infrastructure.Identidade;

/// <summary>Consulta contas no contexto de identidade. Só responde se existe; não devolve dados da conta.</summary>
public sealed class ConsultaDeContas(WacaIdentidadeDbContext contexto) : IConsultaDeContas
{
    public Task<bool> ExisteContaAtivaAsync(string email, CancellationToken cancellationToken)
    {
        var normalizado = email.ToUpperInvariant();
        return contexto.Users.AsNoTracking().AnyAsync(
            u => u.NormalizedEmail == normalizado && u.EmailConfirmed && u.Estado == EstadoConta.Ativa,
            cancellationToken);
    }
}
