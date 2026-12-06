using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.9 (circuito de permisos, cierre): edición de una venta contra confirmación desde la pantalla de solo lectura, con SERVICIOS REALES y
// SQL Server real. Garantías que se prueban:
//   EC-01  La lectura de la pantalla de confirmación (venta mostrada + huella, en una transacción serializable) es una instantánea: una edición
//          que llega en medio espera a que termine, y la huella leída antes y después de esperar es la misma.
//   EC-02  Una edición posterior a la revisión hace que la confirmación se rechace sin efectos (huella verificada dentro de la transacción).
//   EC-03  Edición y confirmación en paralelo sobre la misma venta: nunca se confirma contenido distinto del revisado.
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*». Se corre con QA_FIN_CONC_RCSI=0 y =1.
// ---------------------------------------------------------------------------------------------

public sealed class VentaEdicionConfirmacionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_f49ec";
}

public class VentaEdicionVsConfirmacionSqlServerTests : IClassFixture<VentaEdicionConfirmacionSqlHostFixture>, IAsyncLifetime
{
    private const decimal Precio = 10_000m;
    private static readonly TimeSpan EsperaBloqueo = TimeSpan.FromSeconds(2);

    private readonly VentaEdicionConfirmacionSqlHostFixture _fx;

    public VentaEdicionVsConfirmacionSqlServerTests(VentaEdicionConfirmacionSqlHostFixture fx) => _fx = fx;

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>El vendedor (usuario del harness) debe existir (FK de Ventas.VendedorUserId) y tiene que haber un turno de caja abierto.</summary>
    public async Task InitializeAsync()
    {
        if (ConcEnv.SkipReason() != null) return;
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = new ConcCurrentUser().GetUserId();
        if (!await ctx.Users.AnyAsync(u => u.Id == userId))
        {
            ctx.Users.Add(new ApplicationUser
            {
                Id = userId, UserName = ConcCurrentUser.Usuario, NormalizedUserName = ConcCurrentUser.Usuario.ToUpperInvariant(),
                Email = "qaconc@example.invalid", NormalizedEmail = "QACONC@EXAMPLE.INVALID", Activo = true, RowVersion = new byte[8]
            });
            await ctx.SaveChangesAsync();
        }

        if (!await ctx.AperturasCaja.AnyAsync(a => a.UsuarioApertura == ConcCurrentUser.Usuario && !a.Cerrada))
            await ConcSeed.SembrarAperturaAsync(ctx);
    }

    private sealed record Escenario(int VentaId, int ClienteId, int ProductoId);

    private async Task<Escenario> SembrarVentaAsync()
    {
        int clienteId, productoId;
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            var cliente = new Cliente
            {
                TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "F49Ec", Apellido = "QA" + sufijo,
                Telefono = "0000000000", Domicilio = "QA 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
            };
            var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
            var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
            ctx.AddRange(cliente, categoria, marca);
            await ctx.SaveChangesAsync();
            var producto = new Producto
            {
                Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
                PrecioCompra = 10m, PrecioVenta = Precio, PorcentajeIVA = 21m, StockActual = 10m, Activo = true
            };
            ctx.Productos.Add(producto);
            await ctx.SaveChangesAsync();
            clienteId = cliente.Id;
            productoId = producto.Id;
        }

