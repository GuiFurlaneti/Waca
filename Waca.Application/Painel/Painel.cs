using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Rats;
using Waca.Domain.Participacoes;

namespace Waca.Application.Painel;

public static class TipoDeGrupo
{
    public const string Waquinha = "waquinha";
    public const string Rats = "rats";
}

/// <summary>Saldo da pessoa em um grupo. Positivo: a receber. Negativo: a pagar.</summary>
public sealed record GrupoNoPainel(Guid Id, string Nome, string Tipo, decimal Saldo, decimal Gasto, bool SouCriador = false);

/// <summary>Fato que alterou o saldo da pessoa. <see cref="Efeito"/> positivo melhora o saldo.</summary>
public sealed record Movimento(DateTimeOffset Quando, Guid GrupoId, string Grupo, string Descricao, decimal Efeito);

public sealed record Gasto(string Descricao, string Grupo, decimal Valor, DateOnly Data, string Categoria);

public sealed record TotalDaCategoria(string Categoria, decimal Valor);

public sealed record PontoDoSaldo(DateOnly Data, decimal Saldo);

public static class OrigemFinanceira
{
    public const string Waquinhas = "waquinhas";
    public const string Rats = "rats";
    public const string Acertos = "acertos";
}

/// <summary>Quanto cada funcionalidade contribui para os valores em aberto.</summary>
public sealed record TotalDaOrigem(string Origem, decimal AReceber, decimal APagar);

/// <summary>
/// Acertos da pessoa para o Início: o que falta no total e as parcelas vencidas ou que vencem até <see cref="Ate"/>.
/// Não dependem do grupo escolhido, porque Acertos não pertencem a grupo nenhum.
/// </summary>
public sealed record AcertosNoPainel(decimal AReceber, decimal APagar, bool Tem, DateOnly Hoje, DateOnly Ate, IReadOnlyList<Acerto> Vencimentos);

public sealed record PainelDaPessoa(
    decimal Saldo,
    decimal AReceber,
    decimal APagar,
    decimal Pago,
    IReadOnlyList<TotalDaCategoria> Categorias,
    IReadOnlyList<GrupoNoPainel> Grupos,
    IReadOnlyList<GrupoNoPainel> TodosOsGrupos,
    IReadOnlyList<Gasto> PrincipaisGastos,
    IReadOnlyList<Movimento> Movimentos,
    IReadOnlyList<PontoDoSaldo> Evolucao,
    IReadOnlyList<TotalDaOrigem> Origens,
    AcertosNoPainel Acertos);

