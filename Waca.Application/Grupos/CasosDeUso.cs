using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Perfis;
using Waca.Application.Rats;
using Waca.Application.Vaquinhas;
using Waca.Application.Waquinhas;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;

namespace Waca.Application.Grupos;

/// <summary>Persistência da lista única, das saídas, das pendências e das páginas de histórico.</summary>
public interface IRepositorioGrupos
{
    Task<Pagina<GrupoNaLista>> ListarAsync(Guid pessoaId, string? busca, OrdemDeGrupos ordem, Paginacao paginacao, CancellationToken ct, string? tipo = null);

    /// <summary>Nome do grupo e id de quem o criou; nulo se não existe.</summary>
    Task<(string Nome, Guid CriadorId)?> ObterAsync(string tipo, Guid grupoId, CancellationToken ct);

    /// <summary>Administradores nomeados que continuam no grupo (o criador não entra: administra sempre).</summary>
    Task<IReadOnlyList<Guid>> ListarAdministradoresAsync(string tipo, Guid grupoId, CancellationToken ct);

    /// <summary>Em uma transação: os nomeados passam a ser exatamente estes, com o registro de auditoria.</summary>
    Task DefinirAdministradoresAsync(string tipo, Guid grupoId, IReadOnlyCollection<Guid> pessoas, Guid autorId, EdicaoRegistrada registro, CancellationToken ct);

    /// <summary>Em uma transação: marca a saída, registra quem fez e quando e abre a pendência se houver dívida.</summary>
    /// <exception cref="GrupoRecusadoException">Não é membro ativo ou, no Rats, ainda tem a receber.</exception>
    Task SairAsync(string tipo, Guid grupoId, Saida saida, Guid pessoaId, Guid autorId, CancellationToken ct);

    Task<IReadOnlyList<Pendencia>> ListarPendenciasAsync(Guid grupoId, CancellationToken ct);

    Task<IReadOnlyList<Saida>> ListarSaidasAsync(Guid grupoId, CancellationToken ct);

    /// <summary>Em uma transação: gera o ajuste auditável e encerra a pendência.</summary>
    Task DecidirAsync(string tipo, Guid grupoId, Guid pendenciaId, string decisao, string? observacao, Guid autorId, string autorNome,
        IReadOnlyDictionary<Guid, string> nomes, DateTimeOffset agora, CancellationToken ct);

    Task<Pagina<EventoDoHistorico>> HistoricoDaWaquinhaAsync(Guid vaquinhaId, Guid? somentePessoa, Paginacao paginacao, CancellationToken ct);

    Task<PaginaDeOperacoes> OperacoesDoRatsAsync(Guid ratsId, FiltroDeOperacoes filtro, Paginacao paginacao, CancellationToken ct);

    /// <summary>Grupos não excluídos em que as duas pessoas têm vínculo ativo. <c>SouCriador</c> refere-se à primeira.</summary>
    Task<IReadOnlyList<GrupoEmComum>> EmComumAsync(Guid eu, Guid outra, CancellationToken ct);
}

/// <summary>Filtros do histórico do Rats, aplicados no banco antes de paginar.</summary>
public sealed record FiltroDeOperacoes(string? Busca, Guid? Pessoa, DateOnly? De, DateOnly? Ate);

public sealed record PaginaDeOperacoes(Pagina<Operacao> Operacoes, IReadOnlyList<Lancamento> Lancamentos, IReadOnlySet<Guid> Estornadas);

public sealed record LinkGravado(Guid Id, string Tipo, Guid GrupoId, decimal? Cota, Guid CriadoPor, DateTimeOffset ExpiraEm);

public interface IRepositorioDeLinks
{
    Task<LinkDeConvite?> ObterVigenteAsync(string tipo, Guid grupoId, Guid criadoPor, DateTimeOffset agora, CancellationToken ct);

