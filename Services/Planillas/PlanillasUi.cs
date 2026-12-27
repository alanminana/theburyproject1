using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Quién usa las planillas de cada maestro y adónde se vuelve: lo usan <c>PlanillasController</c> y «Importar / Exportar» de los
    /// listados (el ViewComponent <c>PlanillasMenu</c>), así cada opción aparece exactamente cuando el servidor la acepta.
    /// </summary>
    public static class PlanillasUi
    {
        /// <summary>Clave de TempData de la ventana que el listado abre al cargar: <see cref="VentanaImportar"/>, <see cref="VentanaPrecios"/> o <see cref="VentanaStock"/>.</summary>
        public const string ClaveVentana = "PlanillaVentana";

        /// <summary>Clave de TempData del error del campo de archivo de la ventana que se abre (se muestra junto al campo).</summary>
        public const string ErrorArchivo = "PlanillaErrorArchivo";

        /// <summary>Las ventanas de «Importar / Exportar»: importar la planilla del maestro, precios y stock contado.</summary>
        public const string VentanaImportar = "importar";
        public const string VentanaPrecios = "precios";
        public const string VentanaStock = "stock";

        /// <summary>
        /// El valor de <see cref="ClaveVentana"/>: la ventana y su maestro, porque el Catálogo dibuja productos, categorías y marcas en
        /// la misma página y cada uno tiene su «Importar planilla».
        /// </summary>
        public static string Ventana(string ventana, EntidadMaestra entidad) => $"{ventana}:{entidad}";

        /// <summary>De <see cref="ClaveVentana"/>, la ventana que abre el listado de este maestro; null si es de otro (o no hay).</summary>
        public static string? VentanaDe(string? clave, EntidadMaestra entidad)
        {
            var sufijo = $":{entidad}";
            return clave != null && clave.EndsWith(sufijo, StringComparison.Ordinal) ? clave[..^sufijo.Length] : null;
        }

        /// <summary>El nombre del listado del maestro: «Volver a Clientes».</summary>
        public static string NombreDelListado(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => "Clientes",
            EntidadMaestra.Proveedor => "Proveedores",
            EntidadMaestra.Categoria => "Categorías",
            EntidadMaestra.Marca => "Marcas",
            _ => "Productos",
        };

        /// <summary>
        /// Dónde se importa una planilla del maestro, para los mensajes: «Clientes › Importar / Exportar › Importar planilla»;
        /// los del Catálogo, desde Inventario.
        /// </summary>
        public static string DondeSeImporta(EntidadMaestra entidad, string opcion = "Importar planilla") =>
            (entidad is EntidadMaestra.Producto or EntidadMaestra.Categoria or EntidadMaestra.Marca ? "Inventario › " : "")
            + $"{NombreDelListado(entidad)} › Importar / Exportar › {opcion}";

        /// <summary>El listado del maestro, con su filtro (<paramref name="filtro"/>: parámetros de dirección) y su solapa del Catálogo.</summary>
        public static string RutaDelListado(IUrlHelper url, EntidadMaestra entidad, IReadOnlyDictionary<string, string?>? filtro = null)
        {
            var ruta = filtro == null ? new Dictionary<string, string?>() : new Dictionary<string, string?>(filtro);
            var solapa = entidad switch
            {
                EntidadMaestra.Categoria => "categorias",
                EntidadMaestra.Marca => "marcas",
                _ => null,
            };
            if (solapa != null)
                ruta["tab"] = solapa;
            return QueryHelpers.AddQueryString(url.Action("Index", ControladorDelListado(entidad))!, ruta);
        }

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

        /// <summary>Las planillas del maestro: exportar la lista o importar una planilla (modificar exige poder bajar).</summary>
        public static bool PuedeEntrar(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PuedeBajar(usuario, entidad) || PuedeSubir(usuario, entidad);

        /// <summary>
        /// «Importar / Exportar» aparece en el listado: las planillas del maestro y, en productos, también las de precios o de stock
        /// contado (quien carga el stock no siempre exporta productos).
        /// </summary>
        public static bool VeElMenu(ClaimsPrincipal usuario, EntidadMaestra entidad) =>
            PuedeEntrar(usuario, entidad)
            || (entidad == EntidadMaestra.Producto && (PuedeCambiarPrecios(usuario) || PuedeCargarStock(usuario)));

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

        /// <summary>El controlador del listado del maestro: el menú marca ese módulo en las vistas previas de las planillas.</summary>
        public static string ControladorDelListado(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => "Cliente",
            EntidadMaestra.Proveedor => "Proveedor",
            _ => "Catalogo",
        };

        /// <summary>
        /// El listado del maestro filtra (clientes, proveedores y productos). Los de categorías y marcas no filtran: sus planillas traen
        /// todas, y la ventana dice «todas» en lugar de «lo que ves en la lista».
        /// </summary>
        public static bool ListadoFiltra(EntidadMaestra entidad) => entidad is not (EntidadMaestra.Categoria or EntidadMaestra.Marca);

        /// <summary>Los parámetros del filtro de los listados que la planilla entiende (los nombres de <see cref="FiltroPlanilla"/>).</summary>
        public static readonly IReadOnlySet<string> ParametrosDelFiltro = typeof(FiltroPlanilla).GetProperties()
            .Where(p => p.CanWrite)
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
