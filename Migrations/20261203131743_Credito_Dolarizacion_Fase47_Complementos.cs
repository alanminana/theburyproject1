using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Credito_Dolarizacion_Fase47_Complementos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Cuotas_Usd_Coherente",
                table: "Cuotas");

            migrationBuilder.DropIndex(
                name: "IX_ConfiguracionesPunitorio_VigenteDesde",
                table: "ConfiguracionesPunitorio");

            migrationBuilder.AddColumn<int>(
                name: "Moneda",
                table: "PunitoriosAplicados",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "DiferenciaCambio",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteAjusteMedioPago",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteCobrado",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteCuotaAOrigen",
                table: "PagosCuota",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PorcentajeAjusteMedioPago",
                table: "PagosCuota",
                type: "decimal(8,4)",
                precision: 8,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoGastosUsd",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "GastosAdministrativosUsd",
                table: "Creditos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Moneda",
                table: "ConfiguracionesPunitorio",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "FinanciarGastosDolares",
                table: "ConfiguracionCreditoPersonalCuotas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "GastosAdministrativosDolares",
                table: "ConfiguracionCreditoPersonalCuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaMensualUsd",
                table: "ConfiguracionCreditoPersonalCuotas",
                type: "decimal(8,4)",
                precision: 8,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ComprobantesDiferenciaCambio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PagoCuotaId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Observaciones = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprobantesDiferenciaCambio", x => x.Id);
                    table.CheckConstraint("CK_ComprobantesDiferenciaCambio_Importe", "[Importe] IS NULL OR [Importe] >= 0");
                    table.ForeignKey(
                        name: "FK_ComprobantesDiferenciaCambio_PagosCuota_PagoCuotaId",
                        column: x => x.PagoCuotaId,
                        principalTable: "PagosCuota",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.SqlDiferido("ALTER TABLE [PagosCuota] ADD CONSTRAINT [CK_PagosCuota_Complementos_Usd] CHECK (" + "([ImporteCobrado] IS NULL AND [ImporteAjusteMedioPago] IS NULL AND [DiferenciaCambio] IS NULL) OR ([TipoCambioCobro] IS NOT NULL AND [ImporteCobrado] IS NOT NULL AND [ImporteCobrado] >= 0 AND [ImporteCobrado] = [ImporteTotal] + COALESCE([ImporteAjusteMedioPago], 0))" + ")");

            migrationBuilder.SqlDiferido("ALTER TABLE [Cuotas] ADD CONSTRAINT [CK_Cuotas_Usd_Coherente] CHECK (" + "([MontoCapitalUsd] IS NULL AND [MontoInteresUsd] IS NULL AND [MontoTotalUsd] IS NULL AND [MontoPagadoUsd] IS NULL AND [MontoPunitorioUsd] IS NULL) OR ([MontoCapitalUsd] IS NOT NULL AND [MontoInteresUsd] IS NOT NULL AND [MontoTotalUsd] IS NOT NULL AND [MontoPagadoUsd] IS NOT NULL AND [MontoTotalUsd] = [MontoCapitalUsd] + [MontoInteresUsd] + COALESCE([MontoGastosUsd], 0) AND ([MontoGastosUsd] IS NULL OR [MontoGastosUsd] >= 0) AND [MontoPagadoUsd] >= 0 AND [MontoPagadoUsd] <= [MontoTotalUsd])" + ")");

            migrationBuilder.CreateIndex(
                name: "IX_ConfiguracionesPunitorio_Moneda_VigenteDesde",
                table: "ConfiguracionesPunitorio",
                columns: new[] { "Moneda", "VigenteDesde" },
                unique: true,
                filter: "IsDeleted = 0");

            migrationBuilder.SqlDiferido("ALTER TABLE [ConfiguracionCreditoPersonalCuotas] ADD CONSTRAINT [CK_ConfCreditoPersonalCuota_CondicionesUsd] CHECK (" + "([TasaMensualUsd] IS NULL OR [TasaMensualUsd] >= 0) AND ([GastosAdministrativosDolares] IS NULL OR [GastosAdministrativosDolares] >= 0)" + ")");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesDiferenciaCambio_PagoCuotaId",
                table: "ComprobantesDiferenciaCambio",
                column: "PagoCuotaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComprobantesDiferenciaCambio");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PagosCuota_Complementos_Usd",
                table: "PagosCuota");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cuotas_Usd_Coherente",
                table: "Cuotas");

            migrationBuilder.DropIndex(
                name: "IX_ConfiguracionesPunitorio_Moneda_VigenteDesde",
                table: "ConfiguracionesPunitorio");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConfCreditoPersonalCuota_CondicionesUsd",
                table: "ConfiguracionCreditoPersonalCuotas");

            migrationBuilder.DropColumn(
                name: "Moneda",
                table: "PunitoriosAplicados");

            migrationBuilder.DropColumn(
                name: "DiferenciaCambio",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "ImporteAjusteMedioPago",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "ImporteCobrado",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "ImporteCuotaAOrigen",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "PorcentajeAjusteMedioPago",
                table: "PagosCuota");

            migrationBuilder.DropColumn(
                name: "MontoGastosUsd",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "GastosAdministrativosUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "Moneda",
                table: "ConfiguracionesPunitorio");

            migrationBuilder.DropColumn(
                name: "FinanciarGastosDolares",
                table: "ConfiguracionCreditoPersonalCuotas");

            migrationBuilder.DropColumn(
                name: "GastosAdministrativosDolares",
                table: "ConfiguracionCreditoPersonalCuotas");

            migrationBuilder.DropColumn(
                name: "TasaMensualUsd",
                table: "ConfiguracionCreditoPersonalCuotas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cuotas_Usd_Coherente",
                table: "Cuotas",
                sql: "([MontoCapitalUsd] IS NULL AND [MontoInteresUsd] IS NULL AND [MontoTotalUsd] IS NULL AND [MontoPagadoUsd] IS NULL AND [MontoPunitorioUsd] IS NULL) OR ([MontoCapitalUsd] IS NOT NULL AND [MontoInteresUsd] IS NOT NULL AND [MontoTotalUsd] IS NOT NULL AND [MontoPagadoUsd] IS NOT NULL AND [MontoTotalUsd] = [MontoCapitalUsd] + [MontoInteresUsd] AND [MontoPagadoUsd] >= 0 AND [MontoPagadoUsd] <= [MontoTotalUsd])");

            migrationBuilder.CreateIndex(
                name: "IX_ConfiguracionesPunitorio_VigenteDesde",
                table: "ConfiguracionesPunitorio",
                column: "VigenteDesde",
                unique: true,
                filter: "IsDeleted = 0");
        }
    }
}
