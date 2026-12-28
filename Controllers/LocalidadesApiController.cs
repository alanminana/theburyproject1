using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Services.Geografia;

namespace TheBuryProject.Controllers;

/// <summary>
/// Sugerencias de localidad para el buscador de las pantallas con domicilio (cliente, proveedor, envío de venta y del
/// cotizador). Pide solo sesión: lo usan cinco módulos y es una consulta de datos públicos. El navegador nunca habla
/// con la API del Estado; la lista se consulta en la base.
/// </summary>
[Authorize]
[ApiController]
[Route("api/localidades")]
public class LocalidadesApiController : ControllerBase
{
    public const string EncabezadoListaOficial = "X-Lista-Oficial";

    private readonly ICatalogoGeograficoService _catalogo;

    public LocalidadesApiController(ICatalogoGeograficoService catalogo)
    {
        _catalogo = catalogo;
    }

    [HttpGet("buscar")]
    public async Task<ActionResult<IReadOnlyList<LocalidadSugerida>>> Buscar(
        [FromQuery] string? q, [FromQuery] string? provincia, [FromQuery] int take = 10, CancellationToken cancellationToken = default)
    {
        if (q?.Length > 100 || provincia?.Length > 100)
            return Ok(Array.Empty<LocalidadSugerida>());

        var catalogo = await _catalogo.ObtenerCatalogoAsync(cancellationToken);
        // Sin la lista descargada no hay sugerencias, y el buscador no dice «no está en la lista»: el campo queda libre.
        if (!catalogo.TieneLocalidades)
            Response.Headers[EncabezadoListaOficial] = "sin-descargar";
        Response.Headers.CacheControl = "private, max-age=300";
        return Ok(catalogo.Buscar(q, provincia, Math.Clamp(take, 1, CatalogoGeografico.MaximoResultados)));
    }
}
