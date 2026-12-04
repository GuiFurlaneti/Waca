using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Waca.Domain.Convites;

namespace Waca.Application.Convites;

/// <summary>
/// Caso de uso: o organizador revoga um convite pendente da própria vaquinha. Repetir a revogação é inofensivo;
/// um convite expirado não pode ser revogado.
/// </summary>
public sealed class RevogarConvite(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioConvites convites, TimeProvider relogio)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="ConviteNaoEncontradoException">O convite não existe nessa vaquinha.</exception>
    /// <exception cref="ConviteExpiradoException">O convite já expirou.</exception>
    /// <exception cref="FalhaNoRepositorioException">A operação não foi concluída.</exception>
    public async Task ExecutarAsync(Guid vaquinhaId, Guid conviteId, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);

        Convite? convite;
        try
        {
            convite = await convites.ObterAsync(vaquinhaId, conviteId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar o convite.", excecao);
        }

        if (convite is null || convite.VaquinhaId != vaquinhaId)
        {
            throw new ConviteNaoEncontradoException();
        }

        var agora = relogio.GetUtcNow();
        switch (convite.EstadoEm(agora))
        {
            case EstadoDoConvite.Revogado:
                return;
            case EstadoDoConvite.Expirado:
                throw new ConviteExpiradoException();
            case EstadoDoConvite.Aceito:
            case EstadoDoConvite.Recusado:
                // Convite aceito vira participação (encerramento: DEC-017, pendente); recusado já está encerrado.
                throw new ConviteNaoPendenteException();
        }

        try
        {
            // Se outra requisição revogou entre a leitura e esta gravação, o resultado é o mesmo (já revogado).
            await convites.RevogarAsync(vaquinhaId, conviteId, agora, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível revogar o convite.", excecao);
        }
    }
}
