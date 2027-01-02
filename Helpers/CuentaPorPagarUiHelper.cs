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
        /// El desglose de «Le debés» (S-02): «Facturas sin pagar $ A − a favor tuyo $ B (notas de crédito $ C · adelantos $ D)».
        /// Null si no hay nada a favor: entonces «Le debés» es lo que falta pagar de las facturas.
        /// </summary>
        /// <summary>
        /// El aviso termina con un solo punto aunque lo último sea un nombre que ya lo trae («… a Abastecedora Demo Norte S.A.»).
        /// </summary>
        public static string Frase(string texto) => texto.EndsWith('.') ? texto : texto + ".";

        /// <summary>P-22 (tandas 5 y 7 de Proveedores): el pago y el adelanto se nombran por su número en todo el módulo.</summary>
        public static string NumeroPago(int pagoId) => $"Pago n.º {pagoId}";

        public static string NumeroAdelanto(int anticipoId) => $"Adelanto n.º {anticipoId}";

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
                partes.Add($"adelantos {Importe(deuda.AnticiposSinUsar)}");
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

        /// <summary>
        /// S-03: la lista «Origen de los fondos» del pago y del adelanto. Al abrir, con una sola cuenta activa, va elegida; con varias,
        /// ninguna, y la que la persona usó la última vez va primera y lo dice en su texto. Al volver de un envío rechazado se respeta lo
        /// que se había elegido. Solo ordena y rotula: el servidor valida el origen.
        /// </summary>
        public static List<ViewModels.OpcionOrigenFondos> OpcionesOrigen(IReadOnlyList<OrigenFondosItem> origenes, int? ultimoUsado,
            int? elegido, bool alAbrir)
        {
            var sugerido = alAbrir && origenes.Count == 1 ? origenes[0].Id : elegido;
            var ultimo = origenes.Count > 1 && ultimoUsado is { } u && origenes.Any(o => o.Id == u) ? ultimoUsado : null;
            return origenes
                .OrderBy(o => o.Id == ultimo ? 0 : 1)
                .Select(o => new ViewModels.OpcionOrigenFondos(o.Id,
                    o.Id == ultimo ? o.Nombre + " (la última que usaste)" : o.Nombre, o.Id == sugerido))
                .ToList();
        }

        /// <summary>
        /// El orden de las facturas del pago: el de la pantalla que se envió, si el servidor la rechazó (cada fila en su lugar); si no,
        /// la que se eligió para pagar (<paramref name="primeroId"/>) primera y después las demás por vencimiento, como las trae el servicio.
        /// </summary>
        public static List<ComprobanteProveedorItem> OrdenPago(IReadOnlyList<ComprobanteProveedorItem> pendientes, int? primeroId,
            IReadOnlyList<ImputacionRequest> enviadas)
        {
            if (enviadas.Count > 0)
            {
                var posicion = enviadas.Select((e, i) => (e.ComprobanteId, i)).GroupBy(x => x.ComprobanteId)
                    .ToDictionary(g => g.Key, g => g.First().i);
                return pendientes.OrderBy(p => posicion.TryGetValue(p.Id, out var i) ? i : int.MaxValue).ToList();
            }
            return pendientes.OrderBy(p => p.Id == primeroId ? 0 : 1).ToList();
        }

        /// <summary>
        /// S-10(b): lo que se propone usar de un saldo a favor al abrir «Usar saldo a favor»: se completa cada factura, de la más vieja a la
        /// más nueva (el orden de <paramref name="pendientes"/>, por vencimiento), hasta agotar lo disponible. Es una sugerencia que la persona
        /// cambia; el servidor valida lo que se envía.
        /// </summary>
        public static List<ImputacionRequest> SugerenciaSaldoAFavor(IReadOnlyList<ComprobanteProveedorItem> pendientes, decimal disponible)
        {
            var queda = Math.Max(0m, disponible);
            var sugerencia = new List<ImputacionRequest>(pendientes.Count);
            foreach (var p in pendientes)
            {
                var usa = Math.Min(Math.Max(0m, p.SaldoPendiente), queda);
                queda -= usa;
                sugerencia.Add(new ImputacionRequest { ComprobanteId = p.Id, Monto = usa > 0m ? usa : null });
            }
            return sugerencia;
        }

        /// <summary>«Volver a Registrar pago» si se llegó desde el pago o el adelanto (los dos modos de la misma pantalla); si no, null.</summary>
        public static string? TextoVolverAlPago(string? url)
        {
            var ruta = (url ?? string.Empty).Split('?', '#')[0].TrimEnd('/');
            return ruta.Equals("/CuentaPorPagar/Pagar", StringComparison.OrdinalIgnoreCase)
                || ruta.Equals("/CuentaPorPagar/Anticipar", StringComparison.OrdinalIgnoreCase)
                ? "Volver a Registrar pago"
                : null;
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
