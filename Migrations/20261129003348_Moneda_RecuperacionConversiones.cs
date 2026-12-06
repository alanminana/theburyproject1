using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_RecuperacionConversiones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MargenAnterior",
                table: "ConversionesMonetariasItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AplicadaAnteriorUtc",
                table: "ConversionesMonetarias",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionAnteriorId",
                table: "ConversionesMonetarias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EpocaAnterior",
                table: "ConversionesMonetarias",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "HuellaPosterior",
                table: "ConversionesMonetarias",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MarcaHistoriales",
                table: "ConversionesMonetarias",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecuperaConversionId",
                table: "ConversionesMonetarias",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConversionesMonetarias_RecuperaConversionId",
                table: "ConversionesMonetarias",
                column: "RecuperaConversionId",
                unique: true,
                filter: "[RecuperaConversionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConversionesMonetarias_RecuperaConversionId",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "MargenAnterior",
                table: "ConversionesMonetariasItems");

            migrationBuilder.DropColumn(
                name: "AplicadaAnteriorUtc",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "CotizacionAnteriorId",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "EpocaAnterior",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "HuellaPosterior",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "MarcaHistoriales",
                table: "ConversionesMonetarias");

            migrationBuilder.DropColumn(
                name: "RecuperaConversionId",
                table: "ConversionesMonetarias");
        }
    }
}
