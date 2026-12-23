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
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// VTA-UX-01, criterio del propietario: en un cambio por otro producto, la diferencia es lo que se lleva menos lo que devuelve, los dos a precio
/// de hoy. Si cuesta más, el cliente paga en efectivo o por transferencia; si cuesta menos, se le devuelve el saldo (nunca más de lo que pagó) en
/// efectivo o con nota de crédito; si cuesta lo mismo, no se mueve dinero. Caja real en pesos, libro de dólares real y auditoría real, sobre SQLite.
/// </summary>
public sealed class DevolucionCambioDiferenciaTests : IDisposable
{
    private const decimal Cotizacion = 1_500m;
    private const int CotizacionId = 91;
    private const string Cajero = "cajero";

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly CajaDolaresService _dolares;
    private readonly DevolucionService _devoluciones;

    public DevolucionCambioDiferenciaTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
        _dolares = new CajaDolaresService(_context, new PermiteDolares(), new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance,
            new CotizacionFija());
        var usuario = new UsuarioCajero();
        _devoluciones = new DevolucionService(_context, new MovimientoStockService(_context, NullLogger<MovimientoStockService>.Instance),
            usuario, NullLogger<DevolucionService>.Instance, _caja,
            new SeguridadAuditoriaService(_context, usuario, NullLogger<SeguridadAuditoriaService>.Instance), _dolares);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ---------------------------------------------------------------- cuesta más

    [Fact]
    public async Task CuestaMas_EnEfectivo_ElClientePagaLaDiferenciaEnTuCaja()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var venta = await VentaAsync(devuelto, 100m, apertura.Id);
        var dev = await CambioAsync(venta, devuelto, pagado: 100m);
        var realAntes = await _caja.CalcularSaldoRealAsync(apertura.Id);

        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!;
        Assert.Equal((100m, 150m, 50m, 5_000L, 50m, 0m), (vista.ValorDevuelto, vista.ValorSeLleva, vista.Diferencia, vista.Centavos, vista.ACobrar, vista.SaldoADevolver));
        var completada = await CompletarAsync(dev, Lleva(elegido), Eleccion(50m, medio: TipoPago.Efectivo));

        var cobro = Assert.Single(await DeLaDevolucionAsync(dev));
        Assert.Equal((TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.CobroCambioProducto, 50m, (TipoPago?)TipoPago.Efectivo),
            (cobro.Tipo, cobro.Concepto, cobro.Monto, cobro.TipoPago));
        Assert.Equal((EstadoAcreditacionMovimientoCaja?)EstadoAcreditacionMovimientoCaja.Acreditado, cobro.EstadoAcreditacion);
        Assert.Equal((apertura.Id, dev.NumeroDevolucion, (int?)null, "Efectivo"), (cobro.AperturaCajaId, cobro.Referencia, cobro.VentaId, cobro.MedioPagoDetalle));
        Assert.Equal(CajaService.ClaveCobroCambioProducto(dev.Id), cobro.IdempotencyKey);
        Assert.Contains(venta.Numero, cobro.Observaciones);
        Assert.True(CajaConciliacionBuilder.EsMovimientoFisico(cobro));
        Assert.Equal(realAntes + 50m, await _caja.CalcularSaldoRealAsync(apertura.Id));
        // No es un cobro de la venta de origen: lo cobrado por la venta sigue siendo lo mismo.
        Assert.Equal(100m, (await _context.MovimientosCaja.AsNoTracking().Where(IngresoVentaCaja.Directo(venta.Id)).Select(m => m.Monto).ToListAsync()).Sum());
        Assert.Equal((9m, 11m), (await StockAsync(elegido), await StockAsync(devuelto)));
        Assert.Empty(await _context.NotasCredito.ToListAsync());

