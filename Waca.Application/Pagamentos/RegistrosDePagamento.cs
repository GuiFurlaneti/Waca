using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Grupos;
using Waca.Application.Vaquinhas;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Vaquinhas;

namespace Waca.Application.Pagamentos;

/// <summary>O que a pessoa informa. Quem registrou e quando são sempre preenchidos pelo servidor.</summary>
public sealed record DadosDoRegistro(Guid? ParticipacaoId, string? Valor, string? Titulo, DateOnly? Data, string? Categoria);

/// <summary>
/// Um pagamento lançado em uma Waquinha. <see cref="Data"/> é o dia da despesa; <see cref="RegistradoEm"/> é quando
/// foi lançado. Excluir não apaga: o registro continua com quem e quando excluiu.
/// </summary>
public sealed record RegistroDePagamento(
    Guid Id,
    Guid ParticipacaoId,
    Guid ParticipanteId,
    string Participante,
    decimal Valor,
    string Titulo,
    DateOnly Data,
    string Categoria,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEm,
    DateTimeOffset? ExcluidoEm,
    Guid? ExcluidoPor,
    Guid? SubstituiId,
    bool EfetivadoPelaRegra);

public sealed record NovoRegistro(
    Guid Id,
    Guid ParticipacaoId,
    ValorMonetario Valor,
    string Titulo,
    DateOnly Data,
    string? Categoria,
    Guid Autor,
    DateTimeOffset Agora,
    Guid? SubstituiId,
    string? Chave);

/// <summary>Porta dos lançamentos. Recusados do fluxo antigo de aprovação não são lançamentos e não aparecem aqui.</summary>
public interface IRepositorioDeRegistros
{
    /// <summary>Todos os lançamentos da Waquinha, inclusive excluídos, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<RegistroDePagamento>> ListarRegistrosAsync(Guid vaquinhaId, CancellationToken cancellationToken);

    /// <summary>Uma página, filtrada no banco. <paramref name="participanteId"/> restringe aos de uma pessoa.</summary>
    Task<Pagina<RegistroDePagamento>> PaginarRegistrosAsync(Guid vaquinhaId, Guid? participanteId, string? busca, string? categoria, Paginacao paginacao, CancellationToken cancellationToken);

    /// <summary>
    /// Em uma transação, com a participação bloqueada: exclui o substituído (se houver) e lança o novo já confirmado.
    /// Repetir a chave do mesmo autor não lança de novo.
    /// </summary>
    /// <exception cref="ValorExcedeDisponivelException">Passa do que falta da cota.</exception>
    /// <exception cref="PagamentoNaoEncontradoException">O substituído não existe ou já foi excluído.</exception>
    Task LancarAsync(NovoRegistro novo, CancellationToken cancellationToken);

    /// <exception cref="PagamentoNaoEncontradoException">Não existe ou já foi excluído.</exception>
    Task ExcluirAsync(Guid participacaoId, Guid pagamentoId, Guid autor, DateTimeOffset agora, CancellationToken cancellationToken);
}

public sealed class SemPermissaoException() : Exception("Sem permissão para esta operação.");

/// <summary>Um lançamento que foi trocado por correção: os valores que tinha, quem o lançou e quando.</summary>
public sealed record VersaoAnterior(decimal Valor, string Titulo, DateOnly Data, string Categoria, string RegistradoPorNome, DateTimeOffset RegistradoEm);

/// <summary>
/// <see cref="VersoesAnteriores"/> vem da mais antiga (o registro original) para a mais recente;
/// <see cref="Substituido"/> indica um excluído que deu lugar a uma correção.
/// </summary>
public sealed record RegistroVisivel(RegistroDePagamento Registro, string RegistradoPorNome, bool PossoAlterar,
    IReadOnlyList<VersaoAnterior> VersoesAnteriores, bool Substituido);

public sealed record ParticipanteParaRegistro(Guid ParticipacaoId, string Nome, decimal Disponivel);

/// <summary>
/// <see cref="PodeRegistrarPara"/> vazio significa que a pessoa não pode lançar nesta Waquinha.
/// <see cref="MinhaParticipacaoId"/> nulo para o criador significa que ele ainda não definiu a própria cota.
/// </summary>
public sealed record VisaoDosRegistros(
    bool SouCriador,
    bool SomenteCriadorRegistra,
    IReadOnlyList<ParticipanteParaRegistro> PodeRegistrarPara,
    IReadOnlyList<RegistroVisivel> Itens,
    int Pagina = 1,
    int Tamanho = 10,
    int Total = 0,
    int TotalDePaginas = 1,
    string? Categoria = null,
    Guid? MinhaParticipacaoId = null);

