using Microsoft.EntityFrameworkCore;
using Waca.Application.Comum;
using Waca.Application.Notificacoes;
using Waca.Application.Rats;
using Waca.Domain.Participacoes;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Lê os registros que viram aviso e guarda a central de cada pessoa. Grupos excluídos ficam de fora pelo filtro do contexto.</summary>
public sealed class RepositorioDeNotificacoes : IRepositorioDeNotificacoes
{
    private readonly WacaDbContext _contexto;

    public RepositorioDeNotificacoes(WacaDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public async Task<FatosRecentes> FatosAsync(Guid pessoaId, DateOnly vencimentoDe, DateOnly vencimentoAte, DateTimeOffset desde, CancellationToken ct)
    {
        var meus = _contexto.Acertos.AsNoTracking().Where(a => a.DonoId == pessoaId && a.ExcluidoEm == null);

        var parcelas = await meus.Where(a => a.BaixadoEm == null && a.Data >= vencimentoDe && a.Data <= vencimentoAte)
            .Select(a => new { a.Id, a.Tipo, a.Descricao, a.Data, a.CriadoEm })
            .ToListAsync(ct);

        var pagamentos = await _contexto.PagamentosDeAcertos.AsNoTracking()
            .Where(p => p.CanceladoEm == null && p.RegistradoEm >= desde)
            .Join(meus, p => p.AcertoId, a => a.Id, (p, a) => new PagamentoDeAcertoFeito(p.Id, a.Id, a.Tipo, a.Descricao, p.Valor))
            .ToListAsync(ct);

        // Quitado é o compromisso inteiro: nenhuma parcela dele pode continuar em aberto.
        var quitados = await meus.Where(a => a.BaixadoEm >= desde)
            .Where(a => a.ParcelamentoId == null || !meus.Any(o => o.ParcelamentoId == a.ParcelamentoId && o.BaixadoEm == null))
            .Select(a => new { Chave = a.ParcelamentoId ?? a.Id, a.Id, a.Descricao })
            .ToListAsync(ct);

        var meusRats = _contexto.Rats.AsNoTracking()
            .Where(r => _contexto.MembrosDeRats.Any(m => m.RatsId == r.Id && m.PessoaId == pessoaId && m.SaiuEm == null));
        var operacoes = _contexto.OperacoesDeRats.AsNoTracking()
            .Where(o => o.CriadaEm >= desde && !_contexto.OperacoesDeRats.Any(e => e.EstornaId == o.Id));

        var despesas = await operacoes
            .Where(o => o.Tipo == TipoDeOperacao.Despesa && (o.De == pessoaId || _contexto.ParcelasDeRats.Any(p => p.OperacaoId == o.Id && p.PessoaId == pessoaId)))
            .Join(meusRats, o => o.RatsId, r => r.Id, (o, r) => new DespesaDeRatsFeita(o.Id, r.Id, r.Nome, o.Descricao ?? "Despesa", o.Valor))
            .ToListAsync(ct);

        var reembolsos = await operacoes
            .Where(o => o.Tipo == TipoDeOperacao.Acerto && (o.De == pessoaId || o.Para == pessoaId))
            .Join(meusRats, o => o.RatsId, r => r.Id, (o, r) => new ReembolsoFeito(o.Id, r.Id, r.Nome, o.Valor, o.Para == pessoaId))
            .ToListAsync(ct);

        // Correção de um lançamento (SubstituiId) não é uma contribuição nova.
        var contribuicoes = await (
            from p in _contexto.Pagamentos.AsNoTracking()
            join part in _contexto.Participacoes.AsNoTracking() on p.ParticipacaoId equals part.Id
            join v in _contexto.Vaquinhas.AsNoTracking() on part.VaquinhaId equals v.Id
            where part.PessoaId == pessoaId && p.Status == StatusPagamento.Confirmado && p.ExcluidoEm == null && p.SubstituiId == null && p.DeclaradoEm >= desde
            select new ContribuicaoFeita(p.Id, v.Id, v.Nome, p.Valor, v.OrganizadorId == pessoaId || _contexto.Administradores.Any(a => a.GrupoId == v.Id && a.PessoaId == pessoaId))).ToListAsync(ct);

        return new FatosRecentes(
            [.. parcelas.Select(a => new ParcelaAberta(a.Id, a.Tipo, a.Descricao, a.Data, Calendario.Dia(a.CriadoEm)))],
            pagamentos,
            [.. quitados.DistinctBy(q => q.Chave).Select(q => new CompromissoQuitado(q.Chave, q.Id, q.Descricao))],
            despesas,
            reembolsos,
            contribuicoes);
    }

    public async Task GuardarNovosAsync(Guid pessoaId, IReadOnlyList<(Guid Id, Aviso Aviso, bool Descartado)> avisos, DateTimeOffset agora, CancellationToken ct)
    {
        if (avisos.Count == 0)
        {
            return;
        }

        var chaves = avisos.Select(a => a.Aviso.Chave).ToList();
        var existentes = await _contexto.Set<NotificacaoRegistro>().AsNoTracking()
            .Where(n => n.PessoaId == pessoaId && chaves.Contains(n.Chave))
            .Select(n => n.Chave)
            .ToListAsync(ct);
        foreach (var (id, aviso, descartado) in avisos.Where(a => !existentes.Contains(a.Aviso.Chave)))
        {
            // ON CONFLICT: duas abas abrindo juntas não duplicam nem derrubam a consulta.
            await _contexto.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO notificacoes (id, pessoa_id, chave, modo, categoria, titulo, descricao, destino, criada_em, descartada)
                VALUES ({id}, {pessoaId}, {aviso.Chave}, {aviso.Modo}, {aviso.Categoria}, {aviso.Titulo}, {aviso.Descricao}, {aviso.Destino}, {agora}, {descartado})
                ON CONFLICT (pessoa_id, chave) DO NOTHING
                """, ct);
        }
    }

    public async Task<Central> ListarAsync(Guid pessoaId, int limite, DateOnly hoje, CancellationToken ct)
    {
        var visiveis = _contexto.Set<NotificacaoRegistro>().AsNoTracking().Where(n => n.PessoaId == pessoaId && !n.Descartada);
        var itens = await visiveis.OrderByDescending(n => n.CriadaEm).ThenByDescending(n => n.Id)
            .Take(limite)
            .Select(n => new AvisoNaCentral(n.Id, n.Modo, n.Categoria, n.Titulo, n.Descricao, n.Destino, n.CriadaEm, n.LidaEm != null))
            .ToListAsync(ct);
        const string prefixo = "#/acertos/";
        var ids = itens.Where(i => i.Destino.StartsWith(prefixo, StringComparison.Ordinal)).Select(i => Guid.Parse(i.Destino.AsSpan(prefixo.Length))).Distinct().ToList();
        var parcelas = await _contexto.Acertos.AsNoTracking()
            .Where(a => a.DonoId == pessoaId && ids.Contains(a.Id))
            .Select(a => new { a.Id, a.Data, a.BaixadoEm, a.ExcluidoEm })
            .ToDictionaryAsync(a => prefixo + a.Id, ct);
        string? Situacao(string destino) => !parcelas.TryGetValue(destino, out var p) ? null
            : p.ExcluidoEm is not null ? "Excluído"
            : p.BaixadoEm is not null ? "Quitada"
            : p.Data < hoje ? "Vencida" : null;
        return new Central([.. itens.Select(i => i with { Situacao = Situacao(i.Destino) })], await visiveis.CountAsync(n => n.LidaEm == null, ct));
    }

    public async Task<bool> MarcarLidoAsync(Guid pessoaId, Guid? id, DateTimeOffset agora, CancellationToken ct)
    {
        var daPessoa = _contexto.Set<NotificacaoRegistro>().Where(n => n.PessoaId == pessoaId && (id == null || n.Id == id));
        var marcados = await daPessoa.Where(n => n.LidaEm == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.LidaEm, agora), ct);
        return id == null || marcados > 0 || await daPessoa.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<string>> DesligadasAsync(Guid pessoaId, CancellationToken ct)
    {
        var texto = await _contexto.Set<PreferenciaDeNotificacaoRegistro>().AsNoTracking()
            .Where(p => p.PessoaId == pessoaId)
            .Select(p => p.Desligadas)
            .SingleOrDefaultAsync(ct);
        return texto?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
    }

    public Task SalvarDesligadasAsync(Guid pessoaId, IReadOnlyList<string> desligadas, CancellationToken ct)
    {
        var texto = string.Join(',', desligadas);
        return _contexto.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO notificacoes_preferencias (pessoa_id, desligadas) VALUES ({pessoaId}, {texto})
            ON CONFLICT (pessoa_id) DO UPDATE SET desligadas = excluded.desligadas
            """, ct);
    }
}
