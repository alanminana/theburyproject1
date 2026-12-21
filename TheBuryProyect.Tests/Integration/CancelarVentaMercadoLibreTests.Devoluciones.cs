using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// P13 bis: la misma garantía al completar una devolución desde Devoluciones. Si Mercado Libre ya reingresó el stock, se completa sin sumarlo otra vez;
/// el importe, la nota de crédito, el egreso de caja y el estado de las unidades quedan igual que siempre.
/// </summary>
public sealed partial class CancelarVentaMercadoLibreTests
{
    private const string Constancia = "Mercado Libre ya había reingresado el stock de esta venta";

    [Theory]
    // Mercado Libre no devolvió el stock: completar lo suma, como siempre.
    [InlineData(Camino.SinOrdenMl, false)]
    [InlineData(Camino.SinDevolucion, false)]
    [InlineData(Camino.NoReingresa, false)]
    [InlineData(Camino.Danado, false)]
    [InlineData(Camino.ReclamoDanado, false)]
    // Mercado Libre ya lo devolvió: completar no lo suma.
    [InlineData(Camino.Devolucion, true)]
    [InlineData(Camino.DevolucionYReclamoPosterior, true)]
    [InlineData(Camino.Reclamo, true)]
    [InlineData(Camino.ReclamoYOtroReclamo, true)]
    [InlineData(Camino.SoloElMovimiento, true)]
    public async Task CompletarDevolucion_SumaElStockSoloSiMercadoLibreNoLoDevolvio(Camino camino, bool yaDevuelto)
    {
        var v = await SembrarAsync(camino != Camino.SinOrdenMl, EstadoVenta.Confirmada);
        await RecorrerAsync(camino, v);

        var id = await DevolverAsync(v, cantidad: 2, AccionProducto.ReintegrarStock);

        var foto = await FotoDevolucionAsync(id, v);
        // Había 10, se vendieron 2: quedan 10 por cualquier camino, con una sola entrada.
        Assert.Equal((EstadoDevolucion.Completada, 10m, 1), (foto.Estado, foto.Stock, foto.Entradas));
        // El dinero no depende de quién devolvió el stock: la nota de crédito es por lo cobrado y la caja no se mueve.
        Assert.Equal((100m, 100m, 0m), (foto.Total, foto.NotaCredito, foto.EgresoCaja));
        // La unidad que el reclamo ya dejó disponible sigue así; las demás quedan «Devuelta», como siempre.
        Assert.Equal(camino is Camino.Reclamo or Camino.ReclamoYOtroReclamo ? EstadoUnidad.EnStock : EstadoUnidad.Devuelta, foto.Unidad);
        Assert.Equal((yaDevuelto, yaDevuelto), (foto.Observaciones.Contains(Constancia), foto.Auditoria.Contains("SiguenContadas=0")));

        // Repetirla se rechaza y no cambia nada.
        await Assert.ThrowsAsync<InvalidOperationException>(() => CompletarAsync(id));
        Assert.Equal(foto, await FotoDevolucionAsync(id, v));
    }

    /// <summary>Mercado Libre devuelve la venta entera: ninguna devolución parcial posterior tiene algo que sumar.</summary>
    [Theory]
    [InlineData(true, 10, 10)]
    [InlineData(false, 9, 10)]
    public async Task CompletarDevolucionesParciales_NuncaPasaDeLoVendido(bool yaDevuelto, int trasLaPrimera, int trasLaSegunda)
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(yaDevuelto ? Camino.Devolucion : Camino.SinDevolucion, v);

        var primera = await DevolverAsync(v, cantidad: 1, AccionProducto.ReintegrarStock);
        Assert.Equal((trasLaPrimera, 50m), ((int)(await FotoAsync(v)).Stock, (await FotoDevolucionAsync(primera, v)).NotaCredito));
        var segunda = await DevolverAsync(v, cantidad: 1, AccionProducto.ReintegrarStock, conUnidad: false);

