using Waca.Application.Comum;
using Waca.Application.Convites;

namespace Waca.Application.Vaquinhas;

public interface IRepositorioDaCotaDoCriador
{
    /// <summary>Abre a participação do organizador. Devolve falso se a pessoa já participa (decidido pelo banco).</summary>
    Task<bool> EntrarAsync(Guid vaquinhaId, Guid pessoaId, decimal cota, DateTimeOffset agora, CancellationToken cancellationToken);
}

public sealed class CriadorJaParticipaException() : Exception("O criador já participa desta Waquinha.");

/// <summary>
/// Caso de uso: o organizador de uma Waquinha criada sem a própria cota passa a participar dela, por decisão dele.
/// A participação começa no momento do pedido; nada do que já existe muda.
/// </summary>
public sealed class EntrarComMinhaCota(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioDaCotaDoCriador participacao, TimeProvider relogio)
{
    public async Task ExecutarAsync(Guid vaquinhaId, decimal cota, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);
        bool entrou;
        try
        {
            entrou = await participacao.EntrarAsync(vaquinhaId, organizadorId, cota, relogio.GetUtcNow(), cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível gravar a participação.", excecao);
        }

        if (!entrou)
        {
            throw new CriadorJaParticipaException();
        }
    }
}
