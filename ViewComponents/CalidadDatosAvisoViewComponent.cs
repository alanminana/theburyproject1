using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.ViewComponents
{
    /// <summary>
    /// Aviso de Calidad de datos. Sin <c>id</c>, en un listado: cuántos registros del maestro tienen datos por completar, con
    /// el enlace a Calidad de datos (solo con calidaddatos.view). Con <c>id</c>, en la edición de un registro: qué le falta y qué
    /// impide mientras tanto (a quien lo está editando; el enlace, solo con calidaddatos.view). Sin nada abierto no dibuja nada.
    /// </summary>
    public class CalidadDatosAvisoViewComponent : ViewComponent
    {
        private readonly CalidadDatosService _calidad;

        public CalidadDatosAvisoViewComponent(CalidadDatosService calidad) => _calidad = calidad;

        /// <param name="clase">En un listado, el aspecto del botón de su barra de acciones; en un registro, el margen del aviso. No se dibujan si no hay aviso.</param>
        /// <param name="volverA">En un listado, la dirección a la que ofrece volver Calidad de datos (hoy, solo Inventario).</param>
        public async Task<IViewComponentResult> InvokeAsync(EntidadMaestra entidad, int? id = null, string? clase = null, string? volverA = null)
        {
            ViewData["CalidadClase"] = clase;
            ViewData["CalidadVolverA"] = volverA;
            if (id is { } registro)
            {
                var abiertas = await _calidad.AbiertasDeAsync(entidad, registro);
                return abiertas.Count == 0
                    ? Content(string.Empty)
                    : View("Registro", new CalidadDatosAvisoViewModel(entidad, 1, abiertas));
            }

            if (!UserClaimsPrincipal.TienePermiso("calidaddatos", "view"))
                return Content(string.Empty);
            var cantidad = await _calidad.ContarAbiertosAsync(entidad);
            return cantidad == 0
                ? Content(string.Empty)
                : View(new CalidadDatosAvisoViewModel(entidad, cantidad, []));
        }
    }
}
