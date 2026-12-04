using Waca.Domain.Convites;

namespace Waca.Application.Convites;

/// <summary>Resultado da tentativa de emitir um convite.</summary>
public enum ResultadoDaEmissao
{
    Criado = 1,

    /// <summary>Já existe um convite pendente para o e-mail nesta vaquinha.</summary>
    JaPendente = 2,

    /// <summary>O e-mail já tem um convite aceito (já participa) nesta vaquinha.</summary>
    JaParticipa = 3,
}

/// <summary>Resultado da tentativa de aceitar um convite.</summary>
public enum ResultadoDoAceite
{
    Aceito = 1,

    /// <summary>O convite deixou de estar pendente (revogado, expirado, recusado ou aceito) antes da gravação.</summary>
    NaoPendente = 2,

    /// <summary>A pessoa já participa da vaquinha.</summary>
    JaParticipa = 3,
}

/// <summary>Convite pendente visto pelo convidado, com o nome da vaquinha.</summary>
public sealed record ConviteRecebidoDados(Convite Convite, string NomeDaVaquinha);

/// <summary>Porta de persistência dos convites. A implementação fica fora da Application.</summary>
public interface IRepositorioConvites
{
    /// <summary>
    /// Grava o convite, de forma atômica, somente se a vaquinha ainda não tiver um convite <b>pendente</b>
    /// (não encerrado e não expirado em <paramref name="agora"/>) nem aceito para o mesmo e-mail.
    /// </summary>
    Task<ResultadoDaEmissao> AdicionarSeNaoHouverPendenteAsync(Convite convite, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Convites da vaquinha, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<Convite>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    Task<Convite?> ObterAsync(Guid vaquinhaId, Guid conviteId, CancellationToken cancellationToken);

    /// <summary>Marca como revogado, de forma atômica, só se ainda não estiver encerrado. <see langword="false"/> se já estava.</summary>
    Task<bool> RevogarAsync(Guid vaquinhaId, Guid conviteId, DateTimeOffset em, CancellationToken cancellationToken);

    /// <summary>Convites de qualquer estado dirigidos ao e-mail (normalizado), do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<ConviteRecebidoDados>> ListarRecebidosAsync(string email, CancellationToken cancellationToken);

    /// <summary>O convite, somente se for dirigido ao e-mail informado; caso contrário <see langword="null"/>.</summary>
    Task<ConviteRecebidoDados?> ObterRecebidoAsync(Guid conviteId, string email, CancellationToken cancellationToken);

    /// <summary>
    /// Em uma única transação: marca o convite como aceito, só se estiver pendente em <paramref name="agora"/> e for do
    /// e-mail informado, e cria a participação ativa da pessoa. Nada é gravado se o convite deixou de estar pendente
    /// (por exemplo, revogado ou expirado entre a leitura e a gravação) ou se a pessoa já participa.
    /// </summary>
    Task<ResultadoDoAceite> AceitarAsync(Guid conviteId, string email, Guid pessoaId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Marca como recusado, de forma atômica, só se pendente em <paramref name="agora"/> e do e-mail informado.</summary>
    Task<bool> RecusarAsync(Guid conviteId, string email, DateTimeOffset agora, CancellationToken cancellationToken);
}
