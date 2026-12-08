using Microsoft.EntityFrameworkCore;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Grava e lê o último acesso de cada pessoa. Quem pode ver é decidido por quem chama.</summary>
public sealed class UltimosAcessos(WacaDbContext contexto)
{
    /// <summary>Nunca volta no tempo: um registro mais antigo que o gravado é ignorado.</summary>
    public Task RegistrarAsync(Guid pessoaId, DateTimeOffset em, CancellationToken ct) =>
        contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO ultimos_acessos (pessoa_id, em) VALUES ({pessoaId}, {em}) ON CONFLICT (pessoa_id) DO UPDATE SET em = EXCLUDED.em WHERE ultimos_acessos.em < EXCLUDED.em",
            ct);

    public Task<DateTimeOffset?> ObterAsync(Guid pessoaId, CancellationToken ct) =>
        contexto.UltimosAcessos.AsNoTracking().Where(x => x.PessoaId == pessoaId).Select(x => (DateTimeOffset?)x.Em).SingleOrDefaultAsync(ct);
}
