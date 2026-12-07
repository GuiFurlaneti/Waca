using Microsoft.EntityFrameworkCore;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Application.Pagamentos;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>
/// Implementação de <see cref="IRepositorioFinanceiro"/>. A participação é reconstituída pelo domínio
/// (<see cref="Participacao.Reconstituir"/>), que revalida as regras; uma linha incoerente gera
/// <see cref="InvalidOperationException"/> em vez de ser corrigida.
/// </summary>
public sealed class RepositorioFinanceiro : IRepositorioFinanceiro, IRepositorioDeRegistros
{
    private readonly WacaDbContext _contexto;

    public RepositorioFinanceiro(WacaDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public async Task<ParticipacaoFinanceira?> ObterDaPessoaAsync(Guid vaquinhaId, Guid pessoaId, CancellationToken cancellationToken)
    {
        var linha = await ConsultaDeParticipacoes()
            .Where(x => x.Participacao.VaquinhaId == vaquinhaId && x.Participacao.PessoaId == pessoaId && x.Participacao.SaiuEm == null)
            .SingleOrDefaultAsync(cancellationToken);

        return linha is null ? null : await ReconstituirAsync(linha, cancellationToken);
    }

    public async Task<ParticipacaoFinanceira?> ObterPorPagamentoAsync(Guid vaquinhaId, Guid pagamentoId, CancellationToken cancellationToken)
    {
        var participacaoId = await _contexto.Pagamentos
            .AsNoTracking()
            .Where(p => p.Id == pagamentoId)
            .Select(p => (Guid?)p.ParticipacaoId)
            .SingleOrDefaultAsync(cancellationToken);
        if (participacaoId is null)
        {
            return null;
        }

        var linha = await ConsultaDeParticipacoes()
            .Where(x => x.Participacao.Id == participacaoId && x.Participacao.VaquinhaId == vaquinhaId)
            .SingleOrDefaultAsync(cancellationToken);

        return linha is null ? null : await ReconstituirAsync(linha, cancellationToken);
    }

    public async Task<IReadOnlyList<ParticipacaoFinanceira>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var linhas = await ConsultaDeParticipacoes()
            .Where(x => x.Participacao.VaquinhaId == vaquinhaId && x.Participacao.SaiuEm == null)
            .OrderBy(x => x.Participacao.AtivadaEm)
            .ThenBy(x => x.Participacao.Id)
            .ToListAsync(cancellationToken);

        var resultado = new List<ParticipacaoFinanceira>(linhas.Count);
        foreach (var linha in linhas)
        {
            resultado.Add(await ReconstituirAsync(linha, cancellationToken));
        }

        return resultado;
    }

    public async Task ModificarAsync(Guid participacaoId, Action<Participacao> mutacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mutacao);

        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serializa as operações sobre a mesma participação: a regra da cota é verificada sobre o estado gravado.
            await _contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM participacoes WHERE id = {participacaoId} FOR UPDATE", cancellationToken);

