using Waca.Application.Convites;
using Waca.Domain.Convites;

namespace Waca.Application.Tests.Convites;

/// <summary>Repositório de convites e participações em memória, com as mesmas regras atômicas do real.</summary>
internal sealed class RepositorioDeConvitesFalso : IRepositorioConvites, IRepositorioParticipacoes
{
    public List<Convite> Convites { get; } = [];

    public Dictionary<Guid, string> NomesDasVaquinhas { get; } = [];

    /// <summary>Participações: (convite, pessoa, ativada em).</summary>
    public List<(Guid ConviteId, Guid PessoaId, DateTimeOffset AtivadaEm)> Participacoes { get; } = [];

    public Exception? Falha { get; set; }

    /// <summary>Se definido, é aplicado ao convite entre a leitura da Application e a gravação (simula uma corrida).</summary>
    public Func<Convite, Convite>? AntesDeGravar { get; set; }

    public Task<ResultadoDaEmissao> AdicionarSeNaoHouverPendenteAsync(Convite convite, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (Falha is { } falha)
        {
            throw falha;
        }

        var mesmos = Convites.Where(c => c.VaquinhaId == convite.VaquinhaId && c.Email == convite.Email).ToArray();
        if (mesmos.Any(c => c.AceitoEm is not null))
        {
            return Task.FromResult(ResultadoDaEmissao.JaParticipa);
        }

        if (mesmos.Any(c => c.EstadoEm(agora) == EstadoDoConvite.Pendente))
        {
            return Task.FromResult(ResultadoDaEmissao.JaPendente);
        }

        Convites.Add(convite);
        return Task.FromResult(ResultadoDaEmissao.Criado);
    }

    public Task<IReadOnlyList<Convite>> ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Convite>>([.. Convites.Where(c => c.VaquinhaId == vaquinhaId)]);

    public Task<Convite?> ObterAsync(Guid vaquinhaId, Guid conviteId, CancellationToken cancellationToken) =>
        Task.FromResult(Convites.FirstOrDefault(c => c.VaquinhaId == vaquinhaId && c.Id == conviteId));

    public Task<bool> RevogarAsync(Guid vaquinhaId, Guid conviteId, DateTimeOffset em, CancellationToken cancellationToken)
    {
        var indice = Convites.FindIndex(c => c.VaquinhaId == vaquinhaId && c.Id == conviteId && c.RevogadoEm is null && c.AceitoEm is null && c.RecusadoEm is null);
        if (indice < 0)
        {
            return Task.FromResult(false);
        }

        Convites[indice] = Convites[indice].Revogar(em);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<ConviteRecebidoDados>> ListarRecebidosAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ConviteRecebidoDados>>(
            [.. Convites.Where(c => c.Email == email).Select(c => new ConviteRecebidoDados(c, NomesDasVaquinhas.GetValueOrDefault(c.VaquinhaId, "?")))]);

    public Task<ConviteRecebidoDados?> ObterRecebidoAsync(Guid conviteId, string email, CancellationToken cancellationToken)
    {
        var convite = Convites.FirstOrDefault(c => c.Id == conviteId && c.Email == email);
        return Task.FromResult(convite is null ? null : new ConviteRecebidoDados(convite, NomesDasVaquinhas.GetValueOrDefault(convite.VaquinhaId, "?")));
    }

    public Task<ResultadoDoAceite> AceitarAsync(Guid conviteId, string email, Guid pessoaId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (Falha is { } falha)
        {
            throw falha;
        }

        var indice = Convites.FindIndex(c => c.Id == conviteId && c.Email == email);
        if (indice < 0)
        {
            return Task.FromResult(ResultadoDoAceite.NaoPendente);
        }

        if (AntesDeGravar is { } corrida)
        {
            Convites[indice] = corrida(Convites[indice]);
        }

        var convite = Convites[indice];
        if (convite.EstadoEm(agora) != EstadoDoConvite.Pendente)
        {
            return Task.FromResult(ResultadoDoAceite.NaoPendente);
        }

        if (Participacoes.Any(p => p.PessoaId == pessoaId && Convites.Any(c => c.Id == p.ConviteId && c.VaquinhaId == convite.VaquinhaId)))
        {
            return Task.FromResult(ResultadoDoAceite.JaParticipa);
        }

        Convites[indice] = convite.Aceitar(agora);
        Participacoes.Add((conviteId, pessoaId, agora));
        return Task.FromResult(ResultadoDoAceite.Aceito);
    }

    public Task<bool> RecusarAsync(Guid conviteId, string email, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var indice = Convites.FindIndex(c => c.Id == conviteId && c.Email == email);
        if (indice < 0 || Convites[indice].EstadoEm(agora) != EstadoDoConvite.Pendente)
        {
            return Task.FromResult(false);
        }

        Convites[indice] = Convites[indice].Recusar(agora);
        return Task.FromResult(true);
    }

    Task<IReadOnlyList<ParticipanteResumo>> IRepositorioParticipacoes.ListarPorVaquinhaAsync(Guid vaquinhaId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ParticipanteResumo>>(
        [
            .. Participacoes
                .Select(p => (p, c: Convites.First(c => c.Id == p.ConviteId)))
                .Where(x => x.c.VaquinhaId == vaquinhaId)
                .Select(x => new ParticipanteResumo(x.c.Id, x.c.Nome, x.c.Email, x.c.Cota.Valor, x.p.AtivadaEm)),
        ]);

    public Task<IReadOnlyList<MinhaParticipacaoResumo>> ListarPorPessoaAsync(Guid pessoaId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MinhaParticipacaoResumo>>(
        [
            .. Participacoes
                .Where(p => p.PessoaId == pessoaId)
                .Select(p => (p, c: Convites.First(c => c.Id == p.ConviteId)))
                .Select(x => new MinhaParticipacaoResumo(x.c.VaquinhaId, NomesDasVaquinhas.GetValueOrDefault(x.c.VaquinhaId, "?"), x.c.Cota.Valor, x.p.AtivadaEm)),
        ]);
}
