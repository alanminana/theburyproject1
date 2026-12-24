using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.ViewModels
{
    /// <summary>Filtros de Calidad de datos, por dirección (GET): cambiar uno vuelve a la primera página.</summary>
    public sealed record FiltroCalidadDatos
    {
        public EntidadMaestra Entidad { get; set; } = EntidadMaestra.Cliente;

        /// <summary>Código de una regla del maestro elegido; otro valor se ignora.</summary>
        public string? Regla { get; set; }

        public GravedadInconsistencia? Gravedad { get; set; }

        public EstadoInconsistencia Estado { get; set; } = EstadoInconsistencia.Abierta;

        /// <summary>true = solo activos, false = solo inactivos, null = todos.</summary>
        public bool? Activo { get; set; }

        public string? Buscar { get; set; }

        public int Pagina { get; set; } = 1;
    }

    public sealed record InconsistenciaCalidadVista(
        string Regla,
        string Campo,
        GravedadInconsistencia Gravedad,
        string Descripcion,
        string? AccionSugerida,
        string? Restringe,
        string? Detalle,
        DateTime DetectadaEn,
        DateTime? ResueltaEn);

    public sealed record RegistroCalidadVista(
        int Id,
        string? Codigo,
        string Nombre,
        string? TipoDocumento,
        string? Documento,
        bool Activo,
        IReadOnlyList<InconsistenciaCalidadVista> Inconsistencias);

    public sealed record ReglaConCantidad(ReglaCalidad Regla, int Cantidad);

    public sealed class CalidadDatosListadoViewModel
    {
        public FiltroCalidadDatos Filtro { get; init; } = new();
        public IReadOnlyList<ReglaConCantidad> Reglas { get; init; } = [];
        public PaginatedResult<RegistroCalidadVista> Pagina { get; init; } = new() { PageNumber = 1 };

        /// <summary>Registros con inconsistencias en el estado del filtro, por maestro (las pestañas).</summary>
        public IReadOnlyDictionary<EntidadMaestra, int> PorEntidad { get; init; } = new Dictionary<EntidadMaestra, int>();
    }

    /// <summary>Aviso de un listado o de una ficha: cuántos registros, o qué le falta a uno.</summary>
    public sealed record CalidadDatosAvisoViewModel(
        EntidadMaestra Entidad,
        int Registros,
        IReadOnlyList<InconsistenciaCalidadVista> DelRegistro);
}

namespace TheBuryProject.ViewModels
{
    /// <summary>Una fila de la planilla de corrección en la vista previa o en el resultado.</summary>
    public sealed record FilaCorreccionVista(
        int Fila,
        int? EntidadId,
        string Nombre,
        AccionImportacionItem Accion,
        bool Aplicado,
        IReadOnlyList<CambioCampo> Cambios,
        IReadOnlyList<string> Resuelve,
        IReadOnlyList<string> Aparece,
        string? Mensaje);

    public sealed class CorreccionCalidadViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required EntidadMaestra Entidad { get; init; }
        public required IReadOnlyList<FilaCorreccionVista> Filas { get; init; }
    }

    /// <summary>Página «Corregir con una planilla»: lo filtrado, cuántos registros entran y las correcciones anteriores.</summary>
    public sealed class CorregirCalidadViewModel
    {
        public required FiltroCalidadDatos Filtro { get; init; }
        public required int Registros { get; init; }
        public required IReadOnlyList<string> Columnas { get; init; }
        public required IReadOnlyList<ImportacionLote> Anteriores { get; init; }
    }
}
