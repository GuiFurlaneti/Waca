using System.Globalization;
using Waca.Application.Comum;

namespace Waca.Application.Notificacoes;

/// <summary>Um aviso da central. <c>Chave</c> identifica a ocorrência: gerar de novo não repete o aviso.</summary>
public sealed record Aviso(string Chave, string Modo, string Categoria, string Preferencia, string Titulo, string Descricao, string Destino)
{
    public override string ToString() => $"Aviso({Modo}, {Categoria})";
}

/// <summary>Aviso já guardado, como a central o mostra.</summary>
public sealed record AvisoNaCentral(Guid Id, string Modo, string Categoria, string Titulo, string Descricao, string Destino, DateTimeOffset CriadoEm, bool Lido, string? Situacao = null)
{
    public override string ToString() => $"AvisoNaCentral({Modo}, {Categoria})";
}

public sealed record Central(IReadOnlyList<AvisoNaCentral> Itens, int NaoLidas);

/// <summary>Chaves que a pessoa pode ligar e desligar. Tudo começa ligado.</summary>
public static class PreferenciaDeAviso
{
    public const string Antes = "antes";
    public const string NoDia = "no_dia";
    public const string Depois = "depois";
    public const string Grupos = "grupos";
    public const string Pagamentos = "pagamentos";
    public const string Conquistas = "conquistas";

    public static IReadOnlyList<string> Todas { get; } = [Antes, NoDia, Depois, Grupos, Pagamentos, Conquistas];
}

public sealed record ParcelaAberta(Guid Id, string Tipo, string Descricao, DateOnly Vencimento, DateOnly CriadaEm);

public sealed record PagamentoDeAcertoFeito(Guid Id, Guid AcertoId, string Tipo, string Descricao, decimal Valor);

/// <summary>Compromisso (avulso ou parcelado) sem nada em aberto; <c>Chave</c> é do compromisso inteiro.</summary>
public sealed record CompromissoQuitado(Guid Chave, Guid AcertoId, string Descricao);

public sealed record DespesaDeRatsFeita(Guid Id, Guid RatsId, string Grupo, string Descricao, decimal Valor);

public sealed record ReembolsoFeito(Guid Id, Guid RatsId, string Grupo, decimal Valor, bool Recebido);

public sealed record ContribuicaoFeita(Guid Id, Guid VaquinhaId, string Grupo, decimal Valor, bool SouOrganizador);

/// <summary>Registros recentes que podem virar aviso para uma pessoa.</summary>
public sealed record FatosRecentes(
    IReadOnlyList<ParcelaAberta> Parcelas,
    IReadOnlyList<PagamentoDeAcertoFeito> Pagamentos,
    IReadOnlyList<CompromissoQuitado> Quitados,
    IReadOnlyList<DespesaDeRatsFeita> Despesas,
    IReadOnlyList<ReembolsoFeito> Reembolsos,
    IReadOnlyList<ContribuicaoFeita> Contribuicoes);

public interface IRepositorioDeNotificacoes
{
    /// <summary>Só o que é da própria pessoa: seus acertos, suas contribuições e os grupos em que continua.</summary>
    Task<FatosRecentes> FatosAsync(Guid pessoaId, DateOnly vencimentoDe, DateOnly vencimentoAte, DateTimeOffset desde, CancellationToken ct);

    /// <summary>
    /// Guarda os avisos cuja chave a pessoa ainda não tem. Os de preferência desligada ficam guardados como
    /// descartados, para não aparecerem se ela religar depois.
    /// </summary>
    Task GuardarNovosAsync(Guid pessoaId, IReadOnlyList<(Guid Id, Aviso Aviso, bool Descartado)> avisos, DateTimeOffset agora, CancellationToken ct);

    /// <summary>Do mais recente ao mais antigo; avisos de acertos informam a situação atual da parcela em <c>hoje</c>.</summary>
    Task<Central> ListarAsync(Guid pessoaId, int limite, DateOnly hoje, CancellationToken ct);

    /// <summary>Marca um aviso da própria pessoa (ou todos, com <see langword="null"/>). Falso se o aviso não é dela.</summary>
    Task<bool> MarcarLidoAsync(Guid pessoaId, Guid? id, DateTimeOffset agora, CancellationToken ct);

    Task<IReadOnlyList<string>> DesligadasAsync(Guid pessoaId, CancellationToken ct);

    Task SalvarDesligadasAsync(Guid pessoaId, IReadOnlyList<string> desligadas, CancellationToken ct);
}

/// <summary>
/// Central de notificações da própria pessoa. Os avisos são montados quando ela abre o app, a partir dos registros
/// já gravados: nenhuma rotina de pagamento ou de cálculo muda por causa deles.
/// </summary>
public sealed class NotificacoesCasosDeUso(IAtorAtual atorAtual, IRepositorioDeNotificacoes repositorio, IGeradorDeIdentificadores gerador, TimeProvider relogio)
{
    /// <summary>Distância, em dias, entre o lembrete e o vencimento.</summary>
    private const int Antecedencia = 3;

    /// <summary>Ocorrências mais antigas que isto não viram aviso.</summary>
    private const int Janela = 7;

    public const int Limite = 50;

