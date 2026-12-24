using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class ImportacionMaestrosYCalidadDatos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ImportacionLotes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    Entidad = table.Column<int>(type: "int", nullable: true),
                    SistemaOrigen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PaqueteHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PaqueteVersion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ArchivoNombre = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    ArchivoHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Usuario = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Inicio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Fin = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalFilas = table.Column<int>(type: "int", nullable: false),
                    Creados = table.Column<int>(type: "int", nullable: false),
                    Modificados = table.Column<int>(type: "int", nullable: false),
                    SinCambios = table.Column<int>(type: "int", nullable: false),
                    Conflictos = table.Column<int>(type: "int", nullable: false),
                    Errores = table.Column<int>(type: "int", nullable: false),
                    Resumen = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportacionLotes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InconsistenciasDatos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntidadTipo = table.Column<int>(type: "int", nullable: false),
                    EntidadId = table.Column<int>(type: "int", nullable: false),
                    Regla = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Campo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Gravedad = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    Origen = table.Column<int>(type: "int", nullable: false),
                    Detalle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DetectadaEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UltimaRevisionEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResueltaEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResueltaPor = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InconsistenciasDatos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ImportacionLoteItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ImportacionLoteId = table.Column<int>(type: "int", nullable: false),
                    Fila = table.Column<int>(type: "int", nullable: true),
                    EntidadTipo = table.Column<int>(type: "int", nullable: false),
                    EntidadId = table.Column<int>(type: "int", nullable: true),
                    ClaveOrigen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Accion = table.Column<int>(type: "int", nullable: false),
                    Mensaje = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CambiosJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    VersionEsperada = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    Aplicado = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportacionLoteItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImportacionLoteItems_ImportacionLotes_ImportacionLoteId",
                        column: x => x.ImportacionLoteId,
                        principalTable: "ImportacionLotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosOrigen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SistemaOrigen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EntidadTipo = table.Column<int>(type: "int", nullable: false),
                    ClaveOrigen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntidadId = table.Column<int>(type: "int", nullable: false),
                    CodigoAsignado = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    HashOrigen = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    HashNormalizado = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DatosOrigen = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MotivosEstado = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImportacionLoteId = table.Column<int>(type: "int", nullable: false),
                    FechaImportacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosOrigen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistrosOrigen_ImportacionLotes_ImportacionLoteId",
                        column: x => x.ImportacionLoteId,
                        principalTable: "ImportacionLotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImportacionLoteItems_ImportacionLoteId_Accion",
                table: "ImportacionLoteItems",
                columns: new[] { "ImportacionLoteId", "Accion" });

            migrationBuilder.CreateIndex(
                name: "IX_ImportacionLotes_Tipo_Estado",
                table: "ImportacionLotes",
                columns: new[] { "Tipo", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_InconsistenciasDatos_Estado_EntidadTipo_Regla",
                table: "InconsistenciasDatos",
                columns: new[] { "Estado", "EntidadTipo", "Regla" });

            migrationBuilder.CreateIndex(
                name: "UX_InconsistenciasDatos_Abierta",
                table: "InconsistenciasDatos",
                columns: new[] { "EntidadTipo", "EntidadId", "Regla", "Campo" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [Estado] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosOrigen_EntidadTipo_EntidadId",
                table: "RegistrosOrigen",
                columns: new[] { "EntidadTipo", "EntidadId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosOrigen_ImportacionLoteId",
                table: "RegistrosOrigen",
                column: "ImportacionLoteId");

            migrationBuilder.CreateIndex(
                name: "UX_RegistrosOrigen_Clave",
                table: "RegistrosOrigen",
                columns: new[] { "SistemaOrigen", "EntidadTipo", "ClaveOrigen" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImportacionLoteItems");

            migrationBuilder.DropTable(
                name: "InconsistenciasDatos");

            migrationBuilder.DropTable(
                name: "RegistrosOrigen");

            migrationBuilder.DropTable(
                name: "ImportacionLotes");
        }
    }
}
