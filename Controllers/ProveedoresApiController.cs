using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Controllers;

/// <summary>
/// S-04: sugerencias del buscador de proveedor (Shared/_BuscadorProveedor, proveedor-buscador.js), que reemplaza al desplegable con
/// todos en la orden de compra, el comprobante, el pago y el adelanto. No vive en ProveedorController porque ese controlador pide
/// <c>proveedores.view</c>, y quien arma una orden o paga una factura puede no tenerlo: alcanza con el permiso de ver cualquiera de
/// las pantallas que lo usan (proveedores, órdenes de compra o cuentas por pagar). Solo lectura: nombre, CUIT, contacto y estado.
/// </summary>
[Authorize]
[ApiController]
[Route("api/proveedores")]
public class ProveedoresApiController : ControllerBase
{
    /// <summary>Los permisos que alcanzan (cualquiera): el de ver cada pantalla que tiene el buscador.</summary>
    public static readonly (string Modulo, string Accion)[] PermisosQueAlcanzan =
    [
        ("proveedores", "view"),
        ("ordenescompra", "view"),
        ("cuentasporpagar", "view"),
    ];

    private readonly IProveedorService _proveedores;

    public ProveedoresApiController(IProveedorService proveedores)
    {
        _proveedores = proveedores;
    }

    public sealed record ProveedorSugeridoJson(int Id, string Nombre, string Cuit, string? Contacto, bool Activo, bool TieneProducto);

    [HttpGet("buscar")]
    public async Task<ActionResult<IReadOnlyList<ProveedorSugeridoJson>>> Buscar(
        [FromQuery] string? q, [FromQuery] bool soloActivos = false, [FromQuery] int? productoId = null, [FromQuery] int take = 10,
        CancellationToken cancellationToken = default)
    {
        if (!PermisosQueAlcanzan.Any(p => User.TienePermiso(p.Modulo, p.Accion)))
            return StatusCode(StatusCodes.Status403Forbidden);

        var encontrados = await _proveedores.BuscarParaElegirAsync(q, soloActivos, productoId, take, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(encontrados
            .Select(p => new ProveedorSugeridoJson(p.Id, p.Nombre, ValoresProvisionales.CuitParaMostrar(p.Cuit), p.Contacto, p.Activo,
                p.TieneProducto))
            .ToList());
    }
}
