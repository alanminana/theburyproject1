using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Etapa 2 (decisión 4, pagos mixtos): lo que la venta recibió en dólares billete, para el comprobante interno. El comprobante sigue en pesos
    /// (decisión ya tomada); esta línea solo dice con qué se pagó. Recepciones = ingresos del libro de dólares asentados contra un ingreso en pesos
    /// (cobro al confirmar o anticipo de una venta pactada en dólares).
    /// </summary>
    public static class CobroEnDolaresComprobante
    {
        private static readonly CultureInfo Ar = CultureInfo.GetCultureInfo("es-AR");

        public static async Task<string?> TextoAsync(AppDbContext context, int ventaId, CancellationToken cancellationToken = default)
        {
            var recepciones = await context.MovimientosCajaDolares.AsNoTracking()
                .Where(m => m.VentaId == ventaId && !m.IsDeleted && m.Tipo == TipoMovimientoCaja.Ingreso && m.MovimientoCajaPesosId != null)
                .Select(m => new ReembolsoDolares.Recepcion(m.MontoUsd, m.EquivalentePesos, m.VueltoPesos, m.TipoCambio))
                .ToListAsync(cancellationToken);
            return Texto(recepciones);
        }

        /// <summary>«Recibido en dólares billete: US$ 100,00 a $ 1.500,00 = $ 150.000,00 (vuelto en pesos: $ 500,00).» Null sin recepciones.</summary>
        public static string? Texto(IReadOnlyCollection<ReembolsoDolares.Recepcion> recepciones)
        {
            if (recepciones.Count == 0)
                return null;
            var usd = recepciones.Sum(r => r.MontoUsd);
            var pesos = recepciones.Sum(r => r.EquivalentePesos ?? 0m);
            var vuelto = recepciones.Sum(r => r.VueltoPesos ?? 0m);
            var cotizaciones = recepciones.Select(r => r.TipoCambio).Where(q => q is > 0m).Distinct().ToList();
            var aCotizacion = cotizaciones.Count == 1 ? string.Create(Ar, $" a $ {cotizaciones[0]:N2}") : "";
            return string.Create(Ar, $"Recibido en dólares billete: US$ {usd:N2}{aCotizacion} = $ {pesos:N2}")
                + (vuelto > 0m ? string.Create(Ar, $" (vuelto en pesos: $ {vuelto:N2}).") : ".");
        }
    }
}
