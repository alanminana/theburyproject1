using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Models
{
    /// <summary>
    /// S-15: la regla de los filtros rápidos del listado de proveedores, una sola para el listado (ProveedorController.Index) y para
    /// Exportar (ListadosPlanillaService): «Con deuda vencida» es alguna factura vencida sin pagar (<see cref="DeudaConProveedor.Vencido"/>
    /// mayor que 0, aunque tenga algo a favor sin usar) y «Con órdenes esperando», alguna orden ya mandada que todavía no llegó (un
    /// borrador no espera nada).
    /// </summary>
    public static class ProveedorFiltrosRapidos
    {
        public static HashSet<int> ConDeudaVencida(IReadOnlyDictionary<int, DeudaConProveedor> deudas) =>
            deudas.Where(d => d.Value.Vencido > 0m).Select(d => d.Key).ToHashSet();

        public static HashSet<int> ConOrdenesEsperando(IReadOnlyDictionary<int, OrdenesAbiertasProveedor> ordenes) =>
            ordenes.Where(o => o.Value.EsperandoMercaderia > 0).Select(o => o.Key).ToHashSet();

        /// <summary>Los proveedores que pasan los filtros elegidos (los dos juntos, si vienen los dos); null si no se eligió ninguno.</summary>
        public static IReadOnlyCollection<int>? Elegidos(HashSet<int>? conDeudaVencida, HashSet<int>? conOrdenesEsperando)
        {
            if (conDeudaVencida is null)
                return conOrdenesEsperando;
            if (conOrdenesEsperando is null)
                return conDeudaVencida;
            return conDeudaVencida.Intersect(conOrdenesEsperando).ToHashSet();
        }
    }
}
