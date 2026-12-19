using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>Tanda de permisos de dólares (L3): resumen del encabezado a partir del estado de cotizaciones, sin entidades rastreadas.</summary>
public class CotizacionesEncabezadoTests
{
    private static readonly DateTime Fecha = new(2026, 12, 19, 13, 0, 0, DateTimeKind.Utc);

    private static DolarCotizacion Cotizacion(TipoDolar tipo, decimal compra, decimal? venta, OrigenCotizacionDolar origen = OrigenCotizacionDolar.Automatica) => new()
    {
        Tipo = tipo,
        Fuente = origen == OrigenCotizacionDolar.Manual ? FuenteCotizacionDolar.Manual : FuenteCotizacionDolar.DolarApi,
        Origen = origen,
        Compra = compra,
        Venta = venta,
        FechaDatoUtc = Fecha
    };

    private static EstadoDolar Estado(CotizacionEfectiva efectiva, DolarCotizacion? blue = null, EstadoCotizacionDolar estadoBlue = EstadoCotizacionDolar.SinCotizacion) => new()
    {
        Configuracion = new ConfiguracionMoneda(),
        Efectiva = efectiva,
        Blue = blue,
        EstadoBlue = estadoBlue
    };

    [Fact]
    public void ElOficialEsLaCotizacionEfectiva_YElBlueConservaSuEstado()
    {
        var resumen = CotizacionesEncabezado.Desde(Estado(
            new CotizacionEfectiva(Cotizacion(TipoDolar.Oficial, 1415.5m, 1465.5m), EstadoCotizacionDolar.Vigente),
            Cotizacion(TipoDolar.Blue, 1490m, 1510m), EstadoCotizacionDolar.Desactualizada));

        Assert.Equal(new SerieCotizacionEncabezado(1415.5m, 1465.5m, Fecha, EstadoCotizacionDolar.Vigente, FuenteCotizacionDolar.DolarApi, false), resumen.Oficial);
        Assert.Equal(new SerieCotizacionEncabezado(1490m, 1510m, Fecha, EstadoCotizacionDolar.Desactualizada, FuenteCotizacionDolar.DolarApi, false), resumen.Blue);
        Assert.True(resumen.HayDesactualizada);
    }

    [Fact]
    public void UnaCargaManualVigente_SeMarcaComoManual()
    {
        var resumen = CotizacionesEncabezado.Desde(Estado(
            new CotizacionEfectiva(Cotizacion(TipoDolar.Oficial, 1400m, null, OrigenCotizacionDolar.Manual), EstadoCotizacionDolar.Vigente)));

        Assert.True(resumen.Oficial.Manual);
        Assert.Null(resumen.Oficial.Venta);
        Assert.False(resumen.Blue.TieneDato);
        Assert.False(resumen.HayDesactualizada);
    }

    [Fact]
    public void SinCotizaciones_AmbasSeriesQuedanVacias()
    {
        var resumen = CotizacionesEncabezado.Desde(Estado(new CotizacionEfectiva(null, EstadoCotizacionDolar.SinCotizacion)));

        Assert.False(resumen.Oficial.TieneDato);
        Assert.Equal(EstadoCotizacionDolar.SinCotizacion, resumen.Oficial.Estado);
        Assert.False(resumen.Blue.TieneDato);
        Assert.False(resumen.HayDesactualizada);
    }
}
