using Microsoft.EntityFrameworkCore;
using Waca.Application.Convites;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Consulta das participações ativas, a partir das tabelas <c>participacoes</c>, <c>convites</c> e <c>vaquinhas</c>.</summary>
public sealed class RepositorioParticipacoes : IRepositorioParticipacoes
{
    private readonly WacaDbContext _contexto;

    public RepositorioParticipacoes(WacaDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public async Task<IReadOnlyList<ParticipanteResumo>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var linhas = await (
            from participacao in _contexto.Participacoes.AsNoTracking()
            join convite in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals convite.Id
            where participacao.VaquinhaId == vaquinhaId && participacao.SaiuEm == null
            orderby participacao.AtivadaEm, participacao.Id
            select new { participacao.Id, convite.Nome, convite.Email, participacao.Cota, participacao.AtivadaEm })
            .ToListAsync(cancellationToken);

        return linhas.Select(l => new ParticipanteResumo(l.Id, l.Nome, l.Email, l.Cota, l.AtivadaEm)).ToArray();
    }

    public async Task<IReadOnlyList<MinhaParticipacaoResumo>> ListarPorPessoaAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var linhas = await (
            from participacao in _contexto.Participacoes.AsNoTracking()
            join convite in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals convite.Id
            join vaquinha in _contexto.Vaquinhas.AsNoTracking() on participacao.VaquinhaId equals vaquinha.Id
            where participacao.PessoaId == pessoaId && participacao.SaiuEm == null
            orderby participacao.AtivadaEm descending, participacao.Id descending
            select new { participacao.VaquinhaId, NomeDaVaquinha = vaquinha.Nome, participacao.Cota, participacao.AtivadaEm })
            .ToListAsync(cancellationToken);

        return linhas.Select(l => new MinhaParticipacaoResumo(l.VaquinhaId, l.NomeDaVaquinha, l.Cota, l.AtivadaEm)).ToArray();
    }
}
