using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Perfis;
using Waca.Application.Tests.Convites;
using Waca.Application.Tests.Pagamentos;
using Waca.Application.Tests.Perfis;
using Waca.Application.Tests.Vaquinhas;
using Waca.Application.Waquinhas;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Waquinhas;

internal sealed class RepositorioDeWaquinhasFalso : IRepositorioWaquinhas
{
    public Dictionary<Guid, DetalhesDaWaquinha> Detalhes { get; } = [];

    public Dictionary<Guid, Foto> Imagens { get; } = [];

    public Dictionary<Guid, List<Membro>> Membros { get; } = [];

    public Task<DetalhesDaWaquinha> ObterDetalhesAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Detalhes.GetValueOrDefault(id, new DetalhesDaWaquinha(null, null)));

    public Task SalvarDescricaoAsync(Guid id, string? descricao, CancellationToken ct)
    {
        Detalhes[id] = new DetalhesDaWaquinha(descricao, Imagens.GetValueOrDefault(id)?.Tipo);
        return Task.CompletedTask;
    }

    public Task SalvarImagemAsync(Guid id, Foto? imagem, CancellationToken ct)
    {
        if (imagem is null)
        {
            Imagens.Remove(id);
        }
        else
        {
            Imagens[id] = imagem;
        }

        return Task.CompletedTask;
    }

    public Task<Foto?> ObterImagemAsync(Guid id, CancellationToken ct) => Task.FromResult(Imagens.GetValueOrDefault(id));

    public Task<IReadOnlyList<Membro>> ListarMembrosAsync(Guid id, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Membro>>(Membros.GetValueOrDefault(id) ?? []);
}

public class WaquinhasTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Fora = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c05");
    private static readonly Guid Id = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b8001");
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioDeConvitesFalso Convites { get; } = new();

        public RepositorioFinanceiroFalso Financeiro { get; } = new();

        public RepositorioDeWaquinhasFalso Waquinhas { get; } = new();

        public RepositorioDePerfisFalso Perfis { get; } = new();

        public Cenario()
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(Id, "Viagem", Ana, Agora));
            Waquinhas.Membros[Id] = [new Membro(Ana, null, true), new Membro(Davi, "Davi do convite", false)];
            var participacao = new Participacao(Guid.NewGuid(), Id, Davi, ValorMonetario.Criar(100m));
            var pago = participacao.DeclararPagamento(Guid.NewGuid(), ValorMonetario.Criar(40m), Davi, Agora);
            participacao.ConfirmarPagamento(pago.Id, Ana, Agora);
            Financeiro.Itens.Add((participacao, "Davi do convite"));
        }

        public WaquinhasCasosDeUso Como(Guid pessoa) =>
            new(new AtorFixo(pessoa), Vaquinhas, Convites, Financeiro, Waquinhas, Perfis);
    }

    [Fact]
    public async Task Organizador_ve_os_totais_sem_saldo_proprio()
    {
        var cartao = Assert.Single(await new Cenario().Como(Ana).ListarAsync(CancellationToken.None));

        Assert.True(cartao.SouOrganizador);
        // O criador conta como participante mesmo sem cota própria; os totais não mudam por isso.
        Assert.Equal((40m, 100m, 2, SituacaoDaWaquinha.EmAndamento), (cartao.Arrecadado, cartao.TotalCombinado, cartao.Participantes, cartao.Situacao));
        Assert.Null(cartao.MinhaCota);
        Assert.Null(cartao.APagar);
    }

    [Theory]
    [InlineData(0, 0, 0, SituacaoDaWaquinha.SemParticipantes)]
    [InlineData(2, 10, 20, SituacaoDaWaquinha.EmAndamento)]
    [InlineData(2, 20, 20, SituacaoDaWaquinha.Quitada)]
    public void Situacao_e_derivada(int participantes, int arrecadado, int combinado, string esperado) =>
        Assert.Equal(esperado, SituacaoDaWaquinha.De(participantes, arrecadado, combinado));

    [Fact]
    public async Task Membros_mostram_nome_do_perfil_ou_do_convite_e_chaves_pix()
    {
        var c = new Cenario();
        c.Perfis.Dados[Ana] = new DadosDoPerfil("Ana Souza", null, null, null);
        c.Perfis.Chaves.Add((Ana, new ChavePixDoPerfil(Guid.NewGuid(), Waca.Domain.Perfis.TipoDeChavePix.Email, "ana@exemplo.com")));

        var membros = await c.Como(Davi).ListarMembrosAsync(Id, CancellationToken.None);

        Assert.Equal(["Ana Souza", "Davi do convite"], membros.Select(m => m.Nome));
        Assert.True(membros[1].SouEu);
        Assert.Equal("ana@exemplo.com", Assert.Single(membros[0].ChavesPix).Valor);
    }

    [Fact]
    public async Task Quem_nao_e_membro_nao_acessa_nada()
    {
        var c = new Cenario();
        var caso = c.Como(Fora);

        Assert.Empty(await caso.ListarAsync(CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.ListarMembrosAsync(Id, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.ObterImagemAsync(Id, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.ObterFotoDeMembroAsync(Id, Ana, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.DefinirDescricaoAsync(Id, "x", CancellationToken.None));
    }

    [Fact]
    public async Task So_o_organizador_edita_descricao_e_imagem()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => c.Como(Davi).DefinirDescricaoAsync(Id, "x", CancellationToken.None));
        await c.Como(Ana).DefinirDescricaoAsync(Id, "  Praia em janeiro  ", CancellationToken.None);
        Assert.Equal("Praia em janeiro", c.Waquinhas.Detalhes[Id].Descricao);
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Como(Ana).DefinirDescricaoAsync(Id, new string('a', 501), CancellationToken.None));
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => c.Como(Ana).DefinirImagemAsync(Id, "<svg/>"u8.ToArray(), false, CancellationToken.None));
        Assert.Empty(c.Waquinhas.Imagens);
    }

    [Fact]
    public async Task Foto_de_quem_nao_e_do_grupo_nao_e_servida()
    {
        var c = new Cenario();
        c.Perfis.Fotos[Fora] = new Foto([1], "image/png");

        Assert.Null(await c.Como(Davi).ObterFotoDeMembroAsync(Id, Fora, CancellationToken.None));
    }

    private sealed class Contas(params string[] existentes) : IConsultaDeContas
    {
        public Task<bool> ExisteContaAtivaAsync(string email, CancellationToken ct) => Task.FromResult(existentes.Contains(email));
    }

    private sealed class Sequencial : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    [Fact]
    public async Task Convite_so_para_conta_existente_e_sem_consulta_configurada_nao_libera()
    {
        var c = new Cenario();
        var comando = new ConvidarParticipanteComando(Id, "Eva", "EVA@exemplo.com", "10");
        ConvidarParticipante Caso(IConsultaDeContas? contas) =>
            new(new AtorFixo(Ana), c.Vaquinhas, c.Convites, new Sequencial(), new RelogioFixo(Agora), new OpcoesDeConvites(), contas);

        await Assert.ThrowsAsync<UsuarioNaoCadastradoException>(() => Caso(new Contas()).ExecutarAsync(comando, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Caso(null).ExecutarAsync(comando, CancellationToken.None));
        Assert.Empty(c.Convites.Convites);
        await Caso(new Contas("eva@exemplo.com")).ExecutarAsync(comando, CancellationToken.None);
        Assert.Single(c.Convites.Convites);
    }
}
