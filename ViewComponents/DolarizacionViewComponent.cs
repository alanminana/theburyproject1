using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Data;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.ViewComponents
{
    /// <summary>Estado de la dolarización en Configuración → Moneda y cotizaciones.</summary>
    public class DolarizacionViewComponent : ViewComponent
    {
        private const int CantidadConversiones = 10;

        private readonly IConversionMonetariaService _conversiones;
        private readonly ICompuertaDolarizacion _compuerta;
        private readonly AppDbContext _context;

        public DolarizacionViewComponent(
            IConversionMonetariaService conversiones, ICompuertaDolarizacion compuerta, AppDbContext context)
        {
            _conversiones = conversiones;
            _compuerta = compuerta;
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(EstadoDolar estado) =>
            View(new DolarizacionViewModel(
                estado.Configuracion,
                estado.Efectiva,
                await _conversiones.ObtenerHistorialAsync(CantidadConversiones, HttpContext.RequestAborted),
                _compuerta.MotivoDeBloqueo(_context)));
    }

    /// <summary>Datos de la nota que acompaña a una valuación en pesos. <c>Compra</c> es null en modo pesos.</summary>
    public sealed record NotaCotizacionAplicada(decimal? Compra, string? Aclaracion);

    /// <summary>En modo dolarizado indica con qué cotización están expresadas las valuaciones actuales en pesos.</summary>
    public class NotaCotizacionAplicadaViewComponent : ViewComponent
    {
        private readonly AppDbContext _context;

        public NotaCotizacionAplicadaViewComponent(AppDbContext context) => _context = context;

        public async Task<IViewComponentResult> InvokeAsync(string? aclaracion = null)
        {
            var referencia = await ReferenciaMonetaria.LeerAsync(_context, HttpContext.RequestAborted);
            return View("Default", new NotaCotizacionAplicada(referencia.Compra, aclaracion));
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
