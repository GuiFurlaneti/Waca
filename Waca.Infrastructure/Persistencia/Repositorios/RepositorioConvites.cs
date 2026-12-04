using Microsoft.EntityFrameworkCore;
using Npgsql;
using Waca.Application.Convites;
using Waca.Domain.Convites;
using Waca.Infrastructure.Persistencia.Configuracoes;
using Waca.Infrastructure.Persistencia.Entidades;
using Waca.Infrastructure.Persistencia.Mapeamento;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Implementação de <see cref="IRepositorioConvites"/> com EF Core e PostgreSQL.</summary>
/// <remarks>Falhas do banco são propagadas sem conversão; a Application decide como tratá-las.</remarks>
public sealed class RepositorioConvites : IRepositorioConvites
{
    private readonly WacaDbContext _contexto;

    public RepositorioConvites(WacaDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    /// <summary>
    /// Em uma transação: serializa as emissões da mesma vaquinha e e-mail (bloqueio consultivo de transação),
    /// verifica se há convite aceito ou pendente e só então insere.
    /// </summary>
    public async Task<ResultadoDaEmissao> AdicionarSeNaoHouverPendenteAsync(Convite convite, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(convite);

        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        var chave = $"convite:{convite.VaquinhaId:N}:{convite.Email}";
        await _contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", cancellationToken);

        if (await _contexto.Convites.AnyAsync(c => c.VaquinhaId == convite.VaquinhaId && c.Email == convite.Email && c.AceitoEm != null
            && !_contexto.Participacoes.Any(p => p.ConviteId == c.Id && p.SaiuEm != null), cancellationToken))
        {
            return ResultadoDaEmissao.JaParticipa;
        }

        var jaExiste = await _contexto.Convites.AnyAsync(
            c => c.VaquinhaId == convite.VaquinhaId
                && c.Email == convite.Email
                && c.AceitoEm == null
                && c.RevogadoEm == null
                && c.RecusadoEm == null
                && c.ExpiraEm > agora,
            cancellationToken);
        if (jaExiste)
        {
            return ResultadoDaEmissao.JaPendente;
        }

        _contexto.Convites.Add(ConviteMapeamento.ParaRegistro(convite));
        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        catch
        {
            _contexto.ChangeTracker.Clear();
            throw;
        }

        return ResultadoDaEmissao.Criado;
    }

    public async Task<IReadOnlyList<Convite>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var registros = await _contexto.Convites
            .AsNoTracking()
            .Where(c => c.VaquinhaId == vaquinhaId)
            .OrderByDescending(c => c.CriadoEm)
            .ThenByDescending(c => c.Id)
            .ToListAsync(cancellationToken);

        return registros.Select(ConviteMapeamento.ParaDominio).ToArray();
    }

    public async Task<Convite?> ObterAsync(Guid vaquinhaId, Guid conviteId, CancellationToken cancellationToken)
    {
        var registro = await _contexto.Convites
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.VaquinhaId == vaquinhaId && c.Id == conviteId, cancellationToken);

        return registro is null ? null : ConviteMapeamento.ParaDominio(registro);
    }

    public async Task<bool> RevogarAsync(Guid vaquinhaId, Guid conviteId, DateTimeOffset em, CancellationToken cancellationToken)
    {
        var alteradas = await _contexto.Convites
            .Where(c => c.VaquinhaId == vaquinhaId && c.Id == conviteId && c.RevogadoEm == null && c.AceitoEm == null && c.RecusadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.RevogadoEm, em.ToUniversalTime()), cancellationToken);

        return alteradas > 0;
    }

    public async Task<IReadOnlyList<ConviteRecebidoDados>> ListarRecebidosAsync(string email, CancellationToken cancellationToken)
    {
        var linhas = await ConsultaDeRecebidos()
            .Where(x => x.Convite.Email == email)
            .OrderByDescending(x => x.Convite.CriadoEm)
            .ThenByDescending(x => x.Convite.Id)
            .ToListAsync(cancellationToken);

        return linhas.Select(x => new ConviteRecebidoDados(ConviteMapeamento.ParaDominio(x.Convite), x.NomeDaVaquinha)).ToArray();
    }

    public async Task<ConviteRecebidoDados?> ObterRecebidoAsync(Guid conviteId, string email, CancellationToken cancellationToken)
    {
        var linha = await ConsultaDeRecebidos()
            .Where(x => x.Convite.Id == conviteId && x.Convite.Email == email)
            .SingleOrDefaultAsync(cancellationToken);

        return linha is null ? null : new ConviteRecebidoDados(ConviteMapeamento.ParaDominio(linha.Convite), linha.NomeDaVaquinha);
    }

    /// <summary>
    /// Transação única: o UPDATE condicional só afeta um convite ainda pendente (não encerrado e não expirado em
    /// <paramref name="agora"/>) do e-mail informado; a participação só é inserida se ele afetou uma linha. A unicidade
    /// por pessoa e vaquinha é garantida pelo índice único.
    /// </summary>
    public async Task<ResultadoDoAceite> AceitarAsync(Guid conviteId, string email, Guid pessoaId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var instante = agora.ToUniversalTime();
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);

        var alteradas = await _contexto.Convites
            .Where(c => c.Id == conviteId
                && c.Email == email
                && c.RevogadoEm == null
                && c.AceitoEm == null
                && c.RecusadoEm == null
                && c.ExpiraEm > instante)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.AceitoEm, instante), cancellationToken);
        if (alteradas == 0)
        {
            return ResultadoDoAceite.NaoPendente;
        }

        var origem = await _contexto.Convites.Where(c => c.Id == conviteId).Select(c => new { c.VaquinhaId, c.Cota }).SingleAsync(cancellationToken);
        var participacao = _contexto.Participacoes.Add(new ParticipacaoRegistro
        {
            Id = Guid.CreateVersion7(),
            VaquinhaId = origem.VaquinhaId,
            PessoaId = pessoaId,
            ConviteId = conviteId,
            Cota = origem.Cota,
            AtivadaEm = instante,
        });

        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
            return ResultadoDoAceite.Aceito;
        }
        catch (DbUpdateException falha) when (falha.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ParticipacaoRegistroConfiguracao.IndiceDePessoaPorVaquinha,
        })
        {
            // A transação é desfeita ao ser descartada: o aceite do convite também não permanece.
            participacao.State = EntityState.Detached;
            return ResultadoDoAceite.JaParticipa;
        }
        catch
        {
            _contexto.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<bool> RecusarAsync(Guid conviteId, string email, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var instante = agora.ToUniversalTime();
        var alteradas = await _contexto.Convites
            .Where(c => c.Id == conviteId
                && c.Email == email
                && c.RevogadoEm == null
                && c.AceitoEm == null
                && c.RecusadoEm == null
                && c.ExpiraEm > instante)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.RecusadoEm, instante), cancellationToken);

        return alteradas > 0;
    }

    private IQueryable<LinhaDeConviteRecebido> ConsultaDeRecebidos() =>
        from convite in _contexto.Convites.AsNoTracking()
        join vaquinha in _contexto.Vaquinhas.AsNoTracking() on convite.VaquinhaId equals vaquinha.Id
        select new LinhaDeConviteRecebido { Convite = convite, NomeDaVaquinha = vaquinha.Nome };

    private sealed class LinhaDeConviteRecebido
    {
        public ConviteRegistro Convite { get; init; } = null!;

        public string NomeDaVaquinha { get; init; } = null!;
    }
}
