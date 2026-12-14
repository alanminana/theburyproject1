using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;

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

        /// <summary>
        /// Serializa todo lo que escribe las plantillas de contrato o copia una al impreso, con un lock de aplicación (<c>sp_getapplock</c>,
        /// dueño = transacción). Va con la transacción abierta y ANTES de leer la plantilla: sin él, quien ya leyó la plantilla en uso podía
        /// volver a publicar su texto viejo encima de un guardado confirmado en el medio. Otros proveedores (SQLite de tests): un único
        /// escritor ya serializa, no-op.
        /// </summary>
        public static async Task ReservarPlantillasDeContratoAsync(this AppDbContext context)
        {
            if (!context.Database.IsSqlServer())
                return;

            var resultado = new SqlParameter("@rc", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
            await context.Database.ExecuteSqlRawAsync(
                "EXEC @rc = sp_getapplock @Resource = 'contrato:plantillas', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 20000",
                resultado);

            if (resultado.Value is int rc && rc < 0)
                throw new DocumentoException(DocumentoErrores.Operacion, "Otra persona está guardando las plantillas de contrato. Volvé a intentar.");
        }
    }
}
