using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase48_CajaDolares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresContado",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresDiferencia",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresEgresos",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresEsperado",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresIngresos",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ArqueoDolaresInicial",
                table: "CierresCaja",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArqueoDolaresJustificacion",
                table: "CierresCaja",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoInicialUsd",
                table: "AperturasCaja",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "MovimientosCajaDolares",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AperturaCajaId = table.Column<int>(type: "int", nullable: false),
                    FechaMovimiento = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Concepto = table.Column<int>(type: "int", nullable: false),
                    MontoUsd = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TipoCambio = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    EquivalentePesos = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    TipoCambioCotizacionId = table.Column<int>(type: "int", nullable: true),
                    Descripcion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Referencia = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VentaId = table.Column<int>(type: "int", nullable: true),
                    PagoCuotaId = table.Column<int>(type: "int", nullable: true),
                    Usuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Observaciones = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosCajaDolares", x => x.Id);
                    table.CheckConstraint("CK_MovimientosCajaDolares_Monto", "[MontoUsd] > 0");
                    table.CheckConstraint("CK_MovimientosCajaDolares_TipoCambio", "([TipoCambio] IS NULL AND [EquivalentePesos] IS NULL) OR ([TipoCambio] IS NOT NULL AND [TipoCambio] > 0 AND [EquivalentePesos] IS NOT NULL AND [EquivalentePesos] >= 0)");
                    table.ForeignKey(
                        name: "FK_MovimientosCajaDolares_AperturasCaja_AperturaCajaId",
                        column: x => x.AperturaCajaId,
                        principalTable: "AperturasCaja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimientosCajaDolares_Ventas_VentaId",
                        column: x => x.VentaId,
                        principalTable: "Ventas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Diferido: el CHECK nombra columnas que agrega esta misma migración (el script idempotente fallaría al compilar el lote).
            migrationBuilder.SqlDiferido("ALTER TABLE [CierresCaja] ADD CONSTRAINT [CK_CierresCaja_ArqueoDolares] CHECK (" + "([ArqueoDolaresEsperado] IS NULL AND [ArqueoDolaresContado] IS NULL AND [ArqueoDolaresDiferencia] IS NULL) OR ([ArqueoDolaresInicial] IS NOT NULL AND [ArqueoDolaresIngresos] IS NOT NULL AND [ArqueoDolaresEgresos] IS NOT NULL AND [ArqueoDolaresEsperado] IS NOT NULL AND [ArqueoDolaresContado] IS NOT NULL AND [ArqueoDolaresContado] >= 0 AND [ArqueoDolaresDiferencia] IS NOT NULL)" + ")");

            // Diferido: el CHECK nombra columnas que agrega esta misma migración (el script idempotente fallaría al compilar el lote).
            migrationBuilder.SqlDiferido("ALTER TABLE [AperturasCaja] ADD CONSTRAINT [CK_AperturasCaja_MontoInicialUsd] CHECK (" + "[MontoInicialUsd] >= 0" + ")");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCajaDolares_AperturaCajaId",
                table: "MovimientosCajaDolares",
                column: "AperturaCajaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCajaDolares_IdempotencyKey",
                table: "MovimientosCajaDolares",
                column: "IdempotencyKey",
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCajaDolares_PagoCuotaId",
                table: "MovimientosCajaDolares",
                column: "PagoCuotaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCajaDolares_VentaId",
                table: "MovimientosCajaDolares",
                column: "VentaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimientosCajaDolares");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CierresCaja_ArqueoDolares",
                table: "CierresCaja");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AperturasCaja_MontoInicialUsd",
                table: "AperturasCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresContado",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresDiferencia",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresEgresos",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresEsperado",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresIngresos",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresInicial",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "ArqueoDolaresJustificacion",
                table: "CierresCaja");

            migrationBuilder.DropColumn(
                name: "MontoInicialUsd",
                table: "AperturasCaja");
        }
    }
}
