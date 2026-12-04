using Waca.Application.Comum;
using Waca.Application.Vaquinhas;
using Waca.Domain.Vaquinhas;
using Xunit;

namespace Waca.Application.Tests.Vaquinhas;

public class ObterMinhaVaquinhaTests
{
    private static readonly Guid Ana = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c01");
    private static readonly Guid Bruno = Guid.Parse("0a9b8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c02");
    private static readonly Guid IdDaAna = Guid.Parse("019a8f3e-1c2d-7a4b-8c5d-6e7f8a9b0d01");
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static RepositorioFalso ComVaquinhaDaAna()
    {
        var repositorio = new RepositorioFalso();
        repositorio.Gravadas.Add(new Vaquinha(IdDaAna, "Viagem", Ana, Agora));
        return repositorio;
    }

    [Fact]
    public async Task Organizador_obtem_a_propria_vaquinha()
    {
        var caso = new ObterMinhaVaquinha(new AtorFixo(Ana), ComVaquinhaDaAna());

        var resultado = await caso.ExecutarAsync(IdDaAna, CancellationToken.None);

        Assert.Equal(new VaquinhaResumo(IdDaAna, "Viagem", Agora), resultado);
    }

    [Fact]
    public async Task Vaquinha_de_outra_pessoa_e_inexistente_sao_indistinguiveis()
    {
        var caso = new ObterMinhaVaquinha(new AtorFixo(Bruno), ComVaquinhaDaAna());

        Assert.Null(await caso.ExecutarAsync(IdDaAna, CancellationToken.None));
        Assert.Null(await caso.ExecutarAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Null(await caso.ExecutarAsync(Guid.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task Sem_ator_identificado_lanca()
    {
        var caso = new ObterMinhaVaquinha(new AtorFixo(null), ComVaquinhaDaAna());

        await Assert.ThrowsAsync<AtorNaoIdentificadoException>(() => caso.ExecutarAsync(IdDaAna, CancellationToken.None));
    }
}
