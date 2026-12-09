using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    internal static class MonedaModelConfiguration
    {
        /// <summary>Fecha fija del dato sembrado: un valor dinámico generaría una migración nueva en cada compilación.</summary>
        private static readonly DateTime FechaSemilla = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);

        private static readonly (Type Entidad, string[] Propiedades)[] ReferenciasUsd =
        [
            (typeof(Producto),
                ["PrecioCompraUsd", "CostoEnvioUsd", "PercepcionesCompraUsd", "OtrosCostosCompraUsd", "PrecioVentaUsd"]),
            (typeof(ProductoPrecioLista), ["PrecioUsd", "CostoUsd"]),
            (typeof(ServicioVentaPrecio), ["PrecioUsd", "CostoUsd"]),
            (typeof(VentaDetalle), ["PrecioUnitarioUsd", "CostoUnitarioUsd"]),
            (typeof(CotizacionDetalle), ["PrecioUnitarioUsd"]),
            (typeof(PriceChangeItem), ["PrecioAnteriorUsd", "PrecioNuevoUsd", "CostoUsd"]),
            (typeof(CambioPrecioDetalle),
                ["PrecioAnteriorUsd", "PrecioNuevoUsd", "PrecioBaseAnteriorUsd", "ListaPrecioAnteriorUsd", "ListaCostoAnteriorUsd"]),
            (typeof(PrecioHistorico),
                ["PrecioCompraAnteriorUsd", "PrecioCompraNuevoUsd", "PrecioVentaAnteriorUsd", "PrecioVentaNuevoUsd"])
        ];

        public static void ConfigurarMoneda(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Venta>().Property(v => v.CotizacionAplicada).HasPrecision(18, 4);
            modelBuilder.Entity<Cotizacion>().Property(c => c.CotizacionAplicada).HasPrecision(18, 4);

            foreach (var (entidad, propiedades) in ReferenciasUsd)
                foreach (var propiedad in propiedades)
                    modelBuilder.Entity(entidad).Property(propiedad).HasPrecision(19, 8);

            modelBuilder.Entity<ConversionMonetaria>(entity =>
            {
                entity.ToTable("ConversionesMonetarias");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.CompraAnterior).HasPrecision(18, 4);
                entity.Property(e => e.CompraAplicada).HasPrecision(18, 4);
                entity.Property(e => e.Usuario).IsRequired().HasMaxLength(256);
                entity.Property(e => e.Motivo).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Huella).IsRequired().HasMaxLength(64);
                entity.HasQueryFilter(e => !e.IsDeleted);
                // Un mismo pedido (doble envío, reintento) no puede aplicarse dos veces.
                entity.HasIndex(e => e.ClaveOperacion).IsUnique();
                entity.Property(e => e.HuellaPosterior).HasMaxLength(64);
                entity.Property(e => e.MarcaHistoriales).HasMaxLength(80);
                // Una conversión se recupera una sola vez.
                entity.HasIndex(e => e.RecuperaConversionId).IsUnique().HasFilter("[RecuperaConversionId] IS NOT NULL");
                entity.HasIndex(e => e.FechaUtc);
            });

            modelBuilder.Entity<ConversionMonetariaItem>(entity =>
            {
                entity.ToTable("ConversionesMonetariasItems");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Campo).IsRequired().HasMaxLength(40);
                entity.Property(e => e.ArsAnterior).HasPrecision(18, 2);
                entity.Property(e => e.ArsResultante).HasPrecision(18, 2);
                entity.Property(e => e.UsdAnterior).HasPrecision(19, 8);
                entity.Property(e => e.Usd).HasPrecision(19, 8);
                entity.Property(e => e.MargenAnterior).HasPrecision(18, 2);
                entity.HasQueryFilter(e => !e.Conversion.IsDeleted);
                entity.HasIndex(e => new { e.ConversionId, e.Entidad, e.RegistroId });
                entity.HasOne(e => e.Conversion).WithMany(c => c.Items)
                    .HasForeignKey(e => e.ConversionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ConfiguracionMoneda>(entity =>
            {
                entity.ToTable("ConfiguracionesMoneda", t =>
                {
                    // Fila única: la base rechaza una segunda configuración.
                    t.HasCheckConstraint("CK_ConfiguracionesMoneda_FilaUnica", $"[Id] = {ConfiguracionMoneda.IdUnico}");
                    // Fase 4.8 (D48-02): tope del vuelto positivo. El máximo (US$ 100) lo controlan el servicio y la lectura: SQLite guarda los
                    // decimales como texto y no compara bien un límite superior numérico.
                    t.HasCheckConstraint("CK_ConfiguracionesMoneda_VueltoMaximoUsd", "[VueltoMaximoUsd] > 0");
                });
                entity.HasKey(e => e.Id);
                entity.Property(e => e.VariacionMaximaPorcentaje).HasPrecision(5, 2);
                entity.Property(e => e.VueltoMaximoUsd).HasPrecision(18, 2).HasDefaultValue(100m);
                entity.Property(e => e.CompraAplicada).HasPrecision(18, 4);
                entity.Property(e => e.InstalacionDolaresCambiadaPor).HasMaxLength(256);
                entity.HasData(new
                {
                    Id = ConfiguracionMoneda.IdUnico,
                    Modo = Models.Enums.ModoMonetario.Pesos,
                    EpocaMonetaria = 0,
                    RevaluacionAutomatica = false,
                    ActualizacionAutomatica = false,
                    FuenteAutomatica = Models.Enums.FuenteCotizacionDolar.DolarApi,
                    FrecuenciaMinutos = 180,
                    HorasVigenciaDato = 96,
                    VariacionMaximaPorcentaje = 15m,
                    CreditosEnDolaresHabilitados = false,
                    VueltoMaximoUsd = 100m,
                    InstalacionDolaresAutorizada = false,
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
