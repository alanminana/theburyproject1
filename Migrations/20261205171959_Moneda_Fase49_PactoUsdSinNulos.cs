using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_PactoUsdSinNulos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas",
                sql: "([CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL) OR ([CotizacionPactada] IS NOT NULL AND [CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones",
                sql: "[MonedaComercial] = 0 OR ([CotizacionPactada] IS NOT NULL AND [CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL AND [TotalPactadoUsd] IS NOT NULL AND [TotalPactadoUsd] > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ventas_PactoUsdCompleto",
                table: "Ventas",
                sql: "([CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL) OR ([CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cotizaciones_PactoUsdCompleto",
                table: "Cotizaciones",
                sql: "[MonedaComercial] = 0 OR ([CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL AND [TotalPactadoUsd] > 0)");
        }
    }
}
