using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Vaquinhas;
using Waca.Domain.Participacoes;

namespace Waca.Application.Pagamentos;

/// <summary>Tipos de evento do histórico. O histórico é derivado dos registros existentes: nada novo é gravado.</summary>
public static class TipoDeEvento
{
    public const string ConviteEmitido = "conviteEmitido";
    public const string ConviteAceito = "conviteAceito";
    public const string ConviteRecusado = "conviteRecusado";
    public const string ConviteRevogado = "conviteRevogado";
    public const string ParticipacaoAtivada = "participacaoAtivada";
    public const string PagamentoDeclarado = "pagamentoDeclarado";
    public const string PagamentoConfirmado = "pagamentoConfirmado";
    public const string PagamentoRecusado = "pagamentoRecusado";
    public const string CotaAlterada = "cotaAlterada";
    public const string PagamentoRegistrado = "pagamentoRegistrado";
}

/// <summary>Um fato do histórico. <see cref="Valor"/> é a cota ou o valor do pagamento (na alteração de cota, a nova); <see cref="ValorAnterior"/> só existe na alteração de cota; <see cref="Motivo"/> só na recusa.</summary>
public sealed record EventoDoHistorico(string Tipo, DateTimeOffset Quando, string Participante, decimal? Valor, string? Motivo, decimal? ValorAnterior = null);

/// <summary>
/// Caso de uso: o organizador consulta o histórico completo da própria vaquinha (convites e pagamentos), do fato mais
/// recente para o mais antigo. O organizador vê o necessário para administrar (DEC-018).
/// </summary>
public sealed class ListarHistoricoDaVaquinha(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioConvites convites, IRepositorioFinanceiro financeiro)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<IReadOnlyList<EventoDoHistorico>> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);

        var eventos = new List<EventoDoHistorico>();
        foreach (var convite in await ConversaoDePagamentos.ConsultarAsync(() => convites.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken)))
        {
            eventos.Add(new(TipoDeEvento.ConviteEmitido, convite.CriadoEm, convite.Nome, convite.Cota.Valor, null));
            if (convite.AceitoEm is { } aceito)
            {
                eventos.Add(new(TipoDeEvento.ConviteAceito, aceito, convite.Nome, convite.Cota.Valor, null));
            }

            if (convite.RecusadoEm is { } recusado)
            {
                eventos.Add(new(TipoDeEvento.ConviteRecusado, recusado, convite.Nome, convite.Cota.Valor, null));
            }

            if (convite.RevogadoEm is { } revogado)
            {
                eventos.Add(new(TipoDeEvento.ConviteRevogado, revogado, convite.Nome, convite.Cota.Valor, null));
            }
        }

        foreach (var participacao in await ConversaoDePagamentos.ConsultarAsync(() => financeiro.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken)))
        {
            eventos.AddRange(EventosDosPagamentos(participacao.Participacao, participacao.Nome));
        }

        return [.. Ordenar(eventos)];
    }

    internal static IEnumerable<EventoDoHistorico> EventosDosPagamentos(Participacao participacao, string nome)
    {
        foreach (var a in participacao.AlteracoesCota)
        {
            yield return new(TipoDeEvento.CotaAlterada, a.AlteradoEm, nome, a.NovoValor.Valor, null, a.ValorAnterior.Valor);
        }

        foreach (var p in participacao.Pagamentos)
        {
            // Lançamento sem aprovação: um fato só. Os dois fatos abaixo são do histórico anterior à mudança de regra.
            if (p.Status == StatusPagamento.Confirmado && p.DecididoEm == p.DeclaradoEm)
            {
                yield return new(TipoDeEvento.PagamentoRegistrado, p.DeclaradoEm, nome, p.Valor.Valor, null);
                continue;
            }

            yield return new(TipoDeEvento.PagamentoDeclarado, p.DeclaradoEm, nome, p.Valor.Valor, null);
            if (p.Status == StatusPagamento.Confirmado && p.DecididoEm is { } confirmado)
            {
                yield return new(TipoDeEvento.PagamentoConfirmado, confirmado, nome, p.Valor.Valor, null);
            }
            else if (p.Status == StatusPagamento.Rejeitado && p.DecididoEm is { } rejeitado)
            {
                yield return new(TipoDeEvento.PagamentoRecusado, rejeitado, nome, p.Valor.Valor, p.Justificativa);
            }
        }
    }

    internal static IEnumerable<EventoDoHistorico> Ordenar(IEnumerable<EventoDoHistorico> eventos) =>
        eventos.OrderByDescending(e => e.Quando).ThenBy(e => e.Tipo, StringComparer.Ordinal);
}

/// <summary>
/// Caso de uso: o participante consulta o histórico da própria participação (ativação e pagamentos), do mais recente
/// para o mais antigo. Nada de outras pessoas (DEC-018).
/// </summary>
public sealed class ListarMeuHistorico(IAtorAtual atorAtual, IRepositorioParticipacoes participacoes, IRepositorioFinanceiro financeiro)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A pessoa não participa dessa vaquinha.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<IReadOnlyList<EventoDoHistorico>> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();

        var minhas = await ConversaoDePagamentos.ConsultarAsync(() => participacoes.ListarPorPessoaAsync(pessoaId, cancellationToken));
        var minha = minhas.FirstOrDefault(p => p.VaquinhaId == vaquinhaId) ?? throw new VaquinhaNaoEncontradaException();
        var financeira = await ConversaoDePagamentos.ConsultarAsync(() => financeiro.ObterDaPessoaAsync(vaquinhaId, pessoaId, cancellationToken))
            ?? throw new VaquinhaNaoEncontradaException();

        var eventos = new List<EventoDoHistorico> { new(TipoDeEvento.ParticipacaoAtivada, minha.AtivadaEm, financeira.Nome, minha.Cota, null) };
        eventos.AddRange(ListarHistoricoDaVaquinha.EventosDosPagamentos(financeira.Participacao, financeira.Nome));
        return [.. ListarHistoricoDaVaquinha.Ordenar(eventos)];
    }
}