    public async Task<Central> ListarAsync(CancellationToken ct)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var agora = relogio.GetUtcNow();
        var hoje = Calendario.Dia(agora);
        var desligadas = await repositorio.DesligadasAsync(pessoaId, ct);
        var fatos = await repositorio.FatosAsync(pessoaId, hoje.AddDays(-Antecedencia - Janela), hoje.AddDays(Antecedencia), agora.AddDays(-Janela), ct);
        var avisos = Montar(fatos, hoje)
            .Select(a => (gerador.NovoId(), a, desligadas.Contains(a.Preferencia)))
            .ToList();
        await repositorio.GuardarNovosAsync(pessoaId, avisos, agora, ct);
        return await repositorio.ListarAsync(pessoaId, Limite, hoje, ct);
    }

    public Task<bool> MarcarLidoAsync(Guid? id, CancellationToken ct) => repositorio.MarcarLidoAsync(atorAtual.ExigirPessoaId(), id, relogio.GetUtcNow(), ct);

    public Task<IReadOnlyList<string>> DesligadasAsync(CancellationToken ct) => repositorio.DesligadasAsync(atorAtual.ExigirPessoaId(), ct);

    /// <exception cref="EntradaInvalidaException">Preferência desconhecida.</exception>
    public Task SalvarDesligadasAsync(IReadOnlyList<string>? desligadas, CancellationToken ct)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        if (desligadas is null || desligadas.Any(d => !PreferenciaDeAviso.Todas.Contains(d)))
        {
            throw new EntradaInvalidaException("Preferencias", "Preferência desconhecida.", new FormatException());
        }

        return repositorio.SalvarDesligadasAsync(pessoaId, [.. desligadas.Distinct()], ct);
    }

    private static IEnumerable<Aviso> Montar(FatosRecentes fatos, DateOnly hoje)
    {
        foreach (var p in fatos.Parcelas)
        {
            if (Lembrete(p, hoje) is { } lembrete)
            {
                yield return lembrete;
            }
        }

        foreach (var p in fatos.Pagamentos)
        {
            yield return new Aviso($"acerto-pago:{p.Id}", "acertos", "pagamentos", PreferenciaDeAviso.Pagamentos,
                p.Tipo == "pagar" ? "Pagamento registrado" : "Recebimento registrado", $"{p.Descricao} · {Reais(p.Valor)}", $"#/acertos/{p.AcertoId}");
        }

        foreach (var q in fatos.Quitados)
        {
            yield return new Aviso($"quitado:{q.Chave}", "acertos", "conquistas", PreferenciaDeAviso.Conquistas,
                "Uma conta a menos!", $"{q.Descricao} · Compromisso quitado", $"#/acertos/{q.AcertoId}");
        }

        foreach (var d in fatos.Despesas)
        {
            yield return new Aviso($"despesa:{d.Id}", "rats", "grupos", PreferenciaDeAviso.Grupos,
                "Tem uma despesa nova!", $"{d.Grupo} · {d.Descricao} · {Reais(d.Valor)}", $"#/rats/{d.RatsId}");
        }

        foreach (var r in fatos.Reembolsos)
        {
            yield return new Aviso($"reembolso:{r.Id}", "rats", "pagamentos", PreferenciaDeAviso.Pagamentos,
                "Reembolso informado", $"{r.Grupo} · {(r.Recebido ? "Você recebeu" : "Você enviou")} {Reais(r.Valor)}", $"#/rats/{r.RatsId}");
        }

        foreach (var c in fatos.Contribuicoes)
        {
            yield return new Aviso($"contribuicao:{c.Id}", "waquinha", "pagamentos", PreferenciaDeAviso.Pagamentos,
                "Contribuição registrada", $"{c.Grupo} · {Reais(c.Valor)}", c.SouOrganizador ? $"#/vaquinhas/{c.VaquinhaId}" : $"#/participo/{c.VaquinhaId}");
        }
    }

    /// <summary>
    /// Só a fase mais recente já alcançada (três dias antes, no dia, três dias depois): quem fica dias sem abrir o app
    /// não recebe lembretes vencidos em sequência. Fase anterior à criação do acerto não conta.
    /// </summary>
    private static Aviso? Lembrete(ParcelaAberta p, DateOnly hoje)
    {
        var (fase, dia) = hoje >= p.Vencimento.AddDays(Antecedencia) ? (PreferenciaDeAviso.Depois, p.Vencimento.AddDays(Antecedencia))
            : hoje >= p.Vencimento ? (PreferenciaDeAviso.NoDia, p.Vencimento)
            : (PreferenciaDeAviso.Antes, p.Vencimento.AddDays(-Antecedencia));
        if (dia > hoje || dia < hoje.AddDays(-Janela) || dia < p.CriadaEm)
        {
            return null;
        }

        var pagar = p.Tipo == "pagar";
        var titulo = fase switch
        {
            PreferenciaDeAviso.Antes => pagar ? "Sua parcela vence em 3 dias" : "Recebimento previsto em 3 dias",
            PreferenciaDeAviso.NoDia => pagar ? "Sua parcela vence hoje" : "Recebimento previsto para hoje",
            _ => pagar ? "Você tem uma parcela em aberto" : "Você tem um recebimento em aberto",
        };
        return new Aviso($"lembrete:{p.Id}:{p.Vencimento:yyyyMMdd}:{fase}", "acertos", "lembretes", fase, titulo,
            $"{p.Descricao} · {(pagar ? "A pagar" : "A receber")} · Vencimento em {p.Vencimento.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}",
            $"#/acertos/{p.Id}");
    }

    private static string Reais(decimal valor) => "R$ " + valor.ToString("N2", CultureInfo.GetCultureInfo("pt-BR"));
}
