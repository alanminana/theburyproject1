using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Permisos de usuario de las operaciones en dólares (Seguridad → Roles). Reemplazan la autorización general de la instalación (A10):
    /// cada operación exige el permiso de su módulo, tanto en la interfaz como en el servidor. Los criterios fiscales, contables y legales
    /// pendientes (<see cref="CriteriosPendientesDolares"/>) NO son permisos: siguen cerrando su superficie fuera del laboratorio para todos.
    /// </summary>
    public static class PermisosDolares
    {
        public const string ModuloCaja = "caja";

        /// <summary>Operar dólares billete en la caja: fondo inicial, cobros en dólares o mixtos, movimientos, traslados y declaraciones de cobro.</summary>
        public const string AccionCajaDolares = "dolares";

        public const string ModuloVentas = "ventas";

        /// <summary>Elegir o cambiar la moneda comercial a dólares en una venta o un presupuesto. Confirmar una venta ya pactada no lo exige.</summary>
        public const string AccionPactarDolares = "pactardolares";

        public const string MotivoSinCajaDolares =
            "No tenés permiso para operar dólares billete en la caja (Caja → Operar dólares billete).";

        public const string MotivoSinPactarDolares =
            "No tenés permiso para pactar ventas o presupuestos en dólares (Ventas → Pactar en dólares).";

        /// <summary>Falla cerrada cuando un servicio opcional no está disponible (dobles de prueba, composiciones parciales).</summary>
        public const string MotivoNoDisponible = "Las operaciones en dólares no están disponibles en este contexto.";

        /// <summary>Ubicación de la configuración de los créditos en dólares (antes en una página propia).</summary>
        public const string UbicacionConfiguracionCreditos = "Configuración → Créditos y mora → Crédito personal → Créditos en dólares";
    }

    /// <summary>Permisos de dólares del usuario actual. Sin usuario (procesos en segundo plano) no hay permiso: falla cerrado.</summary>
    public interface IPermisosDolares
    {
        /// <summary>Null si el usuario actual puede operar dólares billete en la caja; si no, el motivo.</summary>
        string? MotivoSinCajaDolares();

        /// <summary>Null si el usuario actual puede pactar ventas o presupuestos en dólares; si no, el motivo. No incluye el criterio fiscal VP-05.</summary>
        string? MotivoSinPactarDolares();
    }

    public sealed class PermisosDolaresUsuario(ICurrentUserService usuario) : IPermisosDolares
    {
        public string? MotivoSinCajaDolares() =>
            usuario.HasPermission(PermisosDolares.ModuloCaja, PermisosDolares.AccionCajaDolares) ? null : PermisosDolares.MotivoSinCajaDolares;

        public string? MotivoSinPactarDolares() =>
            usuario.HasPermission(PermisosDolares.ModuloVentas, PermisosDolares.AccionPactarDolares) ? null : PermisosDolares.MotivoSinPactarDolares;
    }
}
