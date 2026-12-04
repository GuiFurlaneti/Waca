using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CotaDaParticipacaoEAlteracoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cota",
                table: "participacoes",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            // Participações já existentes: a cota vigente é a do convite aceito (ainda não houve alteração).
            migrationBuilder.Sql(
                "UPDATE participacoes p SET cota = c.cota FROM convites c WHERE c.id = p.convite_id;");

            migrationBuilder.CreateTable(
                name: "alteracoes_cota",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    participacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor_anterior = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    novo_valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    alterado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    alterado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alteracoes_cota", x => x.id);
                    table.CheckConstraint("ck_alteracoes_cota_valores", "valor_anterior > 0 AND novo_valor > 0 AND valor_anterior <> novo_valor");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_participacoes_cota_positiva",
                table: "participacoes",
                sql: "cota > 0");

            migrationBuilder.CreateIndex(
                name: "ix_alteracoes_cota_participacao_id",
                table: "alteracoes_cota",
                column: "participacao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alteracoes_cota");

            migrationBuilder.DropCheckConstraint(
                name: "ck_participacoes_cota_positiva",
                table: "participacoes");

            migrationBuilder.DropColumn(
                name: "cota",
                table: "participacoes");
        }
    }
}
