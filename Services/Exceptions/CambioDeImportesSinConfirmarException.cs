using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Exceptions;

/// <summary>
/// D-06: al volver a guardar una venta pendiente cambiaron importes que salen del catálogo y todavía nadie los
/// confirmó. No se guardó nada. <see cref="Comparacion"/> lleva lo que hay que mostrar y la huella que confirma.
/// </summary>
public sealed class CambioDeImportesSinConfirmarException : InvalidOperationException
{
    public CambioDeImportesSinConfirmarException(ComparacionImportesViewModel comparacion)
        : base("Cambiaron precios desde que se guardó esta venta. No se guardó nada: revisá los importes nuevos y confirmalos.")
    {
        Comparacion = comparacion;
    }

    public ComparacionImportesViewModel Comparacion { get; }
}
