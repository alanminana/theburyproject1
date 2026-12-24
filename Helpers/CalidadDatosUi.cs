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

    /// <summary>«todos los clientes», «todas las marcas».</summary>
    public static string Todos(EntidadMaestra entidad) =>
        (entidad is EntidadMaestra.Categoria or EntidadMaestra.Marca ? "todas las " : "todos los ") + Plural(entidad).ToLowerInvariant();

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
    public static string EnFrase(string texto)
    {
        var t = texto.Trim().TrimEnd('.');
        return t.Length == 0 ? t : char.ToLowerInvariant(t[0]) + t[1..];
    }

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
        "Domicilio" or "Localidad" or "Provincia" or "CodigoPostal" or "Telefono" or "TelefonoAlternativo" or "Email" => "Contacto",
        "CondicionIva" or "NumeroDocumento" or "CuilCuit" => "Personales",
        _ => null
    };

    /// <summary>Adónde se completa el dato y con qué permiso (el mismo que exige esa pantalla).</summary>
    public sealed record Edicion(string Url, string Modulo, string Accion);

    public static Edicion EnlaceEdicion(EntidadMaestra entidad, int id, string? codigo, string volverA)
    {
        var volver = Uri.EscapeDataString(volverA);
        var buscar = Uri.EscapeDataString(codigo ?? string.Empty);
        return entidad switch
        {
            EntidadMaestra.Cliente => new($"/Cliente/Edit/{id}?returnUrl={volver}", "clientes", "edit"),
            EntidadMaestra.Proveedor => new($"/Proveedor/Details/{id}", "proveedores", "update"),
            EntidadMaestra.Producto => new($"/Catalogo?searchTerm={buscar}&editarProducto={id}", "productos", "update"),
            EntidadMaestra.Categoria => new("/Catalogo?tab=categorias", "categorias", "update"),
            EntidadMaestra.Marca => new("/Catalogo?tab=marcas", "marcas", "update"),
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null)
        };
    }
}
