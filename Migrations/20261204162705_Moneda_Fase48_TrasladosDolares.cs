using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase48_TrasladosDolares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrasladosDolares",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CajaOrigenId = table.Column<int>(type: "int", nullable: false),
                    AperturaOrigenId = table.Column<int>(type: "int", nullable: false),
                    CajaDestinoId = table.Column<int>(type: "int", nullable: false),
                    AperturaResolucionId = table.Column<int>(type: "int", nullable: true),
                    MontoUsd = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    UsuarioEnvio = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FechaEnvio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsuarioResolucion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FechaResolucion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    MovimientoSalidaId = table.Column<int>(type: "int", nullable: false),
                    MovimientoResolucionId = table.Column<int>(type: "int", nullable: true),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrasladosDolares", x => x.Id);
                    table.CheckConstraint("CK_TrasladosDolares_CajasDistintas", "[CajaOrigenId] <> [CajaDestinoId]");
                    table.CheckConstraint("CK_TrasladosDolares_Monto", "[MontoUsd] > 0");
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_AperturasCaja_AperturaOrigenId",
                        column: x => x.AperturaOrigenId,
                        principalTable: "AperturasCaja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_AperturasCaja_AperturaResolucionId",
                        column: x => x.AperturaResolucionId,
                        principalTable: "AperturasCaja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_Cajas_CajaDestinoId",
                        column: x => x.CajaDestinoId,
                        principalTable: "Cajas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_Cajas_CajaOrigenId",
                        column: x => x.CajaOrigenId,
                        principalTable: "Cajas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_MovimientosCajaDolares_MovimientoResolucionId",
                        column: x => x.MovimientoResolucionId,
                        principalTable: "MovimientosCajaDolares",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrasladosDolares_MovimientosCajaDolares_MovimientoSalidaId",
                        column: x => x.MovimientoSalidaId,
                        principalTable: "MovimientosCajaDolares",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_AperturaOrigenId",
                table: "TrasladosDolares",
                column: "AperturaOrigenId");

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_AperturaResolucionId",
                table: "TrasladosDolares",
                column: "AperturaResolucionId");

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_CajaDestinoId_Estado",
                table: "TrasladosDolares",
                columns: new[] { "CajaDestinoId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_CajaOrigenId_Estado",
                table: "TrasladosDolares",
                columns: new[] { "CajaOrigenId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_IdempotencyKey",
                table: "TrasladosDolares",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_MovimientoResolucionId",
                table: "TrasladosDolares",
                column: "MovimientoResolucionId");

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosDolares_MovimientoSalidaId",
                table: "TrasladosDolares",
                column: "MovimientoSalidaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrasladosDolares");
        }
    }
}
