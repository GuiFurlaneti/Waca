using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Convites;

public class ConvidadoTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Eva = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c04");
    private static readonly Guid IdDaVaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b1001");
    private static readonly Guid IdDoConvite = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b1002");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class Relogio(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset _agora = inicio;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan t) => _agora += t;
    }

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioDeConvitesFalso Repositorio { get; } = new();

        public Relogio Tempo { get; } = new(Agora);

        public Cenario()
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(IdDaVaquinha, "Viagem", Ana, Agora));
            Repositorio.NomesDasVaquinhas[IdDaVaquinha] = "Viagem";
            Repositorio.Convites.Add(Convite.Emitir(IdDoConvite, IdDaVaquinha, "Davi", "davi@exemplo.com", ValorMonetario.Criar(120m), Agora, TimeSpan.FromDays(7)));
        }

        public ListarConvitesRecebidos Listar(Guid? pessoa, string? email) => new(new AtorFixo(pessoa, email), Repositorio, Tempo);

        public AceitarConvite Aceitar(Guid? pessoa, string? email) => new(new AtorFixo(pessoa, email), Repositorio, Vaquinhas, Tempo);

        public RecusarConvite Recusar(Guid? pessoa, string? email) => new(new AtorFixo(pessoa, email), Repositorio, Tempo);
    }

    [Fact]
    public async Task Convidado_ve_so_os_convites_pendentes_do_proprio_email()
    {
        var c = new Cenario();
        c.Repositorio.Convites.Add(Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Eva", "eva@exemplo.com", ValorMonetario.Criar(50m), Agora, TimeSpan.FromDays(7)));

        var davi = await c.Listar(Davi, "Davi@Exemplo.com").ExecutarAsync(CancellationToken.None);
        var eva = await c.Listar(Eva, "eva@exemplo.com").ExecutarAsync(CancellationToken.None);
        var ninguem = await c.Listar(Guid.NewGuid(), "outro@exemplo.com").ExecutarAsync(CancellationToken.None);

        Assert.Equal(new ConviteRecebidoResumo(IdDoConvite, "Viagem", 120m, Agora.AddDays(7)), Assert.Single(davi));
        Assert.Equal(50m, Assert.Single(eva).Cota);
        Assert.Empty(ninguem);
    }

    [Fact]
    public async Task Convites_nao_pendentes_nao_aparecem()
    {
        var c = new Cenario();
        c.Tempo.Avancar(TimeSpan.FromDays(8));

        Assert.Empty(await c.Listar(Davi, "davi@exemplo.com").ExecutarAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(null, "davi@exemplo.com")]
    [InlineData("pessoa", null)]
    [InlineData("pessoa", "invalido")]
    public async Task Sem_ator_ou_email_valido_nada_e_consultado(string? pessoa, string? email)
    {
        var c = new Cenario();
        Guid? id = pessoa is null ? null : Davi;

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => c.Listar(id, email).ExecutarAsync(CancellationToken.None));
        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => c.Aceitar(id, email).ExecutarAsync(IdDoConvite, CancellationToken.None));
    }

    [Fact]
    public async Task Aceitar_cria_a_participacao_com_a_cota_do_convite()
    {
        var c = new Cenario();

        var participacao = await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        Assert.Equal(new ParticipacaoAtivada(IdDaVaquinha, "Viagem", 120m, Agora), participacao);
        Assert.Equal(EstadoDoConvite.Aceito, c.Repositorio.Convites.Single().EstadoEm(Agora));
        Assert.Single(c.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Email_diferente_o_convite_e_inexistente_para_quem_nao_e_o_convidado()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<ConviteNaoEncontradoException>(() => c.Aceitar(Eva, "eva@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));
        await Assert.ThrowsAsync<ConviteNaoEncontradoException>(() => c.Recusar(Eva, "eva@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));
        await Assert.ThrowsAsync<ConviteNaoEncontradoException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Empty(c.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Convite_expirado_ou_revogado_nao_pode_ser_aceito()
    {
        var c = new Cenario();
        c.Tempo.Avancar(TimeSpan.FromDays(8));
        await Assert.ThrowsAsync<ConviteExpiradoException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));

        var d = new Cenario();
        d.Repositorio.Convites[0] = d.Repositorio.Convites[0].Revogar(Agora.AddMinutes(1));
        await Assert.ThrowsAsync<ConviteNaoPendenteException>(() => d.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));

        Assert.Empty(c.Repositorio.Participacoes);
        Assert.Empty(d.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Revogacao_entre_a_leitura_e_a_gravacao_nao_ativa_a_participacao()
    {
        var c = new Cenario();
        c.Repositorio.AntesDeGravar = convite => convite.Revogar(Agora.AddSeconds(1));

        await Assert.ThrowsAsync<ConviteNaoPendenteException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));

        Assert.Empty(c.Repositorio.Participacoes);
        Assert.Equal(EstadoDoConvite.Revogado, c.Repositorio.Convites.Single().EstadoEm(Agora));
    }

    [Fact]
    public async Task Aceitar_duas_vezes_e_recusado_e_nao_duplica_a_participacao()
    {
        var c = new Cenario();
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        await Assert.ThrowsAsync<ConviteNaoPendenteException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));

        Assert.Single(c.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Pessoa_que_ja_participa_nao_aceita_outro_convite_da_mesma_vaquinha()
    {
        var c = new Cenario();
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);
        var segundo = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Davi 2", "davi2@exemplo.com", ValorMonetario.Criar(10m), Agora, TimeSpan.FromDays(7));
        c.Repositorio.Convites.Add(segundo);

        await Assert.ThrowsAsync<ParticipacaoJaExisteException>(() => c.Aceitar(Davi, "davi2@exemplo.com").ExecutarAsync(segundo.Id, CancellationToken.None));

        Assert.Single(c.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Organizador_nao_aceita_convite_da_propria_vaquinha()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<OrganizadorNaoPodeAceitarException>(() => c.Aceitar(Ana, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));

        Assert.Empty(c.Repositorio.Participacoes);
    }

    [Fact]
    public async Task Recusar_encerra_o_convite_sem_participacao_e_nao_pode_ser_repetido()
    {
        var c = new Cenario();

        await c.Recusar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        Assert.Equal(EstadoDoConvite.Recusado, c.Repositorio.Convites.Single().EstadoEm(Agora));
        Assert.Empty(c.Repositorio.Participacoes);
        await Assert.ThrowsAsync<ConviteNaoPendenteException>(() => c.Recusar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));
        await Assert.ThrowsAsync<ConviteNaoPendenteException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));
    }

    [Fact]
    public async Task Organizador_nao_revoga_convite_aceito_ou_recusado()
    {
        var c = new Cenario();
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        await Assert.ThrowsAsync<ConviteNaoPendenteException>(
            () => new RevogarConvite(new AtorFixo(Ana), c.Vaquinhas, c.Repositorio, c.Tempo).ExecutarAsync(IdDaVaquinha, IdDoConvite, CancellationToken.None));
    }

    [Fact]
    public async Task Email_ja_aceito_nao_recebe_novo_convite_na_mesma_vaquinha()
    {
        var c = new Cenario();
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        await Assert.ThrowsAsync<ParticipacaoJaExisteException>(() => new ConvidarParticipante(
            new AtorFixo(Ana), c.Vaquinhas, c.Repositorio, new GeradorFixo(Guid.NewGuid()), c.Tempo, new OpcoesDeConvites { ExigirContaExistente = false })
            .ExecutarAsync(new ConvidarParticipanteComando(IdDaVaquinha, "Davi", "davi@exemplo.com", "10"), CancellationToken.None));
    }

    [Fact]
    public async Task Organizador_ve_os_participantes_e_o_total_combinado_somando_so_os_ativos()
    {
        var c = new Cenario();
        var eva = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Eva", "eva@exemplo.com", ValorMonetario.Criar(80.50m), Agora, TimeSpan.FromDays(7));
        c.Repositorio.Convites.Add(eva);
        c.Repositorio.Convites.Add(Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Pendente", "p@exemplo.com", ValorMonetario.Criar(999m), Agora, TimeSpan.FromDays(7)));
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);
        await c.Aceitar(Eva, "eva@exemplo.com").ExecutarAsync(eva.Id, CancellationToken.None);

        var resultado = await new ListarParticipantesDaVaquinha(new AtorFixo(Ana), c.Vaquinhas, c.Repositorio)
            .ExecutarAsync(IdDaVaquinha, CancellationToken.None);

        Assert.Equal(2, resultado.Itens.Count);
        Assert.Equal(200.50m, resultado.TotalCombinado);
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(
            () => new ListarParticipantesDaVaquinha(new AtorFixo(Davi), c.Vaquinhas, c.Repositorio).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
    }

    [Fact]
    public async Task Minhas_participacoes_mostram_so_as_proprias()
    {
        var c = new Cenario();
        await c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None);

        var deDavi = await new ListarMinhasParticipacoes(new AtorFixo(Davi), c.Repositorio).ExecutarAsync(CancellationToken.None);
        var deEva = await new ListarMinhasParticipacoes(new AtorFixo(Eva), c.Repositorio).ExecutarAsync(CancellationToken.None);

        Assert.Equal(new MinhaParticipacaoResumo(IdDaVaquinha, "Viagem", 120m, Agora), Assert.Single(deDavi));
        Assert.Empty(deEva);
    }

    [Fact]
    public async Task Falha_do_repositorio_vira_FalhaNoRepositorio()
    {
        var c = new Cenario();
        c.Repositorio.Falha = new InvalidOperationException("detalhe interno");

        await Assert.ThrowsAsync<FalhaNoRepositorioException>(() => c.Aceitar(Davi, "davi@exemplo.com").ExecutarAsync(IdDoConvite, CancellationToken.None));
    }
}

