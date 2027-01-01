using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>
/// Circuito de estados de una orden de compra: solo hacia adelante, sin volver a Borrador.
/// Borrador → Enviada → Confirmada → EnTransito → Recibida; Cancelada desde cualquier estado no terminal.
/// A-2 de Proveedores (aprobada): la mercadería se recibe también desde Enviada, sin pasar por Confirmada (muchos proveedores no
/// confirman: mandan). Recibida se alcanza solo registrando la recepción (OrdenCompraService.RecepcionarAsync).
/// </summary>
public static class OrdenCompraTransiciones
{
    // El orden importa: el primero que no es recibir ni cancelar es el avance del circuito de envío (OrdenCompraAccionesUi.Avance).
    public static IReadOnlyList<EstadoOrdenCompra> Siguientes(EstadoOrdenCompra actual) => actual switch
    {
        EstadoOrdenCompra.Borrador => new[] { EstadoOrdenCompra.Enviada, EstadoOrdenCompra.Cancelada },
        EstadoOrdenCompra.Enviada => new[] { EstadoOrdenCompra.Confirmada, EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Cancelada },
        EstadoOrdenCompra.Confirmada => new[] { EstadoOrdenCompra.EnTransito, EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Cancelada },
        EstadoOrdenCompra.EnTransito => new[] { EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Cancelada },
        _ => Array.Empty<EstadoOrdenCompra>()
    };

    public static bool EsValida(EstadoOrdenCompra actual, EstadoOrdenCompra nuevo) =>
        Siguientes(actual).Contains(nuevo);
}
