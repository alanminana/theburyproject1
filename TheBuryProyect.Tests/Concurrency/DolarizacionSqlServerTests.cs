using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// Exclusión real entre conexiones de la conversión monetaria sobre SQL Server efímero (sp_getapplock).
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo "qa_fin_conc*").

public class DolarizacionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_dolarizacion";

    protected override void ConfigurarServicios(IServiceCollection services)
    {
        // La compuerta real solo admite la base del laboratorio; acá se prueba la concurrencia.
        services.RemoveAll<IPermisosDolares>();
        services.AddSingleton<IPermisosDolares, CompuertaAbierta>();
    }

    private sealed class CompuertaAbierta : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => null;
        public string? MotivoSinPactarDolares() => null;
    }
}

public class DolarizacionSqlServerTests : IClassFixture<DolarizacionSqlHostFixture>
{
    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private readonly DolarizacionSqlHostFixture _fx;

    public DolarizacionSqlServerTests(DolarizacionSqlHostFixture fx) => _fx = fx;

    [SqlServerConcFact]
    public async Task ConversionContraConversionYContraEscrituraDePrecio_SeExcluyen()
    {
        var servicioId = await PrepararAsync();

        // 1) Activación detenida con el bloqueo exclusivo tomado, antes de registrar la conversión.
        var vista = await PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        Assert.True(vista.PuedeEjecutarse, string.Join(" ", vista.Bloqueos));
        var compuerta = new GatePlan("antes-de-registrar-la-conversion",
            sql => sql.Contains("INSERT INTO [ConversionesMonetarias]", StringComparison.Ordinal));
        var primera = EjecutarAsync(vista, compuerta);
        Assert.True(await Task.WhenAny(compuerta.Reached.Task, primera, Task.Delay(EsperaCompuerta)) == compuerta.Reached.Task,
            "La activación no llegó a la compuerta");

        // 2) Otra activación (doble envío desde otra instancia) y una carga de precio en pesos sin declarar cotización.
        var segunda = EjecutarAsync(vista, null);
        var escritura = EscribirPrecioEnPesosAsync(servicioId, 7_777m);
        var terminoAntes = await Task.WhenAny(segunda, escritura, Task.Delay(TimeSpan.FromSeconds(4)));
        Assert.False(terminoAntes == segunda || terminoAntes == escritura, "Algo se intercaló con la conversión en curso");

        compuerta.Release.TrySetResult();
        var resultadoPrimera = await primera;
        var resultadoSegunda = await segunda;
        var errorEscritura = await escritura;

        Assert.True(resultadoPrimera.Exitoso, resultadoPrimera.Mensaje);
        Assert.False(resultadoSegunda.Exitoso);
        // La escritura esperó y, al entrar, ya vio el modo dolarizado: sin cotización declarada no pasa.
        Assert.IsType<ProyeccionPreciosException>(errorEscritura);

        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await contexto.ConversionesMonetarias.CountAsync());
        var servicio = await contexto.ServiciosVentaPrecios.AsNoTracking().SingleAsync(s => s.Id == servicioId);
        Assert.Equal((5_000m, (decimal?)5m), (servicio.Precio, servicio.PrecioUsd));

