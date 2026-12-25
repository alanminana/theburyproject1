using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 2: referencia en USD, proyección centralizada, activación, revaluación, reversión y su efecto sobre cambios
/// directos, lotes e historiales. SQLite en memoria; la exclusión entre conexiones se prueba en SQL Server.
/// </summary>
public sealed partial class DolarizacionTests : IDisposable
{
    private const string Motivo = "Operación de prueba";
    private static readonly ActorConversion SuperAdmin = new("dueño", TienePermiso: true);

    private readonly SqliteConnection _connection;
    private readonly FallaInyectada _falla = new();
    private readonly AppDbContext _context;
    private readonly NotificacionesEnBase _notificaciones;
    private int _listaId;
    private int _productoId;
    private int _otroProductoId;

    public DolarizacionTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        var opciones = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqliteRowVersionRotationInterceptor(), _falla)
            .Options;
        _context = new AppDbContext(opciones);
        _context.Database.EnsureCreated();
        _notificaciones = new NotificacionesEnBase(_context);
        Sembrar();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ------------------------------------------------------------------ matemática

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    [InlineData(1575.5)]
    [InlineData(999999.9999)]
    public void Conversion_ReconstruyeCadaCentavo_ConCotizacionesMenoresAUnMillon(decimal compra)
    {
        for (var centavos = 0; centavos <= 20_000; centavos++)
            Assert.True(ConversionPrecios.SeReconstruye(centavos / 100m, compra), $"{centavos / 100m} a {compra}");

        Assert.True(ConversionPrecios.SeReconstruye(19_999_999.99m, compra));
    }

    [Fact]
    public void Conversion_ConCotizacionExtrema_DetectaQueUnCentavoSePerderia()
    {
        Assert.False(ConversionPrecios.SeReconstruye(0.01m, 10_000_000m));
        Assert.Throws<ArgumentOutOfRangeException>(() => ConversionPrecios.AUsd(1m, 0m));
    }

    // ------------------------------------------------------------------ modo pesos

    [Fact]
    public async Task ModoPesos_LasEscriturasNoCambianYNoGeneranReferencias()
    {
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.PrecioVenta = 123_456.78m;
        await _context.SaveChangesAsync();

        producto = await ProductoAsync(_productoId);
        Assert.Equal(123_456.78m, producto.PrecioVenta);
        Assert.Null(producto.PrecioVentaUsd);
    }

    [Fact]
    public async Task ModoPesos_RechazaReferenciasEnDolares()
    {
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.PrecioVentaUsd = 100m;

        await Assert.ThrowsAsync<ProyeccionPreciosException>(() => _context.SaveChangesAsync());
    }

    // ------------------------------------------------------------------ activación

    [Fact]
    public async Task Activar_NoCambiaNingunPesoYGuardaReferenciaYAuditoria()
    {
        await CotizarAsync(1000m);
        var antes = await FotoPesosAsync();

        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        Assert.True(vista.PuedeEjecutarse, string.Join(" ", vista.Bloqueos));
        var resultado = await ConfirmarAsync(vista);

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        Assert.Equal(antes, await FotoPesosAsync());
        var producto = await ProductoAsync(_productoId);
        Assert.Equal(100m, producto.PrecioVentaUsd);
        Assert.Equal(70m, producto.PrecioCompraUsd);
        var configuracion = await ConfiguracionAsync();
        Assert.Equal(ModoMonetario.Dolarizado, configuracion.Modo);
        Assert.Equal(1000m, configuracion.CompraAplicada);
        Assert.Equal(1, configuracion.EpocaMonetaria);
        var conversion = await _context.ConversionesMonetarias.AsNoTracking().SingleAsync();
        Assert.Equal(vista.Filas.Count, await _context.ConversionesMonetariasItems.CountAsync(i => i.ConversionId == conversion.Id));
        Assert.Equal("dueño", conversion.Usuario);
        Assert.Contains(await _context.SeguridadEventosAuditoria.AsNoTracking().ToListAsync(), e => e.Accion == "ConversionActivacion");
    }

    [Fact]
    public async Task Activar_DosVeces_NoConvierteDeNuevo()
    {
        await ActivarAsync(1000m);
        await CotizarAsync(1100m);

        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        var resultado = await ConfirmarAsync(vista);

        Assert.False(resultado.Exitoso);
        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
        Assert.Equal(1, await _context.ConversionesMonetarias.CountAsync());
    }

    [Fact]
    public async Task Activar_LaMismaClaveDeOperacionNoSeRepite()
    {
        await CotizarAsync(1000m);
        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        var clave = Guid.NewGuid();
        Assert.True((await ConfirmarAsync(vista, clave)).Exitoso);

        var repetido = await ConfirmarAsync(vista, clave);

        Assert.False(repetido.Exitoso);
        Assert.Contains("ya se aplicó", repetido.Mensaje);
    }

    [Fact]
    public async Task Activar_SiAlgoCambioDesdeLaVistaPrevia_NoAplicaNada()
    {
        await CotizarAsync(1000m);
        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.PrecioVenta = 101_000m;
        await _context.SaveChangesAsync();

        var resultado = await ConfirmarAsync(vista);

        Assert.False(resultado.Exitoso);
        Assert.Contains("cambiaron desde la vista previa", resultado.Mensaje);
        await AssertModoPesosAsync();
    }

    [Fact]
    public async Task Activar_ExigeSuperAdmin()
    {
        await CotizarAsync(1000m);
        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);

        var resultado = await ConfirmarAsync(vista, actor: new ActorConversion("admin", TienePermiso: false));

        Assert.False(resultado.Exitoso);
        await AssertModoPesosAsync();
    }

    [Theory]
    [InlineData("sin-cotizacion", "No hay una cotización")]
    [InlineData("desactualizada", "desactualizada")]
    [InlineData("lote", "lote(s) de precios sin resolver")]
    [InlineData("vigencia-futura", "vigencia futura")]
    [InlineData("mercadolibre", "Mercado Libre")]
    [InlineData("extrema", "cambiarían al activar")]
    public async Task Activar_ConPrecondicionIncumplida_SeBloqueaYNoCambiaNada(string caso, string esperado)
    {
        if (caso != "sin-cotizacion")
            await CotizarAsync(caso == "extrema" ? 10_000_000m : 1000m,
                caso == "desactualizada" ? DateTime.UtcNow.AddDays(-10) : null);
        if (caso == "extrema")
        {
            var servicio = await _context.ServiciosVentaPrecios.FirstAsync();
            servicio.Precio = 0.01m;
        }
        if (caso == "lote")
            await Precios().SimularCambioMasivoAsync("pendiente", TipoCambio.PorcentajeSobrePrecioActual,
                TipoAplicacion.Aumento, 10m, [_listaId]);
        if (caso == "vigencia-futura")
        {
            var fila = await _context.ProductosPrecios.FirstAsync(p => p.EsVigente);
            fila.VigenciaDesde = DateTime.UtcNow.AddDays(5);
        }
        if (caso == "mercadolibre")
            _context.MercadoLibreConfiguraciones.Add(new MercadoLibreConfiguracion { SyncAutomaticaPrecio = true });
        await _context.SaveChangesAsync();

        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        var resultado = await ConfirmarAsync(vista);

        Assert.Contains(vista.Bloqueos, b => b.Contains(esperado, StringComparison.OrdinalIgnoreCase));
        Assert.False(resultado.Exitoso);
        await AssertModoPesosAsync();
    }

    [Fact]
    public async Task Activar_SiSeInterrumpeAlGuardar_NoQuedaNadaAplicado()
    {
        await CotizarAsync(1000m);
        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        _falla.FallarAlAuditarConversion = true;

        await Assert.ThrowsAsync<TimeoutException>(() => ConfirmarAsync(vista));
        _falla.FallarAlAuditarConversion = false;

        await AssertModoPesosAsync();
    }

    [Fact]
    public async Task Activar_SiLaBaseNoQuedaComoSeCalculo_LaVerificacionDeshaceTodo()
    {
        await CotizarAsync(1000m);
        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion);
        await _context.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER alterar AFTER UPDATE OF PrecioVentaUsd ON Productos BEGIN " +
            "UPDATE Productos SET PrecioVentaUsd = '999' WHERE Id = NEW.Id; END;");

        var resultado = await ConfirmarAsync(vista);

        Assert.False(resultado.Exitoso);
        Assert.Contains("integridad", resultado.Mensaje);
        await AssertModoPesosAsync();
    }

    // ------------------------------------------------------------------ revaluación y reversión

    [Fact]
    public async Task Revaluar_SubeBajaYVuelve_SinAcumularYConservandoElMargen()
    {
        await ActivarAsync(1000m);
        var original = await FotoPesosAsync();
        var referencias = await ProductoAsync(_otroProductoId);

        foreach (var compra in new[] { 1500m, 1337.77m, 812.5m, 1000m })
        {
            await CotizarAsync(compra);
            var resultado = await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Revaluacion));
            Assert.True(resultado.Exitoso, resultado.Mensaje);

            var producto = await ProductoAsync(_otroProductoId);
            Assert.Equal(referencias.PrecioVentaUsd, producto.PrecioVentaUsd);
            Assert.Equal(ConversionPrecios.APesos(producto.PrecioVentaUsd!.Value, compra), producto.PrecioVenta);
            // El margen se conserva salvo el redondeo al centavo.
            Assert.InRange(
                producto.PrecioVenta / producto.PrecioCompra,
                referencias.PrecioVenta / referencias.PrecioCompra - 0.05m,
                referencias.PrecioVenta / referencias.PrecioCompra + 0.05m);
            var fila = await _context.ProductosPrecios.AsNoTracking().SingleAsync(p => p.EsVigente && p.ProductoId == _productoId);
            Assert.Equal(fila.Precio - fila.Costo, fila.MargenValor);
        }

        Assert.Equal(original, await FotoPesosAsync());
        Assert.Equal(1, (await ConfiguracionAsync()).EpocaMonetaria);
    }

    [Fact]
    public async Task Revaluar_PrecioDeCentavosNoPuedeQuedarEnCero()
    {
        var servicio = await _context.ServiciosVentaPrecios.FirstAsync();
        servicio.Precio = 0.01m;
        await _context.SaveChangesAsync();
        await ActivarAsync(1000m);
        await CotizarAsync(300m, confirmaVariacion: true);

        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Revaluacion);

        Assert.Contains(vista.Bloqueos, b => b.Contains("quedarían en $ 0"));
    }

    [Fact]
    public async Task Revaluar_NoTocaElHistorialDeListasCerradoNiLasVentas()
    {
        var cerrada = await SembrarListaCerradaAsync();
        var detalle = await SembrarVentaAsync(costo: 0m);
        await ActivarAsync(1000m);
        await CotizarAsync(1500m);

        var vista = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Revaluacion);
        Assert.True((await ConfirmarAsync(vista)).Exitoso);

        var fila = await _context.ProductosPrecios.AsNoTracking().SingleAsync(p => p.Id == cerrada);
        Assert.Equal((50_000m, (decimal?)null), (fila.Precio, fila.PrecioUsd));
        var linea = await _context.VentaDetalles.AsNoTracking().SingleAsync(d => d.Id == detalle);
        Assert.Equal((100_000m, 0m, 0m), (linea.PrecioUnitario, linea.CostoUnitarioAlMomento, linea.CostoTotalAlMomento));
        Assert.Equal(1, vista.VentasSinCosto);
        Assert.Single(vista.MuestraVentasSinCosto);
    }

    [Fact]
    public async Task Revertir_UsaLaCotizacionActual_LimpiaReferenciasYNoRestauraImportesViejos()
    {
        await ActivarAsync(1000m);
        await CotizarAsync(1500m, confirmaVariacion: true);

        var resultado = await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion));

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        var producto = await ProductoAsync(_productoId);
        Assert.Equal(150_000m, producto.PrecioVenta);
        Assert.Null(producto.PrecioVentaUsd);
        var configuracion = await ConfiguracionAsync();
        Assert.Equal((ModoMonetario.Pesos, 2, (decimal?)null),
            (configuracion.Modo, configuracion.EpocaMonetaria, configuracion.CompraAplicada));
        var item = await _context.ConversionesMonetariasItems.AsNoTracking()
            .SingleAsync(i => i.Conversion.Tipo == TipoConversionMonetaria.Reversion
                              && i.Entidad == EntidadConvertida.Producto && i.RegistroId == _productoId
                              && i.Campo == nameof(Producto.PrecioVenta));
        Assert.Equal((100_000m, (decimal?)100m, 150_000m), (item.ArsAnterior, item.UsdAnterior, item.ArsResultante));
    }

    [Fact]
    public async Task Revertir_DependeDeResolverLotes()
    {
        await ActivarAsync(1000m);
        var lote = await Precios().SimularCambioMasivoAsync("pendiente", TipoCambio.PorcentajeSobrePrecioActual,
            TipoAplicacion.Aumento, 10m, [_listaId]);

        var bloqueada = await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion);
        Assert.Single(bloqueada.Bloqueos, b => b.Contains("lote(s)"));
        Assert.DoesNotContain(bloqueada.Bloqueos, b => b.Contains("laboratorio"));

        await Precios().CancelarBatchAsync(lote.Id, "t", await VersionDeLoteAsync(lote.Id), "no va");
        Assert.True((await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion)).PuedeEjecutarse);
    }

    [Fact]
    public async Task RevaluacionAutomatica_SoloConCotizacionVigenteYCuandoEstaHabilitada()
    {
        await ActivarAsync(1000m);
        await CotizarAsync(1100m);
        Assert.Null(await Conversiones().RevaluarSiCorrespondeAsync());

        var configuracion = await _context.ConfiguracionesMoneda.SingleAsync();
        configuracion.RevaluacionAutomatica = true;
        await _context.SaveChangesAsync();
        var resultado = await Conversiones().RevaluarSiCorrespondeAsync();

        Assert.True(resultado!.Exitoso, resultado.Mensaje);
        Assert.Equal(110_000m, (await ProductoAsync(_productoId)).PrecioVenta);
        Assert.True((await _context.ConversionesMonetarias.AsNoTracking().OrderBy(c => c.Id).LastAsync()).Automatica);
        Assert.Null(await Conversiones().RevaluarSiCorrespondeAsync());

        await _context.Database.ExecuteSqlRawAsync("DELETE FROM CotizacionesDolar");
        await CotizarAsync(1200m, DateTime.UtcNow.AddDays(-10));
        Assert.Null(await Conversiones().RevaluarSiCorrespondeAsync());
        Assert.Equal(110_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    [Fact]
    public async Task RevaluacionAutomatica_Bloqueada_AvisaUnaSolaVezMientrasNoSeLea()
    {
        await ActivarAsync(1000m);
        var configuracion = await _context.ConfiguracionesMoneda.SingleAsync();
        configuracion.RevaluacionAutomatica = true;
        _context.MercadoLibreConfiguraciones.Add(new MercadoLibreConfiguracion { SyncAutomaticaPrecio = true });
        await _context.SaveChangesAsync();
        await CotizarAsync(1100m);

        var primero = await Conversiones().RevaluarSiCorrespondeAsync();
        var segundo = await Conversiones().RevaluarSiCorrespondeAsync();

        Assert.False(primero!.Exitoso);
        Assert.False(segundo!.Exitoso);
        Assert.Equal(1, _notificaciones.Creadas);
        Assert.Equal(100_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    // ------------------------------------------------------------------ escrituras en modo dolarizado

    [Fact]
    public async Task Dolarizado_PrecioEnPesosSinDeclararCotizacion_SeRechaza()
    {
        await ActivarAsync(1000m);
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.PrecioVenta = 120_000m;

        await Assert.ThrowsAsync<ProyeccionPreciosException>(() => _context.SaveChangesAsync());
        _context.ChangeTracker.Clear();
        Assert.Equal(100_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    [Fact]
    public async Task Dolarizado_FormularioAbiertoAntesDeRevaluar_SeRechaza()
    {
        await ActivarAsync(1000m);
        var tokenViejo = (await ReferenciaMonetaria.LeerAsync(_context)).Token;
        await CotizarAsync(1100m);
        Assert.True((await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Revaluacion))).Exitoso);

        _context.IngresoEnPesosDeclarado = tokenViejo;
        var servicio = await _context.ServiciosVentaPrecios.FirstAsync();
        servicio.Precio += 1m;

        await Assert.ThrowsAsync<ProyeccionPreciosException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task Dolarizado_PrecioEnPesosDeclarado_DerivaElUsd_YLoQueNoCambiaConservaSuReferencia()
    {
        await ActivarAsync(1000m);
        await DeclararAsync();
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.PrecioVenta = 123_456.789m;

        await _context.SaveChangesAsync();

        producto = await ProductoAsync(_productoId);
        Assert.Equal(123_456.79m, producto.PrecioVenta);
        Assert.Equal(123.45679m, producto.PrecioVentaUsd);
        Assert.Equal(70m, producto.PrecioCompraUsd);
    }

    [Fact]
    public async Task Dolarizado_EntidadDesconectadaSinReferencia_NoLaBorra()
    {
        await ActivarAsync(1000m);
        var desconectada = await ProductoAsync(_productoId);
        desconectada.PrecioVentaUsd = null;
        desconectada.Nombre = "Renombrado";
        _context.ChangeTracker.Clear();
        _context.Productos.Update(desconectada);

        await _context.SaveChangesAsync();

        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
    }

    [Fact]
    public async Task Dolarizado_CambiarStockNoTocaPrecios()
    {
        await ActivarAsync(1000m);
        var producto = await _context.Productos.SingleAsync(p => p.Id == _productoId);
        producto.StockActual += 5;

        await _context.SaveChangesAsync();

        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
    }

    [Fact]
    public async Task Dolarizado_EditarEnDolares_DerivaPesosYRegistraHistorial()
    {
        await ActivarAsync(1000m);
        var producto = await ProductoAsync(_productoId);
        var servicio = new ReferenciaPreciosService(_context, new AuditoriaEnContexto(_context));

        var resultado = await servicio.GuardarProductoAsync(
            _productoId, new ValoresProductoUsd(110.12345678m, 70m, 0m, 0m, 0m), true, producto.RowVersion,
            (await ReferenciaMonetaria.LeerAsync(_context)).Token, "t");

        Assert.True(resultado.Exitoso, resultado.Mensaje);
        producto = await ProductoAsync(_productoId);
        Assert.Equal((110_123.46m, (decimal?)110.12345678m), (producto.PrecioVenta, producto.PrecioVentaUsd));
        var historial = await _context.PreciosHistoricos.AsNoTracking().SingleAsync();
        Assert.Equal(((decimal?)100m, (decimal?)110.12345678m, (int?)1),
            (historial.PrecioVentaAnteriorUsd, historial.PrecioVentaNuevoUsd, historial.EpocaMonetaria));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dolarizado_ActualizacionParcial_NoPisaLaReferenciaDeLoQueNoSeEnvio(bool enDolares)
    {
        await ActivarAsync(1000m);
        var guardado = await _context.ServiciosVentaPrecios.AsNoTracking().OrderBy(s => s.Id).FirstAsync();
        await DeclararAsync();
        // Entidad adjunta con solo la identidad: el resto queda en su valor predeterminado y EF no lo escribe.
        var parcial = new ServicioVentaPrecio { Id = guardado.Id, Tipo = guardado.Tipo, RowVersion = guardado.RowVersion };
        _context.Attach(parcial);
        if (enDolares)
            parcial.PrecioUsd = 8m;
        else
            parcial.Precio = 8_000m;

        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        var fila = await _context.ServiciosVentaPrecios.AsNoTracking().SingleAsync(s => s.Id == guardado.Id);
        Assert.Equal((8_000m, (decimal?)8m), (fila.Precio, fila.PrecioUsd));
        Assert.Equal((guardado.Costo, guardado.CostoUsd), (fila.Costo, fila.CostoUsd));
    }

    [Fact]
    public async Task Dolarizado_ActualizacionParcialQueLlevaUnImporteACero_EscribeAmbasColumnas()
    {
        await ActivarAsync(1000m);
        var guardado = await _context.ServiciosVentaPrecios.AsNoTracking().OrderBy(s => s.Id).FirstAsync();
        var parcial = new ServicioVentaPrecio { Id = guardado.Id, Tipo = guardado.Tipo, RowVersion = guardado.RowVersion };
        _context.Attach(parcial);
        parcial.CostoUsd = 0m;

        await _context.SaveChangesAsync();

        var fila = await _context.ServiciosVentaPrecios.AsNoTracking().SingleAsync(s => s.Id == guardado.Id);
        Assert.Equal((0m, (decimal?)0m), (fila.Costo, fila.CostoUsd));
        Assert.Equal((guardado.Precio, guardado.PrecioUsd), (fila.Precio, fila.PrecioUsd));
    }

    [Fact]
    public async Task Dolarizado_EdicionDeProductoRechazada_NoDejaHistorialNiEventos()
    {
        await ActivarAsync(1000m);
        var tokenViejo = (await ReferenciaMonetaria.LeerAsync(_context)).Token;
        await RevaluarAsync(1100m);
        _context.ChangeTracker.Clear();
        var edicion = await ProductoAsync(_productoId);
        edicion.PrecioVenta = 130_000m;
        _context.IngresoEnPesosDeclarado = tokenViejo;
        var servicio = new ProductoService(
            _context, NullLogger<ProductoService>.Instance,
            new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance),
            new UsuarioDePrueba(), new PrecioVigenteResolver(_context));

        // Sin transacción del llamador: el propio servicio tiene que dejar todo o nada.
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => servicio.UpdateAsync(edicion));

        _context.ChangeTracker.Clear();
        Assert.Equal(0, await _context.PreciosHistoricos.CountAsync());
        Assert.Equal(0, await _context.CambioPrecioEventos.CountAsync());
        Assert.Equal(110_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    [Theory]
    [InlineData("cotizacion-vieja")]
    [InlineData("version-de-fila")]
    public async Task EdicionRechazada_DentroDeUnaTransaccionAjenaQueConfirma_NoDejaNada_YElContextoSirve(string causa)
    {
        await ActivarAsync(1000m);
        var tokenViejo = (await ReferenciaMonetaria.LeerAsync(_context)).Token;
        await RevaluarAsync(1100m);
        _context.ChangeTracker.Clear();
        var edicion = await ProductoAsync(_productoId);
        edicion.PrecioVenta = 130_000m;
        if (causa == "version-de-fila")
        {
            await DeclararAsync();
            edicion.RowVersion = [9, 9, 9, 9, 9, 9, 9, 9];
        }
        else
        {
            _context.IngresoEnPesosDeclarado = tokenViejo;
        }

        var servicio = new ProductoService(
            _context, NullLogger<ProductoService>.Instance,
            new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance),
            new UsuarioDePrueba(), new PrecioVigenteResolver(_context));

        await using (var ajena = await _context.Database.BeginTransactionAsync())
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => servicio.UpdateAsync(edicion));
            // El llamador decide seguir con otra cosa y confirmar su transacción.
            await ajena.CommitAsync();
        }

        // Sin limpiar el contexto: un guardado posterior no puede arrastrar restos de la edición rechazada.
        Assert.Equal(0, await _context.SaveChangesAsync());
        Assert.Equal(0, await _context.PreciosHistoricos.AsNoTracking().CountAsync());
        Assert.Equal(0, await _context.CambioPrecioEventos.AsNoTracking().CountAsync());
        Assert.Equal(110_000m, (await ProductoAsync(_productoId)).PrecioVenta);
    }

    [Theory]
    [InlineData("INSERT")]
    [InlineData("UPDATE")]
    public async Task FalloDelHistorial_DentroDeUnaTransaccionAjenaQueConfirma_NuncaDejaUnaEdicionAMedias(string momento)
    {
        await ActivarAsync(1000m);
        _context.ChangeTracker.Clear();
        await DeclararAsync();
        var edicion = await ProductoAsync(_productoId);
        edicion.PrecioVenta = 130_000m;
        await _context.Database.ExecuteSqlRawAsync(
            $"CREATE TRIGGER falla_historial BEFORE {momento} ON PreciosHistoricos BEGIN SELECT RAISE(ABORT, 'falla'); END");
        var servicio = new ProductoService(
            _context, NullLogger<ProductoService>.Instance,
            new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance),
            new UsuarioDePrueba(), new PrecioVigenteResolver(_context));

        var fallo = false;
        await using (var ajena = await _context.Database.BeginTransactionAsync())
        {
            try { await servicio.UpdateAsync(edicion); }
            catch (DbUpdateException) { fallo = true; }
            await ajena.CommitAsync();
        }

        await _context.Database.ExecuteSqlRawAsync("DROP TRIGGER falla_historial");
        Assert.Equal(0, await _context.SaveChangesAsync());
        var producto = await ProductoAsync(_productoId);
        var historiales = await _context.PreciosHistoricos.AsNoTracking().ToListAsync();
        var eventos = await _context.CambioPrecioEventos.AsNoTracking().CountAsync();
        if (fallo)
        {
            Assert.Equal(100_000m, producto.PrecioVenta);
            Assert.Empty(historiales);
            Assert.Equal(0, eventos);
        }
        else
        {
            // Solo es aceptable si la edición quedó entera, historial con referencias incluido.
            Assert.Equal(130_000m, producto.PrecioVenta);
            Assert.Equal(producto.PrecioVentaUsd, Assert.Single(historiales).PrecioVentaNuevoUsd);
            Assert.Equal(1, eventos);
        }
    }

    [Fact]
    public async Task EdicionAceptada_RegistraHistorialConLasReferenciasQueQuedaronGuardadas()
    {
        await ActivarAsync(1000m);
        await DeclararAsync();
        var edicion = await ProductoAsync(_productoId);
        edicion.PrecioVenta = 123_456.789m;
        var servicio = new ProductoService(
            _context, NullLogger<ProductoService>.Instance,
            new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance),
            new UsuarioDePrueba(), new PrecioVigenteResolver(_context));

        await servicio.UpdateAsync(edicion);

        var producto = await ProductoAsync(_productoId);
        var historial = await _context.PreciosHistoricos.AsNoTracking().SingleAsync();
        Assert.Equal((100_000m, producto.PrecioVenta), (historial.PrecioVentaAnterior, historial.PrecioVentaNuevo));
        Assert.Equal(((decimal?)100m, producto.PrecioVentaUsd), (historial.PrecioVentaAnteriorUsd, historial.PrecioVentaNuevoUsd));
        Assert.Equal((producto.PrecioCompraUsd, producto.PrecioCompraUsd),
            (historial.PrecioCompraAnteriorUsd, historial.PrecioCompraNuevoUsd));
        var detalle = await _context.CambioPrecioEventos.AsNoTracking().SelectMany(e => e.Detalles).SingleAsync();
        Assert.Equal(producto.PrecioVentaUsd, detalle.PrecioNuevoUsd);
    }

    // ------------------------------------------------------------------ cambios directos, lotes e historiales

    [Fact]
    public async Task CambioDirecto_DespuesDeRevaluar_SeRevierteEnDolares()
    {
        await ActivarAsync(1000m);
        var evento = await CambioDirectoAsync(10m, listaId: null);
        await RevaluarAsync(1500m);

        var (exitoso, mensaje, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);

        Assert.True(exitoso, mensaje);
        var producto = await ProductoAsync(_productoId);
        Assert.Equal((150_000m, (decimal?)100m), (producto.PrecioVenta, producto.PrecioVentaUsd));
    }

    [Fact]
    public async Task CambioDirectoSobreLista_AlRevertirRestauraListaYPrecioBase()
    {
        // La lista (90.000) difiere del precio base (100.000).
        await ActivarAsync(1000m);
        var evento = await CambioDirectoAsync(10m, _listaId);
        Assert.Equal(99m, (await FilaVigenteAsync()).PrecioUsd);
        // N-04: el cambio sobre la lista no toca el precio base (antes también pasaba a 99 USD) ni deja su historial.
        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
        await RevaluarAsync(1500m);

        var (exitoso, mensaje, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);

        Assert.True(exitoso, mensaje);
        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
        var fila = await FilaVigenteAsync();
        Assert.Equal(((decimal?)90m, (decimal?)65m, 135_000m, 97_500m), (fila.PrecioUsd, fila.CostoUsd, fila.Precio, fila.Costo));
        Assert.Empty(await _context.PreciosHistoricos.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task CambioDirectoSobreLista_AnteriorALaCorreccion_SeDeshaceEnteroConElBaseQueGuardo()
    {
        // N-04: un evento viejo sobre una lista también había pisado el base (99 USD) y dejado su historial; en dólares el
        // detalle guardó el base anterior, así que deshacerlo restaura base y lista como antes.
        await ActivarAsync(1000m);
        var evento = await CambioDirectoAsync(10m, _listaId);
        var e = await _context.CambioPrecioEventos.AsNoTracking().SingleAsync(x => x.Id == evento);
        await _context.Productos.Where(p => p.Id == _productoId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioVentaUsd, 99m).SetProperty(p => p.PrecioVenta, 99_000m));
        _context.PreciosHistoricos.Add(new PrecioHistorico
        {
            ProductoId = _productoId, PrecioCompraAnterior = 70_000m, PrecioCompraNuevo = 70_000m,
            PrecioVentaAnterior = 90_000m, PrecioVentaNuevo = 99_000m, PrecioVentaAnteriorUsd = 90m, PrecioVentaNuevoUsd = 99m,
            MotivoCambio = e.Motivo, FechaCambio = e.Fecha, UsuarioModificacion = "t", PuedeRevertirse = false
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var (exitoso, mensaje, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);

        Assert.True(exitoso, mensaje);
        Assert.Equal(100m, (await ProductoAsync(_productoId)).PrecioVentaUsd);
        Assert.Equal(90m, (await FilaVigenteAsync()).PrecioUsd);
    }

    [Fact]
    public async Task CambioDirectoSobreLista_ConLaListaCambiadaDespues_NoSeRevierte()
    {
        await ActivarAsync(1000m);
        var evento = await CambioDirectoAsync(10m, _listaId);
        await DeclararAsync();
        await Precios().SetPrecioManualAsync(_productoId, _listaId, 95_000m, 65_000m);

        var (exitoso, _, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);

        Assert.False(exitoso);
        Assert.Equal(95m, (await FilaVigenteAsync()).PrecioUsd);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reversiones_NoCruzanUnaActivacionNiUnaDesactivacion(bool cambioEnDolares)
    {
        if (cambioEnDolares)
            await ActivarAsync(1000m);
        var evento = await CambioDirectoAsync(10m, listaId: null);
        var historial = (await _context.PreciosHistoricos.AsNoTracking().SingleAsync()).Id;
        if (cambioEnDolares)
            Assert.True((await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion))).Exitoso);
        else
            await ActivarAsync(1000m);
        var antes = await FotoPesosAsync();

        var (exitoso, mensaje, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);
        _context.ChangeTracker.Clear();
        var porHistorial = await new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance)
            .RevertirCambioAsync(historial);

        Assert.False(exitoso);
        Assert.Contains("anterior a una activación", mensaje);
        Assert.False(porHistorial);
        Assert.Equal(antes, await FotoPesosAsync());
    }

    [Fact]
    public async Task Historial_EnDolares_SeRevierteTrasRevaluarYRestauraLaReferencia()
    {
        await ActivarAsync(1000m);
        await CambioDirectoAsync(10m, listaId: null);
        await RevaluarAsync(1500m);
        var historial = (await _context.PreciosHistoricos.AsNoTracking().SingleAsync()).Id;

        Assert.True(await new PrecioHistoricoService(_context, NullLogger<PrecioHistoricoService>.Instance)
            .RevertirCambioAsync(historial));

        var producto = await ProductoAsync(_productoId);
        Assert.Equal((150_000m, (decimal?)100m), (producto.PrecioVenta, producto.PrecioVentaUsd));
    }

    [Fact]
    public async Task Lote_SimuladoAntesDeRevaluar_SeAplicaDesdeElUsdYSeRevierte()
    {
        await ActivarAsync(1000m);
        var lote = await SimularYAprobarAsync(10m);
        await RevaluarAsync(1500m);

        await Precios().AplicarBatchAsync(lote, "t", await VersionDeLoteAsync(lote));

        var fila = await FilaVigenteAsync();
        // 90 USD + 10 % = 99 USD: a 1500, no a los 99.000 simulados con 1000.
        Assert.Equal(((decimal?)99m, 148_500m, 97_500m), (fila.PrecioUsd, fila.Precio, fila.Costo));

        await Precios().RevertirBatchAsync(lote, "t", await VersionDeLoteAsync(lote), "vuelta atrás");

        fila = await FilaVigenteAsync();
        Assert.Equal(((decimal?)90m, 135_000m), (fila.PrecioUsd, fila.Precio));
    }

    [Fact]
    public async Task Lote_ConVigenciaFutura_SeRechazaEnModoDolarizado()
    {
        await ActivarAsync(1000m);
        var lote = await SimularYAprobarAsync(10m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await Precios().AplicarBatchAsync(lote, "t", await VersionDeLoteAsync(lote), DateTime.UtcNow.AddDays(3)));

        Assert.Contains("vigencia futura", error.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(90m, (await FilaVigenteAsync()).PrecioUsd);
    }

    [Fact]
    public async Task Lote_ConUnPrecioCambiadoDespues_NoSeRevierte()
    {
        await ActivarAsync(1000m);
        var lote = await SimularYAprobarAsync(10m);
        await Precios().AplicarBatchAsync(lote, "t", await VersionDeLoteAsync(lote));
        await DeclararAsync();
        await Precios().SetPrecioManualAsync(_productoId, _listaId, 95_000m, 65_000m);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await Precios().RevertirBatchAsync(lote, "t", await VersionDeLoteAsync(lote), "vuelta atrás"));

        _context.ChangeTracker.Clear();
        Assert.Equal(95m, (await FilaVigenteAsync()).PrecioUsd);
    }

    [Fact]
    public async Task Lote_ConUnCambioDirectoSobreLaListaDeshecho_SeRevierteDespues()
    {
        // Como en pesos (N02_CambioDirectoSobreLaListaDeshecho_DejaDeshacerElLoteDespues): la fila que vuelve al deshacer el cambio
        // directo es el precio que dejó el lote y conserva su BatchId.
        await ActivarAsync(1000m);
        var lote = await SimularYAprobarAsync(10m);
        await Precios().AplicarBatchAsync(lote, "t", await VersionDeLoteAsync(lote));
        var evento = await CambioDirectoAsync(10m, _listaId);
        var (deshecho, mensaje, _) = await Precios().RevertirCambioPrecioEventoAsync(evento);
        Assert.True(deshecho, mensaje);

        _context.ChangeTracker.Clear();
        var restaurada = await FilaVigenteAsync();
        Assert.Equal(((decimal?)99m, (int?)lote), (restaurada.PrecioUsd, restaurada.BatchId));

        await Precios().RevertirBatchAsync(lote, "t", await VersionDeLoteAsync(lote), "vuelta atrás");

        _context.ChangeTracker.Clear();
        Assert.Equal(90m, (await FilaVigenteAsync()).PrecioUsd);
    }

    [Fact]
    public async Task Lote_ConUnPrecioCambiadoDespuesDeSimular_NoSeAplica()
    {
        // N-03: en dólares se compara la referencia en USD (una revaluación no bloquea; un precio manual sí).
        await ActivarAsync(1000m);
        var lote = await SimularYAprobarAsync(10m);
        await DeclararAsync();
        await Precios().SetPrecioManualAsync(_productoId, _listaId, 95_000m, 65_000m);
        _context.ChangeTracker.Clear();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await Precios().AplicarBatchAsync(lote, "t", await VersionDeLoteAsync(lote)));

        Assert.StartsWith(PrecioService.MensajeLoteDesactualizado, error.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(95m, (await FilaVigenteAsync()).PrecioUsd);
        Assert.Equal(EstadoBatch.Aprobado, (await _context.PriceChangeBatches.AsNoTracking().SingleAsync(b => b.Id == lote)).Estado);
    }

    // ------------------------------------------------------------------ apoyo

    private ConversionMonetariaService Conversiones()
    {
        var reloj = new RelojComercial(TimeProvider.System);
        var auditoria = new AuditoriaEnContexto(_context);
        var dolar = new DolarCotizacionService(
            _context, [], reloj, auditoria, null!, new DolarActualizacionCandado(),
            NullLogger<DolarCotizacionService>.Instance);
        return new ConversionMonetariaService(
            _context, dolar, reloj, auditoria, _notificaciones, NullLogger<ConversionMonetariaService>.Instance);
    }

    private PrecioService Precios() => new(
        _context, NullLogger<PrecioService>.Instance, new UsuarioDePrueba(), new ConfigurationBuilder().Build());

    private async Task CotizarAsync(decimal compra, DateTime? fechaDato = null, bool confirmaVariacion = false)
    {
        _ = confirmaVariacion;
        var fecha = fechaDato ?? DateTime.UtcNow.AddMinutes(-1);
        // Cada cotización nueva tiene que quedar como la más reciente.
        await Task.Delay(5);
        _context.CotizacionesDolar.Add(new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra, Venta = compra + 50m, FechaDatoUtc = fecha,
            RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
    }

    private Task<ResultadoConversion> ConfirmarAsync(
        VistaPreviaConversion vista, Guid? clave = null, ActorConversion? actor = null) =>
        Conversiones().EjecutarAsync(
            new PedidoConversion(vista.Tipo, vista.Huella, clave ?? Guid.NewGuid(), Motivo, false), actor ?? SuperAdmin);

    private async Task ActivarAsync(decimal compra)
    {
        await CotizarAsync(compra);
        var resultado = await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Activacion));
        Assert.True(resultado.Exitoso, resultado.Mensaje);
    }

    private async Task RevaluarAsync(decimal compra)
    {
        await CotizarAsync(compra);
        var resultado = await ConfirmarAsync(await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Revaluacion));
        Assert.True(resultado.Exitoso, resultado.Mensaje);
    }

    private async Task DeclararAsync() =>
        _context.IngresoEnPesosDeclarado = (await ReferenciaMonetaria.LeerAsync(_context)).Token;

    private async Task<int> CambioDirectoAsync(decimal porcentaje, int? listaId)
    {
        _context.ChangeTracker.Clear();
        var resultado = await Precios().AplicarCambioPrecioDirectoAsync(new AplicarCambioPrecioDirectoViewModel
        {
            Alcance = "seleccionados", ProductoIdsText = _productoId.ToString(), ValorPorcentaje = porcentaje,
            ListaPrecioId = listaId
        });
        Assert.True(resultado.Exitoso, resultado.Mensaje);
        _context.ChangeTracker.Clear();
        return resultado.CambioPrecioEventoId!.Value;
    }

    private async Task<int> SimularYAprobarAsync(decimal porcentaje)
    {
        var lote = await Precios().SimularCambioMasivoAsync("lote", TipoCambio.PorcentajeSobrePrecioActual,
            TipoAplicacion.Aumento, porcentaje, [_listaId], productoIds: [_productoId]);
        await Precios().AprobarBatchAsync(lote.Id, "t", await VersionDeLoteAsync(lote.Id));
        _context.ChangeTracker.Clear();
        return lote.Id;
    }

    private async Task<byte[]> VersionDeLoteAsync(int id) =>
        (await _context.PriceChangeBatches.AsNoTracking().SingleAsync(b => b.Id == id)).RowVersion;

    private Task<Producto> ProductoAsync(int id) => _context.Productos.AsNoTracking().SingleAsync(p => p.Id == id);

    private Task<ProductoPrecioLista> FilaVigenteAsync() => _context.ProductosPrecios.AsNoTracking()
        .SingleAsync(p => p.ProductoId == _productoId && p.ListaId == _listaId && p.EsVigente);

    private Task<ConfiguracionMoneda> ConfiguracionAsync() => _context.ConfiguracionesMoneda.AsNoTracking().SingleAsync();

    private async Task<string> FotoPesosAsync()
    {
        var productos = await _context.Productos.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
        var listas = await _context.ProductosPrecios.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
        var servicios = await _context.ServiciosVentaPrecios.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        return string.Join('|',
            productos.Select(p => $"P{p.Id}:{p.PrecioCompra:0.00}/{p.PrecioVenta:0.00}/{p.CostoEnvio:0.00}")
                .Concat(listas.Select(p => $"L{p.Id}:{p.Precio:0.00}/{p.Costo:0.00}"))
                .Concat(servicios.Select(s => $"S{s.Id}:{s.Precio:0.00}/{s.Costo:0.00}")));
    }

    private async Task AssertModoPesosAsync()
    {
        _context.ChangeTracker.Clear();
        Assert.Equal(ModoMonetario.Pesos, (await ConfiguracionAsync()).Modo);
        Assert.All(await _context.Productos.AsNoTracking().ToListAsync(), p => Assert.Null(p.PrecioVentaUsd));
        Assert.All(await _context.ProductosPrecios.AsNoTracking().ToListAsync(), p => Assert.Null(p.PrecioUsd));
        Assert.Equal(0, await _context.ConversionesMonetarias.CountAsync());
        Assert.Equal(0, await _context.ConversionesMonetariasItems.CountAsync());
    }

    private void Sembrar()
    {
        var categoria = new Categoria { Codigo = "CAT", Nombre = "Categoría" };
        var marca = new Marca { Codigo = "MAR", Nombre = "Marca" };
        var lista = new ListaPrecio { Codigo = "L1", Nombre = "Mayorista", Activa = true };
        _context.AddRange(categoria, marca, lista);
        _context.SaveChanges();
        var producto = new Producto
        {
            Codigo = "A1", Nombre = "Producto uno", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 70_000m, PrecioVenta = 100_000m
        };
        var barato = new Producto
        {
            Codigo = "A2", Nombre = "Producto barato", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 12.34m, PrecioVenta = 19.99m
        };
        _context.AddRange(producto, barato);
        _context.SaveChanges();
        _context.ProductosPrecios.Add(new ProductoPrecioLista
        {
            ProductoId = producto.Id, ListaId = lista.Id, VigenciaDesde = DateTime.UtcNow.AddDays(-1),
            Precio = 90_000m, Costo = 65_000m, MargenValor = 25_000m, MargenPorcentaje = 38.46m, EsVigente = true
        });
        if (!_context.ServiciosVentaPrecios.Any())
            _context.ServiciosVentaPrecios.Add(new ServicioVentaPrecio
            {
                Tipo = TipoServicioVenta.EnvioCiudad, Precio = 5_000m, Costo = 3_000m
            });
        _context.SaveChanges();
        (_listaId, _productoId, _otroProductoId) = (lista.Id, producto.Id, barato.Id);
        _context.ChangeTracker.Clear();
    }

    private async Task<int> SembrarListaCerradaAsync()
    {
        var fila = new ProductoPrecioLista
        {
            ProductoId = _productoId, ListaId = _listaId, VigenciaDesde = DateTime.UtcNow.AddDays(-30),
            VigenciaHasta = DateTime.UtcNow.AddDays(-2), Precio = 50_000m, Costo = 40_000m, EsVigente = false
        };
        _context.ProductosPrecios.Add(fila);
        await _context.SaveChangesAsync();
        return fila.Id;
    }

    private async Task<int> SembrarVentaAsync(decimal costo)
    {
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = "30111222", Nombre = "Cliente", Apellido = "Prueba",
            Telefono = "1", Domicilio = "x"
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        var venta = new Venta
        {
            Numero = "V-1", ClienteId = cliente.Id, FechaVenta = DateTime.UtcNow.AddDays(-3), Total = 100_000m,
            Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo
        };
        venta.Detalles.Add(new VentaDetalle
        {
            ProductoId = _productoId, Cantidad = 1, PrecioUnitario = 100_000m, Subtotal = 100_000m,
            CostoUnitarioAlMomento = costo, CostoTotalAlMomento = costo
        });
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        return venta.Detalles.Single().Id;
    }


    /// <summary>Guarda el aviso en la base, que es contra lo que se evita repetirlo.</summary>
    private sealed class NotificacionesEnBase(AppDbContext context) : INotificacionService
    {
        public int Creadas { get; private set; }

        public async Task CrearNotificacionParaRolAsync(string rol, TipoNotificacion tipo, string titulo, string mensaje,
            string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media)
        {
            Creadas++;
            context.Notificaciones.Add(new Notificacion
            {
                UsuarioDestino = rol, Tipo = tipo, Titulo = titulo, Mensaje = mensaje, FechaNotificacion = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        public Task<Notificacion> CrearNotificacionAsync(CrearNotificacionViewModel model) => throw new NotSupportedException();
        public Task<ListaNotificacionesViewModel> ObtenerResumenNotificacionesAsync(string usuario) => throw new NotSupportedException();
        public Task CrearNotificacionParaUsuarioAsync(string usuario, TipoNotificacion tipo, string titulo, string mensaje, string? url = null, PrioridadNotificacion prioridad = PrioridadNotificacion.Media) => throw new NotSupportedException();
        public Task<List<NotificacionViewModel>> ObtenerNotificacionesUsuarioAsync(string usuario, bool soloNoLeidas = false, int limite = 50) => throw new NotSupportedException();
        public Task<int> ObtenerCantidadNoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task<Notificacion?> ObtenerNotificacionPorIdAsync(int id) => throw new NotSupportedException();
        public Task MarcarComoLeidaAsync(int notificacionId, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task MarcarTodasComoLeidasAsync(string usuario) => throw new NotSupportedException();
        public Task EliminarNotificacionAsync(int id, string usuario, byte[]? rowVersion = null) => throw new NotSupportedException();
        public Task LimpiarNotificacionesAntiguasAsync(int diasAntiguedad = 30) => throw new NotSupportedException();
    }

    private sealed class FallaInyectada : SaveChangesInterceptor
    {
        public bool FallarAlAuditarConversion { get; set; }

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            // Falla DESPUÉS de escribir todo y antes del commit: el caso más exigente para la atomicidad.
            if (FallarAlAuditarConversion
                && eventData.Context!.ChangeTracker.Entries<ConversionMonetaria>().Any())
                throw new TimeoutException("Conexión interrumpida (simulada).");
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class EntornoDePrueba(string nombre) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "pruebas";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class UsuarioDePrueba : ICurrentUserService
    {
        public string GetUsername() => "tester";
        public string GetUserId() => "tester-id";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => true;
        public bool HasPermission(string modulo, string accion) => true;
        public string? GetIpAddress() => "127.0.0.1";
    }

    private sealed class AuditoriaEnContexto(AppDbContext context) : ISeguridadAuditoriaService
    {
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
            context.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
            {
                Modulo = modulo, Accion = accion, Entidad = entidad, Detalle = detalle, UsuarioNombre = "tester"
            });

        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null) =>
            throw new NotSupportedException();

        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null,
            string? accion = null, DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            throw new NotSupportedException();
    }
}
