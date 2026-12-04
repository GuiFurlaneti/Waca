using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DetalhesDaVaquinha : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "detalhes_vaquinha",
                columns: table => new
                {
                    vaquinha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    imagem = table.Column<byte[]>(type: "bytea", nullable: true),
                    imagem_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_detalhes_vaquinha", x => x.vaquinha_id);
                    table.CheckConstraint("ck_detalhes_vaquinha_imagem", "(imagem IS NULL) = (imagem_tipo IS NULL)");
                    table.CheckConstraint("ck_detalhes_vaquinha_imagem_tamanho", "imagem IS NULL OR octet_length(imagem) <= 1048576");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "detalhes_vaquinha");
        }
    }
}
