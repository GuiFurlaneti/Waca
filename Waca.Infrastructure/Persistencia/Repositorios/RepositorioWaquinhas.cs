using Microsoft.EntityFrameworkCore;
using Waca.Application.Perfis;
using Waca.Application.Waquinhas;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

public sealed class RepositorioWaquinhas(WacaDbContext contexto) : IRepositorioWaquinhas
{
    public async Task<DetalhesDaWaquinha> ObterDetalhesAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var d = await contexto.Detalhes
            .AsNoTracking()
            .Where(x => x.VaquinhaId == vaquinhaId)
            .Select(x => new { x.Descricao, x.ImagemTipo })
            .SingleOrDefaultAsync(cancellationToken);
        return new DetalhesDaWaquinha(d?.Descricao, d?.ImagemTipo);
    }

    public Task SalvarDescricaoAsync(Guid vaquinhaId, string? descricao, CancellationToken cancellationToken) =>
        AlterarAsync(vaquinhaId, d => d.Descricao = descricao, cancellationToken);

    public Task SalvarImagemAsync(Guid vaquinhaId, Foto? imagem, CancellationToken cancellationToken) =>
        AlterarAsync(
            vaquinhaId,
            d =>
            {
                d.Imagem = imagem?.Conteudo;
                d.ImagemTipo = imagem?.Tipo;
            },
            cancellationToken);

    public async Task<Foto?> ObterImagemAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var d = await contexto.Detalhes
            .AsNoTracking()
            .Where(x => x.VaquinhaId == vaquinhaId)
            .Select(x => new { x.Imagem, x.ImagemTipo })
            .SingleOrDefaultAsync(cancellationToken);
        return d?.Imagem is null ? null : new Foto(d.Imagem, d.ImagemTipo!);
    }

    public async Task<IReadOnlyList<Membro>> ListarMembrosAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizador = await contexto.Vaquinhas
            .AsNoTracking()
            .Where(v => v.Id == vaquinhaId)
            .Select(v => (Guid?)v.OrganizadorId)
            .SingleOrDefaultAsync(cancellationToken);
        if (organizador is null)
        {
            return [];
        }

        var participantes = await (
            from p in contexto.Participacoes.AsNoTracking()
            join convite in contexto.Convites.AsNoTracking() on p.ConviteId equals (Guid?)convite.Id into convites
            from c in convites.DefaultIfEmpty()
            // O organizador entra na lista uma vez só, logo abaixo, mesmo quando também é participante.
            where p.VaquinhaId == vaquinhaId && p.SaiuEm == null && p.PessoaId != organizador.Value
            orderby p.AtivadaEm, p.Id
            select new { p.PessoaId, Nome = c.Nome ?? "Participante" })
            .ToListAsync(cancellationToken);

        return [new Membro(organizador.Value, null, true), .. participantes.Select(p => new Membro(p.PessoaId, p.Nome, false))];
    }

    private async Task AlterarAsync(Guid vaquinhaId, Action<DetalhesDaVaquinhaRegistro> alterar, CancellationToken cancellationToken)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(cancellationToken);
        var chave = $"detalhes:{vaquinhaId:N}";
        await contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", cancellationToken);

        var registro = await contexto.Detalhes.SingleOrDefaultAsync(d => d.VaquinhaId == vaquinhaId, cancellationToken);
        if (registro is null)
        {
            registro = new DetalhesDaVaquinhaRegistro { VaquinhaId = vaquinhaId };
            contexto.Detalhes.Add(registro);
        }

        alterar(registro);
        await contexto.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        contexto.ChangeTracker.Clear();
    }
}
