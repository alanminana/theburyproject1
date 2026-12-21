using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Las cotizaciones se rigen por el día argentino, como las cuotas: la que «vence el 21» sirve hasta las 23:59 del 21 y vence a las 00:00
/// del 22. Antes se comparaba contra la hora UTC y dejaba de servir a las 21:00 del 20. El mismo día se usa al convertir, en la corrida
/// automática, en lo que se muestra, en el filtro por fecha y en el número.
/// </summary>
public sealed class CotizacionHoraArgentinaTests : IDisposable
{
    private static readonly DateTime Vence = new(2026, 12, 21);

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly Producto _producto;
    private readonly Cliente _cliente;

    public CotizacionHoraArgentinaTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = NuevoContexto();
        _context.Database.EnsureCreated();

        var categoria = new Categoria { Codigo = "CAT-HA", Nombre = "Categoría" };
        var marca = new Marca { Codigo = "MAR-HA", Nombre = "Marca" };
        _context.AddRange(categoria, marca);
        _context.SaveChanges();
        _producto = new Producto
        {
            Codigo = "P-HA", Nombre = "Producto", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioCompra = 50m, PrecioVenta = 100m,
            StockActual = 10m, Activo = true
        };
        _cliente = new Cliente { TipoDocumento = "DNI", NumeroDocumento = "30111222", Apellido = "Hora", Nombre = "Argentina", Activo = true };
        _context.AddRange(_producto, _cliente);
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    /// <summary>Hora argentina y si a esa hora ya venció la que vence el 21/12.</summary>
    public static TheoryData<string, bool> Momentos => new()
    {
        { "2026-12-20T20:59", false },
        { "2026-12-20T21:00", false }, // 00:00 del 21 en UTC: después de esta hora dejaba de servir
        { "2026-12-20T21:01", false },
        { "2026-12-20T23:59", false },
        { "2026-12-21T00:00", false }, // hora de la corrida automática
        { "2026-12-21T20:59", false },
        { "2026-12-21T21:00", false },
        { "2026-12-21T23:59", false },
        { "2026-12-22T00:00", true }
    };

    [Theory]
    [MemberData(nameof(Momentos))]
    public async Task Convertir_SirveTodoElDiaDelVencimiento(string hora, bool vencida)
    {
        var id = await GuardarAsync("COT-CONV", Vence);

        var previa = await Conversion(hora).PreviewConversionAsync(id);
        Assert.Equal((!vencida, vencida), (previa.Convertible, previa.CotizacionVencida));

        var resultado = await Conversion(hora).ConvertirAVentaAsync(
            id, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, "vendedor");
        Assert.Equal(!vencida, resultado.Exitoso);
        Assert.Equal(vencida ? 0 : 1, await _context.Ventas.CountAsync());
    }

    [Theory]
    [MemberData(nameof(Momentos))]
    public async Task CorridaAutomatica_VenceSoloLasQueTerminaronSuDia(string hora, bool vencida)
    {
        var id = await GuardarAsync("COT-CORRIDA", Vence);
        var reloj = Reloj(hora);
        await using var servicios = new ServiceCollection().AddScoped<ICotizacionService>(_ => Servicio(hora)).BuildServiceProvider();

        await new CotizacionVencimientoBackgroundService(servicios, NullLogger<CotizacionVencimientoBackgroundService>.Instance, reloj)
            .EjecutarCorridaAsync(CancellationToken.None);

        var estado = await _context.Cotizaciones.AsNoTracking().Where(c => c.Id == id).Select(c => c.Estado).SingleAsync();
        Assert.Equal(vencida ? EstadoCotizacion.Vencida : EstadoCotizacion.Emitida, estado);
    }

    [Theory]
    [MemberData(nameof(Momentos))]
    public async Task Listado_FiltrosRapidosYContadores_UsanElDiaArgentino(string hora, bool vencida)
    {
        await GuardarAsync("COT-LISTADO", Vence);

        var conteos = (await Servicio(hora).ListarAsync(new CotizacionFiltros { ConConteos = true })).Conteos;
        Assert.Equal(vencida ? new ConteosCotizaciones(1, 0, 0, 1, 0, 0) : new ConteosCotizaciones(1, 1, 1, 0, 0, 0), conteos);
        Assert.Single((await Servicio(hora).ListarAsync(new CotizacionFiltros
        {
            Vista = vencida ? VistaCotizaciones.Vencidas : VistaCotizaciones.PorVencer
        })).Items);
    }

