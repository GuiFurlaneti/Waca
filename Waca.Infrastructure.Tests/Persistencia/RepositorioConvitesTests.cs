using Waca.Application.Convites;
using Waca.Domain.Convites;
using Waca.Domain.ObjetosDeValor;
using Waca.Infrastructure.Persistencia.Repositorios;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class RepositorioConvitesTests(ServidorPostgres servidor)
{
    private static readonly Guid VaquinhaA = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000a1");
    private static readonly Guid VaquinhaB = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000b2");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Convite Novo(int n, Guid vaquinha, string email = "davi@exemplo.com", decimal cota = 120m, DateTimeOffset? criadoEm = null) =>
        Convite.Emitir(Guid.Parse($"019a9b00-0000-7000-8000-0000000002{n:00}"), vaquinha, "Davi", email, ValorMonetario.Criar(cota), criadoEm ?? Agora, Validade);

    private static async Task<bool> AdicionarAsync(BancoDeTeste banco, Convite convite, DateTimeOffset agora)
    {
        await using var contexto = banco.CriarContexto();
        return await new RepositorioConvites(contexto).AdicionarSeNaoHouverPendenteAsync(convite, agora, Ct) == ResultadoDaEmissao.Criado;
    }

    [Fact]
    public async Task Convite_gravado_e_recuperado_com_os_mesmos_dados()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var convite = Novo(1, VaquinhaA, cota: 150.5m);

        Assert.True(await AdicionarAsync(banco, convite, Agora));

        await using var leitura = banco.CriarContexto();
        var lido = await new RepositorioConvites(leitura).ObterAsync(VaquinhaA, convite.Id, Ct);
        Assert.NotNull(lido);
        Assert.Equal(convite.Email, lido.Email);
        Assert.Equal(150.5m, lido.Cota.Valor);
        Assert.Equal(convite.ExpiraEm, lido.ExpiraEm);
        Assert.Null(lido.RevogadoEm);
        Assert.Null(await new RepositorioConvites(leitura).ObterAsync(VaquinhaB, convite.Id, Ct));
    }

    [Fact]
    public async Task Segundo_pendente_para_o_mesmo_email_na_mesma_vaquinha_e_recusado_sem_gravar()
    {
        await using var banco = await servidor.CriarBancoAsync();
        Assert.True(await AdicionarAsync(banco, Novo(2, VaquinhaA), Agora));

        Assert.False(await AdicionarAsync(banco, Novo(3, VaquinhaA), Agora));

        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM convites"));
    }

    [Fact]
    public async Task Mesmo_email_em_outra_vaquinha_ou_outro_email_na_mesma_sao_aceitos()
    {
        await using var banco = await servidor.CriarBancoAsync();
        Assert.True(await AdicionarAsync(banco, Novo(4, VaquinhaA), Agora));

        Assert.True(await AdicionarAsync(banco, Novo(5, VaquinhaB), Agora));
        Assert.True(await AdicionarAsync(banco, Novo(6, VaquinhaA, "outra@exemplo.com"), Agora));
    }

    [Fact]
    public async Task Convite_expirado_ou_revogado_nao_bloqueia_um_novo()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var antigo = Novo(7, VaquinhaA);
        Assert.True(await AdicionarAsync(banco, antigo, Agora));

        // Depois do vencimento, um novo convite é aceito.
        var depois = Agora + Validade + TimeSpan.FromMinutes(1);
        Assert.True(await AdicionarAsync(banco, Novo(8, VaquinhaA, criadoEm: depois), depois));

        // Revogado também libera o e-mail.
        await using (var contexto = banco.CriarContexto())
        {
            Assert.True(await new RepositorioConvites(contexto).RevogarAsync(VaquinhaA, Novo(8, VaquinhaA).Id, depois, Ct));
        }

        Assert.True(await AdicionarAsync(banco, Novo(9, VaquinhaA, criadoEm: depois), depois));
    }

    [Fact]
    public async Task Emissoes_simultaneas_para_o_mesmo_email_criam_um_unico_convite_pendente()
    {
        await using var banco = await servidor.CriarBancoAsync();

        var resultados = await Task.WhenAll(Enumerable.Range(10, 8).Select(n => AdicionarAsync(banco, Novo(n, VaquinhaA), Agora)));

        Assert.Equal(1, resultados.Count(r => r));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM convites"));
    }

    [Fact]
    public async Task Revogar_e_atomico_e_so_atua_na_vaquinha_informada()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var convite = Novo(20, VaquinhaA);
        await AdicionarAsync(banco, convite, Agora);

        await using var contexto = banco.CriarContexto();
        var repositorio = new RepositorioConvites(contexto);

        Assert.False(await repositorio.RevogarAsync(VaquinhaB, convite.Id, Agora, Ct));
        Assert.True(await repositorio.RevogarAsync(VaquinhaA, convite.Id, Agora.AddHours(1), Ct));
        Assert.False(await repositorio.RevogarAsync(VaquinhaA, convite.Id, Agora.AddHours(2), Ct));
        var lido = await repositorio.ObterAsync(VaquinhaA, convite.Id, Ct);
        Assert.Equal(Agora.AddHours(1), lido!.RevogadoEm);
    }

    [Fact]
    public async Task Listagem_e_da_vaquinha_e_do_mais_recente_para_o_mais_antigo()
    {
        await using var banco = await servidor.CriarBancoAsync();
        await AdicionarAsync(banco, Novo(30, VaquinhaA, "a@exemplo.com", criadoEm: Agora), Agora);
        await AdicionarAsync(banco, Novo(31, VaquinhaA, "b@exemplo.com", criadoEm: Agora.AddMinutes(5)), Agora);
        await AdicionarAsync(banco, Novo(32, VaquinhaB, "c@exemplo.com", criadoEm: Agora.AddMinutes(9)), Agora);

        await using var contexto = banco.CriarContexto();
        var lista = await new RepositorioConvites(contexto).ListarPorVaquinhaAsync(VaquinhaA, Ct);

        Assert.Equal(["b@exemplo.com", "a@exemplo.com"], lista.Select(c => c.Email));
    }

    [Theory]
    [InlineData("cota", "0")]
    [InlineData("validade", "x")]
    public async Task Restricoes_do_banco_recusam_cota_nao_positiva_e_validade_invalida(string caso, string _)
    {
        await using var banco = await servidor.CriarBancoAsync();
        var (cota, expira) = caso == "cota" ? ("0", "now() + interval '1 day'") : ("10", "now() - interval '1 day'");

        await Assert.ThrowsAnyAsync<Exception>(() => banco.ExecutarAsync(
            $"INSERT INTO convites (id, vaquinha_id, nome, email, cota, criado_em, expira_em) VALUES ('{Guid.NewGuid()}', '{VaquinhaA}', 'A', 'a@b.co', {cota}, now(), {expira})"));
    }
}
