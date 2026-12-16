using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Validators;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración directos para VentaService.GuardarDatosTarjetaAsync.
///
/// Antes de esta fase el método no tenía cobertura directa.
/// Estos tests caracterizan el contrato real contra SQLite in-memory.
///
/// Cubre:
/// - TarjetaCredito SinInteres: persiste snapshot con TasaInteres=0, MontoCuota=total/cuotas, MontoTotal=total
/// - TarjetaCredito ConInteres: recalcula vía sistema francés y persiste montos
/// - TarjetaDebito con recargo: suma RecargoAplicado a Venta.Total y persiste snapshot
/// - VentaId inexistente: retorna false sin tocar DB
/// - Segunda llamada con débito+recargo: documenta que el recargo se duplica (bug — Fase 6.3 agrega guard)
/// </summary>
public class VentaServiceGuardarDatosTarjetaTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly VentaService _service;

    private static int _counter = 900;

    public VentaServiceGuardarDatosTarjetaTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        _service = BuildService(_context, mapper);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ── Infraestructura ──────────────────────────────────────────────

    private static VentaService BuildService(AppDbContext ctx, IMapper mapper) =>
        new VentaService(
            ctx,
            mapper,
            NullLogger<VentaService>.Instance,
            null!,   // IAlertaStockService — no usado en GuardarDatosTarjetaAsync
            null!,   // IMovimientoStockService — no usado
            new FinancialCalculationService(),
            null!,   // IVentaValidator — no usado
            null!,   // VentaNumberGenerator — no usado
            null!,   // IPrecioVigenteResolver — no usado
            PermisosCurrentUserService.SinDescuentos(),   // ICurrentUserService — el preview consulta ventas.discount
            null!,   // IValidacionVentaService — no usado
            null!,   // ICajaService — no usado
            null!,   // ICreditoDisponibleService — no usado
            new StubContratoVentaCreditoService(),
            new StubConfiguracionPagoServiceVenta());

    private async Task<Venta> SeedVenta(decimal total = 6_000m, TipoPago tipoPago = TipoPago.TarjetaCredito)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();

        var cliente = new Cliente
        {
            Nombre = "Test",
            Apellido = "T",
            NumeroDocumento = $"T{suffix}",
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal,
            IsDeleted = false
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VT{suffix}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = tipoPago,
            Total = total,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        return venta;
    }

    private async Task<ConfiguracionTarjeta> SeedConfiguracionTarjeta(
        TipoTarjeta tipo,
        TipoCuotaTarjeta? tipoCuota = null,
        decimal? tasa = null,
        string nombre = "Visa Test",
        bool activa = true,
        bool tieneRecargoDebito = false,
        decimal? porcentajeRecargoDebito = null)
    {
        var configPago = new ConfiguracionPago
        {
            TipoPago = tipo == TipoTarjeta.Credito ? TipoPago.TarjetaCredito : TipoPago.TarjetaDebito,
            Nombre = $"Config {nombre}"
        };
        _context.ConfiguracionesPago.Add(configPago);
        await _context.SaveChangesAsync();

        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = configPago.Id,
            NombreTarjeta = nombre,
            TipoTarjeta = tipo,
            Activa = activa,
            PermiteCuotas = tipo == TipoTarjeta.Credito,
            TipoCuota = tipoCuota,
            TasaInteresesMensual = tasa,
            TieneRecargoDebito = tipo == TipoTarjeta.Debito && tieneRecargoDebito,
            PorcentajeRecargoDebito = tipo == TipoTarjeta.Debito && tieneRecargoDebito
                ? porcentajeRecargoDebito
                : null
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();
        return tarjeta;
    }

    private async Task<(ConfiguracionPago Medio, ConfiguracionTarjeta? Tarjeta, ConfiguracionPagoPlan Plan)>
        SeedPlanGlobal(
            TipoPago tipoPago,
            decimal ajustePorcentaje,
            int cantidadCuotas = 1,
            bool planActivo = true,
            ConfiguracionTarjeta? tarjeta = null,
            bool medioActivo = true,
            string? etiqueta = null)
    {
        var medio = tarjeta == null
            ? new ConfiguracionPago
            {
                TipoPago = tipoPago,
                Nombre = $"Medio {tipoPago} {Interlocked.Increment(ref _counter)}",
                Activo = medioActivo,
                IsDeleted = false
            }
            : await _context.ConfiguracionesPago.SingleAsync(c => c.Id == tarjeta.ConfiguracionPagoId);

        if (tarjeta == null)
        {
            _context.ConfiguracionesPago.Add(medio);
            await _context.SaveChangesAsync();
        }

        var plan = new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = medio.Id,
            ConfiguracionTarjetaId = tarjeta?.Id,
            TipoPago = tipoPago,
            CantidadCuotas = cantidadCuotas,
            Activo = planActivo,
            AjustePorcentaje = ajustePorcentaje,
            Etiqueta = etiqueta,
            IsDeleted = false
        };
        _context.ConfiguracionPagoPlanes.Add(plan);
        await _context.SaveChangesAsync();
        return (medio, tarjeta, plan);
    }

    // ── Tests ────────────────────────────────────────────────────────

    // -------------------------------------------------------------------------
    // 1. Crédito SinInteres: snapshot persiste con TasaInteres=0, MontoCuota=total/cuotas
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarDatosTarjeta_TarjetaCreditoSinInteres_PersisteSnapshot()
    {
        var venta = await SeedVenta(total: 6_000m);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito, TipoCuotaTarjeta.SinInteres, nombre: "Visa SinInteres");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 6,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(tarjeta.Id, datos.ConfiguracionTarjetaId);
        Assert.Equal(tarjeta.NombreTarjeta, datos.NombreTarjeta);
        Assert.Equal(TipoTarjeta.Credito, datos.TipoTarjeta);
        Assert.Equal(6, datos.CantidadCuotas);
        Assert.Equal(TipoCuotaTarjeta.SinInteres, datos.TipoCuota);
        Assert.Equal(0m, datos.TasaInteres);
        Assert.Equal(1_000m, datos.MontoCuota);       // 6000 / 6
        Assert.Equal(6_000m, datos.MontoTotalConInteres);
    }

    // -------------------------------------------------------------------------
    // 2. Crédito ConInteres: recalcula con sistema francés y persiste montos
    //    PMT(12.000, 10% mensual, 6 cuotas) ≈ 2.755,29
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarDatosTarjeta_TarjetaCreditoConInteres_PersisteSistemaFrances()
    {
        var venta = await SeedVenta(total: 12_000m);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito, TipoCuotaTarjeta.ConInteres, tasa: 10m, nombre: "Visa ConInteres");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 6,
            TipoCuota = TipoCuotaTarjeta.ConInteres
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(10m, datos.TasaInteres);
        Assert.NotNull(datos.MontoCuota);
        Assert.NotNull(datos.MontoTotalConInteres);
        // Tolerancia ±1 por precisión double→decimal en Math.Pow (mismo criterio que CalcularCuotasTarjetaTests)
        Assert.InRange(datos.MontoCuota!.Value, 2_754m, 2_757m);
        // MontoTotal es exactamente MontoCuota * cuotas
        Assert.Equal(datos.MontoCuota.Value * 6, datos.MontoTotalConInteres!.Value);
        Assert.True(datos.MontoTotalConInteres.Value > 12_000m);
    }

    // -------------------------------------------------------------------------
    // 3. Débito con recargo: Venta.Total se incrementa y RecargoAplicado queda en snapshot
    // -------------------------------------------------------------------------

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaDebitoConRecargo_SumaRecargoAVentaTotal()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaDebito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Debito,
            nombre: "Maestro Debito",
            tieneRecargoDebito: true,
            porcentajeRecargoDebito: 5m);

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = "Maestro Débito",
            TipoTarjeta = TipoTarjeta.Debito,
            RecargoAplicado = 999m
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);

        var ventaActualizada = await _context.Ventas
            .AsNoTracking()
            .SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(10_500m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(tarjeta.Id, datos.ConfiguracionTarjetaId);
        Assert.Equal(tarjeta.NombreTarjeta, datos.NombreTarjeta);
        Assert.Equal(500m, datos.RecargoAplicado);
        Assert.Equal(TipoTarjeta.Debito, datos.TipoTarjeta);
    }

    // -------------------------------------------------------------------------
    // 4. VentaId inexistente → retorna false, sin registros en DatosTarjeta
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarDatosTarjeta_VentaInexistente_RetornaFalse()
    {
        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito
        };

        var result = await _service.GuardarDatosTarjetaAsync(int.MaxValue, vm);

        Assert.False(result);
        var count = await _context.DatosTarjeta.CountAsync();
        Assert.Equal(0, count);
    }

    // -------------------------------------------------------------------------
    // 5. Segunda llamada con débito+recargo: el guard retorna false y no duplica Total.
    //    Fase 6.3 corrigió el bug confirmado en Fase 6.2.
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarDatosTarjeta_SegundaLlamada_NoDuplicaRecargoYRetornaFalse()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaDebito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Debito,
            nombre: "Maestro Debito",
            tieneRecargoDebito: true,
            porcentajeRecargoDebito: 5m);

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = "Maestro Débito",
            TipoTarjeta = TipoTarjeta.Debito,
            RecargoAplicado = 999m
        };

        var primera = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);
        var segunda = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(primera);
        Assert.False(segunda);

        var ventaActualizada = await _context.Ventas
            .AsNoTracking()
            .SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(10_500m, ventaActualizada.Total);

        var countDatos = await _context.DatosTarjeta.CountAsync(d => d.VentaId == venta.Id);
        Assert.Equal(1, countDatos);
    }

    // -------------------------------------------------------------------------
    // 6. Segunda llamada con crédito: el guard también bloquea el reemplazo de snapshot.
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarDatosTarjeta_SegundaLlamadaCredito_NoReemplazaSnapshotYRetornaFalse()
    {
        var venta = await SeedVenta(total: 6_000m);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito, TipoCuotaTarjeta.SinInteres, nombre: "Visa Guard");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 6,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };

        var primera = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        // Segunda llamada con cantidad de cuotas distinta — no debe reemplazar el snapshot.
        var vmSegunda = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 3,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };
        var segunda = await _service.GuardarDatosTarjetaAsync(venta.Id, vmSegunda);

        Assert.True(primera);
        Assert.False(segunda);

        // El snapshot original (6 cuotas) se conserva.
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(6, datos.CantidadCuotas);
        Assert.Equal(1_000m, datos.MontoCuota);  // 6000 / 6
    }

    [Fact]
    public async Task GuardarDatosTarjeta_TarjetaInactiva_NoGuardaDatos()
    {
        var venta = await SeedVenta(total: 6_000m);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito,
            TipoCuotaTarjeta.SinInteres,
            nombre: "Visa Inactiva",
            activa: false);

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 6,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no esta disponible", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await _context.DatosTarjeta.CountAsync(d => d.VentaId == venta.Id));
    }

    // ── Infraestructura para tests de plan ─────────────────────────────

    private static int _productoCounter = 700;

    private async Task<(Producto Producto, ProductoCondicionPago Condicion, ProductoCondicionPagoPlan Plan)>
        SeedPlan(TipoPago tipoPago, bool activo = true, bool isDeleted = false)
    {
        var suffix = Interlocked.Increment(ref _productoCounter).ToString();

        var categoria = new Categoria { Codigo = $"CAT{suffix}", Nombre = $"Cat {suffix}" };
        var marca = new Marca { Codigo = $"MRC{suffix}", Nombre = $"Marca {suffix}" };
        var producto = new Producto
        {
            Codigo = $"PROD{suffix}",
            Nombre = $"Producto {suffix}",
            Categoria = categoria,
            Marca = marca,
            PrecioVenta = 1000m,
            PrecioCompra = 500m,
            StockActual = 1m,
            IsDeleted = false
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();

        var condicion = new ProductoCondicionPago
        {
            ProductoId = producto.Id,
            TipoPago = tipoPago,
            Activo = true,
            IsDeleted = false
        };
        _context.ProductoCondicionesPago.Add(condicion);
        await _context.SaveChangesAsync();

        var plan = new ProductoCondicionPagoPlan
        {
            ProductoCondicionPagoId = condicion.Id,
            CantidadCuotas = 3,
            Activo = activo,
            AjustePorcentaje = 4m,
            IsDeleted = isDeleted
        };
        _context.ProductoCondicionPagoPlanes.Add(plan);
        await _context.SaveChangesAsync();

        return (producto, condicion, plan);
    }

    // ── Tests de plan (Fase 15.7.B) ────────────────────────────────────

    [Fact]
    public async Task GuardarDatosTarjeta_SinPlan_SigueFuncionandoIgualQueAntes()
    {
        var venta = await SeedVenta(total: 6_000m);
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Credito, TipoCuotaTarjeta.SinInteres, nombre: "Visa SinPlan");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 3,
            ProductoCondicionPagoPlanId = null
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Null(datos.ProductoCondicionPagoPlanId);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaCredito_ConPlanActivo_PersistePlanId()
    {
        var venta = await SeedVenta(total: 6_000m, tipoPago: TipoPago.TarjetaCredito);
        var (_, _, plan) = await SeedPlan(TipoPago.TarjetaCredito);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(plan.Id, datos.ProductoCondicionPagoPlanId);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaDebito_ConPlanActivo_PersistePlanId()
    {
        var venta = await SeedVenta(total: 5_000m, tipoPago: TipoPago.TarjetaDebito);
        var (_, _, plan) = await SeedPlan(TipoPago.TarjetaDebito);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Maestro",
            TipoTarjeta = TipoTarjeta.Debito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(plan.Id, datos.ProductoCondicionPagoPlanId);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_MercadoPago_ConPlanActivo_PersistePlanId()
    {
        var venta = await SeedVenta(total: 3_000m, tipoPago: TipoPago.MercadoPago);
        var (_, _, plan) = await SeedPlan(TipoPago.MercadoPago);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(plan.Id, datos.ProductoCondicionPagoPlanId);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanInactivo_Rechaza()
    {
        var venta = await SeedVenta(total: 6_000m, tipoPago: TipoPago.TarjetaCredito);
        var (_, _, plan) = await SeedPlan(TipoPago.TarjetaCredito, activo: false);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no está disponible", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanEliminadoLogicamente_Rechaza()
    {
        var venta = await SeedVenta(total: 6_000m, tipoPago: TipoPago.TarjetaCredito);
        var (_, _, plan) = await SeedPlan(TipoPago.TarjetaCredito, activo: true, isDeleted: true);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no existe", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanDeTipoPagoIncorrecto_Rechaza()
    {
        // Plan configurado para TarjetaDebito, pero la venta es TarjetaCredito
        var venta = await SeedVenta(total: 6_000m, tipoPago: TipoPago.TarjetaCredito);
        var (_, _, plan) = await SeedPlan(TipoPago.TarjetaDebito);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no corresponde al medio de pago", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanDeMedioNoTarjeta_Rechaza()
    {
        // Plan configurado para Efectivo — no es un medio válido para planes de tarjeta
        var venta = await SeedVenta(total: 6_000m, tipoPago: TipoPago.Efectivo);
        var (_, _, plan) = await SeedPlan(TipoPago.Efectivo);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Efectivo",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no corresponde a un medio de pago de tarjeta", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ── Tests de cálculo real de ajuste por plan (Fase 15.8.B) ────────────────

    private async Task<ProductoCondicionPagoPlan> SeedPlanConAjuste(TipoPago tipoPago, decimal ajustePorcentaje)
    {
        var (_, _, plan) = await SeedPlan(tipoPago);

        // SeedPlan crea el plan con AjustePorcentaje=4. Reemplazamos con el valor pedido.
        var planTracked = await _context.ProductoCondicionPagoPlanes.FindAsync(plan.Id);
        planTracked!.AjustePorcentaje = ajustePorcentaje;
        await _context.SaveChangesAsync();
        return planTracked;
    }

    [Fact]
    public async Task GuardarDatosTarjeta_SinPlan_TotalNoSeModifica()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = null
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(10_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Null(datos.PorcentajeAjustePlanAplicado);
        Assert.Null(datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_PlanCeroPorCiento_TotalNoSeModifica()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 0m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(10_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(0m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(0m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_PlanRecargo10Pct_AumentaTotalCorrectamente()
    {
        // 10% de 10.000 = 1.000 → total = 11.000
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 10m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(10m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(1_000m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_PlanDescuento10Pct_ReduceTotalCorrectamente()
    {
        // -10% de 10.000 = -1.000 → total = 9.000
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: -10m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(9_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(-10m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(-1_000m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_TarjetaCredito_PlanAplicaAjuste()
    {
        // TarjetaCredito con plan +5% sobre 8.000 = 400 → total = 8.400
        var venta = await SeedVenta(total: 8_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 5m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mastercard",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(8_400m, ventaActualizada.Total);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_TarjetaDebito_PlanAplicaAjuste()
    {
        // TarjetaDebito con plan +4% sobre 5.000 = 200 → total = 5.200
        var venta = await SeedVenta(total: 5_000m, tipoPago: TipoPago.TarjetaDebito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaDebito, ajustePorcentaje: 4m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Maestro",
            TipoTarjeta = TipoTarjeta.Debito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(5_200m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(4m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(200m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaDebito_RecargoYPlan_AplicaAmbosAjustes()
    {
        // Debito: 5% recargo de tarjeta sobre 10.000 = 500 → subtotal 10.500
        // Plan: +10% sobre 10.500 = 1.050 → total final = 11.550
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaDebito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Debito,
            nombre: "Maestro Recargo+Plan",
            tieneRecargoDebito: true,
            porcentajeRecargoDebito: 5m);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaDebito, ajustePorcentaje: 10m);

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Debito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_550m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(500m, datos.RecargoAplicado);
        Assert.Equal(10m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(1_050m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_MercadoPago_PlanAplicaAjuste()
    {
        // MercadoPago con plan +8% sobre 3.000 = 240 → total = 3.240
        var venta = await SeedVenta(total: 3_000m, tipoPago: TipoPago.MercadoPago);
        var plan = await SeedPlanConAjuste(TipoPago.MercadoPago, ajustePorcentaje: 8m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(3_240m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(8m, datos.PorcentajeAjustePlanAplicado);
        Assert.Equal(240m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_Efectivo_SinPlan_TotalNoSeModifica()
    {
        // Efectivo sin plan — GuardarDatosAdicionales no llama a GuardarDatosTarjetaAsync,
        // pero el método en sí no debe modificar el total.
        var venta = await SeedVenta(total: 7_000m, tipoPago: TipoPago.Efectivo);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Efectivo",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = null
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(7_000m, ventaActualizada.Total);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanActivo_SnapshotPorcentajeGuardadoCorrectamente()
    {
        var venta = await SeedVenta(total: 12_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 15m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(15m, datos.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanActivo_SnapshotMontoGuardadoCorrectamente()
    {
        // 15% de 12.000 = 1.800
        var venta = await SeedVenta(total: 12_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 15m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(1_800m, datos.MontoAjustePlanAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanActivo_TotalYaAjustadoDisponibleParaCaja()
    {
        // Verifica que venta.Total queda modificado antes del SaveChanges,
        // lo que CajaService recibirá en ConfirmarVentaAsync.
        // 10% de 5.000 = 500 → total = 5.500
        var venta = await SeedVenta(total: 5_000m, tipoPago: TipoPago.TarjetaCredito);
        var plan = await SeedPlanConAjuste(TipoPago.TarjetaCredito, ajustePorcentaje: 10m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ProductoCondicionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(5_500m, ventaActualizada.Total);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task CalcularTotalesPreviewConPagoGlobal_Recargo10_AplicaSobreTotalBase()
    {
        var producto = await SeedProductoSimple("PG-PREV-REC");
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 10m, cantidadCuotas: 3, etiqueta: "3 cuotas +10");

        var result = await _service.CalcularTotalesPreviewConPagoGlobalAsync(
            new List<TheBuryProject.ViewModels.Requests.DetalleCalculoVentaRequest>
            {
                new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 1_000m }
            },
            descuentoGeneral: 0m,
            descuentoEsPorcentaje: false,
            TipoPago.MercadoPago,
            configuracionTarjetaId: null,
            configuracionPagoPlanId: plan.Id);

        Assert.Equal(1_100m, result.Total);
        Assert.Equal(100m, result.AjustePagoGlobalAplicado);
        Assert.Equal(10m, result.PorcentajeAjustePagoGlobalAplicado);
        Assert.Equal(3, result.CantidadCuotasPagoGlobal);
        Assert.Equal(366.67m, result.ValorCuotaPagoGlobal);
        Assert.Equal("3 cuotas +10", result.NombrePlanPagoGlobal);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task CalcularTotalesPreviewConPagoGlobal_IgnoraPlanProductoLegacy()
    {
        var producto = await SeedProductoSimple("PG-PREV-LEG");
        var (_, _, planGlobal) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 10m, cantidadCuotas: 3);
        var planLegacy = await SeedPlanConAjuste(TipoPago.MercadoPago, ajustePorcentaje: 50m);

        var result = await _service.CalcularTotalesPreviewConPagoGlobalAsync(
            new List<TheBuryProject.ViewModels.Requests.DetalleCalculoVentaRequest>
            {
                new()
                {
                    ProductoId = producto.Id,
                    Cantidad = 1,
                    PrecioUnitario = 1_000m,
                    TipoPago = TipoPago.MercadoPago,
                    ProductoCondicionPagoPlanId = planLegacy.Id
                }
            },
            descuentoGeneral: 0m,
            descuentoEsPorcentaje: false,
            TipoPago.MercadoPago,
            configuracionTarjetaId: null,
            configuracionPagoPlanId: planGlobal.Id);

        Assert.Equal(1_100m, result.Total);
        Assert.Equal(100m, result.AjustePagoGlobalAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task CalcularTotalesPreviewConPagoGlobal_Descuento10_AplicaSobreTotalBase()
    {
        var producto = await SeedProductoSimple("PG-PREV-DES");
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: -10m);

        var result = await _service.CalcularTotalesPreviewConPagoGlobalAsync(
            new List<TheBuryProject.ViewModels.Requests.DetalleCalculoVentaRequest>
            {
                new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 1_000m }
            },
            descuentoGeneral: 0m,
            descuentoEsPorcentaje: false,
            TipoPago.MercadoPago,
            configuracionTarjetaId: null,
            configuracionPagoPlanId: plan.Id);

        Assert.Equal(900m, result.Total);
        Assert.Equal(-100m, result.AjustePagoGlobalAplicado);
        Assert.Equal(-10m, result.PorcentajeAjustePagoGlobalAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanGlobalIgnoraPlanProductoLegacyInactivo()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var (_, _, planGlobal) = await SeedPlanGlobal(TipoPago.TarjetaCredito, ajustePorcentaje: 10m, cantidadCuotas: 2);
        var (_, _, planLegacyInactivo) = await SeedPlan(TipoPago.TarjetaCredito, activo: false);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            ConfiguracionPagoPlanId = planGlobal.Id,
            ProductoCondicionPagoPlanId = planLegacyInactivo.Id
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(planGlobal.Id, datos.ConfiguracionPagoPlanId);
        Assert.Null(datos.ProductoCondicionPagoPlanId);
        Assert.Null(datos.PorcentajeAjustePlanAplicado);
        Assert.Null(datos.MontoAjustePlanAplicado);
        Assert.Equal(10m, datos.PorcentajeAjustePagoAplicado);
        Assert.Equal(1_000m, datos.MontoAjustePagoAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanGlobalRecargo10_GuardaTotalYSnapshotGlobalSinLegacy()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.MercadoPago);
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 10m, cantidadCuotas: 2, etiqueta: "MP 2 cuotas");

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ConfiguracionPagoPlanId = plan.Id
        };

        await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);

        Assert.Equal(11_000m, ventaActualizada.Total);
        Assert.Equal(plan.Id, datos.ConfiguracionPagoPlanId);
        Assert.Equal(TipoTarjeta.Debito, datos.TipoTarjeta);
        Assert.NotEqual(TipoTarjeta.Credito, datos.TipoTarjeta);
        Assert.Equal(2, datos.CantidadCuotas);
        Assert.Equal(10m, datos.PorcentajeAjustePagoAplicado);
        Assert.Equal(1_000m, datos.MontoAjustePagoAplicado);
        Assert.Equal(5_500m, datos.MontoCuota);
        Assert.Equal("MP 2 cuotas", datos.NombrePlanPagoSnapshot);
        Assert.Null(datos.ProductoCondicionPagoPlanId);
        Assert.Null(datos.PorcentajeAjustePlanAplicado);
        Assert.Null(datos.MontoAjustePlanAplicado);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaDebitoConPlanGlobal_NoAplicaRecargoLegacy()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaDebito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Debito,
            nombre: "Maestro Debito Global",
            tieneRecargoDebito: true,
            porcentajeRecargoDebito: 5m);
        var (_, _, plan) = await SeedPlanGlobal(
            TipoPago.TarjetaDebito,
            ajustePorcentaje: 10m,
            cantidadCuotas: 2,
            tarjeta: tarjeta,
            etiqueta: "Debito global +10");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Debito,
            ConfiguracionPagoPlanId = plan.Id,
            RecargoAplicado = 999m
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_000m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(tarjeta.Id, datos.ConfiguracionTarjetaId);
        Assert.Equal(plan.Id, datos.ConfiguracionPagoPlanId);
        Assert.Null(datos.RecargoAplicado);
        Assert.Equal(10m, datos.PorcentajeAjustePagoAplicado);
        Assert.Equal(1_000m, datos.MontoAjustePagoAplicado);
        Assert.Equal(2, datos.CantidadCuotas);
        Assert.Equal(5_500m, datos.MontoCuota);
        Assert.Equal(11_000m, datos.MontoTotalConInteres);
        Assert.Equal("Debito global +10", datos.NombrePlanPagoSnapshot);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_TarjetaCreditoConPlanGlobal_AplicaSoloPlanGlobal()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito,
            TipoCuotaTarjeta.SinInteres,
            nombre: "Visa Global");
        var (_, _, plan) = await SeedPlanGlobal(
            TipoPago.TarjetaCredito,
            ajustePorcentaje: 12m,
            cantidadCuotas: 3,
            tarjeta: tarjeta,
            etiqueta: "Visa 3 +12");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            ConfiguracionPagoPlanId = plan.Id,
            CantidadCuotas = 3
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_200m, ventaActualizada.Total);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal(tarjeta.Id, datos.ConfiguracionTarjetaId);
        Assert.Equal(plan.Id, datos.ConfiguracionPagoPlanId);
        Assert.Null(datos.RecargoAplicado);
        Assert.Equal(12m, datos.PorcentajeAjustePagoAplicado);
        Assert.Equal(1_200m, datos.MontoAjustePagoAplicado);
        Assert.Equal(3, datos.CantidadCuotas);
        Assert.Equal(3_733.33m, datos.MontoCuota);
        Assert.Equal(11_200m, datos.MontoTotalConInteres);
        Assert.Equal("Visa 3 +12", datos.NombrePlanPagoSnapshot);
    }

    // O-1: tarjeta «con interés» sin tasa mensual cuyo recargo sale de sus planes. El plan global ya define recargo, total y cuota
    // (AplicarAjustePagoGlobal); exigir además la tasa impedía guardar los datos de tarjeta y la venta no se confirmaba.
    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_CreditoConInteresSinTasa_ConPlanGlobal_AplicaElPlanSinInventarTasa_O1()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Credito, TipoCuotaTarjeta.ConInteres, tasa: null, nombre: "Tarjeta Planes");
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.TarjetaCredito, ajustePorcentaje: 12m, cantidadCuotas: 3, tarjeta: tarjeta, etiqueta: "3 cuotas +12");

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id, NombreTarjeta = tarjeta.NombreTarjeta, TipoTarjeta = TipoTarjeta.Credito,
            ConfiguracionPagoPlanId = plan.Id, CantidadCuotas = 3
        });

        Assert.True(result);
        Assert.Equal(11_200m, (await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id)).Total);
        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal((plan.Id, 3, TipoCuotaTarjeta.ConInteres), (datos.ConfiguracionPagoPlanId, datos.CantidadCuotas, datos.TipoCuota));
        Assert.Equal((12m, 1_200m, 3_733.33m, 11_200m), (datos.PorcentajeAjustePagoAplicado, datos.MontoAjustePagoAplicado, datos.MontoCuota, datos.MontoTotalConInteres));
        Assert.Null(datos.TasaInteres);
    }

    // Sin plan, la tasa sigue siendo la única fuente de la cuota: no se inventa y se exige.
    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_CreditoConInteresSinTasa_SinPlan_SigueExigiendoLaTasa_O1()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Credito, TipoCuotaTarjeta.ConInteres, tasa: null, nombre: "Tarjeta Sin Tasa");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id, NombreTarjeta = tarjeta.NombreTarjeta, TipoTarjeta = TipoTarjeta.Credito, CantidadCuotas = 3
        }));

        Assert.Equal("La tarjeta con interés no tiene tasa configurada", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.False(await _context.DatosTarjeta.AnyAsync(d => d.VentaId == venta.Id));
        Assert.Equal(10_000m, (await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id)).Total);
    }

    // Con tasa y plan, el resultado no cambia: el plan define el importe y la tasa queda como dato informativo.
    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_CreditoConInteresConTasa_ConPlanGlobal_ElPlanDefineElImporteYLaTasaQuedaComoDato_O1()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Credito, TipoCuotaTarjeta.ConInteres, tasa: 4m, nombre: "Tarjeta Con Tasa");
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.TarjetaCredito, ajustePorcentaje: 12m, cantidadCuotas: 3, tarjeta: tarjeta);

        Assert.True(await _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id, NombreTarjeta = tarjeta.NombreTarjeta, TipoTarjeta = TipoTarjeta.Credito,
            ConfiguracionPagoPlanId = plan.Id, CantidadCuotas = 3
        }));

        Assert.Equal(11_200m, (await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id)).Total);
        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal((4m, 3_733.33m, 11_200m), (datos.TasaInteres, datos.MontoCuota, datos.MontoTotalConInteres));
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanGlobalInactivo_Rechaza()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.MercadoPago);
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 10m, planActivo: false);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ConfiguracionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no esta disponible", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanGlobalDeOtroTipoPago_Rechaza()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.MercadoPago);
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.TarjetaCredito, ajustePorcentaje: 10m);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ConfiguracionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("no corresponde al medio de pago", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_PlanGlobalDeTarjetaInactiva_Rechaza()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.TarjetaCredito);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito,
            TipoCuotaTarjeta.SinInteres,
            nombre: "Visa Global Inactiva",
            activa: false);
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.TarjetaCredito, ajustePorcentaje: 10m, tarjeta: tarjeta);

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            ConfiguracionPagoPlanId = plan.Id
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GuardarDatosTarjetaAsync(venta.Id, vm));

        Assert.Contains("tarjeta", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await _context.DatosTarjeta.CountAsync(d => d.VentaId == venta.Id));
    }

    [Fact]
    public async Task GuardarDatosTarjeta_TipoPagoSinPlanGlobalCuandoNoCorresponde_PermiteVenta()
    {
        var venta = await SeedVenta(total: 7_000m, tipoPago: TipoPago.Efectivo);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Efectivo",
            TipoTarjeta = TipoTarjeta.Credito
        };

        var result = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(result);
        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(7_000m, ventaActualizada.Total);
    }

    // ── Tests de idempotencia — Fase 6.3 ──────────────────────────────

    /// <summary>
    /// Fase 6.3 — Idempotencia con plan global.
    /// Verifica que una segunda llamada a GuardarDatosTarjetaAsync con plan global:
    ///   - retorna false;
    ///   - deja exactamente un DatosTarjeta;
    ///   - no duplica Venta.Total;
    ///   - ProductoCondicionPagoPlanId permanece null (flujo global, no legacy).
    /// </summary>
    [Fact]
    [Trait("Category", "PagosAbm")]
    public async Task GuardarDatosTarjeta_SegundaLlamadaConPlanGlobal_NoDuplicaTotalYMantieneSinLegacy()
    {
        var venta = await SeedVenta(total: 10_000m, tipoPago: TipoPago.MercadoPago);
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 10m, cantidadCuotas: 2);

        var vm = new DatosTarjetaViewModel
        {
            NombreTarjeta = "Mercado Pago",
            TipoTarjeta = TipoTarjeta.Debito,
            ConfiguracionPagoPlanId = plan.Id
        };

        var primera = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);
        var segunda = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(primera);
        Assert.False(segunda);

        // Total queda en 11.000 (10% sobre 10.000), no en 12.100 (10% compuesto dos veces).
        var ventaActualizada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(11_000m, ventaActualizada.Total);

        var countDatos = await _context.DatosTarjeta.CountAsync(d => d.VentaId == venta.Id);
        Assert.Equal(1, countDatos);

        var datos = await _context.DatosTarjeta.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Null(datos.ProductoCondicionPagoPlanId);
        Assert.Equal(10m, datos.PorcentajeAjustePagoAplicado);
        Assert.Equal(1_000m, datos.MontoAjustePagoAplicado);
    }

    private async Task<Producto> SeedProductoSimple(string codigo)
    {
        var categoria = new Categoria { Codigo = $"CAT-{codigo}", Nombre = $"Categoria {codigo}" };
        var marca = new Marca { Codigo = $"MRC-{codigo}", Nombre = $"Marca {codigo}" };
        var producto = new Producto
        {
            Codigo = codigo,
            Nombre = $"Producto {codigo}",
            Categoria = categoria,
            Marca = marca,
            PrecioVenta = 1_000m,
            PrecioCompra = 500m,
            StockActual = 10m,
            IsDeleted = false
        };

        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    // ── Tests de índice único — Fase 6.4 ──────────────────────────────

    /// <summary>
    /// Fase 6.4 — Verifica que la restricción única sobre DatosTarjeta.VentaId está activa en BD.
    /// Inserta dos DatosTarjeta para la misma Venta usando dos contextos distintos (bypass del
    /// change tracker) y confirma que el segundo SaveChanges lanza DbUpdateException.
    /// </summary>
    [Fact]
    public async Task DatosTarjeta_IndiceUnico_VentaId_RechazaSegundoRegistroEnBD()
    {
        var venta = await SeedVenta(total: 5_000m);

        _context.DatosTarjeta.Add(new DatosTarjeta
        {
            VentaId = venta.Id,
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito
        });
        await _context.SaveChangesAsync();

        // Segundo contexto sobre la misma conexión SQLite para bypassear el change tracker.
        // El change tracker del primer contexto conoce la relación WithOne y podría
        // interceptar el segundo Add antes de llegar a la BD.
        var opts2 = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        await using var ctx2 = new AppDbContext(opts2);

        ctx2.DatosTarjeta.Add(new DatosTarjeta
        {
            VentaId = venta.Id,
            NombreTarjeta = "Mastercard",
            TipoTarjeta = TipoTarjeta.Credito
        });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => ctx2.SaveChangesAsync());
    }

    /// <summary>
    /// Fase 6.4 — GuardarDatosTarjetaAsync sigue retornando false en segunda llamada
    /// (guard de servicio actúa antes de que la restricción de BD sea necesaria).
    /// </summary>
    [Fact]
    public async Task DatosTarjeta_GuardarDatosTarjetaAsync_SegundaLlamada_SigueRetornandoFalse()
    {
        var venta = await SeedVenta(total: 6_000m);
        var tarjeta = await SeedConfiguracionTarjeta(
            TipoTarjeta.Credito, TipoCuotaTarjeta.SinInteres, nombre: "Visa Fase64");

        var vm = new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id,
            NombreTarjeta = tarjeta.NombreTarjeta,
            TipoTarjeta = TipoTarjeta.Credito,
            CantidadCuotas = 3,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };

        var primera = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);
        var segunda = await _service.GuardarDatosTarjetaAsync(venta.Id, vm);

        Assert.True(primera);
        Assert.False(segunda);
        Assert.Equal(1, await _context.DatosTarjeta.CountAsync(d => d.VentaId == venta.Id));
    }

    // -------------------------------------------------------------------------
    // H5-I: el recargo del medio de pago se discrimina con IVA en la venta (Subtotal + IVA == Total).
    // -------------------------------------------------------------------------

    private async Task<Venta> SeedVentaWizardAsync(decimal totalItems = 12_752m)
    {
        var venta = await SeedVenta(total: totalItems, tipoPago: TipoPago.TarjetaDebito);
        var l1 = Unit.RecargoMedioPagoIvaTests.Linea(totalItems - 4_752m, 21m);
        var l2 = Unit.RecargoMedioPagoIvaTests.Linea(4_752m, 10.5m);
        l1.VentaId = l2.VentaId = venta.Id;
        l1.ProductoId = l2.ProductoId = 0;
        var cat = new Categoria { Codigo = "C" + venta.Id, Nombre = "C" + venta.Id, Activo = true };
        var marca = new Marca { Codigo = "M" + venta.Id, Nombre = "M" + venta.Id, Activo = true };
        _context.Categorias.Add(cat); _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();
        foreach (var d in new[] { l1, l2 })
        {
            var p = new Producto { Codigo = Guid.NewGuid().ToString("N")[..8], Nombre = "P", CategoriaId = cat.Id, MarcaId = marca.Id, PrecioCompra = 1m, PrecioVenta = d.PrecioUnitario, PorcentajeIVA = d.PorcentajeIVA, Activo = true };
            _context.Productos.Add(p);
            await _context.SaveChangesAsync();
            d.ProductoId = p.Id;
            _context.VentaDetalles.Add(d);
        }
        venta.Subtotal = l1.SubtotalFinalNeto + l2.SubtotalFinalNeto;
        venta.IVA = l1.SubtotalFinalIVA + l2.SubtotalFinalIVA;
        await _context.SaveChangesAsync();
        return venta;
    }

    [Fact]
    public async Task GuardarDatosTarjeta_DebitoConRecargo_DiscriminaElRecargoConIvaYCierraContraTotal()
    {
        var venta = await SeedVentaWizardAsync();
        var ivaItems = venta.IVA;
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Debito, nombre: "Debito 3", tieneRecargoDebito: true, porcentajeRecargoDebito: 3m);

        var ok = await _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id, NombreTarjeta = tarjeta.NombreTarjeta, TipoTarjeta = TipoTarjeta.Debito
        });

        Assert.True(ok);
        _context.ChangeTracker.Clear();
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(13_134m, guardada.Total);                      // total que paga el cliente: sin cambios
        Assert.Equal(13_134m, guardada.Subtotal + guardada.IVA);    // el recargo (382) lleva su IVA
        Assert.True(guardada.IVA > ivaItems);                       // el IVA subió respecto de los ítems solos
    }

    [Fact]
    public async Task GuardarDatosTarjeta_PlanGlobalConInteres_DiscriminaElRecargoYCierraContraTotal()
    {
        var venta = await SeedVentaWizardAsync();
        venta.TipoPago = TipoPago.MercadoPago;
        await _context.SaveChangesAsync();
        var (_, _, plan) = await SeedPlanGlobal(TipoPago.MercadoPago, ajustePorcentaje: 12m, cantidadCuotas: 6);

        var ok = await _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            CantidadCuotas = 6, ConfiguracionPagoPlanId = plan.Id
        });

        Assert.True(ok);
        _context.ChangeTracker.Clear();
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(14_282m, guardada.Total);                       // 12.752 + 12 % (1.530,24) truncado a pesos
        Assert.Equal(guardada.Total, guardada.Subtotal + guardada.IVA);
    }

    [Fact]
    public async Task GuardarDatosTarjeta_DebitoSinRecargo_NoAlteraSubtotalNiIva()
    {
        var venta = await SeedVentaWizardAsync();
        var antes = (venta.Subtotal, venta.IVA);
        var tarjeta = await SeedConfiguracionTarjeta(TipoTarjeta.Debito, nombre: "Debito 0");

        await _service.GuardarDatosTarjetaAsync(venta.Id, new DatosTarjetaViewModel
        {
            ConfiguracionTarjetaId = tarjeta.Id, NombreTarjeta = tarjeta.NombreTarjeta, TipoTarjeta = TipoTarjeta.Debito
        });

        _context.ChangeTracker.Clear();
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal(12_752m, guardada.Total);
        Assert.Equal(antes, (guardada.Subtotal, guardada.IVA));
    }
}
