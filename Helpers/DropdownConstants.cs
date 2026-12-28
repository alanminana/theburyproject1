using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Contiene constantes para listas desplegables reutilizables en toda la aplicación
    /// </summary>
    public static class DropdownConstants
    {
        public static readonly string[] EstadosCiviles = 
        {
            "Soltero/a", "Casado/a", "Divorciado/a", "Viudo/a", "Unión de hecho"
        };

        public static readonly string[] TiposEmpleo = 
        {
            "Relación de dependencia", "Autónomo", "Monotributista", "Informal"
        };

        // Las provincias salen de la lista oficial (ProvinciasOficiales, sembrada desde ProvinciasArgentinas).

        /// <summary>
        /// Documentos obligatorios para aprobar crédito.
        /// Nota: Veraz/CUIL son opcionales (dan puntos extra pero no son requisito).
        /// </summary>
        public static readonly TipoDocumentoCliente[] DocumentosClienteRequeridos =
        {
            TipoDocumentoCliente.DNI,
            TipoDocumentoCliente.ReciboSueldo,
            TipoDocumentoCliente.Servicio
        };

    }
}