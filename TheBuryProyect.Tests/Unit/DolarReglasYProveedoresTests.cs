using System.Net;
using System.Text;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

public class DolarReglasYProveedoresTests
{
    private static readonly DateTime Ahora = new(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);

    private static LecturaDolar Lectura(decimal compra = 1575m, decimal venta = 1625m, DateTime? fecha = null) =>
        new(TipoDolar.Oficial, compra, venta, fecha ?? Ahora.AddHours(-1));

    [Theory]
    [InlineData(0, 1625)]
    [InlineData(-5, 1625)]
    [InlineData(1575, 0)]
    [InlineData(1625, 1575)]
    [InlineData(20_000_000, 30_000_000)]
    public void ValidarLectura_RechazaValoresNulosNegativosCruzadosOFueraDeRango(int compra, int venta) =>
        Assert.NotNull(DolarReglas.ValidarLectura(Lectura(compra, venta), Ahora));

    [Fact]
    public void ValidarLectura_RechazaFechaFuturaOAusente_YAceptaLaValida()
    {
        Assert.NotNull(DolarReglas.ValidarLectura(Lectura(fecha: Ahora.AddHours(3)), Ahora));
        Assert.NotNull(DolarReglas.ValidarLectura(Lectura(fecha: default(DateTime)), Ahora));
        Assert.Null(DolarReglas.ValidarLectura(Lectura(), Ahora));
    }

    [Fact]
    public void VariacionPorcentaje_EsSimetricaEnSubaYBaja()
    {
        Assert.Equal(20m, DolarReglas.VariacionPorcentaje(1000m, 1200m));
        Assert.Equal(20m, DolarReglas.VariacionPorcentaje(1000m, 800m));
        Assert.Equal(0m, DolarReglas.VariacionPorcentaje(0m, 800m));
    }

    private static DolarCotizacion Automatica(decimal compra, double horasAtras) => new()
    {
        Tipo = TipoDolar.Oficial, Origen = OrigenCotizacionDolar.Automatica, Fuente = FuenteCotizacionDolar.DolarApi,
        Compra = compra, FechaDatoUtc = Ahora.AddHours(-horasAtras)
    };

    private static DolarCotizacion Manual(decimal compra, DateTime? hasta = null, DateTime? finalizada = null) => new()
    {
        Tipo = TipoDolar.Oficial, Origen = OrigenCotizacionDolar.Manual, Fuente = FuenteCotizacionDolar.Manual,
        Compra = compra, FechaDatoUtc = Ahora.AddHours(-2), ManualHastaUtc = hasta, ManualFinalizadaUtc = finalizada
    };

    [Fact]
    public void Efectiva_ManualVigenteMandaSobreAutomaticaMasNueva()
    {
        var efectiva = DolarReglas.ResolverEfectiva(Manual(1700m, Ahora.AddHours(1)), Automatica(1575m, 0), Ahora, 96);

        Assert.Equal(1700m, efectiva.Cotizacion!.Compra);
        Assert.True(efectiva.EsManual);
        Assert.Equal(EstadoCotizacionDolar.Vigente, efectiva.Estado);
    }

    [Fact]
    public void Efectiva_ManualVencidaOQuitada_VuelveLaAutomatica()
    {
        foreach (var manual in new[] { Manual(1700m, Ahora), Manual(1700m, null, Ahora.AddMinutes(-1)) })
        {
            var efectiva = DolarReglas.ResolverEfectiva(manual, Automatica(1575m, 1), Ahora, 96);
            Assert.Equal(1575m, efectiva.Cotizacion!.Compra);
            Assert.False(efectiva.EsManual);
        }
    }

    [Fact]
    public void Efectiva_MarcaDesactualizadaPorAntiguedad_SinPerderElUltimoValor()
    {
        var efectiva = DolarReglas.ResolverEfectiva(null, Automatica(1575m, 97), Ahora, 96);

        Assert.Equal(1575m, efectiva.Cotizacion!.Compra);
        Assert.Equal(EstadoCotizacionDolar.Desactualizada, efectiva.Estado);
    }

    [Fact]
    public void Efectiva_SinAutomatica_ConservaManualVencidaComoDesactualizada_YSinDatosNoInventa()
    {
        var conManualVencida = DolarReglas.ResolverEfectiva(Manual(1700m, Ahora.AddHours(-1)), null, Ahora, 96);
        Assert.Equal(1700m, conManualVencida.Cotizacion!.Compra);
        Assert.Equal(EstadoCotizacionDolar.Desactualizada, conManualVencida.Estado);

        var sinNada = DolarReglas.ResolverEfectiva(null, null, Ahora, 96);
        Assert.Null(sinNada.Cotizacion);
        Assert.Equal(EstadoCotizacionDolar.SinCotizacion, sinNada.Estado);
    }

    [Fact]
    public void Efectiva_ManualQuitadaPorUnUsuario_NoVuelveAUsarseAunqueNoHayaAutomatica()
    {
        var efectiva = DolarReglas.ResolverEfectiva(Manual(1700m, null, Ahora.AddMinutes(-1)), null, Ahora, 96);

        Assert.Null(efectiva.Cotizacion);
        Assert.Equal(EstadoCotizacionDolar.SinCotizacion, efectiva.Estado);
    }

    // ── Proveedores ──────────────────────────────────────────────────────

