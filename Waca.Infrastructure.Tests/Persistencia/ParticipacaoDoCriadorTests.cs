using Waca.Application.Vaquinhas;
using Waca.Infrastructure.Persistencia.Repositorios;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class ParticipacaoDoCriadorTests(ServidorPostgres servidor)
{
    private static readonly Guid Organizador = Guid.Parse("aaaaaaaa-0000-4000-8000-0000000000aa");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Repetir_a_chave_nao_cria_segunda_vaquinha_nem_segunda_participacao()
    {
        await using var banco = await servidor.CriarBancoAsync();
        var ids = new List<Guid>();
        foreach (var _ in new[] { 1, 2 })
        {
            await using var contexto = banco.CriarContexto();
            var criar = new CriarVaquinha(
                new AtorFixo(Organizador), new RepositorioVaquinhas(contexto), new GeradorFixo(Guid.CreateVersion7()), TimeProvider.System);
            ids.Add((await criar.ExecutarAsync(new CriarVaquinhaComando("Viagem", "chave-1", CotaDoCriador: 50m), Ct)).Id);
        }

        Assert.Equal(ids[0], ids[1]);
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM vaquinhas"));
        Assert.Equal(1, await banco.ContarAsync("SELECT count(*) FROM participacoes WHERE convite_id IS NULL AND cota = 50"));
    }
}
