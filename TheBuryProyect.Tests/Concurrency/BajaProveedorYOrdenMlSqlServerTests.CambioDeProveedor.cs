using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// P11-A (decisión del propietario): una orden con un cheque o un comprobante del proveedor sin anular no cambia de proveedor. El cambio se
/// decide con los dos proveedores bloqueados y el cheque y la factura se guardan con el candado de su proveedor: en cualquier orden de
/// llegada, nunca queda un cheque o una factura de un proveedor sobre la orden de otro. CAR-51 cubre la eliminación de la orden con un
/// cheque en vuelo, que toma el mismo candado.
/// </summary>
public partial class BajaProveedorYOrdenMlSqlServerTests
{
    private const string AltaDeComprobante = "INSERT INTO [ComprobantesProveedor]";
    private const string OrdenDeOtroProveedor = "La orden de compra no existe o pertenece a otro proveedor.";
    private const string OrdenConCheques = "No se puede cambiar el proveedor: la orden tiene cheques sin anular. Anulalos antes de cambiarlo.";
    private const string OrdenConComprobantes = "No se puede cambiar el proveedor: la orden tiene facturas o notas del proveedor sin anular. Anulalas antes de cambiarlo.";

    [SqlServerConcFact(DisplayName = "[CAR-49] la orden cambia de proveedor mientras se registra una factura del proveedor anterior sobre ella: la factura espera y se rechaza")]
    public async Task CambioDeProveedorEnVuelo_FacturaDelAnterior()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);

        var r = await EnCarreraAsync(EdicionDeOrden, s => EditarOrdenAsync(s, orden, destinoId), s => RegistrarFacturaAsync(s, origenId, orden.Id));

        Assert.Equal(("OK", OrdenDeOtroProveedor, true), r);
        Assert.Equal((destinoId, 0), await FotoOrdenAsync(orden.Id));
    }

    [SqlServerConcFact(DisplayName = "[CAR-50] se registra una factura sobre la orden mientras esa orden cambia de proveedor: el cambio espera, ve la factura y se rechaza")]
    public async Task FacturaEnVuelo_CambioDeProveedor()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);

        var r = await EnCarreraAsync(AltaDeComprobante, s => RegistrarFacturaAsync(s, origenId, orden.Id), s => EditarOrdenAsync(s, orden, destinoId));

        Assert.Equal(("OK", OrdenConComprobantes, true), r);
        Assert.Equal((origenId, 1), await FotoOrdenAsync(orden.Id));
    }

    [SqlServerConcFact(DisplayName = "[CAR-51] se elimina la orden de compra mientras se carga un cheque que la paga: el cheque espera y se rechaza, no queda vigente sobre una orden eliminada")]
    public async Task EliminacionDeOrdenEnVuelo_ChequeQueLaPaga()
    {
        var (proveedorId, productoId) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(proveedorId, productoId);

        var r = await EnCarreraAsync("SET [IsDeleted]",
            async s => await s.GetRequiredService<IOrdenCompraService>().DeleteAsync(orden.Id) ? "OK" : "no encontrada",
            async s => (await s.GetRequiredService<IChequeService>().CreateAsync(NuevoCheque(proveedorId, orden.Id))).Id > 0 ? "OK" : "sin cheque");

        Assert.Equal(("OK", "La orden de compra especificada no existe", true), r);
        Assert.Equal((false, 0, 0), await FotoAsync(proveedorId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-52] se carga un cheque que paga la orden mientras esa orden cambia de proveedor: el cambio espera, ve el cheque y se rechaza")]
    public async Task ChequeEnVuelo_CambioDeProveedor()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);

        var r = await EnCarreraAsync(AltaDeCheque,
            async s => (await s.GetRequiredService<IChequeService>().CreateAsync(NuevoCheque(origenId, orden.Id))).Id > 0 ? "OK" : "sin cheque",
            s => EditarOrdenAsync(s, orden, destinoId));

        Assert.Equal(("OK", OrdenConCheques, true), r);
        Assert.Equal((false, 1, 1), await FotoAsync(origenId));
        Assert.Equal((false, 0, 0), await FotoAsync(destinoId));
    }

    private static async Task<string> RegistrarFacturaAsync(IServiceProvider s, int proveedorId, int ordenId)
    {
        var r = await s.GetRequiredService<ICuentaPorPagarService>().RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = proveedorId, OrdenCompraId = ordenId, Tipo = TipoComprobanteProveedor.Factura,
            NumeroComprobante = "F-CAR-" + Guid.NewGuid().ToString("N")[..10], FechaEmision = DateTime.UtcNow.Date,
            ImporteNeto = 10m, ImporteIva = 0m, ImporteTotal = 10m
        }, ConcCurrentUser.Usuario);
        return r.Ok ? "OK" : r.Error ?? "rechazada";
    }

    /// <summary>Proveedor confirmado de la orden y cuántos comprobantes sin anular la referencian.</summary>
    private async Task<(int ProveedorId, int Comprobantes)> FotoOrdenAsync(int ordenId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.OrdenesCompra.Where(o => o.Id == ordenId).Select(o => o.ProveedorId).SingleAsync(),
            await ctx.ComprobantesProveedor.CountAsync(c => c.OrdenCompraId == ordenId && !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado));
    }
}
