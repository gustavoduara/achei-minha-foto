using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AcheiMinhaFoto.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PedidoComTokenECobranca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cobranca_id",
                table: "pedidos",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expira_em",
                table: "pedidos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "pix_copia_e_cola",
                table: "pedidos",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provedor",
                table: "pedidos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "segredo_hash",
                table: "pedidos",
                type: "char(64)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "cobrancas_simuladas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cobrancas_simuladas", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pedidos_provedor_cobranca_id",
                table: "pedidos",
                columns: new[] { "provedor", "cobranca_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pedidos_status_pago_em",
                table: "pedidos",
                columns: new[] { "status", "pago_em" });

            migrationBuilder.CreateIndex(
                name: "ix_cobrancas_simuladas_pedido_id",
                table: "cobrancas_simuladas",
                column: "pedido_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cobrancas_simuladas");

            migrationBuilder.DropIndex(
                name: "ix_pedidos_provedor_cobranca_id",
                table: "pedidos");

            migrationBuilder.DropIndex(
                name: "ix_pedidos_status_pago_em",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "cobranca_id",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "expira_em",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "pix_copia_e_cola",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "provedor",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "segredo_hash",
                table: "pedidos");
        }
    }
}
