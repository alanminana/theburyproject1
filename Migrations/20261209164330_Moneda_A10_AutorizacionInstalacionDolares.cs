using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_A10_AutorizacionInstalacionDolares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "InstalacionDolaresAutorizada",
                table: "ConfiguracionesMoneda",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "InstalacionDolaresCambiadaPor",
                table: "ConfiguracionesMoneda",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InstalacionDolaresCambiadaUtc",
                table: "ConfiguracionesMoneda",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InstalacionDolaresPrimeraAutorizacionUtc",
                table: "ConfiguracionesMoneda",
                type: "datetime2",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "ConfiguracionesMoneda",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "InstalacionDolaresAutorizada", "InstalacionDolaresCambiadaPor", "InstalacionDolaresCambiadaUtc", "InstalacionDolaresPrimeraAutorizacionUtc" },
                values: new object[] { false, null, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InstalacionDolaresAutorizada",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "InstalacionDolaresCambiadaPor",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "InstalacionDolaresCambiadaUtc",
                table: "ConfiguracionesMoneda");

            migrationBuilder.DropColumn(
                name: "InstalacionDolaresPrimeraAutorizacionUtc",
                table: "ConfiguracionesMoneda");
        }
    }
}
