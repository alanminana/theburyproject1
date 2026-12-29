using TheBuryProject.Helpers.Ayuda;

namespace TheBuryProject.ViewModels
{
    public sealed record GrupoGuiasAyuda(ModuloAyuda Modulo, IReadOnlyList<GuiaAyuda> Guias);

    /// <summary>
    /// Diálogo «¿Cómo funciona?» de una pantalla armado con guías del centro (<c>Views/Ayuda/_DialogoGuias.cshtml</c>). Muestra solo las
    /// pestañas cuya guía el usuario puede ver; sin ninguna, no se dibuja y el botón de ayuda abre el panel general.
    /// </summary>
    public sealed record AyudaDialogoViewModel(string Id, string Titulo, IReadOnlyList<PestanaAyuda> Pestanas);

    /// <summary>Centro de ayuda: buscador, filtro por rol y guías por módulo (solo las que el usuario puede ver).</summary>
    public sealed class AyudaIndexViewModel
    {
        public string? Consulta { get; init; }
        public string? Rol { get; init; }
        public ModuloAyuda? Modulo { get; init; }
        public IReadOnlyList<string> Roles { get; init; } = [];

        /// <summary>Resultados de la búsqueda; null si no se buscó.</summary>
        public IReadOnlyList<ResultadoAyuda>? Resultados { get; init; }
        public IReadOnlyList<GrupoGuiasAyuda> Grupos { get; init; } = [];
    }

    /// <summary>Manual para imprimir: las guías que el usuario puede ver (del módulo y del rol elegidos), agrupadas por módulo.</summary>
    public sealed class AyudaManualViewModel
    {
        public ModuloAyuda? Modulo { get; init; }
        public string? Rol { get; init; }
        public IReadOnlyList<string> Roles { get; init; } = [];
        public IReadOnlyList<GrupoGuiasAyuda> Grupos { get; init; } = [];
    }

    public sealed class AyudaGuiaViewModel
    {
        public required GuiaAyuda Guia { get; init; }
        public required ModuloAyuda Modulo { get; init; }

        /// <summary>Roles que tienen alguno de los permisos de la guía, según la matriz real de roles (incluye roles personalizados).</summary>
        public IReadOnlyList<string> RolesQuePueden { get; init; } = [];
        public RecorridoAyuda? Recorrido { get; init; }

        /// <summary>Url de la pantalla con el recorrido, o null si el usuario no puede abrir esa pantalla.</summary>
        public string? UrlRecorrido { get; init; }
        public IReadOnlyList<GuiaAyuda> Relacionadas { get; init; } = [];
    }
}
