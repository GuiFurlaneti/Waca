using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Waca.Domain.Convites;

namespace Waca.Application.Convites;

/// <summary>Caso de uso: o organizador lista os convites da própria vaquinha, do mais recente para o mais antigo.</summary>
public sealed class ListarConvitesDaVaquinha(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioConvites convites, TimeProvider relogio)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<IReadOnlyList<ConviteResumo>> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);

        IReadOnlyList<Convite> lista;
        try
        {
            lista = await convites.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar os convites.", excecao);
        }

        var agora = relogio.GetUtcNow();
        return lista.Where(c => c.VaquinhaId == vaquinhaId).Select(c => ConviteResumo.De(c, agora)).ToArray();
    }
}