    Task<LinkDeConvite> CriarAsync(string tipo, Guid grupoId, decimal? cota, Guid criadoPor, DateTimeOffset agora, DateTimeOffset expiraEm, CancellationToken ct);

    /// <summary><paramref name="criadoPor"/> nulo cancela todos os links do grupo.</summary>
    Task RevogarAsync(string tipo, Guid grupoId, Guid? criadoPor, DateTimeOffset agora, CancellationToken ct);

    /// <summary>Nulo se o token não existe, foi cancelado ou expirou.</summary>
    Task<LinkGravado?> PorTokenAsync(string token, DateTimeOffset agora, CancellationToken ct);

    Task ContarUsoAsync(Guid linkId, CancellationToken ct);
}

public sealed record Participante(Guid Eu, Guid Criador, IReadOnlyList<Guid> Membros, IReadOnlyDictionary<Guid, string?> NomesNoConvite, IReadOnlyList<Guid> Administradores)
{
    public bool EhAdministrador(Guid pessoaId) => pessoaId == Criador || Administradores.Contains(pessoaId);

    public bool Administra => EhAdministrador(Eu);
}

public sealed class GruposCasosDeUso(
    IAtorAtual atorAtual,
    IRepositorioGrupos grupos,
    IRepositorioWaquinhas waquinhas,
    IRepositorioRats rats,
    IRepositorioPerfis perfis,
    ILocalizadorDeContas contas,
    TimeProvider relogio)
{
    public Task<Pagina<GrupoNaLista>> ListarAsync(string? busca, OrdemDeGrupos ordem, Paginacao paginacao, CancellationToken ct, string? tipo = null) =>
        grupos.ListarAsync(atorAtual.ExigirPessoaId(), busca, ordem, paginacao, ct, tipo);

    /// <summary>
    /// Membros, pendências e saídas. Na Waquinha, pendências e saídas são só do criador (DEC-018: cada participante vê
    /// apenas os próprios valores); no Rats, de todos os membros.
    /// </summary>
    public async Task<SituacaoDoGrupo> SituacaoAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(tipo, grupoId, ct);
        var membros = new List<MembroAtivo>();
        foreach (var id in p.Membros)
        {
            membros.Add(new MembroAtivo(id, await NomeAsync(id, p.NomesNoConvite.GetValueOrDefault(id), ct), id == p.Criador, id == p.Eu, p.EhAdministrador(id)));
        }

        var veTudo = tipo == TipoDeGrupo.Rats || p.Administra;
        return new SituacaoDoGrupo(
            p.Administra,
            membros,
            veTudo ? await grupos.ListarPendenciasAsync(grupoId, ct) : [],
            veTudo ? await grupos.ListarSaidasAsync(grupoId, ct) : []);
    }

    /// <summary>A própria pessoa sai, ou um administrador remove outra. O criador não sai do próprio grupo.</summary>
    public async Task RemoverAsync(string tipo, Guid grupoId, Guid pessoaId, string? observacao, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(tipo, grupoId, ct);
        if (pessoaId != p.Eu && !p.Administra)
        {
            throw new SemPermissaoException();
        }

        if (pessoaId == p.Criador)
        {
            throw new GrupoRecusadoException("criador_nao_sai");
        }

        if (!p.Membros.Contains(pessoaId))
        {
            throw new GrupoRecusadoException("nao_e_membro");
        }

        var saida = new Saida(
            Guid.CreateVersion7(),
            await NomeAsync(pessoaId, p.NomesNoConvite.GetValueOrDefault(pessoaId), ct),
            await NomeAsync(p.Eu, p.NomesNoConvite.GetValueOrDefault(p.Eu), ct),
            pessoaId == p.Eu,
            Observacao(observacao),
            relogio.GetUtcNow());
        await grupos.SairAsync(tipo, grupoId, saida, pessoaId, p.Eu, ct);
    }

    /// <summary>
    /// Só quem administra altera a lista. O criador permanece administrador sempre, então o grupo nunca fica sem um.
    /// </summary>
    public async Task DefinirAdministradoresAsync(string tipo, Guid grupoId, IReadOnlyList<Guid> pessoas, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(tipo, grupoId, ct);
        if (!p.Administra)
        {
            throw new SemPermissaoException();
        }

        var nomeados = pessoas.Where(id => id != p.Criador).Distinct().ToList();
        if (nomeados.Any(id => !p.Membros.Contains(id)))
        {
            throw new GrupoRecusadoException("nao_e_membro");
        }

        if (nomeados.ToHashSet().SetEquals(p.Administradores))
        {
            return;
        }

        var nomes = new List<string>();
        foreach (var id in nomeados)
        {
            nomes.Add(await NomeAsync(id, p.NomesNoConvite.GetValueOrDefault(id), ct));
        }

        var detalhe = nomes.Count == 0 ? "Administradores: somente o criador" : $"Administradores além do criador: {string.Join(", ", nomes)}";
        var registro = new EdicaoRegistrada(Guid.CreateVersion7(), await NomeAsync(p.Eu, p.NomesNoConvite.GetValueOrDefault(p.Eu), ct), relogio.GetUtcNow(),
            detalhe.Length > 500 ? detalhe[..500] : detalhe);
        await grupos.DefinirAdministradoresAsync(tipo, grupoId, nomeados, p.Eu, registro, ct);
    }

    /// <summary>Só administradores decidem.</summary>
    public async Task DecidirAsync(string tipo, Guid grupoId, Guid pendenciaId, string? decisao, string? observacao, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(tipo, grupoId, ct);
        if (!p.Administra)
        {
            throw new SemPermissaoException();
        }

        if (decisao is not (Decisao.Ignorada or Decisao.Redistribuida))
        {
            throw new EntradaInvalidaException("Decisao", "Escolha uma decisão.", new FormatException());
        }

        var nomes = new Dictionary<Guid, string>();
        foreach (var id in p.Membros)
        {
            nomes[id] = await NomeAsync(id, p.NomesNoConvite.GetValueOrDefault(id), ct);
        }

        var meuNome = nomes.GetValueOrDefault(p.Eu) ?? await NomeAsync(p.Eu, null, ct);
        await grupos.DecidirAsync(tipo, grupoId, pendenciaId, decisao, Observacao(observacao), p.Eu, meuNome, nomes, relogio.GetUtcNow(), ct);
    }

    /// <summary>A visão completa é só do criador; a pessoal, só do participante.</summary>
    public async Task<Pagina<EventoDoHistorico>> HistoricoAsync(Guid vaquinhaId, bool comoOrganizador, Paginacao paginacao, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(TipoDeGrupo.Waquinha, vaquinhaId, ct);
        return (comoOrganizador ? p.Administra : p.Eu != p.Criador)
            ? await grupos.HistoricoDaWaquinhaAsync(vaquinhaId, comoOrganizador ? null : p.Eu, paginacao, ct)
            : throw new VaquinhaNaoEncontradaException();
    }

    public async Task<PaginaDeOperacoes> OperacoesAsync(Guid ratsId, FiltroDeOperacoes filtro, Paginacao paginacao, CancellationToken ct)
    {
        await ExigirMembroAsync(TipoDeGrupo.Rats, ratsId, ct);
        return await grupos.OperacoesDoRatsAsync(ratsId, filtro, paginacao, ct);
    }

    /// <summary>Só entre membros do mesmo grupo; fora disso, o mesmo erro de grupo inexistente.</summary>
    public async Task<PerfilDoMembro> PerfilDoMembroAsync(string tipo, Guid grupoId, Guid pessoaId, CancellationToken ct)
    {
        var p = await ExigirMembroAsync(tipo, grupoId, ct);
        if (!p.Membros.Contains(pessoaId))
        {
            throw new VaquinhaNaoEncontradaException();
        }

        var souEu = pessoaId == p.Eu;
        var dados = await perfis.ObterAsync(pessoaId, ct);
        return new PerfilDoMembro(
            pessoaId,
            await NomeAsync(pessoaId, p.NomesNoConvite.GetValueOrDefault(pessoaId), ct),
            pessoaId == p.Criador,
            souEu,
            dados.TipoDaFoto is not null,
            souEu || dados.MostrarTelefone ? dados.Telefone : null,
            await perfis.ListarChavesAsync(pessoaId, ct),
            souEu ? [] : await grupos.EmComumAsync(p.Eu, pessoaId, ct),
            dados.Nome);
    }

    /// <summary>Quem não é membro ativo recebe o mesmo erro de grupo inexistente.</summary>
    public async Task<Participante> ExigirMembroAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var grupo = await grupos.ObterAsync(tipo, grupoId, ct);
        IReadOnlyList<Guid> ids = [];
        var nomes = new Dictionary<Guid, string?>();
        if (grupo is not null && tipo == TipoDeGrupo.Rats)
        {
            ids = await rats.ListarMembrosAsync(grupoId, ct);
        }
        else if (grupo is not null)
        {
            var membros = await waquinhas.ListarMembrosAsync(grupoId, ct);
            ids = [.. membros.Select(m => m.PessoaId)];
            foreach (var m in membros)
            {
                nomes[m.PessoaId] = m.NomeNoConvite;
            }
        }

        if (grupo is { } g && ids.Contains(eu))
        {
            return new Participante(eu, g.CriadorId, ids, nomes, await grupos.ListarAdministradoresAsync(tipo, grupoId, ct));
        }

        throw tipo == TipoDeGrupo.Rats ? new RatsNaoEncontradoException() : new VaquinhaNaoEncontradaException();
    }

    private async Task<string> NomeAsync(Guid pessoaId, string? noConvite, CancellationToken ct)
    {
        var nome = (await perfis.ObterAsync(pessoaId, ct)).NomeExibido ?? noConvite ?? (await contas.EmailAsync(pessoaId, ct))?.Split('@')[0] ?? "Membro";
        return nome.Length > 80 ? nome[..80] : nome;
    }

    private static string? Observacao(string? texto)
    {
        var limpo = texto?.Trim();
        return limpo is { Length: > 500 }
            ? throw new EntradaInvalidaException("Observacao", "Observação longa demais.", new FormatException())
            : string.IsNullOrEmpty(limpo) ? null : limpo;
    }
}

