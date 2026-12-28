using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// El alta y la edición de producto son un solo formulario (_ProductoFormulario.cshtml, rediseño de Inventario del
/// 2026-12-27) que se dibuja con el juego de ids de cada modo. Los scripts del alta, de la edición y del cálculo de
/// precios, y las pruebas de navegador, buscan esos ids por nombre: tienen que seguir siendo los de siempre.
/// </summary>
public class ProductoFormularioIdsContractTests
{
    [Fact]
    public void ElAlta_ConservaSusIds()
    {
        var ids = ProductoFormularioIds.Alta;
        Assert.Equal("modal-nuevo-producto", ids.Dialogo);
        Assert.Equal("form-nuevo-producto", ids.Formulario);
        Assert.Equal("btn-guardar-producto", ids.Guardar);
        Assert.Equal("prod-create-Codigo", ids.Codigo);
        Assert.Equal("prod-create-Nombre", ids.Nombre);
        Assert.Equal("modal-categoriaId", ids.Categoria);
        Assert.Equal("modal-marcaId", ids.Marca);
        Assert.Equal("modal-precioCompra", ids.CompraConIva);
        Assert.Equal("modal-precioCompraRealFinal", ids.CostoRealOculto);
        Assert.Equal("modal-precioFinal", ids.PrecioFinal);
        Assert.Equal("modal-caracteristicas-body", ids.CaracteristicasCuerpo);
        Assert.Equal("prod-create-StockActual", ids.StockActual);
    }

    [Fact]
    public void LaEdicion_ConservaSusIds()
    {
        var ids = ProductoFormularioIds.Edicion;
        Assert.Equal("modal-editar-producto", ids.Dialogo);
        Assert.Equal("form-editar-producto", ids.Formulario);
        Assert.Equal("btn-guardar-producto-edit", ids.Guardar);
        Assert.Equal("prod-edit-codigo", ids.Codigo);
        Assert.Equal("prod-edit-nombre", ids.Nombre);
        Assert.Equal("prod-edit-categoriaId", ids.Categoria);
        Assert.Equal("prod-edit-precioCompra", ids.CompraConIva);
        Assert.Equal("prod-edit-precioCompraRealFinal", ids.CostoRealOculto);
        Assert.Equal("prod-edit-precioFinal", ids.PrecioFinal);
        Assert.Equal("prod-edit-activo", ids.Activo);
        Assert.Equal("prod-edit-stockActual", ids.StockActual);
    }

    // Cada id del cálculo de precios existe en el juego de su modo: producto-precio-calculo.js los nombra uno por uno.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ElCalculoDePrecios_EncuentraTodosSusCampos(bool alta)
    {
        var ids = alta ? ProductoFormularioIds.Alta : ProductoFormularioIds.Edicion;
        var script = File.ReadAllText(Path.Combine(Raiz(), "wwwroot", "js", "producto-precio-calculo.js"));
        foreach (var id in new[]
                 {
                     ids.CompraConIva, ids.IvaCompra, ids.CompraSinIva, ids.IvaCompraImporte, ids.Envio, ids.Percepciones,
                     ids.OtrosCostos, ids.CostoReal, ids.CostoRealOculto, ids.Ganancia, ids.GananciaPesos, ids.PrecioFinal,
                     ids.Alicuota, ids.PorcentajeIva, ids.VentaSinIva, ids.IvaVenta
                 })
            Assert.Contains($"'{id}'", script);
    }

    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
