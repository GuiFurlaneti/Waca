using Microsoft.EntityFrameworkCore;
using Waca.Application.Rats;
using Waca.Domain.Rats;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

public sealed class RepositorioRats(WacaDbContext contexto) : IRepositorioRats
{
    public async Task CriarAsync(GrupoRats g, CancellationToken ct)
    {
        contexto.Rats.Add(new RatsRegistro { Id = g.Id, Nome = g.Nome, Descricao = g.Descricao, CriadoPor = g.CriadoPor, CriadoEm = g.CriadoEm, SomenteCriadorRegistra = g.SomenteCriadorRegistra });
        contexto.MembrosDeRats.Add(new MembroDeRatsRegistro { RatsId = g.Id, PessoaId = g.CriadoPor, EntrouEm = g.CriadoEm });
        await contexto.SaveChangesAsync(ct);
        contexto.ChangeTracker.Clear();
    }

    public async Task<GrupoRats?> ObterAsync(Guid ratsId, CancellationToken ct)
    {
        var r = await contexto.Rats.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ratsId, ct);
        return r is null ? null : new GrupoRats(r.Id, r.Nome, r.Descricao, r.CriadoPor, r.CriadoEm, r.SomenteCriadorRegistra)
        {
            Administradores = await contexto.Administradores.AsNoTracking()
                .Where(a => a.GrupoId == ratsId && contexto.MembrosDeRats.Any(m => m.RatsId == ratsId && m.PessoaId == a.PessoaId && m.SaiuEm == null))
                .Select(a => a.PessoaId).ToListAsync(ct),
        };
    }

    public async Task<IReadOnlyList<GrupoRats>> ListarDaPessoaAsync(Guid pessoaId, CancellationToken ct)
    {
        var linhas = await (
            from m in contexto.MembrosDeRats.AsNoTracking()
            join r in contexto.Rats.AsNoTracking() on m.RatsId equals r.Id
            where m.PessoaId == pessoaId && m.SaiuEm == null
            orderby r.CriadoEm descending, r.Id descending
            select r).ToListAsync(ct);
        return [.. linhas.Select(r => new GrupoRats(r.Id, r.Nome, r.Descricao, r.CriadoPor, r.CriadoEm, r.SomenteCriadorRegistra))];
    }

    public async Task<IReadOnlyList<Guid>> ListarMembrosAsync(Guid ratsId, CancellationToken ct) =>
        await contexto.MembrosDeRats.AsNoTracking()
            .Where(m => m.RatsId == ratsId && m.SaiuEm == null)
            .OrderBy(m => m.EntrouEm).ThenBy(m => m.PessoaId)
            .Select(m => m.PessoaId)
            .ToListAsync(ct);

    public async Task<LivroRazao> ObterLivroAsync(Guid ratsId, CancellationToken ct)
    {
        var operacoes = await contexto.OperacoesDeRats.AsNoTracking().Where(o => o.RatsId == ratsId)
            .OrderBy(o => o.CriadaEm).ThenBy(o => o.Id).ToListAsync(ct);
        var ids = operacoes.Select(o => o.Id).ToList();
        var parcelas = (await contexto.ParcelasDeRats.AsNoTracking().Where(p => ids.Contains(p.OperacaoId)).ToListAsync(ct))
            .ToLookup(p => p.OperacaoId);
        var lancamentos = await contexto.LancamentosDeRats.AsNoTracking().Where(l => l.RatsId == ratsId).ToListAsync(ct);

        return new LivroRazao(
            [.. operacoes.Select(o => new Operacao(o.Id, o.RatsId, o.Tipo, o.AutorId, o.CriadaEm, o.Descricao, o.Valor, o.De, o.Para, o.Data,
                o.Observacao, o.Justificativa, o.EstornaId, o.Chave, [.. parcelas[o.Id].Select(p => new Parcela(p.PessoaId, p.Valor))], o.Categoria))],
            [.. lancamentos.Select(l => new Lancamento(l.OperacaoId, l.PessoaId, l.Variacao, l.SaldoAnterior, l.SaldoDepois))]);
    }

    public async Task RegistrarAsync(Guid ratsId, Func<LivroRazao, IReadOnlyList<NovaOperacao>> decidir, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        try
        {
            // Serializa todas as operações do grupo: saldos anteriores e regras são lidos sobre o estado gravado.
            await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM rats WHERE id = {ratsId} FOR UPDATE", ct);
            var livro = await ObterLivroAsync(ratsId, ct);
            Anotar(contexto, ratsId, livro, decidir(livro));

            await contexto.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    /// <summary>Acrescenta operações ao contexto, com saldo anterior e posterior. Quem chama bloqueia o grupo e grava.</summary>
    internal static void Anotar(WacaDbContext contexto, Guid ratsId, LivroRazao livro, IReadOnlyList<NovaOperacao> novas)
    {
        var saldos = livro.Lancamentos.GroupBy(l => l.PessoaId).ToDictionary(g => g.Key, g => g.Sum(l => l.Variacao));
        foreach (var (o, variacoes) in novas)
        {
            contexto.OperacoesDeRats.Add(new OperacaoDeRatsRegistro
            {
                Id = o.Id, RatsId = o.RatsId, Tipo = o.Tipo, AutorId = o.AutorId, CriadaEm = o.CriadaEm, Descricao = o.Descricao,
                Valor = o.Valor, De = o.De, Para = o.Para, Data = o.Data, Observacao = o.Observacao, Justificativa = o.Justificativa,
                EstornaId = o.EstornaId, Chave = o.Chave, Categoria = o.Categoria,
            });
            contexto.ParcelasDeRats.AddRange(o.Parcelas.Select(p => new ParcelaDeRatsRegistro { OperacaoId = o.Id, PessoaId = p.PessoaId, Valor = p.Valor }));
            foreach (var v in variacoes)
            {
                var anterior = saldos.GetValueOrDefault(v.PessoaId);
                saldos[v.PessoaId] = anterior + v.Valor;
                contexto.LancamentosDeRats.Add(new LancamentoDeRatsRegistro
                {
                    OperacaoId = o.Id, PessoaId = v.PessoaId, RatsId = ratsId, Variacao = v.Valor, SaldoAnterior = anterior, SaldoDepois = anterior + v.Valor,
                });
            }
        }
    }

    public async Task<bool> ConvidarAsync(ConviteDeRats c, CancellationToken ct)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        await contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM rats WHERE id = {c.RatsId} FOR UPDATE", ct);
        if (await contexto.MembrosDeRats.AnyAsync(m => m.RatsId == c.RatsId && m.PessoaId == c.PessoaId && m.SaiuEm == null, ct)
            || await contexto.ConvitesDeRats.AnyAsync(x => x.RatsId == c.RatsId && x.PessoaId == c.PessoaId && x.RespondidoEm == null, ct))
        {
            return false;
        }

        contexto.ConvitesDeRats.Add(new ConviteDeRatsRegistro { Id = c.Id, RatsId = c.RatsId, PessoaId = c.PessoaId, ConvidadoPor = c.ConvidadoPor, CriadoEm = c.CriadoEm });
        await contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        contexto.ChangeTracker.Clear();
        return true;
    }

    public async Task<IReadOnlyList<ConviteDeRats>> ConvitesDaPessoaAsync(Guid pessoaId, CancellationToken ct)
    {
        var linhas = await (
            from c in contexto.ConvitesDeRats.AsNoTracking()
            join r in contexto.Rats.AsNoTracking() on c.RatsId equals r.Id
            where c.PessoaId == pessoaId && c.RespondidoEm == null
            orderby c.CriadoEm descending
            select new { c.Id, c.RatsId, r.Nome, c.PessoaId, c.ConvidadoPor, c.CriadoEm }).ToListAsync(ct);
        return [.. linhas.Select(l => new ConviteDeRats(l.Id, l.RatsId, l.Nome, l.PessoaId, l.ConvidadoPor, l.CriadoEm))];
    }

    public async Task<IReadOnlyList<ConviteEnviadoDeRats>> ConvitesDoRatsAsync(Guid ratsId, Guid? convidadoPor, int limite, CancellationToken ct)
    {
        var linhas = await contexto.ConvitesDeRats.AsNoTracking()
            .Where(c => c.RatsId == ratsId && (convidadoPor == null || c.ConvidadoPor == convidadoPor))
            .OrderByDescending(c => c.CriadoEm).ThenByDescending(c => c.Id)
            .Take(limite)
            .ToListAsync(ct);
        return [.. linhas.Select(c => new ConviteEnviadoDeRats(c.Id, c.PessoaId, c.ConvidadoPor, c.CriadoEm, c.Aceito))];
    }

    public async Task<bool> ResponderAsync(Guid conviteId, Guid pessoaId, bool aceitar, DateTimeOffset agora, CancellationToken ct)
    {
        var instante = agora.ToUniversalTime();
        await using var transacao = await contexto.Database.BeginTransactionAsync(ct);
        var alteradas = await contexto.ConvitesDeRats
            .Where(c => c.Id == conviteId && c.PessoaId == pessoaId && c.RespondidoEm == null && contexto.Rats.Any(r => r.Id == c.RatsId))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.RespondidoEm, instante).SetProperty(c => c.Aceito, aceitar), ct);
        if (alteradas == 0)
        {
            return false;
        }

        if (aceitar)
        {
            var ratsId = await contexto.ConvitesDeRats.Where(c => c.Id == conviteId).Select(c => c.RatsId).SingleAsync(ct);
            // A transação é desfeita: o convite continua pendente até a pendência anterior ser resolvida.
            if (await contexto.Pendencias.AnyAsync(p => p.GrupoId == ratsId && p.PessoaId == pessoaId && p.Decisao == null, ct))
            {
                throw new OperacaoRecusadaException("pendencia_aberta");
            }

            // Quem volta reativa a própria linha; a saída anterior continua registrada em "saidas".
            var voltou = await contexto.MembrosDeRats.Where(m => m.RatsId == ratsId && m.PessoaId == pessoaId)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.SaiuEm, (DateTimeOffset?)null), ct);
            if (voltou == 0)
            {
                contexto.MembrosDeRats.Add(new MembroDeRatsRegistro { RatsId = ratsId, PessoaId = pessoaId, EntrouEm = instante });
                await contexto.SaveChangesAsync(ct);
            }
        }

        await transacao.CommitAsync(ct);
        contexto.ChangeTracker.Clear();
        return true;
    }
}
