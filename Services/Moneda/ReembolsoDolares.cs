using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Parte de un reembolso que se devuelve en dólares billete, con los pesos que representa y la cotización con que entró.</summary>
    public sealed record ReembolsoEnDolares(decimal MontoUsd, decimal EquivalentePesos, decimal TipoCambio);

    /// <summary>
    /// Etapa 2 de dolarización (decisión 5 del propietario, 2026-12-14: «devolución en la moneda pagada», reemplaza a D-14 para lo pagado en dólares).
    /// <list type="bullet">
    /// <item>Lo que una venta cobró en dólares billete (fase 4.8 y 4.9) se reembolsa en dólares, a la cotización con que entró: el cliente recupera los
    /// mismos dólares y no hay diferencia de cambio. El resto del reembolso sale en pesos, como siempre.</item>
    /// <item>Reparto proporcional y acumulativo: cada reembolso toma la diferencia entre lo que corresponde al acumulado reembolsado de la venta después
    /// y antes de él. Es una función del acumulado (no de los asientos anteriores): las devoluciones que se pagaron todo en pesos antes de esta regla
    /// no se recuperan después.</item>
    /// <item>Conservación del valor (revisión de Codex): los dólares que se devuelven nunca valen más que el reembolso, a la cotización con que entraron,
    /// y su equivalente sale de esos mismos dólares. Lo que el redondeo no permite devolver en dólares sale en pesos: el cliente recibe exactamente el
    /// reembolso y, a lo sumo, un centavo de dólar queda en la caja contra los pesos entregados.</item>
    /// <item>Una recepción anterior a la columna del vuelto no permite saber cuántos pesos cubrió: su parte se devuelve en pesos, como antes.</item>
    /// <item>Solo el reembolso en dinero (<see cref="TipoResolucionDevolucion.ReembolsoDinero"/>) y el saldo que se devuelve en efectivo en un cambio por
    /// otro producto que cuesta menos. La nota de crédito sigue en pesos con los importes originales y la cancelación de la venta sigue la regla D48-01
    /// (revierte en pesos).</item>
    /// </list>
    /// </summary>
    public static class ReembolsoDolares
    {
        /// <summary>Dólares billete recibidos por una venta, tal como quedaron en el libro de dólares.</summary>
        public sealed record Recepcion(decimal MontoUsd, decimal? EquivalentePesos, decimal? VueltoPesos, decimal? TipoCambio);

        /// <summary>
        /// Clave del egreso en dólares de una devolución. Es determinística: el índice único de las claves impide reembolsar dos veces la misma
        /// devolución y la vincula con su asiento.
        /// </summary>
        public static Guid Clave(int devolucionId) =>
            new(devolucionId, 0x0DE5, 0x7E50, [0x52, 0x45, 0x45, 0x4D, 0x42, 0x4F, 0x4C, 0x53]);

        /// <summary>
        /// Parte en dólares de un reembolso de <paramref name="reembolso"/> pesos, cuando antes ya se reembolsaron <paramref name="reembolsadoAntes"/>
        /// pesos de una venta que cobró <paramref name="cobradoPesos"/> en caja. Null si no corresponde devolver dólares.
        /// </summary>
        public static ReembolsoEnDolares? Repartir(
            IReadOnlyCollection<Recepcion> recepciones, decimal cobradoPesos, decimal reembolsadoAntes, decimal reembolso)
        {
            if (reembolso <= 0m || cobradoPesos <= 0m)
                return null;

            decimal cubiertoPesos = 0m, dolares = 0m;
            foreach (var r in recepciones)
            {
                if (r.EquivalentePesos is not { } equivalente || r.VueltoPesos is not { } vuelto || r.TipoCambio is not { } tc || tc <= 0m)
                    continue;
                // Pesos que los billetes cubrieron (sin el vuelto) y dólares que quedaron aplicados (los billetes menos el vuelto en dólares).
                cubiertoPesos += equivalente - vuelto;
                dolares += Redondear(r.MontoUsd - vuelto / tc);
            }
            if (cubiertoPesos <= 0m || dolares <= 0m)
                return null;
            cubiertoPesos = Math.Min(cubiertoPesos, cobradoPesos);

            var antes = Math.Clamp(reembolsadoAntes, 0m, cobradoPesos);
            var despues = Math.Clamp(reembolsadoAntes + reembolso, 0m, cobradoPesos);
            decimal Acumulado(decimal total, decimal reembolsado) =>
                reembolsado >= cobradoPesos ? total : Redondear(total * reembolsado / cobradoPesos);

            // A la cotización de entrada, no más que el reembolso. Se usa la proporción exacta (pesos cubiertos / dólares aplicados): con la cotización
            // redondeada a 4 decimales un reembolso total truncaba un centavo de dólar (QA: US$ 7,61 y $ 15,90 en vez de US$ 7,62).
            var montoUsd = Math.Min(
                Acumulado(dolares, despues) - Acumulado(dolares, antes),
                Math.Floor(reembolso * dolares / cubiertoPesos * 100m) / 100m);
            if (montoUsd <= 0m)
                return null;   // menos de un centavo de dólar: ese tramo sale en pesos.

            var equivalentePesos = Math.Min(reembolso, Redondear(montoUsd * cubiertoPesos / dolares));
            var tipoCambio = Math.Round(cubiertoPesos / dolares, 4, MidpointRounding.AwayFromZero);   // la del asiento (informativa)
            return new ReembolsoEnDolares(montoUsd, equivalentePesos, tipoCambio);
        }

        /// <summary>
        /// Lee de la base lo que necesita <see cref="Repartir"/> para la devolución <paramref name="devolucionId"/>. El llamador ya tiene el lock de la
        /// venta: las recepciones de dólares y los reembolsos de la misma venta también lo toman.
        /// </summary>
        public static async Task<ReembolsoEnDolares?> CalcularAsync(
            AppDbContext context, int ventaId, int devolucionId, decimal reembolso, CancellationToken cancellationToken = default)
        {
            var recepciones = await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.VentaId == ventaId && !m.IsDeleted && m.Tipo == TipoMovimientoCaja.Ingreso && m.MovimientoCajaPesosId != null)
                .Select(m => new Recepcion(m.MontoUsd, m.EquivalentePesos, m.VueltoPesos, m.TipoCambio))
                .ToListAsync(cancellationToken);
            if (recepciones.Count == 0)
                return null;

            var cobrado = (await context.MovimientosCaja.AsNoTracking()
                .Where(IngresoVentaCaja.Directo(ventaId))
                .Select(m => m.Monto)
                .ToListAsync(cancellationToken)).Sum();
            return Repartir(recepciones, cobrado, await ReembolsadoAntesAsync(context, ventaId, devolucionId, cancellationToken), reembolso);
        }

        /// <summary>
        /// Lo que ya se le devolvió en dinero al cliente por esta venta, sin contar la devolución <paramref name="devolucionId"/>. Un reembolso es su
        /// total. Un cambio por otro producto que costó menos no guarda lo que devolvió: se lee de la caja, de su egreso en pesos y de su egreso en
        /// dólares (los dos llevan la devolución). Lo que se resolvió con nota de crédito no es dinero devuelto.
        /// </summary>
        private static async Task<decimal> ReembolsadoAntesAsync(
            AppDbContext context, int ventaId, int devolucionId, CancellationToken cancellationToken)
        {
            var anteriores = await context.Devoluciones.AsNoTracking()
                .Where(d => d.VentaId == ventaId && d.Id != devolucionId && !d.IsDeleted && d.Estado == EstadoDevolucion.Completada
                    && (d.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero || d.TipoResolucion == TipoResolucionDevolucion.CambioOtroProducto))
                .Select(d => new { d.Id, d.TipoResolucion, d.TotalDevolucion })
                .ToListAsync(cancellationToken);

            var reembolsado = anteriores.Where(d => d.TipoResolucion == TipoResolucionDevolucion.ReembolsoDinero).Sum(d => d.TotalDevolucion);
            var cambios = anteriores.Where(d => d.TipoResolucion == TipoResolucionDevolucion.CambioOtroProducto).Select(d => d.Id).ToList();
            if (cambios.Count == 0)
                return reembolsado;

            var enPesos = await context.MovimientosCaja.AsNoTracking()
                .Where(m => !m.IsDeleted && m.Tipo == TipoMovimientoCaja.Egreso && m.Concepto == ConceptoMovimientoCaja.DevolucionCliente
                    && m.ReferenciaId != null && cambios.Contains(m.ReferenciaId.Value))
                .Select(m => m.Monto)
                .ToListAsync(cancellationToken);
            var claves = cambios.Select(id => (Guid?)Clave(id)).ToList();
            var enDolares = await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => !m.IsDeleted && m.Tipo == TipoMovimientoCaja.Egreso && m.EquivalentePesos != null && claves.Contains(m.IdempotencyKey))
                .Select(m => m.EquivalentePesos!.Value)
                .ToListAsync(cancellationToken);
            return reembolsado + enPesos.Sum() + enDolares.Sum();
        }

        private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
    }
}
