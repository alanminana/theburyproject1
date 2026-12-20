using System.Text;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>Recuperación técnica exacta de una conversión confirmada por error.</summary>
public sealed partial class DolarizacionTests
{
    [Fact]
    public async Task RecuperarActivacion_DejaTodoExactamenteComoEstaba()
    {
        await DesajustarMargenAsync();
        await CotizarAsync(1000m);
        var antes = await FotoCompletaAsync();
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);

        var resultado = await RecuperarAsync(activacion);

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.Equal(antes, await FotoCompletaAsync());
        var registro = await _context.ConversionesMonetarias.AsNoTracking().SingleAsync(c => c.Id == resultado.ConversionId);
        Assert.Equal((TipoConversionMonetaria.Recuperacion, (int?)activacion),
            (registro.Tipo, registro.RecuperaConversionId));
        Assert.True(await _context.ConversionesMonetariasItems.AnyAsync(i => i.ConversionId == registro.Id));
    }

    [Fact]
    public async Task RecuperarRevaluacion_RestauraImportesMargenYCotizacion_YApagaLaAplicacionAutomatica()
    {
        await DesajustarMargenAsync();
        await ActivarAsync(1000m);
        await PonerRevaluacionAutomaticaAsync(true);
        var antes = await FotoCompletaAsync();
        await CotizarAsync(1100m);
        var revaluacion = await EjecutarVistaAsync(TipoConversionMonetaria.Revaluacion);
        Assert.Equal(110_000m, (await ProductoAsync(_productoId)).PrecioVenta);

        var resultado = await RecuperarAsync(revaluacion);

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.Equal(antes, await FotoCompletaAsync());
        Assert.False((await ConfiguracionAsync()).RevaluacionAutomatica);
        // La tarea automática no vuelve a aplicar sola la cotización que se descartó.
        Assert.Null(await Conversiones().RevaluarSiCorrespondeAsync());
        Assert.Equal(100_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    [Fact]
    public async Task RecuperarReversion_VuelveADolarizado_ConLasMismasReferencias_IncluidasLasQueDabanCeroPesos()
    {
        await ActivarAsync(1000m);
        // Una referencia mínima que en pesos redondea a cero: la reversión la borra y hay que poder devolverla.
        await FijarSinProyeccionAsync(async () =>
            (await _context.Productos.SingleAsync(p => p.Id == _productoId)).CostoEnvioUsd = 0.000001m);
        await CotizarAsync(1200m);
        var antes = await FotoCompletaAsync();
        var reversion = await EjecutarVistaAsync(TipoConversionMonetaria.Reversion);
        Assert.Equal(ModoMonetario.Pesos, (await ConfiguracionAsync()).Modo);

        var resultado = await RecuperarAsync(reversion);

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.Equal(antes, await FotoCompletaAsync());
        Assert.Equal(0.000001m, (await ProductoAsync(_productoId)).CostoEnvioUsd);
    }

    [Fact]
    public async Task TrasRecuperar_ElHistorialAnteriorVuelveASerReversible_YElPeriodoDescartadoNoSeReutiliza()
    {
        var eventoEnPesos = await CambioDirectoAsync(10m, listaId: null);
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        var periodoDescartado = (await ConfiguracionAsync()).EpocaMonetaria;
        Assert.True((await RecuperarAsync(activacion)).Exitoso);

        var reversion = await Precios().RevertirCambioPrecioEventoAsync(eventoEnPesos);

        Assert.True(reversion.Exitoso, reversion.Mensaje);
        Assert.Equal(100_000m, (await ProductoAsync(_productoId)).PrecioVenta);
        _context.ChangeTracker.Clear();
        await ActivarAsync(1000m);
        Assert.True((await ConfiguracionAsync()).EpocaMonetaria > periodoDescartado);
    }

    [Theory]
    [InlineData(TipoConversionMonetaria.Revaluacion)]
    [InlineData(TipoConversionMonetaria.Reversion)]
    public async Task Recuperar_NoVuelveAAceptarFormulariosAbiertosAntesDeLaConversion(TipoConversionMonetaria tipo)
    {
        await ActivarAsync(1000m);
        var tokenAbiertoAntes = (await ReferenciaMonetaria.LeerAsync(_context)).Token;
        await CotizarAsync(1100m);
        var conversion = await EjecutarVistaAsync(tipo);
        Assert.True((await RecuperarAsync(conversion)).Exitoso);
        var modelo = await ProductoAsync(_productoId);
        Producto Alta() => new()
        {
            Codigo = "PEND", Nombre = "Alta pendiente", CategoriaId = modelo.CategoriaId, MarcaId = modelo.MarcaId,
            PrecioVenta = 1_000m
        };

        // Un alta no tiene versión de fila que la frene: solo la declaración de la cotización.
        _context.IngresoEnPesosDeclarado = tokenAbiertoAntes;
        _context.Productos.Add(Alta());
        await Assert.ThrowsAsync<TheBuryProject.Data.ProyeccionPreciosException>(() => _context.SaveChangesAsync());

        _context.ChangeTracker.Clear();
        await DeclararAsync();
        _context.Productos.Add(Alta());
        await _context.SaveChangesAsync();
    }

    [Theory]
    [InlineData("precio-editado", "importe(s) cambiaron")]
    [InlineData("alta-de-producto", "nuevos o dados de baja")]
    [InlineData("baja-de-producto", "ya no están vigentes")]
    [InlineData("cambio-ida-y-vuelta", "cambios de precio o lotes")]
    public async Task Recuperar_ConModificacionesPosteriores_SeRechazaSinTocarNada(string caso, string motivo)
    {
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        switch (caso)
        {
            case "precio-editado":
                await FijarSinProyeccionAsync(async () =>
                    (await _context.Productos.SingleAsync(p => p.Id == _otroProductoId)).PrecioVenta = 21m);
                break;
            case "alta-de-producto":
                var modelo = await ProductoAsync(_productoId);
                await FijarSinProyeccionAsync(() =>
                {
                    _context.Productos.Add(new Producto
                    {
                        Codigo = "N1", Nombre = "Nuevo", CategoriaId = modelo.CategoriaId, MarcaId = modelo.MarcaId,
                        PrecioVenta = 1_000m, PrecioVentaUsd = 1m
                    });
                    return Task.CompletedTask;
                });
                break;
            case "baja-de-producto":
                await FijarSinProyeccionAsync(async () =>
                    (await _context.Productos.SingleAsync(p => p.Id == _otroProductoId)).IsDeleted = true);
                break;
            default:
                var evento = await CambioDirectoAsync(10m, listaId: null);
                Assert.True((await Precios().RevertirCambioPrecioEventoAsync(evento)).Exitoso);
                _context.ChangeTracker.Clear();
                break;
        }

        var antes = await FotoCompletaAsync();
        var vista = await Conversiones().PrevisualizarRecuperacionAsync(activacion);

        Assert.False(vista!.PuedeEjecutarse);
        Assert.Contains(motivo, string.Join(" ", vista.Bloqueos), StringComparison.Ordinal);
        var resultado = await RecuperarAsync(activacion);
        Assert.False(resultado.Exitoso);
        Assert.Equal(antes, await FotoCompletaAsync());
    }

    [Fact]
    public async Task Recuperar_SoloLaUltima_UnaSolaVez_NuncaUnaRecuperacion_YSoloSuperAdmin()
    {
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        await CotizarAsync(1100m);
        var revaluacion = await EjecutarVistaAsync(TipoConversionMonetaria.Revaluacion);

        Assert.Contains("solo se puede recuperar la última",
            string.Join(" ", (await Conversiones().PrevisualizarRecuperacionAsync(activacion))!.Bloqueos),
            StringComparison.Ordinal);
        var sinRol = await RecuperarAsync(revaluacion, actor: new ActorConversion("admin", TienePermiso: false));
        Assert.False(sinRol.Exitoso);

        var primera = await RecuperarAsync(revaluacion);
        Assert.True(primera.Exitoso, primera.Mensaje);
        Assert.False((await RecuperarAsync(revaluacion)).Exitoso);
        Assert.False((await RecuperarAsync(primera.ConversionId!.Value)).Exitoso);
        Assert.Null(await Conversiones().PrevisualizarRecuperacionAsync(999_999));
    }

    [Fact]
    public async Task Recuperar_LaGobiernaElPermisoDeMoneda_VolverAPesosYRedolarizar()
    {
        // Sin la autorización de la instalación (A10, retirada), recuperar en ambos sentidos depende solo de moneda.activate.
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        Assert.True((await RecuperarAsync(activacion)).Exitoso);

        await ActivarAsync(1000m);
        var reversion = await EjecutarVistaAsync(TipoConversionMonetaria.Reversion);
        var sinPermiso = await RecuperarAsync(reversion, actor: new ActorConversion("vendedor", TienePermiso: false));
        Assert.False(sinPermiso.Exitoso);
        Assert.Contains("moneda.activate", sinPermiso.Mensaje, StringComparison.Ordinal);
        Assert.Equal(ModoMonetario.Pesos, (await ConfiguracionAsync()).Modo);

        Assert.True((await RecuperarAsync(reversion)).Exitoso);
        Assert.Equal(ModoMonetario.Dolarizado, (await ConfiguracionAsync()).Modo);
    }

    [Fact]
    public async Task Recuperar_ConVentasPosteriores_LasAvisaYNoLasModifica()
    {
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        var detalle = await SembrarVentaAsync(costo: 70_000m);
        await _context.Ventas.ExecuteUpdateAsync(s => s.SetProperty(v => v.CreatedAt, DateTime.UtcNow.AddMinutes(5)));

        var vista = await Conversiones().PrevisualizarRecuperacionAsync(activacion);
        Assert.Contains("1 venta(s)", string.Join(" ", vista!.Advertencias), StringComparison.Ordinal);
        Assert.True((await RecuperarAsync(activacion)).Exitoso);

        var linea = await _context.VentaDetalles.AsNoTracking().SingleAsync(d => d.Id == detalle);
        Assert.Equal((100_000m, 70_000m), (linea.PrecioUnitario, linea.CostoUnitarioAlMomento));
    }

    [Fact]
    public async Task Recuperar_QueFallaAlGuardar_NoDejaNadaAMedias()
    {
        await CotizarAsync(1000m);
        var activacion = await EjecutarVistaAsync(TipoConversionMonetaria.Activacion);
        var antes = await FotoCompletaAsync();
        var vista = await Conversiones().PrevisualizarRecuperacionAsync(activacion);
        _falla.FallarAlAuditarConversion = true;

        await Assert.ThrowsAnyAsync<TimeoutException>(() => Conversiones().RecuperarAsync(
            new PedidoRecuperacion(activacion, vista!.Huella, Guid.NewGuid(), Motivo), SuperAdmin));

        _falla.FallarAlAuditarConversion = false;
        Assert.Equal(antes, await FotoCompletaAsync());
        Assert.Equal(1, await _context.ConversionesMonetarias.CountAsync());
    }

    // ------------------------------------------------------------------ auxiliares de recuperación

    private async Task<int> EjecutarVistaAsync(TipoConversionMonetaria tipo)
    {
        var resultado = await ConfirmarAsync(await Conversiones().PrevisualizarAsync(tipo));
        Assert.True(resultado.Exitoso, resultado.Mensaje);
        return resultado.ConversionId!.Value;
    }

    private async Task<ResultadoConversion> RecuperarAsync(int conversionId, ActorConversion? actor = null)
    {
        var vista = await Conversiones().PrevisualizarRecuperacionAsync(conversionId);
        var resultado = await Conversiones().RecuperarAsync(
            new PedidoRecuperacion(conversionId, vista!.Huella, Guid.NewGuid(), Motivo), actor ?? SuperAdmin);
        _context.ChangeTracker.Clear();
        return resultado;
    }

    private Task DesajustarMargenAsync() => FijarSinProyeccionAsync(async () =>
        (await _context.ProductosPrecios.SingleAsync(p => p.ProductoId == _productoId && p.EsVigente)).MargenValor = 1.23m);

    private Task PonerRevaluacionAutomaticaAsync(bool valor) => FijarSinProyeccionAsync(async () =>
        (await _context.ConfiguracionesMoneda.SingleAsync()).RevaluacionAutomatica = valor);

    /// <summary>Prepara un estado puntual de la base sin pasar por las reglas de escritura.</summary>
    private async Task FijarSinProyeccionAsync(Func<Task> cambio)
    {
        _context.ChangeTracker.Clear();
        await cambio();
        _context.ProyeccionSuspendida = true;
        await _context.SaveChangesAsync();
        _context.ProyeccionSuspendida = false;
        _context.ChangeTracker.Clear();
    }

    /// <summary>Todos los importes, referencias, márgenes y el estado monetario.</summary>
    private async Task<string> FotoCompletaAsync()
    {
        static string N(decimal? v) => v?.ToString("0.########", System.Globalization.CultureInfo.InvariantCulture) ?? "-";
        var texto = new StringBuilder();
        foreach (var p in await _context.Productos.AsNoTracking().IgnoreQueryFilters().OrderBy(p => p.Id).ToListAsync())
            texto.AppendLine($"P{p.Id} {p.IsDeleted} {N(p.PrecioCompra)}/{N(p.PrecioCompraUsd)} {N(p.CostoEnvio)}/{N(p.CostoEnvioUsd)} " +
                             $"{N(p.PercepcionesCompra)}/{N(p.PercepcionesCompraUsd)} {N(p.OtrosCostosCompra)}/{N(p.OtrosCostosCompraUsd)} " +
                             $"{N(p.PrecioVenta)}/{N(p.PrecioVentaUsd)}");
        foreach (var l in await _context.ProductosPrecios.AsNoTracking().IgnoreQueryFilters().OrderBy(l => l.Id).ToListAsync())
            texto.AppendLine($"L{l.Id} {N(l.Precio)}/{N(l.PrecioUsd)} {N(l.Costo)}/{N(l.CostoUsd)} m={N(l.MargenValor)} {N(l.MargenPorcentaje)} {l.EsVigente}");
        foreach (var s in await _context.ServiciosVentaPrecios.AsNoTracking().IgnoreQueryFilters().OrderBy(s => s.Id).ToListAsync())
            texto.AppendLine($"S{s.Id} {N(s.Precio)}/{N(s.PrecioUsd)} {N(s.Costo)}/{N(s.CostoUsd)}");
        var c = await ConfiguracionAsync();
        texto.AppendLine($"C {c.Modo} {N(c.CompraAplicada)} {c.CotizacionAplicadaId} {c.AplicadaUtc:O} periodo={c.EpocaMonetaria}");
        return texto.ToString();
    }
}
