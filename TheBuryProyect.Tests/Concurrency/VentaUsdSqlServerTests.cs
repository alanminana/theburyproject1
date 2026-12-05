using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// Fase 4.9 (lotes 2 a 4): venta pactada en dólares contra SQL Server real (migración con sus CHECK y FK, servicios reales de venta, stock,
// caja en pesos y en dólares, facturas). Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo «qa_fin_conc*»).
// ---------------------------------------------------------------------------------------------

public sealed class VentaUsdSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_f49usd";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        services.RemoveAll<ICompuertaDolarizacion>();
        services.AddSingleton<ICompuertaDolarizacion, CompuertaDolarizacionAbierta>();
    }
}

public class VentaUsdSqlServerTests : IClassFixture<VentaUsdSqlHostFixture>
{
    private const decimal Cotizacion = 1_000m;
    private const decimal Precio = 145_500m;   // US$ 145,50
    private const decimal Fondo = 10_000m;

    private readonly VentaUsdSqlHostFixture _fx;

    public VentaUsdSqlServerTests(VentaUsdSqlHostFixture fx) => _fx = fx;

    private sealed record Escenario(int VentaId, int ProductoId, int AperturaId, int CotizacionId);

    private async Task<Escenario> SembrarVentaUsdAsync()
    {
        int productoId, clienteId, aperturaId, cotizacionId;
        using (var scope = _fx.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ctx = sp.GetRequiredService<AppDbContext>();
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

            var cotizaciones = sp.GetRequiredService<ICotizacionDeudaProvider>();
            if (await cotizaciones.ObtenerAsync() is not { Estado: EstadoCotizacionDolar.Vigente, Compra: Cotizacion })
            {
                var servicio = ActivatorUtilities.CreateInstance<DolarCotizacionService>(sp, new DolarActualizacionCandado());
                var r = await servicio.CargarManualAsync(new CargaManualDolar(Cotizacion, null, null, "Cotización de la prueba", true), "qaconc");
                Assert.True(r.Exitoso, r.Mensaje);
            }
            cotizacionId = (await cotizaciones.ObtenerAsync())!.Id;

            aperturaId = await ConcSeed.SembrarAperturaAsync(ctx);
            var apertura = await ctx.AperturasCaja.FirstAsync(a => a.Id == aperturaId);
            apertura.MontoInicial = Fondo;
            var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            var cliente = new Cliente
            {
                TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "F49Usd", Apellido = "QA" + sufijo,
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
            productoId = producto.Id;
            clienteId = cliente.Id;
        }

        using var s = _fx.Services.CreateScope();
        var creada = await s.ServiceProvider.GetRequiredService<IVentaService>().CreateAsync(new VentaViewModel
        {
            ClienteId = clienteId,
            FechaVenta = DateTime.UtcNow,
            TipoPago = TipoPago.Efectivo,
            MonedaComercial = CodigoMoneda.USD,
            CotizacionPactoMostradaId = cotizacionId,
            Detalles = new List<VentaDetalleViewModel> { new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = Precio, Subtotal = Precio } }
        });
        return new Escenario(creada.Id, productoId, aperturaId, cotizacionId);
    }

    private async Task<ResultadoConfirmarYFacturar> ConfirmarYFacturarAsync(Escenario e, Guid clave, decimal usd, Guid claveCobro)
    {
        using var scope = _fx.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IVentaService>().ConfirmarYFacturarAsync(
            e.VentaId, new CobroDolaresConfirmacion(usd, e.CotizacionId, claveCobro),
            new FacturaViewModel { VentaId = e.VentaId, Tipo = TipoFactura.B, FechaEmision = DateTime.UtcNow }, clave);
    }

