using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_VentaComercialUsd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionPactada",
                table: "Ventas",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CotizacionPactadaFechaUtc",
                table: "Ventas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CotizacionPactadaFuente",
                table: "Ventas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionPactadaId",
                table: "Ventas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaComercial",
                table: "Ventas",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPactadoUsd",
                table: "Ventas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionFactura",
                table: "Facturas",
                type: "decimal(18,4)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CotizacionFacturaFechaUtc",
                table: "Facturas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CotizacionFacturaFuente",
                table: "Facturas",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionFacturaId",
                table: "Facturas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPactadoUsd",
                table: "Facturas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_CotizacionPactadaId",
                table: "Ventas",
                column: "CotizacionPactadaId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_MonedaComercial",
                table: "Ventas",
                sql: "[MonedaComercial] IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_PactoSoloUsd",
                table: "Ventas",
                sql: "[MonedaComercial] = 1 OR ([TotalPactadoUsd] IS NULL AND [CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas",
                sql: "([CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL) OR ([CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_TotalPactadoUsd",
                table: "Ventas",
                sql: "[TotalPactadoUsd] IS NULL OR [TotalPactadoUsd] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_CotizacionFacturaId",
                table: "Facturas",
                column: "CotizacionFacturaId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Facturas_CotizacionFactura",
                table: "Facturas",
                sql: "([CotizacionFactura] IS NULL AND [CotizacionFacturaId] IS NULL) OR ([CotizacionFactura] > 0 AND [CotizacionFacturaId] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Facturas_CotizacionesDolar_CotizacionFacturaId",
                table: "Facturas",
                column: "CotizacionFacturaId",
                principalTable: "CotizacionesDolar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Ventas_CotizacionesDolar_CotizacionPactadaId",
                table: "Ventas",
                column: "CotizacionPactadaId",
                principalTable: "CotizacionesDolar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facturas_CotizacionesDolar_CotizacionFacturaId",
                table: "Facturas");

            migrationBuilder.DropForeignKey(
                name: "FK_Ventas_CotizacionesDolar_CotizacionPactadaId",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_CotizacionPactadaId",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_MonedaComercial",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_PactoSoloUsd",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_TotalPactadoUsd",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_CotizacionFacturaId",
                table: "Facturas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Facturas_CotizacionFactura",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "CotizacionPactada",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaFechaUtc",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaFuente",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaId",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MonedaComercial",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "TotalPactadoUsd",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "CotizacionFactura",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "CotizacionFacturaFechaUtc",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "CotizacionFacturaFuente",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "CotizacionFacturaId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "TotalPactadoUsd",
                table: "Facturas");
        }
    }
}
