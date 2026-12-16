using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Baja de proveedor contra el alta o la edición simultánea de una orden de compra o un cheque (este archivo) y la misma orden de Mercado
// Libre procesada dos veces a la vez (BajaProveedorYOrdenMlSqlServerTests.OrdenMl.cs), con servicios reales contra SQL Server.
//
// Sin esperas fijas: la compuerta detiene a la primera operación en un comando concreto y se la libera recién cuando la segunda terminó o
// SQL Server la informa bloqueada por la sesión de la primera. Un interbloqueo o cualquier otro error técnico no cuenta como rechazo.
// Gate: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo «qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class BajaProveedorYOrdenMlSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_prov";

    protected override void ConfigurarServicios(IServiceCollection services) =>
        services.ConfigureDbContext<AppDbContext>(o => o.AddInterceptors(new CompuertaAntesDeConfirmar()));

    /// <summary>La misma compuerta, en el commit: la operación ya escribió y todavía no confirmó.</summary>
    private sealed class CompuertaAntesDeConfirmar : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            var plan = ConcGateInterceptor.Plan.Value;
            if (plan is null || plan.Fired || !plan.Trigger(BajaProveedorYOrdenMlSqlServerTests.Commit))
                return result;
            plan.Fired = true;
            await plan.AnotarSesionAsync(transaction.Connection, transaction);
            plan.Reached.TrySetResult();
            if (plan.FallarAlDisparar)
                throw new InvalidOperationException("Falla inyectada por el harness en la compuerta " + plan.Nombre);
            await plan.Release.Task.WaitAsync(TimeSpan.FromSeconds(90), cancellationToken);
            return result;
        }
    }
}

public partial class BajaProveedorYOrdenMlSqlServerTests(BajaProveedorYOrdenMlSqlHostFixture fx, ITestOutputHelper output) : IClassFixture<BajaProveedorYOrdenMlSqlHostFixture>
{
    internal const string Commit = "COMMIT";
    private const string AltaDeOrden = "INSERT INTO [OrdenesCompra]";
    private const string AltaDeCheque = "INSERT INTO [Cheques]";
    private const string EdicionDeOrden = "UPDATE [OrdenesCompra]";
    private const string EdicionDeCheque = "UPDATE [Cheques]";
    private const string EscrituraDeProveedor = "UPDATE [Proveedores]";

    private const string ProveedorInexistente = "El proveedor especificado no existe";
    private const string TieneOrdenes = "No se puede eliminar el proveedor porque tiene órdenes de compra asociadas";
    private const string TieneCheques = "No se puede eliminar el proveedor porque tiene cheques vigentes asociados";

    // ------------------------------------------------------------------ guardado primero: la baja espera y lo ve