    [SqlServerConcFact(DisplayName = "F49 [USD-01] venta en USD: dos envíos simultáneos de «Confirmar y facturar» con la misma clave: una factura, un cobro en dólares, un descuento de stock")]
    public async Task USD01_MismaClaveEnParalelo_UnSoloCobroYFactura()
    {
        var e = await SembrarVentaUsdAsync();
        var clave = Guid.NewGuid();
        var claveCobro = Guid.NewGuid();

        var resultados = await Task.WhenAll(
            Task.Run(() => ConfirmarYFacturarAsync(e, clave, 150m, claveCobro)),
            Task.Run(() => ConfirmarYFacturarAsync(e, clave, 150m, claveCobro)));

        Assert.All(resultados, r => Assert.True(r.Facturada));
        Assert.Single(resultados, r => r.YaProcesada);

        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var venta = await ctx.Ventas.AsNoTracking().SingleAsync(v => v.Id == e.VentaId);
        Assert.Equal((EstadoVenta.Facturada, CodigoMoneda.USD, (decimal?)145.50m, (decimal?)Cotizacion, (int?)e.CotizacionId),
            (venta.Estado, venta.MonedaComercial, venta.TotalPactadoUsd, venta.CotizacionPactada, venta.CotizacionPactadaId));
        var factura = await ctx.Facturas.AsNoTracking().SingleAsync(f => f.VentaId == e.VentaId && !f.IsDeleted);
        Assert.Equal(((decimal?)Cotizacion, (int?)e.CotizacionId, (decimal?)145.50m), (factura.CotizacionFactura, factura.CotizacionFacturaId, factura.TotalPactadoUsd));
        Assert.Equal(1, await ctx.MovimientosCajaDolares.AsNoTracking().CountAsync(m => m.VentaId == e.VentaId));
        Assert.Equal(9m, await ctx.Productos.AsNoTracking().Where(p => p.Id == e.ProductoId).Select(p => p.StockActual).SingleAsync());
        // Vuelto: (US$ 150 − US$ 145,50) × $ 1.000 = $ 4.500, en pesos.
        Assert.Equal(Fondo - 4_500m, await scope.ServiceProvider.GetRequiredService<ICajaService>().CalcularSaldoActualAsync(e.AperturaId));
    }

    [SqlServerConcFact(DisplayName = "F49 [USD-02] la base rechaza un pacto incoherente (CHECK) y una cotización inexistente (FK)")]
    public async Task USD02_ConstraintsDeLaMigracion()
    {
        var e = await SembrarVentaUsdAsync();
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Pacto en una venta en pesos (CK_Ventas_PactoSoloUsd).
        var ex1 = await Assert.ThrowsAsync<SqlException>(() => ctx.Database.ExecuteSqlRawAsync(
            "UPDATE [Ventas] SET [MonedaComercial] = 0 WHERE [Id] = {0}", e.VentaId));
        Assert.Equal(547, ex1.Number);
        // Cotización inexistente (FK a CotizacionesDolar).
        var ex2 = await Assert.ThrowsAsync<SqlException>(() => ctx.Database.ExecuteSqlRawAsync(
            "UPDATE [Ventas] SET [CotizacionPactadaId] = -1 WHERE [Id] = {0}", e.VentaId));
        Assert.Equal(547, ex2.Number);
        // Total pactado no positivo (CK_Ventas_TotalPactadoUsd).
        var ex3 = await Assert.ThrowsAsync<SqlException>(() => ctx.Database.ExecuteSqlRawAsync(
            "UPDATE [Ventas] SET [TotalPactadoUsd] = 0 WHERE [Id] = {0}", e.VentaId));
        Assert.Equal(547, ex3.Number);
    }

    [SqlServerConcFact(DisplayName = "F49 [USD-03] migración aditiva: MonedaComercial NOT NULL con default 0 (ARS) para las ventas anteriores; pacto nullable")]
    public async Task USD03_MigracionAditiva_VentasAnterioresQuedanEnPesos()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var columnas = await ctx.Database.SqlQueryRaw<ColumnaInfo>(
            "SELECT c.name AS Nombre, c.is_nullable AS Nullable, ISNULL(OBJECT_DEFINITION(c.default_object_id), '') AS Defecto " +
            "FROM sys.columns c WHERE c.object_id = OBJECT_ID('dbo.Ventas') " +
            "AND c.name IN ('MonedaComercial','TotalPactadoUsd','CotizacionPactada','CotizacionPactadaId','CotizacionPactadaFuente','CotizacionPactadaFechaUtc')")
            .ToListAsync();
        Assert.Equal(6, columnas.Count);
        var moneda = columnas.Single(c => c.Nombre == "MonedaComercial");
        Assert.False(moneda.Nullable);
        Assert.Contains("0", moneda.Defecto);
        Assert.All(columnas.Where(c => c.Nombre != "MonedaComercial"), c => Assert.True(c.Nullable));
    }

    public sealed record ColumnaInfo(string Nombre, bool Nullable, string Defecto);
}
