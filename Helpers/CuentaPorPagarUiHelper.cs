using System.Globalization;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// D-03: textos y estilos de las pantallas de cuentas por pagar. Formato argentino explícito (es-AR)
    /// para no depender de la cultura del proceso. Solo presentación: ninguna regla de negocio.
    /// </summary>
    public static class CuentaPorPagarUiHelper
    {
        private static readonly CultureInfo Ar = CultureInfo.GetCultureInfo("es-AR");

        public static string Moneda(decimal valor) => valor.ToString("C2", Ar);

        public static string Fecha(DateTime? fecha) => fecha.HasValue ? fecha.Value.ToString("dd/MM/yyyy", Ar) : "—";

        /// <summary>
        /// El desglose de «Le debés» (S-02): «Facturas sin pagar $ A − a favor tuyo $ B (notas de crédito $ C · anticipos $ D)».
        /// Null si no hay nada a favor: entonces «Le debés» es lo que falta pagar de las facturas.
        /// </summary>
        public static string? DesgloseDeuda(DeudaConProveedor deuda)
        {
            if (deuda.AFavorSinUsar == 0m)
                return null;
            // El desglose es texto corrido que se parte en renglones: el signo no se separa de su número.
            static string Importe(decimal valor) => Moneda(valor).Replace(' ', '\u00a0');
            var partes = new List<string>(2);
            if (deuda.NotasCreditoSinUsar != 0m)
                partes.Add($"notas de crédito {Importe(deuda.NotasCreditoSinUsar)}");
            if (deuda.AnticiposSinUsar != 0m)
                partes.Add($"anticipos {Importe(deuda.AnticiposSinUsar)}");
            return $"Facturas sin pagar {Importe(deuda.FacturasSinPagar)} \u2212 a favor tuyo {Importe(deuda.AFavorSinUsar)} ({string.Join(" · ", partes)})";
        }

        public static string NombreTipo(TipoComprobanteProveedor tipo) => tipo switch
        {
            TipoComprobanteProveedor.Factura => "Factura",
            TipoComprobanteProveedor.NotaDebito => "Nota de débito",
            TipoComprobanteProveedor.NotaCredito => "Nota de crédito",
            _ => tipo.ToString()
        };

        /// <summary>
        /// Cómo nombran los avisos a un comprobante (P-34): «la factura A-0001-00001234 de Gómez SRL». Los tres tipos son femeninos.
        /// </summary>
        public static string NombreComprobante(ComprobanteProveedorItem c) =>
            $"la {NombreTipo(c.Tipo).ToLowerInvariant()} {c.NumeroComprobante} de {c.ProveedorNombre}";

        public static string NombreMedio(MedioPagoProveedor medio) => medio switch
        {
            MedioPagoProveedor.Efectivo => "Efectivo",
            MedioPagoProveedor.Transferencia => "Transferencia",
            MedioPagoProveedor.Cheque => "Cheque",
            _ => "Otro"
        };

        /// <summary>
        /// Una nota de crédito no se «paga»: se aplica. El estado usa el verbo que corresponde. P-33 de Proveedores: el mismo
        /// vocabulario en la insignia, el filtro y los resúmenes («Sin pagar», «Pago parcial», «Pagada», «Anulada»), en femenino
        /// porque se lee «factura» o «nota».
        /// </summary>
        public static string NombreEstado(EstadoComprobanteProveedor estado, TipoComprobanteProveedor tipo)
        {
            if (tipo == TipoComprobanteProveedor.NotaCredito)
            {
                return estado switch
                {
                    EstadoComprobanteProveedor.Pendiente => "Sin aplicar",
                    EstadoComprobanteProveedor.ParcialmentePagado => "Aplicada en parte",
                    EstadoComprobanteProveedor.Pagado => "Aplicada",
                    _ => "Anulada"
                };
            }

            return estado switch
            {
                EstadoComprobanteProveedor.Pendiente => "Sin pagar",
                EstadoComprobanteProveedor.ParcialmentePagado => "Pago parcial",
                EstadoComprobanteProveedor.Pagado => "Pagada",
                _ => "Anulada"
            };
        }

        public static string EstadoBadgeClass(EstadoComprobanteProveedor estado) => estado switch
        {
            EstadoComprobanteProveedor.Pendiente => "badge-erp badge-erp-warning",
            EstadoComprobanteProveedor.ParcialmentePagado => "badge-erp badge-erp-info",
            EstadoComprobanteProveedor.Pagado => "badge-erp badge-erp-success",
            _ => "badge-erp badge-erp-neutral"
        };
    }
}
