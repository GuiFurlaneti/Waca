using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PlanejamentoEParcelas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cota_por_participante",
                table: "vaquinhas",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "valor_prospectado",
                table: "vaquinhas",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "parcela",
                table: "acertos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "parcelamento_id",
                table: "acertos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "parcelas",
                table: "acertos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vaquinhas_cota_por_participante",
                table: "vaquinhas",
                sql: "cota_por_participante IS NULL OR cota_por_participante > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vaquinhas_valor_prospectado",
                table: "vaquinhas",
                sql: "valor_prospectado IS NULL OR valor_prospectado > 0");

            migrationBuilder.CreateIndex(
                name: "ix_acertos_parcelamento_id",
                table: "acertos",
                column: "parcelamento_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_acertos_parcela",
                table: "acertos",
                sql: "(parcelamento_id IS NULL AND parcela IS NULL AND parcelas IS NULL) OR (parcelamento_id IS NOT NULL AND parcela >= 1 AND parcelas >= parcela)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vaquinhas_cota_por_participante",
                table: "vaquinhas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_vaquinhas_valor_prospectado",
                table: "vaquinhas");

            migrationBuilder.DropIndex(
                name: "ix_acertos_parcelamento_id",
                table: "acertos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_acertos_parcela",
                table: "acertos");

            migrationBuilder.DropColumn(
                name: "cota_por_participante",
                table: "vaquinhas");

            migrationBuilder.DropColumn(
                name: "valor_prospectado",
                table: "vaquinhas");

            migrationBuilder.DropColumn(
                name: "parcela",
                table: "acertos");

            migrationBuilder.DropColumn(
                name: "parcelamento_id",
                table: "acertos");

            migrationBuilder.DropColumn(
                name: "parcelas",
                table: "acertos");
        }
    }
}
