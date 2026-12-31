using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Auditoria;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// B-6 (R10): el detalle «Rótulo: antes → después» de un cambio de configuración. Solo lo que cambió y tiene rótulo, con los
/// importes, porcentajes y sí/no como en las pantallas; las columnas técnicas no cuentan; null si no cambió nada; hasta 1000 caracteres.
/// </summary>
public sealed class DiferenciasAuditoriaTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly AppDbContext _context;

    private static readonly CampoAuditado[] Campos =
    [
        new(nameof(ConfiguracionPago.Nombre), "Nombre"),
        new(nameof(ConfiguracionPago.Descripcion), "Descripción"),
        new(nameof(ConfiguracionPago.Activo), "Se ofrece", FormatoAuditoria.SiNo),
        new(nameof(ConfiguracionPago.TasaInteresMensualCreditoPersonal), "Recargo general", FormatoAuditoria.Porcentaje, "sin configurar"),
        new(nameof(ConfiguracionPago.GastosAdministrativosDefaultCreditoPersonal), "Gastos", FormatoAuditoria.Pesos),
        // Pedidas por error: las columnas técnicas no se cuentan nunca.
        new(nameof(ConfiguracionPago.UpdatedAt), "Última modificación"),
        new(nameof(ConfiguracionPago.RowVersion), "Versión"),
    ];

    public DiferenciasAuditoriaTests()
    {
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<ConfiguracionPago> GuardadoAsync()
    {
        var medio = new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal, Nombre = "Crédito personal", Activo = true,
            TasaInteresMensualCreditoPersonal = null, GastosAdministrativosDefaultCreditoPersonal = 100m
        };
        _context.ConfiguracionesPago.Add(medio);
        await _context.SaveChangesAsync();
        return medio;
    }

    [Fact]
    public async Task SinCambios_DevuelveNull_AunqueCambienLasColumnasTecnicas()
    {
        var medio = await GuardadoAsync();
        medio.UpdatedAt = DateTime.UtcNow.AddDays(1);
        medio.Nombre = "Crédito personal";
        medio.GastosAdministrativosDefaultCreditoPersonal = 100.00m;
        medio.Descripcion = "   ";

        Assert.Null(DiferenciasAuditoria.Cambios(_context.Entry(medio), Campos));
    }

    [Fact]
    public async Task ConCambios_SoloLoQueCambio_ConSuRotuloYSuFormato()
    {
        var medio = await GuardadoAsync();
        medio.Activo = false;
        medio.TasaInteresMensualCreditoPersonal = 6.5m;
        medio.GastosAdministrativosDefaultCreditoPersonal = 1250.5m;
        medio.Descripcion = "Para clientes";
        medio.UpdatedAt = DateTime.UtcNow.AddDays(1);

        Assert.Equal(
            "Descripción: — → «Para clientes»; Se ofrece: sí → no; Recargo general: sin configurar → 6,5 %; Gastos: $ 100,00 → $ 1.250,50",
            DiferenciasAuditoria.Cambios(_context.Entry(medio), Campos));
    }

    [Fact]
    public void UnaEntidadNueva_NoTieneAntes_YSusValoresOmitenLoVacio()
    {
        var medio = new ConfiguracionPago { TipoPago = TipoPago.Efectivo, Nombre = "Efectivo", Activo = true, GastosAdministrativosDefaultCreditoPersonal = null };
        _context.ConfiguracionesPago.Add(medio);
        var entrada = _context.Entry(medio);

        Assert.Null(DiferenciasAuditoria.Cambios(entrada, Campos));
        Assert.Equal("Nombre: «Efectivo»; Se ofrece: sí; Recargo general: sin configurar", DiferenciasAuditoria.Valores(entrada, Campos));
        // Contra lo que regía sin fila.
        Assert.Equal("Nombre: — → «Efectivo»; Se ofrece: no → sí",
            DiferenciasAuditoria.Cambios(entrada, Campos, new ConfiguracionPago { Nombre = "", Activo = false }));
    }

    [Theory]
    [InlineData(0.08, FormatoAuditoria.Proporcion, "8 %")]
    [InlineData(12.5, FormatoAuditoria.Porcentaje, "12,5 %")]
    [InlineData(1234567.891, FormatoAuditoria.Pesos, "$ 1.234.567,89")]
    [InlineData(3.0, FormatoAuditoria.Texto, "3")]
    public void Formatear_ComoLasPantallas(double valor, FormatoAuditoria formato, string esperado)
        => Assert.Equal(esperado, DiferenciasAuditoria.Formatear((decimal)valor, formato));

    [Fact]
    public void Formatear_HorasSiNoTextoYVacio()
    {
        Assert.Equal("09:30", DiferenciasAuditoria.Formatear(new TimeSpan(9, 30, 0), FormatoAuditoria.Hora));
        Assert.Equal("sí", DiferenciasAuditoria.Formatear(true, FormatoAuditoria.SiNo));
        Assert.Equal("«FA-A»", DiferenciasAuditoria.Formatear(" FA-A "));
        Assert.Equal("—", DiferenciasAuditoria.Formatear(null, FormatoAuditoria.Pesos));
        Assert.Equal("el general", DiferenciasAuditoria.Formatear(null, FormatoAuditoria.Porcentaje, "el general"));
    }

    [Fact]
    public void Cambio_ComparaLosImportesPorValor()
    {
        Assert.Null(DiferenciasAuditoria.Cambio("Límite", 5m, 5.00m, FormatoAuditoria.Pesos));
        Assert.Null(DiferenciasAuditoria.Cambio("Días", 5, 5m));
        Assert.Equal("Límite: $ 5,00 → $ 7,00", DiferenciasAuditoria.Cambio("Límite", 5m, 7m, FormatoAuditoria.Pesos));
    }

    [Fact]
    public void Detalle_SeRecortaAlLargoDeLaColumna()
    {
        var largo = DiferenciasAuditoria.Detalle("Cambió", new string('x', 2000));

        Assert.Equal(DiferenciasAuditoria.LargoMaximo, largo.Length);
        Assert.EndsWith("…", largo);
        Assert.Equal("Cambió: algo.", DiferenciasAuditoria.Detalle("Cambió", "algo"));
    }

    [Fact]
    public void Unir_SinPartes_DevuelveNull()
    {
        Assert.Null(DiferenciasAuditoria.Unir([null, " ", ""]));
        Assert.Equal("a; b", DiferenciasAuditoria.Unir(["a", null, "b"]));
        Assert.Null(DiferenciasAuditoria.Renglon("Puntaje 3", null));
        Assert.Equal("Puntaje 3 (Límite: $ 1,00 → $ 2,00)", DiferenciasAuditoria.Renglon("Puntaje 3", "Límite: $ 1,00 → $ 2,00"));
    }
}
