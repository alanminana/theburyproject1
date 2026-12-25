using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Tests de Fase 17: dashboard operativo ML.
/// El servicio es de solo lectura: agrega KPIs y alertas sin tocar datos,
/// sin API client (no requiere tokens) y sin romper ante datos incompletos.
/// </summary>
public class MercadoLibreDashboardServiceTests
{
    private static (MercadoLibreDashboardService Servicio, TestDbContextFactory Factory) BuildServicio()
    {
        var (factory, _) = MercadoLibreTestDb.Create();
        var configService = new MercadoLibreConfiguracionService(
            factory, NullLogger<MercadoLibreConfiguracionService>.Instance);

        var servicio = new MercadoLibreDashboardService(
            factory, configService, NullLogger<MercadoLibreDashboardService>.Instance);

        return (servicio, factory);
    }

    // ------------------------------------------------------------------
    // Helpers de siembra
    // ------------------------------------------------------------------

    private static async Task SembrarConfigAsync(TestDbContextFactory factory, bool modoSimulacion, int? accountId = null)
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreConfiguraciones.Add(new MercadoLibreConfiguracion
        {
            ModoSimulacion = modoSimulacion,
            AccountId = accountId
        });
        ctx.CambioModoMercadoLibrePermitido = true; // El modo solo lo cambia MercadoLibreModoService (MercadoLibreModoSaveGuard): la preparación del escenario lo habilita explícitamente.
        await ctx.SaveChangesAsync();
    }

    private static async Task<int> SembrarCuentaAsync(TestDbContextFactory factory, string nickname = "TEST")
    {
        await using var ctx = factory.CreateDbContext();
        var cuenta = new MercadoLibreAccount
        {
            MeliUserId = Random.Shared.NextInt64(1, long.MaxValue),
            Nickname = nickname,
            SiteId = "MLA",
            AccessTokenEncrypted = "x",
            RefreshTokenEncrypted = "x",
            Activa = true,
            UltimaImportacionListingsUtc = DateTime.UtcNow.AddHours(-2)
        };
        ctx.MercadoLibreAccounts.Add(cuenta);
        await ctx.SaveChangesAsync();
        return cuenta.Id;
    }

    private static async Task<int> SembrarProductoAsync(TestDbContextFactory factory, decimal stock, decimal precio)
    {
        await using var ctx = factory.CreateDbContext();
        var marca = new Marca { Codigo = $"M{Random.Shared.Next(1000, 9999)}", Nombre = "Marca QA", Activo = true };
        ctx.Marcas.Add(marca);
        await ctx.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = $"P{Random.Shared.Next(1000, 9999)}",
            Nombre = "Producto QA",
            CategoriaId = 1, // seed de AppDbContext
            MarcaId = marca.Id,
            StockActual = stock,
            PrecioVenta = precio,
            PrecioCompra = 0m,
            Activo = true
        };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();
        return producto.Id;
    }

    private static async Task SembrarListingAsync(
        TestDbContextFactory factory, int accountId,
        string status = "active", int? productoId = null, bool variaciones = false,
        int availableQuantity = 5, decimal precio = 1000m, long? variacionSinVinculo = null)
    {
        await using var ctx = factory.CreateDbContext();
        var listing = new MercadoLibreListing
        {
            AccountId = accountId,
            ItemId = $"MLA{Random.Shared.Next(100000, 999999)}",
            Titulo = "Pub QA",
            Status = status,
            ProductoId = productoId,
            TieneVariaciones = variaciones,
            AvailableQuantity = availableQuantity,
            Precio = precio
        };
        if (variacionSinVinculo.HasValue)
        {
            listing.Variaciones.Add(new MercadoLibreListingVariation
            {
                VariationId = variacionSinVinculo.Value,
                ProductoId = null,
                AvailableQuantity = availableQuantity,
                Precio = precio
            });
        }
        ctx.MercadoLibreListings.Add(listing);
        await ctx.SaveChangesAsync();
    }

    // No setea VentaId (FK a Venta): el dashboard deriva "venta creada" del
    // EstadoInterno, así que el estado basta para los KPIs de venta.
    private static async Task SembrarOrdenAsync(
        TestDbContextFactory factory, int accountId,
        MercadoLibreOrderEstadoInterno estado,
        MercadoLibreShipmentEstadoInterno envio = MercadoLibreShipmentEstadoInterno.Pendiente,
        decimal total = 1000m,
        decimal? netoEstimado = null, decimal? netoReal = null)
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreOrders.Add(new MercadoLibreOrder
        {
            AccountId = accountId,
            MeliOrderId = Random.Shared.NextInt64(1, long.MaxValue),
            Status = "paid",
            EstadoInterno = estado,
            EstadoEnvioInterno = envio,
            TotalAmount = total,
            NetoEstimado = netoEstimado,
            NetoReal = netoReal,
            FechaCreacionUtc = DateTime.UtcNow.AddHours(-1)
        });
        await ctx.SaveChangesAsync();
    }

    private static async Task SembrarClaimAsync(
        TestDbContextFactory factory, int orderId,
        MercadoLibreClaimEstado estado,
        MercadoLibreClaimAccionStock accionStock = MercadoLibreClaimAccionStock.NoReingresar)
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreClaims.Add(new MercadoLibreClaim
        {
            MercadoLibreOrderId = orderId,
            Estado = estado,
            AccionStock = accionStock,
            Tipo = MercadoLibreClaimTipo.Devolucion
        });
        await ctx.SaveChangesAsync();
    }

    private static async Task SembrarSyncLogAsync(TestDbContextFactory factory, bool exito, int? listingId = null, string operacion = "PushStock")
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreSyncLogs.Add(new MercadoLibreSyncLog
        {
            Operacion = operacion,
            Exito = exito,
            ListingId = listingId,
            Detalle = exito ? "ok" : "error simulado"
        });
        await ctx.SaveChangesAsync();
    }

    // ------------------------------------------------------------------
    // 1. Carga sin datos
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_sin_datos_no_rompe_y_devuelve_ceros()
    {
        var (servicio, _) = BuildServicio();

        var vm = await servicio.GetDashboardAsync();

        Assert.NotNull(vm);
        Assert.Equal(0, vm.Publicaciones.Total);
        Assert.Equal(0, vm.Ordenes.Total);
        Assert.Equal(0, vm.Webhooks.Recibidos);
        Assert.False(vm.Conexion.CuentaConectada);
    }

    // ------------------------------------------------------------------
    // 2 + 3. Conexión + simulación
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_refleja_cuenta_conectada()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory, "ELSALCHIPAPAS");
        await SembrarConfigAsync(factory, modoSimulacion: true, accountId: cuentaId);

        var vm = await servicio.GetDashboardAsync();

        Assert.True(vm.Conexion.CuentaConectada);
        Assert.Equal("ELSALCHIPAPAS", vm.Conexion.Nickname);
        Assert.Equal("MLA", vm.Conexion.SiteId);
        Assert.NotNull(vm.Conexion.UltimaImportacionUtc);
    }

    [Fact]
    public async Task Dashboard_refleja_modo_simulacion()
    {
        var (servicio, factory) = BuildServicio();
        await SembrarConfigAsync(factory, modoSimulacion: false);

        var vm = await servicio.GetDashboardAsync();

        Assert.False(vm.Conexion.ModoSimulacion);
        // Sincronización real activa debe disparar alerta.
        Assert.Contains(vm.Alertas, a => a.Titulo == "Sincronización real activa");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dashboard_en_modo_real_avisa_las_ordenes_simuladas_sin_resolver(bool modoSimulacion)
    {
        // Una orden operativa simulada con venta y sin liquidar (el conteo de P6) que quedó después de activar: en real no se liquida ni se ignora.
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, modoSimulacion, cuentaId);
        await using (var ctx = factory.CreateDbContext())
        {
            await ctx.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");   // la venta no hace falta para contar
            ctx.MercadoLibreOrders.Add(new MercadoLibreOrder
            {
                AccountId = cuentaId, MeliOrderId = 88001, Status = "paid", VentaId = 999,
                EstadoInterno = MercadoLibreOrderEstadoInterno.VentaCreada, RawJson = "{\"simuladaOperativaLocal\":true}"
            });
            await ctx.SaveChangesAsync();
        }

        var vm = await servicio.GetDashboardAsync();

        var alerta = vm.Alertas.SingleOrDefault(a => a.Titulo == "Órdenes simuladas sin resolver");
        if (modoSimulacion)
        {
            Assert.Null(alerta);   // en simulación se liquidan normalmente; P6 ya las muestra en la vista previa
            Assert.Equal(0, vm.Conexion.OrdenesSimuladasSinResolver);
            return;
        }
        Assert.NotNull(alerta);
        Assert.Equal(MercadoLibreAlertaSeveridad.Error, alerta.Severidad);
        Assert.Equal(1, alerta.Contador);
        Assert.Equal("Configuracion", alerta.LinkAccion);
        Assert.Contains("volvé a simulación", alerta.Descripcion);
    }

    // ------------------------------------------------------------------
    // 4 + 5. Publicaciones
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_cuenta_publicaciones_por_estado_y_vinculo()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        var productoId = await SembrarProductoAsync(factory, stock: 10, precio: 1000m);

        await SembrarListingAsync(factory, cuentaId, status: "active", productoId: productoId);
        await SembrarListingAsync(factory, cuentaId, status: "paused", productoId: null);
        await SembrarListingAsync(factory, cuentaId, status: "active", productoId: null, variaciones: true);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(3, vm.Publicaciones.Total);
        Assert.Equal(2, vm.Publicaciones.Activas);
        Assert.Equal(1, vm.Publicaciones.Pausadas);
        Assert.Equal(2, vm.Publicaciones.SinVincular);
        Assert.Equal(1, vm.Publicaciones.ConVariaciones);
    }

    // ------------------------------------------------------------------
    // 6. Órdenes por estado + ventas
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_cuenta_ordenes_por_estado()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.Importada);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, netoEstimado: 800m);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.Error);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(3, vm.Ordenes.Total);
        Assert.Equal(1, vm.Ordenes.Pendientes);
        Assert.Equal(1, vm.Ordenes.ConVentaCreada);
        Assert.Equal(1, vm.Ordenes.ConError);
        Assert.Equal(1, vm.Ordenes.VentasCreadas);
    }

    // ------------------------------------------------------------------
    // 7. Liquidaciones
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_cuenta_liquidaciones_pendientes_y_liquidadas()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, netoEstimado: 800m);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.Liquidada, netoEstimado: 900m, netoReal: 870m);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Liquidaciones.Pendientes);
        Assert.Equal(1, vm.Liquidaciones.Liquidadas);
        Assert.Equal(800m, vm.Liquidaciones.NetoEstimadoPendiente);
        Assert.Equal(870m, vm.Liquidaciones.NetoRealAcreditado);
        Assert.Equal(-30m, vm.Liquidaciones.DiferenciaEstimadoVsReal);
    }

    // ------------------------------------------------------------------
    // 8. Envíos demorados / cancelados
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_cuenta_envios_demorados_y_cancelados()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, envio: MercadoLibreShipmentEstadoInterno.Demorado);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, envio: MercadoLibreShipmentEstadoInterno.Cancelado);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, envio: MercadoLibreShipmentEstadoInterno.Entregado);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Envios.Demorados);
        Assert.Equal(1, vm.Envios.Cancelados);
        Assert.Equal(1, vm.Envios.Entregados);
    }

    // ------------------------------------------------------------------
    // 9. Claims pendientes
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_cuenta_claims_pendientes_y_resueltos()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada);

        await SembrarClaimAsync(factory, 1, MercadoLibreClaimEstado.PendienteRevision);
        await SembrarClaimAsync(factory, 1, MercadoLibreClaimEstado.Resuelto, MercadoLibreClaimAccionStock.ReingresarStock);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Reclamos.PendientesRevision);
        Assert.Equal(1, vm.Reclamos.Abiertos);
        Assert.Equal(1, vm.Reclamos.Resueltos);
        Assert.Equal(1, vm.Reclamos.ReingresosStock);
    }

    // ------------------------------------------------------------------
    // 10. Alerta por publicaciones sin vincular
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_genera_alerta_publicaciones_sin_vincular()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await SembrarListingAsync(factory, cuentaId, productoId: null);

        var vm = await servicio.GetDashboardAsync();

        Assert.Contains(vm.Alertas, a => a.Titulo == "Publicaciones sin vincular" && a.Contador == 1);
    }

    // ------------------------------------------------------------------
    // 11. Alerta por liquidaciones pendientes
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_genera_alerta_liquidaciones_pendientes()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada, netoEstimado: 500m);

        var vm = await servicio.GetDashboardAsync();

        Assert.Contains(vm.Alertas, a => a.Titulo == "Liquidaciones pendientes");
    }

    // ------------------------------------------------------------------
    // 12. Alerta por sync fallido
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_genera_alerta_sync_fallido()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await SembrarSyncLogAsync(factory, exito: false);

        var vm = await servicio.GetDashboardAsync();

        Assert.Contains(vm.Alertas, a => a.Severidad == MercadoLibreAlertaSeveridad.Error && a.Titulo == "Sincronizaciones fallidas");
        Assert.Equal(1, vm.StockPrecio.UltimosSyncFallidos);
    }

    [Fact]
    public async Task Dashboard_no_cuenta_como_error_los_webhooks_retenidos_en_simulacion()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.MercadoLibreWebhookEvents.AddRange(
                new MercadoLibreWebhookEvent
                {
                    Topic = "questions", Resource = "/questions/1", MeliUserId = 1, RawBody = "{}",
                    Procesado = true, ProcesadoUtc = DateTime.UtcNow,
                    ErrorProcesamiento = MercadoLibreVerificacionWebhook.NotaModoSimulacion
                },
                new MercadoLibreWebhookEvent
                {
                    Topic = "messages", Resource = "/messages/2", MeliUserId = 1, RawBody = "{}",
                    Procesado = true, ProcesadoUtc = DateTime.UtcNow,
                    ErrorProcesamiento = MercadoLibreVerificacionWebhook.NotaModoSimulacion
                });
            await ctx.SaveChangesAsync();
        }

        var vm = await servicio.GetDashboardAsync();

        // DEF-009 / N-28: los retenidos tienen su propio contador y ya no suman como procesados.
        Assert.Equal(2, vm.Webhooks.Recibidos);
        Assert.Equal(2, vm.Webhooks.RetenidosSimulacion);
        Assert.Equal(0, vm.Webhooks.Procesados);
        Assert.Equal(0, vm.Webhooks.ConError);
        Assert.Equal(0, vm.Webhooks.Pendientes);
        Assert.Equal(0, vm.Webhooks.Informativos);
        Assert.DoesNotContain(vm.Alertas, a => a.Titulo == "Webhooks con error");
    }

    private static MercadoLibreWebhookEvent Webhook(string topic, bool procesado, string? nota, int intentos = 0) => new()
    {
        Topic = topic, Resource = $"/{topic}/{Guid.NewGuid():N}", MeliUserId = 1, RawBody = "{}",
        Procesado = procesado, ProcesadoUtc = procesado ? DateTime.UtcNow : null,
        IntentosProcesamiento = intentos, ErrorProcesamiento = nota
    };

    [Fact]
    public async Task Dashboard_un_webhook_en_reintento_es_pendiente_y_no_error()
    {
        // DEF-009 / N-28: antes este evento contaba como error y disparaba la alerta; todavía puede salir bien en el próximo intento.
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.MercadoLibreWebhookEvents.AddRange(
                Webhook("questions", true, MercadoLibreVerificacionWebhook.NotaModoSimulacion),
                Webhook("orders_v2", false, "Error de red simulado", intentos: 1));
            await ctx.SaveChangesAsync();
        }

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Webhooks.Pendientes);
        Assert.Equal(0, vm.Webhooks.ConError);
        Assert.Equal(0, vm.Webhooks.ReintentosAgotados);
        Assert.DoesNotContain(vm.Alertas, a => a.Titulo == "Webhooks con error");
    }

    [Fact]
    public async Task Dashboard_sigue_contando_los_webhooks_que_agotaron_los_reintentos()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.MercadoLibreWebhookEvents.Add(
                Webhook("orders_v2", true, "Error de red simulado", intentos: MercadoLibreWebhookProcessor.MaxIntentos));
            await ctx.SaveChangesAsync();
        }

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Webhooks.ConError);
        Assert.Equal(1, vm.Webhooks.ReintentosAgotados);
        Assert.Equal(0, vm.Webhooks.Pendientes);
        Assert.Contains(vm.Alertas, a => a.Severidad == MercadoLibreAlertaSeveridad.Error && a.Titulo == "Webhooks con error" && a.Contador == 1);
    }

    [Fact]
    public async Task Dashboard_separa_cada_estado_de_webhook_en_su_contador()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        await using (var ctx = factory.CreateDbContext())
        {
            ctx.MercadoLibreWebhookEvents.AddRange(
                Webhook("orders_v2", true, null),                                       // procesado con acción
                Webhook("items", true, null, intentos: 2),                              // salió bien al tercer intento
                Webhook("messages", true, MercadoLibreVerificacionWebhook.NotaModoSimulacion),
                Webhook("orders_v2", false, null),                                      // en la cola
                Webhook("questions", false, MercadoLibreWebhookProcessor.NotaReencolado), // reencolado al pasar a modo real
                Webhook("shipments", false, "HTTP 503", intentos: 3),                   // esperando reintento
                Webhook("orders_v2", true, "HTTP 503", intentos: 5),                    // agotó los reintentos
                Webhook("orders_v2", true, "Importación automática de órdenes desactivada en configuración."),
                Webhook("claims", true, "Claim almacenado. Gestión de claims/reclamos: revisar manualmente en Mercado Libre."),
                Webhook("questions", true, "Sin cuenta ML activa que coincida con el user_id del evento."));
            await ctx.SaveChangesAsync();
        }

        var w = (await servicio.GetDashboardAsync()).Webhooks;

        Assert.Equal(10, w.Recibidos);
        Assert.Equal(2, w.Procesados);
        Assert.Equal(1, w.RetenidosSimulacion);
        Assert.Equal(3, w.Pendientes);
        Assert.Equal(1, w.ConError);
        Assert.Equal(3, w.Informativos);
        Assert.Equal(w.Recibidos, w.Procesados + w.RetenidosSimulacion + w.Pendientes + w.ConError + w.Informativos);
        Assert.Equal(1, w.ReintentosAgotados);
    }

    [Theory]
    [InlineData(false, null, 0, MercadoLibreWebhookEstado.PendienteOReintento)]
    [InlineData(false, "HTTP 503", 4, MercadoLibreWebhookEstado.PendienteOReintento)]
    [InlineData(true, "HTTP 503", 5, MercadoLibreWebhookEstado.Error)]
    [InlineData(true, "HTTP 503", 6, MercadoLibreWebhookEstado.Error)]
    [InlineData(true, null, 0, MercadoLibreWebhookEstado.Procesado)]
    [InlineData(true, "", 1, MercadoLibreWebhookEstado.Procesado)]
    [InlineData(true, "Tópico 'x' sin handler; evento almacenado.", 0, MercadoLibreWebhookEstado.Informativo)]
    public void Clasificacion_de_webhooks(bool procesado, string? nota, int intentos, MercadoLibreWebhookEstado esperado) =>
        Assert.Equal(esperado, MercadoLibreWebhookClasificacion.Clasificar(procesado, nota, intentos));

    [Fact]
    public void Clasificacion_la_nota_de_simulacion_es_retenido()
    {
        Assert.Equal(MercadoLibreWebhookEstado.RetenidoSimulacion,
            MercadoLibreWebhookClasificacion.Clasificar(true, MercadoLibreVerificacionWebhook.NotaModoSimulacion, 0));
        Assert.Equal(MercadoLibreWebhookEstado.PendienteOReintento,
            MercadoLibreWebhookClasificacion.Clasificar(false, MercadoLibreWebhookProcessor.NotaReencolado, 0));
    }

    // ------------------------------------------------------------------
    // 13. No modifica datos
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_no_modifica_datos()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);
        var productoId = await SembrarProductoAsync(factory, stock: 4, precio: 1000m);
        await SembrarListingAsync(factory, cuentaId, productoId: productoId, availableQuantity: 1, precio: 1000m);
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.VentaCreada);

        int ListingsCount, OrdersCount, LogsCount, ConfigCount;
        await using (var ctx = factory.CreateDbContext())
        {
            ListingsCount = await ctx.MercadoLibreListings.CountAsync();
            OrdersCount = await ctx.MercadoLibreOrders.CountAsync();
            LogsCount = await ctx.MercadoLibreSyncLogs.CountAsync();
            ConfigCount = await ctx.MercadoLibreConfiguraciones.CountAsync();
        }

        await servicio.GetDashboardAsync();
        await servicio.GetDashboardAsync(); // dos veces: idempotente

        await using (var ctx = factory.CreateDbContext())
        {
            Assert.Equal(ListingsCount, await ctx.MercadoLibreListings.CountAsync());
            Assert.Equal(OrdersCount, await ctx.MercadoLibreOrders.CountAsync());
            Assert.Equal(LogsCount, await ctx.MercadoLibreSyncLogs.CountAsync());
            Assert.Equal(ConfigCount, await ctx.MercadoLibreConfiguraciones.CountAsync());

            // El listing conserva su precio/stock originales.
            var listing = await ctx.MercadoLibreListings.FirstAsync();
            Assert.Equal(1000m, listing.Precio);
            Assert.Equal(1, listing.AvailableQuantity);
        }
    }

    // ------------------------------------------------------------------
    // 14. Diferencia de stock ERP vs ML (indicador) + alerta de oversell
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_detecta_diferencia_stock_erp_vs_ml()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        // ERP 4 vs ML 1 → ERP > ML (sin sobreventa).
        var prodA = await SembrarProductoAsync(factory, stock: 4, precio: 1000m);
        await SembrarListingAsync(factory, cuentaId, productoId: prodA, availableQuantity: 1, precio: 1000m);

        // ERP 0 vs ML 3 → ML > ERP (riesgo de sobreventa).
        var prodB = await SembrarProductoAsync(factory, stock: 0, precio: 1000m);
        await SembrarListingAsync(factory, cuentaId, productoId: prodB, availableQuantity: 3, precio: 1000m);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(2, vm.StockPrecio.ConDiferenciaStock);
        Assert.Equal(1, vm.StockPrecio.StockMlMayorErp);
        Assert.Equal(1, vm.StockPrecio.StockErpMayorMl);
        Assert.Contains(vm.Alertas, a => a.Titulo == "Stock ML mayor que ERP");
    }

    // ------------------------------------------------------------------
    // 15. No falla con datos incompletos (sin netos, sin producto)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Dashboard_no_falla_con_datos_incompletos()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        // Orden liquidada SIN netos cargados; listing sin producto.
        await SembrarOrdenAsync(factory, cuentaId, MercadoLibreOrderEstadoInterno.Liquidada, netoEstimado: null, netoReal: null);
        await SembrarListingAsync(factory, cuentaId, productoId: null);

        var vm = await servicio.GetDashboardAsync();

        Assert.NotNull(vm);
        Assert.Equal(0m, vm.Liquidaciones.NetoRealAcreditado);
        Assert.Equal(1, vm.Liquidaciones.Liquidadas);
    }

    // ------------------------------------------------------------------
    // Preguntas / mensajes (Fase 16)
    // ------------------------------------------------------------------

    private static async Task SembrarPreguntaAsync(
        TestDbContextFactory factory, int accountId, MercadoLibreQuestionEstado estado, int? listingId = null)
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreQuestions.Add(new MercadoLibreQuestion
        {
            AccountId = accountId,
            QuestionId = Random.Shared.NextInt64(1, long.MaxValue),
            ListingId = listingId,
            TextoPregunta = "QA",
            Estado = estado
        });
        await ctx.SaveChangesAsync();
    }

    private static async Task SembrarMensajeAsync(
        TestDbContextFactory factory, int accountId, MercadoLibreMessageDireccion direccion, MercadoLibreMessageEstado estado)
    {
        await using var ctx = factory.CreateDbContext();
        ctx.MercadoLibreMessages.Add(new MercadoLibreMessage
        {
            AccountId = accountId,
            MessageId = Guid.NewGuid().ToString("N"),
            Texto = "QA",
            Direccion = direccion,
            Estado = estado
        });
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task Dashboard_cuenta_preguntas_y_mensajes_pendientes()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        await SembrarPreguntaAsync(factory, cuentaId, MercadoLibreQuestionEstado.Pendiente);
        await SembrarPreguntaAsync(factory, cuentaId, MercadoLibreQuestionEstado.Respondida);
        await SembrarMensajeAsync(factory, cuentaId, MercadoLibreMessageDireccion.Entrante, MercadoLibreMessageEstado.Recibido);

        var vm = await servicio.GetDashboardAsync();

        Assert.Equal(1, vm.Preguntas.Pendientes);
        Assert.Equal(1, vm.Preguntas.Respondidas);
        Assert.Equal(2, vm.Preguntas.Total);
        Assert.Equal(1, vm.Mensajes.RecibidosPendientes);
    }

    [Fact]
    public async Task Dashboard_genera_alertas_por_preguntas_y_mensajes_pendientes()
    {
        var (servicio, factory) = BuildServicio();
        var cuentaId = await SembrarCuentaAsync(factory);
        await SembrarConfigAsync(factory, true, cuentaId);

        await SembrarPreguntaAsync(factory, cuentaId, MercadoLibreQuestionEstado.Pendiente);
        await SembrarMensajeAsync(factory, cuentaId, MercadoLibreMessageDireccion.Entrante, MercadoLibreMessageEstado.Recibido);

        var vm = await servicio.GetDashboardAsync();

        Assert.Contains(vm.Alertas, a => a.Titulo == "Preguntas pendientes");
        Assert.Contains(vm.Alertas, a => a.Titulo == "Mensajes sin responder");
    }
}
