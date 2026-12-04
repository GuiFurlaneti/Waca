using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Vaquinhas;

public class CriarVaquinhaIdempotenciaTests
{
    private static readonly Guid Organizador = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c6d");
    private static readonly Guid Id1 = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0c01");
    private static readonly Guid Id2 = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0c02");
    private static readonly DateTimeOffset Agora = new(2026, 11, 25, 10, 15, 0, TimeSpan.Zero);

    [Fact]
    public async Task Sem_chave_usa_a_gravacao_comum()
    {
        var repositorio = new RepositorioFalso();
        var casoDeUso = new CriarVaquinha(new AtorFixo(Organizador), repositorio, new GeradorFixo(Id1), new RelogioFixo(Agora));

        await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem"), CancellationToken.None);

        Assert.Equal(1, repositorio.ChamadasAdicionar);
        Assert.Equal(0, repositorio.ChamadasAdicionarComChave);
    }

    [Fact]
    public async Task Repetir_a_chave_com_o_mesmo_nome_devolve_a_vaquinha_original_sem_gravar_outra()
    {
        var repositorio = new RepositorioFalso();
        var casoDeUso = new CriarVaquinha(new AtorFixo(Organizador), repositorio, new GeradorFixo(Id1, Id2), new RelogioFixo(Agora));

        var primeira = await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None);
        var repetida = await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None);

        Assert.Equal(Id1, primeira.Id);
        Assert.Equal(primeira, repetida);
        Assert.Single(repositorio.Gravadas);
    }

    [Fact]
    public async Task Repetir_a_chave_com_outro_nome_e_conflito_e_nao_grava()
    {
        var repositorio = new RepositorioFalso();
        var casoDeUso = new CriarVaquinha(new AtorFixo(Organizador), repositorio, new GeradorFixo(Id1, Id2), new RelogioFixo(Agora));
        await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None);

        await Assert.ThrowsAsync<ChaveDeIdempotenciaReutilizadaException>(
            () => casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Churrasco", "chave-1"), CancellationToken.None));

        Assert.Equal("Viagem", Assert.Single(repositorio.Gravadas).Nome);
    }

    [Fact]
    public async Task Chaves_diferentes_criam_vaquinhas_diferentes()
    {
        var repositorio = new RepositorioFalso();
        var casoDeUso = new CriarVaquinha(new AtorFixo(Organizador), repositorio, new GeradorFixo(Id1, Id2), new RelogioFixo(Agora));

        var a = await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None);
        var b = await casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-2"), CancellationToken.None);

        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(2, repositorio.Gravadas.Count);
    }

    [Fact]
    public async Task Falha_do_repositorio_com_chave_vira_FalhaNoRepositorio()
    {
        var repositorio = new RepositorioFalso { FalhaAoAdicionar = new InvalidOperationException("detalhe interno") };
        var casoDeUso = new CriarVaquinha(new AtorFixo(Organizador), repositorio, new GeradorFixo(Id1), new RelogioFixo(Agora));

        await Assert.ThrowsAsync<FalhaNoRepositorioException>(
            () => casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None));
    }

    [Fact]
    public async Task Sem_ator_com_chave_nada_e_gravado()
    {
        var repositorio = new RepositorioFalso();
        var casoDeUso = new CriarVaquinha(new AtorFixo(null), repositorio, new GeradorFixo(Id1), new RelogioFixo(Agora));

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(
            () => casoDeUso.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1"), CancellationToken.None));

        Assert.Equal(0, repositorio.ChamadasAdicionarComChave);
    }
}
