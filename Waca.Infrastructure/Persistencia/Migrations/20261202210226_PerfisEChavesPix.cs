using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PerfisEChavesPix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "chaves_pix",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    valor_cifrado = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chaves_pix", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "perfis",
                columns: table => new
                {
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cpf_cifrado = table.Column<string>(type: "text", nullable: true),
                    foto = table.Column<byte[]>(type: "bytea", nullable: true),
                    foto_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_perfis", x => x.pessoa_id);
                    table.CheckConstraint("ck_perfis_foto", "(foto IS NULL) = (foto_tipo IS NULL)");
                    table.CheckConstraint("ck_perfis_foto_tamanho", "foto IS NULL OR octet_length(foto) <= 1048576");
                });

            migrationBuilder.CreateIndex(
                name: "ix_chaves_pix_pessoa_id",
                table: "chaves_pix",
                column: "pessoa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chaves_pix");

            migrationBuilder.DropTable(
                name: "perfis");
        }
    }
}
