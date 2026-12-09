using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_ConfirmacionIdempotente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClaveConfirmacion",
                table: "Ventas",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_ClaveConfirmacion",
                table: "Ventas",
                column: "ClaveConfirmacion",
                unique: true,
                filter: "[ClaveConfirmacion] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Ventas_ClaveConfirmacion",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "ClaveConfirmacion",
                table: "Ventas");
        }
    }
}
