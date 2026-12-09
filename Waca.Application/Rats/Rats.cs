using System.Globalization;
using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Perfis;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Rats;

namespace Waca.Application.Rats;

public enum TipoDeOperacao
{
    Despesa = 1,
    Estorno = 2,
    Ajuste = 3,
    Acerto = 4,
    /// <summary>Pendência de quem saiu, ignorada: quem tinha a receber absorve.</summary>
    Perdao = 5,
    /// <summary>Pendência de quem saiu, redividida entre os que ficaram.</summary>
    Rateio = 6,
}

public sealed record GrupoRats(Guid Id, string Nome, string? Descricao, Guid CriadoPor, DateTimeOffset CriadoEm, bool SomenteCriadorRegistra = false)
{
    /// <summary>Administradores nomeados, além de quem criou, que administra sempre.</summary>
    public IReadOnlyCollection<Guid> Administradores { get; init; } = [];

    public bool Administra(Guid pessoaId) => pessoaId == CriadoPor || Administradores.Contains(pessoaId);
}

/// <summary>
/// Operação imutável do livro-razão. Em despesa, <see cref="De"/> é quem pagou; em acerto, quem pagou a
/// <see cref="Para"/>; em ajuste, quem passa a dever a <see cref="Para"/>.
/// </summary>
public sealed record Operacao(
    Guid Id,
    Guid RatsId,
    TipoDeOperacao Tipo,
    Guid AutorId,
    DateTimeOffset CriadaEm,
    string? Descricao,
    decimal Valor,
    Guid? De,
    Guid? Para,
    DateOnly? Data,
    string? Observacao,
    string? Justificativa,
    Guid? EstornaId,
    string? Chave,
    IReadOnlyList<Parcela> Parcelas,
    string? Categoria = null);

/// <summary>Uma linha do livro-razão: quem, quanto mudou e o saldo antes e depois.</summary>
public sealed record Lancamento(Guid OperacaoId, Guid PessoaId, decimal Variacao, decimal SaldoAnterior, decimal SaldoDepois);

public sealed record LivroRazao(IReadOnlyList<Operacao> Operacoes, IReadOnlyList<Lancamento> Lancamentos)
{
    public decimal SaldoDe(Guid pessoaId) => Lancamentos.Where(l => l.PessoaId == pessoaId).Sum(l => l.Variacao);
}

/// <summary>O que gravar em uma operação, já com as variações calculadas pelo domínio.</summary>
public sealed record NovaOperacao(Operacao Operacao, IReadOnlyList<Variacao> Variacoes);

public sealed record ConviteDeRats(Guid Id, Guid RatsId, string NomeDoRats, Guid PessoaId, Guid ConvidadoPor, DateTimeOffset CriadoEm);

/// <summary>Porta de persistência do Rats. O livro-razão só recebe inserções.</summary>
public interface IRepositorioRats
{
    Task CriarAsync(GrupoRats grupo, CancellationToken ct);

    Task<GrupoRats?> ObterAsync(Guid ratsId, CancellationToken ct);

    Task<IReadOnlyList<GrupoRats>> ListarDaPessoaAsync(Guid pessoaId, CancellationToken ct);

    /// <summary>Membros em ordem de entrada (a ordem usada na divisão dos centavos).</summary>
    Task<IReadOnlyList<Guid>> ListarMembrosAsync(Guid ratsId, CancellationToken ct);

    Task<LivroRazao> ObterLivroAsync(Guid ratsId, CancellationToken ct);

    /// <summary>
    /// Em uma única transação, com o grupo bloqueado: entrega o livro atual a <paramref name="decidir"/> e grava as
    /// operações devolvidas, calculando o saldo anterior e posterior de cada lançamento. Exceção desfaz tudo.
    /// </summary>
    Task RegistrarAsync(Guid ratsId, Func<LivroRazao, IReadOnlyList<NovaOperacao>> decidir, CancellationToken ct);

    /// <summary><see langword="false"/> se a pessoa já é membro ou já tem convite sem resposta.</summary>
    Task<bool> ConvidarAsync(ConviteDeRats convite, CancellationToken ct);

    Task<IReadOnlyList<ConviteDeRats>> ConvitesDaPessoaAsync(Guid pessoaId, CancellationToken ct);

