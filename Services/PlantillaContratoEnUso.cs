using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Única definición de «plantilla de contrato en uso»: activa y vigente en el día comercial; si hay varias, la de vigencia más
    /// reciente y, a igual fecha, la última creada. La usan la generación del contrato, el listado, los editores y los documentos.
    /// </summary>
    public static class PlantillaContratoEnUso
    {
        /// <param name="plantillas">Plantillas candidatas.</param>
        /// <param name="hoy">Inicio del día comercial (<see cref="IRelojComercial.InicioDiaComercial"/>), no el día UTC.</param>
        /// <returns>Las vigentes ordenadas: la primera es la que está en uso.</returns>
        public static IQueryable<PlantillaContratoCredito> EnUsoAl(this IQueryable<PlantillaContratoCredito> plantillas, DateTime hoy)
            => plantillas
                .Where(p => p.Activa &&
                            p.VigenteDesde.Date <= hoy &&
                            (!p.VigenteHasta.HasValue || p.VigenteHasta.Value.Date >= hoy))
                .OrderByDescending(p => p.VigenteDesde)
                .ThenByDescending(p => p.Id);

        /// <summary>La plantilla en uso o, si no hay ninguna, la más reciente (primero las activas): para abrir el editor o tomar valores iniciales.</summary>
        public static async Task<PlantillaContratoCredito?> EnUsoOMasRecienteAsync(this IQueryable<PlantillaContratoCredito> plantillas, DateTime hoy)
            => await plantillas.EnUsoAl(hoy).FirstOrDefaultAsync()
               ?? await plantillas
                   .OrderByDescending(p => p.Activa)
                   .ThenByDescending(p => p.VigenteDesde)
                   .ThenByDescending(p => p.Id)
                   .FirstOrDefaultAsync();
    }
}
