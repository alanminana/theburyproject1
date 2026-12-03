using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Fase 4.8: saldo de dólares billete de una apertura. Independiente del saldo en pesos.</summary>
    public sealed record ResumenCajaDolares(decimal Inicial, decimal Ingresos, decimal Egresos)
    {
        public static readonly ResumenCajaDolares Vacio = new(0m, 0m, 0m);

        public decimal Esperado => Inicial + Ingresos - Egresos;

        /// <summary>La apertura tuvo dólares (fondo o movimientos): el cierre exige el arqueo en dólares.</summary>
        public bool TieneDolares => Inicial > 0m || Ingresos > 0m || Egresos > 0m;
    }

    /// <summary>Cálculo compartido por el servicio de caja en dólares y por el cierre de caja (que corre dentro de su propia transacción).</summary>
    public static class CajaDolaresCalculo
    {
        public static async Task<ResumenCajaDolares> CalcularAsync(AppDbContext context, int aperturaId, CancellationToken cancellationToken = default)
        {
            var inicial = await context.AperturasCaja.AsNoTracking()
                .Where(a => a.Id == aperturaId)
                .Select(a => (decimal?)a.MontoInicialUsd)
                .FirstOrDefaultAsync(cancellationToken) ?? 0m;

            var totales = await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted)
                .GroupBy(m => m.Tipo)
                .Select(g => new { Tipo = g.Key, Total = g.Sum(m => m.MontoUsd) })
                .ToListAsync(cancellationToken);

            return new ResumenCajaDolares(
                inicial,
                totales.Where(t => t.Tipo == TipoMovimientoCaja.Ingreso).Sum(t => t.Total),
                totales.Where(t => t.Tipo == TipoMovimientoCaja.Egreso).Sum(t => t.Total));
        }
    }

    /// <summary>Pedido de un movimiento MANUAL de dólares billete (depósito, extracción, gasto, ajuste).</summary>
    public sealed record MovimientoDolaresManual(
        int AperturaCajaId,
        TipoMovimientoCaja Tipo,
        ConceptoMovimientoCaja Concepto,
        decimal MontoUsd,
        string Descripcion,
        string? Referencia,
        string? Observaciones,
        Guid IdempotencyKey);

    public interface ICajaDolaresService
    {
        /// <summary>Null si la caja en dólares está disponible; si no, el motivo (compuerta de dolarización: hoy, solo el laboratorio).</summary>
        string? MotivoNoDisponible();

        Task<ResumenCajaDolares> ObtenerResumenAsync(int aperturaId, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<MovimientoCajaDolares>> ObtenerMovimientosAsync(int aperturaId, CancellationToken cancellationToken = default);

        Task<MovimientoCajaDolares> RegistrarManualAsync(MovimientoDolaresManual pedido, string usuario, CancellationToken cancellationToken = default);
    }

    public sealed class CajaDolaresService(
        AppDbContext context,
        ICompuertaDolarizacion compuerta,
        IRelojComercial reloj,
        ILogger<CajaDolaresService> logger) : ICajaDolaresService
    {
        /// <summary>Conceptos admitidos para un movimiento manual de dólares, por sentido.</summary>
        public static readonly IReadOnlyDictionary<TipoMovimientoCaja, ConceptoMovimientoCaja[]> ConceptosManuales =
            new Dictionary<TipoMovimientoCaja, ConceptoMovimientoCaja[]>
            {
                [TipoMovimientoCaja.Ingreso] = new[] { ConceptoMovimientoCaja.DepositoEfectivo, ConceptoMovimientoCaja.AjusteCaja, ConceptoMovimientoCaja.Otro },
                [TipoMovimientoCaja.Egreso] = new[] { ConceptoMovimientoCaja.ExtraccionEfectivo, ConceptoMovimientoCaja.GastoOperativo, ConceptoMovimientoCaja.AjusteCaja, ConceptoMovimientoCaja.Otro }
            };

        public const decimal MaximoUsd = 1_000_000m;

        public static string NombreConcepto(ConceptoMovimientoCaja concepto) => concepto switch
        {
            ConceptoMovimientoCaja.DepositoEfectivo => "Depósito",
            ConceptoMovimientoCaja.ExtraccionEfectivo => "Extracción",
            ConceptoMovimientoCaja.GastoOperativo => "Gasto operativo",
            ConceptoMovimientoCaja.AjusteCaja => "Ajuste de caja",
            ConceptoMovimientoCaja.VentaEfectivo => "Cobro de venta",
            ConceptoMovimientoCaja.CobroCuota => "Cobro de cuota",
            ConceptoMovimientoCaja.AnticipoCredito => "Anticipo",
            ConceptoMovimientoCaja.DevolucionCliente => "Devolución",
            _ => "Otro"
        };

        public string? MotivoNoDisponible() => compuerta.MotivoDeBloqueo(context);

        public Task<ResumenCajaDolares> ObtenerResumenAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            CajaDolaresCalculo.CalcularAsync(context, aperturaId, cancellationToken);

        public async Task<IReadOnlyList<MovimientoCajaDolares>> ObtenerMovimientosAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.AperturaCajaId == aperturaId && !m.IsDeleted)
                .OrderByDescending(m => m.FechaMovimiento).ThenByDescending(m => m.Id)
                .ToListAsync(cancellationToken);

        public async Task<MovimientoCajaDolares> RegistrarManualAsync(MovimientoDolaresManual pedido, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pedido);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            if (MotivoNoDisponible() is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
            if (pedido.IdempotencyKey == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida. Recargá el formulario.");
            if (!ConceptosManuales.TryGetValue(pedido.Tipo, out var conceptos) || !conceptos.Contains(pedido.Concepto))
                throw new InvalidOperationException("El concepto no corresponde a un movimiento manual de dólares.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Ingresá un importe en dólares mayor a cero, con hasta dos decimales.");
            if (string.IsNullOrWhiteSpace(pedido.Descripcion))
                throw new InvalidOperationException("La descripción es obligatoria.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;

            // Mismo lock que los movimientos en pesos y el cierre: un cierre en curso ve este movimiento o lo rechaza.
            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaCajaId, cancellationToken);

            var previo = await context.MovimientosCajaDolares.AsNoTracking()
                .FirstOrDefaultAsync(m => m.IdempotencyKey == pedido.IdempotencyKey, cancellationToken);
            if (previo is not null)
            {
                if (previo.AperturaCajaId != pedido.AperturaCajaId || previo.Usuario != usuario)
                    throw new InvalidOperationException("La clave de la operación ya se usó en otro movimiento. Recargá el formulario.");
                return previo;
            }

            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, pedido.AperturaCajaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException("No se pueden registrar movimientos en una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");

            if (pedido.Tipo == TipoMovimientoCaja.Egreso)
            {
                // Los dólares billete no pueden quedar en negativo: no hay supervisor que lo habilite.
                var saldo = (await CajaDolaresCalculo.CalcularAsync(context, pedido.AperturaCajaId, cancellationToken)).Esperado;
                if (pedido.MontoUsd > saldo)
                    throw new InvalidOperationException(
                        $"El egreso (US$ {pedido.MontoUsd:N2}) supera los dólares disponibles en la caja (US$ {saldo:N2}).");
            }

            var movimiento = new MovimientoCajaDolares
            {
                AperturaCajaId = pedido.AperturaCajaId,
                FechaMovimiento = DateTime.UtcNow,
                Tipo = pedido.Tipo,
                Concepto = pedido.Concepto,
                MontoUsd = pedido.MontoUsd,
                Descripcion = pedido.Descripcion.Trim(),
                Referencia = string.IsNullOrWhiteSpace(pedido.Referencia) ? null : pedido.Referencia.Trim(),
                Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim(),
                Usuario = usuario,
                IdempotencyKey = pedido.IdempotencyKey,
                CreatedAt = DateTime.UtcNow
            };
            context.MovimientosCajaDolares.Add(movimiento);
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Movimiento de dólares: {Tipo} US$ {Monto:N2} en la apertura {Apertura} por {Usuario}",
                pedido.Tipo, pedido.MontoUsd, pedido.AperturaCajaId, usuario);
            return movimiento;
        }
    }
}
