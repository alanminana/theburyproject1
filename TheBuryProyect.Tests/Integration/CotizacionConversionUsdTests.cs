using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9: conversión de un presupuesto en USD en venta. La venta nace en USD con el pacto fijado a la cotización vigente; con el precio cotizado
/// conserva los US$ CONTRACTUALES de cada línea (sus pesos salen de la cotización de la conversión). Si la cotización cambió desde el presupuesto,
/// no convierte nada hasta que se reconfirme con la vigente. No se confirma desde el cotizador. Un presupuesto en pesos no cambia.
/// </summary>
public sealed class CotizacionConversionUsdTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly AppDbContext _ctx;
    private readonly CotizacionVariable _cotizacion = new();
    private readonly Producto _producto;
    private readonly Cliente _cliente;

    private sealed class CotizacionVariable : ICotizacionDeudaProvider
    {
        public decimal Compra { get; set; } = 1_000m;
        public int Id { get; set; } = 1;
        public EstadoCotizacionDolar Estado { get; set; } = EstadoCotizacionDolar.Vigente;
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Compra, Id, DateTime.UtcNow, Estado));
    }

    private Usuario _usuario = new();
    private ICriteriosDolares _criterios = new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba(laboratorio: true);

    private sealed class Usuario(bool pactar = true) : ICurrentUserService
    {
        public string GetUsername() => "vendedor";
        public string GetUserId() => "u-vendedor";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => pactar || $"{modulo}.{accion}" != "ventas.pactardolares";
        public string? GetIpAddress() => "127.0.0.1";
    }

    public CotizacionConversionUsdTests()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();
        _ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _ctx.Database.EnsureCreated();
        foreach (var (id, compra) in new[] { (1, 1_000m), (2, 1_100m) })
            _ctx.CotizacionesDolar.Add(new DolarCotizacion
            {
                Id = id, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = compra, Venta = compra + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
            });
        var categoria = new Categoria { Codigo = "CAT-U49", Nombre = "Categoria U49" };
        var marca = new Marca { Codigo = "MAR-U49", Nombre = "Marca U49" };
        _ctx.AddRange(categoria, marca);
        _ctx.SaveChanges();
        _producto = new Producto
        {
            Codigo = "P-U49", Nombre = "Producto U49", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 50_000m, PrecioVenta = 100_000m, StockActual = 10m, Activo = true
        };
        _cliente = new Cliente { TipoDocumento = "DNI", NumeroDocumento = "45670049", Apellido = "Usd", Nombre = "Cliente", Activo = true };
        _ctx.AddRange(_producto, _cliente);
        _ctx.SaveChanges();
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conn.Dispose();
    }

    private CotizacionConversionService Servicio()
    {
        var numeros = new VentaNumberGenerator(_ctx, NullLogger<VentaNumberGenerator>.Instance);
        return new CotizacionConversionService(
            _ctx, numeros, new PrecioVigenteResolver(_ctx), null!, null!, _usuario, new VentaValidator(), null!, null!, null!,
            NullLogger<CotizacionConversionService>.Instance, new CotizacionPactoProvider(_ctx, _cotizacion), _criterios);
    }

    /// <summary>Presupuesto en USD guardado a $ 1.000: 2 × US$ 95,50 (publicado) = $ 191.000.</summary>
    private async Task<Cotizacion> PresupuestoUsdAsync(CodigoMoneda moneda = CodigoMoneda.USD)
    {
        var usd = moneda == CodigoMoneda.USD;
        var cotizacion = new Cotizacion
        {
            Numero = $"COT-U49-{Guid.NewGuid():N}"[..20], Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida, ClienteId = _cliente.Id,
            Subtotal = 191_000m, TotalBase = 191_000m, MedioPagoSeleccionado = CotizacionMedioPagoTipo.Transferencia,
            MonedaComercial = moneda,
            CotizacionPactada = usd ? 1_000m : null, CotizacionPactadaId = usd ? 1 : null, CotizacionPactadaFuente = usd ? "Dólar oficial comprador · DolarApi" : null,
            CotizacionPactadaFechaUtc = usd ? DateTime.UtcNow : null, TotalPactadoUsd = usd ? 191m : null,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = _producto.Id, CodigoProductoSnapshot = _producto.Codigo, NombreProductoSnapshot = _producto.Nombre,
                    Cantidad = 2, PrecioUnitarioSnapshot = 95_500m, PrecioUnitarioPactadoUsd = usd ? 95.50m : null, Subtotal = 191_000m
                }
            }
        };
        _ctx.Cotizaciones.Add(cotizacion);
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();
        return cotizacion;
    }

    private static CotizacionConversionRequest Pedido(int? mostrada = null, bool confirmar = false) => new()
    {
        UsarPrecioCotizado = true, ConfirmarAdvertencias = true, CotizacionPactoMostradaId = mostrada, ConfirmarVenta = confirmar
    };

    [Fact]
    public async Task PresupuestoUsd_SeConvierteEnVentaEnUsd_ConservandoLosUsdDeLasLineas()
    {
        var presupuesto = await PresupuestoUsdAsync();

        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(), "vendedor");

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        _ctx.ChangeTracker.Clear();
        var venta = await _ctx.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync(v => v.Id == r.VentaId);
        Assert.Equal((CodigoMoneda.USD, (decimal?)1_000m, (int?)1), (venta.MonedaComercial, venta.CotizacionPactada, venta.CotizacionPactadaId));
        var linea = Assert.Single(venta.Detalles);
        Assert.Equal((95_500m, (decimal?)95.50m), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
        Assert.Equal(PactoVentaUsd.TotalUsd(venta.TotalACobrar, 1_000m), venta.TotalPactadoUsd);
        Assert.Equal(EstadoCotizacion.ConvertidaAVenta, (await _ctx.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == presupuesto.Id)).Estado);
    }

    [Fact]
    public async Task PresupuestoUsd_SiCambioLaCotizacion_PideReconfirmar_YSinReconfirmarNoConvierteNada()
    {
        var presupuesto = await PresupuestoUsdAsync();
        (_cotizacion.Compra, _cotizacion.Id) = (1_100m, 2);

        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(), "vendedor");

        Assert.False(r.Exitoso);
        Assert.True(r.CotizacionDolarCambio);
        Assert.Equal(((decimal?)1_100m, (int?)2), (r.CotizacionVigente, r.CotizacionVigenteId));
        Assert.False(await _ctx.Ventas.AnyAsync());
        Assert.Equal(EstadoCotizacion.Emitida, (await _ctx.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == presupuesto.Id)).Estado);
    }

    [Fact]
    public async Task PresupuestoUsd_ReconfirmadoConLaVigente_ConservaLosUsd_YRecalculaLosPesos()
    {
        var presupuesto = await PresupuestoUsdAsync();
        (_cotizacion.Compra, _cotizacion.Id) = (1_100m, 2);

        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(mostrada: 2), "vendedor");

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        _ctx.ChangeTracker.Clear();
        var venta = await _ctx.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync(v => v.Id == r.VentaId);
        Assert.Equal(((decimal?)1_100m, (int?)2), (venta.CotizacionPactada, venta.CotizacionPactadaId));
        var linea = Assert.Single(venta.Detalles);
        // US$ 95,50 se conservan; a $ 1.100 son $ 105.050.
        Assert.Equal((105_050m, (decimal?)95.50m), (linea.PrecioUnitario, linea.PrecioUnitarioUsd));
    }

    [Fact]
    public async Task PresupuestoUsd_NoSeConfirmaDesdeElCotizador()
    {
        var presupuesto = await PresupuestoUsdAsync();

        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(confirmar: true), "vendedor");

        Assert.False(r.Exitoso);
        Assert.False(await _ctx.Ventas.AnyAsync());
    }

    [Fact]
    public async Task Preview_PresupuestoUsd_ComparaEnDolares_YAvisaElCambioDeCotizacion()
    {
        // El producto no tiene precio publicado en US$ y el catálogo no está dolarizado: el actual en US$ es $ 100.000 / 1.100 = US$ 90,91.
        var presupuesto = await PresupuestoUsdAsync();
        (_cotizacion.Compra, _cotizacion.Id) = (1_100m, 2);

        var p = await Servicio().PreviewConversionAsync(presupuesto.Id);

        Assert.True(p.Convertible, string.Join(" ", p.Errores));
        Assert.Equal((CodigoMoneda.USD, (decimal?)191m, (decimal?)1_000m, (decimal?)1_100m, true),
            (p.MonedaComercial, p.TotalPactadoUsd, p.CotizacionPresupuesto, p.CotizacionVigente, p.CotizacionCambio));
        var linea = Assert.Single(p.Detalles);
        Assert.Equal(((decimal?)95.50m, (decimal?)90.91m, (decimal?)(90.91m - 95.50m)), (linea.PrecioCotizadoUsd, linea.PrecioActualUsd, linea.DiferenciaUnitariaUsd));
        Assert.Null(linea.DiferenciaUnitaria);   // en pesos mezclaría precio y cotización
        Assert.Contains(p.Advertencias, a => a.Contains("cotización del dólar cambió"));
    }

    // B-9: sin cotización del dólar vigente la vista previa y la conversión dicen lo de siempre y, además, que falta el dólar de hoy
    // (el controller arma «Configurar el dólar de hoy» solo para quien puede cargarlo). No se convierte nada.
    private const string SinDolarDeHoy =
        "No hay una cotización del dólar vigente: el presupuesto en dólares no se puede convertir. Actualizá la cotización y volvé a intentar.";

    [Theory]
    [InlineData(EstadoCotizacionDolar.Desactualizada)]
    [InlineData(EstadoCotizacionDolar.SinCotizacion)]
    public async Task PresupuestoUsd_SinCotizacionVigente_NoConvierte_YDiceQueFaltaElDolarDeHoy(EstadoCotizacionDolar estado)
    {
        var presupuesto = await PresupuestoUsdAsync();
        _cotizacion.Estado = estado;

        var p = await Servicio().PreviewConversionAsync(presupuesto.Id);
        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(), "vendedor");

        Assert.False(p.Convertible);
        Assert.Contains(SinDolarDeHoy, p.Errores);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, p.Falta);
        Assert.False(r.Exitoso);
        Assert.Equal(new[] { SinDolarDeHoy }, r.Errores);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, r.Falta);
        Assert.False(await _ctx.Ventas.AnyAsync());
        Assert.Equal(EstadoCotizacion.Emitida, (await _ctx.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == presupuesto.Id)).Estado);
    }

    [Fact]
    public async Task ConCotizacionVigente_NiLaVistaPreviaNiUnRechazoPorOtraCausa_DicenQueFalteConfigurar()
    {
        var presupuesto = await PresupuestoUsdAsync();
        (_cotizacion.Compra, _cotizacion.Id) = (1_100m, 2);

        var p = await Servicio().PreviewConversionAsync(presupuesto.Id);
        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(), "vendedor");

        Assert.Null(p.Falta);
        Assert.True(r.CotizacionDolarCambio);
        Assert.Null(r.Falta);
    }

    [Fact]
    public async Task PresupuestoEnPesos_SeConvierteComoSiempre_SinPacto()
    {
        var presupuesto = await PresupuestoUsdAsync(CodigoMoneda.ARS);

        var r = await Servicio().ConvertirAVentaAsync(presupuesto.Id, Pedido(), "vendedor");

        Assert.True(r.Exitoso, string.Join(" ", r.Errores));
        var venta = await _ctx.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync(v => v.Id == r.VentaId);
        Assert.Equal(CodigoMoneda.ARS, venta.MonedaComercial);
        Assert.Null(venta.CotizacionPactada);
        Assert.Equal(95_500m, Assert.Single(venta.Detalles).PrecioUnitario);
    }
}
