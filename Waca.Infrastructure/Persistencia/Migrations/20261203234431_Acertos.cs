using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Acertos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "acertos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    dono_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descricao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    categoria = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    chave_pix_cifrada = table.Column<string>(type: "text", nullable: true),
                    chave_de_criacao = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    baixado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acertos", x => x.id);
                    table.CheckConstraint("ck_acertos_tipo", "tipo IN ('receber', 'pagar')");
                    table.CheckConstraint("ck_acertos_valor", "valor > 0");
                });

            migrationBuilder.CreateTable(
                name: "acertos_alteracoes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    acerto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    anterior = table.Column<string>(type: "text", nullable: true),
                    novo = table.Column<string>(type: "text", nullable: true),
                    alterado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acertos_alteracoes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_acertos_dono_id",
                table: "acertos",
                column: "dono_id");

            migrationBuilder.CreateIndex(
                name: "ux_acertos_chave_de_criacao",
                table: "acertos",
                columns: new[] { "dono_id", "chave_de_criacao" },
                unique: true,
                filter: "chave_de_criacao IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_acertos_alteracoes_acerto_id",
                table: "acertos_alteracoes",
                column: "acerto_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acertos");

            migrationBuilder.DropTable(
                name: "acertos_alteracoes");
        }
    }
}
