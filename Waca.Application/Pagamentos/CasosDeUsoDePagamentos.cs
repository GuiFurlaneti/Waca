using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Vaquinhas;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;

namespace Waca.Application.Pagamentos;

/// <summary>Pagamento visto por quem o declarou ou por quem o analisa.</summary>
public sealed record PagamentoResumo(
    Guid Id,
    decimal Valor,
    StatusPagamento Status,
    DateTimeOffset DeclaradoEm,
    DateTimeOffset? DecididoEm,
    string? Justificativa);

/// <summary>Situação financeira da própria participação, vista pelo participante (DEC-018: só os próprios valores).</summary>
public sealed record MeusPagamentos(decimal Cota, decimal Confirmado, decimal EmAnalise, decimal Disponivel, decimal Restante, IReadOnlyList<PagamentoResumo> Itens);

/// <summary>Pagamento na fila do organizador, com o nome de quem o declarou.</summary>
public sealed record PagamentoParaAnalise(PagamentoResumo Pagamento, string Participante, decimal CotaDoParticipante);

/// <summary>Visão financeira da vaquinha para o organizador. O arrecadado soma só o que foi confirmado.</summary>
public sealed record PagamentosDaVaquinha(IReadOnlyList<PagamentoParaAnalise> Itens, decimal Arrecadado, decimal EmAnalise, decimal TotalCombinado);

internal static class ConversaoDePagamentos
{
    public static PagamentoResumo Resumir(Pagamento p) =>
        new(p.Id, p.Valor.Valor, p.Status, p.DeclaradoEm, p.DecididoEm, p.Justificativa);

    public static ValorMonetario InterpretarValor(string? texto)
    {
        if (!decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor))
        {
            throw new EntradaInvalidaException("Valor", "O valor deve ser um decimal com ponto, como 50.00.", new FormatException());
        }

        try
        {
            var dinheiro = ValorMonetario.Criar(valor);
            return dinheiro.Valor > 0m ? dinheiro : throw new ArgumentOutOfRangeException(nameof(texto));
        }
        catch (ArgumentException excecao)
        {
            throw new EntradaInvalidaException("Valor", "O valor deve ser positivo e ter centavos exatos.", excecao);
        }
    }

    /// <summary>
    /// Executa a mutação do domínio sob o bloqueio do repositório. Violação de regra do domínio
    /// (<see cref="InvalidOperationException"/>) vira <paramref name="traduzir"/>; falha de banco vira FalhaNoRepositorio.
    /// </summary>
    public static async Task ModificarAsync(
        IRepositorioFinanceiro repositorio,
        Guid participacaoId,
        Action<Participacao> mutacao,
        Func<Exception> traduzir,
        CancellationToken cancellationToken)
    {
        InvalidOperationException? regra = null;
        try
        {
            await repositorio.ModificarAsync(
                participacaoId,
                participacao =>
                {
                    try
                    {
                        mutacao(participacao);
                    }
                    catch (InvalidOperationException excecao)
                    {
                        regra = excecao;
                        throw;
                    }
                },
                cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw regra is not null ? traduzir() : new FalhaNoRepositorioException("Não foi possível gravar o pagamento.", excecao);
        }
    }

    public static async Task<T> ConsultarAsync<T>(Func<Task<T>> consulta)
    {
        try
        {
            return await consulta();
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar os pagamentos.", excecao);
        }
    }
}

/// <summary>Caso de uso: o participante consulta a situação financeira e os pagamentos da própria participação.</summary>
public sealed class ConsultarMeusPagamentos(IAtorAtual atorAtual, IRepositorioFinanceiro financeiro)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A pessoa não participa dessa vaquinha.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<MeusPagamentos> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var minha = await ConversaoDePagamentos.ConsultarAsync(() => financeiro.ObterDaPessoaAsync(vaquinhaId, pessoaId, cancellationToken))
            ?? throw new VaquinhaNaoEncontradaException();

        var p = minha.Participacao;
        return new MeusPagamentos(
            p.Cota.Valor,
            p.Confirmado.Valor,
            p.Pendente.Valor,
            p.Disponivel.Valor,
            p.Restante.Valor,
            [.. p.Pagamentos.OrderByDescending(x => x.DeclaradoEm).ThenByDescending(x => x.Id).Select(ConversaoDePagamentos.Resumir)]);
    }
}

/// <summary>
/// Caso de uso: o organizador vê os pagamentos de todos os participantes da própria vaquinha, com o arrecadado
/// (só confirmado) e o que ainda está em análise.
/// </summary>
public sealed class ListarPagamentosDaVaquinha(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioFinanceiro financeiro)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<PagamentosDaVaquinha> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);

        var participacoes = await ConversaoDePagamentos.ConsultarAsync(() => financeiro.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken));
        var itens = participacoes
            .SelectMany(x => x.Participacao.Pagamentos.Select(p => new PagamentoParaAnalise(ConversaoDePagamentos.Resumir(p), x.Nome, x.Participacao.Cota.Valor)))
            .OrderByDescending(i => i.Pagamento.Status == StatusPagamento.AguardandoConfirmacao)
            .ThenByDescending(i => i.Pagamento.DeclaradoEm)
            .ThenByDescending(i => i.Pagamento.Id)
            .ToArray();

        return new PagamentosDaVaquinha(
            itens,
            participacoes.Sum(x => x.Participacao.Confirmado.Valor),
            participacoes.Sum(x => x.Participacao.Pendente.Valor),
            participacoes.Sum(x => x.Participacao.Cota.Valor));
    }
}
