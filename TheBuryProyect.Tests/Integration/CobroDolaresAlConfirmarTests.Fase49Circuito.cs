using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (circuito vendedor / cajero, con los permisos del seed y sin ampliarlos): el vendedor no abre caja; prepara la venta en la caja de
/// su padrón que abrió el cajero. Confirmar y cobrar siguen exigiendo el turno PROPIO de quien lo hace, y la venta queda en esa caja.
/// </summary>
public sealed partial class CobroDolaresAlConfirmarTests
{
    private const string Vendedor = "vendedor";
    private const string VendedorId = "u-vendedor";

    private async Task SembrarUsuariosAsync()
    {
        foreach (var (id, nombre) in new[] { ("u-cajero", Cajero), (VendedorId, Vendedor) })
        {
            if (!await _context.Users.AnyAsync(u => u.Id == id))
                _context.Users.Add(new ApplicationUser { Id = id, UserName = nombre, NormalizedUserName = nombre.ToUpperInvariant() });
        }
        await _context.SaveChangesAsync();
    }

    private void ComoUsuario(string nombre, string id)
    {
        _usuario.Nombre = nombre;
        _usuario.Id = id;
        _usuario.Supervisor = false;
    }

    /// <summary>Alta por CreateAsync, como el usuario actual, de una venta en efectivo de un producto nuevo.</summary>
    private async Task<Venta> PrepararComoUsuarioActualAsync(decimal precio = 145_500m)
    {
        var (nombre, id, supervisor) = (_usuario.Nombre, _usuario.Id, _usuario.Supervisor);
        var base_ = await PresupuestoAsync(precio);
        var productoId = await _context.VentaDetalles.AsNoTracking().Where(d => d.VentaId == base_.Id).Select(d => d.ProductoId).SingleAsync();
        (_usuario.Nombre, _usuario.Id, _usuario.Supervisor) = (nombre, id, supervisor);
        var creada = await Ventas().CreateAsync(new VentaViewModel
        {
            ClienteId = base_.ClienteId!.Value, FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.Efectivo,
            MonedaComercial = CodigoMoneda.ARS, Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = precio }]
        });
        _context.ChangeTracker.Clear();
        return await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == creada.Id);
    }

    [Fact]
    public async Task Circuito_VendedorDelPadron_SinTurnoPropio_PreparaLaVentaEnLaCajaQueAbrioElCajero()
    {
        await SembrarUsuariosAsync();
        var apertura = await AbrirAsync(pesos: 10_000m);   // la abre el cajero
        _context.CajaVendedores.Add(new CajaVendedor { CajaId = apertura.CajaId, VendedorUserId = VendedorId });
        await _context.SaveChangesAsync();
        ComoUsuario(Vendedor, VendedorId);

        var venta = await PrepararComoUsuarioActualAsync();

        Assert.Equal((int?)apertura.Id, venta.AperturaCajaId);
        Assert.Equal(VendedorId, venta.VendedorUserId);
        Assert.NotEqual(EstadoVenta.Confirmada, venta.Estado);
    }

    [Fact]
    public async Task Circuito_VendedorFueraDelPadron_NoPuedePreparar()
    {
        await SembrarUsuariosAsync();
        await AbrirAsync(pesos: 10_000m);
        ComoUsuario(Vendedor, VendedorId);
        var antes = await _context.Ventas.CountAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => PrepararComoUsuarioActualAsync());

        // Solo el presupuesto auxiliar que arma la prueba.
        Assert.Equal(antes + 1, await _context.Ventas.CountAsync());
    }

    [Fact]
    public async Task Circuito_VendedorSinTurnoPropio_NoConfirmaNiCobra_ElCajeroConfirmaEnSuCaja()
    {
        await SembrarUsuariosAsync();
        var apertura = await AbrirAsync(pesos: 10_000m);
        _context.CajaVendedores.Add(new CajaVendedor { CajaId = apertura.CajaId, VendedorUserId = VendedorId });
        await _context.SaveChangesAsync();
        ComoUsuario(Vendedor, VendedorId);
        var venta = await PrepararComoUsuarioActualAsync();
        // El vendedor también deja la venta lista para confirmar (preparar no cobra ni exige turno propio).
        Assert.True(await Ventas().PrepararVentaDesdeCotizacionAsync(venta.Id));

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), Guid.NewGuid()));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, fondo: 10_000m);

        ComoUsuario(Cajero, "u-cajero");
        var r = await Ventas().ConfirmarYFacturarAsync(venta.Id, cobroDolares: null, Factura(venta.Id), Guid.NewGuid());

        Assert.True(r.Facturada);
        _context.ChangeTracker.Clear();
        var confirmada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal((int?)apertura.Id, confirmada.AperturaCajaId);
        Assert.Equal(VendedorId, confirmada.VendedorUserId);
        Assert.Equal(10_000m + venta.Total, await _caja.CalcularSaldoActualAsync(apertura.Id));
    }
}
