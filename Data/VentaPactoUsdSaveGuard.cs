using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Data
{
    /// <summary>Se intentó cambiar el pacto en dólares de una venta ya confirmada, o la cotización de una factura ya emitida.</summary>
    public sealed class PactoUsdInmutableException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Fase 4.9 (VP-02, VP-05): trazabilidad histórica inmutable. En el punto único de guardado, una venta confirmada (o posterior) no cambia su
    /// moneda comercial, su total pactado en USD ni su cotización pactada; una factura no cambia la cotización con la que se emitió. Venga de donde
    /// venga el cambio (servicio, mapeo de un formulario, script dentro de la app).
    /// </summary>
    public static class VentaPactoUsdSaveGuard
    {
        private static readonly string[] PropiedadesPacto =
        {
            nameof(Venta.MonedaComercial), nameof(Venta.TotalPactadoUsd), nameof(Venta.CotizacionPactada),
            nameof(Venta.CotizacionPactadaId), nameof(Venta.CotizacionPactadaFuente), nameof(Venta.CotizacionPactadaFechaUtc)
        };

        private static readonly string[] PropiedadesFactura =
        {
            nameof(Factura.CotizacionFactura), nameof(Factura.CotizacionFacturaId), nameof(Factura.CotizacionFacturaFuente),
            nameof(Factura.CotizacionFacturaFechaUtc), nameof(Factura.TotalPactadoUsd)
        };

        /// <summary>Estados en los que el pacto ya quedó fijado (la venta pasó por la confirmación).</summary>
        public static bool PactoFijado(EstadoVenta estado) =>
            estado is EstadoVenta.Confirmada or EstadoVenta.Facturada or EstadoVenta.Entregada;

        public static void Verificar(AppDbContext context)
        {
            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State != EntityState.Modified)
                    continue;

                switch (entry.Entity)
                {
                    case Venta:
                    {
                        var estadoOriginal = (EstadoVenta)entry.Property(nameof(Venta.Estado)).OriginalValue!;
                        // Una cancelación de una venta confirmada también conserva su pacto: se mira el estado ANTES del cambio.
                        if (!PactoFijado(estadoOriginal))
                            continue;
                        var cambiada = PropiedadesPacto.FirstOrDefault(p => entry.Property(p).IsModified
                            && !Equals(entry.Property(p).OriginalValue, entry.Property(p).CurrentValue));
                        if (cambiada is not null)
                            throw new PactoUsdInmutableException(
                                $"La venta ya está confirmada: su moneda comercial y su pacto en dólares no se pueden modificar ({cambiada}).");
                        break;
                    }
                    case Factura:
                    {
                        var cambiada = PropiedadesFactura.FirstOrDefault(p => entry.Property(p).IsModified
                            && entry.Property(p).OriginalValue is not null
                            && !Equals(entry.Property(p).OriginalValue, entry.Property(p).CurrentValue));
                        if (cambiada is not null)
                            throw new PactoUsdInmutableException(
                                $"La factura ya fue emitida: la cotización con la que se emitió no se puede modificar ({cambiada}).");
                        break;
                    }
                }
            }
        }
    }
}
