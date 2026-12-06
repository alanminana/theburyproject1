using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Credito_Dolarizacion_Fase4_Modelo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ImporteAplicadoCuotaUsd",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteAplicadoPunitorioUsd",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteUsdAcreditado",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TipoCambioCobro",
                table: "PagosCuota",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoCambioCobroId",
                table: "PagosCuota",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoCambioVencidoAutorizadoPor",
                table: "PagosCuota",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TipoCambioVencidoAutorizadoUtc",
                table: "PagosCuota",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoCambioVencidoMotivo",
                table: "PagosCuota",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoCapitalUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoInteresUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoPagadoUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoPunitorioUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoTotalUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AceptacionDolaresPor",
                table: "Creditos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AceptacionDolaresUtc",
                table: "Creditos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaTipoCambioOrigenUtc",
                table: "Creditos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Modalidad",
                table: "Creditos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoFinanciadoUsd",
                table: "Creditos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoPendienteUsd",
                table: "Creditos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TipoCambioOrigen",
                table: "Creditos",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoCambioOrigenId",
                table: "Creditos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CreditosEnDolaresHabilitados",
                table: "ConfiguracionesMoneda",
                type: "bit",
                nullable: false,
                defaultValue: false);
            // La semilla de ConfiguracionesMoneda no necesita UpdateData: la columna nace con DEFAULT 0 (apagado) y un UpdateData en el mismo
            // batch que el ADD COLUMN falla en un script ("Invalid column name").

            // Batch propio (EXEC): el CHECK referencia columnas agregadas por esta misma migracion y, en un script,
            // compartiria batch con los ADD COLUMN ("Invalid column name"). Ver MigrationBuilderSqlExtensions.
            migrationBuilder.SqlDiferido("ALTER TABLE [PagosCuota] ADD CONSTRAINT [CK_PagosCuota_Usd_Coherente] CHECK (" + "([TipoCambioCobro] IS NULL AND [ImporteUsdAcreditado] IS NULL) OR ([TipoCambioCobro] IS NOT NULL AND [TipoCambioCobro] > 0 AND [ImporteUsdAcreditado] IS NOT NULL AND [ImporteUsdAcreditado] > 0)" + ")");

            // Batch propio (EXEC): el CHECK referencia columnas agregadas por esta misma migracion y, en un script,
            // compartiria batch con los ADD COLUMN ("Invalid column name"). Ver MigrationBuilderSqlExtensions.
            migrationBuilder.SqlDiferido("ALTER TABLE [Cuotas] ADD CONSTRAINT [CK_Cuotas_Usd_Coherente] CHECK (" + "([MontoCapitalUsd] IS NULL AND [MontoInteresUsd] IS NULL AND [MontoTotalUsd] IS NULL AND [MontoPagadoUsd] IS NULL AND [MontoPunitorioUsd] IS NULL) OR ([MontoCapitalUsd] IS NOT NULL AND [MontoInteresUsd] IS NOT NULL AND [MontoTotalUsd] IS NOT NULL AND [MontoPagadoUsd] IS NOT NULL AND [MontoTotalUsd] = [MontoCapitalUsd] + [MontoInteresUsd] AND [MontoPagadoUsd] >= 0 AND [MontoPagadoUsd] <= [MontoTotalUsd])" + ")");

            // Batch propio (EXEC): el CHECK referencia columnas agregadas por esta misma migracion y, en un script,
            // compartiria batch con los ADD COLUMN ("Invalid column name"). Ver MigrationBuilderSqlExtensions.
            migrationBuilder.SqlDiferido("ALTER TABLE [Creditos] ADD CONSTRAINT [CK_Creditos_Modalidad_Dolares] CHECK (" + "([Modalidad] = 0 AND [MontoFinanciadoUsd] IS NULL AND [TipoCambioOrigen] IS NULL AND [SaldoPendienteUsd] IS NULL) OR ([Modalidad] = 1 AND [MontoFinanciadoUsd] IS NOT NULL AND [MontoFinanciadoUsd] > 0 AND [TipoCambioOrigen] IS NOT NULL AND [TipoCambioOrigen] > 0)" + ")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PagosCuota_Usd_Coherente",
                table: "PagosCuota");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cuotas_Usd_Coherente",
                table: "Cuotas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Creditos_Modalidad_Dolares",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "ImporteAplicadoCuotaUsd",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "ImporteAplicadoPunitorioUsd",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "ImporteUsdAcreditado",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "TipoCambioCobro",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "TipoCambioCobroId",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "TipoCambioVencidoAutorizadoPor",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "TipoCambioVencidoAutorizadoUtc",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "TipoCambioVencidoMotivo",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "MontoCapitalUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "MontoInteresUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "MontoPagadoUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "MontoPunitorioUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "MontoTotalUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "AceptacionDolaresPor",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AceptacionDolaresUtc",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "FechaTipoCambioOrigenUtc",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "Modalidad",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "MontoFinanciadoUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "SaldoPendienteUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "TipoCambioOrigen",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "TipoCambioOrigenId",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "CreditosEnDolaresHabilitados",
                table: "ConfiguracionesMoneda");
        }
    }
}
