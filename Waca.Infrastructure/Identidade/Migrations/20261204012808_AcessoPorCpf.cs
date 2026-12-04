using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waca.Infrastructure.Identidade.Migrations
{
    /// <inheritdoc />
    public partial class AcessoPorCpf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);

            migrationBuilder.AddColumn<string>(
                name: "CpfIndice",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CriadaEm",
                schema: "identidade",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CriadaPor",
                schema: "identidade",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Papel",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "usuario");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_CpfIndice",
                schema: "identidade",
                table: "AspNetUsers",
                column: "CpfIndice",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_Papel",
                schema: "identidade",
                table: "AspNetUsers",
                sql: "\"Papel\" IN ('usuario', 'admin')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_CpfIndice",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Papel",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CpfIndice",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CriadaEm",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CriadaPor",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "Papel",
                schema: "identidade",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "identidade",
                table: "AspNetUsers",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);
        }
    }
}