/// <summary>
/// Link de grupo: vale 7 dias, serve para várias pessoas que <b>já têm conta</b> e pode ser cancelado. Aceitar usa o
/// mesmo caminho do convite individual, então as regras de participação continuam as mesmas. Na Waquinha só o criador
/// gera (definindo a cota); no Rats, qualquer membro, como já era no convite.
/// </summary>
public sealed record ConviteDeRatsAcompanhado(Guid Id, string Nome, string Estado, DateTimeOffset CriadoEm);

/// <summary>
/// Situação dos convites individuais de um Rateio. Quem administra vê todos; os demais veem só os que enviaram.
/// </summary>
public sealed class AcompanharConvitesDeRats(
    GruposCasosDeUso grupos,
    IRepositorioRats rats,
    IRepositorioPerfis perfis,
    ILocalizadorDeContas contas)
{
    private const int Maximo = 50;

    public async Task<IReadOnlyList<ConviteDeRatsAcompanhado>> ExecutarAsync(Guid ratsId, CancellationToken ct)
    {
        var p = await grupos.ExigirMembroAsync(TipoDeGrupo.Rats, ratsId, ct);
        var itens = new List<ConviteDeRatsAcompanhado>();
        foreach (var c in await rats.ConvitesDoRatsAsync(ratsId, p.Administra ? null : p.Eu, Maximo, ct))
        {
            var nome = (await perfis.ObterAsync(c.PessoaId, ct)).NomeExibido ?? (await contas.EmailAsync(c.PessoaId, ct))?.Split('@')[0] ?? "Pessoa convidada";
            var estado = c.Aceito switch { true => "aceito", false => "recusado", null => "pendente" };
            itens.Add(new ConviteDeRatsAcompanhado(c.Id, nome, estado, c.CriadoEm));
        }

        return itens;
    }
}

