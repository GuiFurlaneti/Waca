using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Waca.Infrastructure.Tests.Postgres;
using Xunit;

namespace Waca.Infrastructure.Tests.Persistencia;

[Collection(ColecaoPostgres.Nome)]
public class MigrationDoCarneTests(ServidorPostgres servidor)
{
    [Fact]
    public async Task Acertos_ja_gravados_continuam_iguais_e_sem_pagamentos()
    {
        await using var banco = await servidor.CriarBancoAsync(aplicarMigrations: false);
        await using var contexto = banco.CriarContexto();
        var migrations = contexto.GetService<IMigrator>();
        await migrations.MigrateAsync("20261207230042_CategoriaDaWaquinhaEApelido", TestContext.Current.CancellationToken);
        await banco.ExecutarAsync(
            """
            INSERT INTO acertos (id, dono_id, tipo, nome, descricao, data, categoria, valor, criado_em, atualizado_em, baixado_em)
            VALUES ('11111111-1111-1111-1111-111111111111', '33333333-3333-3333-3333-333333333333', 'receber', 'João', 'venda', '2026-11-10', 'outros', 150.00, now(), now(), NULL),
                   ('22222222-2222-2222-2222-222222222222', '33333333-3333-3333-3333-333333333333', 'pagar', 'Maria', 'almoço', '2026-11-05', 'outros', 40.50, now(), now(), now())
            """);

        await migrations.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        var acertos = await banco.ConsultarAsync("SELECT valor, baixado_em IS NOT NULL, frequencia, intervalo_dias FROM acertos ORDER BY id");
        Assert.Equal(
            [(150.00m, false, true, true), (40.50m, true, true, true)],
            acertos.Select(l => ((decimal)l[0]!, (bool)l[1]!, l[2] is null or DBNull, l[3] is null or DBNull)));
        var pagamentos = await banco.ConsultarAsync("SELECT count(*) FROM acertos_pagamentos");
        Assert.Equal(0L, (long)pagamentos.Single()[0]!);
    }
}