        // 3) La recuperación sobre los decimales que devuelve SQL Server vuelve exactamente a pesos.
        var motor = scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>();
        var conversionId = (int)resultadoPrimera.ConversionId!;
        var recuperacion = await motor.PrevisualizarRecuperacionAsync(conversionId);
        Assert.True(recuperacion!.PuedeEjecutarse, string.Join(" ", recuperacion.Bloqueos));
        var recuperada = await motor.RecuperarAsync(
            new PedidoRecuperacion(conversionId, recuperacion.Huella, Guid.NewGuid(), "Prueba de recuperación"),
            new ActorConversion("qaconc", TienePermiso: true));
        Assert.True(recuperada.Exitoso, recuperada.Mensaje);
        var restaurado = await contexto.ServiciosVentaPrecios.AsNoTracking().SingleAsync(s => s.Id == servicioId);
        Assert.Equal((5_000m, (decimal?)null), (restaurado.Precio, restaurado.PrecioUsd));
        Assert.Equal(ModoMonetario.Pesos, (await contexto.ConfiguracionesMoneda.AsNoTracking().SingleAsync()).Modo);
    }

    [SqlServerConcFact]
    public async Task EdicionRechazada_EnTransaccionDelLlamadorQueConfirma_NoDejaRestos_ConLaConexionDeProduccion()
    {
        int productoId;
        using (var alta = _fx.Services.CreateScope())
        {
            var contexto = alta.ServiceProvider.GetRequiredService<AppDbContext>();
            var sufijo = Guid.NewGuid().ToString("N")[..8];
            var producto = new Producto
            {
                Codigo = "QA-ED-" + sufijo, Nombre = "Producto de prueba",
                Categoria = new Categoria { Codigo = "QC" + sufijo, Nombre = "Categoría " + sufijo },
                Marca = new Marca { Codigo = "QM" + sufijo, Nombre = "Marca " + sufijo },
                PrecioCompra = 100m, PrecioVenta = 200m, PorcentajeIVA = 21m
            };
            contexto.Productos.Add(producto);
            // La base es compartida con la otra prueba, que la deja dolarizada.
            contexto.IngresoEnPesosDeclarado = (await ReferenciaMonetaria.LeerAsync(contexto)).Token;
            await contexto.SaveChangesAsync();
            productoId = producto.Id;
        }

        using (var scope = _fx.Services.CreateScope())
        {
            var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Producción usa MARS, y con MARS EF no crea savepoints dentro de una transacción ajena.
            contexto.Database.SetConnectionString(new SqlConnectionStringBuilder(contexto.Database.GetConnectionString())
            {
                MultipleActiveResultSets = true
            }.ConnectionString);
            var edicion = await contexto.Productos.AsNoTracking().SingleAsync(p => p.Id == productoId);
            edicion.PrecioVenta = 260m;
            edicion.RowVersion = [9, 9, 9, 9, 9, 9, 9, 9];
            var modo = await ReferenciaMonetaria.LeerAsync(contexto);
            contexto.IngresoEnPesosDeclarado = modo.Token;

            await using var ajena = await contexto.Database.BeginTransactionAsync();
            await Assert.ThrowsAnyAsync<InvalidOperationException>(
                () => scope.ServiceProvider.GetRequiredService<IProductoService>().UpdateAsync(edicion));
            await ajena.CommitAsync();
        }

        using var lectura = _fx.Services.CreateScope();
        var base_ = lectura.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(200m, await base_.Productos.Where(p => p.Id == productoId).Select(p => p.PrecioVenta).SingleAsync());
        Assert.Equal(0, await base_.PreciosHistoricos.CountAsync(h => h.ProductoId == productoId));
        Assert.Equal(0, await base_.CambioPrecioEventos.CountAsync(e => e.Detalles.Any(d => d.ProductoId == productoId)));
        Assert.Equal(0, await base_.CambioPrecioEventos.CountAsync(e => !e.Detalles.Any()));
    }

    private async Task<int> PrepararAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var servicio = await contexto.ServiciosVentaPrecios.OrderBy(s => s.Id).FirstOrDefaultAsync();
        if (servicio == null)
        {
            servicio = new ServicioVentaPrecio { Tipo = TipoServicioVenta.EnvioCiudad };
            contexto.ServiciosVentaPrecios.Add(servicio);
        }

        servicio.Precio = 5_000m;
        servicio.Costo = 3_000m;
        var ahora = _fx.Reloj.GetUtcNow().UtcDateTime;
        contexto.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = 1_000m, Venta = 1_050m, FechaDatoUtc = ahora.AddMinutes(-5),
            RegistradaUtc = ahora, UltimaVerificacionUtc = ahora
        });
        await contexto.SaveChangesAsync();
        return servicio.Id;
    }

    private async Task<VistaPreviaConversion> PrevisualizarAsync(TipoConversionMonetaria tipo)
    {
        using var scope = _fx.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>().PrevisualizarAsync(tipo);
    }

    private Task<ResultadoConversion> EjecutarAsync(VistaPreviaConversion vista, GatePlan? compuerta) => Task.Run(async () =>
    {
        ConcGateInterceptor.Plan.Value = compuerta;
        try
        {
            using var scope = _fx.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IConversionMonetariaService>().EjecutarAsync(
                new PedidoConversion(vista.Tipo, vista.Huella, Guid.NewGuid(), "Prueba de concurrencia", false),
                new ActorConversion("qaconc", TienePermiso: true));
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    });

    private Task<Exception?> EscribirPrecioEnPesosAsync(int servicioId, decimal precio) => Task.Run(async () =>
    {
        try
        {
            using var scope = _fx.Services.CreateScope();
            var contexto = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Se lee ANTES de que la conversión confirme (con RCSI ve los valores viejos) y se intenta guardar.
            var fila = new ServicioVentaPrecio { Id = servicioId };
            var persistida = await contexto.ServiciosVentaPrecios.AsNoTracking().IgnoreQueryFilters()
                .Where(s => s.Id == servicioId).Select(s => new { s.Tipo, s.RowVersion, s.Costo }).FirstOrDefaultAsync();
            fila.Tipo = persistida!.Tipo;
            fila.RowVersion = persistida.RowVersion;
            fila.Costo = persistida.Costo;
            contexto.Attach(fila);
            fila.Precio = precio;
            await contexto.SaveChangesAsync();
            return (Exception?)null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    });
}