        var constancia = await ConstanciaAsync(dev);
        Assert.Contains("ValorDevueltoHoy=100.00; ValorSeLlevaHoy=150.00; Diferencia=50.00; Resolucion=Cobro; Medio=Efectivo; Importe=50.00", constancia);
        var dinero = (await _devoluciones.ObtenerDineroDelCambioAsync(completada))!;
        Assert.Equal((50m, (TipoPago?)TipoPago.Efectivo, 0m, 0m), (dinero.Cobrado, dinero.MedioCobro, dinero.DevueltoEnPesos, dinero.EnNotaCredito));
    }

    [Fact]
    public async Task CuestaMas_PorTransferencia_QuedaPendienteDeAcreditar_ComoElCobroDeUnaVenta()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id), devuelto, pagado: 100m);
        var realAntes = await _caja.CalcularSaldoRealAsync(apertura.Id);

        await CompletarAsync(dev, Lleva(elegido), Eleccion(50m, medio: TipoPago.Transferencia));

        var cobro = Assert.Single(await DeLaDevolucionAsync(dev));
        Assert.Equal(((TipoPago?)TipoPago.Transferencia, (EstadoAcreditacionMovimientoCaja?)EstadoAcreditacionMovimientoCaja.Pendiente, "Transferencia"),
            (cobro.TipoPago, cobro.EstadoAcreditacion, cobro.MedioPagoDetalle));
        Assert.False(CajaConciliacionBuilder.EsMovimientoFisico(cobro));
        Assert.Equal(realAntes, await _caja.CalcularSaldoRealAsync(apertura.Id));

        // Se acredita como cualquier transferencia: recién ahí cuenta como dinero recibido.
        await _caja.AcreditarMovimientoAsync(cobro.Id, Cajero);
        Assert.Equal(realAntes + 50m, await _caja.CalcularSaldoRealAsync(apertura.Id));
    }

    [Fact]
    public async Task CuestaMas_HayQueDecirComoPaga_YSoloEnEfectivoOPorTransferencia()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id), devuelto, pagado: 100m);

        await RechazaSinMoverNadaAsync(dev, "Elegí cómo paga el cliente la diferencia: en efectivo o por transferencia.", Lleva(elegido), Eleccion(50m));
        await RechazaSinMoverNadaAsync(dev, "Elegí cómo paga el cliente la diferencia", Lleva(elegido), Eleccion(50m, medio: TipoPago.TarjetaCredito));
    }

    [Fact]
    public async Task CuestaMas_SinTuCajaAbierta_NoSeCompleta()
    {
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m), devuelto, pagado: 100m);

        await RechazaSinMoverNadaAsync(dev, "Abrí tu caja para cobrar la diferencia.", Lleva(elegido), Eleccion(50m, medio: TipoPago.Efectivo));
    }

    // ---------------------------------------------------------------- cuesta menos

    [Fact]
    public async Task CuestaMenos_EnEfectivo_ElSaldoSaleDeTuCaja()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(150m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 150m, apertura.Id), devuelto, pagado: 150m);

        var completada = await CompletarAsync(dev, Lleva(elegido), Eleccion(-50m, SaldoDeCambio.Reembolso));

        var egreso = Assert.Single(await DeLaDevolucionAsync(dev));
        Assert.Equal((TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.DevolucionCliente, 50m, (TipoPago?)TipoPago.Efectivo, (int?)null),
            (egreso.Tipo, egreso.Concepto, egreso.Monto, egreso.TipoPago, egreso.VentaId));
        var guardada = await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id);
        Assert.Equal((true, false), (guardada.RegistrarEgresoCaja, guardada.NotaCreditoGenerada));
        Assert.Empty(await _context.NotasCredito.ToListAsync());
        Assert.Contains("Diferencia=-50.00; Resolucion=Reembolso; Medio=Efectivo; Importe=50.00", await ConstanciaAsync(dev));
        Assert.Equal(50m, (await _devoluciones.ObtenerDineroDelCambioAsync(completada))!.DevueltoEnPesos);
    }

    [Fact]
    public async Task CuestaMenos_ConNotaDeCredito_LaNotaEsPorElSaldo_YNaceAlCompletar()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(150m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 150m, apertura.Id), devuelto, pagado: 150m);

        var completada = await CompletarAsync(dev, Lleva(elegido), Eleccion(-50m, SaldoDeCambio.NotaCredito));

        var nota = Assert.Single(await _context.NotasCredito.AsNoTracking().ToListAsync());
        Assert.Equal((dev.Id, dev.ClienteId, 50m, EstadoNotaCredito.Vigente), (nota.DevolucionId, nota.ClienteId, nota.MontoTotal, nota.Estado));
        Assert.False(string.IsNullOrWhiteSpace(nota.NumeroNotaCredito));
        var guardada = await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id);
        Assert.Equal((true, (int?)nota.Id), (guardada.NotaCreditoGenerada, guardada.NotaCreditoId));
        Assert.Empty(await DeLaDevolucionAsync(dev));
        Assert.Contains("Resolucion=NotaCredito", await ConstanciaAsync(dev));
        Assert.Equal(50m, (await _devoluciones.ObtenerDineroDelCambioAsync(completada))!.EnNotaCredito);
    }

    [Fact]
    public async Task CuestaMenos_NuncaSeDevuelveMasDeLoQuePagoPorLoQueDevuelve()
    {
        // Pagó $ 80; hoy lo que devuelve vale $ 150 y lo que se lleva, $ 30: la diferencia es $ 120, pero se le devuelven $ 80.
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(150m), await ProductoAsync(30m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 80m, apertura.Id), devuelto, pagado: 80m);

        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!;
        Assert.Equal((-120m, 80m, true), (vista.Diferencia, vista.SaldoADevolver, vista.SaldoConTope));
        Assert.Equal("Se le devuelve lo que pagó: hoy lo que devuelve vale más.", vista.Cuenta[2].Nota);
        await CompletarAsync(dev, Lleva(elegido), Eleccion(-120m, SaldoDeCambio.Reembolso));

        Assert.Equal(80m, Assert.Single(await DeLaDevolucionAsync(dev)).Monto);
    }

    [Fact]
    public async Task VentaQueNoPasoPorCaja_ElSaldoSoloSeDevuelveConNotaDeCredito()
    {
        var (devuelto, elegido) = (await ProductoAsync(150m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 150m, tipoPago: TipoPago.CuentaCorriente), devuelto, pagado: 150m);

        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!;
        Assert.False(vista.AdmiteReembolso);
        Assert.Equal("Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito.", vista.AyudaReembolso(cajaAbierta: true));
        await RechazaSinMoverNadaAsync(dev, "Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito.", Lleva(elegido),
            Eleccion(-50m, SaldoDeCambio.Reembolso));
        await RechazaSinMoverNadaAsync(dev, "Elegí cómo se le devuelve el saldo", Lleva(elegido), Eleccion(-50m));

        // Sin caja abierta: la nota de crédito no la necesita.
        await CompletarAsync(dev, Lleva(elegido), Eleccion(-50m, SaldoDeCambio.NotaCredito));
        Assert.Equal(50m, Assert.Single(await _context.NotasCredito.AsNoTracking().ToListAsync()).MontoTotal);
    }

    // ---------------------------------------------------------------- cuesta lo mismo, sin precio, precio cambiado

    [Fact]
    public async Task CuestaLoMismo_SeCompletaSinMoverDinero()
    {
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(50m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m), devuelto, pagado: 100m);

        var completada = await CompletarAsync(dev, Lleva(elegido, 2), null);

        Assert.Equal(EstadoDevolucion.Completada, completada.Estado);
        Assert.Empty(await DeLaDevolucionAsync(dev));
        Assert.Empty(await _context.NotasCredito.ToListAsync());
        Assert.Contains("Diferencia=0.00; Resolucion=SinDiferencia", await ConstanciaAsync(dev));
        Assert.Equal("Cuesta lo mismo que lo que devolvió: no hubo diferencia de precio.", (await _devoluciones.ObtenerDineroDelCambioAsync(completada))!.Frase);
    }

    [Fact]
    public async Task SinPrecioVigente_NoSeCompleta_YNoSeInventaUnValor()
    {
        var apertura = await AbrirAsync();
        var (devuelto, sinPrecio, elegido) = (await ProductoAsync(100m), await ProductoAsync(0m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id), devuelto, pagado: 100m);

        await RechazaSinMoverNadaAsync(dev, $"{sinPrecio.Nombre} no tiene precio vigente: hacé la devolución y una venta nueva.", Lleva(sinPrecio), null);

        // Lo que devuelve ya no se vende (dado de baja o inactivo): tampoco tiene precio de hoy.
        await _context.Productos.Where(p => p.Id == devuelto.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.Activo, false));
        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!;
        Assert.Equal(($"{devuelto.Nombre} no tiene precio vigente: hacé la devolución y una venta nueva.", (decimal?)null, (long?)null),
            (vista.Bloqueo, vista.ValorDevuelto, vista.Centavos));
        Assert.Equal((0m, 0m), (vista.ACobrar, vista.SaldoADevolver));
        await RechazaSinMoverNadaAsync(dev, $"{devuelto.Nombre} no tiene precio vigente", Lleva(elegido), null);
    }

    [Fact]
    public async Task ElPrecioCambioDesdeQueSeVio_PideConfirmarDeNuevo()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id), devuelto, pagado: 100m);
        Assert.Equal(5_000L, (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!.Centavos);

        await _context.Productos.Where(p => p.Id == elegido.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.PrecioVenta, 160m));

        await RechazaSinMoverNadaAsync(dev, "El precio cambió: revisá la diferencia y confirmá de nuevo.", Lleva(elegido), Eleccion(50m, medio: TipoPago.Efectivo));
        await RechazaSinMoverNadaAsync(dev, "Revisá la diferencia de precio y confirmá de nuevo.", Lleva(elegido), new CambioDiferenciaEleccion { Medio = TipoPago.Efectivo });
        await CompletarAsync(dev, Lleva(elegido), Eleccion(60m, medio: TipoPago.Efectivo));
        Assert.Equal(60m, Assert.Single(await DeLaDevolucionAsync(dev)).Monto);
    }

    // ---------------------------------------------------------------- dólares

    [Fact]
    public async Task VentaPactadaEnDolares_SoloSeCambiaPorAlgoQueCuesteLoMismo()
    {
        var apertura = await AbrirAsync();
        var (devuelto, caro, igual) = (await ProductoAsync(100m), await ProductoAsync(150m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id, pactadaEnDolares: true), devuelto, pagado: 100m);
        const string pactada =
            "En una venta pactada en dólares el cambio por otro producto solo se completa si cuesta lo mismo. Hacé la devolución y una venta nueva.";

        Assert.Equal(pactada, (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(caro)))!.Bloqueo);
        await RechazaSinMoverNadaAsync(dev, pactada, Lleva(caro), Eleccion(50m, medio: TipoPago.Efectivo));

        await CompletarAsync(dev, Lleva(igual), null);
        Assert.Empty(await DeLaDevolucionAsync(dev));
        Assert.Empty(await _context.MovimientosCajaDolares.Where(m => m.Tipo == TipoMovimientoCaja.Egreso).ToListAsync());
    }

    [Fact]
    public async Task VentaPagadaConBilletes_ElSaldoSaleEnDolares_YCuentaParaLoQueSeDevuelveDespues()
    {
        // Venta de $ 3.000 (X $ 1.005 + Y $ 1.995) cobrada con US$ 1 a $ 1.500 y $ 1.500 en pesos.
        var apertura = await AbrirAsync(pesos: 10_000m);
        var (x, y, z) = (await ProductoAsync(2_005m), await ProductoAsync(1_995m), await ProductoAsync(1_000m));
        var venta = await VentaAsync([(x, 1, 1_005m), (y, 1, 1_995m)], TipoPago.Efectivo, apertura.Id);
        await _dolares.RecibirAsync(new RecepcionDolares(apertura.Id, 1m, venta.Id, null, CotizacionId, Guid.NewGuid()), Cajero);

        // Cambio de X (hoy $ 2.005) por Z ($ 1.000): saldo $ 1.005, lo que pagó. El reparto devuelve US$ 0,34 ($ 510) y $ 495.
        var cambio = await CambioAsync(venta, x, pagado: 1_005m);
        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(cambio, Lleva(z)))!;
        Assert.Equal(new ReembolsoEnDolares(0.34m, 510m, Cotizacion), vista.SaldoEnDolares);
        Assert.StartsWith("Sale de tu caja: US$\u00a00,34 en billetes y ", vista.AyudaReembolso(cajaAbierta: true));
        await CompletarAsync(cambio, Lleva(z), Eleccion(-1_005m, SaldoDeCambio.Reembolso));

        // Después se reembolsa Y ($ 1.995): lo devuelto en el cambio cuenta como ya reembolsado y la venta cierra exacto con el dólar recibido.
        var reembolso = await DevolucionAsync(venta, y, pagado: 1_995m, TipoResolucionDevolucion.ReembolsoDinero);
        await _devoluciones.CompletarDevolucionAsync(reembolso.Id, reembolso.RowVersion);

        var dolares = await _context.MovimientosCajaDolares.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimientoCaja.Egreso && m.Concepto == ConceptoMovimientoCaja.DevolucionCliente).OrderBy(m => m.Id).ToListAsync();
        Assert.Equal(new[] { 0.34m, 0.66m }, dolares.Select(m => m.MontoUsd));
        Assert.Equal(new decimal?[] { 510m, 990m }, dolares.Select(m => m.EquivalentePesos));
        Assert.Equal(ReembolsoDolares.Clave(cambio.Id), dolares[0].IdempotencyKey);
        var pesos = await _context.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.DevolucionCliente).OrderBy(m => m.Id).Select(m => m.Monto).ToListAsync();
        Assert.Equal(new[] { 495m, 1_005m }, pesos);
        Assert.Equal(0m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
        var dinero = (await _devoluciones.ObtenerDineroDelCambioAsync(await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == cambio.Id)))!;
        Assert.Equal((495m, 0.34m), (dinero.DevueltoEnPesos, dinero.DevueltoEnDolares!.MontoUsd));
    }

    // ---------------------------------------------------------------- doble envío y consulta sin efectos

    [Fact]
    public async Task EnviadoDosVeces_CobraUnaSolaVez_YSacaUnaSolaVezDelStock()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(100m), await ProductoAsync(150m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 100m, apertura.Id), devuelto, pagado: 100m);

        await CompletarAsync(dev, Lleva(elegido), Eleccion(50m, medio: TipoPago.Efectivo));
        _context.ChangeTracker.Clear();
        var repetida = await Assert.ThrowsAsync<InvalidOperationException>(() => _devoluciones.CompletarDevolucionAsync(
            dev.Id, dev.RowVersion, Lleva(elegido), Eleccion(50m, medio: TipoPago.Efectivo)));
        Assert.Contains("Solo se pueden completar devoluciones aprobadas", repetida.Message);
        // Y si algo llegara a pedir el cobro otra vez, la clave de la devolución lo impide.
        _context.ChangeTracker.Clear();
        var otraVez = await Assert.ThrowsAsync<InvalidOperationException>(() => _caja.RegistrarCobroCambioProductoAsync(
            dev.Id, dev.NumeroDevolucion, dev.VentaId, "V", 50m, TipoPago.Efectivo, Cajero));
        Assert.Equal($"La devolución {dev.NumeroDevolucion} ya tiene cobrada su diferencia.", otraVez.Message);

        Assert.Single(await DeLaDevolucionAsync(dev));
        Assert.Single(await _context.MovimientosStock.AsNoTracking().Where(m => m.Referencia == dev.NumeroDevolucion && m.Tipo == TipoMovimiento.Salida).ToListAsync());
        Assert.Equal(9m, await StockAsync(elegido));
    }

    [Fact]
    public async Task LaConsultaDeLaDiferencia_NoEscribeNada()
    {
        var apertura = await AbrirAsync();
        var (devuelto, elegido) = (await ProductoAsync(150m), await ProductoAsync(100m));
        var dev = await CambioAsync(await VentaAsync(devuelto, 150m, apertura.Id), devuelto, pagado: 150m);
        var movimientos = await _context.MovimientosCaja.CountAsync();

        var faltaElegir = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, [new CambioEntregaRenglon { Cantidad = 1 }]))!;
        var vista = (await _devoluciones.ObtenerDiferenciaDeCambioAsync(dev, Lleva(elegido)))!;

        Assert.Equal((150m, (decimal?)null, "Falta elegirlo"), (faltaElegir.ValorDevuelto, faltaElegir.ValorSeLleva, faltaElegir.Cuenta[1].Importe));
        Assert.Equal(50m, vista.SaldoADevolver);
        Assert.False(_context.ChangeTracker.HasChanges());
        Assert.Equal(movimientos, await _context.MovimientosCaja.CountAsync());
        Assert.Equal(EstadoDevolucion.Aprobada, (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).Estado);
        Assert.Equal(10m, await StockAsync(elegido));
    }

    // ---------------------------------------------------------------- datos

    private async Task<AperturaCaja> AbrirAsync(decimal pesos = 100_000m)
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos }, Cajero);
    }

    private async Task<Producto> ProductoAsync(decimal precio, decimal stock = 10m)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var (categoria, marca) = (new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true }, new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true });
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Prod-" + codigo, Categoria = categoria, Marca = marca, PrecioCompra = 10m, PrecioVenta = precio,
            PorcentajeIVA = 21m, StockActual = stock, Activo = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    private Task<Venta> VentaAsync(Producto producto, decimal pagado, int? aperturaId = null, TipoPago tipoPago = TipoPago.Efectivo, bool pactadaEnDolares = false) =>
        VentaAsync([(producto, 1, pagado)], tipoPago, aperturaId, pactadaEnDolares);

    /// <summary>Venta facturada; con <paramref name="aperturaId"/>, cobrada en esa caja (en efectivo, como una venta).</summary>
    private async Task<Venta> VentaAsync(
        IReadOnlyList<(Producto Producto, int Cantidad, decimal Unitario)> lineas, TipoPago tipoPago, int? aperturaId, bool pactadaEnDolares = false)
    {
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente { Nombre = "Cli", Apellido = "Dev", TipoDocumento = "DNI", NumeroDocumento = doc, Email = $"{doc}@t.com", Activo = true };
        _context.Clientes.Add(cliente);
        if (pactadaEnDolares && !await _context.CotizacionesDolar.AnyAsync(c => c.Id == CotizacionId))
            _context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Id = CotizacionId, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = Cotizacion, Venta = Cotizacion + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow,
                UltimaVerificacionUtc = DateTime.UtcNow
            });
        await _context.SaveChangesAsync();

        var total = lineas.Sum(l => l.Cantidad * l.Unitario);
        var venta = new Venta
        {
            Numero = "V-" + doc, ClienteId = cliente.Id, Estado = EstadoVenta.Facturada, TipoPago = tipoPago, FechaVenta = DateTime.UtcNow, Total = total,
            MonedaComercial = pactadaEnDolares ? CodigoMoneda.USD : CodigoMoneda.ARS,
            CotizacionPactada = pactadaEnDolares ? Cotizacion : null, CotizacionPactadaId = pactadaEnDolares ? CotizacionId : null,
            TotalPactadoUsd = pactadaEnDolares ? total / Cotizacion : null
        };
        foreach (var (producto, cantidad, unitario) in lineas)
            venta.Detalles.Add(new VentaDetalle
            {
                ProductoId = producto.Id, Cantidad = cantidad, PrecioUnitario = unitario, Subtotal = cantidad * unitario, PorcentajeIVA = 21m,
                SubtotalFinal = cantidad * unitario
            });
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        if (aperturaId is { } apertura)
        {
            _context.MovimientosCaja.Add(new MovimientoCaja
            {
                AperturaCajaId = apertura, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, Monto = total,
                Descripcion = "Venta", Referencia = venta.Numero, VentaId = venta.Id, TipoPago = TipoPago.Efectivo,
                EstadoAcreditacion = EstadoAcreditacionMovimientoCaja.Acreditado, Usuario = Cajero, FechaMovimiento = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();
        }
        _context.ChangeTracker.Clear();
        return venta;
    }

    private Task<Devolucion> CambioAsync(Venta venta, Producto devuelto, decimal pagado) =>
        DevolucionAsync(venta, devuelto, pagado, TipoResolucionDevolucion.CambioOtroProducto);

    /// <summary>Devolución aprobada de una unidad de <paramref name="producto"/>, por la que el cliente pagó <paramref name="pagado"/>.</summary>
    private async Task<Devolucion> DevolucionAsync(Venta venta, Producto producto, decimal pagado, TipoResolucionDevolucion tipo)
    {
        var devolucion = new Devolucion
        {
            NumeroDevolucion = "DEV-" + Guid.NewGuid().ToString("N")[..6], VentaId = venta.Id, ClienteId = venta.ClienteId!.Value,
            Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "Prueba", Estado = EstadoDevolucion.Aprobada, TipoResolucion = tipo,
            FechaDevolucion = DateTime.UtcNow, TotalDevolucion = pagado
        };
        devolucion.Detalles.Add(new DevolucionDetalle
        {
            ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = pagado, Subtotal = pagado, AccionRecomendada = AccionProducto.ReintegrarStock
        });
        _context.Devoluciones.Add(devolucion);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == devolucion.Id);
    }

    private static CambioEntregaRenglon[] Lleva(Producto producto, int cantidad = 1) => [new() { Codigo = producto.Codigo, Cantidad = cantidad }];

    /// <summary>La diferencia que vio quien completa (positiva: paga el cliente) y cómo la resuelve.</summary>
    private static CambioDiferenciaEleccion Eleccion(decimal diferencia, SaldoDeCambio? saldo = null, TipoPago? medio = null) =>
        new() { VistaCentavos = (long)(diferencia * 100m), Saldo = saldo, Medio = medio };

    private async Task<Devolucion> CompletarAsync(Devolucion dev, CambioEntregaRenglon[] lleva, CambioDiferenciaEleccion? eleccion)
    {
        _context.ChangeTracker.Clear();
        var rowVersion = (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).RowVersion;
        return await _devoluciones.CompletarDevolucionAsync(dev.Id, rowVersion, lleva, eleccion);
    }

    /// <summary>Rechazada con ese mensaje: la devolución sigue aprobada y no se movió ni stock, ni caja, ni nota de crédito, ni constancia.</summary>
    private async Task RechazaSinMoverNadaAsync(Devolucion dev, string mensaje, CambioEntregaRenglon[] lleva, CambioDiferenciaEleccion? eleccion)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CompletarAsync(dev, lleva, eleccion));

        Assert.Contains(mensaje, ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoDevolucion.Aprobada, (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == dev.Id)).Estado);
        Assert.Empty(await _context.MovimientosStock.AsNoTracking().Where(m => m.Referencia == dev.NumeroDevolucion).ToListAsync());
        Assert.Empty(await DeLaDevolucionAsync(dev));
        Assert.Empty(await _context.NotasCredito.AsNoTracking().Where(n => n.DevolucionId == dev.Id).ToListAsync());
        Assert.False(await _context.Set<SeguridadEventoAuditoria>().AnyAsync(e => e.Entidad == $"Devolucion:{dev.Id}"));
    }

    private Task<List<MovimientoCaja>> DeLaDevolucionAsync(Devolucion dev) =>
        _context.MovimientosCaja.AsNoTracking().Where(m => m.ReferenciaId == dev.Id).OrderBy(m => m.Id).ToListAsync();

    private Task<decimal> StockAsync(Producto producto) =>
        _context.Productos.AsNoTracking().IgnoreQueryFilters().Where(p => p.Id == producto.Id).Select(p => p.StockActual).SingleAsync();

    private async Task<string> ConstanciaAsync(Devolucion dev) =>
        (await _context.Set<SeguridadEventoAuditoria>().AsNoTracking()
            .SingleAsync(e => e.Modulo == "Devoluciones" && e.Accion == "CompletarCambio" && e.Entidad == $"Devolucion:{dev.Id}")).Detalle!;

    // ---------------------------------------------------------------- dobles

    private sealed class PermiteDolares : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => null;
        public string? MotivoSinPactarDolares() => null;
    }

    private sealed class CotizacionFija : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private sealed class UsuarioCajero : ICurrentUserService
    {
        public string GetUsername() => Cajero;
        public string GetUserId() => "user-cajero";
        public string GetEmail() => "cajero@test.com";
        public bool IsAuthenticated() => true;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => true;
        public string GetIpAddress() => "127.0.0.1";
    }
}
