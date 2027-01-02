using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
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
        /// <summary>Tanda 7 (CXP-05): con <c>proveedores.view</c>, el proveedor de cada fila es un enlace a su ficha.</summary>
        public bool PuedeVerProveedores { get; set; }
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

    /// <summary>
    /// Tanda 3 de Proveedores (S-03, CXP-16): «Registrar pago» tiene dos modos, «Pagar facturas» (<see cref="PagoProveedorFormViewModel"/>,
    /// Pagar_tw) y «Adelantar dinero» (<see cref="AnticipoFormViewModel"/>, Anticipar_tw). Lo común a los dos: el proveedor con su CUIT,
    /// «Le debés», lo que está a favor, los cheques y las cuentas de pago (parciales _PagoEncabezado y _PagoComoPagas). Cada modo envía a
    /// su acción de siempre, con su propia clave de idempotencia. Solo presentación: el servidor valida todo.
    /// </summary>
    public abstract class PagoProveedorModoViewModel
    {
        public ProveedorOpcion? Proveedor { get; set; }
        /// <summary>El CUIT para mostrar junto al nombre («30-00000002-3» o «pendiente»); null mientras no hay proveedor.</summary>
        public string? ProveedorCuit { get; set; }
        /// <summary>«Le debés» con el proveedor elegido (S-02); null mientras no hay proveedor.</summary>
        public DeudaConProveedor? Deuda { get; set; }
        /// <summary>P-02: notas de crédito con saldo sin usar, para «Tenés $ X a favor».</summary>
        public List<ComprobanteProveedorItem> NotasCreditoAFavor { get; set; } = new();
        /// <summary>P-02: anticipos vigentes con saldo sin aplicar, para «Tenés $ X a favor».</summary>
        public List<AnticipoProveedorItem> AnticiposAFavor { get; set; } = new();
        public List<ChequeOpcion> Cheques { get; set; } = new();
        /// <summary>Orígenes de fondos activos (Tesorería administrativa).</summary>
        public List<OrigenFondosItem> Origenes { get; set; } = new();
        /// <summary>S-03: el origen del último pago o anticipo de quien está pagando; va primero en la lista, sin elegirlo.</summary>
        public int? UltimoOrigenUsadoId { get; set; }
        /// <summary>B-1: pago o anticipo a este proveedor registrado hace poco; null si no hay.</summary>
        public AvisoOperacionRecienteViewModel? Reciente { get; set; }
        /// <summary>true al abrir la pantalla; false al volver de un envío rechazado, que conserva lo elegido.</summary>
        public bool AlAbrir { get; set; }
        /// <summary>true en «Adelantar dinero».</summary>
        public abstract bool EsAdelanto { get; }
        public decimal AFavor => NotasCreditoAFavor.Sum(n => n.SaldoPendiente) + AnticiposAFavor.Sum(a => a.SaldoSinAplicar);

        /// <summary>La columna «Cómo pagás» (_PagoComoPagas) con los datos del modo.</summary>
        public abstract PagoComoPagasVista ComoPagas();

        protected PagoComoPagasVista ComoPagas(MedioPagoProveedor medio, int? chequeId, int? origenFondosId, DateTime? fecha,
            string? referencia, string? observaciones) =>
            new(EsAdelanto, medio, chequeId, fecha, referencia, observaciones, Cheques,
                CuentaPorPagarUiHelper.OpcionesOrigen(Origenes, UltimoOrigenUsadoId, origenFondosId, AlAbrir));
    }

    public class PagoProveedorFormViewModel : PagoProveedorModoViewModel
    {
        public PagoProveedorRequest Datos { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        /// <summary>La factura que se eligió para pagar (<c>Pagar?comprobanteId=</c>): va primera y la vuelta de «Usar en facturas» la conserva.</summary>
        public int? ComprobanteId { get; set; }
        public override bool EsAdelanto => false;

        public override PagoComoPagasVista ComoPagas() =>
            ComoPagas(Datos.Medio, Datos.ChequeId, Datos.OrigenFondosId, Datos.Fecha, Datos.Referencia, Datos.Observaciones);
    }

    public class AnticipoFormViewModel : PagoProveedorModoViewModel
    {
        public AnticipoProveedorRequest Datos { get; set; } = new();
        public override bool EsAdelanto => true;

        public override PagoComoPagasVista ComoPagas() =>
            ComoPagas(Datos.Medio, Datos.ChequeId, Datos.OrigenFondosId, Datos.Fecha, Datos.Referencia, Datos.Observaciones);
    }

    /// <summary>
    /// La columna «Cómo pagás» del pago y del adelanto (parcial <c>_PagoComoPagas</c>): medio, cheque emitido, cuenta de pago, fecha,
    /// referencia y observaciones, con los mismos nombres de campo en los dos modos.
    /// </summary>
    public sealed record PagoComoPagasVista(
        bool EsAdelanto,
        MedioPagoProveedor Medio,
        int? ChequeId,
        DateTime? Fecha,
        string? Referencia,
        string? Observaciones,
        IReadOnlyList<ChequeOpcion> Cheques,
        IReadOnlyList<OpcionOrigenFondos> Origenes);

    /// <summary>Una cuenta de pago en la lista «Origen de los fondos»: su texto («Banco (la última que usaste)») y si va elegida.</summary>
    public sealed record OpcionOrigenFondos(int Id, string Texto, bool Elegida);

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
    /// S-10(b) (§8.7 del plan de Proveedores): «Usar saldo a favor», la misma pantalla para una nota de crédito (ImputarNotaCredito_tw) y
    /// para un adelanto (AplicarAnticipo_tw), en el parcial <c>_UsarSaldoAFavor</c>. Cada una envía a su acción de siempre
    /// (<see cref="Accion"/>), con sus campos de siempre. Solo presentación: el servidor valida que nada supere el saldo de la factura ni
    /// lo disponible.
    /// </summary>
    public sealed class UsarSaldoAFavorVista
    {
        /// <summary>La acción del POST y su id: <c>AplicarAnticipo</c> o <c>ImputarNotaCredito</c>.</summary>
        public string Accion { get; init; } = string.Empty;
        public int Id { get; init; }
        /// <summary>true para un adelanto (anticipo); false para una nota de crédito.</summary>
        public bool EsAdelanto { get; init; }
        /// <summary>«la nota de crédito NC-1» o «el adelanto del 15/12/2026».</summary>
        public string Nombre { get; init; } = string.Empty;
        public string ProveedorNombre { get; init; } = string.Empty;
        public decimal Disponible { get; init; }
        /// <summary>Por qué no se puede usar (anulado o sin saldo); null si se puede.</summary>
        public string? NoSePuede { get; init; }
        /// <summary>La pantalla del saldo a favor (<c>Detalle</c> o <c>Anticipo</c>), para la miga, «Cancelar» y «Volver a …».</summary>
        public string AccionDelSaldo { get; init; } = string.Empty;
        public string TextoMiga { get; init; } = string.Empty;
        public string TextoVolverAlSaldo { get; init; } = string.Empty;
        public List<ComprobanteProveedorItem> Pendientes { get; init; } = new();
        /// <summary>Los importes que se muestran: lo enviado si el servidor lo rechazó, o la sugerencia al abrir.</summary>
        public List<ImputacionRequest> Imputaciones { get; init; } = new();
        public string ClaveIdempotencia { get; init; } = string.Empty;
        public AvisoOperacionRecienteViewModel? Reciente { get; init; }

        public string Titulo => $"Usar {Nombre} de {ProveedorNombre}";

        public static UsarSaldoAFavorVista DeAnticipo(AplicarAnticipoViewModel vm)
        {
            var a = vm.Anticipo;
            return new()
            {
                Accion = "AplicarAnticipo", Id = a.Id, EsAdelanto = true,
                Nombre = "el adelanto del " + CuentaPorPagarUiHelper.Fecha(a.Fecha), ProveedorNombre = a.ProveedorNombre,
                Disponible = a.SaldoSinAplicar,
                NoSePuede = a.Anulado ? "El anticipo está anulado: no se puede aplicar."
                    : a.SaldoSinAplicar <= 0m ? "El anticipo no tiene saldo a favor sin aplicar." : null,
                AccionDelSaldo = "Anticipo", TextoMiga = "Anticipo del " + CuentaPorPagarUiHelper.Fecha(a.Fecha),
                TextoVolverAlSaldo = "Volver al anticipo",
                Pendientes = vm.Pendientes, Imputaciones = vm.Imputaciones, ClaveIdempotencia = vm.ClaveIdempotencia, Reciente = vm.Reciente
            };
        }

        public static UsarSaldoAFavorVista DeNotaCredito(ImputarNotaCreditoViewModel vm)
        {
            var nc = vm.NotaCredito;
            return new()
            {
                Accion = "ImputarNotaCredito", Id = nc.Id, EsAdelanto = false,
                Nombre = "la nota de crédito " + nc.NumeroComprobante, ProveedorNombre = nc.ProveedorNombre,
                Disponible = nc.SaldoPendiente,
                NoSePuede = nc.Estado == EstadoComprobanteProveedor.Anulado ? "La nota de crédito está anulada: no se puede aplicar."
                    : nc.SaldoPendiente <= 0m ? "La nota de crédito no tiene saldo sin aplicar." : null,
                AccionDelSaldo = "Detalle", TextoMiga = nc.NumeroComprobante, TextoVolverAlSaldo = "Volver a la nota de crédito",
                Pendientes = vm.Pendientes, Imputaciones = vm.Imputaciones, ClaveIdempotencia = vm.ClaveIdempotencia, Reciente = vm.Reciente
            };
        }
    }

    /// <summary>
    /// «Le debés» con su desglose (parcial <c>CuentaPorPagar/_LeDebes</c>, S-02). <paramref name="Todos"/>: la deuda con todos los
    /// proveedores («Les debés»).
    /// </summary>
    public sealed record LeDebesViewModel(DeudaConProveedor Deuda, bool Todos = false);

    public partial class EstadoCuentaViewModel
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
