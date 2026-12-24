using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Data
{
    /// <summary>
    /// DEC-10: el domicilio provisional «SIN DOMICILIO» no sirve para entregar. En el punto único de guardado, un envío nuevo o
    /// un cambio de su domicilio se rechaza si el domicilio es el provisional, venga de donde venga (formulario de la venta,
    /// edición, conversión de una cotización que lo precarga desde el cliente).
    /// </summary>
    public static class VentaEnvioDomicilioSaveGuard
    {
        public static void Verificar(DbContext db)
        {
            foreach (var entry in db.ChangeTracker.Entries<VentaEnvio>())
            {
                var cambia = entry.State == EntityState.Added
                    || (entry.State == EntityState.Modified && entry.Property(e => e.Domicilio).IsModified);
                if (cambia && RestriccionesOperativas.MotivoDomicilioProvisional(entry.Entity.Domicilio, "registrar el envío") is { } motivo)
                    throw new InvalidOperationException(motivo);
            }
        }
    }
}
