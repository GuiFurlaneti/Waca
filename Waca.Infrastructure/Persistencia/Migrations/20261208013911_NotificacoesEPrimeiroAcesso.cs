using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class NotificacoesEPrimeiroAcesso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "primeiro_acesso",
                table: "perfis",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "notificacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    modo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    categoria = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    titulo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descricao = table.Column<string>(type: "text", nullable: false),
                    destino = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    descartada = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notificacoes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notificacoes_preferencias",
                columns: table => new
                {
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    desligadas = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notificacoes_preferencias", x => x.pessoa_id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_perfis_primeiro_acesso",
                table: "perfis",
                sql: "primeiro_acesso IN ('em_andamento', 'concluido', 'ignorado')");

            migrationBuilder.CreateIndex(
                name: "ix_notificacoes_pessoa_data",
                table: "notificacoes",
                columns: new[] { "pessoa_id", "criada_em" });

            migrationBuilder.CreateIndex(
                name: "ux_notificacoes_pessoa_chave",
                table: "notificacoes",
                columns: new[] { "pessoa_id", "chave" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notificacoes");

            migrationBuilder.DropTable(
                name: "notificacoes_preferencias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_perfis_primeiro_acesso",
                table: "perfis");

            migrationBuilder.DropColumn(
                name: "primeiro_acesso",
                table: "perfis");
        }
    }
}