    [Theory]
    [InlineData("2026-12-17T23:59", "Vigente", "Vence el 21/12/2026")]
    [InlineData("2026-12-18T00:00", "Por vencer", "Vence en 3 días")]
    [InlineData("2026-12-20T20:59", "Por vencer", "Vence mañana")]
    [InlineData("2026-12-20T21:00", "Por vencer", "Vence mañana")]
    [InlineData("2026-12-20T23:59", "Por vencer", "Vence mañana")]
    [InlineData("2026-12-21T00:00", "Por vencer", "Vence hoy")]
    [InlineData("2026-12-21T21:00", "Por vencer", "Vence hoy")]
    [InlineData("2026-12-21T23:59", "Por vencer", "Vence hoy")]
    [InlineData("2026-12-22T00:00", "Vencida", "Venció el 21/12/2026")]
    public void EstadoVisible_CambiaALasDoceDeLaNoche(string hora, string texto, string vencimiento)
    {
        var hoy = Hoy(hora);

        Assert.Equal(texto, CotizacionEstadoUi.Texto(EstadoCotizacion.Emitida, Vence, hoy));
        Assert.Equal(vencimiento, CotizacionEstadoUi.Vencimiento(EstadoCotizacion.Emitida, Vence, hoy));
        Assert.Equal(texto == "Vencida", CotizacionEstadoUi.EstaVencida(EstadoCotizacion.Emitida, Vence, hoy));
        Assert.Equal(texto == "Por vencer", CotizacionEstadoUi.PorVencer(EstadoCotizacion.Emitida, Vence, hoy));
    }

    [Theory]
    [InlineData("2026-12-21T20:59", false)]
    [InlineData("2026-12-21T21:00", false)]
    [InlineData("2026-12-21T23:59", false)]
    [InlineData("2026-12-22T00:00", true)]
    public void AlGuardar_ElVencimientoNoPuedeSerDeAyer_YHoySirveHastaLaNoche(string hora, bool rechaza)
    {
        var pedido = new CotizacionCrearRequest { FechaVencimiento = Vence };
        var ahora = Reloj(hora).AhoraUtc;

        if (rechaza)
            Assert.Throws<InvalidOperationException>(() => CotizacionService.ValidarCamposLibres(pedido, ahora));
        else
            CotizacionService.ValidarCamposLibres(pedido, ahora);
    }

    [Theory]
    [InlineData("2026-12-20T20:59", 20)]
    [InlineData("2026-12-20T21:00", 20)]
    [InlineData("2026-12-20T23:59", 20)]
    [InlineData("2026-12-21T00:00", 21)]
    [InlineData("2026-12-21T20:59", 21)]
    [InlineData("2026-12-21T21:00", 21)]
    [InlineData("2026-12-21T23:59", 21)]
    public async Task FiltroPorFecha_ElDiaElegidoEsElDiaArgentino(string guardada, int dia)
    {
        await GuardarAsync("COT-FECHA", vence: null, Reloj(guardada).AhoraUtc);

        async Task<int> EnDiaAsync(int d) => (await Servicio(guardada).ListarAsync(new CotizacionFiltros
        {
            FechaDesde = new DateTime(2026, 12, d), FechaHasta = new DateTime(2026, 12, d)
        })).Total;
        Assert.Equal((dia == 20 ? 1 : 0, dia == 21 ? 1 : 0, 0), (await EnDiaAsync(20), await EnDiaAsync(21), await EnDiaAsync(22)));
    }

    [Theory]
    [InlineData("2026-12-20T20:59", "COT-20261220-0001")]
    [InlineData("2026-12-20T21:00", "COT-20261220-0001")]
    [InlineData("2026-12-20T23:59", "COT-20261220-0001")]
    [InlineData("2026-12-21T00:00", "COT-20261221-0001")]
    public async Task Numero_LlevaElDiaArgentino_YLaFechaGuardadaSigueSiendoElInstanteUtc(string hora, string numero)
    {
        var creada = await Servicio(hora).CrearAsync(Pedido(), "vendedor");

        Assert.Equal((numero, Reloj(hora).AhoraUtc), (creada.Numero, creada.Fecha));
    }

