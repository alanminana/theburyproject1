using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase48_CobroPendienteYVuelto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "VueltoPesos",
                table: "MovimientosCajaDolares",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VueltoMaximoUsd",
                table: "ConfiguracionesMoneda",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 100m);

            migrationBuilder.CreateTable(
                name: "CobrosDolaresPendientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AperturaCajaId = table.Column<int>(type: "int", nullable: false),
                    VentaId = table.Column<int>(type: "int", nullable: true),
                    PagoCuotaId = table.Column<int>(type: "int", nullable: true),
                    Operacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FechaDeclaracion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResueltoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FechaResolucion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoDescarte = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobrosDolaresPendientes", x => x.Id);
                    table.CheckConstraint("CK_CobrosDolaresPendientes_Operacion", "([VentaId] IS NOT NULL AND [PagoCuotaId] IS NULL) OR ([VentaId] IS NULL AND [PagoCuotaId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_CobrosDolaresPendientes_AperturasCaja_AperturaCajaId",
                        column: x => x.AperturaCajaId,
                        principalTable: "AperturasCaja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Recepciones ya registradas SIN vuelto: su vuelto es 0 (el movimiento no tiene observaciones). Las que tuvieron vuelto lo tienen
            // solo en el texto de las observaciones y quedan en NULL: su reintento se rechaza con un mensaje propio (no se inventa el valor).
            // Diferido: la columna se agrega en esta misma migración.
            migrationBuilder.SqlDiferido(
                "UPDATE [MovimientosCajaDolares] SET [VueltoPesos] = 0 WHERE [MovimientoCajaPesosId] IS NOT NULL AND [VueltoPesos] IS NULL AND [Observaciones] IS NULL");

            // Sin UpdateData: la fila única ya toma 100 por el valor por defecto de la columna (y un UPDATE de una columna recién agregada
            // no compila en el script idempotente).

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConfiguracionesMoneda_VueltoMaximoUsd",
                table: "ConfiguracionesMoneda",
                sql: "[VueltoMaximoUsd] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_CobrosDolaresPendientes_AperturaCajaId_Estado",
                table: "CobrosDolaresPendientes",
                columns: new[] { "AperturaCajaId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_CobrosDolaresPendientes_PagoCuotaId",
                table: "CobrosDolaresPendientes",
                column: "PagoCuotaId",
                unique: true,
                filter: "[PagoCuotaId] IS NOT NULL AND [Estado] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CobrosDolaresPendientes_VentaId",
                table: "CobrosDolaresPendientes",
                column: "VentaId",
                unique: true,
                filter: "[VentaId] IS NOT NULL AND [Estado] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CobrosDolaresPendientes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConfiguracionesMoneda_VueltoMaximoUsd",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "VueltoPesos",
                table: "MovimientosCajaDolares");

            migrationBuilder.DropColumn(
                name: "VueltoMaximoUsd",
                table: "ConfiguracionesMoneda");
        }
    }
}
