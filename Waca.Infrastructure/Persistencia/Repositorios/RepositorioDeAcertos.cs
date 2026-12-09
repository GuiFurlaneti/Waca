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

    public async Task<Guid> CriarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, string? chave, DateTimeOffset agora, CancellationToken cancellationToken, decimal entrada = 0m)
    {
        if (chave is not null && await IdDaChaveAsync(donoId, chave, cancellationToken) is { } existente)
        {
            return existente;
        }

        var registro = new AcertoRegistro { Id = id, DonoId = donoId, ChaveDeCriacao = chave, CriadoEm = agora, AtualizadoEm = agora };
        Copiar(conteudo, registro);
        _contexto.Add(registro);
        // A entrada vai no mesmo SaveChanges (uma transação): nunca há acerto sem a entrada nem entrada sem o acerto.
        GravarEntradaInicial([registro], entrada, agora);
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
        string? chave, DateTimeOffset agora, CancellationToken cancellationToken, string frequencia = FrequenciaDeAcerto.Mensal, int? intervaloDias = null, decimal entrada = 0m)
    {
        if (chave is not null && await IdDaChaveAsync(donoId, chave, cancellationToken) is { } existente)
        {
            return existente;
        }

        var criadas = new List<AcertoRegistro>();
        for (var i = 0; i < parcelas.Count; i++)
        {
            var registro = new AcertoRegistro
            {
                Id = parcelas[i].Id, DonoId = donoId, ChaveDeCriacao = i == 0 ? chave : null, CriadoEm = agora, AtualizadoEm = agora,
                ParcelamentoId = parcelamentoId, Parcela = i + 1, Parcelas = parcelas.Count, Frequencia = frequencia, IntervaloDias = intervaloDias,
            };
            Copiar(parcelas[i].Conteudo, registro);
            _contexto.Add(registro);
            criadas.Add(registro);
        }

        GravarEntradaInicial(criadas, entrada, agora);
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
        Func<IReadOnlyList<Acerto>, IReadOnlyDictionary<Guid, ConteudoDoAcerto>> planejar, DateTimeOffset agora, CancellationToken cancellationToken,
        string? frequencia = null, int? intervaloDias = null) =>
        AlterarParcelasAsync(donoId, parcelamentoId, (registros, pagos) =>
        {
            var novos = planejar([.. registros.Select(r => Converter(r, pago: Pago(r, pagos)))]);
            foreach (var registro in registros.Where(r => r.BaixadoEm is null && novos.ContainsKey(r.Id)))
            {
                ExigirAcimaDoPago(registro, novos[registro.Id], pagos.GetValueOrDefault(registro.Id));
                var mudancas = Aplicar(registro, novos[registro.Id]);
                if (frequencia is not null && (registro.Frequencia != frequencia || registro.IntervaloDias != intervaloDias))
                {
                    mudancas.Add(("frequencia", registro.Frequencia, frequencia));
                    registro.Frequencia = frequencia;
                    registro.IntervaloDias = intervaloDias;
                    registro.AtualizadoEm = agora;
                }

                Registrar(registro, mudancas, agora);
            }
        }, cancellationToken);

    public Task QuitarParcelasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarParcelasAsync(donoId, parcelamentoId, (registros, pagos) =>
        {
            // Com as linhas bloqueadas, um segundo pedido não encontra parcela em aberto e não grava nada.
            foreach (var registro in registros.Where(r => r.BaixadoEm is null))
            {
                var falta = registro.Valor - pagos.GetValueOrDefault(registro.Id);
                if (falta > 0)
                {
                    _contexto.Add(new PagamentoDeAcertoRegistro { Id = Guid.CreateVersion7(), AcertoId = registro.Id, Valor = falta, Data = Calendario.Dia(agora), Observacao = "Quitação do contrato", RegistradoEm = agora });
                }

                registro.BaixadoEm = agora;
                registro.AtualizadoEm = agora;
                Registrar(registro, [("quitacao_contrato", null, falta.ToString("0.00", CultureInfo.InvariantCulture)), ("baixa", null, null)], agora);
            }
        }, cancellationToken);

    public async Task RegistrarEntradaAsync(Guid donoId, Guid parcelamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        var registros = await _contexto.Acertos
            .FromSql($"SELECT * FROM acertos WHERE parcelamento_id = {parcelamentoId} AND dono_id = {donoId} AND excluido_em IS NULL ORDER BY parcela FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (registros.Count == 0)
        {
            throw new AcertoNaoEncontradoException();
        }

        var ids = registros.Select(r => r.Id).ToList();
        // Reenvio da mesma entrada: reconhecido antes de qualquer recusa.
        if (chave is not null && await _contexto.PagamentosDeAcertos.AnyAsync(p => ids.Contains(p.AcertoId) && p.Chave == chave, cancellationToken))
        {
            return;
        }

        var pagos = await PagosAsync(ids, cancellationToken);
        var abertas = registros.Where(r => r.BaixadoEm is null).ToList();
        if (abertas.Count == 0)
        {
            throw new AcertoBaixadoException();
        }

        if (valor > abertas.Sum(r => r.Valor - pagos.GetValueOrDefault(r.Id)))
        {
            throw new ValorAcimaDoRestanteException();
        }

        var sobra = valor;
        foreach (var registro in abertas)
        {
            var falta = registro.Valor - pagos.GetValueOrDefault(registro.Id);
            var parte = Math.Min(sobra, falta);
            if (parte <= 0)
            {
                continue;
            }

            _contexto.Add(new PagamentoDeAcertoRegistro { Id = Guid.CreateVersion7(), AcertoId = registro.Id, Valor = parte, Data = data, Observacao = observacao, Chave = chave, RegistradoEm = agora });
            registro.AtualizadoEm = agora;
            if (parte == falta)
            {
                registro.BaixadoEm = agora;
                Registrar(registro, [("baixa", null, null)], agora);
            }

            sobra -= parte;
            if (sobra == 0)
            {
                break;
            }
        }

        await _contexto.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
    }

    public Task ExcluirParcelasAbertasAsync(Guid donoId, Guid parcelamentoId, DateTimeOffset agora, CancellationToken cancellationToken) =>
        AlterarParcelasAsync(donoId, parcelamentoId, (registros, _) =>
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

    public async Task<QuitacaoDesfazivel?> UltimaQuitacaoAsync(Guid donoId, Guid compromissoId, CancellationToken cancellationToken)
    {
        var registros = await DoCompromisso(donoId, compromissoId).AsNoTracking().ToListAsync(cancellationToken);
        var pagamentos = await PagamentosAtivosAsync(registros.Select(r => r.Id), cancellationToken);
        return OperacaoQueQuitou(registros, pagamentos);
    }

    public async Task<QuitacaoDesfazivel> DesfazerUltimaQuitacaoAsync(Guid donoId, Guid compromissoId, DateTimeOffset operacao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        // Bloqueadas, duas tentativas simultâneas não desfazem a mesma operação duas vezes.
        var registros = await _contexto.Acertos
            .FromSql($"SELECT * FROM acertos WHERE (parcelamento_id = {compromissoId} OR (id = {compromissoId} AND parcelamento_id IS NULL)) AND dono_id = {donoId} AND excluido_em IS NULL ORDER BY parcela FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (registros.Count == 0)
        {
            throw new AcertoNaoEncontradoException();
        }

        if (registros.Any(r => r.BaixadoEm is null))
        {
            throw new AcertoEmAbertoException();
        }

        var ids = registros.Select(r => r.Id).ToList();
        var pagamentos = await _contexto.PagamentosDeAcertos.Where(p => ids.Contains(p.AcertoId) && p.CanceladoEm == null).ToListAsync(cancellationToken);
        var quitacao = OperacaoQueQuitou(registros, pagamentos) ?? throw new QuitacaoNaoDesfazivelException();
        if (quitacao.Operacao != operacao)
        {
            throw new QuitacaoMudouException();
        }

        // Nada é apagado: os pagamentos da operação ficam cancelados, com o motivo, e as parcelas que ela baixou reabrem.
        var daOperacao = pagamentos.Where(p => p.RegistradoEm == quitacao.Operacao).ToList();
        foreach (var pagamento in daOperacao)
        {
            pagamento.CanceladoEm = agora;
            pagamento.MotivoDoCancelamento = MotivoDeCancelamento.QuitacaoDesfeita;
            Registrar(registros.Single(r => r.Id == pagamento.AcertoId),
                [("pagamento_cancelado", pagamento.Valor.ToString("0.00", CultureInfo.InvariantCulture), null)], agora);
        }

        var reabertas = registros.Where(r => r.BaixadoEm == quitacao.Operacao).ToList();
        foreach (var registro in reabertas)
        {
            registro.BaixadoEm = null;
            Registrar(registro, [("reabertura", null, null)], agora);
        }

        // Quem desfez fica no histórico: o acerto é de uma pessoa só, a dona.
        Registrar(reabertas[0], [("quitacao_desfeita", quitacao.Valor.ToString("0.00", CultureInfo.InvariantCulture), donoId.ToString("N"))], agora);
        await _contexto.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return quitacao;
    }

    /// <summary>
    /// A operação que levou o compromisso à quitação: os pagamentos feitos no instante da última baixa. Só vale se cada parcela
    /// baixada nele tiver pagamento naquele instante e, sem ele, ainda faltar dinheiro (histórico consistente).
    /// </summary>
    private static QuitacaoDesfazivel? OperacaoQueQuitou(IReadOnlyList<AcertoRegistro> registros, IEnumerable<PagamentoDeAcertoRegistro> ativos)
    {
        if (registros.Count == 0 || registros.Any(r => r.BaixadoEm is null))
        {
            return null;
        }

        var instante = registros.Max(r => r.BaixadoEm)!.Value;
        var pagamentos = ativos.ToList();
        var daOperacao = pagamentos.Where(p => p.RegistradoEm == instante).ToList();
        var reabertas = registros.Where(r => r.BaixadoEm == instante).ToList();
        var consistente = daOperacao.Count > 0 && reabertas.All(r =>
            daOperacao.Any(p => p.AcertoId == r.Id)
            && pagamentos.Where(p => p.AcertoId == r.Id && p.RegistradoEm != instante).Sum(p => p.Valor) < r.Valor);
        return consistente ? new QuitacaoDesfazivel(daOperacao.Sum(p => p.Valor), instante, daOperacao.Count) : null;
    }

    /// <summary>Distribui a entrada inicial pelas parcelas, da primeira em diante, como a entrada feita depois da criação.</summary>
    private void GravarEntradaInicial(IReadOnlyList<AcertoRegistro> criadas, decimal entrada, DateTimeOffset agora)
    {
        var sobra = entrada;
        foreach (var registro in criadas)
        {
            var parte = Math.Min(sobra, registro.Valor);
            if (parte <= 0)
            {
                break;
            }

            _contexto.Add(new PagamentoDeAcertoRegistro { Id = Guid.CreateVersion7(), AcertoId = registro.Id, Valor = parte, Data = Calendario.Dia(agora), Observacao = "Entrada inicial", RegistradoEm = agora });
            if (parte == registro.Valor)
            {
                registro.BaixadoEm = agora;
                Registrar(registro, [("baixa", null, null)], agora);
            }

            sobra -= parte;
        }
    }

    private IQueryable<AcertoRegistro> DoCompromisso(Guid donoId, Guid compromissoId) =>
        Meus(donoId).Where(a => a.ParcelamentoId == compromissoId || (a.Id == compromissoId && a.ParcelamentoId == null));

    private async Task<List<PagamentoDeAcertoRegistro>> PagamentosAtivosAsync(IEnumerable<Guid> acertos, CancellationToken ct)
    {
        var ids = acertos.ToList();
        return await _contexto.PagamentosDeAcertos.AsNoTracking().Where(p => ids.Contains(p.AcertoId) && p.CanceladoEm == null).ToListAsync(ct);
    }

    public async Task<Acerto?> ObterAsync(Guid donoId, Guid id, CancellationToken cancellationToken)
    {
        var registro = await Meus(donoId).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        return registro is null ? null : (await ComProgressoAsync(donoId, [registro], cancellationToken))[0];
    }

    /// <summary>
    /// Um item por compromisso: o acerto avulso, ou o parcelamento inteiro representado pela próxima parcela em aberto
    /// (a última, se todas foram quitadas). Está baixado quando nenhuma parcela resta em aberto.
    /// </summary>
    public async Task<Pagina<Acerto>> ListarAsync(Guid donoId, string filtro, Paginacao paginacao, CancellationToken cancellationToken, string? busca = null)
    {
        var meus = Meus(donoId).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = Busca.Padrao(busca);
            meus = meus.Where(a => EF.Functions.ILike(a.Nome, padrao, "\\") || EF.Functions.ILike(a.Descricao, padrao, "\\"));
        }

        var grupos = meus
            .GroupBy(a => a.ParcelamentoId ?? a.Id)
            .Select(g => new
            {
                Chave = g.Key,
                Abertas = g.Count(a => a.BaixadoEm == null),
                AReceber = g.Count(a => a.BaixadoEm == null && a.Tipo == TipoDeAcerto.Receber),
                APagar = g.Count(a => a.BaixadoEm == null && a.Tipo == TipoDeAcerto.Pagar),
                Vencimento = g.Min(a => a.BaixadoEm == null ? (DateOnly?)a.Data : null),
                UltimaData = g.Max(a => a.Data),
                Baixa = g.Max(a => a.BaixadoEm),
                CriadoEm = g.Max(a => a.CriadoEm),
            });
        grupos = filtro switch
        {
            FiltroDeAcertos.Baixados => grupos.Where(g => g.Abertas == 0),
            FiltroDeAcertos.Receber => grupos.Where(g => g.AReceber > 0),
            FiltroDeAcertos.Pagar => grupos.Where(g => g.APagar > 0),
            // Quitado aparece só em "Quitados".
            _ => grupos.Where(g => g.Abertas > 0),
        };

        var total = await grupos.CountAsync(cancellationToken);
        // Baixados: pela baixa mais recente. Nas demais, do vencimento mais próximo ao mais distante.
        var ordenados = filtro == FiltroDeAcertos.Baixados
            ? grupos.OrderByDescending(g => g.Baixa).ThenByDescending(g => g.CriadoEm)
            : grupos.OrderBy(g => g.Vencimento).ThenByDescending(g => g.UltimaData).ThenByDescending(g => g.CriadoEm);
        var chaves = await ordenados
            .ThenBy(g => g.Chave)
            .Skip((paginacao.Pagina - 1) * paginacao.Tamanho)
            .Take(paginacao.Tamanho)
            .Select(g => g.Chave)
            .ToListAsync(cancellationToken);

        var registros = await Meus(donoId).AsNoTracking()
            .Where(a => chaves.Contains(a.ParcelamentoId ?? a.Id))
            .OrderBy(a => a.Parcela)
            .ToListAsync(cancellationToken);
        var pagos = await PagosAsync(registros.Select(r => r.Id), cancellationToken);
        var porChave = registros.ToLookup(r => r.ParcelamentoId ?? r.Id);
        var itens = chaves.Select(chave =>
        {
            var parcelas = porChave[chave].ToList();
            var representante = parcelas.FirstOrDefault(r => r.BaixadoEm is null) ?? parcelas[^1];
            var compromisso = representante.ParcelamentoId is null
                ? null
                : new Compromisso(parcelas.Sum(r => r.Valor), parcelas.Sum(r => Pago(r, pagos)), parcelas.Count, parcelas.Count(r => r.BaixadoEm is not null));
            return Converter(representante, compromisso?.Quitadas ?? 0, Pago(representante, pagos)) with { Compromisso = compromisso };
        });

        return new Pagina<Acerto>([.. itens], paginacao.Pagina, paginacao.Tamanho, total);
    }

    public Task<bool> TemAlgumAsync(Guid donoId, CancellationToken cancellationToken) => Meus(donoId).AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<Acerto>> VencimentosAsync(Guid donoId, DateOnly ate, int limite, CancellationToken cancellationToken)
    {
        var registros = await Meus(donoId).AsNoTracking()
            .Where(a => a.BaixadoEm == null && a.Data <= ate)
            .OrderBy(a => a.Data).ThenBy(a => a.CriadoEm).ThenBy(a => a.Id)
            .Take(limite)
            .ToListAsync(cancellationToken);
        var pagos = await PagosAsync(registros.Select(r => r.Id), cancellationToken);
        return [.. registros.Select(r => Converter(r, pago: Pago(r, pagos)))];
    }

    public async Task<TotaisDeAcertos> TotaisAsync(Guid donoId, CancellationToken cancellationToken)
    {
        var abertos = Meus(donoId).Where(a => a.BaixadoEm == null);
        var somas = await abertos
            .GroupBy(a => a.Tipo)
            .Select(g => new { Tipo = g.Key, Total = g.Sum(a => a.Valor) })
            .ToListAsync(cancellationToken);
        var pagos = await _contexto.PagamentosDeAcertos
            .Where(p => p.CanceladoEm == null)
            .Join(abertos, p => p.AcertoId, a => a.Id, (p, a) => new { a.Tipo, p.Valor })
            .GroupBy(x => x.Tipo)
            .Select(g => new { Tipo = g.Key, Total = g.Sum(x => x.Valor) })
            .ToListAsync(cancellationToken);
        decimal Falta(string tipo) => (somas.FirstOrDefault(s => s.Tipo == tipo)?.Total ?? 0m) - (pagos.FirstOrDefault(s => s.Tipo == tipo)?.Total ?? 0m);
        return new TotaisDeAcertos(Falta(TipoDeAcerto.Receber), Falta(TipoDeAcerto.Pagar));
    }

    public Task RegistrarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, decimal valor, DateOnly data, string? observacao, string? chave,
        DateTimeOffset agora, CancellationToken cancellationToken) =>
        ComAcertoBloqueadoAsync(donoId, id, async registro =>
        {
            // Com a linha bloqueada, o reenvio é reconhecido antes de qualquer recusa.
            if (chave is not null && await _contexto.PagamentosDeAcertos.AnyAsync(p => p.AcertoId == id && p.Chave == chave, cancellationToken))
            {
                return;
            }

            if (registro.BaixadoEm is not null)
            {
                throw new AcertoBaixadoException();
            }

            var restante = registro.Valor - (await PagosAsync([id], cancellationToken)).GetValueOrDefault(id);
            if (valor > restante)
            {
                throw new ValorAcimaDoRestanteException();
            }

            _contexto.Add(new PagamentoDeAcertoRegistro { Id = pagamentoId, AcertoId = id, Valor = valor, Data = data, Observacao = observacao, Chave = chave, RegistradoEm = agora });
            registro.AtualizadoEm = agora;
            if (valor == restante)
            {
                registro.BaixadoEm = agora;
                Registrar(registro, [("baixa", null, null)], agora);
            }
        }, cancellationToken);

    public async Task<IReadOnlyList<PagamentoDeAcerto>> ListarPagamentosAsync(Guid donoId, Guid id, CancellationToken cancellationToken)
    {
        if (!await Meus(donoId).AnyAsync(a => a.Id == id, cancellationToken))
        {
            throw new AcertoNaoEncontradoException();
        }

        return await _contexto.PagamentosDeAcertos.AsNoTracking()
            .Where(p => p.AcertoId == id)
            .OrderBy(p => p.RegistradoEm).ThenBy(p => p.Id)
            .Select(p => new PagamentoDeAcerto(p.Id, p.Valor, p.Data, p.Observacao, p.RegistradoEm, p.CanceladoEm, p.MotivoDoCancelamento))
            .ToListAsync(cancellationToken);
    }

    public Task CancelarPagamentoAsync(Guid donoId, Guid id, Guid pagamentoId, DateTimeOffset agora, CancellationToken cancellationToken) =>
        ComAcertoBloqueadoAsync(donoId, id, async registro =>
        {
            var pagamento = await _contexto.PagamentosDeAcertos.SingleOrDefaultAsync(p => p.Id == pagamentoId && p.AcertoId == id, cancellationToken)
                ?? throw new AcertoNaoEncontradoException();
            if (pagamento.CanceladoEm is not null)
            {
                throw new PagamentoJaCanceladoException();
            }

            pagamento.CanceladoEm = agora;
            var mudancas = new List<(string, string?, string?)> { ("pagamento_cancelado", pagamento.Valor.ToString("0.00", CultureInfo.InvariantCulture), null) };
            if (registro.BaixadoEm is not null)
            {
                registro.BaixadoEm = null;
                mudancas.Add(("reabertura", null, null));
            }

            Registrar(registro, mudancas, agora);
        }, cancellationToken);

    public Task EditarAsync(Guid donoId, Guid id, ConteudoDoAcerto conteudo, DateTimeOffset agora, CancellationToken cancellationToken) =>
        ComAcertoBloqueadoAsync(donoId, id, async registro =>
        {
            if (registro.BaixadoEm is not null)
            {
                throw new AcertoBaixadoException();
            }

            ExigirAcimaDoPago(registro, conteudo, (await PagosAsync([id], cancellationToken)).GetValueOrDefault(id));
            Registrar(registro, Aplicar(registro, conteudo), agora);
        }, cancellationToken);

    /// <summary>Quita de uma vez: o que faltava vira um pagamento no histórico.</summary>
    public Task BaixarAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) =>
        ComAcertoBloqueadoAsync(donoId, id, async registro =>
        {
            if (registro.BaixadoEm is not null)
            {
                throw new AcertoBaixadoException();
            }

            var restante = registro.Valor - (await PagosAsync([id], cancellationToken)).GetValueOrDefault(id);
            if (restante > 0)
            {
                _contexto.Add(new PagamentoDeAcertoRegistro { Id = Guid.CreateVersion7(), AcertoId = id, Valor = restante, Data = Calendario.Dia(agora), RegistradoEm = agora });
            }

            registro.BaixadoEm = agora;
            Registrar(registro, [("baixa", null, null)], agora);
        }, cancellationToken);

    public Task ExcluirAsync(Guid donoId, Guid id, DateTimeOffset agora, CancellationToken cancellationToken) =>
        ComAcertoBloqueadoAsync(donoId, id, registro =>
        {
            registro.ExcluidoEm = agora;
            Registrar(registro, [("exclusao", null, null)], agora);
            return Task.CompletedTask;
        }, cancellationToken);

    private IQueryable<AcertoRegistro> Meus(Guid donoId) => _contexto.Acertos.Where(a => a.DonoId == donoId && a.ExcluidoEm == null);

    private async Task<Guid?> IdDaChaveAsync(Guid donoId, string chave, CancellationToken ct) =>
        await _contexto.Acertos.Where(a => a.DonoId == donoId && a.ChaveDeCriacao == chave).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);

    /// <summary>Com a linha bloqueada, para que pagamento, baixa e edição simultâneos não se sobreponham.</summary>
    private async Task ComAcertoBloqueadoAsync(Guid donoId, Guid id, Func<AcertoRegistro, Task> alterar, CancellationToken ct)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(ct);
        var registro = (await _contexto.Acertos
                .FromSql($"SELECT * FROM acertos WHERE id = {id} AND dono_id = {donoId} AND excluido_em IS NULL FOR UPDATE")
                .ToListAsync(ct))
            .SingleOrDefault() ?? throw new AcertoNaoEncontradoException();

        await alterar(registro);
        await _contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
    }

    private async Task AlterarParcelasAsync(Guid donoId, Guid parcelamentoId, Action<List<AcertoRegistro>, Dictionary<Guid, decimal>> alterar, CancellationToken ct)
    {
        await using var transacao = await _contexto.Database.BeginTransactionAsync(ct);
        var registros = await _contexto.Acertos
            .FromSql($"SELECT * FROM acertos WHERE parcelamento_id = {parcelamentoId} AND dono_id = {donoId} AND excluido_em IS NULL ORDER BY parcela FOR UPDATE")
            .ToListAsync(ct);
        if (registros.Count == 0)
        {
            throw new AcertoNaoEncontradoException();
        }

        alterar(registros, await PagosAsync(registros.Select(r => r.Id), ct));
        await _contexto.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
    }

    /// <summary>Soma dos pagamentos não cancelados de cada acerto.</summary>
    private async Task<Dictionary<Guid, decimal>> PagosAsync(IEnumerable<Guid> acertos, CancellationToken ct)
    {
        var ids = acertos.ToList();
        return await _contexto.PagamentosDeAcertos
            .Where(p => ids.Contains(p.AcertoId) && p.CanceladoEm == null)
            .GroupBy(p => p.AcertoId)
            .Select(g => new { g.Key, Total = g.Sum(p => p.Valor) })
            .ToDictionaryAsync(g => g.Key, g => g.Total, ct);
    }

    /// <summary>Baixado vale como pago por inteiro, inclusive os anteriores ao registro de pagamentos.</summary>
    private static decimal Pago(AcertoRegistro r, Dictionary<Guid, decimal> pagos) => r.BaixadoEm is not null ? r.Valor : pagos.GetValueOrDefault(r.Id);

    /// <summary>Com pagamentos feitos, o valor continua acima do pago e o tipo não muda; parcela nunca troca de tipo.</summary>
    private static void ExigirAcimaDoPago(AcertoRegistro registro, ConteudoDoAcerto novo, decimal pago)
    {
        if (novo.Tipo != registro.Tipo && (pago > 0 || registro.ParcelamentoId is not null))
        {
            throw new EntradaInvalidaException("Tipo", "Campo inválido.", new FormatException());
        }

        if (pago > 0 && novo.Valor <= pago)
        {
            throw new ValorAbaixoDoPagoException();
        }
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
        var pagos = await PagosAsync(registros.Select(r => r.Id), ct);
        return [.. registros.Select(r => Converter(r, r.ParcelamentoId is { } p ? baixadas.GetValueOrDefault(p) : 0, Pago(r, pagos)))];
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

    private Acerto Converter(AcertoRegistro r, int baixadas = 0, decimal pago = 0m) => new(
        r.Id,
        new ConteudoDoAcerto(r.Tipo, r.Nome, r.Descricao, r.Data, r.Categoria, r.Valor, r.ChavePixCifrada is null ? null : _protetor.Unprotect(r.ChavePixCifrada)),
        r.CriadoEm,
        r.AtualizadoEm,
        r.BaixadoEm,
        r.ParcelamentoId is { } p ? new Parcela(p, r.Parcela!.Value, r.Parcelas!.Value, baixadas, r.Frequencia, r.IntervaloDias) : null,
        pago);
}