            var linha = await ConsultaDeParticipacoes()
                .Where(x => x.Participacao.Id == participacaoId)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"A participação {participacaoId} não existe.");

            var registros = await _contexto.Pagamentos.Where(p => p.ParticipacaoId == participacaoId && p.ExcluidoEm == null).ToListAsync(cancellationToken);
            var alteracoes = await _contexto.AlteracoesDeCota.AsNoTracking().Where(a => a.ParticipacaoId == participacaoId).ToListAsync(cancellationToken);
            var participacao = Reconstituir(linha, registros, alteracoes);

            mutacao(participacao);

            foreach (var alteracao in participacao.AlteracoesCota.Where(a => !alteracoes.Exists(r => r.Id == a.Id)))
            {
                _contexto.AlteracoesDeCota.Add(new AlteracaoCotaRegistro
                {
                    Id = alteracao.Id,
                    ParticipacaoId = participacaoId,
                    ValorAnterior = alteracao.ValorAnterior.Valor,
                    NovoValor = alteracao.NovoValor.Valor,
                    AlteradoPor = alteracao.AlteradoPor,
                    AlteradoEm = alteracao.AlteradoEm,
                });
            }

            if (participacao.Cota.Valor != linha.Cota)
            {
                await _contexto.Participacoes
                    .Where(p => p.Id == participacaoId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Cota, participacao.Cota.Valor), cancellationToken);
            }

            foreach (var pagamento in participacao.Pagamentos)
            {
                var registro = registros.Find(r => r.Id == pagamento.Id);
                if (registro is null)
                {
                    _contexto.Pagamentos.Add(new PagamentoRegistro
                    {
                        Id = pagamento.Id,
                        ParticipacaoId = participacaoId,
                        Valor = pagamento.Valor.Valor,
                        Status = pagamento.Status,
                        DeclaradoPor = pagamento.DeclaradoPor,
                        DeclaradoEm = pagamento.DeclaradoEm,
                        DecididoPor = pagamento.DecididoPor,
                        DecididoEm = pagamento.DecididoEm,
                        Justificativa = pagamento.Justificativa,
                    });
                }
                else
                {
                    registro.Status = pagamento.Status;
                    registro.DecididoPor = pagamento.DecididoPor;
                    registro.DecididoEm = pagamento.DecididoEm;
                    registro.Justificativa = pagamento.Justificativa;
                }
            }

            await _contexto.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        catch
        {
            _contexto.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<IReadOnlyList<RegistroDePagamento>> ListarRegistrosAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var linhas = await (
            from pagamento in _contexto.Pagamentos.AsNoTracking()
            join participacao in _contexto.Participacoes.AsNoTracking() on pagamento.ParticipacaoId equals participacao.Id
            join c in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals (Guid?)c.Id into convites
            from convite in convites.DefaultIfEmpty()
            join f in _contexto.Perfis.AsNoTracking() on participacao.PessoaId equals f.PessoaId into perfis
            from perfil in perfis.DefaultIfEmpty()
            join vaquinha in _contexto.Vaquinhas.AsNoTracking() on participacao.VaquinhaId equals vaquinha.Id
            where participacao.VaquinhaId == vaquinhaId && pagamento.Status == StatusPagamento.Confirmado
            orderby pagamento.DeclaradoEm descending, pagamento.Id descending
            select new { Pagamento = pagamento, participacao.PessoaId, Nome = perfil.Apelido ?? convite.Nome ?? perfil.Nome ?? "Organizador", DaVaquinha = vaquinha.Categoria }).ToListAsync(cancellationToken);

        return [.. linhas.Select(l => Converter(l.Pagamento, l.PessoaId, l.Nome, l.DaVaquinha))];
    }

    public async Task<Pagina<RegistroDePagamento>> PaginarRegistrosAsync(Guid vaquinhaId, Guid? participanteId, string? busca, string? categoria, Paginacao paginacao, CancellationToken cancellationToken)
    {
        var consulta =
            from pagamento in _contexto.Pagamentos.AsNoTracking()
            join participacao in _contexto.Participacoes.AsNoTracking() on pagamento.ParticipacaoId equals participacao.Id
            join c in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals (Guid?)c.Id into convites
            from convite in convites.DefaultIfEmpty()
            join f in _contexto.Perfis.AsNoTracking() on participacao.PessoaId equals f.PessoaId into perfis
            from perfil in perfis.DefaultIfEmpty()
            join vaquinha in _contexto.Vaquinhas.AsNoTracking() on participacao.VaquinhaId equals vaquinha.Id
            where participacao.VaquinhaId == vaquinhaId && pagamento.Status == StatusPagamento.Confirmado
            select new { Pagamento = pagamento, participacao.PessoaId, Nome = perfil.Apelido ?? convite.Nome ?? perfil.Nome ?? "Organizador", DaVaquinha = vaquinha.Categoria };
        if (participanteId is { } pessoa)
        {
            consulta = consulta.Where(x => x.PessoaId == pessoa);
        }

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = Busca.Padrao(busca);
            consulta = consulta.Where(x => EF.Functions.ILike(x.Pagamento.Titulo ?? "Pagamento", padrao, "\\") || EF.Functions.ILike(x.Nome, padrao, "\\"));
        }

        if (!string.IsNullOrEmpty(categoria))
        {
            consulta = consulta.Where(x => (x.DaVaquinha ?? x.Pagamento.Categoria ?? CategoriaDePagamento.Outros) == categoria);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var linhas = await consulta
            .OrderByDescending(x => x.Pagamento.DeclaradoEm).ThenByDescending(x => x.Pagamento.Id)
            .Skip(paginacao.Pular).Take(paginacao.Tamanho)
            .ToListAsync(cancellationToken);
        return new Pagina<RegistroDePagamento>([.. linhas.Select(l => Converter(l.Pagamento, l.PessoaId, l.Nome, l.DaVaquinha))], paginacao.Pagina, paginacao.Tamanho, total);
    }

    private static RegistroDePagamento Converter(PagamentoRegistro p, Guid pessoaId, string nome, string? categoriaDaVaquinha) =>
        new(p.Id, p.ParticipacaoId, pessoaId, nome, p.Valor, p.Titulo ?? "Pagamento", p.Data ?? Calendario.Dia(p.DeclaradoEm),
            categoriaDaVaquinha ?? p.Categoria ?? CategoriaDePagamento.Outros, p.DeclaradoPor, p.DeclaradoEm, p.ExcluidoEm, p.ExcluidoPor, p.SubstituiId, p.EfetivadoPelaRegra);

    public async Task LancarAsync(NovoRegistro novo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(novo);
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var linha = await BloquearAsync(novo.ParticipacaoId, cancellationToken);
            if (novo.Chave is not null && await _contexto.Pagamentos.AnyAsync(p => p.DeclaradoPor == novo.Autor && p.Chave == novo.Chave, cancellationToken))
            {
                return;
            }

            if (novo.SubstituiId is { } substituido)
            {
                await MarcarExcluidoAsync(novo.ParticipacaoId, substituido, novo.Autor, novo.Agora, cancellationToken);
            }

            var registros = await _contexto.Pagamentos.AsNoTracking().Where(p => p.ParticipacaoId == novo.ParticipacaoId && p.ExcluidoEm == null).ToListAsync(cancellationToken);
            var alteracoes = await _contexto.AlteracoesDeCota.AsNoTracking().Where(a => a.ParticipacaoId == novo.ParticipacaoId).ToListAsync(cancellationToken);
            Pagamento pagamento;
            try
            {
                pagamento = Reconstituir(linha, registros, alteracoes).RegistrarPagamento(novo.Id, novo.Valor, novo.Autor, novo.Agora);
            }
            catch (InvalidOperationException)
            {
                throw new ValorExcedeDisponivelException();
            }

            // Uma correção sem categoria mantém a que o lançamento original tinha.
            var categoriaGravada = novo.Categoria ?? (novo.SubstituiId is { } anterior
                ? await _contexto.Pagamentos.AsNoTracking().Where(p => p.Id == anterior).Select(p => p.Categoria).SingleOrDefaultAsync(cancellationToken)
                : null);
            _contexto.Pagamentos.Add(new PagamentoRegistro
            {
                Id = pagamento.Id,
                ParticipacaoId = novo.ParticipacaoId,
                Valor = pagamento.Valor.Valor,
                Status = pagamento.Status,
                DeclaradoPor = pagamento.DeclaradoPor,
                DeclaradoEm = pagamento.DeclaradoEm,
                DecididoPor = pagamento.DecididoPor,
                DecididoEm = pagamento.DecididoEm,
                Titulo = novo.Titulo,
                Data = novo.Data,
                Categoria = categoriaGravada,
                Chave = novo.Chave,
                SubstituiId = novo.SubstituiId,
            });
            await _contexto.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        finally
        {
            _contexto.ChangeTracker.Clear();
        }
    }

    public async Task ExcluirAsync(Guid participacaoId, Guid pagamentoId, Guid autor, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        await BloquearAsync(participacaoId, cancellationToken);
        await MarcarExcluidoAsync(participacaoId, pagamentoId, autor, agora, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
    }

    private async Task<LinhaDeParticipacao> BloquearAsync(Guid participacaoId, CancellationToken cancellationToken)
    {
        await _contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM participacoes WHERE id = {participacaoId} FOR UPDATE", cancellationToken);
        return await ConsultaDeParticipacoes().Where(x => x.Participacao.Id == participacaoId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new PagamentoNaoEncontradoException();
    }

    private async Task MarcarExcluidoAsync(Guid participacaoId, Guid pagamentoId, Guid autor, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var instante = agora.ToUniversalTime();
        var alteradas = await _contexto.Pagamentos
            .Where(p => p.Id == pagamentoId && p.ParticipacaoId == participacaoId && p.ExcluidoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ExcluidoEm, instante).SetProperty(p => p.ExcluidoPor, autor), cancellationToken);
        if (alteradas != 1)
        {
            throw new PagamentoNaoEncontradoException();
        }
    }

    private IQueryable<LinhaDeParticipacao> ConsultaDeParticipacoes() =>
        from participacao in _contexto.Participacoes.AsNoTracking()
        join c in _contexto.Convites.AsNoTracking() on participacao.ConviteId equals (Guid?)c.Id into convites
        from convite in convites.DefaultIfEmpty()
        join f in _contexto.Perfis.AsNoTracking() on participacao.PessoaId equals f.PessoaId into perfis
        from perfil in perfis.DefaultIfEmpty()
        select new LinhaDeParticipacao { Participacao = participacao, Cota = participacao.Cota, Nome = perfil.Apelido ?? convite.Nome ?? perfil.Nome ?? "Organizador" };

    private async Task<ParticipacaoFinanceira> ReconstituirAsync(LinhaDeParticipacao linha, CancellationToken cancellationToken)
    {
        var registros = await _contexto.Pagamentos.AsNoTracking().Where(p => p.ParticipacaoId == linha.Participacao.Id && p.ExcluidoEm == null).ToListAsync(cancellationToken);
        var alteracoes = await _contexto.AlteracoesDeCota.AsNoTracking().Where(a => a.ParticipacaoId == linha.Participacao.Id).ToListAsync(cancellationToken);
        return new ParticipacaoFinanceira(Reconstituir(linha, registros, alteracoes), linha.Nome);
    }

    private static Participacao Reconstituir(LinhaDeParticipacao linha, List<PagamentoRegistro> registros, List<AlteracaoCotaRegistro> alteracoes)
    {
        try
        {
            return Participacao.Reconstituir(
                linha.Participacao.Id,
                linha.Participacao.VaquinhaId,
                linha.Participacao.PessoaId,
                ValorMonetario.Criar(linha.Cota),
                registros
                    .OrderBy(r => r.DeclaradoEm)
                    .ThenBy(r => r.Id)
                    .Select(r => new EstadoPagamento(r.Id, ValorMonetario.Criar(r.Valor), r.Status, r.DeclaradoPor, r.DeclaradoEm, r.DecididoPor, r.DecididoEm, r.Justificativa)),
                alteracoes
                    .OrderBy(a => a.AlteradoEm)
                    .ThenBy(a => a.Id)
                    .Select(a => new EstadoAlteracaoCota(a.Id, ValorMonetario.Criar(a.ValorAnterior), ValorMonetario.Criar(a.NovoValor), a.AlteradoPor, a.AlteradoEm)));
        }
        catch (ArgumentException excecao)
        {
            throw new InvalidOperationException($"A participação {linha.Participacao.Id} está inconsistente no banco: {excecao.Message}", excecao);
        }
    }

    private sealed class LinhaDeParticipacao
    {
        public ParticipacaoRegistro Participacao { get; init; } = null!;

        public decimal Cota { get; init; }

        public string Nome { get; init; } = null!;
    }
}
