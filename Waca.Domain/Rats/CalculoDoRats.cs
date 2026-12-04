namespace Waca.Domain.Rats;

/// <summary>Variação do saldo de uma pessoa. Positivo: tem a receber. Negativo: deve.</summary>
public sealed record Variacao(Guid PessoaId, decimal Valor);

/// <summary>Parte de uma pessoa no consumo de uma despesa.</summary>
public sealed record Parcela(Guid PessoaId, decimal Valor);

/// <summary>Transferência sugerida para zerar os saldos.</summary>
public sealed record Transferencia(Guid De, Guid Para, decimal Valor);

/// <summary>
/// Matemática do Rats. Toda operação produz variações cuja soma é exatamente zero; os valores são
/// <see cref="decimal"/> em centavos, sem ponto flutuante.
/// </summary>
public static class CalculoDoRats
{
    public const decimal ValorMaximo = 1_000_000m;

    /// <summary>Positivo, com no máximo duas casas e dentro do limite.</summary>
    public static bool ValorValido(decimal valor) => valor > 0m && valor <= ValorMaximo && decimal.Round(valor, 2) == valor;

    /// <summary>
    /// Divide o total em centavos. O resto é distribuído um centavo por pessoa, na ordem recebida (a ordem de entrada
    /// no grupo), de modo que a soma das parcelas é sempre o total.
    /// </summary>
    /// <exception cref="ArgumentException">Valor inválido, ninguém ou pessoa repetida.</exception>
    public static IReadOnlyList<Parcela> Dividir(decimal total, IReadOnlyList<Guid> participantes)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        ExigirValor(total);
        if (participantes.Count == 0 || participantes.Distinct().Count() != participantes.Count || participantes.Contains(Guid.Empty))
        {
            throw new ArgumentException("Os participantes são inválidos.", nameof(participantes));
        }

        var centavos = (long)(total * 100m);
        var parte = centavos / participantes.Count;
        var resto = centavos % participantes.Count;
        return [.. participantes.Select((p, i) => new Parcela(p, (parte + (i < resto ? 1 : 0)) / 100m))];
    }

    /// <summary>O pagador recebe crédito do total; cada participante, a dívida da própria parcela.</summary>
    public static IReadOnlyList<Variacao> DaDespesa(Guid pagador, IReadOnlyList<Parcela> parcelas)
    {
        ArgumentNullException.ThrowIfNull(parcelas);
        var total = parcelas.Sum(p => p.Valor);
        var variacoes = parcelas.ToDictionary(p => p.PessoaId, p => -p.Valor);
        variacoes[pagador] = variacoes.GetValueOrDefault(pagador) + total;
        // Quem não teve o saldo alterado (por exemplo, pagou só para si) não gera lançamento.
        return [.. variacoes.Where(v => v.Value != 0m).Select(v => new Variacao(v.Key, v.Value))];
    }

    /// <summary>Acerto: <paramref name="de"/> pagou <paramref name="para"/>; a dívida de quem pagou diminui.</summary>
    public static IReadOnlyList<Variacao> DoAcerto(Guid de, Guid para, decimal valor) => Par(de, valor, para, -valor, valor);

    /// <summary>Ajuste manual: <paramref name="de"/> passa a dever <paramref name="valor"/> a mais para <paramref name="para"/>.</summary>
    public static IReadOnlyList<Variacao> DoAjuste(Guid de, Guid para, decimal valor) => Par(de, -valor, para, valor, valor);

    public static IReadOnlyList<Variacao> Estornar(IEnumerable<Variacao> originais) => [.. originais.Select(v => v with { Valor = -v.Valor })];

    /// <summary>Menor devedor paga o maior credor, repetidamente, até zerar.</summary>
    public static IReadOnlyList<Transferencia> SugerirAcertos(IReadOnlyDictionary<Guid, decimal> saldos)
    {
        ArgumentNullException.ThrowIfNull(saldos);
        var devedores = new Queue<(Guid Id, decimal Valor)>(saldos.Where(s => s.Value < 0).OrderBy(s => s.Value).ThenBy(s => s.Key).Select(s => (s.Key, -s.Value)));
        var credores = new Queue<(Guid Id, decimal Valor)>(saldos.Where(s => s.Value > 0).OrderByDescending(s => s.Value).ThenBy(s => s.Key).Select(s => (s.Key, s.Value)));
        var sugestoes = new List<Transferencia>();

        var devedor = default((Guid Id, decimal Valor));
        var credor = default((Guid Id, decimal Valor));
        while ((devedor.Valor > 0 || devedores.TryDequeue(out devedor)) && (credor.Valor > 0 || credores.TryDequeue(out credor)))
        {
            var valor = Math.Min(devedor.Valor, credor.Valor);
            sugestoes.Add(new Transferencia(devedor.Id, credor.Id, valor));
            devedor.Valor -= valor;
            credor.Valor -= valor;
        }

        return sugestoes;
    }

    private static IReadOnlyList<Variacao> Par(Guid a, decimal deltaA, Guid b, decimal deltaB, decimal valor)
    {
        ExigirValor(valor);
        if (a == b || a == Guid.Empty || b == Guid.Empty)
        {
            throw new ArgumentException("São necessárias duas pessoas diferentes.", nameof(b));
        }

        return [new Variacao(a, deltaA), new Variacao(b, deltaB)];
    }

    private static void ExigirValor(decimal valor)
    {
        if (!ValorValido(valor))
        {
            throw new ArgumentException("O valor deve ser positivo, com centavos exatos e dentro do limite.", nameof(valor));
        }
    }
}
