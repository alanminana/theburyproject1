using System.Security.Claims;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

/// <summary>
/// Textos y enlaces de Calidad de datos en pantalla. No decide reglas: dice en palabras lo que ya guardó la revalidación y adónde
/// se va a completar cada dato (la pantalla de edición de su maestro, con el permiso que esa pantalla exige).
/// </summary>
public static class CalidadDatosUi
{
    /// <summary>Orden de las pestañas.</summary>
    public static readonly EntidadMaestra[] Entidades =
    [
        EntidadMaestra.Cliente, EntidadMaestra.Producto, EntidadMaestra.Proveedor, EntidadMaestra.Categoria, EntidadMaestra.Marca
    ];

    public static string Plural(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Cliente => "Clientes",
        EntidadMaestra.Producto => "Productos",
        EntidadMaestra.Proveedor => "Proveedores",
        EntidadMaestra.Categoria => "Categorías",
        EntidadMaestra.Marca => "Marcas",
        _ => entidad.ToString()
    };

    public static string Singular(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Cliente => "Cliente",
        EntidadMaestra.Producto => "Producto",
        EntidadMaestra.Proveedor => "Proveedor",
        EntidadMaestra.Categoria => "Categoría",
        EntidadMaestra.Marca => "Marca",
        _ => entidad.ToString()
    };

    /// <summary>«todos los clientes», «todas las marcas».</summary>
    public static string Todos(EntidadMaestra entidad) => Concordar(entidad, "todos los ", "todas las ") + Plural(entidad).ToLowerInvariant();

    /// <summary>La forma que concuerda con el maestro: categorías y marcas son femeninas («2 creadas»), el resto masculino.</summary>
    public static string Concordar(EntidadMaestra? entidad, string masculino, string femenino) =>
        entidad is EntidadMaestra.Categoria or EntidadMaestra.Marca ? femenino : masculino;

    public static string Cantidad(EntidadMaestra entidad, int cantidad) => (entidad, cantidad == 1) switch
    {
        (EntidadMaestra.Cliente, true) => "1 cliente",
        (EntidadMaestra.Producto, true) => "1 producto",
        (EntidadMaestra.Proveedor, true) => "1 proveedor",
        (EntidadMaestra.Categoria, true) => "1 categoría",
        (EntidadMaestra.Marca, true) => "1 marca",
        _ => $"{cantidad:N0} {Plural(entidad).ToLowerInvariant()}"
    };

    /// <summary>El texto para seguir una frase: sin el punto final y con la primera letra en minúscula (respeta «SIN DOMICILIO»).</summary>
    /// <summary>Para usar dentro de una frase: sin punto final y con minúscula inicial, salvo en una sigla (CUIT, IVA, EAN).</summary>
    public static string EnFrase(string texto)
    {
        var t = texto.Trim().TrimEnd('.');
        return t.Length == 0 || (t.Length > 1 && char.IsUpper(t[1])) ? t : char.ToLowerInvariant(t[0]) + t[1..];
    }

    /// <summary>Varias descripciones en una sola frase: «Falta el domicilio; teléfono con código de área provisional 000».</summary>
    public static string ListaEnFrase(IEnumerable<string> descripciones) =>
        string.Join("; ", descripciones.Select((d, i) => i == 0 ? d.Trim().TrimEnd('.') : EnFrase(d)));

    public static string Gravedad(GravedadInconsistencia gravedad) => gravedad switch
    {
        GravedadInconsistencia.Bloqueante => "Bloquea",
        GravedadInconsistencia.PendienteCompletar => "Por completar",
        GravedadInconsistencia.Advertencia => "Para revisar",
        GravedadInconsistencia.Informativa => "Aviso",
        _ => gravedad.ToString()
    };

    public static string ClaseGravedad(GravedadInconsistencia gravedad) => gravedad switch
    {
        GravedadInconsistencia.Bloqueante => "badge-erp badge-erp-danger",
        GravedadInconsistencia.PendienteCompletar => "badge-erp badge-erp-warning",
        GravedadInconsistencia.Advertencia => "badge-erp badge-erp-info",
        _ => "badge-erp badge-erp-neutral"
    };

    /// <summary>Solapa del formulario del cliente (Views/Cliente/_ClienteFormCampos) donde está el campo; null si no aplica.</summary>
    public static string? SolapaCliente(string campo) => campo switch
    {
        "Domicilio" or "Localidad" or "Provincia" or "CodigoPostal" or "CodigoArea" or "Telefono" or "CodigoAreaAlternativo"
            or "TelefonoAlternativo" or "Email" => "Contacto",
        "CondicionIva" or "NumeroDocumento" or "CuilCuit" => "Personales",
        _ => null
    };

