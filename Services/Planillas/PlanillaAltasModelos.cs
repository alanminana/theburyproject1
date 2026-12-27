using System.Text.Json.Serialization;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Un problema de una fila de la planilla de altas: la columna (null si es de la fila entera) y qué hay que corregir. También
    /// guarda los avisos de la fila (<see cref="DetalleAltaPlanilla.Avisos"/>), que no la frenan.
    /// </summary>
    public sealed record ErrorAlta(string? Columna, string Mensaje)
    {
        [JsonIgnore]
        public string Texto => Columna == null ? Mensaje : $"{Columna}: {Mensaje}";
    }

    /// <summary>
    /// Lo que se guarda de cada fila de una planilla de altas (en <see cref="ImportacionLoteItem.CambiosJson"/>): las celdas tal como
    /// vinieron (al aplicar se vuelven a leer con los datos de ese momento), lo que hay que corregir y, en la planilla única, los
    /// avisos de la fila (por ejemplo, un obligatorio vacío que se completó con su valor provisional). Los avisos no frenan la fila;
    /// sin avisos no se escriben (el detalle de «Dar de alta» queda igual que antes).
    /// </summary>
    internal sealed record DetalleAltaPlanilla(
        string Nombre, string? Clave, string[] Celdas, IReadOnlyList<ErrorAlta> Errores,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ErrorAlta>? Avisos = null);

    /// <summary>
    /// Cómo se leen las filas que crean registros. «Dar de alta con una planilla» (<see cref="Altas"/>) las lee como siempre. La
    /// planilla única (Q-43, <see cref="Unica"/>) acepta los valores provisionales y completa con ellos los obligatorios vacíos que los
    /// tienen (<see cref="AltasPlanilla.SeCompletaConProvisional"/>), con un aviso en la fila; lee «Estado» (vacía: Activo) y deja crear
    /// un producto inactivo sin precio de venta (vacío o 0), como la importación inicial (DEC-04).
    /// </summary>
    internal sealed record OpcionesAlta(bool PermitirProvisionales, bool LeerEstado)
    {
        /// <summary>Clave y encabezado de cada celda de la fila, en orden. Null: las de <see cref="AltasPlanilla.Columnas"/>.</summary>
        public IReadOnlyList<(string Clave, string Encabezado)>? Columnas { get; init; }

        /// <summary>«Dar de alta con una planilla»: sin provisionales, sin estado y con sus columnas.</summary>
        public static OpcionesAlta Altas { get; } = new(PermitirProvisionales: false, LeerEstado: false);

        /// <summary>La planilla única del maestro, con sus columnas (<see cref="PlanillaUnica.Columnas"/>).</summary>
        public static OpcionesAlta Unica(EntidadMaestra entidad) => new(PermitirProvisionales: true, LeerEstado: true)
        {
            Columnas = PlanillaUnica.Columnas(entidad).Select(c => (c.Clave, c.Encabezado)).ToList(),
        };
    }

    /// <summary>Una fila que impide deshacer una planilla: el número de fila y el motivo (sin datos personales).</summary>
    public sealed record BloqueoDeshacer(int Fila, string Motivo);

    /// <summary>
    /// PLA-004: el último intento de deshacer una planilla, guardado en <see cref="ImportacionLote.Resumen"/>. Si se deshizo,
    /// <see cref="Deshecha"/>; si no se pudo, las filas que lo impidieron.
    /// </summary>
    public sealed record ResumenDeshacer(DateTime Intento, DateTime? Deshecha, int TotalBloqueos, IReadOnlyList<BloqueoDeshacer> Bloqueos);

    /// <summary>
    /// El bloque «Deshacer» de una planilla aplicada («Cambiar datos» o altas), <c>Planillas/_DeshacerPlanilla</c>: el botón (si
    /// <paramref name="Puede"/>), cuándo se deshizo y qué lo impidió la última vez.
    /// </summary>
    public sealed record DeshacerPlanillaVista(
        int LoteId, EstadoImportacionLote Estado, ResumenDeshacer? Resumen, string Accion, bool Puede, string Confirmar, string Explicacion);

    /// <summary>
    /// Una fila de la vista previa (o del resultado) de una planilla de altas o de una fila que crea en la planilla única. Los avisos
    /// (planilla única: un obligatorio completado con su provisional, un posible duplicado) no frenan la fila; «Dar de alta» no tiene.
    /// </summary>
    public sealed record FilaAltaVista(
        int Fila, string Nombre, string? Clave, AccionImportacionItem Accion, bool Aplicado, int? EntidadId, IReadOnlyList<ErrorAlta> Errores,
        IReadOnlyList<ErrorAlta>? Avisos = null);

    /// <summary>Vista previa (o resultado) de una planilla de altas (PLA-003).</summary>
    public sealed class LoteAltaViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required EntidadMaestra Entidad { get; init; }
        public required IReadOnlyList<FilaAltaVista> Filas { get; init; }

        /// <summary>El último intento de deshacerla (null si nunca se intentó).</summary>
        public ResumenDeshacer? Deshacer { get; init; }

        public IEnumerable<FilaAltaVista> ParaCrear => Filas.Where(f => f.Accion == AccionImportacionItem.Crear);
        public IEnumerable<FilaAltaVista> Rechazadas =>
            Filas.Where(f => f.Accion is AccionImportacionItem.Error or AccionImportacionItem.Conflicto);
    }
}
