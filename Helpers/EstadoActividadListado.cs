namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Filtro «Estado» de los listados de clientes y de proveedores (2026-12-24, pedido del propietario). Por defecto
    /// muestran solo los activos: un cliente o proveedor inactivo no inicia operaciones nuevas, y la importación de
    /// maestros dejó inactivos a la mayoría. «Todos» viaja explícito en la URL para que se conserve al paginar y ordenar.
    /// </summary>
    public static class EstadoActividadListado
    {
        public const string Activos = "activos";
        public const string Inactivos = "inactivos";
        public const string Todos = "todos";

        /// <summary>Lo que no es «inactivos» ni «todos» (incluido el parámetro ausente) es el estado por defecto.</summary>
        public static string Normalizar(string? estado) => estado?.Trim().ToLowerInvariant() switch
        {
            Inactivos => Inactivos,
            Todos => Todos,
            _ => Activos,
        };

        public static bool EsPorDefecto(string? estado) => Normalizar(estado) == Activos;

        /// <summary>true: solo activos; false: solo inactivos; null: todos.</summary>
        public static bool? FiltroActivo(string? estado) => Normalizar(estado) switch
        {
            Inactivos => false,
            Todos => null,
            _ => true,
        };
    }
}
