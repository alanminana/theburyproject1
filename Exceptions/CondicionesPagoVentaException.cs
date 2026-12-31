using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Exceptions;

/// <summary>
/// Excepcion de dominio para rechazos de venta por condiciones de pago del carrito.
/// </summary>
public sealed class CondicionesPagoVentaException : InvalidOperationException, IRechazoPorConfiguracion
{
    public CondicionesPagoVentaException(string message)
        : base(message)
    {
    }

    /// <param name="falta">B-9: si el rechazo se arregla en Configuración (p. ej. no hay planes de crédito personal), qué falta.</param>
    public CondicionesPagoVentaException(string message, FaltaConfiguracion? falta)
        : base(message)
    {
        Falta = falta;
    }

    public FaltaConfiguracion? Falta { get; }
}
