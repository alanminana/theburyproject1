using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// Pestañas de Inventario dentro de la tarjeta de la pantalla (rediseño S-18 y S-28): las mismas en el catálogo y en las
    /// pantallas propias de Alertas y Movimientos, con la cantidad de alertas pendientes en «Alertas». Quien ya contó las
    /// alertas (el catálogo) las pasa; si no, se cuentan acá, solo para quien puede verlas. Una falla al contar no oculta las
    /// pestañas: queda sin contador.
    /// </summary>
    public class InventarioPestanasViewComponent : ViewComponent
    {
        private readonly IAlertaStockService _alertas;
        private readonly ILogger<InventarioPestanasViewComponent> _logger;

        public InventarioPestanasViewComponent(IAlertaStockService alertas, ILogger<InventarioPestanasViewComponent> logger)
        {
            _alertas = alertas;
            _logger = logger;
        }

        /// <param name="activa">Clave de la pestaña activa: productos, alertas, movimientos, categorias o precios.</param>
        /// <param name="alertasPendientes">Las alertas pendientes, si la pantalla ya las contó.</param>
        public async Task<IViewComponentResult> InvokeAsync(string activa, int? alertasPendientes = null)
        {
            var usuario = UserClaimsPrincipal;
            var barra = NavegacionModulos.BarraDe(usuario, "inventario", activa);
            // Como la barra del layout: con una sola pestaña no se dibuja la barra.
            if (barra.Pestanas.Count < 2) return Content(string.Empty);

            if (alertasPendientes is null && usuario.TienePermiso("stock", "viewalerts"))
            {
                try
                {
                    alertasPendientes = (await _alertas.ContarPorEstadoAsync(
                        new AlertaStockFiltroViewModel { Estado = EstadoAlerta.Pendiente })).Pendientes;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "No se pudieron contar las alertas pendientes para las pestañas de Inventario");
                }
            }

            var pestanas = barra.Pestanas
                .Select(p => p.Clave == "alertas" ? p with { Contador = alertasPendientes } : p)
                .ToList();
            return View(barra with { Pestanas = pestanas });
        }
    }
}
