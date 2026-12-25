using System.Text.Json.Serialization;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>Un problema de una fila de la planilla de altas: la columna (null si es de la fila entera) y qué hay que corregir.</summary>
    public sealed record ErrorAlta(string? Columna, string Mensaje)
    {
        [JsonIgnore]
        public string Texto => Columna == null ? Mensaje : $"{Columna}: {Mensaje}";
    }

    /// <summary>
    /// Lo que se guarda de cada fila de una planilla de altas (en <see cref="ImportacionLoteItem.CambiosJson"/>): las celdas tal como
    /// vinieron (al aplicar se vuelven a leer con los datos de ese momento) y lo que hay que corregir.
    /// </summary>
    internal sealed record DetalleAltaPlanilla(string Nombre, string? Clave, string[] Celdas, IReadOnlyList<ErrorAlta> Errores);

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

    /// <summary>Una fila de la vista previa (o del resultado) de una planilla de altas.</summary>
    public sealed record FilaAltaVista(
        int Fila, string Nombre, string? Clave, AccionImportacionItem Accion, bool Aplicado, int? EntidadId, IReadOnlyList<ErrorAlta> Errores);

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
