using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    internal static class MonedaModelConfiguration
    {
        /// <summary>Fecha fija del dato sembrado: un valor dinámico generaría una migración nueva en cada compilación.</summary>
        private static readonly DateTime FechaSemilla = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);

        public static void ConfigurarMoneda(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConfiguracionMoneda>(entity =>
            {
                entity.ToTable("ConfiguracionesMoneda", t =>
                    // Fila única: la base rechaza una segunda configuración.
                    t.HasCheckConstraint("CK_ConfiguracionesMoneda_FilaUnica", $"[Id] = {ConfiguracionMoneda.IdUnico}"));
                entity.HasKey(e => e.Id);
                entity.Property(e => e.VariacionMaximaPorcentaje).HasPrecision(5, 2);
                entity.HasData(new
                {
                    Id = ConfiguracionMoneda.IdUnico,
                    Modo = Models.Enums.ModoMonetario.Pesos,
                    ActualizacionAutomatica = false,
                    FuenteAutomatica = Models.Enums.FuenteCotizacionDolar.DolarApi,
                    FrecuenciaMinutos = 180,
                    HorasVigenciaDato = 96,
                    VariacionMaximaPorcentaje = 15m,
                    CreatedAt = FechaSemilla,
                    CreatedBy = "System",
                    IsDeleted = false
                });
            });

            modelBuilder.Entity<DolarCotizacion>(entity =>
            {
                entity.ToTable("CotizacionesDolar", t =>
                    t.HasCheckConstraint("CK_CotizacionesDolar_CompraPositiva", "[Compra] > 0"));
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Compra).HasPrecision(18, 4);
                entity.Property(e => e.Venta).HasPrecision(18, 4);
                entity.HasQueryFilter(e => !e.IsDeleted);

                // Última automática por serie y fuente.
                entity.HasIndex(e => new { e.Tipo, e.Fuente, e.FechaDatoUtc });
                entity.HasIndex(e => e.RegistradaUtc);
                // Respaldo en la base contra duplicados de una misma publicación (aun con varias instancias).
                entity.HasIndex(e => new { e.Tipo, e.Fuente, e.FechaDatoUtc, e.Compra, e.Venta }, "UX_CotizacionesDolar_Publicacion")
                    .IsUnique()
                    .HasFilter("[Origen] = 1 AND [IsDeleted] = 0");
                // Una sola carga manual abierta (origen manual sin finalizar), aun con cargas concurrentes.
                entity.HasIndex(e => e.Origen, "UX_CotizacionesDolar_ManualAbierta")
                    .IsUnique()
                    .HasFilter("[Origen] = 2 AND [ManualFinalizadaUtc] IS NULL AND [IsDeleted] = 0");
            });

            modelBuilder.Entity<DolarActualizacionIntento>(entity =>
            {
                entity.ToTable("IntentosActualizacionDolar");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.CompraRecibida).HasPrecision(18, 4);
                entity.Property(e => e.VentaRecibida).HasPrecision(18, 4);
                entity.Property(e => e.VariacionPorcentaje).HasPrecision(18, 2);
            });
        }
    }
}
