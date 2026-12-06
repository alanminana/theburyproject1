using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_CotizacionesDolar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConfiguracionesMoneda",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Modo = table.Column<int>(type: "int", nullable: false),
                    ActualizacionAutomatica = table.Column<bool>(type: "bit", nullable: false),
                    FuenteAutomatica = table.Column<int>(type: "int", nullable: false),
                    FrecuenciaMinutos = table.Column<int>(type: "int", nullable: false),
                    HorasVigenciaDato = table.Column<int>(type: "int", nullable: false),
                    VariacionMaximaPorcentaje = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfiguracionesMoneda", x => x.Id);
                    table.CheckConstraint("CK_ConfiguracionesMoneda_FilaUnica", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "CotizacionesDolar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Fuente = table.Column<int>(type: "int", nullable: false),
                    Origen = table.Column<int>(type: "int", nullable: false),
                    Compra = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Venta = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FechaDatoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RegistradaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UltimaVerificacionUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ManualHastaUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ManualFinalizadaUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ManualFinalizadaPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionesDolar", x => x.Id);
                    table.CheckConstraint("CK_CotizacionesDolar_CompraPositiva", "[Compra] > 0");
                });

            migrationBuilder.CreateTable(
                name: "IntentosActualizacionDolar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Fuente = table.Column<int>(type: "int", nullable: false),
                    Disparador = table.Column<int>(type: "int", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Resultado = table.Column<int>(type: "int", nullable: false),
                    Mensaje = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CompraRecibida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    VentaRecibida = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FechaDatoRecibidaUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VariacionPorcentaje = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ConfirmadoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmadoPor = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntentosActualizacionDolar", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "ConfiguracionesMoneda",
                columns: new[] { "Id", "ActualizacionAutomatica", "CreatedAt", "CreatedBy", "FrecuenciaMinutos", "FuenteAutomatica", "HorasVigenciaDato", "IsDeleted", "Modo", "UpdatedAt", "UpdatedBy", "VariacionMaximaPorcentaje" },
                values: new object[] { 1, false, new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), "System", 180, 1, 96, false, 0, null, null, 15m });

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesDolar_RegistradaUtc",
                table: "CotizacionesDolar",
                column: "RegistradaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesDolar_Tipo_Fuente_FechaDatoUtc",
                table: "CotizacionesDolar",
                columns: new[] { "Tipo", "Fuente", "FechaDatoUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CotizacionesDolar_ManualAbierta",
                table: "CotizacionesDolar",
                column: "Origen",
                unique: true,
                filter: "[Origen] = 2 AND [ManualFinalizadaUtc] IS NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_CotizacionesDolar_Publicacion",
                table: "CotizacionesDolar",
                columns: new[] { "Tipo", "Fuente", "FechaDatoUtc", "Compra", "Venta" },
                unique: true,
                filter: "[Origen] = 1 AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConfiguracionesMoneda");

            migrationBuilder.DropTable(
                name: "CotizacionesDolar");

            migrationBuilder.DropTable(
                name: "IntentosActualizacionDolar");
        }
    }
}
