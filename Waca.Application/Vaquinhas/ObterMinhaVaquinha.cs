using Waca.Application.Comum;
using Waca.Domain.Vaquinhas;

namespace Waca.Application.Vaquinhas;

/// <summary>
/// Caso de uso: o ator atual consulta uma vaquinha que ele organiza.
/// </summary>
/// <remarks>
/// Uma vaquinha inexistente e uma vaquinha de outro organizador são indistinguíveis para quem consulta
/// (<see langword="null"/>): a resposta não revela a existência de vaquinhas alheias.
/// </remarks>
public sealed class ObterMinhaVaquinha
{
    private readonly IAtorAtual _atorAtual;
    private readonly IRepositorioVaquinhas _repositorio;

    public ObterMinhaVaquinha(IAtorAtual atorAtual, IRepositorioVaquinhas repositorio)
    {
        ArgumentNullException.ThrowIfNull(atorAtual);
        ArgumentNullException.ThrowIfNull(repositorio);

        _atorAtual = atorAtual;
        _repositorio = repositorio;
    }

    /// <returns>A vaquinha, ou <see langword="null"/> se não existir ou não for do ator.</returns>
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    /// <exception cref="OperationCanceledException">A operação foi cancelada.</exception>
    public async Task<VaquinhaResumo?> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizadorId = _atorAtual.ExigirPessoaId();
        if (vaquinhaId == Guid.Empty)
        {
            return null;
        }

        Domain.Vaquinhas.Vaquinha? vaquinha;
        try
        {
            vaquinha = await _repositorio.ObterPorIdAsync(vaquinhaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar a vaquinha.", excecao);
        }

        // Defesa adicional: nunca devolve vaquinha de outro organizador, mesmo que o repositório erre.
        return vaquinha is null || !vaquinha.Administra(organizadorId)
            ? null
            : new VaquinhaResumo(vaquinha.Id, vaquinha.Nome, vaquinha.CriadaEm);
    }
}
