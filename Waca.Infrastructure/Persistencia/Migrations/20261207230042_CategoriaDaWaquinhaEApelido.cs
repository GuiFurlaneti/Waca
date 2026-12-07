using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CategoriaDaWaquinhaEApelido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "categoria",
                table: "vaquinhas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "apelido",
                table: "perfis",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            // Quem já tem nome passa a ter o apelido igual a ele; nenhum apelido existente é sobrescrito.
            migrationBuilder.Sql("UPDATE perfis SET apelido = nome WHERE apelido IS NULL AND nome IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "categoria",
                table: "vaquinhas");

            migrationBuilder.DropColumn(
                name: "apelido",
                table: "perfis");
        }
    }
}
