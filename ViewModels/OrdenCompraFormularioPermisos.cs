using System.Security.Claims;
using TheBuryProject.Helpers;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Lo que el formulario de la orden de compra (Create_tw: alta y edición) ofrece según los permisos de quien lo usa. Lo decide el
    /// servidor (OrdenCompraController.CargarDatosSelectListsAsync): lo que no corresponde no sale en la página.
    /// </summary>
    /// <param name="VerCosto">El costo de compra de cada producto: en el buscador de productos y como precio inicial del producto traído.</param>
    /// <param name="AsociarProductos">«Agregarlo a sus productos»: asociar un producto al proveedor sin dejar la orden (S-07).</param>
    public sealed record OrdenCompraFormularioPermisos(bool VerCosto, bool AsociarProductos)
    {
        /// <summary>
        /// D7 (el costo de compra se ve solo con <c>productos.update</c>, como en el Catálogo y la ficha del proveedor) con la excepción
        /// acotada de A-4 (rediseño de Proveedores, aprobada el 2027-01-01): en el formulario de la orden también lo ve quien la arma,
        /// con <c>ordenescompra.create</c> en el alta y <c>ordenescompra.update</c> en la edición, porque necesita una referencia del
        /// precio para pedir. Sin ninguno de esos permisos el costo no sale del servidor y el precio se escribe a mano. Quien solo ve
        /// órdenes no llega a este formulario (Create y Edit exigen esos permisos).
        /// Asociar productos pide <c>proveedores.update</c>, el mismo permiso que editar los productos del proveedor en su ficha.
        /// </summary>
        public static OrdenCompraFormularioPermisos Para(ClaimsPrincipal usuario, bool esEdicion) => new(
            VerCosto: usuario.TienePermiso("productos", "update")
                || usuario.TienePermiso("ordenescompra", esEdicion ? "update" : "create"),
            AsociarProductos: usuario.TienePermiso("proveedores", "update"));
    }
}
