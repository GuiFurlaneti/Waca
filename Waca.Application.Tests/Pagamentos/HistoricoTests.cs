using Waca.Application.Comum;
using Waca.Application.Convites;
using Waca.Application.Pagamentos;
using Waca.Application.Tests.Convites;
using Waca.Application.Tests.Vaquinhas;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Pagamentos;

public class HistoricoTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Davi = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c03");
    private static readonly Guid Eva = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c04");
    private static readonly Guid Fora = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c05");
    private static readonly Guid IdDaVaquinha = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b5001");
    private static readonly DateTimeOffset T0 = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private sealed class Cenario
    {
        public RepositorioFalso Vaquinhas { get; } = new();

        public RepositorioDeConvitesFalso Convites { get; } = new();

        public RepositorioFinanceiroFalso Financeiro { get; } = new();

        public Cenario()
        {
            Vaquinhas.Gravadas.Add(new Vaquinha(IdDaVaquinha, "Viagem", Ana, T0));
            Convites.NomesDasVaquinhas[IdDaVaquinha] = "Viagem";

            var daDavi = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Davi", "davi@exemplo.com", ValorMonetario.Criar(100m), T0, TimeSpan.FromDays(7)).Aceitar(T0.AddMinutes(10));
            var daEva = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Eva", "eva@exemplo.com", ValorMonetario.Criar(50m), T0.AddMinutes(1), TimeSpan.FromDays(7)).Recusar(T0.AddMinutes(20));
            var revogado = Convite.Emitir(Guid.NewGuid(), IdDaVaquinha, "Revogado", "r@exemplo.com", ValorMonetario.Criar(10m), T0.AddMinutes(2), TimeSpan.FromDays(7)).Revogar(T0.AddMinutes(30));
            Convites.Convites.AddRange([daDavi, daEva, revogado]);
            Convites.Participacoes.Add((daDavi.Id, Davi, T0.AddMinutes(10)));

            var participacao = new Participacao(Guid.NewGuid(), IdDaVaquinha, Davi, ValorMonetario.Criar(100m));
            participacao.DeclararPagamento(Guid.NewGuid(), ValorMonetario.Criar(30m), Davi, T0.AddHours(1));
            var recusado = participacao.DeclararPagamento(Guid.NewGuid(), ValorMonetario.Criar(20m), Davi, T0.AddHours(2));
            var confirmado = participacao.Pagamentos[0];
            participacao.ConfirmarPagamento(confirmado.Id, Ana, T0.AddHours(3));
            participacao.RejeitarPagamento(recusado.Id, Ana, "Nao recebi", T0.AddHours(4));
            Financeiro.Itens.Add((participacao, "Davi"));
        }
    }

    [Fact]
    public async Task Organizador_ve_convites_e_pagamentos_do_mais_recente_para_o_mais_antigo()
    {
        var c = new Cenario();

        var eventos = await new ListarHistoricoDaVaquinha(new AtorFixo(Ana), c.Vaquinhas, c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None);

        Assert.Equal(
            [
                TipoDeEvento.PagamentoRecusado,
                TipoDeEvento.PagamentoConfirmado,
                TipoDeEvento.PagamentoDeclarado,
                TipoDeEvento.PagamentoDeclarado,
                TipoDeEvento.ConviteRevogado,
                TipoDeEvento.ConviteRecusado,
                TipoDeEvento.ConviteAceito,
                TipoDeEvento.ConviteEmitido,
                TipoDeEvento.ConviteEmitido,
                TipoDeEvento.ConviteEmitido,
            ],
            eventos.Select(e => e.Tipo));
        Assert.Equal(eventos.OrderByDescending(e => e.Quando).Select(e => e.Quando), eventos.Select(e => e.Quando));
        var recusa = eventos[0];
        Assert.Equal(("Davi", 20m, "Nao recebi"), (recusa.Participante, recusa.Valor, recusa.Motivo));
    }

    [Fact]
    public async Task Historico_do_organizador_so_para_o_organizador()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(
            () => new ListarHistoricoDaVaquinha(new AtorFixo(Davi), c.Vaquinhas, c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(
            () => new ListarHistoricoDaVaquinha(new AtorFixo(Fora), c.Vaquinhas, c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(
            () => new ListarHistoricoDaVaquinha(new AtorFixo(null), c.Vaquinhas, c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
    }

    [Fact]
    public async Task Participante_ve_so_a_propria_ativacao_e_os_proprios_pagamentos()
    {
        var c = new Cenario();

        var eventos = await new ListarMeuHistorico(new AtorFixo(Davi), c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None);

        Assert.Equal(
            [TipoDeEvento.PagamentoRecusado, TipoDeEvento.PagamentoConfirmado, TipoDeEvento.PagamentoDeclarado, TipoDeEvento.PagamentoDeclarado, TipoDeEvento.ParticipacaoAtivada],
            eventos.Select(e => e.Tipo));
        Assert.Equal(100m, eventos[^1].Valor);
        Assert.DoesNotContain(eventos, e => e.Tipo.StartsWith("convite", StringComparison.Ordinal));
        Assert.All(eventos, e => Assert.Equal("Davi", e.Participante));
    }

    [Fact]
    public async Task Quem_nao_participa_nao_ve_historico_e_o_erro_e_o_de_vaquinha_inexistente()
    {
        var c = new Cenario();

        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => new ListarMeuHistorico(new AtorFixo(Eva), c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => new ListarMeuHistorico(new AtorFixo(Ana), c.Convites, c.Financeiro).ExecutarAsync(IdDaVaquinha, CancellationToken.None));
        await Assert.ThrowsAsync<VaquinhaNaoEncontradaException>(() => new ListarMeuHistorico(new AtorFixo(Davi), c.Convites, c.Financeiro).ExecutarAsync(Guid.NewGuid(), CancellationToken.None));
    }
}