        var foto = await FotoDevolucionAsync(segunda, v);
        Assert.Equal((trasLaSegunda, yaDevuelto ? 1 : 2, 50m), ((int)foto.Stock, foto.Entradas, foto.NotaCredito));
    }

    /// <summary>Cada acción conserva su efecto sobre la unidad física. Lo que no vuelve a la venta sigue contado en el stock, y la devolución lo avisa.</summary>
    [Theory]
    [InlineData(false, AccionProducto.ReintegrarStock, 9, EstadoUnidad.Devuelta)]
    [InlineData(false, AccionProducto.Cuarentena, 9, EstadoUnidad.Devuelta)]
    [InlineData(false, AccionProducto.Reparacion, 8, EstadoUnidad.EnReparacion)]
    [InlineData(false, AccionProducto.DevolverProveedor, 8, EstadoUnidad.Devuelta)]
    [InlineData(false, AccionProducto.Descarte, 8, EstadoUnidad.Baja)]
    [InlineData(true, AccionProducto.ReintegrarStock, 10, EstadoUnidad.EnStock)]
    [InlineData(true, AccionProducto.Cuarentena, 10, EstadoUnidad.Devuelta)]
    [InlineData(true, AccionProducto.Reparacion, 10, EstadoUnidad.EnReparacion)]
    [InlineData(true, AccionProducto.DevolverProveedor, 10, EstadoUnidad.Devuelta)]
    [InlineData(true, AccionProducto.Descarte, 10, EstadoUnidad.Baja)]
    public async Task CompletarDevolucion_PorAccion(bool yaDevuelto, AccionProducto accion, int stock, EstadoUnidad unidad)
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(yaDevuelto ? Camino.Reclamo : Camino.SinDevolucion, v);

        var foto = await FotoDevolucionAsync(await DevolverAsync(v, cantidad: 1, accion), v);

        Assert.Equal((stock, unidad, 50m), ((int)foto.Stock, foto.Unidad, foto.NotaCredito));
        var vuelve = accion is AccionProducto.ReintegrarStock or AccionProducto.Cuarentena;
        Assert.Equal(yaDevuelto && !vuelve, foto.Observaciones.Contains("siguen contadas en el stock: 1."));
        Assert.Equal(yaDevuelto, foto.Auditoria.Contains($"SiguenContadas={(vuelve ? 0 : 1)}"));
    }

    /// <summary>El reclamo dejó la unidad disponible y se vendió a otra persona: completar la devolución anterior no se la quita.</summary>
    [Fact]
    public async Task CompletarDevolucion_LaUnidadYaSeVendioDeNuevo_NoSeToca()
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(Camino.Reclamo, v);
        var id = await CrearYAprobarAsync(v, cantidad: 2, AccionProducto.Descarte);
        var otraLinea = await EnScopeAsync(async s =>
        {
            var ctx = s.GetRequiredService<AppDbContext>();
            var otra = new Venta { Numero = "OTRA" + v.VentaId, ClienteId = v.ClienteId, Estado = EstadoVenta.Confirmada, FechaVenta = DateTime.UtcNow };
            otra.Detalles.Add(new VentaDetalle { ProductoId = v.ProductoId, Cantidad = 1, PrecioUnitario = 50m, Subtotal = 50m });
            ctx.Ventas.Add(otra);
            await ctx.SaveChangesAsync();
            await s.GetRequiredService<IProductoUnidadService>().MarcarVendidaAsync(v.UnidadId, otra.Detalles.Single().Id, v.ClienteId, Usuario);
            return otra.Detalles.Single().Id;
        });

        await CompletarAsync(id);

        var foto = await FotoDevolucionAsync(id, v);
        Assert.Equal((EstadoDevolucion.Completada, 10m, 1, EstadoUnidad.Vendida), (foto.Estado, foto.Stock, foto.Entradas, foto.Unidad));
        Assert.Equal(otraLinea, await EnScopeAsync(s => s.GetRequiredService<AppDbContext>().ProductoUnidades
            .Where(u => u.Id == v.UnidadId).Select(u => u.VentaDetalleId).SingleAsync()));
    }

    /// <summary>Con reembolso, el efectivo sale una sola vez y por lo cobrado, haya devuelto el stock quien lo haya devuelto.</summary>
    [Theory]
    [InlineData(Camino.SinDevolucion)]
    [InlineData(Camino.Devolucion)]
    public async Task CompletarDevolucion_ConReembolso_ElEgresoNoCambia(Camino camino)
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(camino, v);

        var foto = await FotoDevolucionAsync(await DevolverAsync(v, cantidad: 2, AccionProducto.ReintegrarStock, TipoResolucionDevolucion.ReembolsoDinero), v);

        Assert.Equal((10m, 1, 100m, 0m, 100m), (foto.Stock, foto.Entradas, foto.Total, foto.NotaCredito, foto.EgresoCaja));
    }

    /// <summary>En un cambio, lo que el cliente se lleva sale del stock igual, haya reingresado lo devuelto quien lo haya reingresado.</summary>
    [Theory]
    [InlineData(Camino.SinDevolucion, TipoResolucionDevolucion.CambioMismoProducto)]
    [InlineData(Camino.Devolucion, TipoResolucionDevolucion.CambioMismoProducto)]
    [InlineData(Camino.Reclamo, TipoResolucionDevolucion.CambioMismoProducto)]
    [InlineData(Camino.Reclamo, TipoResolucionDevolucion.CambioOtroProducto)]
    public async Task CompletarCambio_LoQueSeLlevaSaleDelStock(Camino camino, TipoResolucionDevolucion resolucion)
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        var otro = await SembrarAsync(conOrden: false, EstadoVenta.Confirmada);
        await RecorrerAsync(camino, v);
        var id = await CrearYAprobarAsync(v, cantidad: 2, AccionProducto.ReintegrarStock, resolucion);
        var esOtro = resolucion == TipoResolucionDevolucion.CambioOtroProducto;

        await EnScopeAsync(async s =>
        {
            var servicio = s.GetRequiredService<IDevolucionService>();
            var codigo = await s.GetRequiredService<AppDbContext>().Productos.Where(p => p.Id == otro.ProductoId).Select(p => p.Codigo).SingleAsync();
            return await servicio.CompletarDevolucionAsync(id, (await servicio.ObtenerDevolucionAsync(id))!.RowVersion,
                esOtro ? [new CambioEntregaRenglon { Codigo = codigo, Cantidad = 2 }] : null);
        });

        var foto = await FotoDevolucionAsync(id, v);
        // Lo devuelto entra una sola vez, por Mercado Libre o por la devolución: 8 + 2, menos lo que se lleva.
        Assert.Equal((EstadoDevolucion.Completada, 1, 0m, 0m), (foto.Estado, foto.Entradas, foto.NotaCredito, foto.EgresoCaja));
        Assert.Equal(esOtro ? (10m, 6m) : (8m, 8m), (foto.Stock, (await FotoAsync(otro)).Stock));
        var salida = await EnScopeAsync(s => s.GetRequiredService<AppDbContext>().MovimientosStock
            .SingleAsync(m => m.Tipo == TipoMovimiento.Salida && m.Motivo!.StartsWith("Entrega por cambio") && (m.ProductoId == v.ProductoId || m.ProductoId == otro.ProductoId)));
        Assert.Equal((esOtro ? otro.ProductoId : v.ProductoId, 2m), (salida.ProductoId, salida.Cantidad));
    }

    /// <summary>La constancia no pasa del límite de la columna: se recorta el texto anterior, no la constancia.</summary>
    [Fact]
    public async Task CompletarDevolucion_ConObservacionesLargas_ConservaLaConstancia()
    {
        var v = await SembrarAsync(conOrden: true, EstadoVenta.Confirmada);
        await RecorrerAsync(Camino.Devolucion, v);
        var id = await CrearYAprobarAsync(v, cantidad: 2, AccionProducto.Descarte, observaciones: new string('x', 500));

        await CompletarAsync(id);

        var texto = (await FotoDevolucionAsync(id, v)).Observaciones;
        Assert.Equal((500, true), (texto.Length, texto.StartsWith('x')));
        Assert.EndsWith("siguen contadas en el stock: 2.", texto);
    }

    // ------------------------------------------------------------------ operaciones y fotos

    private sealed record FotoDev(
        EstadoDevolucion Estado, decimal Stock, int Entradas, decimal Total, decimal NotaCredito, decimal EgresoCaja, EstadoUnidad Unidad,
        string Observaciones, string Auditoria);

    private async Task<int> DevolverAsync(
        Sembrada v, int cantidad, AccionProducto accion, TipoResolucionDevolucion resolucion = TipoResolucionDevolucion.NotaCredito, bool conUnidad = true)
    {
        var id = await CrearYAprobarAsync(v, cantidad, accion, resolucion, conUnidad);
        await CompletarAsync(id);
        return id;
    }

    private Task<int> CrearYAprobarAsync(
        Sembrada v, int cantidad, AccionProducto accion, TipoResolucionDevolucion resolucion = TipoResolucionDevolucion.NotaCredito, bool conUnidad = true,
        string? observaciones = null) => EnScopeAsync(async s =>
    {
        var servicio = s.GetRequiredService<IDevolucionService>();
        var creada = await servicio.CrearDevolucionAsync(
            new Devolucion
            {
                VentaId = v.VentaId, ClienteId = v.ClienteId, Descripcion = "QA", TipoResolucion = resolucion, ObservacionesInternas = observaciones
            },
            [new DevolucionDetalle { ProductoId = v.ProductoId, Cantidad = cantidad, AccionRecomendada = accion, ProductoUnidadId = conUnidad ? v.UnidadId : null }]);
        await servicio.AprobarDevolucionAsync(creada.Id, Usuario, creada.RowVersion);
        return creada.Id;
    });

    private Task<Devolucion> CompletarAsync(int id) => EnScopeAsync(async s =>
    {
        var servicio = s.GetRequiredService<IDevolucionService>();
        return await servicio.CompletarDevolucionAsync(id, (await servicio.ObtenerDevolucionAsync(id))!.RowVersion);
    });

    private Task<FotoDev> FotoDevolucionAsync(int id, Sembrada v) => EnScopeAsync(async s =>
    {
        var ctx = s.GetRequiredService<AppDbContext>();
        var d = await ctx.Devoluciones.AsNoTracking().SingleAsync(x => x.Id == id);
        var venta = await FotoAsync(v);
        return new FotoDev(
            d.Estado, venta.Stock, venta.Entradas, d.TotalDevolucion,
            (await ctx.NotasCredito.Where(n => n.DevolucionId == id).Select(n => n.MontoTotal).ToListAsync()).Sum(),
            (await ctx.MovimientosCaja.Where(m => m.Concepto == ConceptoMovimientoCaja.DevolucionCliente && m.ReferenciaId == id).Select(m => m.Monto).ToListAsync()).Sum(),
            venta.Unidad, d.ObservacionesInternas ?? "",
            string.Join("|", await ctx.SeguridadEventosAuditoria
                .Where(e => e.Modulo == "Devoluciones" && e.Entidad == "Devolucion:" + id).Select(e => e.Detalle).ToListAsync()));
    });
}
