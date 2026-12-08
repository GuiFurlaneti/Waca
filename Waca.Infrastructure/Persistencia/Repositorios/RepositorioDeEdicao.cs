using Microsoft.EntityFrameworkCore;
using Waca.Application.Grupos;
using Waca.Application.Perfis;
using Waca.Application.Rats;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

public sealed class RepositorioDeEdicao(WacaDbContext contexto) : IRepositorioDeEdicao
{
    public async Task<CabecalhoDoGrupo?> ObterAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        if (tipo == TipoDeGrupo.Rats)
        {
            var r = await contexto.Rats.AsNoTracking().SingleOrDefaultAsync(x => x.Id == grupoId, ct);
            if (r is null)
            {
                return null;
            }

            var membros = await contexto.MembrosDeRats.CountAsync(m => m.RatsId == grupoId && m.SaiuEm == null, ct);
            var despesas = await contexto.OperacoesDeRats
                .Where(o => o.RatsId == grupoId && o.Tipo == TipoDeOperacao.Despesa && !contexto.OperacoesDeRats.Any(e => e.EstornaId == o.Id))
                .SumAsync(o => (decimal?)o.Valor, ct) ?? 0;
            var temImagem = await contexto.DetalhesDeRats.AnyAsync(d => d.RatsId == grupoId && d.Imagem != null, ct);
            return new CabecalhoDoGrupo(r.Nome, r.Descricao, temImagem, membros, despesas);
        }

        var vaquinha = await contexto.Vaquinhas.AsNoTracking().Where(v => v.Id == grupoId)
            .Select(v => new { v.Nome, v.OrganizadorId, v.ValorProspectado, v.CotaPorParticipante, v.Categoria, v.ExibirFaltantes }).SingleOrDefaultAsync(ct);
        if (vaquinha is null)
        {
            return null;
        }

