using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Vaquinhas;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Pagamentos;

/// <summary>O participante não existe nessa vaquinha.</summary>
public sealed class ParticipanteNaoEncontradoException : Exception
{
    public ParticipanteNaoEncontradoException() : base("Participante não encontrado.")
    {
    }
}

/// <summary>A nova cota é menor que o valor já comprometido (confirmado + em análise) pelo participante.</summary>
public sealed class CotaAbaixoDoComprometidoException : Exception
{
    public CotaAbaixoDoComprometidoException() : base("A nova cota é menor que o valor já comprometido.")
    {
    }
}

/// <summary>Resultado da alteração. <see cref="Alterada"/> é falso quando a nova cota é igual à atual (nada é gravado).</summary>
public sealed record CotaAlterada(bool Alterada, decimal CotaAnterior, decimal Cota);

/// <summary>
/// Caso de uso: o organizador altera a cota de um participante da própria vaquinha. O histórico de alterações é
/// imutável; o mesmo valor não gera alteração; a cota não pode ficar abaixo do já comprometido (D-07: o total combinado
/// acompanha a soma das cotas ativas).
/// </summary>
public sealed class AlterarCotaDoParticipante(
    IAtorAtual atorAtual,
    IRepositorioVaquinhas vaquinhas,
    IRepositorioFinanceiro financeiro,
    IGeradorDeIdentificadores gerador,
    TimeProvider relogio,
    OpcoesDeConvites opcoes)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="ParticipanteNaoEncontradoException">O participante não existe nessa vaquinha.</exception>
    /// <exception cref="EntradaInvalidaException">Cota inválida (campo Cota).</exception>
    /// <exception cref="CotaAbaixoDoComprometidoException">A cota ficaria abaixo do valor comprometido.</exception>
    /// <exception cref="FalhaNoRepositorioException">A operação não foi concluída.</exception>
    public async Task<CotaAlterada> ExecutarAsync(Guid vaquinhaId, Guid participacaoId, string? cotaTexto, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);
        var nova = InterpretarCota(cotaTexto, opcoes.CotaMaxima);

        var todas = await ConversaoDePagamentos.ConsultarAsync(() => financeiro.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken));
        var participacao = todas.FirstOrDefault(p => p.Participacao.Id == participacaoId)
            ?? throw new ParticipanteNaoEncontradoException();

        var anterior = participacao.Participacao.Cota.Valor;
        var agora = relogio.GetUtcNow();
        var alteracaoId = gerador.NovoId();
        var alterada = false;
        await ConversaoDePagamentos.ModificarAsync(
            financeiro,
            participacaoId,
            p => alterada = p.AlterarCota(alteracaoId, nova, organizadorId, agora),
            () => new CotaAbaixoDoComprometidoException(),
            cancellationToken);

        return new CotaAlterada(alterada, anterior, nova.Valor);
    }

    private static ValorMonetario InterpretarCota(string? texto, decimal maxima)
    {
        if (!decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor))
        {
            throw new EntradaInvalidaException("Cota", "A cota deve ser um valor decimal com ponto, como 150.00.", new FormatException());
        }

        try
        {
            var cota = ValorMonetario.Criar(valor);
            return cota.Valor > 0m && cota.Valor <= maxima ? cota : throw new ArgumentOutOfRangeException(nameof(texto));
        }
        catch (ArgumentException excecao)
        {
            throw new EntradaInvalidaException("Cota", "A cota deve ser positiva, com centavos exatos e dentro do limite.", excecao);
        }
    }
}
