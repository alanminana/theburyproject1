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
    }

    public class ComprobanteProveedorFormViewModel
    {
        public ComprobanteProveedorRequest Datos { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public ProveedorOpcion? Proveedor { get; set; }
        public List<OrdenCompraOpcion> OrdenesCompra { get; set; } = new();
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
    }

    public class AnticipoFormViewModel
    {
        public AnticipoProveedorRequest Datos { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public ProveedorOpcion? Proveedor { get; set; }
        public List<ChequeOpcion> Cheques { get; set; } = new();
        public List<OrigenFondosItem> Origenes { get; set; } = new();
    }

    public class AplicarAnticipoViewModel
    {
        public AnticipoProveedorItem Anticipo { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<ImputacionRequest> Imputaciones { get; set; } = new();
        public string ClaveIdempotencia { get; set; } = string.Empty;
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
    }

    public class EstadoCuentaViewModel
    {
        public EstadoCuentaProveedor Cuenta { get; set; } = new();
        public List<ComprobanteProveedorItem> Pendientes { get; set; } = new();
        public List<PagoProveedorItem> Pagos { get; set; } = new();
        public List<AnticipoProveedorItem> Anticipos { get; set; } = new();
        public bool PuedeRegistrarComprobantes { get; set; }
        public bool PuedeRegistrarPagos { get; set; }
    }

    public class AntiguedadDeudaViewModel
    {
        public AntiguedadDeuda Antiguedad { get; set; } = new();
        public List<ProveedorOpcion> Proveedores { get; set; } = new();
        public int? ProveedorId { get; set; }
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
}
