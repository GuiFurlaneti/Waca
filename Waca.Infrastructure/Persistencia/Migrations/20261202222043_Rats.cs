using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Rats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "rats",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "rats_convites",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rats_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    convidado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    respondido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    aceito = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats_convites", x => x.id);
                    table.CheckConstraint("ck_rats_convites_resposta", "(respondido_em IS NULL) = (aceito IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "rats_lancamentos",
                columns: table => new
                {
                    operacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rats_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variacao = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    saldo_anterior = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    saldo_depois = table.Column<decimal>(type: "numeric(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats_lancamentos", x => new { x.operacao_id, x.pessoa_id });
                    table.CheckConstraint("ck_rats_lancamentos_saldo", "saldo_depois = saldo_anterior + variacao");
                });

            migrationBuilder.CreateTable(
                name: "rats_membros",
                columns: table => new
                {
                    rats_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entrou_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats_membros", x => new { x.rats_id, x.pessoa_id });
                });

            migrationBuilder.CreateTable(
                name: "rats_operacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rats_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    descricao = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    de_id = table.Column<Guid>(type: "uuid", nullable: true),
                    para_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data = table.Column<DateOnly>(type: "date", nullable: true),
                    observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    justificativa = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estorna_id = table.Column<Guid>(type: "uuid", nullable: true),
                    chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats_operacoes", x => x.id);
                    table.CheckConstraint("ck_rats_operacoes_valor", "valor > 0");
                });

            migrationBuilder.CreateTable(
                name: "rats_parcelas",
                columns: table => new
                {
                    operacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rats_parcelas", x => new { x.operacao_id, x.pessoa_id });
                });

            migrationBuilder.CreateIndex(
                name: "ux_rats_convites_pendente",
                table: "rats_convites",
                columns: new[] { "rats_id", "pessoa_id" },
                unique: true,
                filter: "respondido_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_rats_lancamentos_rats_id",
                table: "rats_lancamentos",
                column: "rats_id");

            migrationBuilder.CreateIndex(
                name: "ix_rats_membros_pessoa_id",
                table: "rats_membros",
                column: "pessoa_id");

            migrationBuilder.CreateIndex(
                name: "ix_rats_operacoes_rats_id",
                table: "rats_operacoes",
                column: "rats_id");

            migrationBuilder.CreateIndex(
                name: "ux_rats_operacoes_chave",
                table: "rats_operacoes",
                columns: new[] { "rats_id", "autor_id", "chave" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_rats_operacoes_estorna_id",
                table: "rats_operacoes",
                column: "estorna_id",
                unique: true);

            // Livro-razão imutável: nada é atualizado nem apagado; correções são novas operações (estorno).
            migrationBuilder.Sql(@"
CREATE FUNCTION rats_registro_imutavel() RETURNS trigger LANGUAGE plpgsql AS $f$
BEGIN
    RAISE EXCEPTION 'registro imutavel do Rats';
END $f$;
CREATE TRIGGER rats_operacoes_imutaveis BEFORE UPDATE OR DELETE OR TRUNCATE ON rats_operacoes
    FOR EACH STATEMENT EXECUTE FUNCTION rats_registro_imutavel();
CREATE TRIGGER rats_lancamentos_imutaveis BEFORE UPDATE OR DELETE OR TRUNCATE ON rats_lancamentos
    FOR EACH STATEMENT EXECUTE FUNCTION rats_registro_imutavel();
CREATE TRIGGER rats_parcelas_imutaveis BEFORE UPDATE OR DELETE OR TRUNCATE ON rats_parcelas
    FOR EACH STATEMENT EXECUTE FUNCTION rats_registro_imutavel();

-- Verificada no commit: as variacoes de cada operacao somam zero.
CREATE FUNCTION rats_soma_zero() RETURNS trigger LANGUAGE plpgsql AS $f$
BEGIN
    IF (SELECT coalesce(sum(variacao), 0) FROM rats_lancamentos WHERE operacao_id = NEW.operacao_id) <> 0 THEN
        RAISE EXCEPTION 'os lancamentos da operacao nao somam zero';
    END IF;
    RETURN NULL;
END $f$;
CREATE CONSTRAINT TRIGGER rats_lancamentos_somam_zero AFTER INSERT ON rats_lancamentos
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rats_soma_zero();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rats");

            migrationBuilder.DropTable(
                name: "rats_convites");

            migrationBuilder.DropTable(
                name: "rats_lancamentos");

            migrationBuilder.DropTable(
                name: "rats_membros");

            migrationBuilder.DropTable(
                name: "rats_operacoes");

            migrationBuilder.DropTable(
                name: "rats_parcelas");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS rats_registro_imutavel(); DROP FUNCTION IF EXISTS rats_soma_zero();");
        }
    }
}
