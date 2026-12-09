using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Rats;
using Waca.Application.Tests.Perfis;
using Waca.Application.Tests.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Rats;

internal sealed class RepositorioDeRatsFalso : IRepositorioRats, ILocalizadorDeContas
{
    public List<GrupoRats> Grupos { get; } = [];
    public List<(Guid Rats, Guid Pessoa)> Membros { get; } = [];
    public List<Operacao> Operacoes { get; } = [];
    public List<(Guid Rats, Lancamento L)> Lancamentos { get; } = [];
    public Dictionary<string, Guid> Contas { get; } = [];
    public List<ConviteDeRats> Convites { get; } = [];

    public Task CriarAsync(GrupoRats g, CancellationToken ct)
    {
        Grupos.Add(g);
        Membros.Add((g.Id, g.CriadoPor));
        return Task.CompletedTask;
    }

    public Task<GrupoRats?> ObterAsync(Guid id, CancellationToken ct) => Task.FromResult(Grupos.FirstOrDefault(g => g.Id == id));

    public Task<IReadOnlyList<GrupoRats>> ListarDaPessoaAsync(Guid p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GrupoRats>>([.. Grupos.Where(g => Membros.Contains((g.Id, p)))]);

    public Task<IReadOnlyList<Guid>> ListarMembrosAsync(Guid id, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Membros.Where(m => m.Rats == id).Select(m => m.Pessoa)]);

    public Task<LivroRazao> ObterLivroAsync(Guid id, CancellationToken ct) => Task.FromResult(Livro(id));

    private LivroRazao Livro(Guid id) =>
        new([.. Operacoes.Where(o => o.RatsId == id)], [.. Lancamentos.Where(l => l.Rats == id).Select(l => l.L)]);

    public Task RegistrarAsync(Guid id, Func<LivroRazao, IReadOnlyList<NovaOperacao>> decidir, CancellationToken ct)
    {
        foreach (var (operacao, variacoes) in decidir(Livro(id)))
        {
            Assert.Equal(0m, variacoes.Sum(v => v.Valor));
            foreach (var v in variacoes)
            {
                var antes = Livro(id).SaldoDe(v.PessoaId);
                Lancamentos.Add((id, new Lancamento(operacao.Id, v.PessoaId, v.Valor, antes, antes + v.Valor)));
            }

            Operacoes.Add(operacao);
        }

        return Task.CompletedTask;
    }

