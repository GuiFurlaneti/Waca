using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PermissoesECategorias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "somente_criador_registra",
                table: "vaquinhas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "categoria",
                table: "rats_operacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "somente_criador_registra",
                table: "rats",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "categoria",
                table: "pagamentos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "chave",
                table: "pagamentos",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "data_da_despesa",
                table: "pagamentos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "efetivado_pela_regra",
                table: "pagamentos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "excluido_em",
                table: "pagamentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "excluido_por",
                table: "pagamentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "substitui_id",
                table: "pagamentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "titulo",
                table: "pagamentos",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_pagamentos_chave",
                table: "pagamentos",
                columns: new[] { "declarado_por", "chave" },
                unique: true);

            // Fim da aprovação (decisão do proprietário): o que estava aguardando passa a valer, marcado como efetivado
            // pela mudança de regra, em nome do organizador. Recusados permanecem no histórico, sem contar.
            migrationBuilder.Sql(
                """
                UPDATE pagamentos p
                SET status = 'Confirmado', decidido_por = v.organizador_id, decidido_em = now(), efetivado_pela_regra = true
                FROM participacoes pa
                JOIN vaquinhas v ON v.id = pa.vaquinha_id
                WHERE pa.id = p.participacao_id AND p.status = 'AguardandoConfirmacao';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_pagamentos_chave",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "somente_criador_registra",
                table: "vaquinhas");

            migrationBuilder.DropColumn(
                name: "categoria",
                table: "rats_operacoes");

            migrationBuilder.DropColumn(
                name: "somente_criador_registra",
                table: "rats");

            migrationBuilder.DropColumn(
                name: "categoria",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "chave",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "data_da_despesa",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "efetivado_pela_regra",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "excluido_em",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "excluido_por",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "substitui_id",
                table: "pagamentos");

            migrationBuilder.DropColumn(
                name: "titulo",
                table: "pagamentos");
        }
    }
}