public sealed class LinksDeConviteCasosDeUso(
    IAtorAtual atorAtual,
    GruposCasosDeUso grupos,
    IRepositorioGrupos repositorio,
    IRepositorioDeLinks links,
    IRepositorioConvites convites,
    IRepositorioRats rats,
    IRepositorioWaquinhas waquinhas,
    ILocalizadorDeContas contas,
    IRepositorioPerfis perfis,
    IGeradorDeIdentificadores gerador,
    OpcoesDeConvites opcoes,
    TimeProvider relogio)
{
    public static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    public async Task<LinkDeConvite?> ObterAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var eu = await ExigirPodeConvidarAsync(tipo, grupoId, ct);
        return await links.ObterVigenteAsync(tipo, grupoId, eu, relogio.GetUtcNow(), ct);
    }

    /// <summary>Gera um novo link, cancelando o anterior da mesma pessoa.</summary>
    public async Task<LinkDeConvite> GerarAsync(string tipo, Guid grupoId, string? cota, CancellationToken ct)
    {
        var eu = await ExigirPodeConvidarAsync(tipo, grupoId, ct);
        decimal? valor = null;
        if (tipo == TipoDeGrupo.Waquinha)
        {
            valor = decimal.TryParse(cota, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v > 0 && v <= opcoes.CotaMaxima && decimal.Round(v, 2) == v
                ? v
                : throw new EntradaInvalidaException("Cota", "Informe a cota de quem entrar pelo link.", new FormatException());
        }

        var agora = relogio.GetUtcNow();
        await links.RevogarAsync(tipo, grupoId, eu, agora, ct);
        return await links.CriarAsync(tipo, grupoId, valor, eu, agora, agora + Validade, ct);
    }

    /// <summary>O criador cancela todos os links; os demais, só os que geraram.</summary>
    public async Task RevogarAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var p = await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        await links.RevogarAsync(tipo, grupoId, p.Administra ? null : p.Eu, relogio.GetUtcNow(), ct);
    }

    /// <summary>Confere se o e-mail é de uma conta antes de a pessoa enviar o link por e-mail.</summary>
    public async Task ExigirContaAsync(string tipo, Guid grupoId, string? email, CancellationToken ct)
    {
        await ExigirPodeConvidarAsync(tipo, grupoId, ct);
        var normalizado = Convite.NormalizarEmail(email) ?? throw new EntradaInvalidaException("Email", "E-mail inválido.", new FormatException());
        if (await contas.IdDaContaAtivaAsync(normalizado, ct) is null)
        {
            throw new UsuarioNaoCadastradoException();
        }
    }

    public async Task<ConvitePorLink> VerAsync(string token, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var link = await ExigirLinkAsync(token, ct);
        var grupo = await repositorio.ObterAsync(link.Tipo, link.GrupoId, ct) ?? throw new GrupoRecusadoException("link_invalido");
        // O link só vale enquanto quem o criou ainda puder convidar.
        var criadorPodeConvidar = link.Tipo == TipoDeGrupo.Rats
            ? (await rats.ListarMembrosAsync(link.GrupoId, ct)).Contains(link.CriadoPor)
            : grupo.CriadorId == link.CriadoPor || (await repositorio.ListarAdministradoresAsync(link.Tipo, link.GrupoId, ct)).Contains(link.CriadoPor);
        if (!criadorPodeConvidar)
        {
            throw new GrupoRecusadoException("link_invalido");
        }

        var jaParticipo = await JaParticipaAsync(link.Tipo, link.GrupoId, eu, ct);
        var administro = jaParticipo
            && (grupo.CriadorId == eu || (await repositorio.ListarAdministradoresAsync(link.Tipo, link.GrupoId, ct)).Contains(eu));
        return new ConvitePorLink(link.Tipo, link.GrupoId, grupo.Nome, link.Cota, link.ExpiraEm, jaParticipo, administro);
    }

    public async Task<ConvitePorLink> AceitarAsync(string token, CancellationToken ct)
    {
        var visto = await VerAsync(token, ct);
        if (visto.JaParticipo)
        {
            throw new GrupoRecusadoException("ja_participa");
        }

        var eu = atorAtual.ExigirPessoaId();
        var email = atorAtual.ExigirEmail();
        var link = await ExigirLinkAsync(token, ct);
        var agora = relogio.GetUtcNow();

        if (link.Tipo == TipoDeGrupo.Rats)
        {
            await rats.ConvidarAsync(new ConviteDeRats(gerador.NovoId(), link.GrupoId, visto.NomeDoGrupo, eu, link.CriadoPor, agora), ct);
            var pendente = (await rats.ConvitesDaPessoaAsync(eu, ct)).FirstOrDefault(c => c.RatsId == link.GrupoId)
                ?? throw new GrupoRecusadoException("ja_participa");
            if (!await rats.ResponderAsync(pendente.Id, eu, true, agora, ct))
            {
                throw new GrupoRecusadoException("link_invalido");
            }
        }
        else
        {
            if (await repositorio.ObterAsync(link.Tipo, link.GrupoId, ct) is { } g && g.CriadorId == eu)
            {
                throw new GrupoRecusadoException("ja_participa");
            }

            // Havendo convite individual pendente para o e-mail, vale o que o criador definiu nele.
            var existente = (await convites.ListarRecebidosAsync(email, ct))
                .FirstOrDefault(d => d.Convite.VaquinhaId == link.GrupoId && d.Convite.EstadoEm(agora) == EstadoDoConvite.Pendente)?.Convite;
            if (existente is null)
            {
                var nome = Nomes.Capitalizar((await perfis.ObterAsync(eu, ct)).NomeExibido ?? ContaSemEmail.Apelido(email));
                existente = Convite.Emitir(gerador.NovoId(), link.GrupoId, nome.Length > 80 ? nome[..80] : nome, email,
                    ValorMonetario.Criar(link.Cota!.Value), agora, Validade);
                if (await convites.AdicionarSeNaoHouverPendenteAsync(existente, agora, ct) != ResultadoDaEmissao.Criado)
                {
                    throw new GrupoRecusadoException("ja_participa");
                }
            }

            if (await convites.AceitarAsync(existente.Id, email, eu, agora, ct) != ResultadoDoAceite.Aceito)
            {
                throw new GrupoRecusadoException("ja_participa");
            }
        }

        await links.ContarUsoAsync(link.Id, ct);
        return visto with { JaParticipo = true };
    }

    private async Task<LinkGravado> ExigirLinkAsync(string token, CancellationToken ct) =>
        token is { Length: > 0 and <= 100 } && await links.PorTokenAsync(token, relogio.GetUtcNow(), ct) is { } link
            ? link
            : throw new GrupoRecusadoException("link_invalido");

    private async Task<bool> JaParticipaAsync(string tipo, Guid grupoId, Guid pessoaId, CancellationToken ct) =>
        tipo == TipoDeGrupo.Rats
            ? (await rats.ListarMembrosAsync(grupoId, ct)).Contains(pessoaId)
            : (await waquinhas.ListarMembrosAsync(grupoId, ct)).Any(m => m.PessoaId == pessoaId);

    private async Task<Guid> ExigirPodeConvidarAsync(string tipo, Guid grupoId, CancellationToken ct)
    {
        var p = await grupos.ExigirMembroAsync(tipo, grupoId, ct);
        return tipo == TipoDeGrupo.Rats || p.Administra ? p.Eu : throw new SemPermissaoException();
    }
}
