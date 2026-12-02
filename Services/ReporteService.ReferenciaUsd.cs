using Microsoft.EntityFrameworkCore;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// §19: referencia en USD de los resultados del reporte de ventas. Es solo presentación y parte de lo que cada
    /// operación guardó: su importe histórico en pesos dividido por la cotización que quedó registrada con ella. La
    /// «rentabilidad estimada actual» es esa ganancia en dólares valuada a la cotización aplicada hoy. No usa costos ni
    /// precios actuales, no escribe nada, y una operación sin cotización registrada no se completa.
    /// </summary>
    public partial class ReporteService
    {
        private async Task<ResumenReferenciaUsdViewModel?> CompletarReferenciaUsdAsync(
            IReadOnlyList<VentaReporteItemViewModel> ventas,
            IReadOnlyList<VentasNetas.DevolucionNeta> devoluciones)
        {
            var actual = (await ReferenciaMonetaria.LeerAsync(_context)).Compra;

            foreach (var venta in ventas)
            {
                if (venta.CotizacionAplicada is not > 0m)
                    continue;

                var cotizacion = venta.CotizacionAplicada.Value;
                // D-09/D-15: sin ningún costo registrado no hay costo ni ganancia que referenciar.
                var sinGanancia = venta.SinCostoRegistrado && venta.IngresoNetoSinCosto == venta.IngresoNeto;
                venta.TotalUsd = venta.Total / cotizacion;
                venta.CostoUsd = sinGanancia ? null : venta.Costo / cotizacion;
                venta.GananciaUsd = sinGanancia ? null : venta.Ganancia / cotizacion;
                // Se multiplica antes de dividir para no arrastrar el redondeo de la referencia.
                venta.TotalEquivalenteActual = actual.HasValue ? venta.Total * actual.Value / cotizacion : null;
                venta.GananciaEstimadaActual = actual.HasValue && !sinGanancia
                    ? venta.Ganancia * actual.Value / cotizacion
                    : null;
            }

            // Las devoluciones se referencian con la cotización de SU venta, que puede ser de otro período.
            var idsDevueltos = devoluciones.Select(d => d.VentaId).Distinct().ToList();
            var cotizacionesDevueltas = idsDevueltos.Count == 0
                ? new Dictionary<int, decimal>()
                : (await _context.Ventas.AsNoTracking()
                        .Where(v => idsDevueltos.Contains(v.Id) && v.CotizacionAplicada != null)
                        .Select(v => new { v.Id, Cotizacion = v.CotizacionAplicada!.Value })
                        .ToListAsync())
                    .Where(v => v.Cotizacion > 0m)
                    .ToDictionary(v => v.Id, v => v.Cotizacion);

            var conCotizacion = ventas.Where(v => v.CotizacionAplicada is > 0m).ToList();

            // En pesos y sin ninguna operación con cotización, el reporte queda como siempre.
            if (!actual.HasValue && conCotizacion.Count == 0 && cotizacionesDevueltas.Count == 0)
                return null;

            static decimal GananciaDevuelta(VentasNetas.DevolucionNeta d) => d.Neto - d.NetoSinCosto - d.Costo;

            var devolucionesCon = devoluciones.Where(d => cotizacionesDevueltas.ContainsKey(d.VentaId)).ToList();
            var gananciaUsd = conCotizacion.Sum(v => v.GananciaUsd ?? 0m)
                - devolucionesCon.Sum(d => GananciaDevuelta(d) / cotizacionesDevueltas[d.VentaId]);
            var hayReferencia = conCotizacion.Count > 0 || devolucionesCon.Count > 0;

            return new ResumenReferenciaUsdViewModel
            {
                VentasConCotizacion = conCotizacion.Count,
                VentasSinCotizacion = ventas.Count - conCotizacion.Count,
                DevolucionesSinCotizacion = devoluciones.Count - devolucionesCon.Count,
                TotalVentasHistorico = conCotizacion.Sum(v => v.Total),
                TotalVentasUsd = conCotizacion.Sum(v => v.TotalUsd ?? 0m),
                // Sobre las MISMAS operaciones que la referencia, para comparar entre iguales.
                GananciaHistorica = conCotizacion.Sum(v => v.GananciaUsd.HasValue ? v.Ganancia : 0m)
                    - devolucionesCon.Sum(GananciaDevuelta),
                GananciaUsd = gananciaUsd,
                HayReferencia = hayReferencia,
                CotizacionActual = actual,
                TotalVentasEquivalenteActual = actual.HasValue && hayReferencia
                    ? conCotizacion.Sum(v => v.TotalEquivalenteActual ?? 0m)
                    : null,
                GananciaEstimadaActual = actual.HasValue && hayReferencia ? gananciaUsd * actual.Value : null
            };
        }
    }
}
