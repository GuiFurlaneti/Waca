using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdministradoresEFaltantes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "exibir_faltantes",
                table: "vaquinhas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "administradores_de_grupo",
                columns: table => new
                {
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    concedido_por = table.Column<Guid>(type: "uuid", nullable: false),
                    concedido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_administradores_de_grupo", x => new { x.grupo_id, x.pessoa_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_administradores_de_grupo_pessoa_id",
                table: "administradores_de_grupo",
                column: "pessoa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "administradores_de_grupo");

            migrationBuilder.DropColumn(
                name: "exibir_faltantes",
                table: "vaquinhas");
        }
    }
}
