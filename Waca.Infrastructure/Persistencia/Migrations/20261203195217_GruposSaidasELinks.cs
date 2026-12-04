using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GruposSaidasELinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_participacoes_vaquinha_id_pessoa_id",
                table: "participacoes");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "saiu_em",
                table: "rats_membros",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "saiu_em",
                table: "participacoes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "links_convite",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    token_cifrado = table.Column<string>(type: "text", nullable: false),
                    cota = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revogado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    usos = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_links_convite", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pendencias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    saida_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decisao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    decidida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decidida_por = table.Column<Guid>(type: "uuid", nullable: true),
                    decidida_por_nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pendencias", x => x.id);
                    table.CheckConstraint("ck_pendencias_decisao", "(decisao IS NULL) = (decidida_em IS NULL) AND valor > 0");
                });

            migrationBuilder.CreateTable(
                name: "pendencias_partes",
                columns: table => new
                {
                    pendencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pendencias_partes", x => new { x.pendencia_id, x.pessoa_id });
                });

            migrationBuilder.CreateTable(
                name: "saidas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    voluntaria = table.Column<bool>(type: "boolean", nullable: false),
                    observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saidas", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_vaquinha_id_pessoa_id",
                table: "participacoes",
                columns: new[] { "vaquinha_id", "pessoa_id" },
                unique: true,
                filter: "saiu_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_links_convite_grupo_id",
                table: "links_convite",
                column: "grupo_id");

            migrationBuilder.CreateIndex(
                name: "ux_links_convite_token_hash",
                table: "links_convite",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pendencias_grupo_id",
                table: "pendencias",
                column: "grupo_id");

            migrationBuilder.CreateIndex(
                name: "ix_saidas_grupo_id_em",
                table: "saidas",
                columns: new[] { "grupo_id", "em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "links_convite");

            migrationBuilder.DropTable(
                name: "pendencias");

            migrationBuilder.DropTable(
                name: "pendencias_partes");

            migrationBuilder.DropTable(
                name: "saidas");

            migrationBuilder.DropIndex(
                name: "ux_participacoes_vaquinha_id_pessoa_id",
                table: "participacoes");

            migrationBuilder.DropColumn(
                name: "saiu_em",
                table: "rats_membros");

            migrationBuilder.DropColumn(
                name: "saiu_em",
                table: "participacoes");

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_vaquinha_id_pessoa_id",
                table: "participacoes",
                columns: new[] { "vaquinha_id", "pessoa_id" },
                unique: true);
        }
    }
}
