using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Convites;

/// <summary>Dados informados pelo organizador. A cota é um texto decimal com ponto (por exemplo, 150.00).</summary>
public sealed record ConvidarParticipanteComando(Guid VaquinhaId, string? Nome, string? Email, string? Cota);

/// <summary>
/// Caso de uso: o organizador emite um convite individual (nome, e-mail e cota positiva) para a própria vaquinha.
/// </summary>
/// <remarks>
/// O convite nasce pendente e não conta no combinado. Há no máximo um convite pendente por e-mail em cada vaquinha.
/// </remarks>
public sealed class ConvidarParticipante(
    IAtorAtual atorAtual,
    IRepositorioVaquinhas vaquinhas,
    IRepositorioConvites convites,
    IGeradorDeIdentificadores gerador,
    TimeProvider relogio,
    OpcoesDeConvites opcoes,
    IConsultaDeContas? contas = null)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="EntradaInvalidaException">Nome, e-mail ou cota inválidos.</exception>
    /// <exception cref="ConvitePendenteExistenteException">Já há convite pendente para o e-mail.</exception>
    /// <exception cref="FalhaNoRepositorioException">A gravação não foi concluída.</exception>
    public async Task<ConviteResumo> ExecutarAsync(ConvidarParticipanteComando comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, comando.VaquinhaId, organizadorId, cancellationToken);

        var cota = InterpretarCota(comando.Cota, opcoes.CotaMaxima);
        var agora = relogio.GetUtcNow();
        Convite convite;
        try
        {
            convite = Convite.Emitir(gerador.NovoId(), comando.VaquinhaId, Nomes.Capitalizar(comando.Nome?.Trim() ?? string.Empty), comando.Email ?? string.Empty, cota, agora, opcoes.Validade);
        }
        catch (ArgumentException excecao) when (excecao.ParamName is "nome" or "email")
        {
            throw new EntradaInvalidaException(excecao.ParamName == "nome" ? "Nome" : "Email", excecao.Message, excecao);
        }

        if (opcoes.ExigirContaExistente)
        {
            // Sem a consulta configurada a regra não pode ser verificada: falha em vez de liberar.
            var consulta = contas ?? throw new InvalidOperationException("A consulta de contas não está configurada.");
            bool existe;
            try
            {
                existe = await consulta.ExisteContaAtivaAsync(convite.Email, cancellationToken);
            }
            catch (Exception excecao) when (excecao is not OperationCanceledException)
            {
                throw new FalhaNoRepositorioException("Não foi possível verificar a conta.", excecao);
            }

            if (!existe)
            {
                throw new UsuarioNaoCadastradoException();
            }
        }

        ResultadoDaEmissao resultado;
        try
        {
            resultado = await convites.AdicionarSeNaoHouverPendenteAsync(convite, agora, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível gravar o convite.", excecao);
        }

        return resultado switch
        {
            ResultadoDaEmissao.Criado => ConviteResumo.De(convite, agora),
            ResultadoDaEmissao.JaParticipa => throw new ParticipacaoJaExisteException(),
            _ => throw new ConvitePendenteExistenteException(),
        };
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
            if (cota.Valor <= 0m || cota.Valor > maxima)
            {
                throw new ArgumentOutOfRangeException(nameof(texto));
            }

            return cota;
        }
        catch (ArgumentException excecao)
        {
            throw new EntradaInvalidaException("Cota", "A cota deve ser positiva, com centavos exatos e dentro do limite.", excecao);
        }
    }
}
