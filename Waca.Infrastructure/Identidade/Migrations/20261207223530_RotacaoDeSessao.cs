using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Identidade.Migrations
{
    /// <inheritdoc />
    public partial class RotacaoDeSessao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmada_em",
                schema: "identidade",
                table: "sessoes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "geracao",
                schema: "identidade",
                table: "sessoes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "geracao_confirmada",
                schema: "identidade",
                table: "sessoes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rodada_em",
                schema: "identidade",
                table: "sessoes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_geracao",
                schema: "identidade",
                table: "sessoes",
                sql: "geracao_confirmada >= 0 AND geracao_confirmada <= geracao");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_geracao",
                schema: "identidade",
                table: "sessoes");

            migrationBuilder.DropColumn(
                name: "confirmada_em",
                schema: "identidade",
                table: "sessoes");

            migrationBuilder.DropColumn(
                name: "geracao",
                schema: "identidade",
                table: "sessoes");

            migrationBuilder.DropColumn(
                name: "geracao_confirmada",
                schema: "identidade",
                table: "sessoes");

            migrationBuilder.DropColumn(
                name: "rodada_em",
                schema: "identidade",
                table: "sessoes");
        }
    }
}
