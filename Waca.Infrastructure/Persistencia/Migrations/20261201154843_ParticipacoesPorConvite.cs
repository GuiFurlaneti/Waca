using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ParticipacoesPorConvite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "aceito_em",
                table: "convites",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "recusado_em",
                table: "convites",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "participacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vaquinha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    convite_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ativada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participacoes", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_convites_estado_final",
                table: "convites",
                sql: "num_nonnulls(revogado_em, aceito_em, recusado_em) <= 1");

            migrationBuilder.CreateIndex(
                name: "ix_participacoes_pessoa_id",
                table: "participacoes",
                column: "pessoa_id");

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_convite_id",
                table: "participacoes",
                column: "convite_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_vaquinha_id_pessoa_id",
                table: "participacoes",
                columns: new[] { "vaquinha_id", "pessoa_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "participacoes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_convites_estado_final",
                table: "convites");

            migrationBuilder.DropColumn(
                name: "aceito_em",
                table: "convites");

            migrationBuilder.DropColumn(
                name: "recusado_em",
                table: "convites");
        }
    }
}