public class VisaoDoParticipanteTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Eva = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c04");
    private static readonly Guid Fora = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c05");
    private static readonly Guid IdDaVaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b2001");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static async Task<RepositorioDeConvitesFalso> ComDoisParticipantesAsync()
    {
        var repositorio = new RepositorioDeConvitesFalso();
        repositorio.NomesDasVaquinhas[IdDaVaquinha] = "Viagem";
        var vaquinhas = new Waca.Application.Tests.Vaquinhas.RepositorioFalso();
        vaquinhas.Gravadas.Add(new Vaquinha(IdDaVaquinha, "Viagem", Ana, Agora));
        var relogio = new Waca.Application.Tests.Vaquinhas.RelogioFixo(Agora);
        foreach (var (pessoa, email, nome, cota) in new[] { (Davi, "davi@exemplo.com", "Davi", 100m), (Eva, "eva@exemplo.com", "Eva Reservada", 40.5m) })
        {
            var convite = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, nome, email, ValorMonetario.Criar(cota), Agora, TimeSpan.FromDays(7));
            repositorio.Convites.Add(convite);
            await new AceitarConvite(new AtorFixo(pessoa, email), repositorio, vaquinhas, relogio).ExecutarAsync(convite.Id, CancellationToken.None);
        }

        return repositorio;
    }

    [Fact]
    public async Task Participante_ve_a_propria_cota_o_total_do_grupo_e_so_os_nomes()
    {
        var repositorio = await ComDoisParticipantesAsync();

        var visao = await new ConsultarParticipacao(new AtorFixo(Davi), repositorio).ExecutarAsync(IdDaVaquinha, CancellationToken.None);

        Assert.Equal(("Viagem", 100m, 140.5m), (visao.NomeDaVaquinha, visao.MinhaCota, visao.TotalCombinado));
        Assert.Equal(["Davi", "Eva Reservada"], visao.NomesDosParticipantes);
        // O tipo de resposta não tem campo algum para cota, e-mail ou pagamento de terceiros.
        Assert.DoesNotContain(typeof(VisaoDoParticipante).GetProperties(), p => p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Quem_nao_participa_recebe_o_mesmo_erro_de_vaquinha_inexistente()
    {
        var repositorio = await ComDoisParticipantesAsync();
        var caso = new ConsultarParticipacao(new AtorFixo(Fora), repositorio);

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => caso.ExecutarAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(
            () => new ConsultarParticipacao(new AtorFixo(Ana), repositorio).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
    }

    [Fact]
    public async Task Sem_ator_lanca()
    {
        var repositorio = await ComDoisParticipantesAsync();

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(
            () => new ConsultarParticipacao(new AtorFixo(null), repositorio).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
    }
}
