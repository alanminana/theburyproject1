using TheBuryProject.Models.Entities;

namespace TheBuryProject.ViewModels;

/// <summary>Pestaña activa del encabezado común de la ficha de proveedor.</summary>
public enum PestanaProveedor
{
    Resumen,
    Ordenes,
    Cuenta
}

/// <summary>
/// Encabezado común de las pantallas de UN proveedor (resumen, órdenes de compra y cuenta corriente).
/// Los permisos se resuelven en la vista; el servidor sigue autorizando cada destino.
/// S-01: la ficha (Resumen) manda <paramref name="Encabezado"/> y <paramref name="Cifras"/>, que ya leyó; las otras dos pestañas no
/// los mandan y la parcial los lee (con el permiso de cada dato).
/// </summary>
public sealed record ProveedorContextoViewModel(
    int ProveedorId,
    string Nombre,
    PestanaProveedor Activa,
    string? Detalle = null,
    bool? Vigente = null,
    bool MostrarEditar = false,
    ProveedorEncabezadoDatos? Encabezado = null,
    ProveedorCifrasViewModel? Cifras = null);

/// <summary>
/// Los datos del renglón de contacto del encabezado (CUIT, teléfono, correo y persona de contacto) y lo que mandan «Desactivar» y
/// «Reactivar» (el estado y su versión).
/// </summary>
public sealed record ProveedorEncabezadoDatos(
    string? Cuit,
    string? Telefono,
    string? Email,
    string? Contacto,
    bool Activo,
    byte[]? RowVersion)
{
    public static ProveedorEncabezadoDatos De(Proveedor proveedor) =>
        new(proveedor.Cuit, proveedor.Telefono, proveedor.Email, proveedor.Contacto, proveedor.Activo, proveedor.RowVersion);
}
