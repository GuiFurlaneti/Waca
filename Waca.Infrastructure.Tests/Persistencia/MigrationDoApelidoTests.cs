using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class MigrationDoApelidoTests(ServidorPostgres servidor)
{
    [Fact]
    public async Task Quem_ja_tinha_nome_recebe_o_mesmo_nome_como_apelido()
    {
        await using var banco = await servidor.CriarBancoAsync(aplicarMigrations: false);
        await using var contexto = banco.CriarContexto();
        var migrations = contexto.GetService<IMigrator>();
        await migrations.MigrateAsync("20261207221631_TemaDoPerfil", TestContext.Current.CancellationToken);
        await banco.ExecutarAsync(
            "INSERT INTO perfis (pessoa_id, nome) VALUES ('11111111-1111-1111-1111-111111111111', 'Ana Souza'), ('22222222-2222-2222-2222-222222222222', NULL)");

        await migrations.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        var perfis = await banco.ConsultarAsync("SELECT nome, apelido FROM perfis ORDER BY pessoa_id");
        Assert.Equal([("Ana Souza", "Ana Souza"), ((string?)null, (string?)null)], perfis.Select(l => ((string?)l[0], (string?)l[1])));
    }
}
