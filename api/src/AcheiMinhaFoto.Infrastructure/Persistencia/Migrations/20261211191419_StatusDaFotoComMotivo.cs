using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class StatusDaFotoComMotivo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "motivo_da_falha",
                table: "fotos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "status_alterado_em",
                table: "fotos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            // fotos antigas: a última mudança conhecida é a criação
            migrationBuilder.Sql("UPDATE fotos SET status_alterado_em = criado_em");

            migrationBuilder.CreateIndex(
                name: "ix_fotos_status_status_alterado_em",
                table: "fotos",
                columns: new[] { "status", "status_alterado_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_fotos_status_status_alterado_em",
                table: "fotos");

            migrationBuilder.DropColumn(
                name: "motivo_da_falha",
                table: "fotos");

            migrationBuilder.DropColumn(
                name: "status_alterado_em",
                table: "fotos");
        }
    }
}