    [SqlServerConcFact(DisplayName = "[CAR-04] orden de compra en vuelo contra la baja del proveedor: no queda una orden de un proveedor dado de baja")]
    public async Task OrdenEnVuelo_BajaDeProveedor()
    {
        var (proveedorId, productoId) = await SembrarAsync();

        var r = await EnCarreraAsync(AltaDeOrden, s => CrearOrdenAsync(s, proveedorId, productoId), s => BajaAsync(s, proveedorId));

        Assert.Equal(("OK", TieneOrdenes, true), r);
        Assert.Equal((false, 1, 0), await FotoAsync(proveedorId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-05] cheque en vuelo contra la baja del proveedor: no queda un cheque vigente de un proveedor dado de baja")]
    public async Task ChequeEnVuelo_BajaDeProveedor()
    {
        var (proveedorId, _) = await SembrarAsync();

        var r = await EnCarreraAsync(AltaDeCheque, s => CrearChequeAsync(s, proveedorId), s => BajaAsync(s, proveedorId));

        Assert.Equal(("OK", TieneCheques, true), r);
        Assert.Equal((false, 0, 1), await FotoAsync(proveedorId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-06] edición que pasa la orden a otro proveedor contra la baja de ese proveedor: no queda una orden de un proveedor dado de baja")]
    public async Task EdicionEnVuelo_BajaDelProveedorNuevo()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);

        var r = await EnCarreraAsync(EdicionDeOrden, s => EditarOrdenAsync(s, orden, destinoId), s => BajaAsync(s, destinoId));

        Assert.Equal(("OK", TieneOrdenes, true), r);
        Assert.Equal((false, 1, 0), await FotoAsync(destinoId));
    }

    // ------------------------------------------------------------------ baja primero: el guardado espera y se rechaza con el error de dominio

    [SqlServerConcFact(DisplayName = "[CAR-08] baja del proveedor en vuelo contra el alta de una orden: la orden espera y se rechaza porque el proveedor ya no existe")]
    public async Task BajaEnVuelo_AltaDeOrden()
    {
        var (proveedorId, productoId) = await SembrarAsync();

        var r = await EnCarreraAsync(EscrituraDeProveedor, s => BajaAsync(s, proveedorId), s => CrearOrdenAsync(s, proveedorId, productoId));

        Assert.Equal(("OK", ProveedorInexistente, true), r);
        Assert.Equal((true, 0, 0), await FotoAsync(proveedorId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-09] baja del proveedor en vuelo contra el alta de un cheque: el cheque espera y se rechaza porque el proveedor ya no existe")]
    public async Task BajaEnVuelo_AltaDeCheque()
    {
        var (proveedorId, _) = await SembrarAsync();

        var r = await EnCarreraAsync(EscrituraDeProveedor, s => BajaAsync(s, proveedorId), s => CrearChequeAsync(s, proveedorId));

        Assert.Equal(("OK", ProveedorInexistente, true), r);
        Assert.Equal((true, 0, 0), await FotoAsync(proveedorId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-10] baja en vuelo del proveedor nuevo contra la edición que le pasa la orden: se rechaza y la orden sigue con su proveedor")]
    public async Task BajaEnVuelo_EdicionDeOrdenHaciaEseProveedor()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);

        var r = await EnCarreraAsync(EscrituraDeProveedor, s => BajaAsync(s, destinoId), s => EditarOrdenAsync(s, orden, destinoId));

        Assert.Equal(("OK", ProveedorInexistente, true), r);
        Assert.Equal((true, 0, 0), await FotoAsync(destinoId));
        Assert.Equal((false, 1, 0), await FotoAsync(origenId));
    }

    // ------------------------------------------------------------------ edición de cheque que cambia de proveedor

    [SqlServerConcFact(DisplayName = "[CAR-11] edición que pasa el cheque a otro proveedor contra la baja de ese proveedor: no queda un cheque vigente de un proveedor dado de baja")]
    public async Task EdicionDeChequeEnVuelo_BajaDelProveedorNuevo()
    {
        var (origenId, _) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var cheque = await ChequeGuardadoAsync(origenId);

        var r = await EnCarreraAsync(EdicionDeCheque, s => EditarChequeAsync(s, cheque, destinoId), s => BajaAsync(s, destinoId));

        Assert.Equal(("OK", TieneCheques, true), r);
        Assert.Equal((false, 0, 1), await FotoAsync(destinoId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-12] baja en vuelo del proveedor nuevo contra la edición que le pasa el cheque: se rechaza y el cheque sigue con su proveedor")]
    public async Task BajaEnVuelo_EdicionDeChequeHaciaEseProveedor()
    {
        var (origenId, _) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var cheque = await ChequeGuardadoAsync(origenId);

        var r = await EnCarreraAsync(EscrituraDeProveedor, s => BajaAsync(s, destinoId), s => EditarChequeAsync(s, cheque, destinoId));

        Assert.Equal(("OK", ProveedorInexistente, true), r);
        Assert.Equal((true, 0, 0), await FotoAsync(destinoId));
        Assert.Equal((false, 0, 1), await FotoAsync(origenId));
    }

    // ------------------------------------------------------------------ bajas simultáneas de los dos proveedores y ediciones cruzadas

    // P11-A: el cambio de proveedor de una orden toma el candado de los dos proveedores, así que la baja del origen también espera.
    [SqlServerConcFact(DisplayName = "[CAR-13] orden que pasa de un proveedor a otro, ya escrita y sin confirmar, contra la baja simultánea de los dos: ninguna orden queda en uno dado de baja")]
    public Task EdicionDeOrden_BajaDeLosDosProveedores() =>
        EdicionContraLasDosBajasAsync(TieneOrdenes, async (origenId, productoId) =>
        {
            var orden = await OrdenGuardadaAsync(origenId, productoId);
            return (s, destinoId) => EditarOrdenAsync(s, orden, destinoId);
        }, bloqueaElOrigen: true);

    [SqlServerConcFact(DisplayName = "[CAR-14] cheque que pasa de un proveedor a otro, ya escrito y sin confirmar, contra la baja simultánea de los dos: ningún cheque queda en uno dado de baja")]
    public Task EdicionDeCheque_BajaDeLosDosProveedores() =>
        EdicionContraLasDosBajasAsync(TieneCheques, async (origenId, _) =>
        {
            var cheque = await ChequeGuardadoAsync(origenId);
            return (s, destinoId) => EditarChequeAsync(s, cheque, destinoId);
        });

    [SqlServerConcFact(DisplayName = "[CAR-15] dos órdenes que intercambian proveedor a la vez, con la baja simultánea de los dos: sin interbloqueo y las dos bajas se rechazan")]
    public async Task EdicionesCruzadasDeOrdenes_ConBajas()
    {
        var (a, productoId) = await SembrarAsync();
        var (b, _) = await SembrarAsync();
        var (deA, deB) = (await OrdenGuardadaAsync(a, productoId), await OrdenGuardadaAsync(b, productoId));

        await EdicionesCruzadasAsync(EdicionDeOrden, s => EditarOrdenAsync(s, deA, b), s => EditarOrdenAsync(s, deB, a), a, b, TieneOrdenes);

        Assert.Equal(((false, 1, 0), (false, 1, 0)), (await FotoAsync(a), await FotoAsync(b)));
    }

    [SqlServerConcFact(DisplayName = "[CAR-16] dos cheques que intercambian proveedor a la vez, con la baja simultánea de los dos: sin interbloqueo y las dos bajas se rechazan")]
    public async Task EdicionesCruzadasDeCheques_ConBajas()
    {
        var (a, _) = await SembrarAsync();
        var (b, _) = await SembrarAsync();
        var (deA, deB) = (await ChequeGuardadoAsync(a), await ChequeGuardadoAsync(b));

        await EdicionesCruzadasAsync(EdicionDeCheque, s => EditarChequeAsync(s, deA, b), s => EditarChequeAsync(s, deB, a), a, b, TieneCheques);

        Assert.Equal(((false, 0, 1), (false, 0, 1)), (await FotoAsync(a), await FotoAsync(b)));
    }

    // ------------------------------------------------------------------ lo que se valida después del candado se lee después del candado

    // P11-A: una orden con un cheque sin anular ya no cambia de proveedor, así que el cheque se vincula a la orden recién en esta edición.
    [SqlServerConcFact(DisplayName = "[CAR-17] cheque que pasa a la orden y al proveedor nuevo mientras se confirma el cambio de proveedor de esa orden: se valida contra la orden ya confirmada, no contra la leída antes")]
    public async Task EdicionDeCheque_ValidaLaOrdenConfirmadaMientrasEsperaba()
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var orden = await OrdenGuardadaAsync(origenId, productoId);
        var cheque = await ChequeGuardadoAsync(origenId);

        var r = await EnCarreraAsync(EdicionDeOrden, s => EditarOrdenAsync(s, orden, destinoId), s => EditarChequeAsync(s, cheque, destinoId, orden.Id));

        Assert.Equal(("OK", "OK", true), r);
        Assert.Equal((false, 1, 1), await FotoAsync(destinoId));
    }

    [SqlServerConcFact(DisplayName = "[CAR-18] alta de una orden mientras se edita el proveedor con sus productos asociados: sin interbloqueo, se guardan las dos")]
    public Task AltaDeOrden_EdicionDelProveedor() =>
        GuardadoContraEdicionDelProveedorAsync(async (proveedorId, productoId) =>
        {
            await Task.CompletedTask;
            return s => CrearOrdenAsync(s, proveedorId, productoId);
        });

    [SqlServerConcFact(DisplayName = "[CAR-19] edición de una orden mientras se edita el proveedor con sus productos asociados: sin interbloqueo, se guardan las dos")]
    public Task EdicionDeOrden_EdicionDelProveedor() =>
        GuardadoContraEdicionDelProveedorAsync(async (proveedorId, productoId) =>
        {
            var orden = await OrdenGuardadaAsync(proveedorId, productoId);
            return s => EditarOrdenAsync(s, orden, proveedorId);
        });

    // ------------------------------------------------------------------ escenarios compartidos

    private async Task EdicionContraLasDosBajasAsync(
        string rechazo, Func<int, int, Task<Func<IServiceProvider, int, Task<string>>>> preparar, bool bloqueaElOrigen = false)
    {
        var (origenId, productoId) = await SembrarAsync();
        var (destinoId, _) = await SembrarAsync();
        var editar = await preparar(origenId, productoId);

        var plan = new GatePlan("edición", sql => sql == Commit);
        var edicion = EjecutarAsync(s => editar(s, destinoId), plan);
        string bajaOrigen, bajaDestino;
        try
        {
            await LlegarAsync(plan, edicion);
            var t1 = EjecutarAsync(s => BajaAsync(s, origenId));
            var origenEspero = await EsperarFinOBloqueoAsync(t1, plan.Spid);
            if (bloqueaElOrigen)
                Assert.True(origenEspero, "La baja del proveedor de origen no esperó a la edición.");
            var t2 = EjecutarAsync(s => BajaAsync(s, destinoId));
            Assert.True(await EsperarFinOBloqueoAsync(t2, plan.Spid, t1.IsCompleted ? 1 : 2), "La baja del proveedor nuevo no esperó a la edición.");
            plan.Release.TrySetResult();
            (bajaOrigen, bajaDestino) = (await t1, await t2);
        }
        finally { plan.Release.TrySetResult(); }

        output.WriteLine($"edición: {await edicion}\nbaja del origen: {bajaOrigen}\nbaja del destino: {bajaDestino}");
        Assert.Equal("OK", await edicion);
        Assert.Equal(rechazo, bajaDestino);
        // Sin el candado del origen, su baja puede ver el estado anterior (RCSI) o esperar la fila movida: las dos son correctas, un
        // error técnico no. Con el candado (orden, P11-A) espera a la edición confirmada y la orden ya no está: la baja procede.
        var origenSeDaDeBaja = bloqueaElOrigen || !fx.RcsiActivo;
        Assert.Equal(origenSeDaDeBaja ? "OK" : rechazo, bajaOrigen);
        var destino = await FotoAsync(destinoId);
        Assert.Equal((false, 1), (destino.Baja, destino.Ordenes + destino.Cheques));
        var origen = await FotoAsync(origenId);
        Assert.Equal((origenSeDaDeBaja, 0), (origen.Baja, origen.Ordenes + origen.Cheques));
    }

    /// <summary>
    /// Las dos ediciones se detienen antes de escribir con su candado tomado (o la segunda queda esperando a la primera, si la edición
    /// tomara los dos); con las dos en vuelo entran las bajas y recién entonces se libera todo.
    /// </summary>
    private async Task EdicionesCruzadasAsync(
        string compuerta, Func<IServiceProvider, Task<string>> aHaciaB, Func<IServiceProvider, Task<string>> bHaciaA, int a, int b, string rechazo)
    {
        var plan1 = new GatePlan("A→B", sql => sql.Contains(compuerta, StringComparison.Ordinal));
        var plan2 = new GatePlan("B→A", sql => sql.Contains(compuerta, StringComparison.Ordinal));
        var e1 = EjecutarAsync(aHaciaB, plan1);
        Task<string> e2, bajaA, bajaB;
        try
        {
            await LlegarAsync(plan1, e1);
            e2 = EjecutarAsync(bHaciaA, plan2);
            await EsperarFinOBloqueoAsync(Task.WhenAny(plan2.Reached.Task, e2), plan1.Spid);
            bajaB = EjecutarAsync(s => BajaAsync(s, b));
            bajaA = EjecutarAsync(s => BajaAsync(s, a));
            await EsperarBloqueadasAsync(2, bajaA, bajaB);
        }
        finally
        {
            plan1.Release.TrySetResult();
            plan2.Release.TrySetResult();
        }

        var r = (await e1, await e2, await bajaA, await bajaB);
        output.WriteLine($"A→B: {r.Item1}\nB→A: {r.Item2}\nbaja de A: {r.Item3}\nbaja de B: {r.Item4}");
        Assert.Equal(("OK", "OK", rechazo, rechazo), r);
    }

    /// <summary>Detiene el guardado en el primer comando posterior a tomar el candado del proveedor y deja entrar la edición de ese proveedor.</summary>
    private async Task GuardadoContraEdicionDelProveedorAsync(Func<int, int, Task<Func<IServiceProvider, Task<string>>>> preparar)
    {
        var (proveedorId, productoId) = await SembrarAsync();
        byte[] version;
        using (var scope = fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ctx.ProveedorProductos.Add(new ProveedorProducto { ProveedorId = proveedorId, ProductoId = productoId });
            await ctx.SaveChangesAsync();
            version = await ctx.Proveedores.Where(p => p.Id == proveedorId).Select(p => p.RowVersion).SingleAsync();
        }
        var guardar = await preparar(proveedorId, productoId);
        var candadoTomado = false;

        var r = await EnCarreraAsync(
            sql =>
            {
                var esCandado = sql.Contains("UPDLOCK", StringComparison.Ordinal) && sql.Contains("[Proveedores]", StringComparison.Ordinal);
                candadoTomado |= esCandado;
                return candadoTomado && !esCandado;
            },
            guardar,
            async s =>
            {
                var actual = await s.GetRequiredService<AppDbContext>().Proveedores.AsNoTracking().SingleAsync(p => p.Id == proveedorId);
                await s.GetRequiredService<IProveedorService>().UpdateAsync(new Proveedor
                {
                    Id = proveedorId, Cuit = actual.Cuit, RazonSocial = actual.RazonSocial + " (editado)", Activo = true, RowVersion = version,
                    ProveedorProductos = [new() { ProveedorId = proveedorId, ProductoId = productoId }]
                });
                return "OK";
            });

        Assert.Equal(("OK", "OK", true), r);
        Assert.Equal((false, 1, 0), await FotoAsync(proveedorId));
    }

    // ------------------------------------------------------------------ operaciones

    private sealed record Guardado(int Id, byte[] RowVersion, int ProductoId = 0);

    private static async Task<string> BajaAsync(IServiceProvider s, int proveedorId) =>
        await s.GetRequiredService<IProveedorService>().DeleteAsync(proveedorId) ? "OK" : "no encontrado";

    private static OrdenCompra NuevaOrden(int proveedorId, int productoId) => new()
    {
        Numero = "OC-CAR-" + Guid.NewGuid().ToString("N")[..10], ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow,
        Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m, Subtotal = 10m }]
    };

    private static Cheque NuevoCheque(int proveedorId, int? ordenId) => new()
    {
        Numero = "CHQ-CAR-" + Guid.NewGuid().ToString("N")[..10], Banco = "QA", Monto = 100m, FechaEmision = DateTime.UtcNow.Date,
        FechaVencimiento = DateTime.UtcNow.Date.AddDays(30), Estado = EstadoCheque.Emitido, ProveedorId = proveedorId, OrdenCompraId = ordenId
    };

    private static async Task<string> CrearOrdenAsync(IServiceProvider s, int proveedorId, int productoId) =>
        (await s.GetRequiredService<IOrdenCompraService>().CreateAsync(NuevaOrden(proveedorId, productoId))).Id > 0 ? "OK" : "sin orden";

    private static async Task<string> CrearChequeAsync(IServiceProvider s, int proveedorId) =>
        (await s.GetRequiredService<IChequeService>().CreateAsync(NuevoCheque(proveedorId, null))).Id > 0 ? "OK" : "sin cheque";

    private static async Task<string> EditarOrdenAsync(IServiceProvider s, Guardado orden, int proveedorId)
    {
        var editada = NuevaOrden(proveedorId, orden.ProductoId);
        (editada.Id, editada.RowVersion) = (orden.Id, orden.RowVersion);
        return (await s.GetRequiredService<IOrdenCompraService>().UpdateAsync(editada)).ProveedorId == proveedorId ? "OK" : "sin cambio";
    }

    private static async Task<string> EditarChequeAsync(IServiceProvider s, Guardado cheque, int proveedorId, int? ordenId = null)
    {
        var editado = NuevoCheque(proveedorId, ordenId);
        (editado.Id, editado.RowVersion) = (cheque.Id, cheque.RowVersion);
        return (await s.GetRequiredService<IChequeService>().UpdateAsync(editado)).ProveedorId == proveedorId ? "OK" : "sin cambio";
    }

    private async Task<Guardado> OrdenGuardadaAsync(int proveedorId, int productoId)
    {
        using var scope = fx.Services.CreateScope();
        var orden = await scope.ServiceProvider.GetRequiredService<IOrdenCompraService>().CreateAsync(NuevaOrden(proveedorId, productoId));
        return new(orden.Id, orden.RowVersion, productoId);
    }

    private async Task<Guardado> ChequeGuardadoAsync(int proveedorId, int? ordenId = null)
    {
        using var scope = fx.Services.CreateScope();
        var cheque = await scope.ServiceProvider.GetRequiredService<IChequeService>().CreateAsync(NuevoCheque(proveedorId, ordenId));
        return new(cheque.Id, cheque.RowVersion);
    }

    /// <summary>Estado confirmado: si el proveedor está de baja y cuántas órdenes y cheques sin borrar lo referencian.</summary>
    private async Task<(bool Baja, int Ordenes, int Cheques)> FotoAsync(int proveedorId)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.Proveedores.IgnoreQueryFilters().Where(p => p.Id == proveedorId).Select(p => p.IsDeleted).SingleAsync(),
            await ctx.OrdenesCompra.IgnoreQueryFilters().CountAsync(o => o.ProveedorId == proveedorId && !o.IsDeleted),
            await ctx.Cheques.IgnoreQueryFilters().CountAsync(c => c.ProveedorId == proveedorId && !c.IsDeleted));
    }

    private async Task<(int ProveedorId, int ProductoId)> SembrarAsync(decimal stock = 10m, bool conSerie = false)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var proveedor = new Proveedor { Cuit = sufijo + "0", RazonSocial = "Prov-" + sufijo, Activo = true };
        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, PrecioCompra = 10m, PrecioVenta = 1000m, PorcentajeIVA = 21m, StockActual = stock, Activo = true,
            RequiereNumeroSerie = conSerie,
            Categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true },
            Marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true }
        };
        ctx.AddRange(proveedor, producto);
        await ctx.SaveChangesAsync();
        return (proveedor.Id, producto.Id);
    }

    // ------------------------------------------------------------------ orquestación

    private Task<(string Primera, string Segunda, bool SegundaEspero)> EnCarreraAsync(
        string compuerta, Func<IServiceProvider, Task<string>> primera, Func<IServiceProvider, Task<string>> segunda) =>
        EnCarreraAsync(sql => sql.Contains(compuerta, StringComparison.Ordinal), primera, segunda);

    /// <summary>Detiene la primera en la compuerta, lanza la segunda y libera la primera cuando la segunda terminó o quedó bloqueada por ella.</summary>
    private async Task<(string Primera, string Segunda, bool SegundaEspero)> EnCarreraAsync(
        Func<string, bool> compuerta, Func<IServiceProvider, Task<string>> primera, Func<IServiceProvider, Task<string>> segunda)
    {
        var plan = new GatePlan("primera", compuerta);
        var t1 = EjecutarAsync(primera, plan);
        Task<string> t2;
        bool espero;
        try
        {
            await LlegarAsync(plan, t1);
            t2 = EjecutarAsync(segunda);
            espero = await EsperarFinOBloqueoAsync(t2, plan.Spid);
        }
        finally { plan.Release.TrySetResult(); }

        var r = (await t1, await t2, espero);
        output.WriteLine($"Con la primera detenida, la segunda {(espero ? "quedó bloqueada por ella" : "terminó")}.\nprimera: {r.Item1}\nsegunda: {r.Item2}");
        return r;
    }

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        if (await Task.WhenAny(plan.Reached.Task, operacion).WaitAsync(TimeSpan.FromSeconds(60)) != plan.Reached.Task)
            Assert.Fail($"«{plan.Nombre}» no llegó a la compuerta ({await operacion}). Comandos:\n" + string.Join("\n", plan.Trace));
    }

    /// <summary>true cuando SQL Server informa <paramref name="cuantas"/> sesiones bloqueadas por <paramref name="spid"/>; false si la operación terminó antes.</summary>
    private Task<bool> EsperarFinOBloqueoAsync(Task operacion, int spid, int cuantas = 1) =>
        EsperarAsync(() => operacion.IsCompleted, "blocking_session_id = " + spid, cuantas);

    private async Task EsperarBloqueadasAsync(int cuantas, params Task[] operaciones) =>
        Assert.True(await EsperarAsync(() => operaciones.Any(o => o.IsCompleted), "blocking_session_id <> 0", cuantas), "Una operación terminó sin esperar.");

    private async Task<bool> EsperarAsync(Func<bool> termino, string bloqueo, int cuantas)
    {
        await using var c = new SqlConnection(fx.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new SqlCommand("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND " + bloqueo, c);
        for (var limite = DateTime.UtcNow.AddSeconds(60); DateTime.UtcNow < limite; await Task.Delay(25))
        {
            if (termino()) return false;
            if ((int)(await cmd.ExecuteScalarAsync())! >= cuantas) return true;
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
