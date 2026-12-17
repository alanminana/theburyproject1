using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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
    /// <c>ExecuteUpdate</c> no pasan por acá: las vigila <c>MercadoLibreModoArquitecturaTests</c>. Una entidad desconectada se compara contra la
    /// base, porque su valor original no es el persistido.
    /// </summary>
    public static class MercadoLibreModoSaveGuard
    {
        public const string Mensaje =
            "El modo de operación de Mercado Libre solo se cambia desde Mercado Libre → Configuración → Modo de operación, con su permiso y su auditoría.";

        public static void Verificar(AppDbContext context)
        {
            foreach (var entry in VerificarEnMemoria(context))
                CompararConLaBase(entry, entry.GetDatabaseValues());
        }

        /// <summary>Variante de <see cref="AppDbContext.SaveChangesAsync(bool, CancellationToken)"/>: consulta la base sin bloquear el hilo.</summary>
        public static Task VerificarAsync(AppDbContext context, CancellationToken ct = default)
        {
            var dudosas = VerificarEnMemoria(context);
            return dudosas.Count == 0 ? Task.CompletedTask : CompararConLaBaseAsync(dudosas, ct);
        }

        /// <summary>
        /// Lo que se decide sin la base: un alta en modo real o un cambio visible en el change tracker (lanza). Devuelve las filas con el flag
        /// marcado como modificado y el valor original igual al actual: una entidad desconectada (<c>Update()</c>, o <c>Attach()</c> con
        /// <c>IsModified</c>) toma como original el valor que trae, así que solo la base dice si el UPDATE cambia el modo.
        /// </summary>
        private static List<EntityEntry<MercadoLibreConfiguracion>> VerificarEnMemoria(AppDbContext context)
        {
            var dudosas = new List<EntityEntry<MercadoLibreConfiguracion>>();
            if (context.CambioModoMercadoLibrePermitido || !context.ChangeTracker.HasChanges())
                return dudosas;

            foreach (var entry in context.ChangeTracker.Entries<MercadoLibreConfiguracion>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (!entry.Entity.ModoSimulacion)
                        throw new CambioModoMercadoLibreNoPermitidoException(Mensaje);
                    continue;
                }

                var propiedad = entry.Property(c => c.ModoSimulacion);
                if (entry.State != EntityState.Modified || !propiedad.IsModified)
                    continue;
                if (!Equals(propiedad.OriginalValue, propiedad.CurrentValue))
                    throw new CambioModoMercadoLibreNoPermitidoException(Mensaje);
                dudosas.Add(entry);
            }
            return dudosas;
        }

        private static async Task CompararConLaBaseAsync(List<EntityEntry<MercadoLibreConfiguracion>> dudosas, CancellationToken ct)
        {
            foreach (var entry in dudosas)
                CompararConLaBase(entry, await entry.GetDatabaseValuesAsync(ct));
        }

        /// <summary>Sin fila en la base (la borró otro) el UPDATE falla por concurrencia: el guard no decide.</summary>
        private static void CompararConLaBase(EntityEntry<MercadoLibreConfiguracion> entry, PropertyValues? enBase)
        {
            if (enBase is not null && enBase.GetValue<bool>(nameof(MercadoLibreConfiguracion.ModoSimulacion)) != entry.Entity.ModoSimulacion)
                throw new CambioModoMercadoLibreNoPermitidoException(Mensaje);
        }
    }
}