    /// <summary>
    /// Convites do grupo, do mais novo para o mais antigo. Com <paramref name="convidadoPor"/>, só os dessa pessoa.
    /// </summary>
    Task<IReadOnlyList<ConviteEnviadoDeRats>> ConvitesDoRatsAsync(Guid ratsId, Guid? convidadoPor, int limite, CancellationToken ct);

    /// <summary>Responde um convite pendente da própria pessoa; aceitar cria o membro na mesma transação.</summary>
    Task<bool> ResponderAsync(Guid conviteId, Guid pessoaId, bool aceitar, DateTimeOffset agora, CancellationToken ct);
}

/// <summary>Convite já gravado, com a resposta: <see cref="Aceito"/> nulo significa sem resposta.</summary>
public sealed record ConviteEnviadoDeRats(Guid Id, Guid PessoaId, Guid ConvidadoPor, DateTimeOffset CriadoEm, bool? Aceito);

/// <summary>Conta autorizada por e-mail, para convidar quem já existe.</summary>
public interface ILocalizadorDeContas
{
    Task<Guid?> IdDaContaAtivaAsync(string email, CancellationToken ct);

    /// <summary>E-mail da conta, para exibir um nome quando o perfil está vazio.</summary>
    Task<string?> EmailAsync(Guid pessoaId, CancellationToken ct);
}

public sealed class RatsNaoEncontradoException() : Exception("Rats não encontrado.");

/// <summary>Recusa de regra com um código estável (por exemplo, <c>ja_estornada</c>).</summary>
public sealed class OperacaoRecusadaException(string codigo) : Exception("Operação recusada.")
{
    public string Codigo { get; } = codigo;
}

public sealed record DadosDaDespesa(string? Descricao, string? Valor, Guid? PagadorId, DateOnly? Data, IReadOnlyList<Guid>? Participantes, string? Observacao, string? Categoria = null);

public sealed record MembroDoRats(Guid PessoaId, string Nome, bool SouEu, decimal Saldo, bool TemFoto, IReadOnlyList<ChavePixDoPerfil> ChavesPix);

public sealed record VisaoDoRats(GrupoRats Grupo, IReadOnlyList<MembroDoRats> Membros, IReadOnlyList<Transferencia> Sugestoes, LivroRazao Livro);

public sealed record ResumoDeRats(Guid Id, string Nome, string? Descricao, int Membros, decimal MeuSaldo, decimal TotalDeDespesas, DateTimeOffset CriadoEm);

