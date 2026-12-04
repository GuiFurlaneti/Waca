using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class EdicaoDeGrupos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "detalhes_rats",
                columns: table => new
                {
                    rats_id = table.Column<Guid>(type: "uuid", nullable: false),
                    imagem = table.Column<byte[]>(type: "bytea", nullable: true),
                    imagem_tipo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_detalhes_rats", x => x.rats_id);
                });

            migrationBuilder.CreateTable(
                name: "edicoes_de_grupo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detalhe = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_edicoes_de_grupo", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_edicoes_de_grupo_grupo_id_em",
                table: "edicoes_de_grupo",
                columns: new[] { "grupo_id", "em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "detalhes_rats");

            migrationBuilder.DropTable(
                name: "edicoes_de_grupo");
        }
    }
}
