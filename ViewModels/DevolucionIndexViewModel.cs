using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewModels;

/// <summary>Filtros rápidos de las devoluciones.</summary>
public enum VistaDevoluciones
{
    Todas,
    PorAprobar,
    PorCompletar,
    Terminadas
}

/// <summary>Filtros rápidos de las garantías (parámetro <c>garantiaVentana</c>).</summary>
public enum VistaGarantias
{
    Todas,
    Proximas,
    EnUso,
    Vencidas,
    Extendidas
}

/// <summary>Portada de Devoluciones: dos pestañas (devoluciones y garantías) sobre la misma dirección.</summary>
public class DevolucionIndexViewModel
{
    public bool EnGarantias { get; init; }
    public string Buscar { get; init; } = string.Empty;

    /// <summary>Columna de <see cref="ColumnasDevoluciones"/> por la que está ordenada la tabla; null con el orden de siempre.</summary>
    public string? OrdenadoPor { get; init; }
    public bool Descendente { get; init; }

    public VistaDevoluciones Vista { get; init; }
    public EstadoDevolucion? Estado { get; init; }
    public TipoResolucionDevolucion? Resolucion { get; init; }
    public IReadOnlyDictionary<VistaDevoluciones, int> Conteos { get; init; } = new Dictionary<VistaDevoluciones, int>();
    public PaginatedResult<Devolucion> Devoluciones { get; init; } = new();

    /// <summary>Parte en dólares billete de los reembolsos por hacer de esta página, por devolución.</summary>
    public IReadOnlyDictionary<int, ReembolsoEnDolares> ReembolsosEnDolares { get; init; } = new Dictionary<int, ReembolsoEnDolares>();

    public VistaGarantias VistaGarantias { get; init; }
    public EstadoGarantia? EstadoGarantia { get; init; }
    public IReadOnlyDictionary<VistaGarantias, int> ConteosGarantias { get; init; } = new Dictionary<VistaGarantias, int>();
    public PaginatedResult<Garantia> Garantias { get; init; } = new();

    /// <summary>Día comercial con el que se decide si una garantía venció.</summary>
    public DateTime Hoy { get; init; }

    /// <summary>Puede registrar devoluciones y ver las ventas, que es de donde salen.</summary>
    public bool PuedeIniciar { get; init; }
}