/// <summary>
/// Casos de uso do Rats. Todos os membros enxergam o grupo inteiro; tudo fica registrado com o autor e vale na hora.
/// "Todos registram": cada um lança o que ele mesmo pagou e altera o que lançou; o criador altera qualquer um.
/// "Somente o criador": só o criador lança e altera. Ajuste manual é sempre do criador.
/// Quem não é membro recebe o erro de grupo inexistente.
/// </summary>
public sealed class RatsCasosDeUso(
    IAtorAtual atorAtual,
    IRepositorioRats repositorio,
    ILocalizadorDeContas contas,
    IRepositorioPerfis perfis,
    IGeradorDeIdentificadores gerador,
    TimeProvider relogio)
{
    public async Task<Guid> CriarAsync(string? nome, string? descricao, CancellationToken ct, bool somenteCriadorRegistra = false)
    {
        var pessoa = atorAtual.ExigirPessoaId();
        var grupo = new GrupoRats(gerador.NovoId(), Nomes.CapitalizarTitulo(Texto(nome, 80, "Nome")!), Opcional(descricao, 500, "Descricao"), pessoa, relogio.GetUtcNow(), somenteCriadorRegistra);
        await repositorio.CriarAsync(grupo, ct);
        return grupo.Id;
    }

    public async Task<IReadOnlyList<ResumoDeRats>> ListarAsync(CancellationToken ct)
    {
        var pessoa = atorAtual.ExigirPessoaId();
        var resumos = new List<ResumoDeRats>();
        foreach (var grupo in await repositorio.ListarDaPessoaAsync(pessoa, ct))
        {
            var livro = await repositorio.ObterLivroAsync(grupo.Id, ct);
            var total = DespesasVigentes(livro).Sum(o => o.Valor);
            resumos.Add(new ResumoDeRats(grupo.Id, grupo.Nome, grupo.Descricao, (await repositorio.ListarMembrosAsync(grupo.Id, ct)).Count, livro.SaldoDe(pessoa), total, grupo.CriadoEm));
        }

        return resumos;
    }

    public async Task<VisaoDoRats> ObterAsync(Guid ratsId, CancellationToken ct)
    {
        var (grupo, ids, eu) = await ExigirMembroAsync(ratsId, ct);
        var livro = await repositorio.ObterLivroAsync(ratsId, ct);
        var membros = new List<MembroDoRats>();
        foreach (var id in ids)
        {
            var perfil = await perfis.ObterAsync(id, ct);
            var nome = perfil.NomeExibido ?? (await contas.EmailAsync(id, ct))?.Split('@')[0] ?? "Membro";
            membros.Add(new MembroDoRats(id, nome, id == eu, livro.SaldoDe(id), perfil.TipoDaFoto is not null, await perfis.ListarChavesAsync(id, ct)));
        }

        return new VisaoDoRats(grupo, membros, CalculoDoRats.SugerirAcertos(membros.ToDictionary(m => m.PessoaId, m => m.Saldo)), livro);
    }

    public async Task<Foto?> FotoDeMembroAsync(Guid ratsId, Guid membroId, CancellationToken ct)
    {
        var (_, ids, _) = await ExigirMembroAsync(ratsId, ct);
        return ids.Contains(membroId) ? await perfis.ObterFotoAsync(membroId, ct) : null;
    }

    public async Task ConvidarAsync(Guid ratsId, string? email, CancellationToken ct)
    {
        var (grupo, _, eu) = await ExigirMembroAsync(ratsId, ct);
        var normalizado = Domain.Convites.Convite.NormalizarEmail(email)
            ?? throw new EntradaInvalidaException("Email", "E-mail inválido.", new FormatException());
        var pessoa = await contas.IdDaContaAtivaAsync(normalizado, ct) ?? throw new UsuarioNaoCadastradoException();
        if (!await repositorio.ConvidarAsync(new ConviteDeRats(gerador.NovoId(), ratsId, grupo.Nome, pessoa, eu, relogio.GetUtcNow()), ct))
        {
            throw new OperacaoRecusadaException("ja_convidado");
        }
    }

    public Task<IReadOnlyList<ConviteDeRats>> MeusConvitesAsync(CancellationToken ct) => repositorio.ConvitesDaPessoaAsync(atorAtual.ExigirPessoaId(), ct);

    public async Task ResponderAsync(Guid conviteId, bool aceitar, CancellationToken ct)
    {
        if (!await repositorio.ResponderAsync(conviteId, atorAtual.ExigirPessoaId(), aceitar, relogio.GetUtcNow(), ct))
        {
            throw new RatsNaoEncontradoException();
        }
    }

    public async Task RegistrarDespesaAsync(Guid ratsId, DadosDaDespesa dados, string? chave, CancellationToken ct)
    {
        var (grupo, ids, eu) = await ExigirMembroAsync(ratsId, ct);
        var nova = MontarDespesa(ratsId, dados, ids, eu, chave);
        ExigirPermissao(grupo.Administra(eu) || (!grupo.SomenteCriadorRegistra && dados.PagadorId == eu));
        await repositorio.RegistrarAsync(ratsId, livro => Repetida(livro, eu, chave) ? [] : [nova], ct);
    }

    /// <summary>Edita sem sobrescrever: estorna a despesa original e lança a corrigida, na mesma transação.</summary>
    public async Task EditarDespesaAsync(Guid ratsId, Guid despesaId, DadosDaDespesa dados, string? justificativa, CancellationToken ct)
    {
        var (grupo, ids, eu) = await ExigirMembroAsync(ratsId, ct);
        var motivo = Texto(justificativa, 500, "Justificativa")!;
        var nova = MontarDespesa(ratsId, dados, ids, eu, null);
        await repositorio.RegistrarAsync(ratsId, livro =>
        {
            var original = ExigirEstornavel(livro, despesaId, ids);
            ExigirPodeAlterar(grupo, original, eu);
            // No modo "todos", o pagador só pode ser quem edita ou o que já constava no lançamento.
            ExigirPermissao(grupo.SomenteCriadorRegistra || dados.PagadorId == eu || (grupo.Administra(eu) && dados.PagadorId == original.De));
            return original.Tipo == TipoDeOperacao.Despesa
                ? [MontarEstorno(ratsId, livro, original, eu, motivo), nova]
                : throw new OperacaoRecusadaException("nao_e_despesa");
        }, ct);
    }

    /// <summary>Cancela despesa, ajuste ou acerto (inclusive para contestar um acerto). Nada é apagado.</summary>
    public async Task EstornarAsync(Guid ratsId, Guid operacaoId, string? justificativa, CancellationToken ct)
    {
        var (grupo, ids, eu) = await ExigirMembroAsync(ratsId, ct);
        var motivo = Texto(justificativa, 500, "Justificativa")!;
        await repositorio.RegistrarAsync(ratsId, livro =>
        {
            var original = ExigirEstornavel(livro, operacaoId, ids);
            ExigirPodeAlterar(grupo, original, eu);
            return [MontarEstorno(ratsId, livro, original, eu, motivo)];
        }, ct);
    }

    /// <summary>Ajuste (com justificativa obrigatória) ou acerto entre dois membros.</summary>
    public async Task TransferirAsync(Guid ratsId, TipoDeOperacao tipo, Guid? de, Guid? para, string? valorTexto, string? justificativa, string? chave, CancellationToken ct, DateOnly? data = null)
    {
        var (grupo, ids, eu) = await ExigirMembroAsync(ratsId, ct);
        if (tipo is not (TipoDeOperacao.Ajuste or TipoDeOperacao.Acerto))
        {
            throw new ArgumentOutOfRangeException(nameof(tipo));
        }

        if (de is not { } origem || para is not { } destino || origem == destino || !ids.Contains(origem) || !ids.Contains(destino))
        {
            throw new EntradaInvalidaException("Pessoas", "Escolha dois membros diferentes.", new FormatException());
        }

        ExigirPermissao(grupo.Administra(eu) || (tipo == TipoDeOperacao.Acerto && !grupo.SomenteCriadorRegistra && origem == eu));
        var valor = Valor(valorTexto);
        var motivo = tipo == TipoDeOperacao.Ajuste ? Texto(justificativa, 500, "Justificativa") : Opcional(justificativa, 500, "Justificativa");
        var agora = relogio.GetUtcNow();
        var dia = data ?? Calendario.Dia(agora);
        if (dia.Year < 2000 || dia > Calendario.Dia(agora))
        {
            throw new EntradaInvalidaException("Data", "Informe o dia da movimentação.", new FormatException());
        }

        var operacao = new Operacao(gerador.NovoId(), ratsId, tipo, eu, agora, null, valor, origem, destino, dia, null, motivo, null, chave, []);
        var variacoes = tipo == TipoDeOperacao.Acerto ? CalculoDoRats.DoAcerto(origem, destino, valor) : CalculoDoRats.DoAjuste(origem, destino, valor);
        await repositorio.RegistrarAsync(ratsId, livro => Repetida(livro, eu, chave) ? [] : [new NovaOperacao(operacao, variacoes)], ct);
    }

    /// <summary>Despesas que não foram estornadas.</summary>
    public static IEnumerable<Operacao> DespesasVigentes(LivroRazao livro)
    {
        var estornadas = livro.Operacoes.Where(o => o.EstornaId is not null).Select(o => o.EstornaId!.Value).ToHashSet();
        return livro.Operacoes.Where(o => o.Tipo == TipoDeOperacao.Despesa && !estornadas.Contains(o.Id));
    }

    private static bool Repetida(LivroRazao livro, Guid autor, string? chave) =>
        chave is not null && livro.Operacoes.Any(o => o.AutorId == autor && o.Chave == chave);

    private NovaOperacao MontarDespesa(Guid ratsId, DadosDaDespesa dados, IReadOnlyList<Guid> membros, Guid eu, string? chave)
    {
        var descricao = Texto(dados.Descricao, 120, "Descricao")!;
        var valor = Valor(dados.Valor);
        if (dados.PagadorId is not { } pagador || !membros.Contains(pagador))
        {
            throw new EntradaInvalidaException("Pagador", "Escolha um membro como pagador.", new FormatException());
        }

        var escolhidos = (dados.Participantes ?? []).Distinct().ToArray();
        if (escolhidos.Length == 0 || escolhidos.Any(p => !membros.Contains(p)))
        {
            throw new EntradaInvalidaException("Participantes", "Escolha ao menos um membro para dividir.", new FormatException());
        }

        var agora = relogio.GetUtcNow();
        if (dados.Data is not { } data || data.Year < 2000 || data > Calendario.Dia(agora))
        {
            throw new EntradaInvalidaException("Data", "Informe o dia da despesa.", new FormatException());
        }

        if (!CategoriaDePagamento.Existe(dados.Categoria))
        {
            throw new EntradaInvalidaException("Categoria", "Escolha uma categoria.", new FormatException());
        }

        var ordenados = membros.Where(escolhidos.Contains).ToArray();
        var parcelas = CalculoDoRats.Dividir(valor, ordenados);
        var operacao = new Operacao(gerador.NovoId(), ratsId, TipoDeOperacao.Despesa, eu, agora, descricao, valor, pagador, null, data,
            Opcional(dados.Observacao, 500, "Observacao"), null, null, chave, parcelas, dados.Categoria);
        return new NovaOperacao(operacao, CalculoDoRats.DaDespesa(pagador, parcelas));
    }

    private NovaOperacao MontarEstorno(Guid ratsId, LivroRazao livro, Operacao original, Guid eu, string motivo)
    {
        var variacoes = CalculoDoRats.Estornar(livro.Lancamentos.Where(l => l.OperacaoId == original.Id).Select(l => new Variacao(l.PessoaId, l.Variacao)));
        var operacao = new Operacao(gerador.NovoId(), ratsId, TipoDeOperacao.Estorno, eu, relogio.GetUtcNow(), original.Descricao, original.Valor,
            original.De, original.Para, null, null, motivo, original.Id, null, []);
        return new NovaOperacao(operacao, variacoes);
    }

    private static void ExigirPermissao(bool permitido)
    {
        if (!permitido)
        {
            throw new OperacaoRecusadaException("sem_permissao");
        }
    }

    private static void ExigirPodeAlterar(GrupoRats grupo, Operacao original, Guid eu) =>
        ExigirPermissao(grupo.Administra(eu) || (!grupo.SomenteCriadorRegistra && original.AutorId == eu));

    private static Operacao ExigirEstornavel(LivroRazao livro, Guid operacaoId, IReadOnlyList<Guid> membros)
    {
        var original = livro.Operacoes.FirstOrDefault(o => o.Id == operacaoId) ?? throw new OperacaoRecusadaException("operacao_nao_encontrada");
        if (original.Tipo == TipoDeOperacao.Estorno || livro.Operacoes.Any(o => o.EstornaId == operacaoId))
        {
            throw new OperacaoRecusadaException("ja_estornada");
        }

        // Decisões de pendência são definitivas, e o saldo de quem saiu não pode mais mudar.
        if (original.Tipo is TipoDeOperacao.Perdao or TipoDeOperacao.Rateio)
        {
            throw new OperacaoRecusadaException("decisao_definitiva");
        }

        if (livro.Lancamentos.Any(l => l.OperacaoId == operacaoId && !membros.Contains(l.PessoaId)))
        {
            throw new OperacaoRecusadaException("membro_saiu");
        }

        return original;
    }

    private async Task<(GrupoRats Grupo, IReadOnlyList<Guid> Membros, Guid Eu)> ExigirMembroAsync(Guid ratsId, CancellationToken ct)
    {
        var eu = atorAtual.ExigirPessoaId();
        var grupo = await repositorio.ObterAsync(ratsId, ct);
        var membros = grupo is null ? [] : await repositorio.ListarMembrosAsync(ratsId, ct);
        return grupo is not null && membros.Contains(eu) ? (grupo, membros, eu) : throw new RatsNaoEncontradoException();
    }

    private static decimal Valor(string? texto) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && CalculoDoRats.ValorValido(v)
            ? decimal.Round(v, 2)
            : throw new EntradaInvalidaException("Valor", "Valor inválido.", new FormatException());

    private static string? Texto(string? valor, int maximo, string campo) =>
        Opcional(valor, maximo, campo) ?? throw new EntradaInvalidaException(campo, "Campo obrigatório.", new FormatException());

    private static string? Opcional(string? valor, int maximo, string campo)
    {
        var texto = valor?.Trim();
        return texto is { Length: > 0 } && texto.Length > maximo
            ? throw new EntradaInvalidaException(campo, "Texto longo demais.", new FormatException())
            : string.IsNullOrEmpty(texto) ? null : texto;
    }
}
