using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.Convites;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Convites;

public class ConvitesTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Bruno = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c02");
    private static readonly Guid IdDaVaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0f01");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioDeConvitesFalso Convites { get; } = new();

        public RelogioDeAvanco Relogio { get; } = new(Agora);

        public Cenario()
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(IdDaVaquinha, "Viagem", Ana, Agora));
        }

        public ConvidarParticipante Convidar(Guid ator, params Guid[] ids) =>
            new(new AtorFixo(ator), Vaquinhas, Convites, new GeradorFixo(ids.Length == 0 ? [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()] : ids), Relogio, new OpcoesDeConvites { ExigirContaExistente = false });

        public ListarConvitesDaVaquinha Listar(Guid ator) => new(new AtorFixo(ator), Vaquinhas, Convites, Relogio);

        public RevogarConvite Revogar(Guid ator) => new(new AtorFixo(ator), Vaquinhas, Convites, Relogio);
    }

    private sealed class RelogioDeAvanco(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset _agora = inicio;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan intervalo) => _agora += intervalo;
    }

    private static ConvidarParticipanteComando Pedido(string? cota = "120.00", string? email = "davi@exemplo.com", string? nome = "Davi") =>
        new(IdDaVaquinha, nome, email, cota);

    [Fact]
    public async Task Organizador_emite_convite_pendente_sem_alterar_a_vaquinha()
    {
        var c = new Cenario();

        var convite = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);

        Assert.Equal(EstadoDoConvite.Pendente, convite.Estado);
        Assert.Equal(120m, convite.Cota);
        Assert.Equal(Agora.AddDays(7), convite.ExpiraEm);
        Assert.Single(c.Convites.Convites);
    }

    [Fact]
    public async Task Quem_nao_e_o_organizador_recebe_o_mesmo_erro_de_vaquinha_inexistente()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Convidar(Bruno).ExecutarAsync(Pedido(), CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(
            () => c.Convidar(Ana).ExecutarAsync(Pedido() with { VaquinhaId = Guid.NewGuid() }, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Listar(Bruno).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        Assert.Empty(c.Convites.Convites);
    }

    [Fact]
    public async Task Sem_ator_nada_e_gravado()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(
            () => new ConvidarParticipante(new AtorFixo(null), c.Vaquinhas, c.Convites, new GeradorFixo(Guid.NewGuid()), c.Relogio, new OpcoesDeConvites { ExigirContaExistente = false })
                .ExecutarAsync(Pedido(), CancellationToken.None));
        Assert.Empty(c.Convites.Convites);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5.00")]
    [InlineData("10.001")]
    [InlineData("10000.01")]
    [InlineData("1,50")]
    [InlineData("1e2")]
    public async Task Cota_invalida_e_recusada(string? cota)
    {
        var c = new Cenario();

        var erro = await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Convidar(Ana).ExecutarAsync(Pedido(cota), CancellationToken.None));

        Assert.Equal("Cota", erro.Campo);
        Assert.Empty(c.Convites.Convites);
    }

    [Theory]
    [InlineData("10000.00")]
    [InlineData("0.01")]
    [InlineData("150")]
    public async Task Cotas_validas_no_limite_sao_aceitas(string cota)
    {
        var c = new Cenario();

        await c.Convidar(Ana).ExecutarAsync(Pedido(cota), CancellationToken.None);

        Assert.Single(c.Convites.Convites);
    }

    [Fact]
    public async Task Nome_e_email_invalidos_indicam_o_campo()
    {
        var c = new Cenario();

        Assert.Equal("Nome", (await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Convidar(Ana).ExecutarAsync(Pedido(nome: " "), CancellationToken.None))).Campo);
        Assert.Equal("Email", (await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Convidar(Ana).ExecutarAsync(Pedido(email: "x"), CancellationToken.None))).Campo);
        Assert.Equal("Nome", (await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Convidar(Ana).ExecutarAsync(Pedido(nome: null), CancellationToken.None))).Campo);
    }

    [Fact]
    public async Task Segundo_convite_pendente_para_o_mesmo_email_e_conflito_mesmo_com_caixa_diferente()
    {
        var c = new Cenario();
        await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);

        await Assert.ThrowsAsync<ConvitePendenteExistenteException>(
            () => c.Convidar(Ana).ExecutarAsync(Pedido(email: "DAVI@exemplo.com"), CancellationToken.None));

        Assert.Single(c.Convites.Convites);
    }

    [Fact]
    public async Task Depois_de_revogado_ou_expirado_o_mesmo_email_pode_ser_convidado_de_novo()
    {
        var c = new Cenario();
        var primeiro = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);
        await c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, primeiro.Id, CancellationToken.None);

        var segundo = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);
        c.Relogio.Avancar(TimeSpan.FromDays(8));
        var terceiro = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);

        Assert.Equal(3, c.Convites.Convites.Count);
        Assert.NotEqual(segundo.Id, terceiro.Id);
    }

    [Fact]
    public async Task Listagem_mostra_o_estado_no_instante_atual()
    {
        var c = new Cenario();
        var ativo = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);
        var revogado = await c.Convidar(Ana).ExecutarAsync(Pedido(email: "b@exemplo.com"), CancellationToken.None);
        await c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, revogado.Id, CancellationToken.None);
        c.Relogio.Avancar(TimeSpan.FromDays(8));

        var lista = await c.Listar(Ana).ExecutarAsync(IdDaVaquinha, CancellationToken.None);

        Assert.Equal(EstadoDoConvite.Expirado, lista.Single(i => i.Id == ativo.Id).Estado);
        Assert.Equal(EstadoDoConvite.Revogado, lista.Single(i => i.Id == revogado.Id).Estado);
    }

    [Fact]
    public async Task Revogar_e_idempotente_mas_convite_expirado_nao_pode_ser_revogado()
    {
        var c = new Cenario();
        var convite = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);

        await c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, convite.Id, CancellationToken.None);
        await c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, convite.Id, CancellationToken.None);
        var segundo = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);
        c.Relogio.Avancar(TimeSpan.FromDays(8));

        await Assert.ThrowsAsync<ConviteExpiradoException>(() => c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, segundo.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Revogar_convite_inexistente_ou_de_outra_pessoa_nao_encontra()
    {
        var c = new Cenario();
        var convite = await c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None);

        await Assert.ThrowsAsync<ConviteNaoEncontradoException>(() => c.Revogar(Ana).ExecutarAsync(IdDaVaquinha, Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Revogar(Bruno).ExecutarAsync(IdDaVaquinha, convite.Id, CancellationToken.None));
        Assert.Null(c.Convites.Convites.Single().RevogadoEm);
    }

    [Fact]
    public async Task Falha_do_repositorio_vira_FalhaNoRepositorio()
    {
        var c = new Cenario();
        c.Convites.Falha = new InvalidOperationException("detalhe interno");

        await Assert.ThrowsAsync<FalhaNoRepositorioException>(() => c.Convidar(Ana).ExecutarAsync(Pedido(), CancellationToken.None));
    }
}
