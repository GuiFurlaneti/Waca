using Waca.Application.Convites;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Participacoes;
using Waca.Domain.Vaquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class RepositorioFinanceiroCotaTests(ServidorPostgres servidor)
{
    private static readonly Guid Organizador = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000f1");
    private static readonly Guid VaquinhaA = Guid.Parse("019a9e00-0000-7000-8000-000000000a01");
    private static readonly Guid Davi = Guid.Parse("dddddddd-0000-4000-8000-000000000001");
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(BancoDeTeste Banco, Guid Participacao)> PrepararAsync(ServidorPostgres servidor)
    {
        var banco = await servidor.CriarBancoAsync();
        await using (var contexto = banco.CriarContexto())
        {
            await new RepositorioVaquinhas(contexto).AdicionarAsync(new Vaquinha(VaquinhaA, "Viagem", Organizador, Agora), Ct);
        }

        var convite = Convite.Emitir(Guid.Parse("019a9e00-0000-7000-8000-000000000401"), VaquinhaA, "Davi", "davi@exemplo.com", ValorMonetario.Criar(100m), Agora, TimeSpan.FromDays(7));
        await using (var contexto = banco.CriarContexto())
        {
            var convites = new RepositorioConvites(contexto);
            await convites.AdicionarSeNaoHouverPendenteAsync(convite, Agora, Ct);
            await convites.AceitarAsync(convite.Id, "davi@exemplo.com", Davi, Agora, Ct);
        }

        await using var leitura = banco.CriarContexto();
        return (banco, (await new RepositorioFinanceiro(leitura).ObterDaPessoaAsync(VaquinhaA, Davi, Ct))!.Participacao.Id);
    }

    private static async Task ModificarAsync(BancoDeTeste banco, Guid participacao, Action<Participacao> mutacao)
    {
        await using var contexto = banco.CriarContexto();
        await new RepositorioFinanceiro(contexto).ModificarAsync(participacao, mutacao, Ct);
    }

    private static Guid Id(int n) => Guid.Parse($"019a9e00-0000-7000-8000-0000000005{n:00}");

    [Fact]
    public async Task A_participacao_nasce_com_a_cota_do_convite()
    {
        var (banco, _) = await PrepararAsync(servidor);
        await using var _ = banco;

        Assert.Equal(100m, Convert.ToDecimal((await banco.ConsultarAsync("SELECT cota FROM participacoes"))[0][0]));
    }

    [Fact]
    public async Task Alteracao_de_cota_e_gravada_com_historico_e_vale_nas_consultas()
    {
        var (banco, part) = await PrepararAsync(servidor);
        await using var _ = banco;

        await ModificarAsync(banco, part, p => p.AlterarCota(Id(1), ValorMonetario.Criar(150m), Organizador, Agora.AddHours(1)));
        await ModificarAsync(banco, part, p => p.AlterarCota(Id(2), ValorMonetario.Criar(120m), Organizador, Agora.AddHours(2)));

        await using var contexto = banco.CriarContexto();
        var participacao = (await new RepositorioFinanceiro(contexto).ObterDaPessoaAsync(VaquinhaA, Davi, Ct))!.Participacao;
        Assert.Equal(120m, participacao.Cota.Valor);
        Assert.Equal([(100m, 150m), (150m, 120m)], participacao.AlteracoesCota.Select(a => (a.ValorAnterior.Valor, a.NovoValor.Valor)));
        Assert.Equal(120m, (await new RepositorioParticipacoes(contexto).ListarPorVaquinhaAsync(VaquinhaA, Ct)).Single().Cota);
        Assert.Equal(120m, (await new RepositorioParticipacoes(contexto).ListarPorPessoaAsync(Davi, Ct)).Single().Cota);
        // O convite de origem continua com a cota original.
        Assert.Equal(100m, Convert.ToDecimal((await banco.ConsultarAsync("SELECT cota FROM convites"))[0][0]));
    }

    [Fact]
    public async Task Mesmo_valor_nao_grava_e_reducao_abaixo_do_comprometido_desfaz_tudo()
    {
        var (banco, part) = await PrepararAsync(servidor);
        await using var _ = banco;
        await ModificarAsync(banco, part, p => p.DeclararPagamento(Id(3), ValorMonetario.Criar(80m), Davi, Agora));

        await ModificarAsync(banco, part, p => p.AlterarCota(Id(4), ValorMonetario.Criar(100m), Organizador, Agora));
        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM alteracoes_cota"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ModificarAsync(banco, part, p => p.AlterarCota(Id(5), ValorMonetario.Criar(79.99m), Organizador, Agora)));

        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM alteracoes_cota"));
        Assert.Equal(100m, Convert.ToDecimal((await banco.ConsultarAsync("SELECT cota FROM participacoes"))[0][0]));
    }

    [Fact]
    public async Task Reducao_e_declaracao_simultaneas_nunca_deixam_o_comprometido_acima_da_cota()
    {
        var (banco, part) = await PrepararAsync(servidor);
        await using var _ = banco;

        var tarefas = new List<Task>();
        for (var i = 0; i < 6; i++)
        {
            var n = 10 + i;
            tarefas.Add(Tentar(() => ModificarAsync(banco, part, p => p.DeclararPagamento(Id(n), ValorMonetario.Criar(30m), Davi, Agora))));
            tarefas.Add(Tentar(() => ModificarAsync(banco, part, p => p.AlterarCota(Id(n + 50), ValorMonetario.Criar(100m - (n - 9) * 5m), Organizador, Agora.AddMinutes(n)))));
        }

        await Task.WhenAll(tarefas);

        var cota = Convert.ToDecimal((await banco.ConsultarAsync("SELECT cota FROM participacoes"))[0][0]);
        var comprometido = Convert.ToDecimal((await banco.ConsultarAsync("SELECT coalesce(sum(valor), 0) FROM pagamentos WHERE status <> 'Rejeitado'"))[0][0]);
        Assert.True(comprometido <= cota, $"comprometido {comprometido} > cota {cota}");
    }

    private static async Task Tentar(Func<Task> operacao)
    {
        try
        {
            await operacao();
        }
        catch (InvalidOperationException)
        {
        }
    }

    [Fact]
    public async Task Banco_recusa_cota_nao_positiva_e_alteracao_incoerente()
    {
        var (banco, part) = await PrepararAsync(servidor);
        await using var _ = banco;

        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync($"UPDATE participacoes SET cota = 0 WHERE id = '{part}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(
            $"INSERT INTO alteracoes_cota (id, participacao_id, valor_anterior, novo_valor, alterado_por, alterado_em) VALUES ('{Guid.NewGuid()}', '{part}', 10, 10, '{Organizador}', now())"));
    }
}
