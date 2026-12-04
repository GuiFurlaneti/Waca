using Waca.Application.Convites;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Domain.Vaquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class RepositorioConvitesAceiteTests(ServidorPostgres servidor)
{
    private static readonly Guid Organizador = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000f1");
    private static readonly Guid VaquinhaA = Guid.Parse("019a9c00-0000-7000-8000-000000000a01");
    private static readonly Guid VaquinhaB = Guid.Parse("019a9c00-0000-7000-8000-000000000b02");
    private static readonly Guid Davi = Guid.Parse("dddddddd-0000-4000-8000-000000000001");
    private static readonly Guid Eva = Guid.Parse("eeeeeeee-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Convite Novo(int n, Guid vaquinha, string email = "davi@exemplo.com", decimal cota = 120m) =>
        Convite.Emitir(Guid.Parse($"019a9c00-0000-7000-8000-0000000003{n:00}"), vaquinha, "Davi", email, ValorMonetario.Criar(cota), Agora, Validade);

    private static async Task<BancoDeTeste> BancoComVaquinhasAsync(ServidorPostgres servidor)
    {
        var banco = await servidor.CriarBancoAsync();
        await using var contexto = banco.CriarContexto();
        var repositorio = new RepositorioVaquinhas(contexto);
        await repositorio.AdicionarAsync(new Vaquinha(VaquinhaA, "Viagem", Organizador, Agora), Ct);
        await repositorio.AdicionarAsync(new Vaquinha(VaquinhaB, "Churrasco", Organizador, Agora), Ct);
        return banco;
    }

    private static async Task EmitirAsync(BancoDeTeste banco, Convite convite)
    {
        await using var contexto = banco.CriarContexto();
        Assert.Equal(ResultadoDaEmissao.Criado, await new RepositorioConvites(contexto).AdicionarSeNaoHouverPendenteAsync(convite, Agora, Ct));
    }

    private static async Task<ResultadoDoAceite> AceitarAsync(BancoDeTeste banco, Guid convite, string email, Guid pessoa, DateTimeOffset instante)
    {
        await using var contexto = banco.CriarContexto();
        return await new RepositorioConvites(contexto).AceitarAsync(convite, email, pessoa, instante, Ct);
    }

    [Fact]
    public async Task Aceitar_marca_o_convite_e_cria_uma_unica_participacao_na_mesma_transacao()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(1, VaquinhaA);
        await EmitirAsync(banco, convite);

        Assert.Equal(ResultadoDoAceite.Aceito, await AceitarAsync(banco, convite.Id, "davi@exemplo.com", Davi, Agora.AddHours(1)));

        var linha = Assert.Single(await banco.ConsultarAsync("SELECT vaquinha_id, pessoa_id, convite_id FROM participacoes"));
        Assert.Equal([VaquinhaA, Davi, convite.Id], linha);
        await using var leitura = banco.CriarContexto();
        var lido = await new RepositorioConvites(leitura).ObterAsync(VaquinhaA, convite.Id, Ct);
        Assert.Equal(EstadoDoConvite.Aceito, lido!.EstadoEm(Agora.AddHours(2)));
    }

    [Fact]
    public async Task Aceitar_com_email_de_outra_pessoa_ou_convite_inexistente_nao_grava_nada()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(2, VaquinhaA);
        await EmitirAsync(banco, convite);

        Assert.Equal(ResultadoDoAceite.NaoPendente, await AceitarAsync(banco, convite.Id, "eva@exemplo.com", Eva, Agora));
        Assert.Equal(ResultadoDoAceite.NaoPendente, await AceitarAsync(banco, Guid.NewGuid(), "davi@exemplo.com", Davi, Agora));

        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM participacoes"));
        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM convites WHERE aceito_em IS NOT NULL"));
    }

    [Fact]
    public async Task Convite_expirado_revogado_recusado_ou_aceito_nao_ativa_participacao()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var expirado = Novo(3, VaquinhaA, "a@exemplo.com");
        var revogado = Novo(4, VaquinhaA, "b@exemplo.com");
        var recusado = Novo(5, VaquinhaA, "c@exemplo.com");
        foreach (var c in new[] { expirado, revogado, recusado })
        {
            await EmitirAsync(banco, c);
        }

        await using (var contexto = banco.CriarContexto())
        {
            var repositorio = new RepositorioConvites(contexto);
            Assert.True(await repositorio.RevogarAsync(VaquinhaA, revogado.Id, Agora, Ct));
            Assert.True(await repositorio.RecusarAsync(recusado.Id, "c@exemplo.com", Agora, Ct));
        }

        Assert.Equal(ResultadoDoAceite.NaoPendente, await AceitarAsync(banco, expirado.Id, "a@exemplo.com", Davi, Agora + Validade));
        Assert.Equal(ResultadoDoAceite.NaoPendente, await AceitarAsync(banco, revogado.Id, "b@exemplo.com", Davi, Agora.AddHours(1)));
        Assert.Equal(ResultadoDoAceite.NaoPendente, await AceitarAsync(banco, recusado.Id, "c@exemplo.com", Davi, Agora.AddHours(1)));
        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Pessoa_que_ja_participa_nao_aceita_outro_convite_e_o_segundo_aceite_nao_permanece()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var primeiro = Novo(6, VaquinhaA, "d1@exemplo.com");
        var segundo = Novo(7, VaquinhaA, "d2@exemplo.com");
        await EmitirAsync(banco, primeiro);
        await EmitirAsync(banco, segundo);

        Assert.Equal(ResultadoDoAceite.Aceito, await AceitarAsync(banco, primeiro.Id, "d1@exemplo.com", Davi, Agora));
        Assert.Equal(ResultadoDoAceite.JaParticipa, await AceitarAsync(banco, segundo.Id, "d2@exemplo.com", Davi, Agora));

        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM participacoes"));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM convites WHERE aceito_em IS NOT NULL"));
    }

    [Fact]
    public async Task Aceites_simultaneos_do_mesmo_convite_ativam_uma_unica_participacao()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(8, VaquinhaA);
        await EmitirAsync(banco, convite);

        var resultados = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AceitarAsync(banco, convite.Id, "davi@exemplo.com", Davi, Agora)));

        Assert.Equal(1, resultados.Count(r => r == ResultadoDoAceite.Aceito));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM participacoes"));
    }

    [Fact]
    public async Task Aceite_e_revogacao_simultaneos_terminam_em_um_unico_estado_final()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(9, VaquinhaA);
        await EmitirAsync(banco, convite);

        var aceite = AceitarAsync(banco, convite.Id, "davi@exemplo.com", Davi, Agora);
        var revogacao = Task.Run(async () =>
        {
            await using var contexto = banco.CriarContexto();
            return await new RepositorioConvites(contexto).RevogarAsync(VaquinhaA, convite.Id, Agora, Ct);
        }, Ct);
        await Task.WhenAll(aceite, revogacao);

        var participacoes = await banco.ContarAsync("SELECT count(*) FROM participacoes");
        var estados = await banco.ContarAsync("SELECT num_nonnulls(revogado_em, aceito_em, recusado_em) FROM convites");
        Assert.Equal(1, estados);
        Assert.Equal(await aceite == ResultadoDoAceite.Aceito ? 1 : 0, participacoes);
        Assert.NotEqual(await aceite == ResultadoDoAceite.Aceito, await revogacao);
    }

    [Fact]
    public async Task Recusar_so_vale_para_o_email_do_convite_e_uma_vez()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(10, VaquinhaA);
        await EmitirAsync(banco, convite);

        await using var contexto = banco.CriarContexto();
        var repositorio = new RepositorioConvites(contexto);
        Assert.False(await repositorio.RecusarAsync(convite.Id, "eva@exemplo.com", Agora, Ct));
        Assert.True(await repositorio.RecusarAsync(convite.Id, "davi@exemplo.com", Agora, Ct));
        Assert.False(await repositorio.RecusarAsync(convite.Id, "davi@exemplo.com", Agora, Ct));
    }

    [Fact]
    public async Task Emissao_para_email_que_ja_aceitou_devolve_JaParticipa_e_apos_recusa_permite_novo_convite()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var aceito = Novo(11, VaquinhaA);
        await EmitirAsync(banco, aceito);
        await AceitarAsync(banco, aceito.Id, "davi@exemplo.com", Davi, Agora);

        await using (var contexto = banco.CriarContexto())
        {
            Assert.Equal(ResultadoDaEmissao.JaParticipa, await new RepositorioConvites(contexto).AdicionarSeNaoHouverPendenteAsync(Novo(12, VaquinhaA), Agora, Ct));
        }

        var recusado = Novo(13, VaquinhaB, "eva@exemplo.com");
        await EmitirAsync(banco, recusado);
        await using (var contexto = banco.CriarContexto())
        {
            await new RepositorioConvites(contexto).RecusarAsync(recusado.Id, "eva@exemplo.com", Agora, Ct);
            Assert.Equal(ResultadoDaEmissao.Criado, await new RepositorioConvites(contexto).AdicionarSeNaoHouverPendenteAsync(Novo(14, VaquinhaB, "eva@exemplo.com"), Agora, Ct));
        }
    }

    [Fact]
    public async Task Convites_recebidos_filtram_por_email_e_trazem_o_nome_da_vaquinha()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        await EmitirAsync(banco, Novo(15, VaquinhaA));
        await EmitirAsync(banco, Novo(16, VaquinhaB));
        await EmitirAsync(banco, Novo(17, VaquinhaA, "outra@exemplo.com"));

        await using var contexto = banco.CriarContexto();
        var repositorio = new RepositorioConvites(contexto);
        var recebidos = await repositorio.ListarRecebidosAsync("davi@exemplo.com", Ct);
        var um = await repositorio.ObterRecebidoAsync(Novo(15, VaquinhaA).Id, "davi@exemplo.com", Ct);

        Assert.Equal(["Churrasco", "Viagem"], recebidos.Select(r => r.NomeDaVaquinha).Order());
        Assert.Equal("Viagem", um!.NomeDaVaquinha);
        Assert.Null(await repositorio.ObterRecebidoAsync(Novo(15, VaquinhaA).Id, "outra@exemplo.com", Ct));
    }

    [Fact]
    public async Task Participantes_e_participacoes_refletem_so_o_que_foi_aceito()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var deDavi = Novo(18, VaquinhaA, cota: 120.5m);
        var deEva = Novo(19, VaquinhaA, "eva@exemplo.com", 79.5m);
        await EmitirAsync(banco, deDavi);
        await EmitirAsync(banco, deEva);
        await EmitirAsync(banco, Novo(20, VaquinhaA, "pendente@exemplo.com", 999m));
        await AceitarAsync(banco, deDavi.Id, "davi@exemplo.com", Davi, Agora);
        await AceitarAsync(banco, deEva.Id, "eva@exemplo.com", Eva, Agora.AddMinutes(1));

        await using var contexto = banco.CriarContexto();
        var participacoes = new RepositorioParticipacoes(contexto);
        var participantes = await participacoes.ListarPorVaquinhaAsync(VaquinhaA, Ct);
        var minhas = await participacoes.ListarPorPessoaAsync(Davi, Ct);

        Assert.Equal(["davi@exemplo.com", "eva@exemplo.com"], participantes.Select(p => p.Email));
        Assert.Equal(200m, participantes.Sum(p => p.Cota));
        var propria = Assert.Single(minhas);
        Assert.Equal(("Viagem", 120.5m), (propria.NomeDaVaquinha, propria.Cota));
        Assert.Empty(await participacoes.ListarPorPessoaAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task Banco_recusa_mais_de_um_estado_final_no_convite()
    {
        await using var banco = await BancoComVaquinhasAsync(servidor);
        var convite = Novo(21, VaquinhaA);
        await EmitirAsync(banco, convite);

        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync($"UPDATE convites SET aceito_em = now(), recusado_em = now() WHERE id = '{convite.Id}'"));
    }
}
