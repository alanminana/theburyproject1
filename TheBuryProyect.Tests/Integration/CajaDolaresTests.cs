using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8, lote 2: caja de DÓLARES BILLETE con saldo, movimientos, arqueo y cierre propios. Los dólares nunca entran en los
/// totales en pesos (saldo, esperado ni diferencia del cierre en pesos).
/// </summary>
public sealed class CajaDolaresTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;

    public CajaDolaresTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class Compuerta(bool abierta) : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() => abierta ? null : "cerrada";
        public string? MotivoSinPactarDolares() => abierta ? null : "cerrada";
    }

    private CajaDolaresService Dolares(bool compuerta = true) =>
        new(_context, new Compuerta(compuerta), new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance);

    private async Task<AperturaCaja> AbrirAsync(decimal pesos = 10_000m, decimal dolares = 100m)
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja USD", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos, MontoInicialUsd = dolares }, "cajero");
    }

    private static MovimientoDolaresManual Manual(int aperturaId, TipoMovimientoCaja tipo, ConceptoMovimientoCaja concepto, decimal usd, Guid? clave = null) =>
        new(aperturaId, tipo, concepto, usd, "prueba", null, null, clave ?? Guid.NewGuid());

    [Fact]
    public async Task Apertura_GuardaElFondoEnDolares_SinTocarElSaldoEnPesos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m, dolares: 100m);

        Assert.Equal(100m, apertura.MontoInicialUsd);
        Assert.Equal(10_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        var resumen = await Dolares().ObtenerResumenAsync(apertura.Id);
        Assert.Equal(100m, resumen.Esperado);
        Assert.True(resumen.TieneDolares);
    }

    [Fact]
    public async Task Apertura_RechazaFondoEnDolaresNegativoOConMasDeDosDecimales()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => AbrirAsync(dolares: -1m));
        await Assert.ThrowsAsync<InvalidOperationException>(() => AbrirAsync(dolares: 1.005m));
    }

    [Fact]
    public async Task MovimientosManuales_SumanYRestanSoloEnDolares()
    {
        var apertura = await AbrirAsync();
        var s = Dolares();
        await s.RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 50m), "cajero");
        await s.RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.GastoOperativo, 30m), "cajero");

        var resumen = await s.ObtenerResumenAsync(apertura.Id);
        Assert.Equal((100m, 50m, 30m, 120m), (resumen.Inicial, resumen.Ingresos, resumen.Egresos, resumen.Esperado));
        Assert.Equal(10_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Empty(_context.MovimientosCaja);
    }

    [Fact]
    public async Task Egreso_NoPuedeDejarLosDolaresEnNegativo()
    {
        var apertura = await AbrirAsync(dolares: 100m);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.ExtraccionEfectivo, 100.01m), "cajero"));
        Assert.Contains("supera los dólares disponibles", ex.Message);
        Assert.Empty(_context.MovimientosCajaDolares);
    }

    [Theory]
    [InlineData(TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.ExtraccionEfectivo)]
    [InlineData(TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.DepositoEfectivo)]
    [InlineData(TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.VentaEfectivo)]
    public async Task ConceptoQueNoCorresponde_SeRechaza(TipoMovimientoCaja tipo, ConceptoMovimientoCaja concepto)
    {
        var apertura = await AbrirAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Dolares().RegistrarManualAsync(Manual(apertura.Id, tipo, concepto, 10m), "cajero"));
    }

    [Fact]
    public async Task MismaClave_DevuelveElMismoMovimiento()
    {
        var apertura = await AbrirAsync();
        var clave = Guid.NewGuid();
        var s = Dolares();
        var a = await s.RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 10m, clave), "cajero");
        var b = await s.RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 10m, clave), "cajero");
        Assert.Equal(a.Id, b.Id);
        Assert.Single(_context.MovimientosCajaDolares);
    }

    [Fact]
    public async Task CompuertaCerrada_NoRegistraDolares()
    {
        var apertura = await AbrirAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares(compuerta: false).RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 10m), "cajero"));
    }

    [Fact]
    public async Task Cierre_ConDolares_ExigeContarlos()
    {
        var apertura = await AbrirAsync();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = apertura.Id, EfectivoContado = 10_000m }, "cajero"));
        Assert.Contains("dólares contados", ex.Message);
        Assert.False((await _context.AperturasCaja.AsNoTracking().FirstAsync(a => a.Id == apertura.Id)).Cerrada);
    }

    [Fact]
    public async Task Cierre_ConDiferenciaEnDolaresSinJustificar_SeRechaza()
    {
        var apertura = await AbrirAsync();
        await Assert.ThrowsAsync<DiferenciaCajaSinJustificacionException>(() =>
            _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = apertura.Id, EfectivoContado = 10_000m, DolaresContados = 90m }, "cajero"));
    }

    [Fact]
    public async Task Cierre_ArqueosIndependientes_PorMoneda()
    {
        var apertura = await AbrirAsync(pesos: 10_000m, dolares: 100m);
        await Dolares().RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 20m), "cajero");

        // Pesos exactos; dólares con faltante justificado.
        var cierre = await _caja.CerrarCajaAsync(new CerrarCajaViewModel
        {
            AperturaCajaId = apertura.Id, EfectivoContado = 10_000m, DolaresContados = 115m, JustificacionDiferenciaDolares = "billete roto"
        }, "cajero");

        Assert.Equal(10_000m, cierre.MontoEsperadoSistema);
        Assert.Equal(0m, cierre.Diferencia);
        Assert.False(cierre.TieneDiferencia);
        Assert.Equal((100m, 20m, 0m, 120m, 115m, -5m), (cierre.ArqueoDolaresInicial, cierre.ArqueoDolaresIngresos, cierre.ArqueoDolaresEgresos,
            cierre.ArqueoDolaresEsperado, cierre.ArqueoDolaresContado, cierre.ArqueoDolaresDiferencia));
        Assert.Equal("billete roto", cierre.ArqueoDolaresJustificacion);

        // Con la caja cerrada no entran más dólares.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Dolares().RegistrarManualAsync(Manual(apertura.Id, TipoMovimientoCaja.Ingreso, ConceptoMovimientoCaja.DepositoEfectivo, 1m), "cajero"));
    }

    [Fact]
    public async Task Cierre_SinDolares_NoPideArqueoEnDolares()
    {
        var apertura = await AbrirAsync(dolares: 0m);
        var cierre = await _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = apertura.Id, EfectivoContado = 10_000m }, "cajero");

        Assert.Null(cierre.ArqueoDolaresEsperado);
        Assert.Null(cierre.ArqueoDolaresContado);
        Assert.Null(cierre.ArqueoDolaresDiferencia);
    }
}
