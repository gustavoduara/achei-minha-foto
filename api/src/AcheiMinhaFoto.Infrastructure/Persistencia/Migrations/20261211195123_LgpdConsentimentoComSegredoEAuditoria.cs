using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class LgpdConsentimentoComSegredoEAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "biometria_excluida_em",
                table: "eventos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "segredo_hash",
                table: "consentimentos_lgpd",
                type: "character(64)",
                fixedLength: true,
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "auditoria_lgpd",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consentimento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantidade = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria_lgpd", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_lgpd_evento_id_criado_em",
                table: "auditoria_lgpd",
                columns: new[] { "evento_id", "criado_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria_lgpd");

            migrationBuilder.DropColumn(
                name: "biometria_excluida_em",
                table: "eventos");

            migrationBuilder.DropColumn(
                name: "segredo_hash",
                table: "consentimentos_lgpd");
        }
    }
}
