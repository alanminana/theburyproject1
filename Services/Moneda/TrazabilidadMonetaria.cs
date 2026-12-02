using TheBuryProject.Models.Entities;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Trazabilidad en USD de los importes que se congelan al operar. Es informativa: todo se cobra y se factura en
    /// pesos y ningún cálculo la usa. Cada valor es el importe en pesos congelado dividido por la cotización aplicada en
    /// ese momento, venga el precio del catálogo, de un presupuesto o de Mercado Libre. En modo pesos queda en null, y
    /// lo guardado antes no se completa hacia atrás.
    /// </summary>
    public static class TrazabilidadMonetaria
    {
        public static void Sellar(this ReferenciaMonetaria referencia, Venta venta, IEnumerable<VentaDetalle> lineas)
        {
            venta.CotizacionAplicada = referencia.Compra;
            foreach (var linea in lineas)
            {
                linea.PrecioUnitarioUsd = referencia.Usd(linea.PrecioUnitario);
                // Un costo en cero es un costo no registrado: no se le inventa una referencia.
                linea.CostoUnitarioUsd = linea.CostoUnitarioAlMomento > 0m
                    ? referencia.Usd(linea.CostoUnitarioAlMomento)
                    : null;
            }
        }

        public static void Sellar(this ReferenciaMonetaria referencia, Cotizacion cotizacion)
        {
            cotizacion.CotizacionAplicada = referencia.Compra;
            foreach (var linea in cotizacion.Detalles)
                linea.PrecioUnitarioUsd = referencia.Usd(linea.PrecioUnitarioSnapshot);
        }
    }
}
