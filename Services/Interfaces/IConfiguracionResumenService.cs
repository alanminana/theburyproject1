using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>Qué partes del resumen se piden: solo las de las secciones que el usuario puede ver.</summary>
    /// <param name="CalidadDatos">Los maestros de Calidad de datos que el usuario puede ver (la pantalla filtra igual); vacío, no se pide.</param>
    public sealed record ResumenConfiguracionPedido(bool CreditoPersonal, bool Dolar, bool Servicios, IReadOnlyList<EntidadMaestra> CalidadDatos);

    /// <summary>
    /// Estado de lo que una venta exige tener configurado. Cada dato es null si no se pidió.
    /// </summary>
    /// <param name="FaltaRecargoGeneral">No hay recargo general del crédito personal (0 % sí cuenta como cargado).</param>
    /// <param name="FaltaPlantillaContrato">No hay plantilla del contrato activa: no se puede generar el contrato.</param>
    /// <param name="FaltaRecargoAtraso">No hay recargo por atraso vigente y activo: el contrato no puede indicar el interés por mora.</param>
    /// <param name="Dolar">Estado del dólar, el mismo que ve Configuración → Dólar.</param>
    /// <param name="ServiciosSinPrecio">Envíos y armados que se ofrecen con precio 0.</param>
    /// <param name="CalidadDatosPendientes">Registros con datos por completar o revisar, de los maestros pedidos.</param>
    public sealed record ResumenConfiguracion(
        bool? FaltaRecargoGeneral,
        bool? FaltaPlantillaContrato,
        bool? FaltaRecargoAtraso,
        EstadoDolar? Dolar,
        int? ServiciosSinPrecio,
        int? CalidadDatosPendientes);

    /// <summary>
    /// Resumen de solo lectura para la página de inicio de Configuración. Reúne chequeos que ya existen en cada servicio; no agrega
    /// reglas ni cambia datos.
    /// </summary>
    public interface IConfiguracionResumenService
    {
        Task<ResumenConfiguracion> ResumirAsync(ResumenConfiguracionPedido pedido, CancellationToken cancellationToken = default);
    }
}
