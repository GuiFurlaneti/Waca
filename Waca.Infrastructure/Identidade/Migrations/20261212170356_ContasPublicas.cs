using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Identidade.Migrations
{
    /// <inheritdoc />
    public partial class ContasPublicas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "emails_pendentes",
                schema: "identidade",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    modelo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    conteudo_protegido = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    enviar_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    proxima_tentativa_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tentativas = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    descartado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ultimo_erro = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    id_no_provedor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_emails_pendentes", x => x.id);
                    table.CheckConstraint("ck_emails_pendentes_modelo", "modelo IN ('confirmacao', 'redefinicao', 'senha_alterada', 'associacao')");
                    table.CheckConstraint("ck_emails_pendentes_prazo", "enviar_ate > criado_em");
                    table.CheckConstraint("ck_emails_pendentes_tentativas", "tentativas >= 0");
                });

            migrationBuilder.CreateTable(
                name: "tokens_de_conta",
                schema: "identidade",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finalidade = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    email_normalizado = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invalidado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tentativas = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    dados_protegidos = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tokens_de_conta", x => x.id);
                    table.CheckConstraint("ck_tokens_de_conta_email", "email_normalizado <> ''");
                    table.CheckConstraint("ck_tokens_de_conta_finalidade", "finalidade IN ('confirmacao_email', 'redefinicao_senha', 'associacao_email')");
                    table.CheckConstraint("ck_tokens_de_conta_hash", "octet_length(hash) = 32");
                    table.CheckConstraint("ck_tokens_de_conta_tentativas", "tentativas >= 0");
                    table.CheckConstraint("ck_tokens_de_conta_validade", "expira_em > criado_em");
                    table.ForeignKey(
                        name: "fk_tokens_de_conta_pessoa",
                        column: x => x.pessoa_id,
                        principalSchema: "identidade",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_emails_pendentes_criado_em",
                schema: "identidade",
                table: "emails_pendentes",
                column: "criado_em");

            migrationBuilder.CreateIndex(
                name: "ix_emails_pendentes_fila",
                schema: "identidade",
                table: "emails_pendentes",
                column: "proxima_tentativa_em",
                filter: "enviado_em IS NULL AND descartado_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tokens_de_conta_expira_em",
                schema: "identidade",
                table: "tokens_de_conta",
                column: "expira_em");

            migrationBuilder.CreateIndex(
                name: "ix_tokens_de_conta_pessoa_finalidade",
                schema: "identidade",
                table: "tokens_de_conta",
                columns: new[] { "pessoa_id", "finalidade", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ux_tokens_de_conta_hash",
                schema: "identidade",
                table: "tokens_de_conta",
                column: "hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "emails_pendentes",
                schema: "identidade");

            migrationBuilder.DropTable(
                name: "tokens_de_conta",
                schema: "identidade");
        }
    }
}
