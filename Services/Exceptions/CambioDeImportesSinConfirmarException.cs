using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Exceptions;

/// <summary>
/// Al guardar una venta cambiaron importes que salen del catálogo (D-06 en una venta pendiente; en modo dolarizado,
/// también respecto de lo que estaba en pantalla) y todavía nadie los confirmó. No se guardó nada. <see cref="Comparacion"/> lleva lo que hay que mostrar y la huella que confirma.
/// </summary>
public sealed class CambioDeImportesSinConfirmarException : InvalidOperationException
{
    public CambioDeImportesSinConfirmarException(ComparacionImportesViewModel comparacion)
        : base("Cambiaron precios de esta venta. No se guardó nada: revisá los importes nuevos y confirmalos.")
    {
        Comparacion = comparacion;
    }

    public ComparacionImportesViewModel Comparacion { get; }
}
