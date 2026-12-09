using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.2 (hallazgo de la revisión de Codex): editar una venta con un crédito en dólares ya configurado invalida ese crédito, que exige la
/// compuerta abierta. Eso se comprueba ANTES de guardar la venta: con la compuerta cerrada no queda ningún cambio a medias.
/// </summary>
public sealed class VentaControllerEditAjaxDolaresTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _ctx;

    public VentaControllerEditAjaxDolaresTests()
    {
        _conn.Open();
        _ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _ctx.Database.EnsureCreated();
        _ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conn.Dispose();
    }

    private sealed class Compuerta(string? motivo) : ICompuertaCreditosDolarizados
    {
        public Task<string?> MotivoDeBloqueoAsync(
            OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(motivo);

        public Task AutorizarAsync(
            OperacionCreditoDolares operacion, AutorizacionCotizacionVencida? autorizacionVencida = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private VentaController Controlador(ICompuertaCreditosDolarizados? compuerta) => new(
        null!, NullLogger<VentaController>.Instance, null!, null!, null!, null!, null!, null!, null!, null!, _ctx, null!, null!,
        compuertaDolares: compuerta);

    private async Task<int> SembrarVentaAsync(ModalidadCredito modalidad, EstadoCredito estado)
    {
        var credito = new Credito { ClienteId = 1, Numero = "C-" + Guid.NewGuid().ToString("N")[..6], Estado = estado };
        if (modalidad == ModalidadCredito.Dolares)
        {
            credito.Modalidad = modalidad;
            credito.MontoFinanciadoUsd = 100m;
            credito.TipoCambioOrigen = 1_000m;
        }
        _ctx.CreditosEnDolaresAutorizados = true; // solo para sembrar el escenario
        _ctx.Creditos.Add(credito);
        await _ctx.SaveChangesAsync();
        var venta = new Venta { Numero = "V-" + Guid.NewGuid().ToString("N")[..6], ClienteId = 1, CreditoId = credito.Id, TipoPago = TipoPago.CreditoPersonal };
        _ctx.Ventas.Add(venta);
        await _ctx.SaveChangesAsync();
        return venta.Id;
    }

    [Fact]
    public async Task ConCreditoEnDolaresConfigurado_ConLaCompuertaCerrada_SeBloqueaAntesDeGuardar()
    {
        var id = await SembrarVentaAsync(ModalidadCredito.Dolares, EstadoCredito.Configurado);

        Assert.Equal("cerrada", await Controlador(new Compuerta("cerrada")).MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(id));
        Assert.Equal(CompuertaCreditosDolarizados.MotivoFueraDelLaboratorio, await Controlador(null).MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(id));
    }

    [Fact]
    public async Task ConCreditoEnDolaresConfigurado_ConLaCompuertaAbierta_NoBloquea()
    {
        var id = await SembrarVentaAsync(ModalidadCredito.Dolares, EstadoCredito.Configurado);

        Assert.Null(await Controlador(new Compuerta(null)).MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(id));
    }

    [Theory]
    [InlineData(ModalidadCredito.PesosFijos, EstadoCredito.Configurado)]
    [InlineData(ModalidadCredito.Dolares, EstadoCredito.PendienteConfiguracion)]
    public async Task EnPesosOSinConfigurar_NuncaBloquea_ElComportamientoDePesosNoCambia(ModalidadCredito modalidad, EstadoCredito estado)
    {
        var id = await SembrarVentaAsync(modalidad, estado);

        Assert.Null(await Controlador(new Compuerta("cerrada")).MotivoBloqueoSiTieneCreditoEnDolaresConfiguradoAsync(id));
    }
}
