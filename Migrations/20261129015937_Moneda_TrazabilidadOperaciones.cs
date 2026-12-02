using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_TrazabilidadOperaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionAplicada",
                table: "Ventas",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoUnitarioUsd",
                table: "VentaDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUnitarioUsd",
                table: "VentaDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionAplicada",
                table: "Cotizaciones",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUnitarioUsd",
                table: "CotizacionDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CotizacionAplicada",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "CostoUnitarioUsd",
                table: "VentaDetalles");

            migrationBuilder.DropColumn(
                name: "PrecioUnitarioUsd",
                table: "VentaDetalles");

            migrationBuilder.DropColumn(
                name: "CotizacionAplicada",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "PrecioUnitarioUsd",
                table: "CotizacionDetalles");
        }
    }
}
