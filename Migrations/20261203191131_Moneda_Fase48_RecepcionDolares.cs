using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase48_RecepcionDolares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MovimientoCajaPesosId",
                table: "MovimientosCajaDolares",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCajaDolares_MovimientoCajaPesosId",
                table: "MovimientosCajaDolares",
                column: "MovimientoCajaPesosId",
                unique: true,
                filter: "[MovimientoCajaPesosId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_MovimientosCajaDolares_MovimientosCaja_MovimientoCajaPesosId",
                table: "MovimientosCajaDolares",
                column: "MovimientoCajaPesosId",
                principalTable: "MovimientosCaja",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MovimientosCajaDolares_MovimientosCaja_MovimientoCajaPesosId",
                table: "MovimientosCajaDolares");

            migrationBuilder.DropIndex(
                name: "IX_MovimientosCajaDolares_MovimientoCajaPesosId",
                table: "MovimientosCajaDolares");

            migrationBuilder.DropColumn(
                name: "MovimientoCajaPesosId",
                table: "MovimientosCajaDolares");
        }
    }
}
