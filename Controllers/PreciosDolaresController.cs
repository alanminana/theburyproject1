using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>Edición de los valores base en dólares (solo con la dolarización activa).</summary>
    [Authorize]
    [PermisoRequerido(Modulo = "precios", Accion = "view")]
    public class PreciosDolaresController : Controller
    {
        private readonly IReferenciaPreciosService _precios;
        private readonly Data.AppDbContext _context;

        public PreciosDolaresController(IReferenciaPreciosService precios, Data.AppDbContext context)
        {
            _precios = precios;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? busqueda = null, int pagina = 1, string? volverA = null, CancellationToken cancellationToken = default)
        {
            // Llegando desde Inventario, «Volver a Inventario» lleva a esa pantalla (S-24).
            ViewData["VolverInventario"] = Url.VolverAInventario(volverA);
            var referencia = await ReferenciaMonetaria.LeerAsync(_context, cancellationToken);
            return View("Index_tw", new PreciosDolaresViewModel
            {
                Referencia = referencia,
                Busqueda = busqueda,
                Pagina = await _precios.ListarProductosAsync(busqueda, pagina, cancellationToken),
                Servicios = await _precios.ObtenerServiciosAsync(cancellationToken)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Producto(int id, string? volverA, CancellationToken cancellationToken)
        {
            ViewData["VolverInventario"] = Url.VolverAInventario(volverA);
            var producto = await _precios.ObtenerProductoAsync(id, cancellationToken);
            if (producto == null)
                return NotFound();

            return View("Producto_tw", new ProductoDolaresViewModel
            {
                Referencia = await ReferenciaMonetaria.LeerAsync(_context, cancellationToken),
                Producto = producto,
                Listas = await _precios.ObtenerPreciosDeListaAsync(id, cancellationToken)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "precios", Accion = "apply")]
        public async Task<IActionResult> GuardarProducto(EditarProductoUsdViewModel modelo, CancellationToken cancellationToken)
        {
            var resultado = !ModelState.IsValid
                ? ResultadoOperacionDolar.Falla(PrimerError())
                : await _precios.GuardarProductoAsync(
                    modelo.Id,
                    new ValoresProductoUsd(
                        modelo.Venta!.Value, modelo.Compra!.Value, modelo.CostoEnvio!.Value,
                        modelo.Percepciones!.Value, modelo.OtrosCostos!.Value),
                    User.TienePermiso("productos", "editshippingcost"),
                    Bytes(modelo.RowVersion), modelo.Token ?? string.Empty, Usuario, cancellationToken);

            return VolverAlProducto(modelo.Id, resultado, modelo.VolverA);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "precios", Accion = "apply")]
        public async Task<IActionResult> GuardarPrecioLista(EditarImporteUsdViewModel modelo, CancellationToken cancellationToken)
        {
            var resultado = !ModelState.IsValid
                ? ResultadoOperacionDolar.Falla(PrimerError())
                : await _precios.GuardarPrecioListaAsync(
                    modelo.Id, modelo.Precio!.Value, modelo.Costo!.Value, Bytes(modelo.RowVersion),
                    modelo.Token ?? string.Empty, Usuario, cancellationToken);

            return VolverAlProducto(modelo.ProductoId, resultado, modelo.VolverA);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "configuracion", Accion = "update")]
        public async Task<IActionResult> GuardarServicio(EditarImporteUsdViewModel modelo, CancellationToken cancellationToken)
        {
            var resultado = !ModelState.IsValid
                ? ResultadoOperacionDolar.Falla(PrimerError())
                : await _precios.GuardarServicioAsync(
                    modelo.Id, modelo.Precio!.Value, modelo.Costo!.Value, Bytes(modelo.RowVersion),
                    modelo.Token ?? string.Empty, cancellationToken);

            Avisar(resultado);
            return RedirectToAction(nameof(Index));
        }

        private string Usuario => User.Identity?.Name ?? "Desconocido";

        private string PrimerError() =>
            ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => m.Length > 0)
            ?? "Revisá los importes ingresados.";

        private void Avisar(ResultadoOperacionDolar resultado) =>
            TempData[resultado.Exitoso ? "Success" : "Error"] = resultado.Mensaje;

        private IActionResult VolverAlProducto(int id, ResultadoOperacionDolar resultado, string? volverA)
        {
            Avisar(resultado);
            return RedirectToAction(nameof(Producto), new { id, volverA = Url.VolverAInventario(volverA) });
        }

        private static byte[] Bytes(string? base64)
        {
            var texto = base64 ?? string.Empty;
            var bytes = new byte[texto.Length];
            return Convert.TryFromBase64String(texto, bytes, out var largo) ? bytes[..largo] : [];
        }
    }
}
