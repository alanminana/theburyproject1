using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_PresupuestoUsd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionPactada",
                table: "Cotizaciones",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CotizacionPactadaFechaUtc",
                table: "Cotizaciones",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CotizacionPactadaFuente",
                table: "Cotizaciones",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionPactadaId",
                table: "Cotizaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaComercial",
                table: "Cotizaciones",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPactadoUsd",
                table: "Cotizaciones",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUnitarioPactadoUsd",
                table: "CotizacionDetalles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cotizaciones_CotizacionPactadaId",
                table: "Cotizaciones",
                column: "CotizacionPactadaId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cotizaciones_MonedaComercial",
                table: "Cotizaciones",
                sql: "[MonedaComercial] IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cotizaciones_PactoSoloUsd",
                table: "Cotizaciones",
                sql: "[MonedaComercial] = 1 OR ([TotalPactadoUsd] IS NULL AND [CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones",
                sql: "[MonedaComercial] = 0 OR ([CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL AND [TotalPactadoUsd] > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CotizacionDetalles_PrecioPactadoUsd",
                table: "CotizacionDetalles",
                sql: "[PrecioUnitarioPactadoUsd] IS NULL OR [PrecioUnitarioPactadoUsd] >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Cotizaciones_CotizacionesDolar_CotizacionPactadaId",
                table: "Cotizaciones",
                column: "CotizacionPactadaId",
                principalTable: "CotizacionesDolar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cotizaciones_CotizacionesDolar_CotizacionPactadaId",
                table: "Cotizaciones");

            migrationBuilder.DropIndex(
                name: "IX_Cotizaciones_CotizacionPactadaId",
                table: "Cotizaciones");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cotizaciones_MonedaComercial",
                table: "Cotizaciones");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cotizaciones_PactoSoloUsd",
                table: "Cotizaciones");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CotizacionDetalles_PrecioPactadoUsd",
                table: "CotizacionDetalles");

            migrationBuilder.DropColumn(
                name: "CotizacionPactada",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaFechaUtc",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaFuente",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "CotizacionPactadaId",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "MonedaComercial",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "TotalPactadoUsd",
                table: "Cotizaciones");

            migrationBuilder.DropColumn(
                name: "PrecioUnitarioPactadoUsd",
                table: "CotizacionDetalles");
        }
    }
}
