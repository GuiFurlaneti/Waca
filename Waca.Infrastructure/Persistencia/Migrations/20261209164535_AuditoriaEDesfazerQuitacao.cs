using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AuditoriaEDesfazerQuitacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "motivo_cancelamento",
                table: "acertos_pagamentos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "auditoria_administrativa",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    administrador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operacao = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    campos = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ocorrido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria_administrativa", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_administrativa_data",
                table: "auditoria_administrativa",
                column: "ocorrido_em");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_administrativa_usuario",
                table: "auditoria_administrativa",
                columns: new[] { "usuario_id", "ocorrido_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria_administrativa");

            migrationBuilder.DropColumn(
                name: "motivo_cancelamento",
                table: "acertos_pagamentos");
        }
    }
}
