using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_ReferenciasUsd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CostoUsd",
                table: "ServiciosVentaPrecios",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUsd",
                table: "ServiciosVentaPrecios",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoUsd",
                table: "ProductosPrecios",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUsd",
                table: "ProductosPrecios",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoEnvioUsd",
                table: "Productos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OtrosCostosCompraUsd",
                table: "Productos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PercepcionesCompraUsd",
                table: "Productos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioCompraUsd",
                table: "Productos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioVentaUsd",
                table: "Productos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoUsd",
                table: "PriceChangeItems",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioAnteriorUsd",
                table: "PriceChangeItems",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioNuevoUsd",
                table: "PriceChangeItems",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EpocaMonetaria",
                table: "PriceChangeBatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EpocaMonetaria",
                table: "PreciosHistoricos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioCompraAnteriorUsd",
                table: "PreciosHistoricos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioCompraNuevoUsd",
                table: "PreciosHistoricos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioVentaAnteriorUsd",
                table: "PreciosHistoricos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioVentaNuevoUsd",
                table: "PreciosHistoricos",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AplicadaUtc",
                table: "ConfiguracionesMoneda",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CompraAplicada",
                table: "ConfiguracionesMoneda",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionAplicadaId",
                table: "ConfiguracionesMoneda",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EpocaMonetaria",
                table: "ConfiguracionesMoneda",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RevaluacionAutomatica",
                table: "ConfiguracionesMoneda",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "EpocaMonetaria",
                table: "CambioPrecioEventos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ListaPrecioId",
                table: "CambioPrecioEventos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ListaCostoAnteriorUsd",
                table: "CambioPrecioDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ListaPrecioAnteriorUsd",
                table: "CambioPrecioDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioAnteriorUsd",
                table: "CambioPrecioDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioBaseAnteriorUsd",
                table: "CambioPrecioDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioNuevoUsd",
                table: "CambioPrecioDetalles",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConversionesMonetarias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Automatica = table.Column<bool>(type: "bit", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CotizacionId = table.Column<int>(type: "int", nullable: false),
                    Fuente = table.Column<int>(type: "int", nullable: false),
                    CotizacionManual = table.Column<bool>(type: "bit", nullable: false),
                    CotizacionDesactualizada = table.Column<bool>(type: "bit", nullable: false),
                    CompraAnterior = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CompraAplicada = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    EpocaMonetaria = table.Column<int>(type: "int", nullable: false),
                    Huella = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ClaveOperacion = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Productos = table.Column<int>(type: "int", nullable: false),
                    PreciosLista = table.Column<int>(type: "int", nullable: false),
                    Servicios = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversionesMonetarias", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConversionesMonetariasItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversionId = table.Column<int>(type: "int", nullable: false),
                    Entidad = table.Column<int>(type: "int", nullable: false),
                    RegistroId = table.Column<int>(type: "int", nullable: false),
                    Campo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ArsAnterior = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UsdAnterior = table.Column<decimal>(type: "decimal(19,8)", precision: 19, scale: 8, nullable: true),
                    Usd = table.Column<decimal>(type: "decimal(19,8)", precision: 19, scale: 8, nullable: false),
                    ArsResultante = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversionesMonetariasItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConversionesMonetariasItems_ConversionesMonetarias_ConversionId",
                        column: x => x.ConversionId,
                        principalTable: "ConversionesMonetarias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "ConfiguracionesMoneda",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "AplicadaUtc", "CompraAplicada", "CotizacionAplicadaId", "EpocaMonetaria", "RevaluacionAutomatica" },
                values: new object[] { null, null, null, 0, false });

            migrationBuilder.CreateIndex(
                name: "IX_ConversionesMonetarias_ClaveOperacion",
                table: "ConversionesMonetarias",
                column: "ClaveOperacion",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConversionesMonetarias_FechaUtc",
                table: "ConversionesMonetarias",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ConversionesMonetariasItems_ConversionId_Entidad_RegistroId",
                table: "ConversionesMonetariasItems",
                columns: new[] { "ConversionId", "Entidad", "RegistroId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConversionesMonetariasItems");

            migrationBuilder.DropTable(
                name: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "CostoUsd",
                table: "ServiciosVentaPrecios");

            migrationBuilder.DropColumn(
                name: "PrecioUsd",
                table: "ServiciosVentaPrecios");

            migrationBuilder.DropColumn(
                name: "CostoUsd",
                table: "ProductosPrecios");

            migrationBuilder.DropColumn(
                name: "PrecioUsd",
                table: "ProductosPrecios");

            migrationBuilder.DropColumn(
                name: "CostoEnvioUsd",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "OtrosCostosCompraUsd",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "PercepcionesCompraUsd",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "PrecioCompraUsd",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "PrecioVentaUsd",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "CostoUsd",
                table: "PriceChangeItems");

            migrationBuilder.DropColumn(
                name: "PrecioAnteriorUsd",
                table: "PriceChangeItems");

            migrationBuilder.DropColumn(
                name: "PrecioNuevoUsd",
                table: "PriceChangeItems");

            migrationBuilder.DropColumn(
                name: "EpocaMonetaria",
                table: "PriceChangeBatches");

            migrationBuilder.DropColumn(
                name: "EpocaMonetaria",
                table: "PreciosHistoricos");

            migrationBuilder.DropColumn(
                name: "PrecioCompraAnteriorUsd",
                table: "PreciosHistoricos");

            migrationBuilder.DropColumn(
                name: "PrecioCompraNuevoUsd",
                table: "PreciosHistoricos");

            migrationBuilder.DropColumn(
                name: "PrecioVentaAnteriorUsd",
                table: "PreciosHistoricos");

            migrationBuilder.DropColumn(
                name: "PrecioVentaNuevoUsd",
                table: "PreciosHistoricos");

            migrationBuilder.DropColumn(
                name: "AplicadaUtc",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "CompraAplicada",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "CotizacionAplicadaId",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "EpocaMonetaria",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "RevaluacionAutomatica",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "EpocaMonetaria",
                table: "CambioPrecioEventos");

            migrationBuilder.DropColumn(
                name: "ListaPrecioId",
                table: "CambioPrecioEventos");

            migrationBuilder.DropColumn(
                name: "ListaCostoAnteriorUsd",
                table: "CambioPrecioDetalles");

            migrationBuilder.DropColumn(
                name: "ListaPrecioAnteriorUsd",
                table: "CambioPrecioDetalles");

            migrationBuilder.DropColumn(
                name: "PrecioAnteriorUsd",
                table: "CambioPrecioDetalles");

            migrationBuilder.DropColumn(
                name: "PrecioBaseAnteriorUsd",
                table: "CambioPrecioDetalles");

            migrationBuilder.DropColumn(
                name: "PrecioNuevoUsd",
                table: "CambioPrecioDetalles");
        }
    }
}
