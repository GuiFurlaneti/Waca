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

    public async Task<Guid> CriarParcelasAsync(Guid donoId, Guid parcelamentoId, IReadOnlyList<(Guid Id, ConteudoDoAcerto Conteudo)> parcelas,
        string? chave, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (chave is not null && await IdDaChaveAsync(donoId, chave, cancellationToken) is { } existente)
        {
            return existente;
        }

        for (var i = 0; i < parcelas.Count; i++)
        {
            var registro = new AcertoRegistro
            {
                Id = parcelas[i].Id, DonoId = donoId, ChaveDeCriacao = i == 0 ? chave : null, CriadoEm = agora, AtualizadoEm = agora,
                ParcelamentoId = parcelamentoId, Parcela = i + 1, Parcelas = parcelas.Count,
            };
            Copiar(parcelas[i].Conteudo, registro);
            _contexto.Add(registro);
        }

        try
        {
            // Um único SaveChanges: uma transação, então não há parcelamento pela metade.
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (chave is not null && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _contexto.ChangeTracker.Clear();
            return await IdDaChaveAsync(donoId, chave, cancellationToken) ?? throw new AcertoNaoEncontradoException();
        }

        return parcelas[0].Id;
    }

    public async Task<IReadOnlyList<Acerto>> ListarParcelasAsync(Guid donoId, Guid parcelamentoId, CancellationToken cancellationToken)
    {
        var registros = await Meus(donoId).AsNoTracking().Where(a => a.ParcelamentoId == parcelamentoId).OrderBy(a => a.Parcela).ToListAsync(cancellationToken);
        return await ComProgressoAsync(donoId, registros, cancellationToken);
    }

    public Task EditarParcelasAsync(Guid donoId, Guid parcelamentoId,
        Func<IReadOnlyList<Acerto>, IReadOnlyDictionary<Guid, ConteudoDoAcerto>> planejar, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarParcelasAsync(donoId, parcelamentoId, registros =>
        {
            var novos = planejar([.. registros.Select(r => Converter(r))]);
            foreach (var registro in registros.Where(r => r.BaixadoEm is null && novos.ContainsKey(r.Id)))
            {
                Registrar(registro, Aplicar(registro, novos[registro.Id]), agora);
            }
        }, cancellationToken);

    public Task ExcluirParcelasAbertasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarParcelasAsync(donoId, parcelamentoId, registros =>
        {
            var abertas = registros.Where(r => r.BaixadoEm is null).ToList();
            if (abertas.Count == 0)
            {
                throw new AcertoBaixadoException();
            }

            foreach (var registro in abertas)
            {
                registro.ExcluidoEm = agora;
                Registrar(registro, [("exclusao", null, null)], agora);
            }
        }, cancellationToken);

    public async Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken)
    {
        var registro = await Meus(donoId).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        return registro is null ? null : (await ComProgressoAsync(donoId, [registro], cancellationToken))[0];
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
        // Baixados: pela baixa mais recente. Nas demais listas, os ativos vêm antes, do vencimento mais próximo ao mais
        // distante, para as parcelas aparecerem na ordem em que vencem.
        var ordenada = filtro == FiltroDeAcertos.Baixados
            ? consulta.OrderByDescending(a => a.BaixadoEm)
            : consulta.OrderBy(a => a.BaixadoEm != null).ThenBy(a => a.BaixadoEm == null ? a.Data : DateOnly.MaxValue).ThenByDescending(a => a.Data);
        var itens = await ordenada
            .ThenByDescending(a => a.CriadoEm)
            .ThenBy(a => a.Parcela)
            .ThenBy(a => a.Id)
            .Skip((paginacao.Pagina - 1) * paginacao.Tamanho)
            .Take(paginacao.Tamanho)
            .ToListAsync(cancellationToken);

        return new Pagina<Acerto>(await ComProgressoAsync(donoId, itens, cancellationToken), paginacao.Pagina, paginacao.Tamanho, total);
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

            return Aplicar(registro, conteudo);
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

        Registrar(registro, alterar(registro), agora);
        await _contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
    }

    private async Task AlterarParcelasAsync(Guid donoId, Guid parcelamentoId, Action<List<AcertoRegistro>> alterar, CancellationToken ct)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(ct);
        var registros = await _contexto.Acertos
            .FromSql($"SELECT * FROM acertos WHERE parcelamento_id = {parcelamentoId} AND dono_id = {donoId} AND excluido_em IS NULL ORDER BY parcela FOR UPDATE")
            .ToListAsync(ct);
        if (registros.Count == 0)
        {
            throw new AcertoNaoEncontradoException();
        }

        alterar(registros);
        await _contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
    }

    /// <summary>Grava o conteúdo novo e devolve o que mudou, para o histórico.</summary>
    private List<(string Campo, string? Anterior, string? Novo)> Aplicar(AcertoRegistro registro, ConteudoDoAcerto conteudo)
    {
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
    }

    private void Registrar(AcertoRegistro registro, List<(string Campo, string? Anterior, string? Novo)> mudancas, DateTimeOffset agora)
    {
        if (mudancas.Count > 0)
        {
            registro.AtualizadoEm = agora;
            _contexto.AddRange(mudancas.Select(m => new AlteracaoDeAcertoRegistro { AcertoId = registro.Id, Campo = m.Campo, Anterior = m.Anterior, Novo = m.Novo, AlteradoEm = agora }));
        }
    }

    /// <summary>Acrescenta a cada parcela quantas do mesmo parcelamento já foram baixadas.</summary>
    private async Task<IReadOnlyList<Acerto>> ComProgressoAsync(Guid donoId, List<AcertoRegistro> registros, CancellationToken ct)
    {
        var ids = registros.Where(r => r.ParcelamentoId != null).Select(r => r.ParcelamentoId!.Value).Distinct().ToList();
        var baixadas = ids.Count == 0
            ? []
            : await Meus(donoId)
                .Where(a => a.ParcelamentoId != null && ids.Contains(a.ParcelamentoId.Value) && a.BaixadoEm != null)
                .GroupBy(a => a.ParcelamentoId!.Value)
                .Select(g => new { g.Key, Total = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Total, ct);
        return [.. registros.Select(r => Converter(r, r.ParcelamentoId is { } p ? baixadas.GetValueOrDefault(p) : 0))];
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

    private Acerto Converter(AcertoRegistro r, int baixadas = 0) => new(
        r.Id,
        new ConteudoDoAcerto(r.Tipo, r.Nome, r.Descricao, r.Data, r.Categoria, r.Valor, r.ChavePixCifrada is null ? null : _protetor.Unprotect(r.ChavePixCifrada)),
        r.CriadoEm,
        r.AtualizadoEm,
        r.BaixadoEm,
        r.ParcelamentoId is { } p ? new Parcela(p, r.Parcela!.Value, r.Parcelas!.Value, baixadas) : null);
}
