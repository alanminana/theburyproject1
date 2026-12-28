using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Controllers;

[Authorize]
[PermisoRequerido(Modulo = ModuloCotizaciones, Accion = AccionVer)]
public sealed class CotizacionController : Controller
{
    private const string ModuloCotizaciones = "cotizaciones";
    private const string AccionVer = "view";

    private readonly ICotizacionService _cotizacionService;
    private readonly ICotizacionPdfService _pdfService;
    private readonly IProductoService _productoService;
    private readonly IClienteService _clienteService;
    private readonly ILogger<CotizacionController> _logger;

    public CotizacionController(
        ICotizacionService cotizacionService,
        ICotizacionPdfService pdfService,
        IProductoService productoService,
        IClienteService clienteService,
        ILogger<CotizacionController> logger)
    {
        _cotizacionService = cotizacionService;
        _pdfService = pdfService;
        _productoService = productoService;
        _clienteService = clienteService;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View("Index_tw");
    }

    [HttpGet]
    public async Task<IActionResult> Listado(
        string? busqueda = null,
        EstadoCotizacion? estado = null,
        DateTime? fechaDesde = null,
        DateTime? fechaHasta = null,
        int page = 1,
        VistaCotizaciones vista = VistaCotizaciones.Todas,
        string? orden = null,
        string? sentido = null,
        bool parcial = false,
        CancellationToken cancellationToken = default)
    {
        var filtros = new CotizacionFiltros
        {
            Vista = Enum.IsDefined(vista) ? vista : VistaCotizaciones.Todas,
            Busqueda = busqueda,
            Estado = estado,
            FechaDesde = fechaDesde,
            FechaHasta = fechaHasta,
            Orden = orden,
            Descendente = string.Equals(sentido, "desc", StringComparison.OrdinalIgnoreCase),
            ConConteos = true,
            Page = page < 1 ? 1 : page,
            PageSize = 25
        };

        ViewBag.Filtros = filtros;
        var listado = await _cotizacionService.ListarAsync(filtros, cancellationToken);
        return parcial ? PartialView("_CotizacionesResultados", listado) : View("Listado_tw", listado);
    }

    [HttpGet]
    public async Task<IActionResult> Detalles(int id, CancellationToken cancellationToken = default)
    {
        var cotizacion = await _cotizacionService.ObtenerAsync(id, cancellationToken);
        if (cotizacion is null)
            return NotFound();

        return View("Detalles_tw", cotizacion);
    }

    [HttpGet]
    public async Task<IActionResult> Imprimir(int id, CancellationToken cancellationToken = default)
    {
        var cotizacion = await _cotizacionService.ObtenerAsync(id, cancellationToken);
        if (cotizacion is null)
            return NotFound();

        return View("Imprimir_tw", cotizacion);
    }

    [HttpGet]
    public async Task<IActionResult> DescargarPdf(int id, CancellationToken cancellationToken = default)
    {
        var cotizacion = await _cotizacionService.ObtenerAsync(id, cancellationToken);
        if (cotizacion is null)
            return NotFound();

        var bytes = _pdfService.Generar(cotizacion, incluirDescuentos: User.PuedeAplicarDescuentos());
        var fileName = $"Cotizacion-{cotizacion.Numero}.pdf";
        return File(bytes, "application/pdf", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> BuscarProductos(string term, int take = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(term))
                return Ok(Array.Empty<object>());

            var limite = Math.Clamp(take, 1, 30);
            var productos = await _productoService.BuscarParaVentaAsync(
                term.Trim(),
                limite,
                soloConStock: false);

            cancellationToken.ThrowIfCancellationRequested();

            return Ok(productos.Select(p => new
            {
                id = p.Id,
                codigo = p.Codigo,
                nombre = p.Nombre,
                descripcion = p.Descripcion,
                categoria = p.Categoria,
                subcategoria = p.Subcategoria,
                marca = p.Marca,
                submarca = p.Submarca,
                caracteristicasResumen = p.CaracteristicasResumen,
                stockActual = p.StockActual,
                stockMinimo = p.StockMinimo,
                unidadesEnStock = p.UnidadesEnStock,
                precioVenta = p.PrecioVenta,
                requiereNumeroSerie = p.RequiereNumeroSerie,
                codigoExacto = p.CodigoExacto
            }));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al buscar productos para cotizacion con termino {Term}", term);
            return StatusCode(500, new { error = "No se pudieron buscar productos para cotizacion." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> ProductoResumen(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            if (id <= 0)
                return BadRequest(new { error = "El identificador de producto debe ser valido." });

            var producto = await _productoService.ObtenerPrecioVigenteParaVentaAsync(id);
            cancellationToken.ThrowIfCancellationRequested();

            if (producto is null)
                return NotFound(new { error = "Producto no encontrado o inactivo." });

            return Ok(new
            {
                id = producto.ProductoId,
                codigo = producto.Codigo,
                nombre = producto.Nombre,
                precioVenta = producto.PrecioVenta,
                stockActual = producto.StockActual
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener producto {ProductoId} para cotizacion", id);
            return StatusCode(500, new { error = "No se pudo obtener el producto para cotizacion." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> BuscarClientes(string term, int take = 15, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(term))
                return Ok(Array.Empty<object>());

            var limite = Math.Clamp(take, 1, 30);
            var clientes = await _clienteService.SearchAsync(
                searchTerm: term.Trim(),
                soloActivos: true,
                orderBy: "nombre");

            cancellationToken.ThrowIfCancellationRequested();

            return Ok(clientes.Take(limite).Select(c => new
            {
                id = c.Id,
                nombre = c.Nombre,
                apellido = c.Apellido,
                tipoDocumento = TiposDocumentoIdentidad.Abreviatura(c.TipoDocumento),
                numeroDocumento = c.NumeroDocumento,
                // «DNI 30.123.456», «Pasaporte AAA123456»: como se muestra (los puntos, solo en DNI, LE y LC).
                documentoTexto = $"{TiposDocumentoIdentidad.Abreviatura(c.TipoDocumento)} {TiposDocumentoIdentidad.NumeroParaMostrar(c.TipoDocumento, c.NumeroDocumento)}",
                display = c.ToDisplayName(),
                // COTIZACION-MIVENTA-01: mismos campos que ya usa venta-envio.js para
                // precargar el modal de envío de Venta/Create — no se inventa ningún dato.
                telefono = TelefonoCliente.Completo(c.CodigoArea, c.Telefono),
                domicilio = c.Domicilio,
                localidad = c.Localidad,
                provincia = c.Provincia,
                codigoPostal = c.CodigoPostal
            }));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al buscar clientes para cotizacion con termino {Term}", term);
            return StatusCode(500, new { error = "No se pudieron buscar clientes para cotizacion." });
        }
    }
}
