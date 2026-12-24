using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheBuryProyect.Migrations
{
    /// <inheritdoc />
    public partial class ClienteCondicionIva : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DEC-12: la condición pasa a ser de cada cliente. Hasta ahora los documentos imprimían para todos la condición por
            // defecto de la empresa: los clientes existentes toman esa misma condición si se puede traducir (mismas
            // equivalencias que CondicionesIva.DesdeTexto) y, si no, quedan pendientes (9), nunca consumidor final por omisión.
            migrationBuilder.AddColumn<int>(
                name: "CondicionIva",
                table: "Clientes",
                type: "int",
                nullable: false,
                defaultValue: 9);

            if (migrationBuilder.ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                // Como CondicionesIva.Normalizar: sin espacios de más y sin distinguir mayúsculas ni tildes (Latin1_General_CI_AI).
                migrationBuilder.SqlDiferido("""
                    DECLARE @texto nvarchar(60) = (
                        SELECT TOP (1) LTRIM(RTRIM(CondicionFiscalClientePorDefecto))
                        FROM EmpresasConfiguracion ORDER BY Id);
                    WHILE CHARINDEX(N'  ', @texto) > 0 SET @texto = REPLACE(@texto, N'  ', N' ');
                    UPDATE Clientes SET CondicionIva = CASE
                        WHEN @texto COLLATE Latin1_General_CI_AI IN (N'CF', N'CONSUMIDOR FINAL') THEN 1
                        WHEN @texto COLLATE Latin1_General_CI_AI IN (N'RI', N'RESPONSABLE INSCRIPTO', N'IVA RESPONSABLE INSCRIPTO') THEN 2
                        WHEN @texto COLLATE Latin1_General_CI_AI IN (N'MONOTRIBUTISTA', N'MONOTRIBUTO', N'RESPONSABLE MONOTRIBUTO') THEN 3
                        WHEN @texto COLLATE Latin1_General_CI_AI IN (N'EXENTO', N'IVA EXENTO') THEN 4
                        ELSE 9 END;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CondicionIva",
                table: "Clientes");
        }
    }
}