/// <summary>
/// Painel financeiro da própria pessoa, calculado só a partir dos registros (nada de saldo gravado à parte).
/// </summary>
/// <remarks>
/// Waquinha: o saldo é <c>-(cota - pago)</c>; gasto são os pagamentos lançados na própria cota. Rats: o saldo é a soma dos lançamentos; gasto é a
/// soma das parcelas das despesas vigentes. A evolução é a soma acumulada dos movimentos, que fecha com o saldo atual.
/// Waquinhas que a pessoa apenas organiza não entram no saldo pessoal.
/// Acertos entram só nos valores em aberto (saldo, a receber e a pagar), nunca em pago, gastos, movimentos ou
/// evolução: uma pendência não é dinheiro que já circulou.
/// </remarks>
public sealed class ConsultarPainel(
    IAtorAtual atorAtual,
    IRepositorioParticipacoes participacoes,
    IRepositorioFinanceiro financeiro,
    IRepositorioDeRegistros registros,
    IRepositorioRats rats,
    IRepositorioDeAcertos acertos,
    TimeProvider relogio)
{
    private const int DiasDeVencimentos = 7;
    private const int MaximoDeVencimentos = 3;

    private sealed record Parte(GrupoNoPainel Grupo, decimal Pago, List<Movimento> Movimentos, List<Gasto> Gastos);

    /// <exception cref="RatsNaoEncontradoException">O grupo pedido não é um grupo da pessoa.</exception>
    public async Task<PainelDaPessoa> ExecutarAsync(Guid? grupoId, CancellationToken ct, string? origem = null)
    {
        var eu = atorAtual.ExigirPessoaId();
        var partes = new List<Parte>();

        foreach (var minha in await participacoes.ListarPorPessoaAsync(eu, ct))
        {
            if (await financeiro.ObterDaPessoaAsync(minha.VaquinhaId, eu, ct) is { } financeira)
            {
                var meus = (await registros.ListarRegistrosAsync(minha.VaquinhaId, ct))
                    .Where(r => r.ParticipanteId == eu && r.ExcluidoEm is null)
                    .ToList();
                partes.Add(DaWaquinha(minha, financeira.Participacao, meus));
            }
        }

        foreach (var grupo in await rats.ListarDaPessoaAsync(eu, ct))
        {
            partes.Add(DoRats(grupo, await rats.ObterLivroAsync(grupo.Id, ct), eu));
        }

        if (!string.IsNullOrEmpty(origem) && origem is not (OrigemFinanceira.Waquinhas or OrigemFinanceira.Rats or OrigemFinanceira.Acertos))
        {
            throw new EntradaInvalidaException("Origem", "Campo inválido.", new FormatException());
        }

        var escolhidas = grupoId is { } id ? partes.Where(p => p.Grupo.Id == id).ToList() : partes;
        escolhidas = origem switch
        {
            OrigemFinanceira.Waquinhas => [.. escolhidas.Where(p => p.Grupo.Tipo == TipoDeGrupo.Waquinha)],
            OrigemFinanceira.Rats => [.. escolhidas.Where(p => p.Grupo.Tipo == TipoDeGrupo.Rats)],
            OrigemFinanceira.Acertos => [],
            _ => escolhidas,
        };
        if (grupoId is not null && escolhidas.Count == 0)
        {
            throw new RatsNaoEncontradoException();
        }

        var movimentos = escolhidas.SelectMany(p => p.Movimentos).OrderBy(m => m.Quando).ToList();
        var acumulado = 0m;
        var evolucao = movimentos
            .GroupBy(m => Calendario.Dia(m.Quando))
            .Select(dia => new PontoDoSaldo(dia.Key, acumulado += dia.Sum(m => m.Efeito)))
            .ToList();
        var grupos = escolhidas.Select(p => p.Grupo).ToList();

        var hoje = Calendario.Dia(relogio.GetUtcNow());
        var ate = hoje.AddDays(DiasDeVencimentos);
        var meusTotais = await acertos.TotaisAsync(eu, ct);
        var meusAcertos = new AcertosNoPainel(meusTotais.AReceber, meusTotais.APagar, await acertos.TemAlgumAsync(eu, ct), hoje, ate,
            await acertos.VencimentosAsync(eu, ate, MaximoDeVencimentos, ct));

        // Um grupo escolhido não inclui Acertos, que não pertencem a grupo nenhum.
        var pendentes = grupoId is null && (string.IsNullOrEmpty(origem) || origem == OrigemFinanceira.Acertos)
            ? meusTotais
            : new TotaisDeAcertos(0m, 0m);
        TotalDaOrigem De(string nome, string tipo)
        {
            var saldos = grupos.Where(g => g.Tipo == tipo).Select(g => g.Saldo).ToList();
            return new TotalDaOrigem(nome, saldos.Where(v => v > 0).Sum(), -saldos.Where(v => v < 0).Sum());
        }

        TotalDaOrigem[] origens =
        [
            De(OrigemFinanceira.Waquinhas, TipoDeGrupo.Waquinha),
            De(OrigemFinanceira.Rats, TipoDeGrupo.Rats),
            new(OrigemFinanceira.Acertos, pendentes.AReceber, pendentes.APagar),
        ];

        return new PainelDaPessoa(
            origens.Sum(o => o.AReceber - o.APagar),
            origens.Sum(o => o.AReceber),
            origens.Sum(o => o.APagar),
            escolhidas.Sum(p => p.Pago),
            [.. escolhidas.SelectMany(p => p.Gastos)
                .GroupBy(g => g.Categoria)
                .Select(g => new TotalDaCategoria(g.Key, g.Sum(x => x.Valor)))
                .OrderByDescending(t => t.Valor).ThenBy(t => t.Categoria, StringComparer.Ordinal)],
            grupos,
            [.. partes.Select(p => p.Grupo)],
            [.. escolhidas.SelectMany(p => p.Gastos).OrderByDescending(g => g.Valor).ThenByDescending(g => g.Data).Take(5)],
            [.. Enumerable.Reverse(movimentos).Take(15)],
            evolucao,
            origens,
            meusAcertos);
    }

    private static Parte DaWaquinha(MinhaParticipacaoResumo minha, Participacao p, IReadOnlyList<RegistroDePagamento> meus)
    {
        var nome = minha.NomeDaVaquinha;
        var cotaInicial = p.AlteracoesCota.Count > 0 ? p.AlteracoesCota[0].ValorAnterior.Valor : p.Cota.Valor;
        var movimentos = new List<Movimento> { new(minha.AtivadaEm, minha.VaquinhaId, nome, "Entrada com cota", -cotaInicial) };
        movimentos.AddRange(p.AlteracoesCota.Select(a =>
            new Movimento(a.AlteradoEm, minha.VaquinhaId, nome, "Cota alterada", a.ValorAnterior.Valor - a.NovoValor.Valor)));
        movimentos.AddRange(p.Pagamentos
            .Where(x => x.Status == StatusPagamento.Confirmado)
            .Select(x => new Movimento(x.DecididoEm!.Value, minha.VaquinhaId, nome, meus.FirstOrDefault(r => r.Id == x.Id)?.Titulo ?? "Pagamento", x.Valor.Valor)));

        return new Parte(
            new GrupoNoPainel(minha.VaquinhaId, nome, TipoDeGrupo.Waquinha, -p.Restante.Valor, meus.Sum(r => r.Valor), minha.SouCriador),
            p.Confirmado.Valor,
            movimentos,
            [.. meus.Select(r => new Gasto(r.Titulo, nome, r.Valor, r.Data, r.Categoria))]);
    }

    private static Parte DoRats(GrupoRats grupo, LivroRazao livro, Guid eu)
    {
        var operacoes = livro.Operacoes.ToDictionary(o => o.Id);
        var estornadas = livro.Operacoes.Where(o => o.EstornaId is not null).Select(o => o.EstornaId!.Value).ToHashSet();
        var vigentes = livro.Operacoes.Where(o => o.Tipo != TipoDeOperacao.Estorno && !estornadas.Contains(o.Id)).ToList();

        var movimentos = livro.Lancamentos
            .Where(l => l.PessoaId == eu)
            .Select(l =>
            {
                var o = operacoes[l.OperacaoId];
                var descricao = o.Tipo switch
                {
                    TipoDeOperacao.Despesa => o.Descricao ?? "Despesa",
                    TipoDeOperacao.Acerto => "Acerto",
                    TipoDeOperacao.Ajuste => "Ajuste",
                    _ => "Cancelamento",
                };
                return new Movimento(o.CriadaEm, grupo.Id, grupo.Nome, descricao, l.Variacao);
            })
            .ToList();

        var gastos = vigentes
            .Where(o => o.Tipo == TipoDeOperacao.Despesa)
            .SelectMany(o => o.Parcelas.Where(x => x.PessoaId == eu).Select(x =>
                new Gasto(o.Descricao ?? "Despesa", grupo.Nome, x.Valor, o.Data ?? Calendario.Dia(o.CriadaEm), o.Categoria ?? Waca.Domain.ObjetosDeValor.CategoriaDePagamento.Outros)))
            .ToList();

        var pago = vigentes
            .Where(o => o.De == eu && o.Tipo is TipoDeOperacao.Despesa or TipoDeOperacao.Acerto)
            .Sum(o => o.Valor);

        return new Parte(
            new GrupoNoPainel(grupo.Id, grupo.Nome, TipoDeGrupo.Rats, livro.SaldoDe(eu), gastos.Sum(g => g.Valor)),
            pago,
            movimentos,
            gastos);
    }
}
