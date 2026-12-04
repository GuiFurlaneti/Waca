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
public class RepositorioFinanceiroTests(ServidorPostgres servidor)
{
    private static readonly Guid Organizador = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000f1");
    private static readonly Guid VaquinhaA = Guid.Parse("019a9d00-0000-7000-8000-000000000a01");
    private static readonly Guid VaquinhaB = Guid.Parse("019a9d00-0000-7000-8000-000000000b02");
    private static readonly Guid Davi = Guid.Parse("dddddddd-0000-4000-8000-000000000001");
    private static readonly Guid Eva = Guid.Parse("eeeeeeee-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset Agora = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Banco com duas vaquinhas e Davi (cota 100) e Eva (cota 50) participando da A.</summary>
    private static async Task<(BancoDeTeste Banco, Guid PartDavi, Guid PartEva)> PrepararAsync(ServidorPostgres servidor)
    {
        var banco = await servidor.CriarBancoAsync();
        await using (var contexto = banco.CriarContexto())
        {
            var vaquinhas = new RepositorioVaquinhas(contexto);
            await vaquinhas.AdicionarAsync(new Vaquinha(VaquinhaA, "Viagem", Organizador, Agora), Ct);
            await vaquinhas.AdicionarAsync(new Vaquinha(VaquinhaB, "Outra", Organizador, Agora), Ct);
        }

        foreach (var (n, email, nome, cota, pessoa) in new[] { (1, "davi@exemplo.com", "Davi", 100m, Davi), (2, "eva@exemplo.com", "Eva", 50m, Eva) })
        {
            var convite = Convite.Emitir(Guid.Parse($"019a9d00-0000-7000-8000-0000000004{n:00}"), VaquinhaA, nome, email, ValorMonetario.Criar(cota), Agora, TimeSpan.FromDays(7));
            await using var contexto = banco.CriarContexto();
            var convites = new RepositorioConvites(contexto);
            await convites.AdicionarSeNaoHouverPendenteAsync(convite, Agora, Ct);
            await convites.AceitarAsync(convite.Id, email, pessoa, Agora, Ct);
        }

        await using var leitura = banco.CriarContexto();
        var financeiro = new RepositorioFinanceiro(leitura);
        var d = (await financeiro.ObterDaPessoaAsync(VaquinhaA, Davi, Ct))!.Participacao.Id;
        var e = (await financeiro.ObterDaPessoaAsync(VaquinhaA, Eva, Ct))!.Participacao.Id;
        return (banco, d, e);
    }

    private static async Task ModificarAsync(BancoDeTeste banco, Guid participacao, Action<Participacao> mutacao)
    {
        await using var contexto = banco.CriarContexto();
        await new RepositorioFinanceiro(contexto).ModificarAsync(participacao, mutacao, Ct);
    }

    private static Guid Id(int n) => Guid.Parse($"019a9d00-0000-7000-8000-0000000005{n:00}");

    [Fact]
    public async Task Participacao_e_reconstituida_com_a_cota_do_convite_e_sem_pagamentos()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;
        await using var contexto = banco.CriarContexto();

        var davi = await new RepositorioFinanceiro(contexto).ObterDaPessoaAsync(VaquinhaA, Davi, Ct);

        Assert.Equal((partDavi, 100m, "Davi"), (davi!.Participacao.Id, davi.Participacao.Cota.Valor, davi.Nome));
        Assert.Empty(davi.Participacao.Pagamentos);
        Assert.Null(await new RepositorioFinanceiro(contexto).ObterDaPessoaAsync(VaquinhaB, Davi, Ct));
        Assert.Null(await new RepositorioFinanceiro(contexto).ObterDaPessoaAsync(VaquinhaA, Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task Declaracao_e_decisao_sao_gravadas_e_recuperadas_por_outro_contexto()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;

        await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(1), ValorMonetario.Criar(40.5m), Davi, Agora));
        await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(2), ValorMonetario.Criar(30m), Davi, Agora.AddMinutes(1)));
        await ModificarAsync(banco, partDavi, p => p.ConfirmarPagamento(Id(1), Organizador, Agora.AddHours(1)));
        await ModificarAsync(banco, partDavi, p => p.RejeitarPagamento(Id(2), Organizador, "Nao recebi", Agora.AddHours(2)));

        await using var leitura = banco.CriarContexto();
        var participacao = (await new RepositorioFinanceiro(leitura).ObterDaPessoaAsync(VaquinhaA, Davi, Ct))!.Participacao;
        Assert.Equal((40.5m, 0m, 59.5m), (participacao.Confirmado.Valor, participacao.Pendente.Valor, participacao.Disponivel.Valor));
        var rejeitado = participacao.Pagamentos.Single(p => p.Id == Id(2));
        Assert.Equal((StatusPagamento.Rejeitado, "Nao recebi", Organizador), (rejeitado.Status, rejeitado.Justificativa, rejeitado.DecididoPor));
        Assert.Equal(Agora.AddHours(2), rejeitado.DecididoEm);
    }

    [Fact]
    public async Task Violacao_de_regra_desfaz_a_operacao_inteira()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;
        await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(3), ValorMonetario.Criar(90m), Davi, Agora));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(4), ValorMonetario.Criar(10.01m), Davi, Agora)));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ModificarAsync(banco, partDavi, p =>
            {
                p.DeclararPagamento(Id(5), ValorMonetario.Criar(10m), Davi, Agora);
                p.ConfirmarPagamento(Id(99), Organizador, Agora);
            }));

        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM pagamentos"));
    }

    [Fact]
    public async Task Declaracoes_simultaneas_nunca_ultrapassam_a_cota()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;

        // Cota 100; dez pedidos de 30 ao mesmo tempo: só três cabem (90).
        var resultados = await Task.WhenAll(Enumerable.Range(10, 10).Select(async n =>
        {
            try
            {
                await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(n), ValorMonetario.Criar(30m), Davi, Agora));
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }));

        Assert.Equal(3, resultados.Count(r => r));
        Assert.Equal(90m, Convert.ToDecimal((await banco.ConsultarAsync("SELECT sum(valor) FROM pagamentos"))[0][0]));
    }

    [Fact]
    public async Task Decisoes_simultaneas_do_mesmo_pagamento_valem_uma_so_vez()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;
        await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(20), ValorMonetario.Criar(50m), Davi, Agora));

        var resultados = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            try
            {
                await ModificarAsync(banco, partDavi, p =>
                {
                    if (i % 2 == 0)
                    {
                        p.ConfirmarPagamento(Id(20), Organizador, Agora);
                    }
                    else
                    {
                        p.RejeitarPagamento(Id(20), Organizador, "x", Agora);
                    }
                });
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }));

        Assert.Equal(1, resultados.Count(r => r));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM pagamentos WHERE status <> 'AguardandoConfirmacao'"));
    }

    [Fact]
    public async Task Consultas_por_vaquinha_e_por_pagamento_respeitam_os_limites()
    {
        var (banco, partDavi, partEva) = await PrepararAsync(servidor);
        await using var _ = banco;
        await ModificarAsync(banco, partDavi, p => p.DeclararPagamento(Id(30), ValorMonetario.Criar(10m), Davi, Agora));
        await ModificarAsync(banco, partEva, p => p.DeclararPagamento(Id(31), ValorMonetario.Criar(20m), Eva, Agora));

        await using var contexto = banco.CriarContexto();
        var repositorio = new RepositorioFinanceiro(contexto);
        var todas = await repositorio.ListarPorVaquinhaAsync(VaquinhaA, Ct);

        Assert.Equal(["Davi", "Eva"], todas.Select(t => t.Nome));
        Assert.Equal(partEva, (await repositorio.ObterPorPagamentoAsync(VaquinhaA, Id(31), Ct))!.Participacao.Id);
        Assert.Null(await repositorio.ObterPorPagamentoAsync(VaquinhaB, Id(31), Ct));
        Assert.Null(await repositorio.ObterPorPagamentoAsync(VaquinhaA, Guid.NewGuid(), Ct));
        Assert.Empty(await repositorio.ListarPorVaquinhaAsync(VaquinhaB, Ct));
    }

    [Fact]
    public async Task Banco_recusa_estados_incoerentes_de_pagamento()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;
        string Inserir(string status, string decisao, string valor = "10") =>
            $"INSERT INTO pagamentos (id, participacao_id, valor, status, declarado_por, declarado_em, decidido_por, decidido_em, justificativa) " +
            $"VALUES ('{Guid.NewGuid()}', '{partDavi}', {valor}, '{status}', '{Davi}', now(), {decisao})";

        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(Inserir("Confirmado", "NULL, NULL, NULL")));
        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(Inserir("Rejeitado", $"'{Organizador}', now(), '  '")));
        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(Inserir("AguardandoConfirmacao", $"'{Organizador}', now(), NULL")));
        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(Inserir("Outro", "NULL, NULL, NULL")));
        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(Inserir("AguardandoConfirmacao", "NULL, NULL, NULL", "0")));
        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM pagamentos"));
    }

    [Fact]
    public async Task Linhas_que_excedem_a_cota_nao_sao_corrigidas_em_silencio()
    {
        var (banco, partDavi, _) = await PrepararAsync(servidor);
        await using var _ = banco;
        await banco.ExecutarAsync(
            $"INSERT INTO pagamentos (id, participacao_id, valor, status, declarado_por, declarado_em) VALUES ('{Guid.NewGuid()}', '{partDavi}', 150, 'AguardandoConfirmacao', '{Davi}', now())");

        await using var contexto = banco.CriarContexto();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new RepositorioFinanceiro(contexto).ObterDaPessoaAsync(VaquinhaA, Davi, Ct));
    }
}