        using var s = _fx.Services.CreateScope();
        var creada = await s.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(Vm(clienteId, productoId, cantidad: 1));
        return new Escenario(creada.Id, clienteId, productoId);
    }

    private static VentaViewModel Vm(int clienteId, int productoId, int cantidad) => new()
    {
        ClienteId = clienteId,
        FechaVenta = DateTime.UtcNow,
        TipoPago = TipoPago.Efectivo,
        Detalles = new List<VentaDetalleViewModel>
        {
            new() { ProductoId = productoId, Cantidad = cantidad, PrecioUnitario = Precio, Subtotal = Precio * cantidad }
        }
    };

    private async Task<string> HuellaAsync(int ventaId)
    {
        using var scope = _fx.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IVentaService>().CalcularHuellaConfirmacionAsync(ventaId))!;
    }

    /// <summary>La edición del asistente: guarda la venta con otra cantidad (importes distintos).</summary>
    private async Task EditarAsync(Escenario e, int cantidad)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var vm = Vm(e.ClienteId, e.ProductoId, cantidad);
        vm.RowVersion = await ctx.Ventas.AsNoTracking().Where(v => v.Id == e.VentaId).Select(v => v.RowVersion).FirstAsync();
        await scope.ServiceProvider.GetRequiredService<IVentaService>().UpdateAsync(e.VentaId, vm);
    }

    /// <summary>Confirma como lo hace la pantalla de confirmación: con la huella revisada en el scope de la solicitud.</summary>
    private async Task<bool> ConfirmarRevisadaAsync(int ventaId, string huellaRevisada)
    {
        using var scope = _fx.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ConfirmacionEsperada>().HuellaVenta = huellaRevisada;
        return await scope.ServiceProvider.GetRequiredService<IVentaService>().ConfirmarVentaAsync(ventaId);
    }

    private sealed record Foto(EstadoVenta Estado, decimal Cantidad, decimal Total, decimal Stock);

    private async Task<Foto> FotoAsync(Escenario e)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var venta = await ctx.Ventas.AsNoTracking().Include(v => v.Detalles).FirstAsync(v => v.Id == e.VentaId);
        var stock = await ctx.Productos.AsNoTracking().Where(p => p.Id == e.ProductoId).Select(p => p.StockActual).FirstAsync();
        return new Foto(venta.Estado, venta.Detalles.Where(d => !d.IsDeleted).Sum(d => d.Cantidad), venta.Total, stock);
    }

    [SqlServerConcFact(DisplayName = "F49 [EC-01] la lectura de la pantalla de confirmación es una instantánea: una edición simultánea espera y la huella no cambia")]
    public async Task EC01_LecturaSerializable_UnaEdicionEnMedioEspera_YLaHuellaNoCambia()
    {
        var e = await SembrarVentaAsync();

        using var lectura = _fx.Services.CreateScope();
        var ctx = lectura.ServiceProvider.GetRequiredService<AppDbContext>();
        var ventas = lectura.ServiceProvider.GetRequiredService<IVentaService>();

        await using var tx = await ctx.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var mostrada = await ventas.GetByIdAsync(e.VentaId);
        var huella1 = await ventas.CalcularHuellaConfirmacionAsync(e.VentaId);
        Assert.NotNull(mostrada);
        Assert.NotNull(huella1);

        // La edición llega con la lectura abierta: tiene que quedar esperando (no puede colarse entre lo mostrado y la huella).
        var edicion = Task.Run(() => EditarAsync(e, cantidad: 2));
        var primero = await Task.WhenAny(edicion, Task.Delay(EsperaBloqueo));
        Assert.NotSame(edicion, primero);

        var huella2 = await ventas.CalcularHuellaConfirmacionAsync(e.VentaId);
        Assert.Equal(huella1, huella2);
        Assert.Equal(1, mostrada!.Detalles.Sum(d => d.Cantidad));

        await tx.CommitAsync();
        await edicion.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.NotEqual(huella1, await HuellaAsync(e.VentaId));
        Assert.Equal(2m, (await FotoAsync(e)).Cantidad);
    }

    [SqlServerConcFact(DisplayName = "F49 [EC-02] una edición posterior a la revisión: la confirmación se rechaza sin efectos")]
    public async Task EC02_EdicionPosteriorALaRevision_NoSeConfirmaNada()
    {
        var e = await SembrarVentaAsync();
        var revisada = await HuellaAsync(e.VentaId);

        await EditarAsync(e, cantidad: 2);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ConfirmarRevisadaAsync(e.VentaId, revisada));
        Assert.Equal(ConfirmacionEsperada.MensajeVentaCambio, ex.Message);

        var foto = await FotoAsync(e);
        Assert.NotEqual(EstadoVenta.Confirmada, foto.Estado);
        Assert.Equal(10m, foto.Stock);
        Assert.Equal(2m, foto.Cantidad);

        // Con la huella de la versión nueva (el cajero volvió a revisarla) sí se confirma.
        Assert.True(await ConfirmarRevisadaAsync(e.VentaId, await HuellaAsync(e.VentaId)));
        Assert.Equal(EstadoVenta.Confirmada, (await FotoAsync(e)).Estado);
    }

    [SqlServerConcFact(DisplayName = "F49 [EC-03] edición y confirmación en paralelo: nunca se confirma contenido distinto del revisado")]
    public async Task EC03_EdicionYConfirmacionEnParalelo_NuncaSeConfirmaLoNoRevisado()
    {
        const int vueltas = 8;
        var confirmadasSinEdicion = 0;
        var editadasSinConfirmar = 0;

        for (var i = 0; i < vueltas; i++)
        {
            var e = await SembrarVentaAsync();
            var revisada = await HuellaAsync(e.VentaId);
            using var arranque = new Barrier(2);

            var confirmar = Task.Run(async () => { arranque.SignalAndWait(); return await ConfirmarRevisadaAsync(e.VentaId, revisada); });
            var editar = Task.Run(async () => { arranque.SignalAndWait(); await EditarAsync(e, cantidad: 2); });

            var resultados = await Task.WhenAll(Capturar(confirmar), Capturar(editar)).WaitAsync(TimeSpan.FromSeconds(60));
            var foto = await FotoAsync(e);

            if (foto.Estado == EstadoVenta.Confirmada)
            {
                // Ganó la confirmación: la venta confirmada es exactamente la revisada y la edición no se aplicó.
                Assert.Null(resultados[0]);
                Assert.Equal(1m, foto.Cantidad);
                Assert.Equal(9m, foto.Stock);
                Assert.Equal(revisada, await HuellaAsync(e.VentaId));
                confirmadasSinEdicion++;
            }
            else
            {
                // Ganó la edición (o ninguna prosperó): la confirmación del contenido revisado se rechazó y no descontó stock.
                Assert.NotNull(resultados[0]);
                Assert.Equal(10m, foto.Stock);
                if (foto.Cantidad == 2m) Assert.NotEqual(revisada, await HuellaAsync(e.VentaId));
                editadasSinConfirmar++;
            }
        }

        Assert.Equal(vueltas, confirmadasSinEdicion + editadasSinConfirmar);
    }

    private static async Task<Exception?> Capturar(Task tarea)
    {
        try { await tarea; return null; }
        catch (Exception ex) { return ex; }
    }
}