    public Task<bool> ConvidarAsync(ConviteDeRats c, CancellationToken ct)
    {
        if (Membros.Contains((c.RatsId, c.PessoaId)) || Convites.Any(x => x.RatsId == c.RatsId && x.PessoaId == c.PessoaId))
        {
            return Task.FromResult(false);
        }

        Convites.Add(c);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<ConviteDeRats>> ConvitesDaPessoaAsync(Guid p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ConviteDeRats>>([.. Convites.Where(c => c.PessoaId == p)]);

    public Task<IReadOnlyList<ConviteEnviadoDeRats>> ConvitesDoRatsAsync(Guid ratsId, Guid? convidadoPor, int limite, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ConviteEnviadoDeRats>>([.. Convites.Where(c => c.RatsId == ratsId && (convidadoPor == null || c.ConvidadoPor == convidadoPor))
            .Take(limite).Select(c => new ConviteEnviadoDeRats(c.Id, c.PessoaId, c.ConvidadoPor, c.CriadoEm, null))]);

    public Task<bool> ResponderAsync(Guid conviteId, Guid pessoa, bool aceitar, DateTimeOffset agora, CancellationToken ct)
    {
        var convite = Convites.FirstOrDefault(c => c.Id == conviteId && c.PessoaId == pessoa);
        if (convite is null)
        {
            return Task.FromResult(false);
        }

        Convites.Remove(convite);
        if (aceitar)
        {
            Membros.Add((convite.RatsId, pessoa));
        }

        return Task.FromResult(true);
    }

    public Task<Guid?> IdDaContaAtivaAsync(string email, CancellationToken ct) =>
        Task.FromResult(Contas.TryGetValue(email, out var id) ? id : (Guid?)null);

    public Task<string?> EmailAsync(Guid pessoa, CancellationToken ct) =>
        Task.FromResult<string?>(Contas.FirstOrDefault(c => c.Value == pessoa).Key);
}

public class RatsTests
{
    private static readonly Guid Joao = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Pedro = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Lucas = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Rafael = Guid.Parse("00000000-0000-0000-0000-000000000004");
    private static readonly Guid Fora = Guid.Parse("00000000-0000-0000-0000-000000000009");
    private static readonly Guid[] Todos = [Joao, Pedro, Lucas, Rafael];
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private sealed class Gerador : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    private sealed class Cenario
    {
        public RepositorioDeRatsFalso R { get; } = new();

        public Guid Id { get; private set; }

        public RatsCasosDeUso Como(Guid pessoa) =>
            new(new AtorFixo(pessoa, "x@exemplo.com"), R, R, new RepositorioDePerfisFalso(), new Gerador(), new RelogioFixo(Agora));

        public static async Task<Cenario> CriarAsync()
        {
            var c = new Cenario();
            c.R.Contas["pedro@exemplo.com"] = Pedro;
            c.R.Contas["lucas@exemplo.com"] = Lucas;
            c.R.Contas["rafael@exemplo.com"] = Rafael;
            c.Id = await c.Como(Joao).CriarAsync("Amigos", null, TestContext.Current.CancellationToken);
            foreach (var (pessoa, email) in new[] { (Pedro, "pedro"), (Lucas, "lucas"), (Rafael, "rafael") })
            {
                await c.Como(Joao).ConvidarAsync(c.Id, email + "@exemplo.com", TestContext.Current.CancellationToken);
                await c.Como(pessoa).ResponderAsync(c.R.Convites.Single().Id, true, TestContext.Current.CancellationToken);
            }

            return c;
        }

        public Task DespesaAsync(Guid quem, string valor, Guid pagador, Guid[]? entre = null, string? chave = null) =>
            Como(quem).RegistrarDespesaAsync(Id, new DadosDaDespesa("Pizza", valor, pagador, new DateOnly(2026, 12, 1), entre ?? Todos, null, "alimento"), chave, TestContext.Current.CancellationToken);

        public async Task<decimal[]> SaldosAsync()
        {
            var v = await Como(Joao).ObterAsync(Id, TestContext.Current.CancellationToken);
            Assert.Equal(0m, v.Membros.Sum(m => m.Saldo));
            return [.. Todos.Select(p => v.Membros.Single(m => m.PessoaId == p).Saldo)];
        }
    }

    [Fact]
    public async Task Exemplo_do_pedido_pizza_e_sorvete()
    {
        var c = await Cenario.CriarAsync();

        await c.DespesaAsync(Joao, "100", Joao);
        Assert.Equal([75m, -25m, -25m, -25m], await c.SaldosAsync());
        await c.DespesaAsync(Pedro, "60", Pedro);
        Assert.Equal([60m, 20m, -40m, -40m], await c.SaldosAsync());
    }

    [Fact]
    public async Task Mesma_chave_nao_duplica_a_despesa()
    {
        var c = await Cenario.CriarAsync();

        await c.DespesaAsync(Joao, "100", Joao, chave: "k1");
        await c.DespesaAsync(Joao, "100", Joao, chave: "k1");

        Assert.Single(c.R.Operacoes);
    }

    [Fact]
    public async Task Editar_estorna_a_original_e_lanca_a_nova_sem_apagar_nada()
    {
        var c = await Cenario.CriarAsync();
        await c.DespesaAsync(Joao, "100", Joao);
        var original = c.R.Operacoes.Single().Id;

        await c.Como(Joao).EditarDespesaAsync(c.Id, original, new DadosDaDespesa("Pizza", "80", Joao, new DateOnly(2026, 12, 1), Todos, null, "alimento"), "valor errado", TestContext.Current.CancellationToken);

        Assert.Equal([60m, -20m, -20m, -20m], await c.SaldosAsync());
        Assert.Equal([TipoDeOperacao.Despesa, TipoDeOperacao.Estorno, TipoDeOperacao.Despesa], c.R.Operacoes.Select(o => o.Tipo));
        Assert.All(c.R.Operacoes.Skip(1).Take(1), o => Assert.Equal((Joao, "valor errado"), (o.AutorId, o.Justificativa)));
        var recusa = await Assert.ThrowsAsync<OperacaoRecusadaException>(() => c.Como(Joao).EstornarAsync(c.Id, original, "de novo", TestContext.Current.CancellationToken));
        Assert.Equal("ja_estornada", recusa.Codigo);
    }

    [Fact]
    public async Task Acerto_ajuste_e_contestacao_mantem_a_soma_zero()
    {
        var c = await Cenario.CriarAsync();
        await c.DespesaAsync(Joao, "100", Joao);

        await c.Como(Lucas).TransferirAsync(c.Id, TipoDeOperacao.Acerto, Lucas, Joao, "25", null, null, TestContext.Current.CancellationToken);
        Assert.Equal([50m, -25m, 0m, -25m], await c.SaldosAsync());
        var acerto = c.R.Operacoes.Last().Id;
        await c.Como(Joao).EstornarAsync(c.Id, acerto, "não recebi", TestContext.Current.CancellationToken);
        Assert.Equal([75m, -25m, -25m, -25m], await c.SaldosAsync());
        await c.Como(Joao).TransferirAsync(c.Id, TipoDeOperacao.Ajuste, Rafael, Pedro, "10", "bebida extra", null, TestContext.Current.CancellationToken);
        Assert.Equal([75m, -15m, -25m, -35m], await c.SaldosAsync());

        var linha = c.R.Lancamentos.Last(l => l.L.PessoaId == Rafael).L;
        Assert.Equal((-25m, -10m, -35m), (linha.SaldoAnterior, linha.Variacao, linha.SaldoDepois));
    }

    [Fact]
    public async Task Ajuste_e_estorno_exigem_justificativa_e_membros_validos()
    {
        var c = await Cenario.CriarAsync();

        Assert.Equal("Justificativa", (await Assert.ThrowsAsync<EntradaInvalidaException>(
            () => c.Como(Joao).TransferirAsync(c.Id, TipoDeOperacao.Ajuste, Joao, Pedro, "1", " ", null, TestContext.Current.CancellationToken))).Campo);
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Como(Joao).TransferirAsync(c.Id, TipoDeOperacao.Acerto, Joao, Joao, "1", null, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Como(Joao).TransferirAsync(c.Id, TipoDeOperacao.Acerto, Joao, Fora, "1", null, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.DespesaAsync(Joao, "10", Fora));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.DespesaAsync(Joao, "10", Joao, [Fora]));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.DespesaAsync(Joao, "10.001", Joao));
        Assert.Empty(c.R.Operacoes);
    }

    [Fact]
    public async Task Quem_nao_e_membro_nao_ve_nem_lanca()
    {
        var c = await Cenario.CriarAsync();

        await Assert.ThrowsAsync<RatsNaoEncontradoException>(() => c.Como(Fora).ObterAsync(c.Id, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<RatsNaoEncontradoException>(() => c.DespesaAsync(Fora, "10", Joao));
        await Assert.ThrowsAsync<RatsNaoEncontradoException>(() => c.Como(Fora).ConvidarAsync(c.Id, "pedro@exemplo.com", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Convite_so_para_conta_existente_e_sem_repetir()
    {
        var c = await Cenario.CriarAsync();

        await Assert.ThrowsAsync<UsuarioNaoCadastradoException>(() => c.Como(Joao).ConvidarAsync(c.Id, "ninguem@exemplo.com", TestContext.Current.CancellationToken));
        Assert.Equal("ja_convidado", (await Assert.ThrowsAsync<OperacaoRecusadaException>(
            () => c.Como(Joao).ConvidarAsync(c.Id, "pedro@exemplo.com", TestContext.Current.CancellationToken))).Codigo);
    }


    [Fact]
    public async Task Permissoes_no_modo_todos_registram()
    {
        var c = await Cenario.CriarAsync();
        var ct = TestContext.Current.CancellationToken;
        await c.DespesaAsync(Pedro, "40", Pedro);
        var dePedro = c.R.Operacoes.Single().Id;

        // Cada um lança o que ele mesmo pagou; ajuste é só do criador; alterar é do autor ou do criador.
        await RecusadaAsync(() => c.DespesaAsync(Lucas, "10", Pedro));
        await RecusadaAsync(() => c.Como(Lucas).EstornarAsync(c.Id, dePedro, "x", ct));
        await RecusadaAsync(() => c.Como(Lucas).TransferirAsync(c.Id, TipoDeOperacao.Acerto, Pedro, Lucas, "5", null, null, ct));
        await RecusadaAsync(() => c.Como(Pedro).TransferirAsync(c.Id, TipoDeOperacao.Ajuste, Lucas, Pedro, "5", "x", null, ct));
        await c.Como(Joao).EstornarAsync(c.Id, dePedro, "lançado errado", ct);

        Assert.Equal([0m, 0m, 0m, 0m], await c.SaldosAsync());
    }

    private static async Task RecusadaAsync(Func<Task> acao) =>
        Assert.Equal("sem_permissao", (await Assert.ThrowsAsync<OperacaoRecusadaException>(acao)).Codigo);
}
