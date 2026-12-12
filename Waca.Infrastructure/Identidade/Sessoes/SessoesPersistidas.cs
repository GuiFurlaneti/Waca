using Microsoft.EntityFrameworkCore;

namespace Waca.Infrastructure.Identidade.Sessoes;

/// <summary>Sessão recém-registrada (ainda sujeita ao commit da transação do chamador).</summary>
public sealed record SessaoCriada(Guid Id, Guid PessoaId, DateTimeOffset ExpiraAbsolutaEm);

/// <summary>
/// Estado lido para validar uma requisição autenticada. Contém dados da conta; <see cref="ToString"/> não os expõe.
/// </summary>
public sealed class EstadoDaSessao(
    Guid sessaoId,
    Guid pessoaId,
    string? email,
    bool emailConfirmado,
    EstadoConta estadoConta,
    string? securityStamp,
    DateTimeOffset expiraAbsolutaEm,
    DateTimeOffset? revogadaEm,
    bool trocarSenha = false)
{
    public bool TrocarSenha { get; } = trocarSenha;

    public DateTimeOffset CriadaEm { get; init; }

    public int Geracao { get; init; }

    public int GeracaoConfirmada { get; init; }

    public DateTimeOffset? RodadaEm { get; init; }

    public DateTimeOffset? ConfirmadaEm { get; init; }

    public Guid SessaoId { get; } = sessaoId;

    public Guid PessoaId { get; } = pessoaId;

    public string? Email { get; } = email;

    public bool EmailConfirmado { get; } = emailConfirmado;

    public EstadoConta EstadoConta { get; } = estadoConta;

    public string? SecurityStamp { get; } = securityStamp;

    public DateTimeOffset ExpiraAbsolutaEm { get; } = expiraAbsolutaEm;

    public DateTimeOffset? RevogadaEm { get; } = revogadaEm;

    /// <summary>Sessão utilizável no instante informado: não revogada, dentro do teto e com conta ativa e confirmada.</summary>
    public bool PermiteAcessoEm(DateTimeOffset agora) =>
        RevogadaEm is null
        && agora < ExpiraAbsolutaEm
        && EstadoConta == EstadoConta.Ativa
        && EmailConfirmado;

    /// <summary>Não expõe e-mail nem security stamp.</summary>
    public override string ToString() => $"EstadoDaSessao(sessão {SessaoId})";
}

/// <summary>
/// Registro e consulta de sessões em <c>identidade.sessoes</c>, sempre no contexto (e na transação) do chamador.
/// </summary>
/// <remarks>
/// Não há acesso síncrono ao banco. A criação participa da transação de confirmação do código, junto com o consumo
/// do desafio e a criação da conta; nada é confirmado aqui.
/// </remarks>
public sealed class SessoesPersistidas
{
    private readonly OpcoesDeSessao _opcoes;

    /// <exception cref="InvalidOperationException">Opções inválidas.</exception>
    public SessoesPersistidas(OpcoesDeSessao opcoes)
    {
        _opcoes = opcoes ?? throw new ArgumentNullException(nameof(opcoes));
        _opcoes.Validar();
    }

    /// <summary>Grava uma nova sessão no contexto informado, na transação que estiver aberta nele.</summary>
    public async Task<SessaoCriada> CriarAsync(
        WacaIdentidadeDbContext contexto,
        Guid pessoaId,
        DateTimeOffset agora,
        CancellationToken cancellationToken,
        PoliticaDeSessao politica = PoliticaDeSessao.Padrao)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (pessoaId == Guid.Empty)
        {
            throw new ArgumentException("A sessão precisa de uma pessoa.", nameof(pessoaId));
        }

        var sessao = new SessaoRegistro
        {
            Id = Guid.CreateVersion7(agora),
            PessoaId = pessoaId,
            CriadaEm = agora,
            ExpiraAbsolutaEm = agora + _opcoes.Duracao(politica).Teto,
        };

