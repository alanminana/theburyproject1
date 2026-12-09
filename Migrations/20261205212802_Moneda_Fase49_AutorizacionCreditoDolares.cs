using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_AutorizacionCreditoDolares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AutorizacionDolaresHuella",
                table: "Creditos",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AutorizacionDolaresPor",
                table: "Creditos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AutorizacionDolaresUserId",
                table: "Creditos",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AutorizacionDolaresUtc",
                table: "Creditos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Creditos_AutorizacionDolaresCompleta",
                table: "Creditos",
                sql: "([AutorizacionDolaresPor] IS NULL AND [AutorizacionDolaresUserId] IS NULL AND [AutorizacionDolaresUtc] IS NULL AND [AutorizacionDolaresHuella] IS NULL) OR ([Modalidad] = 1 AND [AutorizacionDolaresPor] IS NOT NULL AND [AutorizacionDolaresUserId] IS NOT NULL AND [AutorizacionDolaresUtc] IS NOT NULL AND [AutorizacionDolaresHuella] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Creditos_AutorizacionDolaresCompleta",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AutorizacionDolaresHuella",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AutorizacionDolaresPor",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AutorizacionDolaresUserId",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AutorizacionDolaresUtc",
                table: "Creditos");
        }
    }
}
