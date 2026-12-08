using Microsoft.EntityFrameworkCore;
using Waca.Application.Convites;
using Waca.Domain.Participacoes;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Consulta das participações ativas, a partir das tabelas <c>participacoes</c>, <c>convites</c>, <c>perfis</c> e <c>vaquinhas</c>.</summary>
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
            join c in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals (Guid?)c.Id into convites
            from convite in convites.DefaultIfEmpty()
            join f in _contexto.Perfis.AsNoTracking() on participacao.PessoaId equals f.PessoaId into perfis
            from perfil in perfis.DefaultIfEmpty()
            where participacao.VaquinhaId == vaquinhaId && participacao.SaiuEm == null
            orderby participacao.AtivadaEm, participacao.Id
            select new { participacao.Id, Nome = perfil.Apelido ?? convite.Nome ?? perfil.Nome ?? "Organizador", Email = convite.Email ?? "", participacao.Cota, participacao.AtivadaEm, participacao.PessoaId })
            .ToListAsync(cancellationToken);

        var administradores = await _contexto.Vaquinhas.AsNoTracking().Where(v => v.Id == vaquinhaId).Select(v => v.OrganizadorId)
            .Union(_contexto.Administradores.Where(a => a.GrupoId == vaquinhaId).Select(a => a.PessoaId))
            .ToListAsync(cancellationToken);

        return linhas.Select(l => new ParticipanteResumo(l.Id, l.Nome, l.Email, l.Cota, l.AtivadaEm, administradores.Contains(l.PessoaId))).ToArray();
    }

    public async Task<IReadOnlyList<MinhaParticipacaoResumo>> ListarPorPessoaAsync(Guid pessoaId, CancellationToken cancellationToken)
    {
        var linhas = await (
            from participacao in _contexto.Participacoes.AsNoTracking()
            join vaquinha in _contexto.Vaquinhas.AsNoTracking() on participacao.VaquinhaId equals vaquinha.Id
            where participacao.PessoaId == pessoaId && participacao.SaiuEm == null
            orderby participacao.AtivadaEm descending, participacao.Id descending
            select new { participacao.VaquinhaId, NomeDaVaquinha = vaquinha.Nome, participacao.Cota, participacao.AtivadaEm,
                Pago = _contexto.Pagamentos
                    .Where(g => g.ParticipacaoId == participacao.Id && g.Status == StatusPagamento.Confirmado && g.ExcluidoEm == null)
                    .Sum(g => (decimal?)g.Valor) ?? 0m, SouCriador = vaquinha.OrganizadorId == pessoaId
                    || _contexto.Administradores.Any(a => a.GrupoId == vaquinha.Id && a.PessoaId == pessoaId) })
            .ToListAsync(cancellationToken);

        return linhas.Select(l => new MinhaParticipacaoResumo(l.VaquinhaId, l.NomeDaVaquinha, l.Cota, l.AtivadaEm, l.Pago, l.SouCriador)).ToArray();
    }
}
