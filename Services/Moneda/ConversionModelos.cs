using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    public sealed record FilaConversion(
        EntidadConvertida Entidad,
        int RegistroId,
        string Descripcion,
        string Campo,
        decimal ArsAnterior,
        decimal? UsdAnterior,
        decimal Usd,
        decimal ArsResultante);

    public sealed record CotizacionDeConversion(
        int Id,
        decimal Compra,
        FuenteCotizacionDolar Fuente,
        bool Manual,
        bool Desactualizada,
        DateTime FechaDatoUtc);

    /// <summary>Venta ya registrada sin costo congelado. Solo se informa: no se inventa ni se modifica ningún costo.</summary>
    public sealed record VentaSinCosto(string Venta, DateTime FechaUtc, string Producto);

    public sealed class VistaPreviaConversion
    {
        public required TipoConversionMonetaria Tipo { get; init; }

        public required ReferenciaMonetaria Referencia { get; init; }

        /// <summary>Cotización consultada que se aplicaría. Null si no hay ninguna válida.</summary>
        public CotizacionDeConversion? Cotizacion { get; init; }

        /// <summary>Motivos que impiden ejecutar. Con alguno no se aplica nada.</summary>
        public required IReadOnlyList<string> Bloqueos { get; init; }

        public required IReadOnlyList<string> Advertencias { get; init; }

        /// <summary>Importes afectados (se omiten los que son y siguen siendo cero).</summary>
        public required IReadOnlyList<FilaConversion> Filas { get; init; }

        public int Productos { get; init; }

        public int PreciosLista { get; init; }

        public int Servicios { get; init; }

        public int VentasSinCosto { get; init; }

        public IReadOnlyList<VentaSinCosto> MuestraVentasSinCosto { get; init; } = [];

        /// <summary>Identifica exactamente lo mostrado: si algo cambia, la confirmación se rechaza.</summary>
        public required string Huella { get; init; }

        public bool RequiereAceptarDesactualizada => Cotizacion is { Desactualizada: true };

        public bool PuedeEjecutarse => Bloqueos.Count == 0;
    }

    /// <summary>Un importe que la recuperación devuelve a como estaba antes de la conversión.</summary>
    public sealed record FilaRecuperacion(
        EntidadConvertida Entidad,
        int RegistroId,
        string Descripcion,
        string Campo,
        decimal ArsActual,
        decimal? UsdActual,
        decimal ArsRestaurado,
        decimal? UsdRestaurado);

    public sealed class VistaPreviaRecuperacion
    {
        /// <summary>La conversión que se quiere dejar sin efecto.</summary>
        public required TheBuryProject.Models.Entities.ConversionMonetaria Original { get; init; }

        public required bool VuelveADolarizado { get; init; }

        public required IReadOnlyList<string> Bloqueos { get; init; }

        public required IReadOnlyList<string> Advertencias { get; init; }

        public required IReadOnlyList<FilaRecuperacion> Filas { get; init; }

        public required string Huella { get; init; }

        public bool PuedeEjecutarse => Bloqueos.Count == 0;
    }

    public sealed record PedidoRecuperacion(int ConversionId, string Huella, Guid ClaveOperacion, string Motivo);

    public sealed record PedidoConversion(
        TipoConversionMonetaria Tipo,
        string Huella,
        Guid ClaveOperacion,
        string Motivo,
        bool AceptaDesactualizada);

    /// <summary>Quien ejecuta: <paramref name="TienePermiso"/> = tiene el permiso de Moneda de la operación (moneda.activate o moneda.revalue).</summary>
    public sealed record ActorConversion(string Usuario, bool TienePermiso, bool Automatica = false)
    {
        public static readonly ActorConversion Sistema = new("Sistema", false, true);
    }

    public sealed record ResultadoConversion(bool Exitoso, string Mensaje, int? ConversionId = null)
    {
        public static ResultadoConversion Falla(string mensaje) => new(false, mensaje);
    }
}
