using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// «Importar / Exportar» de un listado (Clientes, Proveedores y Catálogo: productos, categorías y marcas): el menú, el botón «?»
    /// con la explicación y las ventanas para importar. Reemplaza las pantallas «Planillas de …», «Cambiar precios» y «Cargar el stock
    /// contado». Cada opción aparece solo con su permiso (<see cref="PlanillasUi"/>); sin ninguna, no dibuja nada.
    /// </summary>
    public class PlanillasMenuViewComponent : ViewComponent
    {
        /// <summary>Cuántas planillas anteriores muestra cada ventana.</summary>
        private const int Ultimas = 5;

        private readonly PlanillaService _planillas;

        public PlanillasMenuViewComponent(PlanillaService planillas) => _planillas = planillas;

        /// <param name="clase">El aspecto del botón del menú: el de los botones secundarios de ese listado.</param>
        public async Task<IViewComponentResult> InvokeAsync(EntidadMaestra entidad, string clase)
        {
            var usuario = UserClaimsPrincipal;
            if (!PlanillasUi.SeBajan.Contains(entidad) || !PlanillasUi.VeElMenu(usuario, entidad))
                return Content(string.Empty);

            var ct = HttpContext.RequestAborted;
            var nombre = usuario.Identity?.Name;
            var productos = entidad == EntidadMaestra.Producto;
            var puedeCrear = PlanillasUi.PuedeDarDeAlta(usuario, entidad);
            var puedeModificar = PlanillasUi.PuedeModificar(usuario, entidad);
            var subir = puedeCrear || puedeModificar;
            var precios = productos && PlanillasUi.PuedeCambiarPrecios(usuario);
            var stock = productos && PlanillasUi.PuedeCargarStock(usuario);
            // D5: con la dolarización activa los productos no se crean por planilla y los precios no se cambian con la planilla en pesos.
            var dolarizado = productos && (precios || puedeCrear) && await _planillas.DolarizadoAsync(ct);

            // El filtro del listado, tal como está en su dirección: Exportar trae lo mismo que se ve.
            var llevaFiltro = PlanillasUi.ListadoFiltra(entidad);
            var ruta = new Dictionary<string, string?>();
            if (llevaFiltro)
            {
                foreach (var (clave, valor) in Request.Query)
                {
                    if (PlanillasUi.ParametrosDelFiltro.Contains(clave) && !string.IsNullOrWhiteSpace(valor))
                        ruta[clave] = valor.ToString();
                }
            }

            // Las de antes («Cambiar datos» y altas) se siguen viendo con sus permisos de antes, que ya exigen poder subir.
            IReadOnlyList<ImportacionLote> anteriores = subir
                ? await _planillas.UltimasDelMaestroAsync(entidad, nombre, cambiarDatos: PlanillasUi.PuedeCambiar(usuario, entidad),
                    altas: puedeCrear, subir: subir, Ultimas, ct)
                : [];

            // La ventana que se rechazó (o la de la dirección de antes), solo si es de este maestro, con su error.
            var abrir = PlanillasUi.VentanaDe(TempData[PlanillasUi.ClaveVentana] as string, entidad);
            // Se lee siempre: sin leerlo, TempData lo guardaría para otra página.
            var errorArchivo = TempData[PlanillasUi.ErrorArchivo] as string;
            var vista = new PlanillasMenuVista
            {
                Entidad = entidad,
                Clase = clase,
                Ruta = ruta,
                LlevaFiltro = llevaFiltro,
                PuedeBajar = PlanillasUi.PuedeBajar(usuario, entidad),
                PuedeModificar = puedeModificar,
                PuedeCrear = puedeCrear,
                AltaDolarizada = puedeCrear && dolarizado,
                Precios = precios,
                Stock = stock,
                Dolarizado = dolarizado,
                Columnas = puedeModificar ? PerfilPlanilla.Unica.Campos(entidad).Select(c => c.Encabezado).ToList() : [],
                ObligatoriasAlCrear = puedeCrear && !dolarizado
                    ? PlanillaUnica.Columnas(entidad).Where(c => c.ObligatoriaAlCrear).Select(c => c.Encabezado).ToList()
                    : [],
                Anteriores = anteriores,
                AnterioresPrecios = precios ? await _planillas.UltimasPreciosAsync(nombre, Ultimas, ct) : [],
                AnterioresStock = stock ? await _planillas.UltimasStockAsync(nombre, Ultimas, ct) : [],
                Abrir = abrir,
                ErrorArchivo = abrir != null ? errorArchivo : null,
            };
            // Solo puede crear productos y la dolarización está activa: no queda nada para ofrecer.
            return vista.Exporta || vista.Importa || precios || stock ? View(vista) : Content(string.Empty);
        }
    }
}
