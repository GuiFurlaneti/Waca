using Waca.Application.Acertos;
using Waca.Application.Comum;
using Waca.Application.Tests.Acertos;
using Waca.Application.Pagamentos;
using Waca.Application.Painel;
using Waca.Application.Rats;
using Waca.Application.Tests.Convites;
using Waca.Application.Tests.Pagamentos;
using Waca.Application.Tests.Perfis;
using Waca.Application.Tests.Rats;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Xunit;

namespace Waca.Application.Tests.Painel;

public class PainelTests
{
    private static readonly Guid Eu = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Outro = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Vaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b9001");
    private static readonly DateTimeOffset Dia1 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class Gerador : IGeradorDeIdentificadores
    {
        public Guid NovoId() => Guid.NewGuid();
    }

    private static async Task<(ConsultarPainel Painel, Guid Rats)> CenarioAsync(TotaisDeAcertos? totais = null)
    {
        var convites = new RepositorioDeConvitesFalso();
        convites.NomesDasVaquinhas[Vaquinha] = "Praia";
        var convite = Convite.Emitir(Guid.NewGuid(), Vaquinha, "Eu", "eu@exemplo.com", ValorMonetario.Criar(100m), Dia1, TimeSpan.FromDays(7)).Aceitar(Dia1);
        convites.Convites.Add(convite);
        convites.Participacoes.Add((convite.Id, Eu, Dia1));

        // Cota 100, alterada para 120; 50 lançados: devo 70.
        var participacao = new Participacao(Guid.NewGuid(), Vaquinha, Eu, ValorMonetario.Criar(100m));
        participacao.AlterarCota(Guid.NewGuid(), ValorMonetario.Criar(120m), Outro, Dia1.AddDays(1));
        var financeiro = new RepositorioFinanceiroFalso();
        financeiro.Itens.Add((participacao, "Eu"));
        await financeiro.LancarAsync(new NovoRegistro(Guid.NewGuid(), participacao.Id, ValorMonetario.Criar(50m), "Hotel", new DateOnly(2026, 12, 3), "lazer", Eu, Dia1.AddDays(2), null, null), TestContext.Current.CancellationToken);

        // Rats a dois: paguei 100, meu saldo +50.
        var rats = new RepositorioDeRatsFalso();
        var casos = new RatsCasosDeUso(new AtorFixo(Eu, "eu@exemplo.com"), rats, rats, new RepositorioDePerfisFalso(), new Gerador(), new RelogioFixo(Dia1.AddDays(3)));
        var id = await casos.CriarAsync("Amigos", null, TestContext.Current.CancellationToken);
        rats.Membros.Add((id, Outro));
        await casos.RegistrarDespesaAsync(id, new DadosDaDespesa("Pizza", "100", Eu, new DateOnly(2026, 12, 4), [Eu, Outro], null, "alimento"), null, TestContext.Current.CancellationToken);

        var acertos = new RepositorioDeAcertosFalso { Totais = totais ?? new(0m, 0m) };
        return (new ConsultarPainel(new AtorFixo(Eu), convites, financeiro, financeiro, rats, acertos, new RelogioFixo(Dia1.AddDays(5))), id);
    }

    [Fact]
    public async Task Consolida_a_receber_a_pagar_pago_gastos_e_categorias()
    {
        var (painel, _) = await CenarioAsync();

        var p = await painel.ExecutarAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal((-20m, 50m, 70m, 150m), (p.Saldo, p.AReceber, p.APagar, p.Pago));
        Assert.Equal([50m, 50m], p.Grupos.Select(g => g.Gasto));
        Assert.Equal([("alimento", 50m), ("lazer", 50m)], p.Categorias.Select(c => (c.Categoria, c.Valor)));
    }

    [Fact]
    public async Task Evolucao_acumulada_fecha_com_o_saldo_atual()
    {
        var (painel, _) = await CenarioAsync();

        var p = await painel.ExecutarAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal([-100m, -120m, -70m, -20m], p.Evolucao.Select(e => e.Saldo));
        Assert.Equal(p.Saldo, p.Evolucao[^1].Saldo);
        Assert.Equal(p.Saldo, p.Movimentos.Sum(m => m.Efeito));
    }

    [Fact]
    public async Task Acertos_entram_nos_valores_em_aberto_como_origem_propria()
    {
        var (painel, rats) = await CenarioAsync(new TotaisDeAcertos(30m, 5m));
        var ct = TestContext.Current.CancellationToken;

        var tudo = await painel.ExecutarAsync(null, ct);
        var soAcertos = await painel.ExecutarAsync(null, ct, "acertos");
        var umGrupo = await painel.ExecutarAsync(rats, ct);

        Assert.Equal((5m, 80m, 75m, 150m), (tudo.Saldo, tudo.AReceber, tudo.APagar, tudo.Pago));
        Assert.Equal([("waquinhas", 0m, 70m), ("rats", 50m, 0m), ("acertos", 30m, 5m)], tudo.Origens.Select(o => (o.Origem, o.AReceber, o.APagar)));
        Assert.Equal((25m, 30m, 5m, 0m), (soAcertos.Saldo, soAcertos.AReceber, soAcertos.APagar, soAcertos.Pago));
        Assert.Empty(soAcertos.Categorias);
        Assert.Equal(50m, umGrupo.Saldo);
        await Assert.ThrowsAsync<EntradaInvalidaException>(() => painel.ExecutarAsync(null, ct, "nada"));
    }

    [Fact]
    public async Task Filtro_por_grupo_mostra_so_ele_e_grupo_alheio_nao_existe()
    {
        var (painel, rats) = await CenarioAsync();

        var so = await painel.ExecutarAsync(rats, TestContext.Current.CancellationToken);

        Assert.Equal((50m, 50m, 0m), (so.Saldo, so.AReceber, so.APagar));
        Assert.Single(so.Grupos);
        Assert.Equal(2, so.TodosOsGrupos.Count);
        await Assert.ThrowsAsync<RatsNaoEncontradoException>(() => painel.ExecutarAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }
}

public class CalendarioTests
{
    [Fact]
    public void Madrugada_em_UTC_ainda_e_o_dia_anterior_em_Brasilia() =>
        Assert.Equal(new DateOnly(2026, 12, 2), Waca.Application.Comum.Calendario.Dia(new DateTimeOffset(2026, 12, 3, 1, 44, 0, TimeSpan.Zero)));
}