    private sealed class HandlerFalso(params Func<HttpResponseMessage>[] respuestas) : HttpMessageHandler
    {
        public List<Uri> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Pedidos.Add(request.RequestUri!);
            return Task.FromResult(respuestas[Math.Min(Pedidos.Count, respuestas.Length) - 1]());
        }
    }

    private static HttpResponseMessage Json(string cuerpo, HttpStatusCode codigo = HttpStatusCode.OK) =>
        new(codigo) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    private static DolarApiProveedor DolarApi(HandlerFalso handler) =>
        new(new HttpClient(handler) { BaseAddress = DolarApiProveedor.BaseUri }, TimeSpan.Zero);

    // Formatos copiados de las respuestas reales verificadas el 2026-11-28.
    private const string RespuestaDolarApi = """
        [
          {"moneda":"USD","casa":"oficial","nombre":"Oficial","compra":1575,"venta":1625,"fechaActualizacion":"2026-11-27T18:55:00.000Z"},
          {"moneda":"USD","casa":"blue","nombre":"Blue","compra":1675,"venta":1695,"fechaActualizacion":"2026-11-28T14:55:00.000Z"},
          {"moneda":"USD","casa":"bolsa","nombre":"Bolsa","compra":1647.9,"venta":1661.9,"fechaActualizacion":"2026-11-28T14:55:00.000Z"}
        ]
        """;

    [Fact]
    public async Task DolarApi_LeeOficialYBlueConUnaSolaPeticion()
    {
        var handler = new HandlerFalso(() => Json(RespuestaDolarApi));

        var lecturas = await DolarApi(handler).ObtenerAsync(CancellationToken.None);

        Assert.Equal("https://dolarapi.com/v1/dolares", Assert.Single(handler.Pedidos).ToString());
        Assert.Equal(2, lecturas.Count);
        var oficial = lecturas.Single(l => l.Tipo == TipoDolar.Oficial);
        Assert.Equal((1575m, 1625m), (oficial.Compra, oficial.Venta));
        Assert.Equal(new DateTime(2026, 11, 27, 18, 55, 0, DateTimeKind.Utc), oficial.FechaDatoUtc);
        Assert.Equal(DateTimeKind.Utc, oficial.FechaDatoUtc.Kind);
    }

    [Fact]
    public async Task DolarApi_SerieConCamposNulosOFaltantes_SeOmite()
    {
        var handler = new HandlerFalso(() => Json("""
            [{"casa":"oficial","compra":null,"venta":1625,"fechaActualizacion":"2026-11-27T18:55:00.000Z"},
             {"casa":"blue","compra":1675,"venta":1695}, "basura", {"casa":null}]
            """));

        Assert.Empty(await DolarApi(handler).ObtenerAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Proveedor_ReintentaUnaVezAnte5xx()
    {
        var handler = new HandlerFalso(
            () => Json("{}", HttpStatusCode.BadGateway),
            () => Json(RespuestaDolarApi));

        var lecturas = await DolarApi(handler).ObtenerAsync(CancellationToken.None);

        Assert.Equal(2, handler.Pedidos.Count);
        Assert.NotEmpty(lecturas);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, 1)]
    [InlineData(HttpStatusCode.NotFound, 1)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 2)]
    public async Task Proveedor_ErrorHttp_ReintentosAcotados(HttpStatusCode codigo, int pedidosEsperados)
    {
        var handler = new HandlerFalso(() => Json("{}", codigo));

        await Assert.ThrowsAsync<ProveedorDolarException>(() => DolarApi(handler).ObtenerAsync(CancellationToken.None));

        Assert.Equal(pedidosEsperados, handler.Pedidos.Count);
    }

    [Fact]
    public async Task Proveedor_CaidaDeRedYTimeout_SeInformanSinReintentosInfinitos()
    {
        foreach (var falla in new Exception[] { new HttpRequestException("sin red"), new TaskCanceledException("timeout") })
        {
            var handler = new HandlerFalso(() => throw falla);
            await Assert.ThrowsAsync<ProveedorDolarException>(() => DolarApi(handler).ObtenerAsync(CancellationToken.None));
            Assert.Equal(2, handler.Pedidos.Count);
        }
    }

    [Theory]
    [InlineData("<html>mantenimiento</html>")]
    [InlineData("{\"error\":true}")]
    public async Task Proveedor_RespuestaConFormatoInesperado_EsError(string cuerpo)
    {
        var handler = new HandlerFalso(() => Json(cuerpo));

        await Assert.ThrowsAsync<ProveedorDolarException>(() => DolarApi(handler).ObtenerAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Proveedor_CancelacionDelLlamador_SePropaga()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => DolarApi(new HandlerFalso(() => Json(RespuestaDolarApi))).ObtenerAsync(cts.Token));
    }

    [Fact]
    public async Task Bluelytics_LeeOficialYBlueConFechaEnHoraArgentina()
    {
        var handler = new HandlerFalso(() => Json("""
            {"oficial":{"value_avg":1600.00,"value_sell":1625.00,"value_buy":1575.00},
             "blue":{"value_avg":1685.00,"value_sell":1695.00,"value_buy":1675.00},
             "last_update":"2026-11-27T19:55:12-03:00"}
            """));
        var proveedor = new BluelyticsProveedor(
            new HttpClient(handler) { BaseAddress = BluelyticsProveedor.BaseUri }, TimeSpan.Zero);

        var lecturas = await proveedor.ObtenerAsync(CancellationToken.None);

        var oficial = lecturas.Single(l => l.Tipo == TipoDolar.Oficial);
        Assert.Equal(1575m, oficial.Compra);
        Assert.Equal(new DateTime(2026, 11, 27, 22, 55, 12, DateTimeKind.Utc), oficial.FechaDatoUtc);
        Assert.Equal("https://api.bluelytics.com.ar/v2/latest", handler.Pedidos.Single().ToString());
    }
}
