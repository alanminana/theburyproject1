using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

// Requisito §12: si el dólar cambia mientras se prepara una venta, no se modifica en silencio lo que se está por confirmar.
public partial class VentaServiciosEnvioArmadoTests
{
    [Fact]
    public async Task AltaDolarizada_ConLosPreciosMostradosVigentes_NoPideNada()
    {
        var (cliente, producto) = await SeedBaseAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);

        var venta = await CargarVentaAsync((await _service.CreateAsync(Mostrada(cliente.Id, producto.Id))).Id);

        Assert.Equal(1_000m + 300m + 500m, venta.Total);
    }

    [Fact]
    public async Task AltaDolarizada_SiCambioElPrecioDeLoMostrado_NoCreaLaVenta_YConfirmandoSi()
    {
        var (cliente, producto) = await SeedBaseAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        var preparada = Mostrada(cliente.Id, producto.Id);
        // La revaluación cambia el precio mientras la venta está en pantalla.
        await DeclararCotizacionAsync();
        await CambiarPrecioAsync(producto.Id, 1_250m);

        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(() => _service.CreateAsync(preparada));

        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal((1_000m, 1_250m, 250m), (cambio.Anterior, cambio.Nuevo, cambio.Diferencia));
        Assert.Equal(((decimal?)null, 2_050m), (rechazo.Comparacion.TotalAnterior, rechazo.Comparacion.TotalNuevo));
        await _context.SaveChangesAsync();
        Assert.Equal(0, await _context.Ventas.CountAsync(v => v.ClienteId == cliente.Id));

        var confirmada = Mostrada(cliente.Id, producto.Id);
        confirmada.ConfirmacionImportes = rechazo.Comparacion.Huella;
        var venta = await CargarVentaAsync((await _service.CreateAsync(confirmada)).Id);
        Assert.Equal((2_050m, 1_250m), (venta.Total, venta.Detalles.Single().PrecioUnitario));
    }

    [Theory]
    [InlineData(TipoServicioVenta.Armado3)]
    [InlineData(TipoServicioVenta.EnvioRural)]
    public async Task AltaDolarizada_TambienProtegeArmadoYEnvioMostrados(TipoServicioVenta servicio)
    {
        var (cliente, producto) = await SeedBaseAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        await DeclararCotizacionAsync();
        await _precios.GuardarAsync(new[] { new ServicioVentaPrecioComando(servicio, 999m, true) });

        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.CreateAsync(Mostrada(cliente.Id, producto.Id)));

        Assert.Equal(999m, Assert.Single(rechazo.Comparacion.Cambios).Nuevo);
    }

    [Fact]
    public async Task AltaEnPesos_SigueComoSiempre_AunqueElPrecioEnviadoSeaOtro()
    {
        var (cliente, producto) = await SeedBaseAsync();
        var preparada = Mostrada(cliente.Id, producto.Id);
        await CambiarPrecioAsync(producto.Id, 1_250m);

        var venta = await CargarVentaAsync((await _service.CreateAsync(preparada)).Id);

        Assert.Equal(1_250m, venta.Detalles.Single().PrecioUnitario);
    }

    [Fact]
    public async Task EdicionDolarizada_UnProductoAgregado_TambienSeComparaConLoMostrado()
    {
        var (venta, cliente, producto) = await SeedPendienteAsync();
        var (_, agregado) = await SeedBaseAsync();
        await ModoDolarizadoDePrueba.PonerAsync(_context, 1_000m);
        var edicion = Edicion(venta, cliente.Id, producto.Id);
        edicion.Detalles.Add(new VentaDetalleViewModel { ProductoId = agregado.Id, Cantidad = 1, PrecioUnitario = 1_000m });
        await DeclararCotizacionAsync();
        await CambiarPrecioAsync(agregado.Id, 1_100m);

        var rechazo = await Assert.ThrowsAsync<CambioDeImportesSinConfirmarException>(
            () => _service.UpdateAsync(venta.Id, edicion));

        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal((1_000m, 1_100m), (cambio.Anterior, cambio.Nuevo));
        Assert.Contains(agregado.Nombre, cambio.Detalle);
    }

    /// <summary>Quien cambia un precio en modo dolarizado declara la cotización con la que lo hace.</summary>
    private async Task DeclararCotizacionAsync() =>
        _context.IngresoEnPesosDeclarado = (await ReferenciaMonetaria.LeerAsync(_context)).Token;

    /// <summary>Una venta tal como la envía el asistente: con los precios que tenía en pantalla.</summary>
    private static VentaViewModel Mostrada(int clienteId, int productoId)
    {
        var vm = Vm(clienteId, productoId, armado: TipoServicioVenta.Armado3, tipoEnvio: TipoServicioVenta.EnvioRural);
        vm.PreciosServiciosMostrados =
            $"{(int)TipoServicioVenta.Armado3}:{PrecioArmado3};{(int)TipoServicioVenta.EnvioRural}:{PrecioEnvioRural}";
        return vm;
    }
}
