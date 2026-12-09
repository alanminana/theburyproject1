namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// La cotización con la que el cliente aceptó el plan en dólares ya no es la vigente (o nunca se informó). Hay que mostrar la nueva y volver a
    /// pedir la aceptación expresa antes de otorgar (C-01 B). No se persiste nada.
    /// </summary>
    public sealed class CotizacionCambioDuranteOtorgamientoException(string mensaje, decimal? cotizacionVigente, int? cotizacionVigenteId)
        : InvalidOperationException(mensaje)
    {
        public decimal? CotizacionVigente { get; } = cotizacionVigente;
        public int? CotizacionVigenteId { get; } = cotizacionVigenteId;
    }
}
