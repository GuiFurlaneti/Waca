using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;
using Waca.Application.Vaquinhas;
using Waca.Domain.Vaquinhas;
using Waca.Infrastructure.Persistencia.Configuracoes;
using Waca.Infrastructure.Persistencia.Entidades;
using Waca.Infrastructure.Persistencia.Mapeamento;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>
/// Implementação de <see cref="IRepositorioVaquinhas"/> com EF Core e PostgreSQL.
/// </summary>
/// <remarks>
/// Falhas do banco são propagadas sem conversão; a Application decide como tratá-las.
/// </remarks>
public sealed class RepositorioVaquinhas : IRepositorioVaquinhas, IRepositorioDaCotaDoCriador
{
    private readonly WacaDbContext _contexto;

    public RepositorioVaquinhas(WacaDbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    /// <summary>
    /// Insere a vaquinha e só conclui depois que o banco confirma a gravação.
    /// </summary>
    /// <remarks>
    /// Se a gravação falhar (inclusive por identificador repetido), o registro deixa de ser acompanhado
    /// pelo contexto, para que uma nova chamada de <c>SaveChanges</c> não tente inseri-lo outra vez.
    /// </remarks>
    public async Task AdicionarAsync(Vaquinha vaquinha, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(vaquinha);

        var entrada = _contexto.Vaquinhas.Add(VaquinhaMapeamento.ParaRegistro(vaquinha));
        var criador = AdicionarCriador(vaquinha);
        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            entrada.State = EntityState.Detached;
            Descartar(criador);
            throw;
        }
    }

    /// <summary>
    /// Insere a vaquinha e o registro da chave na mesma gravação (uma transação). Se a chave do organizador já existe
    /// (inclusive por pedido simultâneo, decidido pela chave primária), nada é gravado e a vaquinha original é devolvida.
    /// </summary>
    public async Task<Vaquinha> AdicionarComChaveAsync(Vaquinha vaquinha, string chave, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(vaquinha);
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);

        var entradaVaquinha = _contexto.Vaquinhas.Add(VaquinhaMapeamento.ParaRegistro(vaquinha));
        var criador = AdicionarCriador(vaquinha);
        var entradaChave = _contexto.Idempotencias.Add(new IdempotenciaVaquinhaRegistro
        {
            OrganizadorId = vaquinha.OrganizadorId,
            Chave = chave,
            VaquinhaId = vaquinha.Id,
            CriadaEm = vaquinha.CriadaEm,
        });

        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
            return vaquinha;
        }
        catch (DbUpdateException falha) when (falha.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IdempotenciaVaquinhaRegistroConfiguracao.NomeDaChavePrimaria,
        })
        {
            entradaVaquinha.State = EntityState.Detached;
            entradaChave.State = EntityState.Detached;
            Descartar(criador);

            var original = await _contexto.Vaquinhas
                .AsNoTracking()
                .Where(v => _contexto.Idempotencias
                    .Any(i => i.OrganizadorId == vaquinha.OrganizadorId && i.Chave == chave && i.VaquinhaId == v.Id))
                .SingleAsync(cancellationToken);
            return VaquinhaMapeamento.ParaDominio(original);
        }
        catch
        {
            entradaVaquinha.State = EntityState.Detached;
            entradaChave.State = EntityState.Detached;
            Descartar(criador);
            throw;
        }
    }

    // A participação do organizador entra na mesma gravação da vaquinha: ou existem as duas, ou nenhuma. Não há
    // convite de origem. A repetição do pedido é descartada junto, pela chave de idempotência.
    private EntityEntry<ParticipacaoRegistro>? AdicionarCriador(Vaquinha vaquinha) =>
        vaquinha.CotaDoCriador is { } cota
            ? _contexto.Participacoes.Add(new ParticipacaoRegistro
            {
                Id = Guid.CreateVersion7(),
                VaquinhaId = vaquinha.Id,
                PessoaId = vaquinha.OrganizadorId,
                Cota = cota,
                AtivadaEm = vaquinha.CriadaEm,
            })
            : null;

    private static void Descartar(EntityEntry? entrada)
    {
        if (entrada is not null)
        {
            entrada.State = EntityState.Detached;
        }
    }

    public async Task<bool> EntrarAsync(Guid vaquinhaId, Guid pessoaId, decimal cota, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var entrada = _contexto.Participacoes.Add(new ParticipacaoRegistro
        {
            Id = Guid.CreateVersion7(),
            VaquinhaId = vaquinhaId,
            PessoaId = pessoaId,
            Cota = cota,
            AtivadaEm = agora,
        });
        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException falha) when (falha.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ParticipacaoRegistroConfiguracao.IndiceDePessoaPorVaquinha,
        })
        {
            return false;
        }
        finally
        {
            Descartar(entrada);
        }
    }

    public async Task<Vaquinha?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var registro = await _contexto.Vaquinhas
            .AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == id, cancellationToken);

        return registro is null ? null : VaquinhaMapeamento.ParaDominio(registro, await _contexto.Administradores.AsNoTracking()
            .Where(a => a.GrupoId == id && _contexto.Participacoes.Any(p => p.VaquinhaId == id && p.PessoaId == a.PessoaId && p.SaiuEm == null))
            .Select(a => a.PessoaId).ToListAsync(cancellationToken));
    }

    /// <summary>
    /// Vaquinhas do organizador informado. O filtro é aplicado na consulta SQL.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma linha não representa uma vaquinha válida.</exception>
    public async Task<IReadOnlyList<Vaquinha>> ListarPorOrganizadorAsync(Guid organizadorId, CancellationToken cancellationToken)
    {
        var registros = await _contexto.Vaquinhas
            .AsNoTracking()
            .Where(v => v.OrganizadorId == organizadorId)
            .OrderByDescending(v => v.CriadaEm)
            .ThenByDescending(v => v.Id)
            .ToListAsync(cancellationToken);

        return registros.Select(r => VaquinhaMapeamento.ParaDominio(r)).ToArray();
    }
}
