using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// Venta real (VentaService de la aplicación) contra una revaluación, sobre SQL Server efímero.

public sealed class DolarizacionVentaSqlHostFixture : DolarizacionSqlHostFixture
{
    protected override string SufijoCatalogo => "_dolarizacion_venta";
}

public class DolarizacionVentaSqlServerTests : DolarizacionOperacionesBase, IClassFixture<DolarizacionVentaSqlHostFixture>
{
    public DolarizacionVentaSqlServerTests(DolarizacionVentaSqlHostFixture fx) : base(fx) { }

    /// <summary>
    /// En los dos órdenes, cada venta queda entera en una sola cotización: precio, equivalente en dólares y cotización
    /// aplicada corresponden entre sí, y ninguna de las dos operaciones falla.
    /// </summary>
    [SqlServerConcFact]
    public async Task VentaYRevaluacion_NoSeIntercalan_YCadaVentaUsaUnaSolaCotizacion()
    {
        var productoId = await SembrarProductoAsync();
        var clienteId = await SembrarClienteYCajaAsync();
        await ActivarSiHaceFaltaAsync();   // compra 1.000: el producto queda en US$ 0,2

        // 1) La venta va primero: ya leyó precios y está por guardarse.
        await NuevaCotizacionAsync(1_100m);
        var antesDeGuardar = new GatePlan("antes-de-guardar-la-venta",
            sql => sql.Contains("INSERT INTO [Ventas]", StringComparison.Ordinal));
        var primeraVenta = VenderAsync(clienteId, productoId, 200m, antesDeGuardar);
        await AlcanzarAsync(antesDeGuardar, primeraVenta);
        var revaluacion = RevaluarAsync(null);
        Assert.False(await Task.WhenAny(revaluacion, Task.Delay(Intercalado)) == revaluacion,
            "La revaluación se intercaló con una venta en curso");
        antesDeGuardar.Release.TrySetResult();
        var (primeraId, errorPrimera) = await primeraVenta;
        Assert.Null(errorPrimera);
        var resultado = await revaluacion;
        Assert.True(resultado.Exitoso, resultado.Mensaje);

        // 2) La revaluación va primero: está por confirmar y llega otra venta.
        await NuevaCotizacionAsync(1_200m);
        var antesDeConfirmar = new GatePlan("antes-de-registrar-la-conversion",
            sql => sql.Contains("INSERT INTO [ConversionesMonetarias]", StringComparison.Ordinal));
        var segundaRevaluacion = RevaluarAsync(antesDeConfirmar);
        await AlcanzarAsync(antesDeConfirmar, segundaRevaluacion);
        var segundaVenta = VenderAsync(clienteId, productoId, 200m, null);
        Assert.False(await Task.WhenAny(segundaVenta, Task.Delay(Intercalado)) == segundaVenta,
            "La venta no esperó a la revaluación");
        antesDeConfirmar.Release.TrySetResult();
        var ultima = await segundaRevaluacion;
        Assert.True(ultima.Exitoso, ultima.Mensaje);
        // Se preparó mostrando $ 200: al esperar la revaluación no se crea en silencio con $ 240.
        var (_, errorSegunda) = await segundaVenta;
        var rechazo = Assert.IsType<CambioDeImportesSinConfirmarException>(errorSegunda);
        var cambio = Assert.Single(rechazo.Comparacion.Cambios);
        Assert.Equal((200m, 240m), (cambio.Anterior, cambio.Nuevo));
        var (segundaId, errorConfirmada) = await VenderAsync(clienteId, productoId, 200m, null, rechazo.Comparacion.Huella);
        Assert.Null(errorConfirmada);

        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // El intento rechazado no consume numeración: las dos ventas creadas quedan correlativas (MARS como en producción).
        var numeros = await contexto.Ventas.AsNoTracking().Where(v => v.Id == primeraId || v.Id == segundaId)
            .OrderBy(v => v.Id).Select(v => v.Numero).ToListAsync();
        var correlativos = numeros.Select(n => int.Parse(n[(n.LastIndexOf('-') + 1)..])).ToList();
        Assert.Equal(correlativos[0] + 1, correlativos[1]);

        async Task<(decimal, decimal?, decimal?)> LineaAsync(int ventaId)
        {
            var venta = await contexto.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync(v => v.Id == ventaId);
            var linea = Assert.Single(venta.Detalles);
            return (linea.PrecioUnitario, linea.PrecioUnitarioUsd, venta.CotizacionAplicada);
        }

        // La primera quedó con los pesos de la cotización 1.000 (la 1.100 aún no estaba aplicada).
        Assert.Equal((200m, (decimal?)0.2m, (decimal?)1_000m), await LineaAsync(primeraId));
        // La segunda esperó y tomó los pesos y la cotización ya aplicados.
        Assert.Equal((240m, (decimal?)0.2m, (decimal?)1_200m), await LineaAsync(segundaId));
    }

    private Task<(int VentaId, Exception? Error)> VenderAsync(
        int clienteId, int productoId, decimal precioMostrado, GatePlan? compuerta, string? confirmacion = null) =>
        Task.Run(async () =>
        {
            ConcGateInterceptor.Plan.Value = compuerta;
            try
            {
                using var scope = _fx.Services.CreateScope();
                var venta = await scope.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
                {
                    ClienteId = clienteId, FechaVenta = DateTime.UtcNow, TipoPago = TipoPago.Efectivo,
                    Estado = EstadoVenta.Presupuesto, ConfirmacionImportes = confirmacion,
                    Detalles = [new VentaDetalleViewModel { ProductoId = productoId, Cantidad = 1, PrecioUnitario = precioMostrado }]
                });
                return (venta.Id, (Exception?)null);
            }
            catch (Exception ex)
            {
                return (0, ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    private async Task<int> SembrarClienteYCajaAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            Nombre = "Venta", Apellido = "Concurrente", TipoDocumento = "DNI", NumeroDocumento = sufijo,
            Telefono = "1", Domicilio = "x"
        };
        contexto.Clientes.Add(cliente);
        // La venta guarda como vendedor al usuario del arnés.
        var usuario = new ConcCurrentUser();
        if (!await contexto.Users.AnyAsync(u => u.Id == usuario.GetUserId()))
            contexto.Users.Add(new ApplicationUser { Id = usuario.GetUserId(), UserName = ConcCurrentUser.Usuario });
        var caja = new Caja { Codigo = "DV" + sufijo[..4], Nombre = "Caja " + sufijo, Estado = EstadoCaja.Abierta };
        contexto.Cajas.Add(caja);
        await contexto.SaveChangesAsync();
        contexto.AperturasCaja.Add(new AperturaCaja
        {
            CajaId = caja.Id, UsuarioApertura = ConcCurrentUser.Usuario, MontoInicial = 0m,
            FechaApertura = _fx.Reloj.GetUtcNow().UtcDateTime
        });
        await contexto.SaveChangesAsync();
        return cliente.Id;
    }
}
