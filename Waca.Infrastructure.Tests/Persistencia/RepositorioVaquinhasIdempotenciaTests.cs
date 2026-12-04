using Waca.Domain.Vaquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class RepositorioVaquinhasIdempotenciaTests(ServidorPostgres servidor)
{
    private static readonly Guid OrganizadorA = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000011");
    private static readonly Guid OrganizadorB = Guid.Parse("bbbbbbbb-0000-4000-8000-000000000012");
    private static readonly DateTimeOffset Criacao = new(2026, 11, 25, 12, 30, 15, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Vaquinha Nova(int n, string nome, Guid organizador) =>
        new(Guid.Parse($"019a9a00-0000-7000-8000-0000000001{n:00}"), nome, organizador, Criacao);

    [Fact]
    public async Task Primeira_gravacao_com_chave_grava_a_vaquinha_e_a_chave_juntas()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var vaquinha = Nova(1, "Viagem", OrganizadorA);

        await using (var contexto = banco.CriarContexto())
        {
            var devolvida = await new RepositorioVaquinhas(contexto).AdicionarComChaveAsync(vaquinha, "chave-1", Ct);
            Assert.Same(vaquinha, devolvida);
        }

        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
        var chave = Assert.Single(await banco.ConsultarAsync("SELECT organizador_id, chave, vaquinha_id FROM idempotencia_vaquinhas"));
        Assert.Equal([OrganizadorA, "chave-1", vaquinha.Id], chave);
    }

    [Fact]
    public async Task Repetir_a_chave_devolve_a_original_e_nao_grava_outra_vaquinha()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var primeira = Nova(2, "Viagem", OrganizadorA);
        var segunda = Nova(3, "Viagem", OrganizadorA);

        await using (var contexto = banco.CriarContexto())
        {
            await new RepositorioVaquinhas(contexto).AdicionarComChaveAsync(primeira, "chave-1", Ct);
        }

        await using var outro = banco.CriarContexto();
        var devolvida = await new RepositorioVaquinhas(outro).AdicionarComChaveAsync(segunda, "chave-1", Ct);

        Assert.Equal(primeira.Id, devolvida.Id);
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM idempotencia_vaquinhas"));
    }

    [Fact]
    public async Task A_mesma_chave_de_outro_organizador_e_independente()
    {
        await using var banco = await servidor.CriarBancoAsync();

        await using (var a = banco.CriarContexto())
        {
            await new RepositorioVaquinhas(a).AdicionarComChaveAsync(Nova(4, "Viagem", OrganizadorA), "chave-1", Ct);
        }

        await using var b = banco.CriarContexto();
        var devolvida = await new RepositorioVaquinhas(b).AdicionarComChaveAsync(Nova(5, "Presente", OrganizadorB), "chave-1", Ct);

        Assert.Equal(OrganizadorB, devolvida.OrganizadorId);
        Assert.Equal(2, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }

    [Fact]
    public async Task Pedidos_simultaneos_com_a_mesma_chave_criam_uma_unica_vaquinha()
    {
        await using var banco = await servidor.CriarBancoAsync();

        var resultados = await Task.WhenAll(Enumerable.Range(10, 8).Select(async n =>
        {
            await using var contexto = banco.CriarContexto();
            return await new RepositorioVaquinhas(contexto).AdicionarComChaveAsync(Nova(n, "Viagem", OrganizadorA), "chave-x", Ct);
        }));

        Assert.Single(resultados.Select(r => r.Id).Distinct());
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM idempotencia_vaquinhas"));
    }

    [Fact]
    public async Task ObterPorId_devolve_a_vaquinha_ou_nulo()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var vaquinha = Nova(30, "Viagem", OrganizadorA);
        await using (var contexto = banco.CriarContexto())
        {
            await new RepositorioVaquinhas(contexto).AdicionarAsync(vaquinha, Ct);
        }

        await using var leitura = banco.CriarContexto();
        var repositorio = new RepositorioVaquinhas(leitura);
        var encontrada = await repositorio.ObterPorIdAsync(vaquinha.Id, Ct);

        Assert.Equal(vaquinha.Id, encontrada!.Id);
        Assert.Equal("Viagem", encontrada.Nome);
        Assert.Null(await repositorio.ObterPorIdAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task Chave_com_mais_de_64_caracteres_e_recusada_pelo_banco_sem_gravar_a_vaquinha()
    {
        await using var banco = await servidor.CriarBancoAsync();
        await using var contexto = banco.CriarContexto();

        await Assert.ThrowsAnyAsync<Exception>(
            () => new RepositorioVaquinhas(contexto).AdicionarComChaveAsync(Nova(20, "Viagem", OrganizadorA), new string('k', 65), Ct));

        Assert.Equal(0, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
    }
}
