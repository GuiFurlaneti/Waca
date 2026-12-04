using Microsoft.EntityFrameworkCore;
using Waca.Application.Rats;

namespace Waca.Infrastructure.Identidade;

public sealed class LocalizadorDeContas(WacaIdentidadeDbContext contexto) : ILocalizadorDeContas
{
    public Task<Guid?> IdDaContaAtivaAsync(string email, CancellationToken ct)
    {
        var normalizado = email.ToUpperInvariant();
        return contexto.Users.AsNoTracking()
            .Where(u => u.NormalizedEmail == normalizado && u.EmailConfirmed && u.Estado == EstadoConta.Ativa)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(ct);
    }

    public Task<string?> EmailAsync(Guid pessoaId, CancellationToken ct) =>
        contexto.Users.AsNoTracking().Where(u => u.Id == pessoaId).Select(u => u.Email).SingleOrDefaultAsync(ct);
}
