using System.Security.Claims;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Quién entra a las planillas de cada maestro y adónde se vuelve: lo usan <c>PlanillasController</c> y el botón «Planillas»
    /// de los listados (<c>Shared/_PlanillasBoton</c>), así el botón aparece exactamente cuando la pantalla deja entrar.
    /// </summary>
    public static class PlanillasUi
    {
        /// <summary>Los maestros que se pueden bajar. Cambiar datos: los de <see cref="PerfilPlanilla.Datos"/>.</summary>
        public static readonly EntidadMaestra[] SeBajan =
            [EntidadMaestra.Cliente, EntidadMaestra.Proveedor, EntidadMaestra.Producto, EntidadMaestra.Categoria, EntidadMaestra.Marca];

        /// <summary>
        /// «Exportar» de cada maestro. Categorías y marcas no tienen uno propio: su árbol se baja con el de Productos (es parte del
        /// catálogo y no lleva datos personales).
        /// </summary>
        public static (string Modulo, string Accion) PermisoExportar(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => ("clientes", "export"),
            EntidadMaestra.Proveedor => ("proveedores", "export"),
            _ => ("productos", "export"),
        };

        /// <summary>Bajar la lista: ver el maestro y su «Exportar».</summary>
        public static bool PuedeBajar(ClaimsPrincipal usuario, EntidadMaestra entidad)
        {
            if (!SeBajan.Contains(entidad))
                return false;
            var (modulo, accion) = PermisoExportar(entidad);
            return CalidadDatosUi.PuedeVer(usuario, entidad) && usuario.TienePermiso(modulo, accion);
        }

        /// <summary>
        /// Las planillas «Cambiar datos» de antes (clientes, proveedores y productos): ver, aplicar y deshacer las que ya se subieron.
        /// Exige lo mismo que modificar con «Subir planilla» (<see cref="PuedeModificar"/>).
        /// </summary>
        public static bool PuedeCambiar(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PerfilPlanilla.Datos.Entidades.Contains(entidad) && PuedeModificar(usuario, entidad);

        /// <summary>
        /// Q-43, modificar registros con «Subir planilla» (y bajar lo filtrado para eso): bajar el maestro (la planilla trae sus datos:
        /// es también una exportación), «Planillas» del maestro (<c>importar</c>; categorías y marcas, el de Productos) y su permiso de
        /// edición (el de su pantalla). Para clientes, proveedores y productos es lo mismo que exigía «Cambiar datos».
        /// </summary>
        public static bool PuedeModificar(ClaimsPrincipal usuario, EntidadMaestra entidad)
        {
            if (!PerfilPlanilla.Unica.Entidades.Contains(entidad))
                return false;
            var (moduloEdicion, accionEdicion) = CalidadDatosUi.PermisoEdicion(entidad);
            return PuedeBajar(usuario, entidad)
                && usuario.TienePermiso(ModuloPlanillas(entidad), "importar")
                && usuario.TienePermiso(moduloEdicion, accionEdicion);
        }

        /// <summary>
        /// Q-43 (§1.11), «Subir planilla»: ver el maestro, «Planillas» (<c>importar</c>) y crear (<see cref="PuedeDarDeAlta"/>) o
        /// modificar (<see cref="PuedeModificar"/>). La tarjeta aparece exactamente cuando el servidor acepta alguna fila: sin «Crear»,
        /// una fila nueva es un error de esa fila; sin la edición, también lo es una fila que cambia un registro.
        /// </summary>
        public static bool PuedeSubir(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PuedeDarDeAlta(usuario, entidad) || PuedeModificar(usuario, entidad);

        /// <summary>Lo que puede hacer con las filas de «Subir planilla» quien la sube: crear (su «Crear») y modificar (su edición).</summary>
        public static PermisosPlanillaUnica PermisosUnica(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            new(Crear: PuedeDarDeAlta(usuario, entidad), Editar: PuedeModificar(usuario, entidad));

        /// <summary>
        /// Deshacer «Subir planilla» (§1.10): da de baja lo que creó (el «Eliminar» del maestro, como deshacer altas) y vuelve a sus
        /// datos de antes lo que cambió (su edición, <see cref="PuedeModificar"/>).
        /// </summary>
        public static PermisosDeshacerUnica PermisosDeshacerUnica(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            new(Eliminar: usuario.TienePermiso(ModuloDe(entidad), "delete"), Editar: PuedeModificar(usuario, entidad));

        /// <summary>
        /// Si se ofrece «Deshacer» de una planilla única aplicada: puede subirla y tiene el permiso de lo que la planilla hizo (si creó,
        /// dar de baja; si cambió, editar). El servicio lo vuelve a controlar.
        /// </summary>
        public static bool PuedeDeshacerUnica(ClaimsPrincipal usuario, EntidadMaestra entidad, int creados, int modificados)
        {
            var permisos = PermisosDeshacerUnica(usuario, entidad);
            return PuedeSubir(usuario, entidad) && (creados == 0 || permisos.Eliminar) && (modificados == 0 || permisos.Editar);
        }

        /// <summary>Entrar a «Planillas de …»: bajar la lista o subir una planilla (modificar exige poder bajar).</summary>
        public static bool PuedeEntrar(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PuedeBajar(usuario, entidad) || PuedeSubir(usuario, entidad);

        /// <summary>El módulo de permisos del maestro (el de su pantalla: ver, crear, editar, dar de baja).</summary>
        public static string ModuloDe(EntidadMaestra entidad) => CalidadDatosUi.PermisoVer(entidad).Modulo;

        /// <summary>
        /// «Planillas: subir planillas (crear o cambiar datos)» (<c>importar</c>) de cada maestro. Categorías y marcas no tienen uno
        /// propio: van con el de Productos, como su exportación (son parte del catálogo).
        /// </summary>
        public static string ModuloPlanillas(EntidadMaestra entidad) =>
            entidad is EntidadMaestra.Categoria or EntidadMaestra.Marca ? "productos" : ModuloDe(entidad);

        /// <summary>
        /// PLA-003, dar de alta con una planilla: ver el maestro, «Planillas» (<c>importar</c>) de su módulo y su «Crear» (el de su
        /// pantalla de alta). La plantilla se baja vacía: no exige «Exportar».
        /// </summary>
        public static bool PuedeDarDeAlta(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            AltasPlanilla.Entidades.Contains(entidad)
            && CalidadDatosUi.PuedeVer(usuario, entidad)
            && usuario.TienePermiso(ModuloPlanillas(entidad), "importar")
            && usuario.TienePermiso(ModuloDe(entidad), "create");

        /// <summary>PLA-004: deshacer una planilla de altas es dar de baja lo creado, así que exige además el «Eliminar» del maestro.</summary>
        public static bool PuedeDeshacerAltas(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PuedeDarDeAlta(usuario, entidad) && usuario.TienePermiso(ModuloDe(entidad), "delete");

        /// <summary>N-37 (R-22): ver o bajar el costo y el margen exige «Ver» de Precios, no la edición de productos.</summary>
        public static bool PuedeVerCosto(ClaimsPrincipal usuario) => usuario.TienePermiso("precios", "view");

        /// <summary>
        /// PLA-001, cambiar costos y precios de productos con una planilla: la planilla trae el costo (ver Precios) y es una
        /// exportación del catálogo (bajar productos); cambiarla exige «Planillas: cambiar precios por planilla» (<c>importar</c>)
        /// y «Aplicar cambio» de Precios.
        /// </summary>
        public static bool PuedeCambiarPrecios(ClaimsPrincipal usuario) =>
            PuedeBajar(usuario, EntidadMaestra.Producto) && PuedeVerCosto(usuario)
            && usuario.TienePermiso("precios", "importar") && usuario.TienePermiso("precios", "apply");

        /// <summary>
        /// Deshacer una planilla de precios aplicada es revertir un cambio de precios: además de poder cambiarlos por planilla,
        /// exige «Revertir cambio» de Precios, como revertir desde el Catálogo.
        /// </summary>
        public static bool PuedeDeshacerPrecios(ClaimsPrincipal usuario) =>
            PuedeCambiarPrecios(usuario) && usuario.TienePermiso("precios", "revert");

        /// <summary>
        /// PLA-002, la planilla de una lista de precios: arma un lote de precios (una simulación), así que exige «Planillas»
        /// (<c>importar</c>) y «Simular cambio» de Precios. Aprobar, aplicar y revertir el lote siguen con sus propios permisos.
        /// </summary>
        public static bool PuedeCambiarLista(ClaimsPrincipal usuario) =>
            PuedeBajar(usuario, EntidadMaestra.Producto) && PuedeVerCosto(usuario)
            && usuario.TienePermiso("precios", "importar") && usuario.TienePermiso("precios", "simulate");

        /// <summary>
        /// La planilla de stock contado: es el ajuste de stock de muchos productos, así que exige lo mismo que el ajuste de su pantalla
        /// (Movimientos de stock: «Ver» y «Crear»). Trae código, nombre y stock, lo mismo que esa pantalla muestra. Deshacerla es otro
        /// ajuste: el mismo permiso.
        /// </summary>
        public static bool PuedeCargarStock(ClaimsPrincipal usuario) =>
            usuario.TienePermiso("movimientos", "view") && usuario.TienePermiso("movimientos", "create");

        /// <summary>El controlador del listado del maestro: el menú marca ese módulo en las pantallas de Planillas.</summary>
        public static string ControladorDelListado(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => "Cliente",
            EntidadMaestra.Proveedor => "Proveedor",
            _ => "Catalogo",
        };

        /// <summary>
        /// El listado del maestro filtra (clientes, proveedores y productos). Los de categorías y marcas no filtran: sus planillas traen
        /// todas, y la pantalla dice «todas» en lugar de «lo filtrado».
        /// </summary>
        public static bool ListadoFiltra(EntidadMaestra entidad) => entidad is not (EntidadMaestra.Categoria or EntidadMaestra.Marca);

        /// <summary>Los parámetros del filtro de los listados que la planilla entiende (los nombres de <see cref="FiltroPlanilla"/>).</summary>
        public static readonly IReadOnlySet<string> ParametrosDelFiltro = typeof(FiltroPlanilla).GetProperties()
            .Where(p => p.CanWrite)
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
