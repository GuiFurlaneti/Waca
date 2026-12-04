using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Grupos;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>Persistência dos Acertos. A chave PIX de terceiros é cifrada, como as do perfil.</summary>
public sealed class RepositorioDeAcertos : IRepositorioDeAcertos
{
    private readonly WacaDbContext _contexto;
    private readonly IDataProtector _protetor;

    public RepositorioDeAcertos(WacaDbContext contexto, IDataProtectionProvider protecao)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(protecao);
        _contexto = contexto;
        _protetor = protecao.CreateProtector("Waca.Acertos.v1");
    }

    public async Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (chave is not null && await IdDaChaveAsync(donoId, chave, cancellationToken) is { } existente)
        {
            return existente;
        }

        var registro = new AcertoRegistro { Id = id, DonoId = donoId, ChaveDeCriacao = chave, CriadoEm = agora, AtualizadoEm = agora };
        Copiar(conteudo, registro);
        _contexto.Add(registro);
        try
        {
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (chave is not null && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duplo envio simultâneo: vale o que chegou primeiro.
            _contexto.ChangeTracker.Clear();
            return await IdDaChaveAsync(donoId, chave, cancellationToken) ?? throw new AcertoNaoEncontradoException();
        }

        return id;
    }

    public async Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken)
    {
        var registro = await Meus(donoId).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        return registro is null ? null : Converter(registro);
    }

    public async Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken)
    {
        var consulta = Meus(donoId).AsNoTracking();
        consulta = filtro switch
        {
            FiltroDeAcertos.Baixados => consulta.Where(a => a.BaixadoEm != null),
            FiltroDeAcertos.Receber => consulta.Where(a => a.BaixadoEm == null && a.Tipo == TipoDeAcerto.Receber),
            FiltroDeAcertos.Pagar => consulta.Where(a => a.BaixadoEm == null && a.Tipo == TipoDeAcerto.Pagar),
            _ => consulta,
        };

        var total = await consulta.CountAsync(cancellationToken);
        // Baixados: pela baixa mais recente. Nas demais listas, os ativos vêm antes.
        var ordenada = filtro == FiltroDeAcertos.Baixados
            ? consulta.OrderByDescending(a => a.BaixadoEm)
            : consulta.OrderBy(a => a.BaixadoEm != null).ThenByDescending(a => a.Data);
        var itens = await ordenada
            .ThenByDescending(a => a.CriadoEm)
            .ThenBy(a => a.Id)
            .Skip((paginacao.Pagina - 1) * paginacao.Tamanho)
            .Take(paginacao.Tamanho)
            .ToListAsync(cancellationToken);

        return new Pagina<Acerto>([.. itens.Select(Converter)], paginacao.Pagina, paginacao.Tamanho, total);
    }

    public async Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken)
    {
        var somas = await Meus(donoId)
            .Where(a => a.BaixadoEm == null)
            .GroupBy(a => a.Tipo)
            .Select(g => new { Tipo = g.Key, Total = g.Sum(a => a.Valor) })
            .ToListAsync(cancellationToken);
        decimal De(string tipo) => somas.FirstOrDefault(s => s.Tipo == tipo)?.Total ?? 0m;
        return new TotaisDeAcertos(De(TipoDeAcerto.Receber), De(TipoDeAcerto.Pagar));
    }

    public Task EditarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarAsync(donoId, id, agora, registro =>
        {
            if (registro.BaixadoEm is not null)
            {
                throw new AcertoBaixadoException();
            }

            var antes = Converter(registro).Conteudo;
            var mudancas = Campos(antes).Zip(Campos(conteudo))
                .Where(p => p.First.Valor != p.Second.Valor)
                .Select(p => (p.First.Campo, Anterior: p.First.Valor, Novo: p.Second.Valor))
                // O histórico também não guarda chave PIX em texto claro.
                .Select(m => m.Campo == "chave_pix" ? (m.Campo, Cifrar(m.Anterior), Cifrar(m.Novo)) : m)
                .ToList();
            if (mudancas.Count > 0)
            {
                Copiar(conteudo, registro);
            }

            return mudancas;
        }, cancellationToken);

    public Task BaixarAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarAsync(donoId, id, agora, registro =>
        {
            if (registro.BaixadoEm is not null)
            {
                throw new AcertoBaixadoException();
            }

            registro.BaixadoEm = agora;
            return [("baixa", null, null)];
        }, cancellationToken);

    public Task ExcluirAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarAsync(donoId, id, agora, registro =>
        {
            registro.ExcluidoEm = agora;
            return [("exclusao", null, null)];
        }, cancellationToken);

    private IQueryable<AcertoRegistro> Meus(Guid donoId) => _contexto.Acertos.Where(a => a.DonoId == donoId && a.ExcluidoEm == null);

    private async Task<Guid?> IdDaChaveAsync(Guid donoId, string chave, CancellationToken ct) =>
        await _contexto.Acertos.Where(a => a.DonoId == donoId && a.ChaveDeCriacao == chave).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);

    /// <summary>Com a linha bloqueada, para que baixa e edição simultâneas não se sobreponham.</summary>
    private async Task AlterarAsync(
        Guid donoId, Guid id, DateTimeOffset agora, Func<AcertoRegistro, List<(string Campo, string? Anterior, string? Novo)>> alterar, CancellationToken ct)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(ct);
        var registro = (await _contexto.Acertos
                .FromSql($"SELECT * FROM acertos WHERE id = {id} AND dono_id = {donoId} AND excluido_em IS NULL FOR UPDATE")
                .ToListAsync(ct))
            .SingleOrDefault() ?? throw new AcertoNaoEncontradoException();

        var mudancas = alterar(registro);
        if (mudancas.Count > 0)
        {
            registro.AtualizadoEm = agora;
            _contexto.AddRange(mudancas.Select(m => new AlteracaoDeAcertoRegistro { AcertoId = id, Campo = m.Campo, Anterior = m.Anterior, Novo = m.Novo, AlteradoEm = agora }));
            await _contexto.SaveChangesAsync(ct);
        }

        await transacao.CommitAsync(ct);
    }

    private static IEnumerable<(string Campo, string? Valor)> Campos(ConteudoDoAcerto c) =>
    [
        ("tipo", c.Tipo),
        ("nome", c.Nome),
        ("descricao", c.Descricao),
        ("data", c.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        ("categoria", c.Categoria),
        ("valor", c.Valor.ToString("0.00", CultureInfo.InvariantCulture)),
        ("chave_pix", c.ChavePix),
    ];

    private string? Cifrar(string? texto) => texto is null ? null : _protetor.Protect(texto);

    private void Copiar(ConteudoDoAcerto c, AcertoRegistro r)
    {
        r.Tipo = c.Tipo;
        r.Nome = c.Nome;
        r.Descricao = c.Descricao;
        r.Data = c.Data;
        r.Categoria = c.Categoria;
        r.Valor = c.Valor;
        r.ChavePixCifrada = Cifrar(c.ChavePix);
    }

    private Acerto Converter(AcertoRegistro r) => new(
        r.Id,
        new ConteudoDoAcerto(r.Tipo, r.Nome, r.Descricao, r.Data, r.Categoria, r.Valor, r.ChavePixCifrada is null ? null : _protetor.Unprotect(r.ChavePixCifrada)),
        r.CriadoEm,
        r.AtualizadoEm,
        r.BaixadoEm);
}
