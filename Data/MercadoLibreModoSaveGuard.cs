using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    /// <summary>Se intentó cambiar el modo de operación de Mercado Libre fuera del control administrativo.</summary>
    public sealed class CambioModoMercadoLibreNoPermitidoException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Puerta única del modo de operación de Mercado Libre (<see cref="MercadoLibreConfiguracion.ModoSimulacion"/>), en el punto único de
    /// guardado (<see cref="AppDbContext"/>): ningún guardado cambia el flag salvo que el contexto lo habilite con
    /// <see cref="AppDbContext.CambioModoMercadoLibrePermitido"/>, que fija solo <c>MercadoLibreModoService</c> (permiso, reautenticación,
    /// prerrequisitos y auditoría). Las altas nacen en simulación (<c>true</c>) y se aceptan; un alta directa en modo real, no. Las escrituras por
    /// <c>ExecuteUpdate</c> no pasan por acá: las vigila <c>MercadoLibreModoArquitecturaTests</c>.
    /// </summary>
    public static class MercadoLibreModoSaveGuard
    {
        public const string Mensaje =
            "El modo de operación de Mercado Libre solo se cambia desde Mercado Libre → Configuración → Modo de operación, con su permiso y su auditoría.";

        public static void Verificar(AppDbContext context)
        {
            if (context.CambioModoMercadoLibrePermitido || !context.ChangeTracker.HasChanges())
                return;

            foreach (var entry in context.ChangeTracker.Entries<MercadoLibreConfiguracion>())
            {
                var cambia = entry.State switch
                {
                    EntityState.Added => !entry.Entity.ModoSimulacion,
                    EntityState.Modified => ModoModificado(entry),
                    _ => false
                };
                if (cambia)
                    throw new CambioModoMercadoLibreNoPermitidoException(Mensaje);
            }
        }

        private static bool ModoModificado(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<MercadoLibreConfiguracion> entry)
        {
            var propiedad = entry.Property(c => c.ModoSimulacion);
            return propiedad.IsModified && !Equals(propiedad.OriginalValue, propiedad.CurrentValue);
        }
    }
}
