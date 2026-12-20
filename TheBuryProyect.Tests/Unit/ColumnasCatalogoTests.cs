using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Columnas configurables de Inventario › Productos (2026-12-20): la lista de columnas que comparten encabezado, celdas y panel
/// (ColumnasCatalogo.Para), los equivalentes en US$ de precio base y costo, y el orden por margen. Solo presentación.
/// </summary>
public class ColumnasCatalogoTests
{
    private static string[] Claves(IEnumerable<ColumnaCatalogo> columnas) => columnas.Select(c => c.Clave).ToArray();

    [Fact]
    public void Para_SinCotizacion_NoHayColumnasEnDolares()
    {
        var columnas = ColumnasCatalogo.Para(conEquivalente: false, usdPrimero: false, puedeVerCosto: true);

        Assert.Equal(new[] { "codigo", "categoria", "marca", "stock", "precio", "base", "costo", "margen", "comision" }, Claves(columnas));
        Assert.DoesNotContain(columnas, c => c.EnDolares);
    }

    [Fact]
    public void Para_ConCotizacion_CadaImporteEnDolaresVaDespuesDeSuParEnPesos()
    {
        var columnas = ColumnasCatalogo.Para(conEquivalente: true, usdPrimero: false, puedeVerCosto: true);

        Assert.Equal(
            new[] { "codigo", "categoria", "marca", "stock", "precio", "precio-usd", "base", "base-usd", "costo", "costo-usd", "margen", "comision" },
            Claves(columnas));
        Assert.All(columnas.Where(c => c.EnDolares), c =>
            Assert.Equal(c.ParEnPesos, Claves(columnas)[Array.IndexOf(Claves(columnas), c.Clave) - 1]));
    }

    [Fact]
    public void Para_ConVerEnUsd_CadaImporteEnDolaresVaAntesDeSuParEnPesos()
    {
        var columnas = ColumnasCatalogo.Para(conEquivalente: true, usdPrimero: true, puedeVerCosto: true);

        Assert.Equal(
            new[] { "codigo", "categoria", "marca", "stock", "precio-usd", "precio", "base-usd", "base", "costo-usd", "costo", "margen", "comision" },
            Claves(columnas));
    }

    [Fact]
    public void Para_SinPermisoDeEdicion_NoHayCostoNiCostoEnDolares()
    {
        var columnas = ColumnasCatalogo.Para(conEquivalente: true, usdPrimero: false, puedeVerCosto: false);

        Assert.DoesNotContain(columnas, c => c.Clave is "costo" or "costo-usd");
        Assert.Contains(columnas, c => c.Clave == ColumnasCatalogo.Margen);
    }

    [Fact]
    public void Para_PorDefecto_SeVenLasDeHoy_YLaTarjetaConservaSuComposicion()
    {
        var columnas = ColumnasCatalogo.Para(conEquivalente: true, usdPrimero: false, puedeVerCosto: true);

        Assert.Equal(new[] { "stock", "precio", "precio-usd", "margen", "comision" }, Claves(columnas.Where(c => c.VisiblePorDefecto)));
        Assert.Equal(new[] { "stock", "precio", "precio-usd", "comision" }, Claves(columnas.Where(c => c.EnTarjeta)));
        Assert.Equal(columnas.Count, columnas.Select(c => c.Clave).Distinct().Count());
        // Cada columna que ordena tiene su propia clave de orden: solo el encabezado elegido lleva aria-sort.
        Assert.Equal(columnas.Count(c => c.Orden is not null), columnas.Where(c => c.Orden is not null).Select(c => c.Orden).Distinct().Count());
    }

