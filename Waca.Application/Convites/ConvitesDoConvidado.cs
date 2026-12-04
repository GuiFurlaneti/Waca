using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Waca.Domain.Convites;

namespace Waca.Application.Convites;

/// <summary>
/// Convite pendente visto pelo convidado. Traz só o necessário para decidir: nome da vaquinha, cota proposta e validade.
/// Nunca traz participantes, totais nem dados de outras pessoas (DEC-018).
/// </summary>
public sealed record ConviteRecebidoResumo(Guid Id, string NomeDaVaquinha, decimal Cota, DateTimeOffset ExpiraEm);

/// <summary>Participação criada ao aceitar o convite.</summary>
public sealed record ParticipacaoAtivada(Guid VaquinhaId, string NomeDaVaquinha, decimal Cota, DateTimeOffset AtivadaEm);

/// <summary>
/// Caso de uso: o convidado (autenticado pelo código enviado ao próprio e-mail) lista os convites <b>pendentes</b>
/// dirigidos ao e-mail da sua sessão. Convites de outros e-mails nunca aparecem.
/// </summary>
public sealed class ListarConvitesRecebidos(IAtorAtual atorAtual, IRepositorioConvites convites, TimeProvider relogio)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator ou e-mail identificado.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<IReadOnlyList<ConviteRecebidoResumo>> ExecutarAsync(CancellationToken cancellationToken)
    {
        var email = atorAtual.ExigirEmail();

        IReadOnlyList<ConviteRecebidoDados> lista;
        try
        {
            lista = await convites.ListarRecebidosAsync(email, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar os convites.", excecao);
        }

        var agora = relogio.GetUtcNow();
        return lista
            .Where(d => d.Convite.Email == email && d.Convite.EstadoEm(agora) == EstadoDoConvite.Pendente)
            .Select(d => new ConviteRecebidoResumo(d.Convite.Id, d.NomeDaVaquinha, d.Convite.Cota.Valor, d.Convite.ExpiraEm))
            .ToArray();
    }
}

/// <summary>
/// Caso de uso: o convidado aceita a cota proposta. A participação só é criada, junto com o aceite e na mesma
/// transação, se o convite ainda estiver pendente no instante da gravação.
/// </summary>
public sealed class AceitarConvite(IAtorAtual atorAtual, IRepositorioConvites convites, IRepositorioVaquinhas vaquinhas, TimeProvider relogio)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator ou e-mail identificado.</exception>
    /// <exception cref="ConviteNaoEncontradoException">Não existe convite com esse id para o e-mail da sessão.</exception>
    /// <exception cref="ConviteExpiradoException">O convite expirou.</exception>
    /// <exception cref="ConviteNaoPendenteException">O convite foi revogado, aceito ou recusado.</exception>
    /// <exception cref="OrganizadorNaoPodeAceitarException">O ator é o organizador da vaquinha.</exception>
    /// <exception cref="ParticipacaoJaExisteException">A pessoa já participa da vaquinha.</exception>
    /// <exception cref="FalhaNoRepositorioException">A operação não foi concluída.</exception>
    public async Task<ParticipacaoAtivada> ExecutarAsync(Guid conviteId, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        var email = atorAtual.ExigirEmail();

        var recebido = await ObterAsync(convites, conviteId, email, cancellationToken);
        var convite = recebido.Convite;

        Domain.Vaquinhas.Vaquinha? vaquinha;
        try
        {
            vaquinha = await vaquinhas.ObterPorIdAsync(convite.VaquinhaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar a vaquinha.", excecao);
        }

        if (vaquinha is not null && vaquinha.OrganizadorId == pessoaId)
        {
            throw new OrganizadorNaoPodeAceitarException();
        }

        var agora = relogio.GetUtcNow();
        ExigirPendente(convite, agora);

        ResultadoDoAceite resultado;
        try
        {
            resultado = await convites.AceitarAsync(conviteId, email, pessoaId, agora, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível aceitar o convite.", excecao);
        }

        return resultado switch
        {
            ResultadoDoAceite.Aceito => new ParticipacaoAtivada(convite.VaquinhaId, recebido.NomeDaVaquinha, convite.Cota.Valor, agora),
            ResultadoDoAceite.JaParticipa => throw new ParticipacaoJaExisteException(),
            _ => throw new ConviteNaoPendenteException(),
        };
    }

    internal static async Task<ConviteRecebidoDados> ObterAsync(IRepositorioConvites convites, Guid conviteId, string email, CancellationToken cancellationToken)
    {
        ConviteRecebidoDados? recebido;
        try
        {
            recebido = conviteId == Guid.Empty ? null : await convites.ObterRecebidoAsync(conviteId, email, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar o convite.", excecao);
        }

        // Convite de outro e-mail é indistinguível de convite inexistente.
        return recebido is null || recebido.Convite.Email != email ? throw new ConviteNaoEncontradoException() : recebido;
    }

    internal static void ExigirPendente(Convite convite, DateTimeOffset agora)
    {
        switch (convite.EstadoEm(agora))
        {
            case EstadoDoConvite.Expirado:
                throw new ConviteExpiradoException();
            case EstadoDoConvite.Pendente:
                return;
            default:
                throw new ConviteNaoPendenteException();
        }
    }
}

/// <summary>Caso de uso: o convidado recusa o convite. Nada entra no combinado.</summary>
public sealed class RecusarConvite(IAtorAtual atorAtual, IRepositorioConvites convites, TimeProvider relogio)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator ou e-mail identificado.</exception>
    /// <exception cref="ConviteNaoEncontradoException">Não existe convite com esse id para o e-mail da sessão.</exception>
    /// <exception cref="ConviteExpiradoException">O convite expirou.</exception>
    /// <exception cref="ConviteNaoPendenteException">O convite foi revogado, aceito ou recusado.</exception>
    /// <exception cref="FalhaNoRepositorioException">A operação não foi concluída.</exception>
    public async Task ExecutarAsync(Guid conviteId, CancellationToken cancellationToken)
    {
        atorAtual.ExigirPessoaId();
        var email = atorAtual.ExigirEmail();

        var recebido = await AceitarConvite.ObterAsync(convites, conviteId, email, cancellationToken);
        var agora = relogio.GetUtcNow();
        AceitarConvite.ExigirPendente(recebido.Convite, agora);

        bool recusado;
        try
        {
            recusado = await convites.RecusarAsync(conviteId, email, agora, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível recusar o convite.", excecao);
        }

        if (!recusado)
        {
            throw new ConviteNaoPendenteException();
        }
    }
}

/// <summary>Lista dos participantes ativos de uma vaquinha e o total combinado (soma das cotas ativas, D-07).</summary>
public sealed record ParticipantesDaVaquinha(IReadOnlyList<ParticipanteResumo> Itens, decimal TotalCombinado);

/// <summary>Caso de uso: o organizador vê os participantes ativos da própria vaquinha e o total combinado.</summary>
public sealed class ListarParticipantesDaVaquinha(IAtorAtual atorAtual, IRepositorioVaquinhas vaquinhas, IRepositorioParticipacoes participacoes)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A vaquinha não existe ou não é do ator.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<ParticipantesDaVaquinha> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var organizadorId = atorAtual.ExigirPessoaId();
        await VaquinhaDoOrganizador.ExigirAsync(vaquinhas, vaquinhaId, organizadorId, cancellationToken);

        IReadOnlyList<ParticipanteResumo> lista;
        try
        {
            lista = await participacoes.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar os participantes.", excecao);
        }

        return new ParticipantesDaVaquinha(lista, lista.Sum(p => p.Cota));
    }
}

