using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class AddTiposDocumentoIdentidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "DniClienteLibre",
                table: "Ventas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(8)",
                oldMaxLength: 8,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoDocumentoClienteLibre",
                table: "Ventas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoDocumentoVendedor",
                table: "PlantillasContratoCredito",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoDocumento",
                table: "EmpresasConfiguracion",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "DniClienteLibre",
                table: "Cotizaciones",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(8)",
                oldMaxLength: 8,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoDocumentoClienteLibre",
                table: "Cotizaciones",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TipoDocumentoClienteLibre",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "TipoDocumentoVendedor",
                table: "PlantillasContratoCredito");

            migrationBuilder.DropColumn(
                name: "TipoDocumento",
                table: "EmpresasConfiguracion");

            migrationBuilder.DropColumn(
                name: "TipoDocumentoClienteLibre",
                table: "Cotizaciones");

            // Volver a 8 caracteres solo si todos los documentos entran: con un pasaporte o una CI de más de 8, el ALTER fallaría
            // por truncamiento y el rollback quedaría a medias. Si alguno no entra, la columna queda en 20 (el código anterior la
            // lee y la escribe igual) y no se pierde el número.
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [Ventas] WHERE LEN([DniClienteLibre]) > 8)
    ALTER TABLE [Ventas] ALTER COLUMN [DniClienteLibre] nvarchar(8) NULL;");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [Cotizaciones] WHERE LEN([DniClienteLibre]) > 8)
    ALTER TABLE [Cotizaciones] ALTER COLUMN [DniClienteLibre] nvarchar(8) NULL;");
        }
    }
}