    [Fact]
    public void CompletarEquivalentesUsd_ConvierteBaseYCosto_YSinCostoNoHayEquivalente()
    {
        var conCosto = new FilaCatalogo { ProductoId = 1, Nombre = "A", PrecioActual = 3200m, PrecioBase = 2400m, Costo = 1600m };
        var sinCosto = new FilaCatalogo { ProductoId = 2, Nombre = "B", PrecioActual = 3200m, PrecioBase = 2400m, Costo = 0m };
        var vm = new CatalogoUnificadoViewModel { Productos = new List<FilaCatalogo> { conCosto, sinCosto } };

        vm.CompletarEquivalentesUsd(new CotizacionEquivalentes(1600m, DateTime.UtcNow, EstadoCotizacionDolar.Vigente, Aplicada: false));

        Assert.Equal(2m, conCosto.EquivalenteUsd);
        Assert.Equal(1.5m, conCosto.PrecioBaseEquivalenteUsd);
        Assert.Equal(1m, conCosto.CostoEquivalenteUsd);
        Assert.Null(sinCosto.CostoEquivalenteUsd);
        Assert.Equal(2400m, conCosto.PrecioBase);
        Assert.Equal(1600m, conCosto.Costo);
    }

    [Fact]
    public void CompletarEquivalentesUsd_ConPreciosDolarizados_UsaLasReferenciasGuardadas()
    {
        var fila = new FilaCatalogo
        {
            ProductoId = 1, Nombre = "A", PrecioActual = 3200m, PrecioBase = 2400m, Costo = 1600m,
            PrecioActualUsd = 2.10m, PrecioBaseUsd = 1.55m, CostoUsd = 0.99m
        };
        var vm = new CatalogoUnificadoViewModel { Productos = new List<FilaCatalogo> { fila } };

        vm.CompletarEquivalentesUsd(new CotizacionEquivalentes(1600m, DateTime.UtcNow, EstadoCotizacionDolar.Vigente, Aplicada: true));

        Assert.Equal(2.10m, fila.EquivalenteUsd);
        Assert.Equal(1.55m, fila.PrecioBaseEquivalenteUsd);
        Assert.Equal(0.99m, fila.CostoEquivalenteUsd);
    }

    [Fact]
    public void CompletarEquivalentesUsd_SinCotizacion_NoHayEquivalentes()
    {
        var fila = new FilaCatalogo { ProductoId = 1, Nombre = "A", PrecioActual = 3200m, PrecioBase = 2400m, Costo = 1600m };
        var vm = new CatalogoUnificadoViewModel { Productos = new List<FilaCatalogo> { fila } };

        vm.CompletarEquivalentesUsd(null);

        Assert.Null(fila.EquivalenteUsd);
        Assert.Null(fila.PrecioBaseEquivalenteUsd);
        Assert.Null(fila.CostoEquivalenteUsd);
        Assert.DoesNotContain(vm.ColumnasTabla(puedeVerCosto: true), c => c.EnDolares);
    }

    [Theory]
    [InlineData("margen", "asc", new[] { 2, 3, 1 })]
    [InlineData("margen", "desc", new[] { 1, 3, 2 })]
    [InlineData("precio-usd", "asc", new[] { 3, 1, 2 })]
    [InlineData("costo-usd", "desc", new[] { 2, 1, 3 })]
    public void Paginar_OrdenaPorLasColumnasNuevas(string orden, string direccion, int[] esperado)
    {
        var vm = new CatalogoUnificadoViewModel
        {
            OrderBy = orden,
            OrderDirection = direccion,
            Productos = new List<FilaCatalogo>
            {
                new() { ProductoId = 1, Nombre = "A", PrecioActual = 200m, Costo = 50m, MargenPorcentaje = 40m },
                new() { ProductoId = 2, Nombre = "B", PrecioActual = 300m, Costo = 90m, MargenPorcentaje = -5m },
                new() { ProductoId = 3, Nombre = "C", PrecioActual = 100m, Costo = 10m, MargenPorcentaje = 12.5m },
            }
        };

        vm.Paginar(1);

        Assert.Equal(esperado, vm.Productos.Select(f => f.ProductoId).ToArray());
    }
}