/// <summary>Caso de uso: a pessoa lista as vaquinhas das quais participa, vendo só a própria cota (DEC-018).</summary>
public sealed class ListarMinhasParticipacoes(IAtorAtual atorAtual, IRepositorioParticipacoes participacoes)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<IReadOnlyList<MinhaParticipacaoResumo>> ExecutarAsync(CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();
        try
        {
            return await participacoes.ListarPorPessoaAsync(pessoaId, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar as participações.", excecao);
        }
    }
}

/// <summary>
/// O que um participante vê da vaquinha (DEC-018): a própria cota, o total combinado do grupo e só os <b>nomes</b> de
/// quem participa. Nunca traz cotas, e-mails ou pagamentos de terceiros.
/// </summary>
public sealed record VisaoDoParticipante(
    Guid VaquinhaId,
    string NomeDaVaquinha,
    decimal MinhaCota,
    DateTimeOffset AtivadaEm,
    decimal TotalCombinado,
    IReadOnlyList<string> NomesDosParticipantes,
    decimal MeuPago = 0m);

/// <summary>Caso de uso: o participante consulta a vaquinha da qual participa, com a visão restrita da DEC-018.</summary>
public sealed class ConsultarParticipacao(IAtorAtual atorAtual, IRepositorioParticipacoes participacoes)
{
    /// <exception cref="AtorNaoIdentificadoException">Não há ator identificado.</exception>
    /// <exception cref="VaquinhaNaoEncontradaException">A pessoa não participa dessa vaquinha (ou ela não existe).</exception>
    /// <exception cref="FalhaNoRepositorioException">A consulta não foi concluída.</exception>
    public async Task<VisaoDoParticipante> ExecutarAsync(Guid vaquinhaId, CancellationToken cancellationToken)
    {
        var pessoaId = atorAtual.ExigirPessoaId();

        IReadOnlyList<MinhaParticipacaoResumo> minhas;
        IReadOnlyList<ParticipanteResumo> todos;
        try
        {
            minhas = await participacoes.ListarPorPessoaAsync(pessoaId, cancellationToken);
            var minha = minhas.FirstOrDefault(p => p.VaquinhaId == vaquinhaId);
            if (minha is null)
            {
                throw new VaquinhaNaoEncontradaException();
            }

            todos = await participacoes.ListarPorVaquinhaAsync(vaquinhaId, cancellationToken);
            return new VisaoDoParticipante(
                minha.VaquinhaId,
                minha.NomeDaVaquinha,
                minha.Cota,
                minha.AtivadaEm,
                todos.Sum(p => p.Cota),
                [.. todos.Select(p => p.Nome)],
                minha.Pago);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException and not VaquinhaNaoEncontradaException)
        {
            throw new FalhaNoRepositorioException("Não foi possível consultar a participação.", excecao);
        }
    }
}
