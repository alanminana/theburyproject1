using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

// D-06: editar una venta pendiente no puede cambiar importes que vienen del catálogo sin que alguien los confirme.
public partial class VentaServiciosEnvioArmadoTests
{
    [Fact]
    public async Task Confirmacion_SinCambiosDeCatalogo_NoPideNada_AunqueCambieLaCantidad()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();

        await _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id, cantidad: 3));

        Assert.Equal(3_000m + 900m + 500m, (await CargarVentaAsync(venta.Id)).Total);
    }

    [Fact]
    public async Task Confirmacion_PrecioDelProductoCambiado_NoGuardaNada_YMuestraAntesYDespues()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var antes = await FotoAsync(venta.Id);

        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));

        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal((1_000m, 1_250m), (cambio.Anterior, cambio.Nuevo));
        Assert.Contains(producto.Nombre, cambio.Detalle);
        Assert.Equal((venta.Total, venta.Total + 500m), (rechazo.Comparacion.TotalAnterior, rechazo.Comparacion.TotalNuevo));

        // Ni en la base ni pendiente de guardar en el contexto de la solicitud.
        await _context.SaveChangesAsync();
        Assert.Equal(antes, await FotoAsync(venta.Id));
    }

    [Fact]
    public async Task Confirmacion_ConLaHuellaMostrada_AplicaLosImportesNuevos()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));
        _context.ChangeTracker.Clear();

        var confirmada = Edicion(venta, cliente.Id, producto.Id);
        confirmada.ConfirmacionImportes = rechazo.Comparacion.Huella;
        await _service.UpdateAsync(venta.Id, confirmada);

        var guardada = await CargarVentaAsync(venta.Id);
        Assert.Equal(venta.Total + 500m, guardada.Total);
        Assert.Equal(1_250m, guardada.Detalles.Single(d => !d.IsDeleted).PrecioUnitario);
    }

    [Fact]
    public async Task Confirmacion_QuedaSinEfecto_SiElImporteVuelveACambiar()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var primera = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));
        _context.ChangeTracker.Clear();
        await CambiarPrecioAsync(producto.Id, 1_400m);

        var atrasada = Edicion(venta, cliente.Id, producto.Id);
        atrasada.ConfirmacionImportes = primera.Comparacion.Huella;
        var segunda = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, atrasada));

        Assert.NotEqual(primera.Comparacion.Huella, segunda.Comparacion.Huella);
        Assert.Equal(venta.Total, (await CargarVentaAsync(venta.Id)).Total);
    }

    [Fact]
    public async Task Confirmacion_NoValeParaOtroContenidoDeLaVenta()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));
        _context.ChangeTracker.Clear();

        var distinta = Edicion(venta, cliente.Id, producto.Id, cantidad: 5);
        distinta.ConfirmacionImportes = rechazo.Comparacion.Huella;

        await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(() => _service.UpdateAsync(venta.Id, distinta));
    }

    [Theory]
    [InlineData(TipoServicioVenta.Armado3, "armado")]
    [InlineData(TipoServicioVenta.EnvioRural, "envío")]
    public async Task Confirmacion_TambienParaArmadoYEnvio(TipoServicioVenta servicio, string palabra)
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        await _precios.GuardarAsync(new[] { new ServicioVentaPrecioComando(servicio, 999m, true) });

        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));

        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal(999m, cambio.Nuevo);
        Assert.Contains(palabra, cambio.Concepto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirmacion_ElegirOtroServicioOQuitarlo_EsDecisionDelUsuario()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        var edicion = Vm(cliente.Id, producto.Id, cantidad: 2,
            armado: TipoServicioVenta.Armado5, tipoEnvio: TipoServicioVenta.EnvioCiudad);
        (edicion.Id, edicion.RowVersion, edicion.FechaVenta) = (venta.Id, venta.RowVersion, venta.FechaVenta);

        await _service.UpdateAsync(venta.Id, edicion);

        Assert.Equal(2_000m + 900m + 200m, (await CargarVentaAsync(venta.Id)).Total);
    }

    [Fact]
    public async Task Confirmacion_UnCambioDeSoloCosto_NoCambiaImportesYNoPideNada()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        var entidad = await _context.Productos.SingleAsync(p => p.Id == producto.Id);
        entidad.PrecioCompra = 800m;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        await _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id));

        Assert.Equal(venta.Total, (await CargarVentaAsync(venta.Id)).Total);
    }

    [Fact]
    public async Task Confirmacion_InformaLasDiferencias_YConservaElDescuentoDeLaLinea()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        // Descuento del 10 % ya guardado: el usuario de la prueba no tiene permiso de descuentos, así que se conserva.
        await _context.Database.ExecuteSqlRawAsync(
            "UPDATE VentaDetalles SET Descuento = 10, Subtotal = 1800 WHERE VentaId = {0}", venta.Id);
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));
        _context.ChangeTracker.Clear();

        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal(250m, cambio.Diferencia);
        Assert.Equal(rechazo.Comparacion.TotalNuevo - rechazo.Comparacion.TotalAnterior, rechazo.Comparacion.Diferencia);
        var confirmada = Edicion(venta, cliente.Id, producto.Id);
        confirmada.ConfirmacionImportes = rechazo.Comparacion.Huella;
        await _service.UpdateAsync(venta.Id, confirmada);

        var guardada = await CargarVentaAsync(venta.Id);
        var linea = guardada.Detalles.Single(d => !d.IsDeleted);
        Assert.Equal((10m, 2_250m), (linea.Descuento, linea.Subtotal));
        Assert.Equal(rechazo.Comparacion.TotalNuevo, guardada.Total);
    }

    [Fact]
    public async Task Confirmacion_NoValeSiCambiaElCliente_AunqueLosImportesSeanIguales()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        var (otroCliente, _) = await SeedBaseAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);
        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, Edicion(venta, cliente.Id, producto.Id)));
        _context.ChangeTracker.Clear();

        var distinta = Edicion(venta, otroCliente.Id, producto.Id);
        distinta.ConfirmacionImportes = rechazo.Comparacion.Huella;

        await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(() => _service.UpdateAsync(venta.Id, distinta));
        Assert.Equal(cliente.Id, (await CargarVentaAsync(venta.Id)).ClienteId);
    }

    private async Task<(Venta Venta, Cliente Cliente, Producto Producto)> SeedPendienteAsync()
    {
        var (cliente, producto) = await SeedBaseAsync();
        var creada = await _service.CreateAsync(Vm(cliente.Id, producto.Id, cantidad: 2,
            armado: TipoServicioVenta.Armado3, tipoEnvio: TipoServicioVenta.EnvioRural));
        // SQLite no genera rowversion: se fija uno, como hacen los demás tests de Update.
        await _context.Database.ExecuteSqlRawAsync(
            "UPDATE Ventas SET RowVersion = X'0102030405060708' WHERE Id = {0}", creada.Id);
        return (await CargarVentaAsync(creada.Id), cliente, producto);
    }

    private static VentaViewModel Edicion(Venta venta, int clienteId, int productoId, int cantidad = 2)
    {
        var vm = Vm(clienteId, productoId, cantidad,
            armado: TipoServicioVenta.Armado3, tipoEnvio: TipoServicioVenta.EnvioRural);
        (vm.Id, vm.RowVersion, vm.FechaVenta) = (venta.Id, venta.RowVersion, venta.FechaVenta);
        return vm;
    }

    private async Task CambiarPrecioAsync(int productoId, decimal precio)
    {
        var producto = await _context.Productos.SingleAsync(p => p.Id == productoId);
        producto.PrecioVenta = precio;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private async Task<string> FotoAsync(int ventaId)
    {
        var venta = await CargarVentaAsync(ventaId);
        return string.Join("|", venta.Total, venta.Subtotal, venta.Envio?.CostoEnvio, string.Join(";", venta.Detalles
            .OrderBy(d => d.Id)
            .Select(d => $"{d.Id},{d.IsDeleted},{d.Cantidad},{d.PrecioUnitario},{d.ArmadoPrecioUnitario},{d.CostoUnitarioAlMomento}")));
    }
}
