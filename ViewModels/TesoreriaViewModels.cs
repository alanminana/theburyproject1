using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// «Pagos hechos» (Tesoreria/Index, tanda 7 de Proveedores): el período, los totales por cuenta del resumen, la lista de pagos y
    /// adelantos y las cuentas de pago en su ventana. Solo estado de pantalla: los permisos los decide el controller y los importes, el
    /// servicio.
    /// </summary>
    public class PagosHechosViewModel
    {
        public PagosHechosFiltro Filtro { get; set; } = new();
        /// <summary>El total y los totales por cuenta del período (TesoreriaService.ObtenerResumenAsync, el de siempre).</summary>
        public ResumenTesoreria Resumen { get; set; } = new();
        /// <summary>La página de pagos y adelantos del período, con la cuenta y la búsqueda.</summary>
        public PagosHechosPagina Lista { get; set; } = new();
        /// <summary>Las cuentas de pago (orígenes de fondos) sin las eliminadas, con sus movimientos.</summary>
        public List<OrigenFondosItem> Cuentas { get; set; } = new();

        /// <summary>tesoreria.configure: «Nueva cuenta», «Editar» y «Eliminar» en las cuentas de pago.</summary>
        public bool PuedeConfigurar { get; set; }
        /// <summary>cuentasporpagar.view: «Ver» y el número abren el pago o el adelanto.</summary>
        public bool PuedeVerDetalle { get; set; }
        /// <summary>proveedores.view: el proveedor abre su ficha.</summary>
        public bool PuedeVerProveedor { get; set; }
        /// <summary>cuentasporpagar.pay: el estado vacío ofrece «Registrar pago».</summary>
        public bool PuedeRegistrarPagos { get; set; }

        /// <summary>
        /// «Cuentas de pago» se abre al cargar: la pide <c>?cuentas=</c> o es la vuelta de guardar o eliminar una cuenta (su aviso va
        /// adentro) o de un envío que el servidor rechazó.
        /// </summary>
        public bool AbrirCuentas { get; set; }
        /// <summary>
        /// La ventana que se abre encima de «Cuentas de pago» al cargar (id del &lt;dialog&gt;): la de una cuenta nueva o la de editar una.
        /// </summary>
        public string? AbrirEncima { get; set; }
        /// <summary>Lo que se escribió en la ventana de una cuenta y el servidor rechazó, con sus errores: se reabre con lo escrito.</summary>
        public CuentaRechazada? Rechazo { get; set; }

        public const string DialogoCuentas = "tes-cuentas";

        /// <summary>true si hay búsqueda o cuenta elegida: decide el texto de la lista vacía.</summary>
        public bool Filtrado => !string.IsNullOrWhiteSpace(Filtro.Busqueda) || Filtro.Cuenta.HasValue;
    }

    /// <summary>Un envío de la ventana de una cuenta de pago que el servidor rechazó: lo escrito y cada mensaje junto a su campo.</summary>
    public sealed record CuentaRechazada(OrigenFondosRequest Datos, IReadOnlyDictionary<string, string[]> Errores);
}
