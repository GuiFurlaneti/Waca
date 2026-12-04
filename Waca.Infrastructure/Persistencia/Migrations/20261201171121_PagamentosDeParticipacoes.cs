using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PagamentosDeParticipacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pagamentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    participacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    declarado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    declarado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decidido_por = table.Column<Guid>(type: "uuid", nullable: true),
                    decidido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    justificativa = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pagamentos", x => x.id);
                    table.CheckConstraint("ck_pagamentos_decisao", "(status = 'AguardandoConfirmacao' AND decidido_por IS NULL AND decidido_em IS NULL AND justificativa IS NULL) OR (status = 'Confirmado' AND decidido_por IS NOT NULL AND decidido_em IS NOT NULL AND justificativa IS NULL) OR (status = 'Rejeitado' AND decidido_por IS NOT NULL AND decidido_em IS NOT NULL AND justificativa IS NOT NULL AND btrim(justificativa) <> '')");
                    table.CheckConstraint("ck_pagamentos_status", "status IN ('AguardandoConfirmacao', 'Confirmado', 'Rejeitado')");
                    table.CheckConstraint("ck_pagamentos_valor_positivo", "valor > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_pagamentos_participacao_id",
                table: "pagamentos",
                column: "participacao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pagamentos");
        }
    }
}
