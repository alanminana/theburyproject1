namespace TheBuryProject.Models.Constants
{
    /// <summary>
    /// Constantes para el módulo de ventas
    /// </summary>
    public static class VentaConstants
    {
        public const string PREFIJO_COTIZACION = "COT";
        public const string PREFIJO_VENTA = "VTA";
        public const string FORMATO_NUMERO_VENTA = "{0}-{1}-{2:D6}";
        public const string FORMATO_PERIODO = "yyyyMM";

        public static class FacturaPrefijos
        {
            public const string TIPO_A = "FA-A";
            public const string TIPO_B = "FA-B";
            public const string TIPO_C = "FA-C";
            public const string NOTA_CREDITO = "NC";
            public const string NOTA_DEBITO = "ND";
            public const string GENERICO = "FA";
        }

        /// <summary>
        /// Permiso independiente para otorgar descuentos comerciales manuales (línea o general).
        /// No lo implican ventas.create/update/invoice: debe asignarse explícitamente desde Seguridad.
        /// </summary>
        public static class PermisoDescuento
        {
            public const string Modulo = "ventas";
            public const string Accion = "discount";
            public const string Claim = "ventas.discount";
            public const string MensajeSinPermiso =
                "No tenés permiso para aplicar ni modificar descuentos en las ventas.";
        }

        /// <summary>
        /// Fase 4.9 (circuito de permisos): editar SOLO los borradores propios o asignados (<c>Venta.VendedorUserId</c> igual
        /// al usuario actual) en un estado editable. <c>ventas.update</c> sigue editando cualquier venta editable.
        /// </summary>
        public static class PermisoEditarBorrador
        {
            public const string Modulo = "ventas";
            public const string Accion = "editdraft";
            public const string Claim = "ventas.editdraft";
            public const string MensajeVentaAjena =
                "Solo podés modificar tus propias ventas en borrador (o las que tenés asignadas).";
        }

        /// <summary>
        /// Fase 4.9 (circuito de permisos): confirmar, cobrar y facturar (con <c>ventas.invoice</c>) una venta preparada desde la pantalla de
        /// confirmación de solo lectura, con turno de caja propio, sin poder crear ni editar ventas. Es el ÚNICO permiso que confirma una venta
        /// (<c>ventas.create</c> ya no alcanza: el vendedor prepara, no confirma).
        /// </summary>
        public static class PermisoConfirmar
        {
            public const string Modulo = "ventas";
            public const string Accion = "confirm";
            public const string Claim = "ventas.confirm";
        }

        public static class ErrorMessages
        {
            public const string VENTA_NO_ENCONTRADA = "Venta no encontrada";
            public const string VENTA_YA_CANCELADA = "La venta ya está cancelada";
        }
    }
}