        var detalhes = await contexto.Detalhes.Where(d => d.VaquinhaId == grupoId)
            .Select(d => new { d.Descricao, TemImagem = d.Imagem != null }).SingleOrDefaultAsync(ct);
        // O criador conta como participante mesmo antes de definir a própria cota, uma vez só.
        var ativos = 1 + await contexto.Participacoes.CountAsync(p => p.VaquinhaId == grupoId && p.SaiuEm == null && p.PessoaId != vaquinha.OrganizadorId, ct);
        var combinado = (await contexto.Database.SqlQueryRaw<decimal>(
            $"SELECT {RepositorioGrupos.CombinadoDaWaquinha} AS \"Value\" FROM vaquinhas g WHERE g.id = {{0}}", grupoId).ToListAsync(ct))[0];
        var arrecadado = (await contexto.Database.SqlQueryRaw<decimal>(
            """
            SELECT coalesce(sum(x.valor), 0) AS "Value" FROM pagamentos x JOIN participacoes p ON p.id = x.participacao_id
            WHERE p.vaquinha_id = {0} AND x.status = 'Confirmado' AND x.excluido_em IS NULL
            """, grupoId).ToListAsync(ct))[0];
        return new CabecalhoDoGrupo(vaquinha.Nome, detalhes?.Descricao, detalhes?.TemImagem ?? false, ativos, combinado,
            vaquinha.ValorProspectado, vaquinha.CotaPorParticipante, arrecadado, vaquinha.Categoria, vaquinha.ExibirFaltantes);
    }

    public async Task SalvarAsync(string tipo, Guid grupoId, string nome, string? descricao, MudancaDeImagem? imagem, Guid autorId,
        EdicaoRegistrada registro, CancellationToken ct, decimal? valorProspectado = null, decimal? cotaPorParticipante = null, string? categoria = null, bool exibirFaltantes = false)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            var chave = $"detalhes:{grupoId:N}";
            await contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", ct);
            if (tipo == TipoDeGrupo.Rats)
            {
                await contexto.Rats.Where(r => r.Id == grupoId)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.Nome, nome).SetProperty(r => r.Descricao, descricao), ct);
                if (imagem is not null)
                {
                    var d = await contexto.DetalhesDeRats.SingleOrDefaultAsync(x => x.RatsId == grupoId, ct);
                    if (d is null)
                    {
                        d = new DetalhesDoRatsRegistro { RatsId = grupoId };
                        contexto.DetalhesDeRats.Add(d);
                    }

                    d.Imagem = imagem.Nova?.Conteudo;
                    d.ImagemTipo = imagem.Nova?.Tipo;
                }
            }
            else
            {
                await contexto.Vaquinhas.Where(v => v.Id == grupoId).ExecuteUpdateAsync(s => s.SetProperty(v => v.Nome, nome)
                    .SetProperty(v => v.ValorProspectado, valorProspectado)
                    .SetProperty(v => v.CotaPorParticipante, cotaPorParticipante)
                    .SetProperty(v => v.Categoria, categoria)
                    .SetProperty(v => v.ExibirFaltantes, exibirFaltantes), ct);
                var d = await contexto.Detalhes.SingleOrDefaultAsync(x => x.VaquinhaId == grupoId, ct);
                if (d is null)
                {
                    d = new DetalhesDaVaquinhaRegistro { VaquinhaId = grupoId };
                    contexto.Detalhes.Add(d);
                }

                d.Descricao = descricao;
                if (imagem is not null)
                {
                    d.Imagem = imagem.Nova?.Conteudo;
                    d.ImagemTipo = imagem.Nova?.Tipo;
                }
            }

            contexto.EdicoesDeGrupo.Add(Linha(tipo, grupoId, autorId, registro));
            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    public async Task ExcluirAsync(string tipo, Guid grupoId, string nome, Guid autorId, EdicaoRegistrada registro, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            var em = registro.Em.ToUniversalTime();
            contexto.ExclusoesDeGrupo.Add(new ExclusaoDeGrupoRegistro
            {
                GrupoId = grupoId, Tipo = tipo, Nome = nome, AutorId = autorId, AutorNome = registro.AutorNome, Em = em,
            });
            contexto.EdicoesDeGrupo.Add(Linha(tipo, grupoId, autorId, registro));
            await contexto.LinksDeConvite.Where(l => l.GrupoId == grupoId && l.RevogadoEm == null)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.RevogadoEm, em), ct);
            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    public Task<bool> FoiExcluidoAsync(Guid grupoId, CancellationToken ct) => contexto.ExclusoesDeGrupo.AnyAsync(e => e.GrupoId == grupoId, ct);

    public async Task AnotarAsync(string tipo, Guid grupoId, Guid autorId, EdicaoRegistrada registro, CancellationToken ct)
    {
        contexto.EdicoesDeGrupo.Add(Linha(tipo, grupoId, autorId, registro));
        await contexto.SaveChangesAsync(ct);
        contexto.ChangeTracker.Clear();
    }

    public async Task<Foto?> ObterImagemAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var d = tipo == TipoDeGrupo.Rats
            ? await contexto.DetalhesDeRats.Where(x => x.RatsId == grupoId).Select(x => new { x.Imagem, x.ImagemTipo }).SingleOrDefaultAsync(ct)
            : await contexto.Detalhes.Where(x => x.VaquinhaId == grupoId).Select(x => new { x.Imagem, x.ImagemTipo }).SingleOrDefaultAsync(ct);
        return d?.Imagem is null ? null : new Foto(d.Imagem, d.ImagemTipo!);
    }

    public async Task<Pagina<EdicaoRegistrada>> ListarAsync(Guid grupoId, Paginacao paginacao, CancellationToken ct)
    {
        var consulta = contexto.EdicoesDeGrupo.AsNoTracking().Where(e => e.GrupoId == grupoId);
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderByDescending(e => e.Em).ThenByDescending(e => e.Id).Skip(paginacao.Pular).Take(paginacao.Tamanho).ToListAsync(ct);
        return new Pagina<EdicaoRegistrada>([.. linhas.Select(e => new EdicaoRegistrada(e.Id, e.AutorNome, e.Em, e.Detalhe))], paginacao.Pagina, paginacao.Tamanho, total);
    }

    private static EdicaoDeGrupoRegistro Linha(string tipo, Guid grupoId, Guid autorId, EdicaoRegistrada r) => new()
    {
        Id = r.Id, Tipo = tipo, GrupoId = grupoId, AutorId = autorId, AutorNome = r.AutorNome, Em = r.Em.ToUniversalTime(), Detalhe = r.Detalhe,
    };
}