    /// <summary>
    /// Las guardadas de noche con la numeración anterior ya llevan la fecha del día siguiente: ese día la serie sigue después de ellas. Y si
    /// otro usuario usa el número entre que se elige y se guarda, se toma el que sigue.
    /// </summary>
    [Fact]
    public async Task Numero_SigueDespuesDeLosYaUsados_YReintentaSiOtroTomoElMismo()
    {
        await GuardarAsync("COT-20261221-0001", vence: null, Reloj("2026-12-20T22:00").AhoraUtc);
        Assert.Equal("COT-20261221-0002", (await Servicio("2026-12-21T09:00").CrearAsync(Pedido(), "vendedor")).Numero);

        await using var disputado = NuevoContexto(new AntesDelPrimerGuardado(() => GuardarAsync("COT-20261221-0003", vence: null)));
        var creada = await Servicio("2026-12-21T23:30", disputado).CrearAsync(Pedido(), "vendedor");

        Assert.Equal("COT-20261221-0004", creada.Numero);
        Assert.Equal(4, await _context.Cotizaciones.CountAsync(c => c.Numero.StartsWith("COT-20261221-")));
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────

    private static RelojComercial Reloj(string horaArgentina) => RelojComercialFijo.EnUtc(
        new DateTimeOffset(DateTime.Parse(horaArgentina, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3)));

    /// <summary>Lo que las vistas le pasan a <see cref="CotizacionEstadoUi"/>.</summary>
    private static DateTime Hoy(string horaArgentina) => Reloj(horaArgentina).HoyComercial();

    private AppDbContext NuevoContexto(params IInterceptor[] interceptores) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).AddInterceptors(interceptores).Options);

    private CotizacionService Servicio(string hora, AppDbContext? contexto = null) => new(
        contexto ?? _context, new Calculadora(_producto.Id), PermisosCurrentUserService.SinDescuentos(), NullLogger<CotizacionService>.Instance, Reloj(hora));

    private CotizacionConversionService Conversion(string hora) => new(
        _context, new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance), new PrecioVigenteResolver(_context),
        null!, null!, null!, null!, null!, null!, null!, NullLogger<CotizacionConversionService>.Instance, reloj: Reloj(hora));

    private async Task<int> GuardarAsync(string numero, DateTime? vence, DateTime? fechaUtc = null)
    {
        var cotizacion = new Cotizacion
        {
            Numero = numero, Fecha = fechaUtc ?? new DateTime(2026, 12, 15, 15, 0, 0), Estado = EstadoCotizacion.Emitida, ClienteId = _cliente.Id,
            Subtotal = 100m, TotalBase = 100m, FechaVencimiento = vence, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Efectivo,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = _producto.Id, CodigoProductoSnapshot = _producto.Codigo, NombreProductoSnapshot = _producto.Nombre,
                    Cantidad = 1, PrecioUnitarioSnapshot = 100m, Subtotal = 100m
                }
            }
        };
        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return cotizacion.Id;
    }

    private CotizacionCrearRequest Pedido() => new()
    {
        Simulacion = new CotizacionSimulacionRequest
        {
            NombreClienteLibre = "Mostrador", Productos = { new CotizacionProductoRequest { ProductoId = _producto.Id, Cantidad = 1 } }
        }
    };

    private sealed class AntesDelPrimerGuardado(Func<Task> accion) : SaveChangesInterceptor
    {
        private bool _disparado;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_disparado)
            {
                _disparado = true;
                await accion();
            }
            return result;
        }
    }

    private sealed class Calculadora(int productoId) : ICotizacionPagoCalculator
    {
        public Task<CotizacionSimulacionResultado> SimularAsync(CotizacionSimulacionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionSimulacionResultado
            {
                Exitoso = true, Subtotal = 100m, TotalBase = 100m,
                Productos = { new CotizacionProductoResultado { ProductoId = productoId, Codigo = "P-HA", Nombre = "Producto", Cantidad = 1, PrecioUnitario = 100m, Subtotal = 100m } }
            });
    }
}
