using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Data;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Datos de la nota que acompaña a una valuación en pesos. <c>Compra</c> es null en modo pesos.
    /// <c>VolverA</c>: dirección a la que ofrece volver Precios en dólares (hoy, solo desde Inventario).</summary>
    public sealed record NotaCotizacionAplicada(decimal? Compra, string? Aclaracion, bool EnlazarEdicion = false, string? VolverA = null);

    /// <summary>En modo dolarizado indica con qué cotización están expresadas las valuaciones actuales en pesos.</summary>
    public class NotaCotizacionAplicadaViewComponent : ViewComponent
    {
        private readonly AppDbContext _context;

        public NotaCotizacionAplicadaViewComponent(AppDbContext context) => _context = context;

        public async Task<IViewComponentResult> InvokeAsync(string? aclaracion = null, bool enlazarEdicion = false, string? volverA = null)
        {
            var referencia = await ReferenciaMonetaria.LeerAsync(_context, HttpContext.RequestAborted);
            return View("Default", new NotaCotizacionAplicada(referencia.Compra, aclaracion, enlazarEdicion, volverA));
        }
    }

    /// <summary>
    /// En modo dolarizado agrega a la página la cotización aplicada, que los formularios envían al guardar precios en
    /// pesos (ver <c>Data/ProyeccionPrecios.cs</c>). En modo pesos no agrega nada.
    /// </summary>
    public class TokenMonetarioViewComponent : ViewComponent
    {
        private readonly AppDbContext _context;
        private readonly ILogger<TokenMonetarioViewComponent> _logger;

        public TokenMonetarioViewComponent(AppDbContext context, ILogger<TokenMonetarioViewComponent> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            try
            {
                var referencia = await ReferenciaMonetaria.LeerAsync(_context, HttpContext.RequestAborted);
                return View("Default", referencia.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Sin token, guardar un precio en pesos en modo dolarizado se rechaza: falla cerrado y la página carga.
                _logger.LogError(ex, "No se pudo leer la cotización aplicada");
                return View("Default", string.Empty);
            }
        }
    }
}
