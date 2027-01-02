using System.Security.Claims;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Reorganización de 12 a 8 entradas: agrupar pantallas no puede quitar ni inventar accesos. Cada permiso que antes
/// tenía una entrada propia en el menú debe seguir teniendo un camino, sin ofrecer destinos que el usuario no puede abrir.
/// </summary>
public class NavegacionModulosTests
{
    private static ClaimsPrincipal Con(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "test"));

    private static string Ruta(DestinoNav d) => $"{d.Controlador}/{d.Accion}" + (d.Tab is null ? "" : $"?tab={d.Tab}");

    [Fact]
    public void ElMenuCompleto_TieneLasOchoEntradasAprobadas_EnOrden()
    {
        var superAdmin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

        var titulos = NavegacionModulos.Menu(superAdmin, null).Select(m => m.Titulo);

        Assert.Equal(["Ventas", "Clientes", "Cajas", "Documentos", "Inventario", "Proveedores", "Reportes", "Mercado Libre"], titulos);
    }

    [Fact]
    public void SinPermisos_NoHayEntradas() => Assert.Empty(NavegacionModulos.Menu(Con(), null));

    // Un solo permiso: la entrada del módulo abre directamente la pantalla que ese permiso habilita.
    [Theory]
    [InlineData("ventas.view", "Ventas", "Venta/Index")]
    [InlineData("cotizaciones.view", "Ventas", "Cotizacion/Listado")]
    [InlineData("devoluciones.view", "Ventas", "Devolucion/Index")]
    [InlineData("clientes.view", "Clientes", "Cliente/Index")]
    [InlineData("creditos.view", "Clientes", "Credito/Index")]
    [InlineData("clientes.viewdocs", "Clientes", "DocumentoCliente/Index")]
    [InlineData("caja.view", "Cajas", "Caja/Index")]
    [InlineData("documentos.view", "Documentos", "Documento/Index")]
    [InlineData("productos.view", "Inventario", "Catalogo/Index?tab=productos")]
    [InlineData("precios.view", "Inventario", "ListaPrecio/Index")]
    [InlineData("stock.viewalerts", "Inventario", "AlertaStock/Index")]
    [InlineData("movimientos.view", "Inventario", "MovimientoStock/Index")]
    [InlineData("proveedores.view", "Proveedores", "Proveedor/Index")]
    [InlineData("ordenescompra.view", "Proveedores", "OrdenCompra/Index")]
    [InlineData("cuentasporpagar.view", "Proveedores", "CuentaPorPagar/Index")]
    [InlineData("tesoreria.view", "Proveedores", "Tesoreria/Index")]
    [InlineData("reportes.view", "Reportes", "Reporte/Index")]
    [InlineData("valoracionstock.view", "Reportes", "ValoracionStock/Index")]
    [InlineData("mercadolibre.view", "Mercado Libre", "MercadoLibre/Dashboard")]
    public void UnSoloPermiso_ConservaSuAcceso(string permiso, string modulo, string destino)
    {
        var entrada = Assert.Single(NavegacionModulos.Menu(Con(permiso), null));

        Assert.Equal(modulo, entrada.Titulo);
        Assert.Equal(destino, Ruta(entrada.Destino));
    }

    // MoraController exige cobranzas.viewarrears y cada acción mora.view: con uno solo no se ofrece.
    [Fact]
    public void Mora_ExigeLosDosPermisosDelController()
    {
        Assert.Empty(NavegacionModulos.Menu(Con("mora.view"), null));
        Assert.Empty(NavegacionModulos.Menu(Con("cobranzas.viewarrears"), null));

        var entrada = Assert.Single(NavegacionModulos.Menu(Con("mora.view", "cobranzas.viewarrears"), null));
        Assert.Equal("Mora/Index", Ruta(entrada.Destino));
    }

    [Fact]
    public void LaBarra_MuestraSoloLasPestanasPermitidas()
    {
        var barra = NavegacionModulos.Barra(Con("proveedores.view", "tesoreria.view", "cuentasporpagar.view"), "Tesoreria", "Index");

        Assert.NotNull(barra);
        Assert.Equal(["Proveedores", "Facturas y pagos"], barra!.Pestanas.Select(p => p.Titulo));
        Assert.Equal("Facturas y pagos", Assert.Single(barra.Pestanas, p => p.Activa).Titulo);
        Assert.Equal(["Facturas", "Pagos hechos", "Por proveedor"], barra.SubPestanas.Select(p => p.Titulo));
        Assert.Equal("Pagos hechos", Assert.Single(barra.SubPestanas, p => p.Activa).Titulo);
    }

    // Tanda 7 de Proveedores (S-09, A-1): «Facturas y pagos» se ve con cualquiera de los dos permisos y cada vista pide el suyo.
    // Un rol a medida de cada lado conserva exactamente lo que veía: ni gana Pagos hechos ni pierde Facturas.
    [Fact]
    public void FacturasYPagos_ConSoloCuentasPorPagar_NoOfrecePagosHechos()
    {
        var u = Con("cuentasporpagar.view");

        Assert.Equal("CuentaPorPagar/Index", Ruta(Assert.Single(NavegacionModulos.Menu(u, null)).Destino));
        var barra = NavegacionModulos.Barra(u, "CuentaPorPagar", "Antiguedad");
        Assert.NotNull(barra);
        Assert.Empty(barra!.Pestanas);
        Assert.Equal(["Facturas", "Por proveedor"], barra.SubPestanas.Select(p => p.Titulo));
        Assert.Equal("Por proveedor", Assert.Single(barra.SubPestanas, p => p.Activa).Titulo);
    }

    [Fact]
    public void FacturasYPagos_ConSoloTesoreria_AbrePagosHechosSinBarra()
    {
        var u = Con("tesoreria.view", "proveedores.view");

        var menu = Assert.Single(NavegacionModulos.Menu(u, null));
        Assert.Equal("Proveedor/Index", Ruta(menu.Destino));
        var barra = NavegacionModulos.Barra(u, "Tesoreria", "Index");
        Assert.Equal(["Proveedores", "Facturas y pagos"], barra!.Pestanas.Select(p => p.Titulo));
        Assert.Equal("Tesoreria/Index", Ruta(Assert.Single(barra.Pestanas, p => p.Activa).Destino));
        Assert.Empty(barra.SubPestanas);
        Assert.DoesNotContain(barra.Pestanas, p => p.Titulo == "Tesorería");
    }

    [Fact]
    public void ConUnaSolaPestana_NoHayBarra() =>
        Assert.Null(NavegacionModulos.Barra(Con("tesoreria.view"), "Tesoreria", "Index"));

    [Fact]
    public void CajeroDeCobranza_LlegaALasVistasDeMora()
    {
        var barra = NavegacionModulos.Barra(Con("clientes.view", "creditos.view", "mora.view", "cobranzas.viewarrears"), "Mora", "ClientesMora");

        Assert.Equal(["Clientes", "Créditos", "Cobranza y mora"], barra!.Pestanas.Select(p => p.Titulo));
        Assert.Equal(["Panel", "Clientes en mora", "Alertas", "Registro de procesos"], barra.SubPestanas.Select(p => p.Titulo));
        Assert.Equal("Clientes en mora", Assert.Single(barra.SubPestanas, p => p.Activa).Titulo);
    }

    // Rediseño de Inventario (S-28): cinco pestañas, Categorías y Marcas en una; las mismas en el catálogo y en las
    // pantallas propias de Alertas y Movimientos, que las dibujan en su tarjeta.
    [Fact]
    public void Inventario_TieneCincoPestanas_EnEseOrden()
    {
        var superAdmin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

        var barra = NavegacionModulos.BarraDe(superAdmin, "inventario", "alertas");

        Assert.Equal(["Productos", "Alertas", "Movimientos", "Categorías y marcas", "Listas de precios"], barra.Pestanas.Select(p => p.Titulo));
        Assert.Equal(["Catalogo/Index?tab=productos", "Catalogo/Index?tab=alertas", "Catalogo/Index?tab=movimientos",
            "Catalogo/Index?tab=categorias", "ListaPrecio/Index"], barra.Pestanas.Select(p => Ruta(p.Destino)));
        Assert.Equal("alertas", Assert.Single(barra.Pestanas, p => p.Activa).Clave);
        Assert.Empty(barra.SubPestanas);
    }

    // «Categorías y marcas» tiene una vista para cada una (el propietario las prefirió separadas, 2026-12-28).
    [Theory]
    [InlineData("vista-categorias", "Categorías")]
    [InlineData("vista-marcas", "Marcas")]
    public void CategoriasYMarcas_TieneUnaVistaParaCadaUna(string activa, string titulo)
    {
        var barra = NavegacionModulos.VistasDe(Con("productos.view"), "inventario", "categorias", activa);

        Assert.Empty(barra.Pestanas);
        Assert.Equal(["Categorías", "Marcas"], barra.SubPestanas.Select(p => p.Titulo));
        Assert.Equal(["Catalogo/Index?tab=categorias", "Catalogo/Index?tab=marcas"], barra.SubPestanas.Select(p => Ruta(p.Destino)));
        Assert.Equal(titulo, Assert.Single(barra.SubPestanas, p => p.Activa).Titulo);
    }

    [Fact]
    public void InventarioSinCatalogo_LasPestanasDeLaTarjetaUsanSuPantallaPropia()
    {
        var barra = NavegacionModulos.BarraDe(Con("stock.viewalerts", "movimientos.view"), "inventario", "movimientos");

        Assert.Equal(["AlertaStock/Index", "MovimientoStock/Index"], barra.Pestanas.Select(p => Ruta(p.Destino)));
        Assert.Equal("movimientos", Assert.Single(barra.Pestanas, p => p.Activa).Clave);
    }

    // Quien no ve el catálogo conserva la pantalla completa de alertas y movimientos, sin pestañas que darían 403.
    [Fact]
    public void SinCatalogo_LasPestanasDeInventarioUsanSuPantallaPropia()
    {
        var barra = NavegacionModulos.Barra(Con("stock.viewalerts", "movimientos.view", "precios.view"), "ListaPrecio", "Index");

        Assert.Equal(["AlertaStock/Index", "MovimientoStock/Index", "ListaPrecio/Index"], barra!.Pestanas.Select(p => Ruta(p.Destino)));
    }

    [Fact]
    public void Precios_TieneListasYCambiosPorLotes()
    {
        var barra = NavegacionModulos.Barra(Con("precios.view"), "CambiosPrecios", "Index");

        Assert.Empty(barra!.Pestanas);
        // Debajo de la pestaña «Listas de precios», la primera vista se llama «Listas» (rediseño de Inventario, S-19).
        Assert.Equal(["Listas", "Cambios por lotes"], barra.SubPestanas.Select(p => p.Titulo));
    }

    // El catálogo tiene sus propias pestañas en la misma tarjeta; formularios y detalles usan miga.
    [Theory]
    [InlineData("Catalogo", "Index")]
    [InlineData("Proveedor", "Details")]
    [InlineData("CuentaPorPagar", "Pagar")]
    [InlineData("Venta", "Create")]
    [InlineData("Venta", "Details")]
    public void EstasPantallas_NoLlevanBarraDeModulo(string controlador, string accion)
    {
        var superAdmin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

        Assert.Null(NavegacionModulos.Barra(superAdmin, controlador, accion));
    }

    [Theory]
    [InlineData("OrdenCompra", "proveedores")]
    [InlineData("MovimientoStock", "inventario")]
    [InlineData("Devolucion", "ventas")]
    [InlineData("ValoracionStock", "reportes")]
    [InlineData("Mora", "clientes")]
    public void ElMenu_ResaltaElModuloDeCadaPantalla(string controlador, string modulo)
    {
        var superAdmin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

        var activo = Assert.Single(NavegacionModulos.Menu(superAdmin, controlador), m => m.Activo);

        Assert.Equal(modulo, activo.Clave);
    }
}
