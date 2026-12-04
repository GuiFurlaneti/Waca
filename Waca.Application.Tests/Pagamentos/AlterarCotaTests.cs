using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Pagamentos;

public class AlterarCotaTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Eva = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c04");
    private static readonly Guid IdDaVaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b6001");
    private static readonly Guid PartDavi = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b6002");
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private sealed class Sequencial : IGeradorDeIdentificadores
    {
        private int _n;

        public Guid NovoId() => Guid.Parse($"019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b7{++_n:000}");
    }

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioFinanceiroFalso Financeiro { get; } = new();

        public Cenario()
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(IdDaVaquinha, "Viagem", Ana, Agora));
            Financeiro.Itens.Add((new Participacao(PartDavi, IdDaVaquinha, Davi, ValorMonetario.Criar(100m)), "Davi"));
        }

        public AlterarCotaDoParticipante Alterar(Guid ator) =>
            new(new AtorFixo(ator), Vaquinhas, Financeiro, _gerador, new RelogioFixo(Agora), new OpcoesDeConvites { ExigirContaExistente = false });

        private readonly Sequencial _gerador = new();

        public Participacao Participacao => Financeiro.Itens[0].Participacao;
    }

    [Fact]
    public async Task Altera_a_cota_e_registra_o_historico()
    {
        var c = new Cenario();

        var r = await c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, "150.00", CancellationToken.None);

        Assert.Equal(new CotaAlterada(true, 100m, 150m), r);
        Assert.Equal(150m, c.Participacao.Cota.Valor);
        var historico = Assert.Single(c.Participacao.AlteracoesCota);
        Assert.Equal((100m, 150m, Ana), (historico.ValorAnterior.Valor, historico.NovoValor.Valor, historico.AlteradoPor));
    }

    [Theory]
    [InlineData("100")]
    [InlineData("100.00")]
    [InlineData("100.000")]
    public async Task Mesmo_valor_nao_gera_alteracao(string igual)
    {
        var c = new Cenario();

        // Zeros extras são equivalentes (100, 100.00 e 100.000): continua sendo o mesmo valor.
        var r = await c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, igual, CancellationToken.None);

        Assert.False(r.Alterada);
        Assert.Empty(c.Participacao.AlteracoesCota);
        Assert.Equal(100m, c.Participacao.Cota.Valor);
    }

    [Fact]
    public async Task Nao_reduz_abaixo_do_comprometido_e_aceita_no_limite()
    {
        var c = new Cenario();
        var pagamento = c.Participacao.DeclararPagamento(Guid.NewGuid(), ValorMonetario.Criar(70m), Davi, Agora);
        c.Participacao.ConfirmarPagamento(pagamento.Id, Ana, Agora);
        c.Participacao.DeclararPagamento(Guid.NewGuid(), ValorMonetario.Criar(20m), Davi, Agora);

        await Assert.ThrowsAsync<CotaAbaixoDoComprometidoException>(() => c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, "89.99", CancellationToken.None));
        var r = await c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, "90.00", CancellationToken.None);

        Assert.Equal((true, 90m), (r.Alterada, c.Participacao.Cota.Valor));
        Assert.Equal(0m, c.Participacao.Disponivel.Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData("10.001")]
    [InlineData("10000.01")]
    [InlineData("1,5")]
    public async Task Cota_invalida_e_recusada_sem_gravar(string? cota)
    {
        var c = new Cenario();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, cota, CancellationToken.None));

        Assert.Equal("Cota", erro.Campo);
        Assert.Equal(100m, c.Participacao.Cota.Valor);
    }

    [Fact]
    public async Task Somente_o_organizador_altera_e_participante_inexistente_nao_e_encontrado()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Alterar(Davi).ExecutarAsync(IdDaVaquinha, PartDavi, "10", CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Alterar(Eva).ExecutarAsync(IdDaVaquinha, PartDavi, "10", CancellationToken.None));
        await Assert.ThrowsAsync<ParticipanteNaoEncontradoException>(() => c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, Guid.NewGuid(), "10", CancellationToken.None));
        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => c.Alterar(Guid.Empty).ExecutarAsync(IdDaVaquinha, PartDavi, "10", CancellationToken.None));
        Assert.Equal(100m, c.Participacao.Cota.Valor);
    }

    [Fact]
    public async Task Alteracoes_em_sequencia_formam_um_historico_encadeado_que_aparece_no_historico()
    {
        var c = new Cenario();
        await c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, "120.00", CancellationToken.None);
        await c.Alterar(Ana).ExecutarAsync(IdDaVaquinha, PartDavi, "90.00", CancellationToken.None);

        var todos = await new ListarHistoricoDaVaquinha(new AtorFixo(Ana), c.Vaquinhas, new Waca.Application.Tests.Convites.RepositorioDeConvitesFalso(), c.Financeiro)
            .ExecutarAsync(IdDaVaquinha, CancellationToken.None);
        var eventos = todos.Where(e => e.Tipo == TipoDeEvento.CotaAlterada).OrderBy(e => e.Quando).ToArray();

        Assert.Equal([(100m, 120m), (120m, 90m)], eventos.Select(e => (e.ValorAnterior!.Value, e.Valor!.Value)));
    }
}