/// <summary>
/// Lançamentos de pagamento de uma Waquinha, sem aprovação. O criador lança e altera o de qualquer participante nos
/// dois modos. "Todos registram": cada participante também lança o próprio e altera o que ele mesmo lançou. "Somente o criador": só o criador lança e altera.
/// O participante vê só os próprios pagamentos (DEC-018).
/// </summary>
public sealed class RegistrosDePagamento(
    IAtorAtual atorAtual,
    IRepositorioVaquinhas vaquinhas,
    IRepositorioFinanceiro financeiro,
    IRepositorioDeRegistros registros,
    IGeradorDeIdentificadores gerador,
    TimeProvider relogio)
{
    public const int TamanhoMaximoDoTitulo = 80;

    private sealed record Contexto(Guid Eu, Vaquinha Vaquinha, IReadOnlyList<ParticipacaoFinanceira> Todas)
    {
        /// <summary>Verdadeiro para o criador e para os administradores.</summary>
        public bool SouCriador => Vaquinha.Administra(Eu);

        public ParticipacaoFinanceira? Minha => Todas.FirstOrDefault(p => p.Participacao.ParticipanteId == Eu);

        public bool PossoAlterar(RegistroDePagamento r) =>
            r.ExcluidoEm is null && Todas.Any(p => p.Participacao.Id == r.ParticipacaoId) && (SouCriador || (!Vaquinha.SomenteCriadorRegistra && r.RegistradoPor == Eu && r.ParticipanteId == Eu));

        public IReadOnlyList<ParticipacaoFinanceira> Alvos =>
            SouCriador ? Todas : (!Vaquinha.SomenteCriadorRegistra && Minha is { } m ? [m] : []);
    }

    public async Task<VisaoDosRegistros> ListarAsync(Guid vaquinhaId, CancellationToken ct, string? busca = null, string? categoria = null, Paginacao? paginacao = null)
    {
        var c = await ContextoAsync(vaquinhaId, ct);
        var pagina = await registros.PaginarRegistrosAsync(vaquinhaId, c.SouCriador ? null : c.Eu, busca, categoria, paginacao ?? Paginacao.De(null, null), ct);
        // A auditoria das correções sai da própria cadeia de substituições, com o mesmo alcance da lista: quem vê o
        // lançamento vê o que ele substituiu, e ninguém mais.
        IReadOnlyList<RegistroDePagamento> todos = pagina.Itens.Any(r => r.SubstituiId is not null || r.ExcluidoEm is not null)
            ? await registros.ListarRegistrosAsync(vaquinhaId, ct)
            : [];
        var porId = todos.ToDictionary(r => r.Id);
        var substituidos = todos.Where(r => r.SubstituiId is not null).Select(r => r.SubstituiId!.Value).ToHashSet();

        string Autor(RegistroDePagamento r) =>
            r.RegistradoPor == c.Vaquinha.OrganizadorId
                ? "Criador"
                : r.RegistradoPor == r.ParticipanteId
                    ? r.Participante
                    : c.Todas.FirstOrDefault(p => p.Participacao.ParticipanteId == r.RegistradoPor)?.Nome ?? "Participante";

        IReadOnlyList<VersaoAnterior> Anteriores(RegistroDePagamento r)
        {
            var versoes = new List<VersaoAnterior>();
            while (r.SubstituiId is { } id && porId.TryGetValue(id, out var antes) && versoes.Count < porId.Count)
            {
                versoes.Add(new VersaoAnterior(antes.Valor, antes.Titulo, antes.Data, antes.Categoria, Autor(antes), antes.RegistradoEm));
                r = antes;
            }

            versoes.Reverse();
            return versoes;
        }

        var itens = pagina.Itens
            .Select(r => new RegistroVisivel(r, Autor(r), c.PossoAlterar(r), Anteriores(r), substituidos.Contains(r.Id)))
            .ToArray();
        return new VisaoDosRegistros(
            c.SouCriador,
            c.Vaquinha.SomenteCriadorRegistra,
            [.. c.Alvos.Select(p => new ParticipanteParaRegistro(p.Participacao.Id, p.Nome, p.Participacao.Disponivel.Valor))],
            itens,
            pagina.Numero,
            pagina.Tamanho,
            pagina.Total,
            pagina.TotalDePaginas,
            c.Vaquinha.Categoria,
            c.Minha?.Participacao.Id);
    }

    public async Task RegistrarAsync(Guid vaquinhaId, DadosDoRegistro dados, string? chave, CancellationToken ct)
    {
        var c = await ContextoAsync(vaquinhaId, ct);
        var alvos = c.Alvos;
        if (alvos.Count == 0)
        {
            throw new SemPermissaoException();
        }

        // Sem escolha, vale o único destino possível; um destino fora da permissão é recusado.
        var alvo = dados.ParticipacaoId is { } id
            ? alvos.FirstOrDefault(p => p.Participacao.Id == id) ?? throw new SemPermissaoException()
            : alvos.Count == 1 ? alvos[0] : throw Invalido("Participante");

        await registros.LancarAsync(Montar(alvo.Participacao.Id, dados, c.Eu, null, chave), ct);
    }

    /// <summary>Corrige sem sobrescrever: o lançamento antigo fica excluído e um novo o substitui.</summary>
    public async Task CorrigirAsync(Guid vaquinhaId, Guid pagamentoId, DadosDoRegistro dados, CancellationToken ct)
    {
        var (c, original) = await ExigirAlteravelAsync(vaquinhaId, pagamentoId, ct);
        await registros.LancarAsync(Montar(original.ParticipacaoId, dados, c.Eu, original.Id, null), ct);
    }

    public async Task ExcluirAsync(Guid vaquinhaId, Guid pagamentoId, CancellationToken ct)
    {
        var (c, original) = await ExigirAlteravelAsync(vaquinhaId, pagamentoId, ct);
        await registros.ExcluirAsync(original.ParticipacaoId, original.Id, c.Eu, relogio.GetUtcNow(), ct);
    }

    private async Task<(Contexto, RegistroDePagamento)> ExigirAlteravelAsync(Guid vaquinhaId, Guid pagamentoId, CancellationToken ct)
    {
        var c = await ContextoAsync(vaquinhaId, ct);
        var original = (await registros.ListarRegistrosAsync(vaquinhaId, ct))
            .FirstOrDefault(r => r.Id == pagamentoId && r.ExcluidoEm is null && (c.SouCriador || r.ParticipanteId == c.Eu))
            ?? throw new PagamentoNaoEncontradoException();
        return c.PossoAlterar(original) ? (c, original) : throw new SemPermissaoException();
    }

    private async Task<Contexto> ContextoAsync(Guid vaquinhaId, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var vaquinha = await vaquinhas.ObterPorIdAsync(vaquinhaId, ct) ?? throw new VaquinhaNaoEncontradaException();
        var contexto = new Contexto(eu, vaquinha, await financeiro.ListarPorVaquinhaAsync(vaquinhaId, ct));
        return contexto.SouCriador || contexto.Minha is not null ? contexto : throw new VaquinhaNaoEncontradaException();
    }

    private NovoRegistro Montar(Guid participacaoId, DadosDoRegistro dados, Guid autor, Guid? substitui, string? chave)
    {
        var titulo = dados.Titulo?.Trim();
        if (string.IsNullOrEmpty(titulo) || titulo.Length > TamanhoMaximoDoTitulo)
        {
            throw Invalido("Titulo");
        }

        var agora = relogio.GetUtcNow();
        if (dados.Data is not { } data || data.Year < 2000 || data > Calendario.Dia(agora))
        {
            throw Invalido("Data");
        }

        // A categoria é da Waquinha; a do pagamento é aceita por compatibilidade com registros e telas antigas.
        var categoria = string.IsNullOrEmpty(dados.Categoria) ? null : dados.Categoria;
        if (categoria is not null && !CategoriaDePagamento.Existe(categoria))
        {
            throw Invalido("Categoria");
        }

        var valor = ConversaoDePagamentos.InterpretarValor(dados.Valor);
        return new NovoRegistro(gerador.NovoId(), participacaoId, valor, titulo, data, categoria, autor, agora, substitui, chave);
    }

    private static EntradaInvalidaException Invalido(string campo) => new(campo, "Campo inválido.", new FormatException());
}