        contexto.Sessoes.Add(sessao);
        await contexto.SaveChangesAsync(cancellationToken);
        return new SessaoCriada(sessao.Id, sessao.PessoaId, sessao.ExpiraAbsolutaEm);
    }

    /// <summary>Lê, em uma única consulta, a sessão e a conta a que ela pertence; nulo se não corresponderem.</summary>
    public Task<EstadoDaSessao?> ObterAsync(WacaIdentidadeDbContext contexto, Guid sessaoId, Guid pessoaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        return (from sessao in contexto.Sessoes.AsNoTracking()
                join conta in contexto.Users.AsNoTracking() on sessao.PessoaId equals conta.Id
                where sessao.Id == sessaoId && sessao.PessoaId == pessoaId
                select new EstadoDaSessao(
                    sessao.Id,
                    conta.Id,
                    conta.EmailConfirmed ? conta.Email : null,
                    // Conta com e-mail real só entra depois de confirmá-lo; a de CPF e senha (sem e-mail) entra pela senha.
                    conta.EmailConfirmed || (conta.PasswordHash != null && (conta.Email == null || conta.Email.EndsWith(UsuarioWaca.DominioSemEmail))),
                    conta.Estado,
                    conta.SecurityStamp,
                    sessao.ExpiraAbsolutaEm,
                    sessao.RevogadaEm,
                    conta.TrocarSenha)
                {
                    CriadaEm = sessao.CriadaEm,
                    Geracao = sessao.Geracao,
                    GeracaoConfirmada = sessao.GeracaoConfirmada,
                    RodadaEm = sessao.RodadaEm,
                    ConfirmadaEm = sessao.ConfirmadaEm,
                })
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Confere a geração do cookie e a substitui de tempos em tempos. Devolve a geração que o navegador deve passar a
    /// guardar, ou nulo quando um cookie já substituído reaparece: sinal de cópia, e a sessão é revogada.
    /// </summary>
    /// <remarks>
    /// O cookie anterior continua valendo enquanto o novo nunca tiver voltado (a resposta pode ter se perdido) e, depois
    /// disso, apenas pela tolerância, para as requisições simultâneas.
    /// </remarks>
    public async Task<int?> ConferirGeracaoAsync(
        WacaIdentidadeDbContext contexto,
        EstadoDaSessao estado,
        int geracaoDoCookie,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(estado);

        var atual = estado.Geracao;
        var daSessao = contexto.Sessoes.Where(s => s.Id == estado.SessaoId && s.Geracao == atual);
        if (geracaoDoCookie == atual)
        {
            if (estado.GeracaoConfirmada < atual)
            {
                await daSessao.Where(s => s.GeracaoConfirmada < atual).ExecuteUpdateAsync(
                    s => s.SetProperty(x => x.GeracaoConfirmada, atual).SetProperty(x => x.ConfirmadaEm, (DateTimeOffset?)agora),
                    cancellationToken);
                return atual;
            }

            if (agora - (estado.RodadaEm ?? estado.CriadaEm) < _opcoes.IntervaloDeRotacao)
            {
                return atual;
            }

            // Se outra requisição substituiu primeiro, a geração em vigor é a mesma que esta gravaria.
            await daSessao.Where(s => s.GeracaoConfirmada == atual).ExecuteUpdateAsync(
                s => s.SetProperty(x => x.Geracao, atual + 1).SetProperty(x => x.RodadaEm, (DateTimeOffset?)agora),
                cancellationToken);
            return atual + 1;
        }

        if (geracaoDoCookie == atual - 1
            && (estado.GeracaoConfirmada < atual || agora - estado.ConfirmadaEm <= _opcoes.ToleranciaDaRotacao))
        {
            return atual;
        }

        await RevogarDaPessoaAsync(contexto, estado.SessaoId, estado.PessoaId, agora, cancellationToken);
        return null;
    }

    /// <summary>Revoga a sessão, se ainda não estiver revogada. Devolve se alguma linha foi alterada.</summary>
    public async Task<bool> RevogarAsync(WacaIdentidadeDbContext contexto, Guid sessaoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var afetadas = await contexto.Sessoes
            .Where(s => s.Id == sessaoId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, agora), cancellationToken);
        return afetadas == 1;
    }

    /// <summary>
    /// Revoga uma sessão somente se ela pertencer à pessoa informada e ainda estiver aberta, em um único
    /// <c>UPDATE ... WHERE id = sid AND pessoa_id = pessoa AND revogada_em IS NULL</c>. Uma sessão revogada nunca é
    /// reaberta. Devolve se a linha foi alterada por esta chamada.
    /// </summary>
    /// <remarks>
    /// Sem transação aberta no contexto, o comando é confirmado ao retornar. A data gravada nunca é anterior à criação
    /// da sessão (relógios de instâncias diferentes podem divergir; ver <c>ck_sessoes_revogacao</c>).
    /// </remarks>
    public async Task<bool> RevogarDaPessoaAsync(
        WacaIdentidadeDbContext contexto,
        Guid sessaoId,
        Guid pessoaId,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var afetadas = await contexto.Sessoes
            .Where(s => s.Id == sessaoId && s.PessoaId == pessoaId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, x => (DateTimeOffset?)(x.CriadaEm > agora ? x.CriadaEm : agora)), cancellationToken);
        return afetadas == 1;
    }

    /// <summary>
    /// Bloqueia a linha da conta (<c>SELECT ... FOR NO KEY UPDATE</c>) e a devolve, rastreada pelo contexto, com os
    /// valores confirmados mais recentes. Nulo se a conta não existir. Exige transação aberta pelo chamador.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serializa as revogações globais da mesma conta. <c>FOR NO KEY UPDATE</c> não conflita com o
    /// <c>FOR KEY SHARE</c> da chave estrangeira de <c>sessoes</c>: um login que só insere sua sessão não é bloqueado.
    /// </para>
    /// <para>
    /// Ordem de bloqueios da revogação global: (1) linha da conta; (2) linhas de sessão da pessoa (UPDATE); (3) a
    /// mesma linha da conta (UPDATE do security stamp). O logout individual só bloqueia a própria linha de sessão e
    /// nunca pede a da conta; a confirmação de código bloqueia o desafio e, quando atualiza a conta, a linha da conta
    /// antes de inserir a sessão. Nenhuma dessas ordens forma ciclo.
    /// </para>
    /// <para>
    /// A instância devolvida é a que o <c>UserManager</c> deve atualizar (as validações do Identity voltam a buscá-la
    /// no mesmo contexto). Se o contexto já rastreasse outra instância da conta, lida antes do bloqueio, o EF Core a
    /// devolveria sem os valores atuais; por isso essa situação é recusada.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">Sem transação aberta, ou a conta já rastreada no contexto.</exception>
    public async Task<UsuarioWaca?> BloquearContaAsync(WacaIdentidadeDbContext contexto, Guid pessoaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ExigirTransacao(contexto);
        if (contexto.ChangeTracker.Entries<UsuarioWaca>().Any(e => e.Entity.Id == pessoaId))
        {
            throw new InvalidOperationException("A conta já está rastreada no contexto: os valores lidos sob o bloqueio não seriam usados.");
        }

        var contas = await contexto.Users
            .FromSql($"SELECT * FROM identidade.\"AspNetUsers\" WHERE \"Id\" = {pessoaId} FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);
        return contas.SingleOrDefault();
    }

    /// <summary>
    /// Revoga, em um único <c>UPDATE</c>, todas as sessões ainda abertas da pessoa, na transação do chamador.
    /// Devolve quantas foram revogadas. Sessões de outras pessoas não são tocadas.
    /// </summary>
    /// <exception cref="InvalidOperationException">Sem transação aberta.</exception>
    public async Task<int> RevogarTodasAsync(WacaIdentidadeDbContext contexto, Guid pessoaId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ExigirTransacao(contexto);

        return await contexto.Sessoes
            .Where(s => s.PessoaId == pessoaId && s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, x => (DateTimeOffset?)(x.CriadaEm > agora ? x.CriadaEm : agora)), cancellationToken);
    }

    private static void ExigirTransacao(WacaIdentidadeDbContext contexto)
    {
        if (contexto.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A revogação global exige uma transação aberta pelo chamador.");
        }
    }
}
