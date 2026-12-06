using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class Moneda_Fase49_FinanciacionUsd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AnticipoBilletePactoUsd",
                table: "Creditos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AnticipoPactoUsd",
                table: "Creditos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CotizacionPactoVentaId",
                table: "Creditos",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_CotizacionPactoVentaId",
                table: "Creditos",
                column: "CotizacionPactoVentaId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Creditos_AnticipoPactoUsd",
                table: "Creditos",
                sql: "([AnticipoPactoUsd] IS NULL AND [AnticipoBilletePactoUsd] IS NULL AND [CotizacionPactoVentaId] IS NULL) OR ([AnticipoPactoUsd] IS NOT NULL AND [AnticipoPactoUsd] >= 0 AND [CotizacionPactoVentaId] IS NOT NULL AND ([AnticipoBilletePactoUsd] IS NULL OR ([AnticipoBilletePactoUsd] > 0 AND [AnticipoBilletePactoUsd] = [AnticipoPactoUsd])))");

            migrationBuilder.AddForeignKey(
                name: "FK_Creditos_CotizacionesDolar_CotizacionPactoVentaId",
                table: "Creditos",
                column: "CotizacionPactoVentaId",
                principalTable: "CotizacionesDolar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Creditos_CotizacionesDolar_CotizacionPactoVentaId",
                table: "Creditos");

            migrationBuilder.DropIndex(
                name: "IX_Creditos_CotizacionPactoVentaId",
                table: "Creditos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Creditos_AnticipoPactoUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AnticipoBilletePactoUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "AnticipoPactoUsd",
                table: "Creditos");

            migrationBuilder.DropColumn(
                name: "CotizacionPactoVentaId",
                table: "Creditos");
        }
    }
}
