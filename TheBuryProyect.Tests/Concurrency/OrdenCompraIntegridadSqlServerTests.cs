using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Tanda técnica de Proveedores, con servicios reales contra SQL Server (SQLite, un único escritor, no sirve para esto):
//  - B-5 (P-43): dos altas sin número a la vez calculan el número dentro del lock de la numeración; la segunda espera a que la primera
//    confirme y toma el siguiente (OC-NUM-01).
//  - B-2 (P-41): una factura del proveedor que se registra sobre un borrador mientras se lo elimina; la eliminación lee las facturas con
//    el candado del proveedor tomado, así que espera, la ve y se rechaza (OC-DEL-01).
//
// Sin esperas fijas: la compuerta detiene a la primera operación en un comando concreto y se la libera recién cuando la segunda terminó o
// SQL Server la informa bloqueada por la sesión de la primera. Un interbloqueo o cualquier otro error técnico no cuenta como rechazo.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*».
// ---------------------------------------------------------------------------------------------

public sealed class OrdenCompraIntegridadSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_ocint";
}

public class OrdenCompraIntegridadSqlServerTests(OrdenCompraIntegridadSqlHostFixture fx, ITestOutputHelper output)
    : IClassFixture<OrdenCompraIntegridadSqlHostFixture>
{
    [SqlServerConcFact(DisplayName = "[OC-NUM-01] dos altas de orden de compra sin número a la vez, de proveedores distintos: la segunda espera el lock de la numeración y toma el número siguiente")]
    public async Task DosAltasSinNumero_LaSegundaEsperaYTomaElSiguiente()
    {
        var (a, productoA) = await SembrarAsync();
        var (b, productoB) = await SembrarAsync();

        // La primera ya calculó su número y se detiene antes de insertarlo, con el lock de la numeración tomado.
        var r = await EnCarreraAsync("INSERT INTO [OrdenesCompra]", s => CrearSinNumeroAsync(s, a, productoA), s => CrearSinNumeroAsync(s, b, productoB));

        Assert.True(r.SegundaEspero, $"La segunda alta no esperó a la primera: {r.Primera} / {r.Segunda}");
        Assert.Matches(@"^OC-\d{4}-\d{4,}$", r.Primera);
        var raiz = r.Primera[..(r.Primera.LastIndexOf('-') + 1)];
        Assert.Equal(OrdenCompraNumeracion.Siguiente(raiz, [r.Primera]), r.Segunda);
        Assert.Equal(2, await ContarAsync(r.Primera, r.Segunda));
    }

    [SqlServerConcFact(DisplayName = "[OC-DEL-01] se registra una factura sobre un borrador mientras se lo elimina: la eliminación espera, ve la factura y se rechaza")]
    public async Task FacturaEnVuelo_EliminacionDelBorrador()
    {
        var (proveedorId, productoId) = await SembrarAsync();
        var (ordenId, numero) = await BorradorGuardadoAsync(proveedorId, productoId);

        var r = await EnCarreraAsync("INSERT INTO [ComprobantesProveedor]",
            s => RegistrarFacturaAsync(s, proveedorId, ordenId),
            async s => await s.GetRequiredService<IOrdenCompraService>().DeleteAsync(ordenId) ? "OK" : "no encontrada");

        Assert.Equal(("OK",
            $"No se puede eliminar la orden {numero}: tiene facturas o notas del proveedor sin anular. Anulalas primero o, si no corresponde anularlas, cancelá la orden.",
            true), r);
        Assert.Equal((false, 1), await FotoAsync(ordenId));
    }

    // ------------------------------------------------------------------ operaciones

    private static async Task<string> CrearSinNumeroAsync(IServiceProvider s, int proveedorId, int productoId) =>
        (await s.GetRequiredService<IOrdenCompraService>().CreateAsync(new OrdenCompra
        {
            Numero = "", ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow,
            Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m }]
        })).Numero;

    private static async Task<string> RegistrarFacturaAsync(IServiceProvider s, int proveedorId, int ordenId)
    {
        var r = await s.GetRequiredService<ICuentaPorPagarService>().RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = proveedorId, OrdenCompraId = ordenId, Tipo = TipoComprobanteProveedor.Factura,
            NumeroComprobante = "F-OCI-" + Guid.NewGuid().ToString("N")[..10], FechaEmision = DateTime.UtcNow.Date,
            ImporteNeto = 10m, ImporteIva = 0m, ImporteTotal = 10m
        }, ConcCurrentUser.Usuario);
        return r.Ok ? "OK" : r.Error ?? "rechazada";
    }

    // ------------------------------------------------------------------ datos

    private async Task<(int ProveedorId, int ProductoId)> SembrarAsync()
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var proveedor = new Proveedor { Cuit = sufijo + "0", RazonSocial = "Prov-" + sufijo, Activo = true };
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, PrecioCompra = 10m, PrecioVenta = 1000m, PorcentajeIVA = 21m, StockActual = 0m, Activo = true,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        ctx.AddRange(proveedor, producto);
        await ctx.SaveChangesAsync();
        return (proveedor.Id, producto.Id);
    }

    private async Task<(int Id, string Numero)> BorradorGuardadoAsync(int proveedorId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        var orden = await scope.ServiceProvider.GetRequiredService<IOrdenCompraService>().CreateAsync(new OrdenCompra
        {
            Numero = "OC-OCI-" + Guid.NewGuid().ToString("N")[..10], ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow, Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m }]
        });
        return (orden.Id, orden.Numero);
    }

    private async Task<int> ContarAsync(params string[] numeros)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.OrdenesCompra.CountAsync(o => numeros.Contains(o.Numero) && !o.IsDeleted);
    }

    /// <summary>Si la orden quedó eliminada y cuántos comprobantes sin anular la referencian, ya confirmado.</summary>
    private async Task<(bool Eliminada, int Comprobantes)> FotoAsync(int ordenId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.OrdenesCompra.IgnoreQueryFilters().Where(o => o.Id == ordenId).Select(o => o.IsDeleted).SingleAsync(),
            await ctx.ComprobantesProveedor.CountAsync(c => c.OrdenCompraId == ordenId && !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado));
    }

    // ------------------------------------------------------------------ orquestación (la misma de BajaProveedorYOrdenMlSqlServerTests)

    /// <summary>Detiene la primera en la compuerta, lanza la segunda y libera la primera cuando la segunda terminó o quedó bloqueada por ella.</summary>
    private async Task<(string Primera, string Segunda, bool SegundaEspero)> EnCarreraAsync(
        string compuerta, Func<IServiceProvider, Task<string>> primera, Func<IServiceProvider, Task<string>> segunda)
    {
        var plan = new GatePlan("primera", sql => sql.Contains(compuerta, StringComparison.Ordinal));
        var t1 = EjecutarAsync(primera, plan);
        Task<string> t2;
        bool espero;
        try
        {
            if (await Task.WhenAny(plan.Reached.Task, t1).WaitAsync(TimeSpan.FromSeconds(60)) != plan.Reached.Task)
                Assert.Fail($"«{plan.Nombre}» no llegó a la compuerta ({await t1}). Comandos:\n" + string.Join("\n", plan.Trace));
            t2 = EjecutarAsync(segunda);
            espero = await EsperarFinOBloqueoAsync(t2, plan.Spid);
        }
        finally { plan.Release.TrySetResult(); }

        var r = (await t1, await t2, espero);
        output.WriteLine($"Con la primera detenida, la segunda {(espero ? "quedó bloqueada por ella" : "terminó")}.\nprimera: {r.Item1}\nsegunda: {r.Item2}");
        return r;
    }

    /// <summary>true cuando SQL Server informa una sesión bloqueada por <paramref name="spid"/>; false si la operación terminó antes.</summary>
    private async Task<bool> EsperarFinOBloqueoAsync(Task operacion, int spid)
    {
        await using var c = new SqlConnection(fx.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new SqlCommand("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND blocking_session_id = @spid", c);
        cmd.Parameters.AddWithValue("@spid", spid);
        for (var limite = DateTime.UtcNow.AddSeconds(60); DateTime.UtcNow < limite; await Task.Delay(25))
        {
            if (operacion.IsCompleted) return false;
            if ((int)(await cmd.ExecuteScalarAsync())! >= 1) return true;
        }
        throw new TimeoutException("La operación no terminó ni quedó bloqueada.");
    }

    private Task<string> EjecutarAsync(Func<IServiceProvider, Task<string>> operacion, GatePlan? plan = null) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = plan;
        using var scope = fx.Services.CreateScope();
        try { return await operacion(scope.ServiceProvider); }
        // Un rechazo de dominio es una InvalidOperationException sin causa; EF también la usa para envolver un interbloqueo.
        catch (InvalidOperationException ex) when (ex.GetType() == typeof(InvalidOperationException) && ex.InnerException is null) { return ex.Message; }
        catch (Exception ex) { return $"ERROR TÉCNICO {ex.GetType().Name}: {ex.GetBaseException().Message}"; }
    });
}
