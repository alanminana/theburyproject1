using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels
{
    /// <summary>D-03: estado de pantalla de los listados y formularios de cuentas por pagar (sin lógica de negocio).</summary>
    public class CuentaPorPagarIndexViewModel
    {
        public FiltroComprobantesProveedor Filtro { get; set; } = new();
        public ListadoComprobantesProveedor Listado { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public bool PuedeRegistrarComprobantes { get; set; }
        public bool PuedeRegistrarPagos { get; set; }
        /// <summary>
        /// «Le debés» (S-02): con todos los proveedores o con el del filtro. No depende de la búsqueda ni del estado elegido; null en
        /// la respuesta parcial de la búsqueda en vivo, que no lo muestra.
        /// </summary>
        public DeudaConProveedor? Deuda { get; set; }
    }

    /// <summary>
    /// El comprobante del proveedor (tanda 5). Sin paso previo (A-1): sin orden, el proveedor se elige en el buscador del formulario y
    /// <see cref="OrdenesCompra"/> son las del proveedor ya elegido (al cambiarlo, el script las pide de nuevo). Desde una orden (S-05),
    /// el proveedor queda fijo y <see cref="Ordenes"/> trae la orden (primera) y las otras del proveedor sin factura, para el panel.
    /// </summary>
    public class ComprobanteProveedorFormViewModel
    {
        public ComprobanteProveedorRequest Datos { get; set; } = new();
        public ProveedorDelComprobante? Proveedor { get; set; }
        public List<OrdenCompraOpcion> OrdenesCompra { get; set; } = new();
        public List<OrdenParaFacturar> Ordenes { get; set; } = new();

        /// <summary>La orden del panel: la elegida, si es del proveedor del comprobante; null sin orden.</summary>
        public OrdenParaFacturar? Orden => Ordenes.FirstOrDefault(o => o.Id == Datos.OrdenCompraId && o.ProveedorId == Datos.ProveedorId);

        public bool DesdeOrden => Orden is not null;
    }

    public class PagoProveedorFormViewModel
    {
        public PagoProveedorRequest Datos { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public ProveedorOpcion? Proveedor { get; set; }
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<ChequeOpcion> Cheques { get; set; } = new();
        /// <summary>Orígenes de fondos activos (Tesorería administrativa).</summary>
        public List<OrigenFondosItem> Origenes { get; set; } = new();
        /// <summary>B-1: pago o anticipo a este proveedor registrado hace poco; null si no hay.</summary>
        public AvisoOperacionRecienteViewModel? Reciente { get; set; }
        /// <summary>«Le debés» con el proveedor elegido (S-02); null mientras no hay proveedor.</summary>
        public DeudaConProveedor? Deuda { get; set; }
    }

    public class AnticipoFormViewModel
    {
        public AnticipoProveedorRequest Datos { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public ProveedorOpcion? Proveedor { get; set; }
        public List<ChequeOpcion> Cheques { get; set; } = new();
        public List<OrigenFondosItem> Origenes { get; set; } = new();
        /// <summary>B-1: pago o anticipo a este proveedor registrado hace poco; null si no hay.</summary>
        public AvisoOperacionRecienteViewModel? Reciente { get; set; }
    }

    public class AplicarAnticipoViewModel
    {
        public AnticipoProveedorItem Anticipo { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<ImputacionRequest> Imputaciones { get; set; } = new();
        public string ClaveIdempotencia { get; set; } = string.Empty;
        /// <summary>B-1: aplicación de este anticipo registrada hace poco; null si no hay.</summary>
        public AvisoOperacionRecienteViewModel? Reciente { get; set; }
    }

    public class TesoreriaIndexViewModel
    {
        public ResumenTesoreria Resumen { get; set; } = new();
        public List<OrigenFondosItem> Origenes { get; set; } = new();
        public bool PuedeConfigurar { get; set; }
    }

    public class OrigenFondosFormViewModel
    {
        public OrigenFondosRequest Datos { get; set; } = new();
        public bool EsEdicion => Datos.Id.HasValue;
        public int Movimientos { get; set; }
    }

    public class ImputarNotaCreditoViewModel
    {
        public ComprobanteProveedorItem NotaCredito { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<ImputacionRequest> Imputaciones { get; set; } = new();
        public string ClaveIdempotencia { get; set; } = string.Empty;
        /// <summary>B-1: aplicación de esta nota de crédito registrada hace poco; null si no hay.</summary>
        public AvisoOperacionRecienteViewModel? Reciente { get; set; }
    }

    /// <summary>
    /// «Le debés» con su desglose (parcial <c>CuentaPorPagar/_LeDebes</c>, S-02). <paramref name="Todos"/>: la deuda con todos los
    /// proveedores («Les debés»).
    /// </summary>
    public sealed record LeDebesViewModel(DeudaConProveedor Deuda, bool Todos = false);

    public class EstadoCuentaViewModel
    {
        public EstadoCuentaProveedor Cuenta { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<PagoProveedorItem> Pagos { get; set; } = new();
        public List<AnticipoProveedorItem> Anticipos { get; set; } = new();
        public bool PuedeRegistrarComprobantes { get; set; }
        public bool PuedeRegistrarPagos { get; set; }
        /// <summary>«Le debés» con el proveedor (S-02): la misma cifra que el saldo neto de la cuenta corriente.</summary>
        public DeudaConProveedor Deuda { get; set; } = new();
    }

    public class AntiguedadDeudaViewModel
    {
        public AntiguedadDeuda Antiguedad { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public int? ProveedorId { get; set; }
        /// <summary>«Le debés» (S-02): con todos los proveedores o con el del filtro.</summary>
        public DeudaConProveedor Deuda { get; set; } = new();
    }

    /// <summary>
    /// H-09: un error del formulario con el campo que lo produjo (la clave de ModelState, p. ej. <c>Imputaciones[0].Monto</c>).
    /// <c>_CxpAlertas</c> los muestra todos juntos, con un enlace a cada campo. Clave vacía = error general.
    /// </summary>
    public sealed record ErrorFormularioCxp(string Campo, string Mensaje);

    /// <summary>
    /// Anulación con motivo obligatorio (<c>_CxpAnular</c>): la acción del controller, el registro, el texto del botón y la
    /// consecuencia. <see cref="ComprobanteId"/> y <see cref="AnticipoId"/> viajan como campos ocultos cuando la acción los pide.
    /// </summary>
    public sealed record AnulacionCxpViewModel(string Accion, int Id, string Etiqueta, string Ayuda)
    {
        public int? ComprobanteId { get; init; }
        public int? AnticipoId { get; init; }
    }

    /// <summary>
    /// Tabla de imputación compartida (<c>_CxpImputacion</c>): «Registrar pago», «Aplicar anticipo» y «Aplicar nota de crédito».
    /// En el pago (<see cref="Limite"/> nulo) cada fila tiene la casilla «Pagar el saldo» y el total es el importe del pago; al
    /// aplicar un saldo a favor, cada fila completa como máximo lo disponible. Solo presentación: el servidor valida todo.
    /// </summary>
    public sealed class ImputacionTablaViewModel
    {
        public List<ComprobanteProveedorItem> Pendientes { get; init; } = new();
        public List<ImputacionRequest> Previas { get; init; } = new();
        /// <summary>Prefijo del nombre de los campos: <c>Imputaciones</c> en el pago, <c>imputaciones</c> en las aplicaciones.</summary>
        public string Prefijo { get; init; } = "Imputaciones";
        /// <summary>Saldo a favor disponible para aplicar; nulo en el pago.</summary>
        public decimal? Limite { get; init; }
        /// <summary><c>anticipo</c> o nulo (nota de crédito): cambia los textos del resumen.</summary>
        public string? Origen { get; init; }
        public string Titulo { get; init; } = string.Empty;
        public string Ayuda { get; init; } = string.Empty;
        public bool EsPago => Limite is null;
    }

    /// <summary>
    /// B-12 (P-54): tope de los importes de Cuentas por pagar en el navegador. Es el mismo que acepta el servidor
    /// (<see cref="CuentaPorPagarService.ImporteMaximo"/>), no el general de <c>input-rules.js</c>; cada importe lo lleva en
    /// <c>data-monto-max</c>.
    /// </summary>
    public static class CuentaPorPagarImportesUi
    {
        public static string Maximo { get; } = CuentaPorPagarService.ImporteMaximo.ToString(CultureInfo.InvariantCulture);

        /// <summary>Un importe como lo lee un campo numérico y el script (punto decimal, dos decimales): «7438.02».</summary>
        public static string ParaCampo(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>B-3: el aviso de un comprobante ya cargado parecido al que se escribe («Ya cargaste A-1-1234 el 12/12/2026 por $ 9.000,00»).</summary>
    public static class ComprobanteParecidoUi
    {
        public static string Aviso(ComprobanteParecido p) =>
            $"Ya cargaste {p.NumeroComprobante} el {CuentaPorPagarUiHelper.Fecha(p.FechaEmision)} por {CuentaPorPagarUiHelper.Moneda(p.ImporteTotal)}";
    }

    /// <summary>
    /// B-1 (P-40): aviso al abrir un formulario de dinero cuando hace poco se registró lo mismo («Hace 3 minutos registraste un
    /// pago de $ 1.000,00 a este proveedor (ver el pago). Si es otro pago, seguí.»). No bloquea: informa y lleva a lo registrado
    /// (<see cref="Accion"/> e <see cref="Id"/>). Si lo registró otra persona, la nombra. Solo presentación.
    /// </summary>
    public sealed class AvisoOperacionRecienteViewModel
    {
        /// <summary>La frase hasta el enlace, sin punto final.</summary>
        public string Texto { get; init; } = string.Empty;
        /// <summary>Texto del enlace a lo registrado.</summary>
        public string Enlace { get; init; } = string.Empty;
        /// <summary>Acción de este controller que muestra lo registrado: <c>Pago</c>, <c>Anticipo</c> o <c>Detalle</c>.</summary>
        public string Accion { get; init; } = string.Empty;
        public int Id { get; init; }
        /// <summary>«Si es otro pago, seguí.», según lo que se está por registrar.</summary>
        public string Cierre { get; init; } = string.Empty;

        public static AvisoOperacionRecienteViewModel? AlPagar(OperacionRecienteCxp? operacion, string? usuarioActual) =>
            De(operacion, usuarioActual, "Si es otro pago, seguí.");

        public static AvisoOperacionRecienteViewModel? AlAnticipar(OperacionRecienteCxp? operacion, string? usuarioActual) =>
            De(operacion, usuarioActual, "Si es otro anticipo, seguí.");

        public static AvisoOperacionRecienteViewModel? AlAplicar(OperacionRecienteCxp? operacion, string? usuarioActual) =>
            De(operacion, usuarioActual, "Si es otra aplicación, seguí.");

        private static AvisoOperacionRecienteViewModel? De(OperacionRecienteCxp? operacion, string? usuarioActual, string cierre)
        {
            if (operacion is null)
                return null;

            var hace = operacion.Minutos switch
            {
                0 => "Hace menos de un minuto",
                1 => "Hace 1 minuto",
                var n => $"Hace {n} minutos"
            };
            var monto = CuentaPorPagarUiHelper.Moneda(operacion.Monto);
            var autor = string.IsNullOrWhiteSpace(operacion.CreadoPor) ? null : operacion.CreadoPor;
            var propia = autor is not null && string.Equals(autor, usuarioActual, StringComparison.OrdinalIgnoreCase);
            string Quien(string yo, string otro, string impersonal) => propia ? yo : autor is null ? impersonal : autor + " " + otro;

            return operacion.Tipo switch
            {
                TipoOperacionRecienteCxp.Pago => new()
                {
                    Texto = $"{hace} {Quien("registraste", "registró", "se registró")} un pago de {monto} a este proveedor",
                    Enlace = "ver el pago", Accion = "Pago", Id = operacion.Id, Cierre = cierre
                },
                TipoOperacionRecienteCxp.Anticipo => new()
                {
                    Texto = $"{hace} {Quien("registraste", "registró", "se registró")} un anticipo de {monto} a este proveedor",
                    Enlace = "ver el anticipo", Accion = "Anticipo", Id = operacion.Id, Cierre = cierre
                },
                TipoOperacionRecienteCxp.AplicacionAnticipo => new()
                {
                    Texto = $"{hace} {Quien("aplicaste", "aplicó", "se aplicaron")} {monto} de este anticipo {AQue(operacion.Comprobantes)}",
                    Enlace = "ver lo aplicado", Accion = "Anticipo", Id = operacion.Id, Cierre = cierre
                },
                _ => new()
                {
                    Texto = $"{hace} {Quien("aplicaste", "aplicó", "se aplicaron")} {monto} de esta nota de crédito {AQue(operacion.Comprobantes)}",
                    Enlace = "ver lo aplicado", Accion = "Detalle", Id = operacion.Id, Cierre = cierre
                }
            };
        }

        /// <summary>«a la factura A-1», «a las facturas A-1 y A-2»; con más de tres, solo cuántas.</summary>
        private static string AQue(IReadOnlyList<string> comprobantes) => comprobantes.Count switch
        {
            0 => "a facturas",
            1 => "a la factura " + comprobantes[0],
            > 3 => $"a {comprobantes.Count} facturas",
            _ => "a las facturas " + string.Join(", ", comprobantes.Take(comprobantes.Count - 1)) + " y " + comprobantes[^1]
        };
    }
}
