using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Helpers;

/// <summary>ICajaService de test (fase 4.2): misma apertura activa y registra los anticipos que recibe.</summary>
internal sealed class StubCajaConAnticipo : ICajaService
{
    public Task<decimal?> ObtenerUltimoEfectivoCierreAsync(int cajaId) => Task.FromResult<decimal?>(null);
    private readonly AperturaCaja _apertura;
    public StubCajaConAnticipo(AperturaCaja apertura) => _apertura = apertura;

    /// <summary>Simula que el usuario cerró su caja: ya no hay apertura activa.</summary>
    public bool SinApertura { get; set; }

    public Task<AperturaCaja?> ObtenerAperturaActivaParaUsuarioAsync(string usuario)
        => Task.FromResult<AperturaCaja?>(SinApertura ? null : _apertura);

    // Resto de la interfaz — no usado en estos tests
    public Task<List<Caja>> ObtenerTodasCajasAsync() => throw new NotImplementedException();
    public Task<Caja?> ObtenerCajaPorIdAsync(int id) => throw new NotImplementedException();
    public Task<Caja> CrearCajaAsync(CajaViewModel model) => throw new NotImplementedException();
    public Task<Caja> ActualizarCajaAsync(int id, CajaViewModel model) => throw new NotImplementedException();
    public Task EliminarCajaAsync(int id, byte[]? rowVersion = null) => throw new NotImplementedException();
    public Task<bool> ExisteCodigoCajaAsync(string codigo, int? cajaIdExcluir = null) => throw new NotImplementedException();
    public Task<AperturaCaja> AbrirCajaAsync(AbrirCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaActivaAsync(int cajaId) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaPorIdAsync(int id) => throw new NotImplementedException();
    public Task<List<AperturaCaja>> ObtenerAperturasAbiertasAsync() => throw new NotImplementedException();
    public Task<bool> TieneCajaAbiertaAsync(int cajaId) => throw new NotImplementedException();
    public Task<bool> ExisteAlgunaCajaAbiertaAsync() => throw new NotImplementedException();
    public Task<MovimientoCaja> RegistrarMovimientoAsync(MovimientoCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<List<MovimientoCaja>> ObtenerMovimientosDeAperturaAsync(int aperturaId) => throw new NotImplementedException();
    public Task<decimal> CalcularSaldoActualAsync(int aperturaId) => throw new NotImplementedException();
    public Task<decimal> CalcularSaldoRealAsync(int aperturaId) => throw new NotImplementedException();
    public Task<MovimientoCaja> AcreditarMovimientoAsync(int movimientoId, string usuario) => throw new NotImplementedException();
    public Task<MovimientoCaja?> RegistrarMovimientoVentaAsync(int ventaId, string ventaNumero, decimal monto, TipoPago tipoPago, string usuario) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaActivaParaVentaAsync() => throw new NotImplementedException();
    public TheBuryProject.Data.AppDbContext? Contexto { get; set; }
    public bool FallarCuota { get; set; }
    public List<decimal> Cobros { get; } = new();

    /// <summary>Asienta un ingreso real en la base de la prueba (igual que la caja real), para ejercitar la FK y la atomicidad del cobro.</summary>
    // Como la caja real: el movimiento guarda el tipo de pago que informa el llamador (la recepción de dólares billete lo exige en efectivo).
    public async Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(int cuotaId, string creditoNumero, int numeroCuota, decimal montoBase, decimal recargoMedioPago,
        TipoPago? tipoPago, string medioPago, string usuario, int aperturaIdCandidata)
    {
        var movimiento = await RegistrarMovimientoCuotaAsync(cuotaId, creditoNumero, numeroCuota, montoBase + recargoMedioPago, medioPago, usuario);
        if (movimiento is not null && tipoPago is not null)
        {
            movimiento.TipoPago = tipoPago;
            await Contexto!.SaveChangesAsync();
        }
        return movimiento;
    }

    public async Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(int cuotaId, string creditoNumero, int numeroCuota, decimal monto, string medioPago, string usuario)
    {
        if (FallarCuota) throw new InvalidOperationException("Falla simulada de caja.");
        var movimiento = new MovimientoCaja
        {
            AperturaCajaId = _apertura.Id, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.CobroCuota, Monto = monto, ImporteBase = monto,
            MedioPagoDetalle = medioPago, Descripcion = $"Cobro cuota #{numeroCuota} - Crédito {creditoNumero}", Referencia = $"{creditoNumero}-C{numeroCuota}",
            ReferenciaId = cuotaId, Usuario = usuario, Observaciones = $"Medio de pago: {medioPago}", FechaMovimiento = DateTime.UtcNow
        };
        Contexto!.MovimientosCaja.Add(movimiento);
        await Contexto.SaveChangesAsync();
        Cobros.Add(monto);
        return movimiento;
    }
    public List<decimal> Anticipos { get; } = new(); public bool FallarAnticipo { get; set; }
    /// <summary>Fase 4.9: asienta el anticipo como un ingreso real en efectivo (como la caja real), para recibir dólares billete contra él.</summary>
    public bool AsentarAnticipos { get; set; }
    public async Task<MovimientoCaja?> RegistrarMovimientoAnticipoAsync(int creditoId, string creditoNumero, decimal montoAnticipo, string usuario, int? ventaId = null)
    {
        if (FallarAnticipo) return null;
        Anticipos.Add(montoAnticipo);
        if (!AsentarAnticipos) return new MovimientoCaja { Id = 1 };
        var movimiento = new MovimientoCaja
        {
            AperturaCajaId = _apertura.Id, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.AnticipoCredito, Monto = montoAnticipo,
            ImporteBase = montoAnticipo, TipoPago = TipoPago.Efectivo, Descripcion = $"Anticipo crédito {creditoNumero}", Referencia = creditoNumero,
            ReferenciaId = creditoId, VentaId = ventaId, Usuario = usuario, FechaMovimiento = DateTime.UtcNow
        };
        Contexto!.MovimientosCaja.Add(movimiento);
        await Contexto.SaveChangesAsync();
        return movimiento;
    }
    public Task<MovimientoCaja> RegistrarMovimientoDevolucionAsync(int devolucionId, int ventaId, string ventaNumero, string devolucionNumero, decimal monto, string usuario) => throw new NotImplementedException();
    public Task<MovimientoCaja?> RegistrarContramovimientoVentaAsync(int ventaId, string ventaNumero, string motivo, string usuario) => Task.FromResult<MovimientoCaja?>(null);
    public Task<CierreCaja> CerrarCajaAsync(CerrarCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<CierreCaja?> ObtenerCierrePorIdAsync(int id) => throw new NotImplementedException();
    public Task<List<CierreCaja>> ObtenerHistorialCierresAsync(int? cajaId = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null) => throw new NotImplementedException();
    public Task<DetallesAperturaViewModel> ObtenerDetallesAperturaAsync(int aperturaId) => throw new NotImplementedException();
    public Task<ReporteCajaViewModel> GenerarReporteCajaAsync(DateTime fechaDesde, DateTime fechaHasta, int? cajaId = null) => throw new NotImplementedException();
    public Task<HistorialCierresViewModel> ObtenerEstadisticasCierresAsync(int? cajaId = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null) => throw new NotImplementedException();
}