    /// <summary>Una sección del panel de edición del proveedor y el texto del botón que la abre.</summary>
    public sealed record SeccionEdicion(string Clave, string Texto);

    /// <summary>
    /// P-09 (Proveedores, S-01): la sección del panel de edición del proveedor donde se carga el campo (data-proveedor-modal-seccion), con
    /// el texto de su botón en el aviso de la ficha; null si el campo no es de dirección ni de contacto (el CUIT y la razón social).
    /// </summary>
    public static SeccionEdicion? SeccionProveedor(string campo) => campo switch
    {
        "Direccion" or "Ciudad" or "Provincia" or "CodigoPostal" => new("direccion", "Cargar la dirección"),
        "Telefono" or "Email" or "Contacto" => new("contacto", "Cargar el contacto"),
        _ => null
    };

    /// <summary>Adónde se completa el dato y con qué permiso (el mismo que exige esa pantalla).</summary>
    public sealed record Edicion(string Url, string Modulo, string Accion);

    /// <summary>Estado de una planilla de corrección, en palabras, con la clase de su insignia.</summary>
    public static (string Texto, string Clase) EstadoCorreccion(EstadoImportacionLote estado) => estado switch
    {
        EstadoImportacionLote.Simulado => ("Sin aplicar", "badge-erp badge-erp-warning"),
        EstadoImportacionLote.EnCurso => ("Aplicándose", "badge-erp badge-erp-info"),
        EstadoImportacionLote.Aplicado => ("Aplicada", "badge-erp badge-erp-success"),
        EstadoImportacionLote.Descartado => ("Descartada", "badge-erp badge-erp-neutral"),
        EstadoImportacionLote.Deshecho => ("Deshecha", "badge-erp badge-erp-neutral"),
        _ => ("Interrumpida", "badge-erp badge-erp-danger"),
    };

    /// <summary>
    /// Permiso con el que se ve el maestro (el de su listado). La lista y las descargas muestran nombres, documentos y CUIT:
    /// cada pestaña exige además ver ese maestro.
    /// </summary>
    public static (string Modulo, string Accion) PermisoVer(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Cliente => ("clientes", "view"),
        EntidadMaestra.Proveedor => ("proveedores", "view"),
        EntidadMaestra.Producto => ("productos", "view"),
        EntidadMaestra.Categoria => ("categorias", "view"),
        EntidadMaestra.Marca => ("marcas", "view"),
        _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null)
    };

    public static bool PuedeVer(ClaimsPrincipal usuario, EntidadMaestra entidad)
    {
        var (modulo, accion) = PermisoVer(entidad);
        return usuario.TienePermiso(modulo, accion);
    }

    /// <summary>Los maestros que el usuario puede ver, en el orden de las pestañas.</summary>
    public static IReadOnlyList<EntidadMaestra> Visibles(ClaimsPrincipal usuario) =>
        Entidades.Where(e => PuedeVer(usuario, e)).ToList();

    /// <summary>Permiso con el que se edita el maestro (el mismo que exige su pantalla de edición).</summary>
    public static (string Modulo, string Accion) PermisoEdicion(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Cliente => ("clientes", "edit"),
        EntidadMaestra.Proveedor => ("proveedores", "update"),
        EntidadMaestra.Producto => ("productos", "update"),
        EntidadMaestra.Categoria => ("categorias", "update"),
        EntidadMaestra.Marca => ("marcas", "update"),
        _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null)
    };

    public static Edicion EnlaceEdicion(EntidadMaestra entidad, int id, string? codigo, string volverA)
    {
        var volver = Uri.EscapeDataString(volverA);
        var buscar = Uri.EscapeDataString(codigo ?? string.Empty);
        var (modulo, accion) = PermisoEdicion(entidad);
        var url = entidad switch
        {
            EntidadMaestra.Cliente => $"/Cliente/Edit/{id}?returnUrl={volver}",
            EntidadMaestra.Proveedor => $"/Proveedor/Details/{id}",
            EntidadMaestra.Producto => $"/Catalogo?searchTerm={buscar}&editarProducto={id}",
            EntidadMaestra.Categoria => "/Catalogo?tab=categorias",
            _ => "/Catalogo?tab=marcas",
        };
        return new Edicion(url, modulo, accion);
    }
}
