using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class CatalogoGeografico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogoGeograficoEstado",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UltimaActualizacionUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UltimoIntentoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UltimoResultado = table.Column<int>(type: "int", nullable: false),
                    UltimoMensaje = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CantidadLocalidades = table.Column<int>(type: "int", nullable: false),
                    Huella = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogoGeograficoEstado", x => x.Id);
                    table.CheckConstraint("CK_CatalogoGeograficoEstado_FilaUnica", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "ProvinciasOficiales",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProvinciasOficiales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LocalidadesOficiales",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    ProvinciaId = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Departamento = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Categoria = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalidadesOficiales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LocalidadesOficiales_ProvinciasOficiales_ProvinciaId",
                        column: x => x.ProvinciaId,
                        principalTable: "ProvinciasOficiales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CatalogoGeograficoEstado",
                columns: new[] { "Id", "CantidadLocalidades", "Huella", "Revision", "UltimaActualizacionUtc", "UltimoIntentoUtc", "UltimoMensaje", "UltimoResultado" },
                values: new object[] { 1, 0, null, null, null, null, null, 0 });

            migrationBuilder.InsertData(
                table: "ProvinciasOficiales",
                columns: new[] { "Id", "Nombre" },
                values: new object[,]
                {
                    { "02", "Ciudad Autónoma de Buenos Aires" },
                    { "06", "Buenos Aires" },
                    { "10", "Catamarca" },
                    { "14", "Córdoba" },
                    { "18", "Corrientes" },
                    { "22", "Chaco" },
                    { "26", "Chubut" },
                    { "30", "Entre Ríos" },
                    { "34", "Formosa" },
                    { "38", "Jujuy" },
                    { "42", "La Pampa" },
                    { "46", "La Rioja" },
                    { "50", "Mendoza" },
                    { "54", "Misiones" },
                    { "58", "Neuquén" },
                    { "62", "Río Negro" },
                    { "66", "Salta" },
                    { "70", "San Juan" },
                    { "74", "San Luis" },
                    { "78", "Santa Cruz" },
                    { "82", "Santa Fe" },
                    { "86", "Santiago del Estero" },
                    { "90", "Tucumán" },
                    { "94", "Tierra del Fuego, Antártida e Islas del Atlántico Sur" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_LocalidadesOficiales_ProvinciaId",
                table: "LocalidadesOficiales",
                column: "ProvinciaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogoGeograficoEstado");

            migrationBuilder.DropTable(
                name: "LocalidadesOficiales");

            migrationBuilder.DropTable(
                name: "ProvinciasOficiales");
        }
    }
}
