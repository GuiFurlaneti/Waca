using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CarneEPagamentosDeAcertos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "frequencia",
                table: "acertos",
                type: "character varying(13)",
                maxLength: 13,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intervalo_dias",
                table: "acertos",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "acertos_pagamentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    acerto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    observacao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    chave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cancelado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acertos_pagamentos", x => x.id);
                    table.CheckConstraint("ck_acertos_pagamentos_valor", "valor > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_acertos_pagamentos_acerto_id",
                table: "acertos_pagamentos",
                column: "acerto_id");

            migrationBuilder.CreateIndex(
                name: "ux_acertos_pagamentos_chave",
                table: "acertos_pagamentos",
                columns: new[] { "acerto_id", "chave" },
                unique: true,
                filter: "chave IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acertos_pagamentos");

            migrationBuilder.DropColumn(
                name: "frequencia",
                table: "acertos");

            migrationBuilder.DropColumn(
                name: "intervalo_dias",
                table: "acertos");
        }
    }
}
