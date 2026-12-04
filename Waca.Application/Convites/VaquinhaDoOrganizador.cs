using Waca.Application.Comum;
using Waca.Application.Vaquinhas;

namespace Waca.Application.Convites;

internal static class VaquinhaDoOrganizador
{
    /// <exception cref="VaquinhaNaoEncontradaException">Não existe ou é de outro organizador (indistinguíveis).</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public static async Task ExigirAsync(IRepositorioVaquinhas vaquinhas, Guid vaquinhaId, Guid organizadorId, CancellationToken cancellationToken)
    {
        Domain.Vaquinhas.Vaquinha? vaquinha;
        try
        {
            vaquinha = vaquinhaId == Guid.Empty ? null : await vaquinhas.ObterPorIdAsync(vaquinhaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar a vaquinha.", excecao);
        }

        if (vaquinha is null || vaquinha.OrganizadorId != organizadorId)
        {
            throw new VaquinhaNaoEncontradaException();
        }
    }
}
