using System.Security.Claims;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Helper para verificar permisos del usuario en las vistas
    /// Permite ocultar elementos de UI según los permisos asignados al rol del usuario
    /// </summary>
    public static class PermissionHelper
    {
        /// <summary>
        /// Verifica si el usuario tiene un permiso específico
        /// </summary>
        /// <param name="user">Usuario actual (ClaimsPrincipal)</param>
        /// <param name="modulo">Módulo requerido (ej: "ventas", "clientes")</param>
        /// <param name="accion">Acción requerida (ej: "create", "view", "delete")</param>
        /// <returns>True si tiene el permiso, False si no</returns>
        /// <summary>
        /// Regla de negocio aprobada: la baja de clientes esta reservada a Administrador y SuperAdmin. Ademas del permiso
        /// <c>clientes.delete</c>, exige uno de esos roles: asi un rol con el permiso asignado a mano (p. ej. Gerente en bases
        /// anteriores a la regla) no puede dar de baja clientes.
        /// </summary>
        public static bool PuedeEliminarClientes(this ClaimsPrincipal user) =>
            user != null
            && user.TienePermiso("clientes", "delete")
            && (user.IsInRole("SuperAdmin") || user.IsInRole("Administrador"));

        public static bool TienePermiso(this ClaimsPrincipal user, string modulo, string accion)
        {
            if (user == null || !user.Identity?.IsAuthenticated == true)
                return false;

            // SuperAdmin siempre tiene todos los permisos
            if (user.IsInRole("SuperAdmin"))
                return true;

            return PermissionAliasHelper.HasPermissionClaim(user, modulo, accion);
        }

        /// <summary>
        /// Permiso independiente para ver y otorgar descuentos comerciales manuales
        /// (<c>ventas.discount</c>). Lo usan vistas y controllers; el backend lo exige por su cuenta.
        /// </summary>
        public static bool PuedeAplicarDescuentos(this ClaimsPrincipal user)
            => user.TienePermiso(
                TheBuryProject.Models.Constants.VentaConstants.PermisoDescuento.Modulo,
                TheBuryProject.Models.Constants.VentaConstants.PermisoDescuento.Accion);

        /// <summary>
        /// «Ajustar stock» (diálogo de ajuste y <c>MovimientoStock/Create</c>): el controlador exige <c>movimientos.view</c> en la
        /// clase y <c>movimientos.create</c> en la acción. Con uno solo, el botón terminaría en 403.
        /// </summary>
        public static bool PuedeAjustarStock(this ClaimsPrincipal user)
            => user.TieneTodosLosPermisos(("movimientos", "view"), ("movimientos", "create"));

        /// <summary>
        /// «Generar orden de compra» (<c>OrdenCompra/Create</c>): el controlador exige <c>ordenescompra.view</c> en la clase y
        /// <c>ordenescompra.create</c> en la acción.
        /// </summary>
        public static bool PuedeGenerarOrdenCompra(this ClaimsPrincipal user)
            => user.TieneTodosLosPermisos(("ordenescompra", "view"), ("ordenescompra", "create"));

        /// <summary>
        /// Verifica si el usuario tiene cualquiera de los permisos especificados
        /// </summary>
        public static bool TieneCualquierPermiso(this ClaimsPrincipal user, params (string modulo, string accion)[] permisos)
        {
            if (user == null || !user.Identity?.IsAuthenticated == true)
                return false;

            // SuperAdmin siempre tiene todos los permisos
            if (user.IsInRole("SuperAdmin"))
                return true;

            foreach (var (modulo, accion) in permisos)
            {
                if (user.TienePermiso(modulo, accion))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Verifica si el usuario tiene todos los permisos especificados
        /// </summary>
        public static bool TieneTodosLosPermisos(this ClaimsPrincipal user, params (string modulo, string accion)[] permisos)
        {
            if (user == null || !user.Identity?.IsAuthenticated == true)
                return false;

            // SuperAdmin siempre tiene todos los permisos
            if (user.IsInRole("SuperAdmin"))
                return true;

            foreach (var (modulo, accion) in permisos)
            {
                if (!user.TienePermiso(modulo, accion))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Obtiene todos los permisos del usuario actual
        /// </summary>
        public static IEnumerable<string> ObtenerPermisos(this ClaimsPrincipal user)
        {
            if (user == null || !user.Identity?.IsAuthenticated == true)
                return Enumerable.Empty<string>();

            return user.Claims
                .Where(c => c.Type == "Permission")
                .Select(c => c.Value)
                .Distinct()
                .OrderBy(p => p);
        }

        /// <summary>
        /// Verifica si el usuario es SuperAdmin
        /// </summary>
        public static bool EsSuperAdmin(this ClaimsPrincipal user)
        {
            return user?.IsInRole("SuperAdmin") == true;
        }
    }
}
