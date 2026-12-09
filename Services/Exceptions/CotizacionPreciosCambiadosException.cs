namespace TheBuryProject.Services.Exceptions;

/// <summary>El total que mostraba la simulación ya no es el vigente: no se guardó y hay que volver a simular.</summary>
public sealed class CotizacionPreciosCambiadosException : InvalidOperationException
{
    public CotizacionPreciosCambiadosException(decimal totalVigente)
        : base($"Los precios cambiaron desde la simulación: el total ahora es $ {totalVigente:N2}. " +
               "No se guardó la cotización: revisá los importes nuevos y guardá de nuevo.")
    {
    }
}
