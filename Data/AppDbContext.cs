using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Data;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Contexto principal de la base de datos del sistema.
    /// </summary>
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        private readonly IHttpContextAccessor? _httpContextAccessor;

        private static readonly DateTime SeedCreatedAtUtc =
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            IHttpContextAccessor? httpContextAccessor = null)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
            _opciones = options;
        }

        private readonly DbContextOptions<AppDbContext> _opciones;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            // Calidad de datos: lo guardado dentro de una transacción se revalida después de confirmarla (CalidadDatosAlGuardar).
            optionsBuilder.AddInterceptors(CalidadDatosAlGuardar.Interceptor.Instancia);
            // Auditoría: una acción se anota solo si escribió algo en la base (CambiosEnLaBase).
            optionsBuilder.AddInterceptors(CambiosEnLaBase.GuardadoInterceptor.Instancia, CambiosEnLaBase.ComandoInterceptor.Instancia);
        }

        public DbSet<Categoria> Categorias { get; set; }
        public DbSet<Marca> Marcas { get; set; }
        public DbSet<Producto> Productos { get; set; }
        public DbSet<AlicuotaIVA> AlicuotasIVA { get; set; }
        public DbSet<ProductoCaracteristica> ProductosCaracteristicas { get; set; }
        public DbSet<PrecioHistorico> PreciosHistoricos { get; set; }

        public DbSet<Proveedor> Proveedores { get; set; }
        public DbSet<ProveedorProducto> ProveedorProductos { get; set; }
        public DbSet<ProveedorMarca> ProveedorMarcas { get; set; }
        public DbSet<ProveedorCategoria> ProveedorCategorias { get; set; }

        public DbSet<OrdenCompra> OrdenesCompra { get; set; }
        public DbSet<OrdenCompraDetalle> OrdenCompraDetalles { get; set; }

        public DbSet<MovimientoStock> MovimientosStock { get; set; }
        public DbSet<Cheque> Cheques { get; set; }

        public DbSet<Cliente> Clientes { get; set; }
        public DbSet<ClienteCreditoConfiguracion> ClientesCreditoConfiguraciones { get; set; }
        public DbSet<ClientePuntajeHistorial> ClientesPuntajeHistorial { get; set; }
        public DbSet<PuntajeCreditoLimite> PuntajesCreditoLimite { get; set; }
        public DbSet<ConfiguracionCreditoMontoPorPuntaje> ConfiguracionCreditoMontosPorPuntaje { get; set; }
        public DbSet<ConfiguracionCreditoPersonalCuota> ConfiguracionCreditoPersonalCuotas { get; set; }
        public DbSet<ConfiguracionCreditoPersonalCuotaSinRecargo> ConfiguracionCreditoPersonalCuotasSinRecargo { get; set; }
        public DbSet<Credito> Creditos { get; set; }
        public DbSet<Cuota> Cuotas { get; set; }
        public DbSet<PagoCuota> PagosCuota { get; set; }
        public DbSet<ConfiguracionPunitorio> ConfiguracionesPunitorio { get; set; }
        public DbSet<PunitorioAplicado> PunitoriosAplicados { get; set; }
        public DbSet<ComprobanteDiferenciaCambio> ComprobantesDiferenciaCambio { get; set; }
        public DbSet<Garante> Garantes { get; set; }
        public DbSet<DocumentoCliente> DocumentosCliente { get; set; }
        public DbSet<ClienteReferencia> ClienteReferencias { get; set; }
        public DbSet<ComprobanteProveedor> ComprobantesProveedor { get; set; }
        public DbSet<PagoProveedor> PagosProveedor { get; set; }
        public DbSet<PagoProveedorImputacion> PagoProveedorImputaciones { get; set; }
        public DbSet<ImputacionNotaCredito> ImputacionesNotaCredito { get; set; }
        public DbSet<OrigenFondos> OrigenesFondos { get; set; }
        public DbSet<AnticipoProveedor> AnticiposProveedor { get; set; }
        public DbSet<AnticipoAplicacion> AnticipoAplicaciones { get; set; }

        public DbSet<Venta> Ventas { get; set; }
        public DbSet<NumeracionVentaContador> NumeracionVentaContadores { get; set; }
        public DbSet<VentaDetalle> VentaDetalles { get; set; }
        public DbSet<Cotizacion> Cotizaciones { get; set; }
        public DbSet<CotizacionDetalle> CotizacionDetalles { get; set; }
        public DbSet<CotizacionPagoSimulado> CotizacionPagosSimulados { get; set; }
        public DbSet<Factura> Facturas { get; set; }
        public DbSet<PlantillaContratoCredito> PlantillasContratoCredito { get; set; }
        public DbSet<ContratoVentaCredito> ContratosVentaCredito { get; set; }

        // Motor documental configurable (tipos, plantillas versionadas, reglas, paquetes, documentos emitidos)
        public DbSet<TipoDocumento> TiposDocumento { get; set; }
        public DbSet<PlantillaDocumento> PlantillasDocumento { get; set; }
        public DbSet<PlantillaDocumentoVersion> PlantillasDocumentoVersion { get; set; }
        public DbSet<ReglaDocumento> ReglasDocumento { get; set; }
        public DbSet<PaqueteDocumental> PaquetesDocumentales { get; set; }
        public DbSet<PaqueteDocumentalItem> PaquetesDocumentalesItems { get; set; }
        public DbSet<DocumentoGenerado> DocumentosGenerados { get; set; }
        public DbSet<EmpresaConfiguracion> EmpresasConfiguracion { get; set; }

        // Importación de maestros y Calidad de datos
        public DbSet<RegistroOrigen> RegistrosOrigen { get; set; }
        public DbSet<ImportacionLote> ImportacionLotes { get; set; }
        public DbSet<ImportacionLoteItem> ImportacionLoteItems { get; set; }
        public DbSet<InconsistenciaDato> InconsistenciasDatos { get; set; }
        public DbSet<ConfiguracionPago> ConfiguracionesPago { get; set; }
        public DbSet<ConfiguracionTarjeta> ConfiguracionesTarjeta { get; set; }
        public DbSet<ConfiguracionPagoPlan> ConfiguracionPagoPlanes { get; set; }
        public DbSet<ProductoCondicionPago> ProductoCondicionesPago { get; set; }
        public DbSet<ProductoCondicionPagoTarjeta> ProductoCondicionesPagoTarjeta { get; set; }
        public DbSet<ProductoCondicionPagoPlan> ProductoCondicionPagoPlanes { get; set; }
        public DbSet<ProductoCreditoRestriccion> ProductoCreditoRestricciones { get; set; }
        public DbSet<ProductoCreditoPersonalCuota> ProductoCreditoPersonalCuotas { get; set; }
        public DbSet<PerfilCredito> PerfilesCredito { get; set; }
        public DbSet<DatosTarjeta> DatosTarjeta { get; set; }
        public DbSet<DatosCheque> DatosCheque { get; set; }
        public DbSet<VentaEnvio> VentaEnvios { get; set; }
        public DbSet<ServicioVentaPrecio> ServiciosVentaPrecios { get; set; }
        public DbSet<PrefijoNumeracion> PrefijosNumeracion { get; set; }
        public DbSet<AcuerdoPagoImputacion> AcuerdoPagoImputaciones { get; set; }
        public DbSet<AcuerdoPagoCuotaCubierta> AcuerdoPagoCuotasCubiertas { get; set; }

        public DbSet<ConfiguracionMora> ConfiguracionesMora { get; set; }
        public DbSet<AlertaMora> AlertasMora { get; set; }
        public DbSet<ConfiguracionCredito> ConfiguracionesCredito { get; set; }
        public DbSet<ConfiguracionRentabilidad> ConfiguracionesRentabilidad { get; set; }
        public DbSet<ConfiguracionMoneda> ConfiguracionesMoneda { get; set; }
        public DbSet<PreferenciaMonedaUsuario> PreferenciasMonedaUsuario { get; set; }
        public DbSet<DolarCotizacion> CotizacionesDolar { get; set; }
        public DbSet<DolarActualizacionIntento> IntentosActualizacionDolar { get; set; }
        public DbSet<ConversionMonetaria> ConversionesMonetarias { get; set; }
        public DbSet<ConversionMonetariaItem> ConversionesMonetariasItems { get; set; }
        public DbSet<ConfiguracionScoringCliente> ConfiguracionesScoringCliente { get; set; }
        public DbSet<ConfiguracionActualizacionDatosCliente> ConfiguracionesActualizacionDatosCliente { get; set; }
        public DbSet<LogMora> LogsMora { get; set; }
        public DbSet<AlertaCobranza> AlertasCobranza { get; set; }
        public DbSet<HistorialContacto> HistorialContactos { get; set; }
        public DbSet<AcuerdoPago> AcuerdosPago { get; set; }
        public DbSet<CuotaAcuerdo> CuotasAcuerdo { get; set; }
        public DbSet<PlantillaNotificacionMora> PlantillasNotificacionMora { get; set; }
        public DbSet<AlertaStock> AlertasStock { get; set; }

        public DbSet<UmbralAutorizacion> UmbralesAutorizacion { get; set; }
        public DbSet<SolicitudAutorizacion> SolicitudesAutorizacion { get; set; }

        public DbSet<Devolucion> Devoluciones { get; set; }
        public DbSet<DevolucionDetalle> DevolucionDetalles { get; set; }
        public DbSet<Garantia> Garantias { get; set; }
        public DbSet<RMA> RMAs { get; set; }
        public DbSet<NotaCredito> NotasCredito { get; set; }
        public DbSet<NotaCreditoUso> NotasCreditoUso { get; set; }

        public DbSet<Caja> Cajas { get; set; }
        public DbSet<AperturaCaja> AperturasCaja { get; set; }
        public DbSet<MovimientoCaja> MovimientosCaja { get; set; }
        public DbSet<MovimientoCajaDolares> MovimientosCajaDolares { get; set; }
        public DbSet<CobroDolaresPendiente> CobrosDolaresPendientes { get; set; }
        public DbSet<TrasladoDolares> TrasladosDolares { get; set; }
        public DbSet<CierreCaja> CierresCaja { get; set; }
        public DbSet<CajaVendedor> CajaVendedores { get; set; }

        public DbSet<Notificacion> Notificaciones { get; set; }

        public DbSet<Sucursal> Sucursales { get; set; }
        public DbSet<RolPermiso> RolPermisos { get; set; }
        public DbSet<RolMetadata> RolMetadatas { get; set; }
        public DbSet<SeguridadEventoAuditoria> SeguridadEventosAuditoria { get; set; }
        public DbSet<ModuloSistema> ModulosSistema { get; set; }
        public DbSet<AccionModulo> AccionesModulo { get; set; }
        public DbSet<TerminoCondicionAceptacion> TerminosCondicionesAceptaciones { get; set; }

        public DbSet<ListaPrecio> ListasPrecios { get; set; }
        public DbSet<ProductoPrecioLista> ProductosPrecios { get; set; }
        public DbSet<PriceChangeBatch> PriceChangeBatches { get; set; }
        public DbSet<PriceChangeItem> PriceChangeItems { get; set; }
        public DbSet<CambioPrecioEvento> CambioPrecioEventos { get; set; }
        public DbSet<CambioPrecioDetalle> CambioPrecioDetalles { get; set; }

        public DbSet<Ticket> Tickets { get; set; }
        public DbSet<TicketAdjunto> TicketAdjuntos { get; set; }
        public DbSet<TicketChecklistItem> TicketChecklistItems { get; set; }
        public DbSet<NotaRapida> NotasRapidas { get; set; }
        public DbSet<NotaRapidaItem> NotaRapidaItems { get; set; }

        public DbSet<ProductoUnidad> ProductoUnidades { get; set; }
        public DbSet<ProductoUnidadMovimiento> ProductoUnidadMovimientos { get; set; }

        // Módulo MercadoLibre (integración externa; no mezclar con Producto/Venta)
        public DbSet<MercadoLibreAccount> MercadoLibreAccounts { get; set; }
        public DbSet<MercadoLibreListing> MercadoLibreListings { get; set; }
        public DbSet<MercadoLibreListingVariation> MercadoLibreListingVariations { get; set; }
        public DbSet<MercadoLibreOrder> MercadoLibreOrders { get; set; }
        public DbSet<MercadoLibreWebhookEvent> MercadoLibreWebhookEvents { get; set; }
        public DbSet<MercadoLibreSyncLog> MercadoLibreSyncLogs { get; set; }
        public DbSet<MercadoLibreOrderItem> MercadoLibreOrderItems { get; set; }
        public DbSet<MercadoLibreClaim> MercadoLibreClaims { get; set; }
        public DbSet<MercadoLibreConfiguracion> MercadoLibreConfiguraciones { get; set; }
        public DbSet<MercadoLibrePriceBatch> MercadoLibrePriceBatches { get; set; }
        public DbSet<MercadoLibrePriceBatchItem> MercadoLibrePriceBatchItems { get; set; }
        public DbSet<MercadoLibrePublicacionBorrador> MercadoLibrePublicacionBorradores { get; set; }
        public DbSet<MercadoLibreQuestion> MercadoLibreQuestions { get; set; }
        public DbSet<MercadoLibreMessage> MercadoLibreMessages { get; set; }

        // Catálogo local de categorías ML con atributos (caché importado del archivo grande)
        public DbSet<MercadoLibreCategory> MercadoLibreCategories { get; set; }
        public DbSet<MercadoLibreCategoryAttribute> MercadoLibreCategoryAttributes { get; set; }
        public DbSet<MercadoLibreCategorySyncState> MercadoLibreCategorySyncStates { get; set; }

        // Lista oficial de provincias y localidades (Georef), descargada por CatalogoGeograficoService
        public DbSet<ProvinciaOficial> ProvinciasOficiales { get; set; }
        public DbSet<LocalidadOficial> LocalidadesOficiales { get; set; }
        public DbSet<CatalogoGeograficoEstado> CatalogoGeograficoEstado { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<NumeracionVentaContador>(entity =>
            {
                entity.ToTable("NumeracionVentaContadores");
                entity.HasKey(e => e.Clave);
                entity.Property(e => e.Clave).HasMaxLength(40);
            });

            // ==========================================================
            // Provider compatibility: RowVersion
            // - En SQL Server, [Timestamp] se mapea a rowversion automáticamente.
            // - En otros providers (ej. SQLite in-memory para tests), necesitamos un default
            //   para evitar inserts fallidos por NOT NULL (seed data + altas normales).
            // ==========================================================
            if (!Database.IsSqlServer())
            {
                foreach (var entityType in modelBuilder.Model.GetEntityTypes())
                {
                    if (entityType.ClrType == null)
                        continue;

                    if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                        continue;

                    modelBuilder.Entity(entityType.ClrType)
                        .Property<byte[]>(nameof(AuditableEntity.RowVersion))
                        .IsRequired()
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAdd()
                        .HasDefaultValueSql("randomblob(8)");
                }

                // ClienteCreditoConfiguracion tiene su propio RowVersion ([Timestamp])
                // que no se auto-genera en SQLite sin este default explícito.
                modelBuilder.Entity<ClienteCreditoConfiguracion>()
                    .Property(e => e.RowVersion)
                    .ValueGeneratedOnAddOrUpdate()
                    .HasDefaultValueSql("randomblob(8)");
            }

            var userRowVersion = modelBuilder.Entity<ApplicationUser>()
                .Property(u => u.RowVersion)
                .IsRequired()
                .IsConcurrencyToken();

            if (Database.IsSqlServer())
            {
                userRowVersion.IsRowVersion();
            }
            else
            {
                userRowVersion
                    .ValueGeneratedOnAdd()
                    .HasDefaultValueSql("randomblob(8)");
            }

            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(u => u.Sucursal)
                    .HasMaxLength(120);

                entity.HasOne(u => u.SucursalNavigation)
                    .WithMany(s => s.Usuarios)
                    .HasForeignKey(u => u.SucursalId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TerminoCondicionAceptacion>(entity =>
            {
                entity.HasOne(t => t.Usuario)
                    .WithMany()
                    .HasForeignKey(t => t.UsuarioId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(t => new { t.UsuarioId, t.VersionTerminos });
            });

            modelBuilder.Entity<Sucursal>(entity =>
            {
                entity.ToTable("Sucursales");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(120);

                entity.Property(e => e.Activa)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.Nombre)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // Devolucion

            modelBuilder.Entity<Devolucion>(entity =>
            {
                entity.HasOne(d => d.RMA)
                    .WithOne(r => r.Devolucion)
                    .HasForeignKey<RMA>(r => r.DevolucionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(d => d.NotaCredito)
                    .WithOne(nc => nc.Devolucion)
                    .HasForeignKey<NotaCredito>(nc => nc.DevolucionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(d => d.TotalDevolucion)
                    .HasPrecision(18, 2);

                entity.HasIndex(d => d.VentaId);
                entity.HasIndex(d => d.ClienteId);
                entity.HasIndex(d => d.Estado);
            });

            // =======================
            // Alicuotas IVA
            // =======================
            modelBuilder.Entity<AlicuotaIVA>(entity =>
            {
                entity.ToTable("AlicuotasIVA");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Codigo)
                    .IsRequired()
                    .HasMaxLength(20);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Porcentaje)
                    .HasPrecision(5, 2);

                entity.Property(e => e.Activa)
                    .HasDefaultValue(true);

                entity.Property(e => e.EsPredeterminada)
                    .HasDefaultValue(false);

                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasIndex(e => e.Activa);
                entity.HasIndex(e => e.EsPredeterminada);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // Configuración de Categoria
            // =======================
            modelBuilder.Entity<Categoria>(entity =>
            {
                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.Property(e => e.Codigo)
                    .IsRequired()
                    .HasMaxLength(20)
                    .HasDefaultValue(string.Empty);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasDefaultValue(string.Empty);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasOne(e => e.Parent)
                    .WithMany(e => e.Children)
                    .HasForeignKey(e => e.ParentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.AlicuotaIVA)
                    .WithMany()
                    .HasForeignKey(e => e.AlicuotaIVAId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // =======================
            // Configuración de Marca
            // =======================
            modelBuilder.Entity<Marca>(entity =>
            {
                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasOne(e => e.Parent)
                    .WithMany(e => e.Children)
                    .HasForeignKey(e => e.ParentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // Configuración de Producto
            // (IMPORTANTE: sin QueryFilter para evitar warnings con históricos)
            // =======================
            modelBuilder.Entity<Producto>(entity =>
            {
                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasOne(e => e.Categoria)
                    .WithMany()
                    .HasForeignKey(e => e.CategoriaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Marca)
                    .WithMany()
                    .HasForeignKey(e => e.MarcaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.PrecioCompra).HasPrecision(18, 2);
                entity.Property(e => e.CostoEnvio).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.PercepcionesCompra).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.OtrosCostosCompra).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.PrecioVenta).HasPrecision(18, 2);
                entity.Property(e => e.PorcentajeIVA).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeIVACompra).HasPrecision(5, 2);
                entity.Property(e => e.ComisionPorcentaje)
                    .HasPrecision(5, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.StockActual).HasPrecision(18, 2);
                entity.Property(e => e.StockMinimo).HasPrecision(18, 2);

                entity.Property(e => e.UnidadMedida)
                    .HasMaxLength(10)
                    .HasDefaultValue("UN");

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasMany(e => e.Caracteristicas)
                    .WithOne(c => c.Producto)
                    .HasForeignKey(c => c.ProductoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.CondicionesPago)
                    .WithOne(c => c.Producto)
                    .HasForeignKey(c => c.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(e => e.CreditoRestricciones)
                    .WithOne(c => c.Producto)
                    .HasForeignKey(c => c.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.AlicuotaIVA)
                    .WithMany()
                    .HasForeignKey(e => e.AlicuotaIVAId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasMany(e => e.ProductoUnidades)
                    .WithOne(u => u.Producto)
                    .HasForeignKey(u => u.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                // SIN: entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<ProductoCaracteristica>(entity =>
            {
                entity.ToTable("ProductosCaracteristicas");

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Valor)
                    .IsRequired()
                    .HasMaxLength(300);

                entity.HasIndex(e => e.ProductoId);
                entity.HasIndex(e => new { e.ProductoId, e.Nombre });
            });

            modelBuilder.Entity<ProductoCondicionPago>(entity =>
            {
                var productoPorcentajesCheck = Database.IsSqlServer()
                    ? "([PorcentajeRecargo] IS NULL OR ([PorcentajeRecargo] >= 0 AND [PorcentajeRecargo] <= 100)) AND ([PorcentajeDescuentoMaximo] IS NULL OR ([PorcentajeDescuentoMaximo] >= 0 AND [PorcentajeDescuentoMaximo] <= 100))"
                    : "([PorcentajeRecargo] IS NULL OR (CAST([PorcentajeRecargo] AS REAL) >= 0 AND CAST([PorcentajeRecargo] AS REAL) <= 100)) AND ([PorcentajeDescuentoMaximo] IS NULL OR (CAST([PorcentajeDescuentoMaximo] AS REAL) >= 0 AND CAST([PorcentajeDescuentoMaximo] AS REAL) <= 100))";

                entity.ToTable("ProductoCondicionesPago", t =>
                {
                    t.HasCheckConstraint(
                        "CK_ProductoCondicionesPago_Cuotas",
                        "([MaxCuotasSinInteres] IS NULL OR [MaxCuotasSinInteres] >= 1) AND ([MaxCuotasConInteres] IS NULL OR [MaxCuotasConInteres] >= 1) AND ([MaxCuotasCredito] IS NULL OR [MaxCuotasCredito] >= 1)");

                    t.HasCheckConstraint(
                        "CK_ProductoCondicionesPago_Porcentajes",
                        productoPorcentajesCheck);
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.PorcentajeRecargo).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeDescuentoMaximo).HasPrecision(5, 2);
                entity.Property(e => e.Observaciones).HasMaxLength(500);
                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.ProductoId);
                entity.HasIndex(e => e.TipoPago);
                entity.HasIndex(e => new { e.ProductoId, e.TipoPago })
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1");

                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasMany(e => e.Tarjetas)
                    .WithOne(t => t.ProductoCondicionPago)
                    .HasForeignKey(t => t.ProductoCondicionPagoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ProductoCreditoRestriccion>(entity =>
            {
                entity.ToTable("ProductoCreditoRestricciones", t =>
                {
                    t.HasCheckConstraint(
                        "CK_ProductoCreditoRestricciones_MaxCuotasCredito",
                        "[MaxCuotasCredito] IS NULL OR [MaxCuotasCredito] >= 1");
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.Property(e => e.Permitido)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.Property(e => e.Observaciones)
                    .HasMaxLength(500);

                entity.HasIndex(e => e.ProductoId);

                entity.HasIndex(e => e.ProductoId)
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCreditoRestricciones_ProductoActivo")
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1");

                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<ProductoCondicionPagoTarjeta>(entity =>
            {
                var tarjetaPorcentajesCheck = Database.IsSqlServer()
                    ? "([PorcentajeRecargo] IS NULL OR ([PorcentajeRecargo] >= 0 AND [PorcentajeRecargo] <= 100)) AND ([PorcentajeDescuentoMaximo] IS NULL OR ([PorcentajeDescuentoMaximo] >= 0 AND [PorcentajeDescuentoMaximo] <= 100))"
                    : "([PorcentajeRecargo] IS NULL OR (CAST([PorcentajeRecargo] AS REAL) >= 0 AND CAST([PorcentajeRecargo] AS REAL) <= 100)) AND ([PorcentajeDescuentoMaximo] IS NULL OR (CAST([PorcentajeDescuentoMaximo] AS REAL) >= 0 AND CAST([PorcentajeDescuentoMaximo] AS REAL) <= 100))";

                entity.ToTable("ProductoCondicionesPagoTarjeta", t =>
                {
                    t.HasCheckConstraint(
                        "CK_ProductoCondicionesPagoTarjeta_Cuotas",
                        "([MaxCuotasSinInteres] IS NULL OR [MaxCuotasSinInteres] >= 1) AND ([MaxCuotasConInteres] IS NULL OR [MaxCuotasConInteres] >= 1)");

                    t.HasCheckConstraint(
                        "CK_ProductoCondicionesPagoTarjeta_Porcentajes",
                        tarjetaPorcentajesCheck);
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.PorcentajeRecargo).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeDescuentoMaximo).HasPrecision(5, 2);
                entity.Property(e => e.Observaciones).HasMaxLength(500);
                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.ProductoCondicionPagoId);
                entity.HasIndex(e => e.ConfiguracionTarjetaId);
                entity.HasIndex(e => e.ProductoCondicionPagoId)
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCondicionesPagoTarjeta_General")
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1 AND [ConfiguracionTarjetaId] IS NULL");
                entity.HasIndex(e => new { e.ProductoCondicionPagoId, e.ConfiguracionTarjetaId })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCondicionesPagoTarjeta_Especifica")
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1 AND [ConfiguracionTarjetaId] IS NOT NULL");

                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.ConfiguracionTarjeta)
                    .WithMany()
                    .HasForeignKey(e => e.ConfiguracionTarjetaId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // =======================
            // ProductoCondicionPagoPlan
            // =======================
            modelBuilder.Entity<ProductoCondicionPagoPlan>(entity =>
            {
                var cuotasCheck = "[CantidadCuotas] >= 1";
                var ajusteCheck = Database.IsSqlServer()
                    ? "[AjustePorcentaje] >= -100.0000 AND [AjustePorcentaje] <= 999.9999"
                    : "CAST([AjustePorcentaje] AS REAL) >= -100.0 AND CAST([AjustePorcentaje] AS REAL) <= 999.9999";

                entity.ToTable("ProductoCondicionPagoPlanes", t =>
                {
                    t.HasCheckConstraint("CK_ProductoCondicionPagoPlanes_Cuotas", cuotasCheck);
                    t.HasCheckConstraint("CK_ProductoCondicionPagoPlanes_Ajuste", ajusteCheck);
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.AjustePorcentaje).HasPrecision(8, 4);
                entity.Property(e => e.Observaciones).HasMaxLength(500);
                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.ProductoCondicionPagoId);
                entity.HasIndex(e => e.ProductoCondicionPagoTarjetaId);

                // Plan general del medio (tarjetaId = null): único por condición + cuotas
                entity.HasIndex(e => new { e.ProductoCondicionPagoId, e.CantidadCuotas })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCondicionPagoPlanes_General")
                    .HasFilter("[IsDeleted] = 0 AND [ProductoCondicionPagoTarjetaId] IS NULL");

                // Plan de tarjeta específica/general tipo tarjeta: único por condición + tarjeta + cuotas
                entity.HasIndex(e => new { e.ProductoCondicionPagoId, e.ProductoCondicionPagoTarjetaId, e.CantidadCuotas })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCondicionPagoPlanes_Tarjeta")
                    .HasFilter("[IsDeleted] = 0 AND [ProductoCondicionPagoTarjetaId] IS NOT NULL");

                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.ProductoCondicionPago)
                    .WithMany(c => c.Planes)
                    .HasForeignKey(e => e.ProductoCondicionPagoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.ProductoCondicionPagoTarjeta)
                    .WithMany(t => t.Planes)
                    .HasForeignKey(e => e.ProductoCondicionPagoTarjetaId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // Configuración de PrecioHistorico
            // =======================
            modelBuilder.Entity<PrecioHistorico>(entity =>
            {
                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.PrecioCompraAnterior).HasPrecision(18, 2);
                entity.Property(e => e.PrecioCompraNuevo).HasPrecision(18, 2);
                entity.Property(e => e.PrecioVentaAnterior).HasPrecision(18, 2);
                entity.Property(e => e.PrecioVentaNuevo).HasPrecision(18, 2);

                entity.HasIndex(e => e.ProductoId);
                entity.HasIndex(e => e.FechaCambio);
                entity.HasIndex(e => e.UsuarioModificacion);
            });

            // =======================
            // Proveedor
            // =======================
            modelBuilder.Entity<Proveedor>(entity =>
            {
                // El CUIT provisional 00000000000 (DEC-07, ValoresProvisionales.CuitProveedor) queda fuera de la
                // unicidad: varios proveedores pueden tenerlo mientras se completa. Los CUIT reales siguen siendo únicos.
                entity.HasIndex(e => e.Cuit)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0 AND Cuit <> '00000000000'");
            });

            // =======================
            // ProveedorProducto (N:N)
            // =======================
            modelBuilder.Entity<ProveedorProducto>(entity =>
            {
                entity.HasOne(e => e.Proveedor)
                    .WithMany(p => p.ProveedorProductos)
                    .HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ProveedorId, e.ProductoId }).IsUnique();
            });

            // =======================
            // ProveedorMarca (N:N)
            // =======================
            modelBuilder.Entity<ProveedorMarca>(entity =>
            {
                entity.HasOne(e => e.Proveedor)
                    .WithMany(p => p.ProveedorMarcas)
                    .HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Marca)
                    .WithMany()
                    .HasForeignKey(e => e.MarcaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ProveedorId, e.MarcaId }).IsUnique();
            });

            // =======================
            // ProveedorCategoria (N:N)
            // =======================
            modelBuilder.Entity<ProveedorCategoria>(entity =>
            {
                entity.HasOne(e => e.Proveedor)
                    .WithMany(p => p.ProveedorCategorias)
                    .HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Categoria)
                    .WithMany()
                    .HasForeignKey(e => e.CategoriaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ProveedorId, e.CategoriaId }).IsUnique();
            });

            // =======================
            // OrdenCompra
            // =======================
            modelBuilder.Entity<OrdenCompra>(entity =>
            {
                entity.HasIndex(e => e.Numero)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasOne(e => e.Proveedor)
                    .WithMany(p => p.OrdenesCompra)
                    .HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.Descuento).HasPrecision(18, 2);
                entity.Property(e => e.Iva).HasPrecision(18, 2);
                entity.Property(e => e.Total).HasPrecision(18, 2);
            });

            // =======================
            // OrdenCompraDetalle
            // =======================
            modelBuilder.Entity<OrdenCompraDetalle>(entity =>
            {
                entity.ToTable("OrdenCompraDetalle");
                
                entity.HasOne(e => e.OrdenCompra)
                    .WithMany(o => o.Detalles)
                    .HasForeignKey(e => e.OrdenCompraId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.PrecioUnitario).HasPrecision(18, 2);
                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.PorcentajeIVA).HasPrecision(5, 2);
                entity.Property(e => e.IvaImporte).HasPrecision(18, 2);
            });

            // =======================
            // Cheque
            // =======================
            modelBuilder.Entity<Cheque>(entity =>
            {
                entity.HasIndex(e => e.Numero);

                entity.HasOne(e => e.Proveedor)
                    .WithMany(p => p.Cheques)
                    .HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.OrdenCompra)
                    .WithMany()
                    .HasForeignKey(e => e.OrdenCompraId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.Property(e => e.Monto).HasPrecision(18, 2);
            });

            // =======================
            // MovimientoStock
            // =======================
            modelBuilder.Entity<MovimientoStock>(entity =>
            {
                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.OrdenCompra)
                    .WithMany()
                    .HasForeignKey(e => e.OrdenCompraId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.Cantidad).HasPrecision(18, 2);
                entity.Property(e => e.StockAnterior).HasPrecision(18, 2);
                entity.Property(e => e.StockNuevo).HasPrecision(18, 2);
                entity.Property(e => e.CostoUnitarioAlMomento)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.CostoTotalAlMomento)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.FuenteCosto)
                    .HasMaxLength(50)
                    .HasDefaultValue("NoInformado");

                // Idempotencia de ajustes manuales (QA-PRD-P1 B4): una intencion = un movimiento.
                entity.HasIndex(e => e.RequestId)
                    .IsUnique()
                    .HasFilter("RequestId IS NOT NULL");
            });

            // =======================
            // Cliente (IMPORTANTE: sin QueryFilter para evitar warnings con Venta)
            // =======================
            modelBuilder.Entity<Cliente>(entity =>
            {
                entity.HasIndex(e => new { e.TipoDocumento, e.NumeroDocumento })
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.Property(e => e.Sueldo).HasPrecision(18, 2);
                entity.Property(e => e.ConyugeSueldo).HasPrecision(18, 2);

                entity.Property(e => e.TieneReciboSueldo)
                    .IsRequired()
                    .HasDefaultValue(false);

                entity.Property(e => e.PuntajeRiesgo).HasPrecision(5, 2);

                // Scoring de comportamiento (independiente del riesgo crediticio).
                // Modelo 0–5: default 0 (cliente nuevo arranca en 0). ValueGeneratedNever para que
                // EF persista el valor explícito, incluido 0 (evita que el store-generated default lo pise).
                entity.Property(e => e.PuntajeCliente).IsRequired().HasDefaultValue(0).ValueGeneratedNever();
                entity.Property(e => e.AntiguedadDias).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CantidadComprasCliente).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreditosEnTermino).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreditosConAtraso).IsRequired().HasDefaultValue(0);

                entity.Property(e => e.LimiteCredito).HasPrecision(18, 2);

                // Configuración personalizada de crédito por cliente
                entity.Property(e => e.TasaInteresMensualPersonalizada).HasPrecision(8, 4);
                entity.Property(e => e.GastosAdministrativosPersonalizados).HasPrecision(8, 4);
                entity.Property(e => e.MontoMinimoPersonalizado).HasPrecision(18, 2);
                entity.Property(e => e.MontoMaximoPersonalizado).HasPrecision(18, 2);

                // Relación con Perfil de Crédito Preferido
                entity.HasOne(e => e.PerfilCreditoPreferido)
                    .WithMany()
                    .HasForeignKey(e => e.PerfilCreditoPreferidoId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(e => e.Garante)
                    .WithMany()
                    .HasForeignKey(e => e.GaranteId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.CreditoConfiguracion)
                    .WithOne(c => c.Cliente)
                    .HasForeignKey<ClienteCreditoConfiguracion>(c => c.ClienteId)
                    .OnDelete(DeleteBehavior.Cascade);

                // SIN: entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // ConfiguracionScoringCliente (config global de scoring de comportamiento)
            // =======================
            modelBuilder.Entity<ConfiguracionScoringCliente>(entity =>
            {
                entity.Property(e => e.SueldoUmbral).HasPrecision(18, 2);
            });

            // =======================
            // ClienteCreditoConfiguracion (1:1)
            // =======================
            modelBuilder.Entity<ClienteCreditoConfiguracion>(entity =>
            {
                entity.ToTable("ClientesCreditoConfiguraciones");

                entity.HasKey(e => e.ClienteId);

                entity.Property(e => e.LimiteOverride).HasPrecision(18, 2);
                entity.Property(e => e.ExcepcionDelta).HasPrecision(18, 2);

                entity.Property(e => e.MotivoNivelCreditoManual).HasMaxLength(1000);
                entity.Property(e => e.NivelCreditoManualAsignadoPor).HasMaxLength(200);
                entity.Property(e => e.MotivoExcepcion).HasMaxLength(1000);
                entity.Property(e => e.MotivoOverride).HasMaxLength(1000);
                entity.Property(e => e.AprobadoPor).HasMaxLength(200);
                entity.Property(e => e.OverrideAprobadoPor).HasMaxLength(200);

                entity.Property(e => e.RowVersion)
                    .IsRowVersion()
                    .IsConcurrencyToken();

                entity.HasOne(e => e.CreditoPreset)
                    .WithMany()
                    .HasForeignKey(e => e.CreditoPresetId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => e.CreditoPresetId);
                entity.HasIndex(e => e.ExcepcionHasta);

                entity.ToTable(t =>
                {
                    t.HasCheckConstraint(
                        "CK_ClientesCreditoConfiguraciones_ExcepcionVigencia",
                        "[ExcepcionDesde] IS NULL OR [ExcepcionHasta] IS NULL OR [ExcepcionDesde] <= [ExcepcionHasta]");

                    t.HasCheckConstraint(
                        "CK_ClientesCreditoConfiguraciones_MontosNoNegativos",
                        "([LimiteOverride] IS NULL OR [LimiteOverride] >= 0) AND ([ExcepcionDelta] IS NULL OR [ExcepcionDelta] >= 0)");

                    t.HasCheckConstraint(
                        "CK_ClientesCreditoConfiguraciones_NivelCreditoManual",
                        "[NivelCreditoManual] IS NULL OR ([NivelCreditoManual] >= 0 AND [NivelCreditoManual] <= 5)");
                });
            });

            // =======================
            // ClientePuntajeHistorial
            // =======================
            modelBuilder.Entity<ClientePuntajeHistorial>(entity =>
            {
                entity.ToTable("ClientesPuntajeHistorial");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Puntaje).HasPrecision(5, 2);
                entity.Property(e => e.Origen).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Observacion).HasMaxLength(500);
                entity.Property(e => e.RegistradoPor).HasMaxLength(200);

                entity.HasOne(e => e.Cliente)
                    .WithMany(c => c.PuntajeHistorial)
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => new { e.ClienteId, e.Fecha });
            });

            // =======================
            // PuntajeCreditoLimite
            // =======================
            modelBuilder.Entity<PuntajeCreditoLimite>(entity =>
            {
                entity.ToTable("PuntajeCreditoLimites", t =>
                {
                    t.HasCheckConstraint("CK_PuntajeCreditoLimites_Puntaje", "[Puntaje] >= 0 AND [Puntaje] <= 5");
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.Puntaje)
                    .HasConversion<int>()
                    .IsRequired();

                entity.Property(e => e.LimiteMonto)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true);

                entity.Property(e => e.FechaActualizacion)
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(e => e.UsuarioActualizacion)
                    .HasMaxLength(100);

                entity.HasIndex(e => e.Puntaje)
                    .IsUnique();
            });

            // =======================
            // ConfiguracionCreditoMontoPorPuntaje
            // =======================
            modelBuilder.Entity<ConfiguracionCreditoMontoPorPuntaje>(entity =>
            {
                entity.ToTable("ConfiguracionCreditoMontosPorPuntaje", t =>
                {
                    t.HasCheckConstraint("CK_ConfCreditoMontoPorPuntaje_Puntaje", "[Puntaje] >= 0 AND [Puntaje] <= 10");
                    t.HasCheckConstraint("CK_ConfCreditoMontoPorPuntaje_Monto", "[MontoMaximoFinanciable] >= 0");
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.Puntaje)
                    .IsRequired();

                entity.Property(e => e.MontoMaximoFinanciable)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true);

                entity.Property(e => e.FechaActualizacion)
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(e => e.UsuarioActualizacion)
                    .HasMaxLength(100);

                entity.HasIndex(e => e.Puntaje)
                    .IsUnique();
            });

            // =======================
            // ConfiguracionCreditoPersonalCuota
            // =======================
            modelBuilder.Entity<ConfiguracionCreditoPersonalCuota>(entity =>
            {
                entity.ToTable("ConfiguracionCreditoPersonalCuotas", t =>
                {
                    t.HasCheckConstraint("CK_ConfCreditoPersonalCuota_Cuotas", "[CantidadCuotas] >= 1 AND [CantidadCuotas] <= 120");
                    t.HasCheckConstraint("CK_ConfCreditoPersonalCuota_Tasa", "[TasaMensual] >= 0");
                    // Fase 4.7: condiciones de los créditos en dólares del plan (independientes de las de pesos).
                    t.HasCheckConstraint("CK_ConfCreditoPersonalCuota_CondicionesUsd",
                        "([TasaMensualUsd] IS NULL OR [TasaMensualUsd] >= 0) AND ([GastosAdministrativosDolares] IS NULL OR [GastosAdministrativosDolares] >= 0)");
                });

                entity.HasKey(e => e.Id);
                entity.Property(e => e.TasaMensualUsd).HasPrecision(8, 4);
                entity.Property(e => e.GastosAdministrativosDolares).HasPrecision(18, 2);

                entity.Property(e => e.CantidadCuotas)
                    .IsRequired();

                // Nullable: null = configuracion invalida (plan activo sin porcentaje explicito),
                // NUNCA "hereda". Sin HasDefaultValue para que un insert con null persista NULL
                // y no el default 0 (0 % explicito, valido y distinto de "no configurado").
                entity.Property(e => e.TasaMensual)
                    .HasPrecision(8, 4);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true);

                entity.Property(e => e.FechaActualizacion)
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(e => e.UsuarioActualizacion)
                    .HasMaxLength(100);

                entity.HasIndex(e => e.CantidadCuotas)
                    .IsUnique();
            });

            // =======================
            // ConfiguracionCreditoPersonalCuotaSinRecargo (CSR-ML2)
            // =======================
            modelBuilder.Entity<ConfiguracionCreditoPersonalCuotaSinRecargo>(entity =>
            {
                entity.ToTable("ConfiguracionCreditoPersonalCuotasSinRecargo", t =>
                {
                    t.HasCheckConstraint(
                        "CK_ConfCreditoPersonalCuotaSinRecargo_NumeroCuota",
                        "[NumeroCuota] >= 1 AND [NumeroCuota] <= 120");
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.NumeroCuota)
                    .IsRequired();

                entity.HasOne(e => e.ConfiguracionCreditoPersonalCuota)
                    .WithMany(c => c.CuotasSinRecargo)
                    .HasForeignKey(e => e.ConfiguracionCreditoPersonalCuotaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ConfiguracionCreditoPersonalCuotaId, e.NumeroCuota })
                    .IsUnique()
                    .HasDatabaseName("UX_ConfCreditoPersonalCuotaSinRecargo_PlanNumero");
            });

            // =======================
            // ProductoCreditoPersonalCuota
            // =======================
            modelBuilder.Entity<ProductoCreditoPersonalCuota>(entity =>
            {
                entity.ToTable("ProductoCreditoPersonalCuotas", t =>
                {
                    t.HasCheckConstraint("CK_ProductoCreditoPersonalCuota_Cuotas", "[CantidadCuotas] >= 1 AND [CantidadCuotas] <= 120");
                    t.HasCheckConstraint("CK_ProductoCreditoPersonalCuota_Tasa", "[TasaMensual] >= 0");
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.CantidadCuotas)
                    .IsRequired();

                // LEGACY sin autoridad de porcentaje (ML2.1/ML3): este campo nunca resuelve el %
                // de una venta, solo decide que esta cantidad esta disponible para el producto.
                // Sin HasDefaultValue para que un insert con null persista NULL (no configurado)
                // y no el default 0 (0 % explicito).
                entity.Property(e => e.TasaMensual)
                    .HasPrecision(8, 4);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true);

                entity.Property(e => e.FechaActualizacion)
                    .HasDefaultValueSql("GETUTCDATE()");

                entity.Property(e => e.UsuarioActualizacion)
                    .HasMaxLength(100);

                entity.HasOne(e => e.Producto)
                    .WithMany(p => p.CreditoPersonalCuotas)
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ProductoId, e.CantidadCuotas })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoCreditoPersonalCuotas_ProductoCuotas");
            });

            // =======================
            // Credito (IMPORTANTE: sin QueryFilter para evitar warnings con entidades dependientes)
            // =======================
            modelBuilder.Entity<Credito>(entity =>
            {
                entity.HasIndex(e => e.Numero)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasOne(e => e.Cliente)
                    .WithMany(c => c.Creditos)
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.PerfilCreditoAplicado)
                    .WithMany()
                    .HasForeignKey(e => e.PerfilCreditoAplicadoId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.Property(e => e.MontoSolicitado).HasPrecision(18, 2);
                entity.Property(e => e.MontoAprobado).HasPrecision(18, 2);
                entity.Property(e => e.TasaInteres).HasPrecision(5, 2);
                entity.Property(e => e.MontoCuota).HasPrecision(18, 2);
                entity.Property(e => e.PuntajeRiesgoInicial).HasPrecision(5, 2);

                entity.Property(e => e.CFTEA).HasPrecision(5, 2);
                entity.Property(e => e.TotalAPagar).HasPrecision(18, 2);
                entity.Property(e => e.SaldoPendiente).HasPrecision(18, 2);

                entity.Property(e => e.GastosAdministrativos).HasPrecision(18, 2);
                entity.Property(e => e.TasaInteresAplicada).HasPrecision(8, 4);
                entity.Property(e => e.AnticipoPreseleccionado).HasPrecision(18, 2);

                // Dolarización fase 4 (aditivo; el valor por defecto 0 = pesos fijos conserva el comportamiento actual).
                entity.Property(e => e.Modalidad).HasDefaultValue(TheBuryProject.Models.Enums.ModalidadCredito.PesosFijos);
                entity.Property(e => e.MontoFinanciadoUsd).HasPrecision(18, 2);
                entity.Property(e => e.SaldoPendienteUsd).HasPrecision(18, 2);
                entity.Property(e => e.GastosAdministrativosUsd).HasPrecision(18, 2);
                entity.Property(e => e.TipoCambioOrigen).HasPrecision(18, 4);
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_Creditos_Modalidad_Dolares",
                    "([Modalidad] = 0 AND [MontoFinanciadoUsd] IS NULL AND [TipoCambioOrigen] IS NULL AND [SaldoPendienteUsd] IS NULL) " +
                    "OR ([Modalidad] = 1 AND [MontoFinanciadoUsd] IS NOT NULL AND [MontoFinanciadoUsd] > 0 " +
                    "AND [TipoCambioOrigen] IS NOT NULL AND [TipoCambioOrigen] > 0)"));

                // Fase 4.9 (D49-P1): anticipo de una venta pactada en USD. Todo o nada; los billetes, si los hay, son el anticipo exacto.
                entity.Property(e => e.AnticipoPactoUsd).HasPrecision(18, 2);
                entity.Property(e => e.AnticipoBilletePactoUsd).HasPrecision(18, 2);
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_Creditos_AnticipoPactoUsd",
                    "([AnticipoPactoUsd] IS NULL AND [AnticipoBilletePactoUsd] IS NULL AND [CotizacionPactoVentaId] IS NULL) " +
                    "OR ([AnticipoPactoUsd] IS NOT NULL AND [AnticipoPactoUsd] >= 0 AND [CotizacionPactoVentaId] IS NOT NULL " +
                    "AND ([AnticipoBilletePactoUsd] IS NULL OR ([AnticipoBilletePactoUsd] > 0 AND [AnticipoBilletePactoUsd] = [AnticipoPactoUsd])))"));
                entity.HasOne<DolarCotizacion>()
                    .WithMany()
                    .HasForeignKey(e => e.CotizacionPactoVentaId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Fase 4.9 (C-15 ajustada): la autorización de un crédito en dólares se registra completa o no se registra; solo en dólares.
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_Creditos_AutorizacionDolaresCompleta",
                    "([AutorizacionDolaresPor] IS NULL AND [AutorizacionDolaresUserId] IS NULL AND [AutorizacionDolaresUtc] IS NULL " +
                    "AND [AutorizacionDolaresHuella] IS NULL) " +
                    "OR ([Modalidad] = 1 AND [AutorizacionDolaresPor] IS NOT NULL AND [AutorizacionDolaresUserId] IS NOT NULL " +
                    "AND [AutorizacionDolaresUtc] IS NOT NULL AND [AutorizacionDolaresHuella] IS NOT NULL)"));

                entity.HasOne(e => e.Garante)
                    .WithMany()
                    .HasForeignKey(e => e.GaranteId)
                    .OnDelete(DeleteBehavior.Restrict);

                // SIN: entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // Garante
            // =======================
            modelBuilder.Entity<Garante>(entity =>
            {
                entity.HasOne(e => e.Cliente)
                    .WithMany(c => c.ComoGarante)
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.GaranteCliente)
                    .WithMany()
                    .HasForeignKey(e => e.GaranteClienteId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // DocumentoCliente
            // =======================
            modelBuilder.Entity<DocumentoCliente>(entity =>
            {
                entity.HasOne(e => e.Cliente)
                    .WithMany(c => c.Documentos)
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.FechaSubida);
                entity.HasIndex(e => e.FechaVencimiento);
                entity.HasIndex(e => e.TipoDocumento);
            });

            // =======================
            // ClienteReferencia (D-02: informativa, no afecta crédito)
            // =======================
            modelBuilder.Entity<ClienteReferencia>(entity =>
            {
                entity.HasOne(e => e.Cliente)
                    .WithMany(c => c.Referencias)
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ClienteId, e.IsDeleted });
                entity.HasIndex(e => new { e.ClienteId, e.Tipo, e.TelefonoNormalizado });
            });

            // =======================
            // Cuentas por pagar (D-03: libro administrativo; sin Caja, stock, costo ni IVA calculado)
            // =======================
            modelBuilder.Entity<ComprobanteProveedor>(entity =>
            {
                entity.Property(e => e.ImporteNeto).HasPrecision(18, 2);
                entity.Property(e => e.ImporteIva).HasPrecision(18, 2);
                entity.Property(e => e.ImporteTotal).HasPrecision(18, 2);
                entity.Property(e => e.SaldoPendiente).HasPrecision(18, 2);

                entity.HasOne(e => e.Proveedor).WithMany().HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.OrdenCompra).WithMany().HasForeignKey(e => e.OrdenCompraId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Unicidad (proveedor, tipo, número) entre los NO anulados: un comprobante anulado libera el número.
                entity.HasIndex(e => new { e.ProveedorId, e.Tipo, e.NumeroComprobante })
                    .IsUnique()
                    .HasFilter("Estado <> 4");
                entity.HasIndex(e => new { e.ProveedorId, e.Estado });
                entity.HasIndex(e => e.FechaVencimiento);
                entity.HasIndex(e => e.OrdenCompraId);
            });

            modelBuilder.Entity<PagoProveedor>(entity =>
            {
                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasOne(e => e.Proveedor).WithMany().HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Cheque).WithMany().HasForeignKey(e => e.ChequeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ProveedorId, e.Fecha });
                entity.HasIndex(e => new { e.ProveedorId, e.ClaveIdempotencia })
                    .IsUnique()
                    .HasFilter("ClaveIdempotencia IS NOT NULL");

                entity.HasOne(e => e.OrigenFondos).WithMany().HasForeignKey(e => e.OrigenFondosId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.OrigenFondosId);

                // Un cheque físico respalda un ÚNICO pago vigente (anular el pago lo libera). La unicidad frente a los anticipos
                // se controla en el servicio bajo el lock del proveedor (un cheque pertenece a un solo proveedor).
                entity.HasIndex(e => e.ChequeId)
                    .IsUnique()
                    .HasDatabaseName("IX_PagosProveedor_ChequeId_Vigente")
                    .HasFilter("[ChequeId] IS NOT NULL AND [Anulado] = 0 AND [IsDeleted] = 0");
            });

            modelBuilder.Entity<OrigenFondos>(entity =>
            {
                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasDatabaseName("IX_OrigenesFondos_Codigo_Activo")
                    .HasFilter("[IsDeleted] = 0");
                entity.HasIndex(e => new { e.Activo, e.Orden });
            });

            modelBuilder.Entity<AnticipoProveedor>(entity =>
            {
                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasOne(e => e.Proveedor).WithMany().HasForeignKey(e => e.ProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.OrigenFondos).WithMany().HasForeignKey(e => e.OrigenFondosId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Cheque).WithMany().HasForeignKey(e => e.ChequeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ProveedorId, e.Fecha });
                entity.HasIndex(e => e.OrigenFondosId);
                entity.HasIndex(e => new { e.ProveedorId, e.ClaveIdempotencia })
                    .IsUnique()
                    .HasFilter("ClaveIdempotencia IS NOT NULL");
                entity.HasIndex(e => e.ChequeId)
                    .IsUnique()
                    .HasDatabaseName("IX_AnticiposProveedor_ChequeId_Vigente")
                    .HasFilter("[ChequeId] IS NOT NULL AND [Anulado] = 0 AND [IsDeleted] = 0");
            });

            modelBuilder.Entity<AnticipoAplicacion>(entity =>
            {
                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasOne(e => e.Anticipo).WithMany(a => a.Aplicaciones).HasForeignKey(e => e.AnticipoProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Comprobante).WithMany(c => c.AplicacionesAnticipo).HasForeignKey(e => e.ComprobanteProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.AnticipoProveedorId, e.ClaveIdempotencia });
                entity.HasIndex(e => e.ComprobanteProveedorId);
            });

            modelBuilder.Entity<PagoProveedorImputacion>(entity =>
            {
                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasOne(e => e.Pago).WithMany(p => p.Imputaciones).HasForeignKey(e => e.PagoProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Comprobante).WithMany(c => c.ImputacionesPago).HasForeignKey(e => e.ComprobanteProveedorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.PagoProveedorId);
                entity.HasIndex(e => e.ComprobanteProveedorId);
            });

            modelBuilder.Entity<ImputacionNotaCredito>(entity =>
            {
                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasOne(e => e.NotaCredito).WithMany(c => c.ImputacionesEmitidas).HasForeignKey(e => e.NotaCreditoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Comprobante).WithMany(c => c.ImputacionesRecibidas).HasForeignKey(e => e.ComprobanteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.NotaCreditoId, e.ClaveIdempotencia });
                entity.HasIndex(e => e.ComprobanteId);
            });

            // =======================
            // Cuota
            // =======================
            modelBuilder.Entity<Cuota>(entity =>
            {
                entity.HasOne(e => e.Credito)
                    .WithMany(c => c.Cuotas)
                    .HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CreditoId, e.NumeroCuota }).IsUnique();

                entity.Property(e => e.MontoCapital).HasPrecision(18, 2);
                entity.Property(e => e.MontoInteres).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotal).HasPrecision(18, 2);
                entity.Property(e => e.MontoPagado).HasPrecision(18, 2);
                entity.Property(e => e.MontoPunitorio).HasPrecision(18, 2);
                entity.Property(e => e.RecargoMedioPago).HasPrecision(18, 2);

                // Dolarización fase 4: importes en USD (NULL en créditos en pesos).
                entity.Property(e => e.MontoCapitalUsd).HasPrecision(18, 2);
                entity.Property(e => e.MontoInteresUsd).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotalUsd).HasPrecision(18, 2);
                entity.Property(e => e.MontoPagadoUsd).HasPrecision(18, 2);
                entity.Property(e => e.MontoPunitorioUsd).HasPrecision(18, 2);
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_Cuotas_Usd_Coherente",
                    "([MontoCapitalUsd] IS NULL AND [MontoInteresUsd] IS NULL AND [MontoTotalUsd] IS NULL AND [MontoPagadoUsd] IS NULL AND [MontoPunitorioUsd] IS NULL) " +
                    "OR ([MontoCapitalUsd] IS NOT NULL AND [MontoInteresUsd] IS NOT NULL AND [MontoTotalUsd] IS NOT NULL AND [MontoPagadoUsd] IS NOT NULL " +
                    "AND [MontoTotalUsd] = [MontoCapitalUsd] + [MontoInteresUsd] + COALESCE([MontoGastosUsd], 0) AND ([MontoGastosUsd] IS NULL OR [MontoGastosUsd] >= 0) " +
                    "AND [MontoPagadoUsd] >= 0 AND [MontoPagadoUsd] <= [MontoTotalUsd])"));
                entity.Property(e => e.MontoGastosUsd).HasPrecision(18, 2);
            });

            // =======================
            // PagoCuota (ledger de pagos por cuota, PUN-ML2)
            // =======================
            modelBuilder.Entity<PagoCuota>(entity =>
            {
                entity.ToTable("PagosCuota");

                // Dolarización fase 4: datos del cobro en dólares (NULL en pesos).
                entity.Property(e => e.TipoCambioCobro).HasPrecision(18, 4);
                entity.Property(e => e.ImporteUsdAcreditado).HasPrecision(18, 2);
                entity.Property(e => e.ImporteAplicadoCuotaUsd).HasPrecision(18, 2);
                entity.Property(e => e.ImporteAplicadoPunitorioUsd).HasPrecision(18, 2);
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_PagosCuota_Usd_Coherente",
                    "([TipoCambioCobro] IS NULL AND [ImporteUsdAcreditado] IS NULL) " +
                    "OR ([TipoCambioCobro] IS NOT NULL AND [TipoCambioCobro] > 0 " +
                    "AND [ImporteUsdAcreditado] IS NOT NULL AND [ImporteUsdAcreditado] > 0)"));
                // Fase 4.7: deuda, ajuste del medio de pago y dinero cobrado por separado; lo cobrado es siempre deuda + ajuste.
                entity.Property(e => e.PorcentajeAjusteMedioPago).HasPrecision(8, 4);
                entity.Property(e => e.ImporteAjusteMedioPago).HasPrecision(18, 2);
                entity.Property(e => e.ImporteCobrado).HasPrecision(18, 2);
                entity.Property(e => e.ImporteCuotaAOrigen).HasPrecision(18, 2);
                entity.Property(e => e.DiferenciaCambio).HasPrecision(18, 2);
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_PagosCuota_Complementos_Usd",
                    "([ImporteCobrado] IS NULL AND [ImporteAjusteMedioPago] IS NULL AND [DiferenciaCambio] IS NULL) " +
                    "OR ([TipoCambioCobro] IS NOT NULL AND [ImporteCobrado] IS NOT NULL AND [ImporteCobrado] >= 0 " +
                    "AND [ImporteCobrado] = [ImporteTotal] + COALESCE([ImporteAjusteMedioPago], 0))"));

                entity.HasOne(e => e.Cuota)
                    .WithMany(c => c.Pagos)
                    .HasForeignKey(e => e.CuotaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.MovimientoCaja)
                    .WithMany()
                    .HasForeignKey(e => e.MovimientoCajaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.PagoCuotaOrigen)
                    .WithMany()
                    .HasForeignKey(e => e.PagoCuotaOrigenId)
                    .OnDelete(DeleteBehavior.Restrict);

                // PUN-ML6: vínculo entre el pago y la aplicación de punitorio que cobró (si cobró
                // alguna). Restrict, igual que el resto de las FK de este ledger: nunca se borra en
                // cascada un PunitorioAplicado con pagos atribuidos.
                entity.HasOne(e => e.PunitorioAplicado)
                    .WithMany()
                    .HasForeignKey(e => e.PunitorioAplicadoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.PunitorioAplicadoId);

                entity.Property(e => e.ImporteTotal).HasPrecision(18, 2);
                entity.Property(e => e.ImporteAplicadoCuota).HasPrecision(18, 2);
                entity.Property(e => e.ImporteAplicadoPunitorio).HasPrecision(18, 2);

                entity.HasIndex(e => e.CuotaId);
                entity.HasIndex(e => e.FechaPagoComercial);

                // Garantía persistente contra duplicados: cada MovimientoCaja se liga como máximo
                // a una fila del ledger, tanto para pagos nuevos como para el backfill (evita
                // reimportar el mismo movimiento dos veces sin depender solo de un AnyAsync previo).
                entity.HasIndex(e => e.MovimientoCajaId)
                    .IsUnique()
                    .HasFilter("[MovimientoCajaId] IS NOT NULL");
            });

            // =======================
            // ConfiguracionPunitorio (configuración versionada de punitorios, PUN-ML3)
            // =======================
            modelBuilder.Entity<ConfiguracionPunitorio>(entity =>
            {
                entity.ToTable("ConfiguracionesPunitorio");

                entity.Property(e => e.Porcentaje).HasPrecision(8, 4);
                entity.Property(e => e.Moneda).HasDefaultValue(TheBuryProject.Models.Enums.ModalidadCredito.PesosFijos);

                // Append-only: como máximo una versión por fecha de vigencia y moneda (fase 4.7: cada moneda tiene su cadena). La comprobación de
                // "vigencia estrictamente posterior a la última existente" vive en el servicio
                // (ConfiguracionPunitorioService); este índice es la garantía de última línea
                // contra una carrera concurrente entre dos altas simultáneas.
                entity.HasIndex(e => new { e.Moneda, e.VigenteDesde })
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                // Soporte para ObtenerVigenteAsync: última fila con VigenteDesde <= fecha.
                entity.HasIndex(e => new { e.VigenteDesde, e.Activa });
            });

            // =======================
            // PunitorioAplicado (aplicación autorizada y auditable de punitorio, PUN-ML5)
            // =======================
            modelBuilder.Entity<PunitorioAplicado>(entity =>
            {
                entity.ToTable("PunitoriosAplicados");

                entity.HasOne(e => e.Cuota)
                    .WithMany()
                    .HasForeignKey(e => e.CuotaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.ConfiguracionPunitorio)
                    .WithMany()
                    .HasForeignKey(e => e.ConfiguracionPunitorioId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.SaldoBase).HasPrecision(18, 2);
                entity.Property(e => e.Importe).HasPrecision(18, 2);
                entity.Property(e => e.Moneda).HasDefaultValue(TheBuryProject.Models.Enums.ModalidadCredito.PesosFijos);
                entity.Property(e => e.Porcentaje).HasPrecision(8, 4);

                // Modelo A: como máximo una aplicación activa (Estado = Aplicado = 1) por cuota.
                // Garantía de última línea contra una carrera concurrente entre dos aplicaciones
                // simultáneas; la verificación previa vive en PunitorioService.AplicarAsync.
                entity.HasIndex(e => e.CuotaId)
                    .IsUnique()
                    .HasFilter("[Estado] = 1")
                    .HasDatabaseName("IX_PunitoriosAplicados_CuotaId_UnaActivaPorCuota");
            });

            // =======================
            // ComprobanteDiferenciaCambio (fase 4.7, C-13 B): vinculación MANUAL de comprobantes con una diferencia de cambio
            // =======================
            // PreferenciaMonedaUsuario (fase 4.8): moneda de VISUALIZACIÓN de cada usuario. Sin uso desde el 2026-12-29 (selector retirado);
            // la tabla se conserva hasta una migración autorizada.
            modelBuilder.Entity<PreferenciaMonedaUsuario>(entity =>
            {
                entity.ToTable("PreferenciasMonedaUsuario", t => t.HasCheckConstraint(
                    "CK_PreferenciasMonedaUsuario_Moneda", "[MonedaVisualizacion] IN (0, 1)"));
                entity.HasKey(e => e.UsuarioId);
                entity.Property(e => e.UsuarioId).HasMaxLength(450);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ComprobanteDiferenciaCambio>(entity =>
            {
                entity.ToTable("ComprobantesDiferenciaCambio", t => t.HasCheckConstraint(
                    "CK_ComprobantesDiferenciaCambio_Importe", "[Importe] IS NULL OR [Importe] >= 0"));
                entity.Property(e => e.Numero).HasMaxLength(60).IsRequired();
                entity.Property(e => e.Observaciones).HasMaxLength(500);
                entity.Property(e => e.Importe).HasPrecision(18, 2);
                entity.HasOne(e => e.PagoCuota)
                    .WithMany()
                    .HasForeignKey(e => e.PagoCuotaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.PagoCuotaId);
            });

            // =======================
            // Venta
            // =======================
            modelBuilder.Entity<Venta>(entity =>
            {
                entity.ToTable("Ventas", t =>
                {
                    // Fase 4.9 (VP-02): el pacto en USD solo existe en ventas en USD, completo (valor + registro) y positivo.
                    t.HasCheckConstraint("CK_Ventas_MonedaComercial", "[MonedaComercial] IN (0, 1)");
                    t.HasCheckConstraint("CK_Ventas_PactoSoloUsd",
                        "[MonedaComercial] = 1 OR ([TotalPactadoUsd] IS NULL AND [CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL)");
                    t.HasCheckConstraint("CK_Ventas_PactoUsdCompleto",
                        "([CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL) OR ([CotizacionPactada] IS NOT NULL AND [CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL)");
                    t.HasCheckConstraint("CK_Ventas_TotalPactadoUsd", "[TotalPactadoUsd] IS NULL OR [TotalPactadoUsd] > 0");
                });
                entity.Property(e => e.MonedaComercial).HasDefaultValue(TheBuryProject.Models.Enums.CodigoMoneda.ARS);
                entity.Property(e => e.TotalPactadoUsd).HasPrecision(18, 2);
                entity.Property(e => e.CotizacionPactada).HasPrecision(18, 4);
                entity.Property(e => e.CotizacionPactadaFuente).HasMaxLength(80);
                entity.HasOne<DolarCotizacion>()
                    .WithMany()
                    .HasForeignKey(e => e.CotizacionPactadaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasKey(e => e.Id);

                // FIN-S-018: garantía persistente contra duplicar la venta por reintento/doble envío.
                entity.HasIndex(e => e.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL");
                // Fase 4.9: un envío de «Confirmar (y facturar)» confirma a lo sumo una venta, una vez.
                entity.HasIndex(e => e.ClaveConfirmacion)
                    .IsUnique()
                    .HasFilter("[ClaveConfirmacion] IS NOT NULL");
                entity.Property(e => e.IdempotencyHuella).HasMaxLength(64);
                entity.Property(e => e.NumeroOrigen).HasMaxLength(20);
                // P-02 / P5: versión de criterio fiscal; default 1 = reglas vigentes al 2026-11-12 (backfill de lo existente).
                entity.Property(e => e.CriterioFiscalVersion).HasDefaultValue(1);
                entity.Property(e => e.AlicuotaServiciosSnapshot).HasColumnType("decimal(5,2)");

                entity.HasOne(e => e.NotaCredito)
                    .WithMany()
                    .HasForeignKey(e => e.NotaCreditoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.NotaCreditoId);

                entity.Property(e => e.Numero)
                    .IsRequired()
                    .HasMaxLength(20);

                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.Descuento).HasPrecision(18, 2);
                entity.Property(e => e.IVA).HasPrecision(18, 2);
                entity.Property(e => e.Total).HasPrecision(18, 2);
                entity.Property(e => e.LimiteAplicado).HasPrecision(18, 2);
                entity.Property(e => e.PuntajeAlMomento).HasPrecision(5, 2);
                entity.Property(e => e.OverrideAlMomento).HasPrecision(18, 2);
                entity.Property(e => e.ExcepcionAlMomento).HasPrecision(18, 2);
                entity.Property(e => e.VendedorUserId).HasMaxLength(450);

                entity.HasIndex(e => e.Numero).IsUnique();
                entity.HasIndex(e => e.FechaVenta);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.AperturaCajaId);
                entity.HasIndex(e => e.VendedorUserId);
                entity.HasIndex(e => e.PresetIdAlMomento);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Credito)
                    .WithMany()
                    .HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired(false);

                entity.HasOne<PuntajeCreditoLimite>()
                    .WithMany()
                    .HasForeignKey(e => e.PresetIdAlMomento)
                    .OnDelete(DeleteBehavior.SetNull)
                    .IsRequired(false);

                entity.HasOne(e => e.AperturaCaja)
                    .WithMany()
                    .HasForeignKey(e => e.AperturaCajaId)
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired(false);

                entity.HasOne(e => e.VendedorUser)
                    .WithMany()
                    .HasForeignKey(e => e.VendedorUserId)
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired(false);

                entity.HasMany(e => e.Detalles)
                    .WithOne(d => d.Venta)
                    .HasForeignKey(d => d.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.Facturas)
                    .WithOne(f => f.Venta)
                    .HasForeignKey(f => f.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.CotizacionOrigen)
                    .WithMany()
                    .HasForeignKey(e => e.CotizacionOrigenId)
                    .OnDelete(DeleteBehavior.SetNull)
                    .IsRequired(false);

                entity.HasIndex(e => e.CotizacionOrigenId)
                    .HasDatabaseName("IX_Ventas_CotizacionOrigenId");
            });

            // =======================
            // VentaDetalle
            // =======================
            modelBuilder.Entity<VentaDetalle>(entity =>
            {
                entity.ToTable("VentaDetalles");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.PrecioUnitario).HasPrecision(18, 2);
                entity.Property(e => e.Descuento).HasPrecision(18, 2);
                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.ArmadoPrecioUnitario).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.ArmadoSubtotal).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.ArmadoCostoUnitarioEstandar).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.EntregaCajaCerrada).HasDefaultValue(false);
                entity.Property(e => e.EnviarADomicilio).HasDefaultValue(true).HasSentinel(true);
                entity.Property(e => e.PorcentajeIVA)
                    .HasPrecision(5, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.AlicuotaIVANombre)
                    .HasMaxLength(100);
                entity.Property(e => e.PrecioUnitarioNeto)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.IVAUnitario)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.SubtotalNeto)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.SubtotalIVA)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.DescuentoGeneralProrrateado)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.SubtotalFinalNeto)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.SubtotalFinalIVA)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.SubtotalFinal)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.CostoUnitarioAlMomento)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.CostoTotalAlMomento)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.ComisionPorcentajeAplicada)
                    .HasPrecision(5, 2)
                    .HasDefaultValue(0m);
                entity.Property(e => e.ComisionMonto)
                    .HasPrecision(18, 2)
                    .HasDefaultValue(0m);

                // Forma de pago por ítem (Fase 16.2 — nullable, sin default)
                entity.Property(e => e.PorcentajeAjustePlanAplicado).HasPrecision(5, 2);
                entity.Property(e => e.MontoAjustePlanAplicado).HasPrecision(18, 2);

                entity.HasIndex(e => e.ProductoCondicionPagoPlanId)
                    .HasDatabaseName("IX_VentaDetalles_ProductoCondicionPagoPlanId");

                entity.HasOne(e => e.Venta)
                    .WithMany(v => v.Detalles)
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.ProductoCondicionPagoPlan)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoCondicionPagoPlanId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);

                // Trazabilidad individual (Fase 8.2.E)
                entity.HasOne(e => e.ProductoUnidad)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoUnidadId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.ProductoUnidadId)
                    .IsUnique()
                    .HasDatabaseName("UX_VentaDetalles_ProductoUnidadId")
                    .HasFilter("[IsDeleted] = 0 AND [ProductoUnidadId] IS NOT NULL");
            });

            // =======================
            // Cotizaciones
            // =======================
            modelBuilder.Entity<Cotizacion>(entity =>
            {
                // Fase 4.9: mismo contrato que el pacto de la venta (solo en USD, completo y positivo).
                entity.ToTable("Cotizaciones", t =>
                {
                    t.HasCheckConstraint("CK_Cotizaciones_MonedaComercial", "[MonedaComercial] IN (0, 1)");
                    t.HasCheckConstraint("CK_Cotizaciones_PactoSoloUsd",
                        "[MonedaComercial] = 1 OR ([TotalPactadoUsd] IS NULL AND [CotizacionPactada] IS NULL AND [CotizacionPactadaId] IS NULL)");
                    t.HasCheckConstraint("CK_Cotizaciones_PactoUsdCompleto",
                        "[MonedaComercial] = 0 OR ([CotizacionPactada] IS NOT NULL AND [CotizacionPactada] > 0 AND [CotizacionPactadaId] IS NOT NULL " +
                        "AND [TotalPactadoUsd] IS NOT NULL AND [TotalPactadoUsd] > 0)");
                });
                entity.Property(e => e.MonedaComercial).HasDefaultValue(TheBuryProject.Models.Enums.CodigoMoneda.ARS);
                entity.Property(e => e.TotalPactadoUsd).HasPrecision(18, 2);
                entity.Property(e => e.CotizacionPactada).HasPrecision(18, 4);
                entity.Property(e => e.CotizacionPactadaFuente).HasMaxLength(80);
                entity.HasOne<DolarCotizacion>()
                    .WithMany()
                    .HasForeignKey(e => e.CotizacionPactadaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Numero).IsRequired().HasMaxLength(50);
                entity.Property(e => e.NombreClienteLibre).HasMaxLength(200);
                entity.Property(e => e.TelefonoClienteLibre).HasMaxLength(30);
                entity.Property(e => e.Observaciones).HasMaxLength(1000);
                entity.Property(e => e.PlanSeleccionado).HasMaxLength(200);

                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.DescuentoTotal).HasPrecision(18, 2);
                entity.Property(e => e.TotalBase).HasPrecision(18, 2);
                entity.Property(e => e.TotalSeleccionado).HasPrecision(18, 2);
                entity.Property(e => e.ValorCuotaSeleccionada).HasPrecision(18, 2);
                entity.Property(e => e.Anticipo).HasPrecision(18, 2);
                entity.Property(e => e.CostoEnvio).HasPrecision(18, 2);
                entity.Property(e => e.ImporteArmados).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.EnvioIncluidoEnTotal).HasDefaultValue(false);

                entity.HasIndex(e => e.Numero)
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0");
                entity.HasIndex(e => e.Fecha);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.Estado);
                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasMany(e => e.Detalles)
                    .WithOne(e => e.Cotizacion)
                    .HasForeignKey(e => e.CotizacionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.OpcionesPago)
                    .WithOne(e => e.Cotizacion)
                    .HasForeignKey(e => e.CotizacionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CotizacionDetalle>(entity =>
            {
                entity.ToTable("CotizacionDetalles");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CodigoProductoSnapshot).IsRequired().HasMaxLength(50);
                entity.Property(e => e.NombreProductoSnapshot).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Cantidad).HasPrecision(18, 2);
                entity.Property(e => e.PrecioUnitarioSnapshot).HasPrecision(18, 2);
                entity.Property(e => e.PrecioUnitarioPactadoUsd).HasPrecision(18, 2);
                entity.ToTable("CotizacionDetalles", t => t.HasCheckConstraint("CK_CotizacionDetalles_PrecioPactadoUsd",
                    "[PrecioUnitarioPactadoUsd] IS NULL OR [PrecioUnitarioPactadoUsd] >= 0"));
                entity.Property(e => e.DescuentoPorcentajeSnapshot).HasPrecision(5, 2);
                entity.Property(e => e.DescuentoImporteSnapshot).HasPrecision(18, 2);
                entity.Property(e => e.Subtotal).HasPrecision(18, 2);
                entity.Property(e => e.EntregaCajaCerrada).HasDefaultValue(false);
                entity.Property(e => e.ArmadoPrecioUnitario).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.Property(e => e.ArmadoSubtotal).HasPrecision(18, 2).HasDefaultValue(0m);

                entity.HasIndex(e => e.CotizacionId);
                entity.HasIndex(e => e.ProductoId);
                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Sólo una referencia informativa (nunca la reserva): a diferencia de VentaDetalle,
                // acá no hay índice único — una unidad EnStock puede figurar en varias cotizaciones
                // abiertas a la vez; la disponibilidad real se revalida recién al convertir a Venta.
                entity.HasOne(e => e.ProductoUnidad)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoUnidadId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CotizacionPagoSimulado>(entity =>
            {
                entity.ToTable("CotizacionPagosSimulados");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NombreMedioPago).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Plan).HasMaxLength(200);
                entity.Property(e => e.AdvertenciasJson)
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.RecargoPorcentaje).HasPrecision(8, 4);
                entity.Property(e => e.DescuentoPorcentaje).HasPrecision(8, 4);
                entity.Property(e => e.InteresPorcentaje).HasPrecision(8, 4);
                entity.Property(e => e.TasaMensual).HasPrecision(8, 4);
                entity.Property(e => e.CostoFinancieroTotal).HasPrecision(18, 2);
                entity.Property(e => e.Total).HasPrecision(18, 2);
                entity.Property(e => e.ValorCuota).HasPrecision(18, 2);

                entity.HasIndex(e => e.CotizacionId);
                entity.HasIndex(e => e.MedioPago);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // Factura
            // =======================
            modelBuilder.Entity<Factura>(entity =>
            {
                entity.ToTable("Facturas", t =>
                    // Fase 4.9 (VP-05): la cotización de facturación, si existe, es completa y positiva.
                    t.HasCheckConstraint("CK_Facturas_CotizacionFactura",
                        "([CotizacionFactura] IS NULL AND [CotizacionFacturaId] IS NULL) OR ([CotizacionFactura] > 0 AND [CotizacionFacturaId] IS NOT NULL)"));
                entity.HasKey(e => e.Id);
                entity.HasOne<DolarCotizacion>()
                    .WithMany()
                    .HasForeignKey(e => e.CotizacionFacturaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.Numero)
                    .IsRequired()
                    .HasMaxLength(20);

                entity.HasIndex(e => e.Numero)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasOne(e => e.Venta)
                    .WithMany(v => v.Facturas)
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // PlantillaContratoCredito
            // =======================
            modelBuilder.Entity<PlantillaContratoCredito>(entity =>
            {
                entity.ToTable("PlantillasContratoCredito");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(e => e.NombreVendedor)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.DomicilioVendedor)
                    .IsRequired()
                    .HasMaxLength(300);

                entity.Property(e => e.DniVendedor)
                    .HasMaxLength(20);

                entity.Property(e => e.CuitVendedor)
                    .HasMaxLength(20);

                entity.Property(e => e.CiudadFirma)
                    .IsRequired()
                    .HasMaxLength(120);

                entity.Property(e => e.Jurisdiccion)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.InteresMoraDiarioPorcentaje)
                    .HasPrecision(8, 4);

                entity.Property(e => e.TextoContrato)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.TextoPagare)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.HasIndex(e => e.Activa);
                entity.HasIndex(e => e.VigenteDesde);
                entity.HasIndex(e => e.VigenteHasta);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // ContratoVentaCredito
            // =======================
            modelBuilder.Entity<ContratoVentaCredito>(entity =>
            {
                entity.ToTable("ContratosVentaCredito");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NumeroContrato)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(e => e.NumeroPagare)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(e => e.UsuarioGeneracion)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.RutaArchivo)
                    .HasMaxLength(500);

                entity.Property(e => e.NombreArchivo)
                    .HasMaxLength(200);

                entity.Property(e => e.ContentHash)
                    .HasMaxLength(128);

                entity.Property(e => e.TextoContratoSnapshot)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.TextoPagareSnapshot)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.DatosSnapshotJson)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.HasIndex(e => e.VentaId)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.CreditoId);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.PlantillaContratoCreditoId);
                entity.HasIndex(e => e.NumeroContrato)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.NumeroPagare)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.FechaGeneracionUtc);
                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.Venta)
                    .WithMany()
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Credito)
                    .WithMany()
                    .HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.PlantillaContratoCredito)
                    .WithMany()
                    .HasForeignKey(e => e.PlantillaContratoCreditoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            ConfigurarMotorDocumental(modelBuilder);

            // =======================
            // ConfiguracionPago
            // =======================
            modelBuilder.Entity<ConfiguracionPago>(entity =>
            {
                entity.ToTable("ConfiguracionesPago");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.PorcentajeDescuentoMaximo).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeRecargo).HasPrecision(5, 2);
                
                // Configuración de crédito personal defaults globales
                entity.Property(e => e.TasaInteresMensualCreditoPersonal).HasPrecision(8, 4);
                entity.Property(e => e.GastosAdministrativosDefaultCreditoPersonal).HasPrecision(18, 2);

                entity.HasIndex(e => e.TipoPago).IsUnique();

                entity.HasMany(e => e.ConfiguracionesTarjeta)
                    .WithOne(t => t.ConfiguracionPago)
                    .HasForeignKey(t => t.ConfiguracionPagoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(e => e.PlanesPago)
                    .WithOne(p => p.ConfiguracionPago)
                    .HasForeignKey(p => p.ConfiguracionPagoId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // ConfiguracionPagoPlan
            // =======================
            modelBuilder.Entity<ConfiguracionPagoPlan>(entity =>
            {
                var cuotasCheck = "[CantidadCuotas] >= 1";
                var ajusteCheck = Database.IsSqlServer()
                    ? "[AjustePorcentaje] >= -100.0000 AND [AjustePorcentaje] <= 999.9999"
                    : "CAST([AjustePorcentaje] AS REAL) >= -100.0 AND CAST([AjustePorcentaje] AS REAL) <= 999.9999";

                entity.ToTable("ConfiguracionPagoPlanes", t =>
                {
                    t.HasCheckConstraint("CK_ConfiguracionPagoPlanes_Cuotas", cuotasCheck);
                    t.HasCheckConstraint("CK_ConfiguracionPagoPlanes_Ajuste", ajusteCheck);
                });

                entity.HasKey(e => e.Id);

                entity.Property(e => e.AjustePorcentaje).HasPrecision(8, 4);
                entity.Property(e => e.Etiqueta).HasMaxLength(100);
                entity.Property(e => e.Observaciones).HasMaxLength(500);
                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.ConfiguracionPagoId);
                entity.HasIndex(e => e.ConfiguracionTarjetaId);
                entity.HasIndex(e => new { e.TipoPago, e.Activo, e.Orden });

                entity.HasIndex(e => new { e.ConfiguracionPagoId, e.TipoPago, e.CantidadCuotas })
                    .IsUnique()
                    .HasDatabaseName("UX_ConfiguracionPagoPlanes_General")
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1 AND [ConfiguracionTarjetaId] IS NULL");

                entity.HasIndex(e => new { e.ConfiguracionPagoId, e.TipoPago, e.ConfiguracionTarjetaId, e.CantidadCuotas })
                    .IsUnique()
                    .HasDatabaseName("UX_ConfiguracionPagoPlanes_Tarjeta")
                    .HasFilter("[IsDeleted] = 0 AND [Activo] = 1 AND [ConfiguracionTarjetaId] IS NOT NULL");

                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.ConfiguracionTarjeta)
                    .WithMany(t => t.PlanesPago)
                    .HasForeignKey(e => e.ConfiguracionTarjetaId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // PerfilCredito
            modelBuilder.Entity<PerfilCredito>(entity =>
            {
                entity.ToTable("PerfilesCredito");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.TasaMensual).HasPrecision(8, 4);
                entity.Property(e => e.GastosAdministrativos).HasPrecision(18, 2);

                entity.HasIndex(e => e.Nombre).IsUnique();
                entity.HasIndex(e => e.Orden);
            });

            // =======================
            // ConfiguracionTarjeta
            // =======================
            modelBuilder.Entity<ConfiguracionTarjeta>(entity =>
            {
                entity.ToTable("ConfiguracionesTarjeta");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NombreTarjeta)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.TasaInteresesMensual).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeRecargoDebito).HasPrecision(5, 2);

                entity.HasIndex(e => new { e.ConfiguracionPagoId, e.NombreTarjeta });
            });

            // =======================
            // DatosTarjeta
            // =======================
            modelBuilder.Entity<DatosTarjeta>(entity =>
            {
                entity.ToTable("DatosTarjeta");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NombreTarjeta)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.TasaInteres).HasPrecision(5, 2);
                entity.Property(e => e.MontoCuota).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotalConInteres).HasPrecision(18, 2);
                entity.Property(e => e.RecargoAplicado).HasPrecision(18, 2);
                entity.Property(e => e.PorcentajeAjustePlanAplicado).HasPrecision(5, 2);
                entity.Property(e => e.MontoAjustePlanAplicado).HasPrecision(18, 2);
                entity.Property(e => e.PorcentajeAjustePagoAplicado).HasPrecision(5, 2);
                entity.Property(e => e.MontoAjustePagoAplicado).HasPrecision(18, 2);
                entity.Property(e => e.NombrePlanPagoSnapshot).HasMaxLength(100);

                entity.HasOne(e => e.Venta)
                    .WithOne(v => v.DatosTarjeta)
                    .HasForeignKey<DatosTarjeta>(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.VentaId)
                    .IsUnique()
                    .HasDatabaseName("IX_DatosTarjeta_VentaId");

                entity.HasOne(e => e.ConfiguracionTarjeta)
                    .WithMany()
                    .HasForeignKey(e => e.ConfiguracionTarjetaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(e => e.ConfiguracionPagoPlan)
                    .WithMany()
                    .HasForeignKey(e => e.ConfiguracionPagoPlanId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.ProductoCondicionPagoPlan)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoCondicionPagoPlanId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // =======================
            // DatosCheque
            // =======================
            modelBuilder.Entity<DatosCheque>(entity =>
            {
                entity.ToTable("DatosCheque");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NumeroCheque)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(e => e.Banco)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Titular)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.Monto).HasPrecision(18, 2);

                entity.HasIndex(e => e.NumeroCheque);

                entity.HasOne(e => e.Venta)
                    .WithOne(v => v.DatosCheque)
                    .HasForeignKey<DatosCheque>(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // VentaEnvio
            // =======================
            modelBuilder.Entity<VentaEnvio>(entity =>
            {
                entity.ToTable("VentaEnvio");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Destinatario)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.Domicilio)
                    .IsRequired()
                    .HasMaxLength(300);

                entity.Property(e => e.CostoEnvio).HasPrecision(18, 2);
                entity.Property(e => e.IncluidoEnTotal).HasDefaultValue(false);

                entity.HasIndex(e => e.Estado);

                entity.HasOne(e => e.Venta)
                    .WithOne(v => v.Envio)
                    .HasForeignKey<VentaEnvio>(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // ServicioVentaPrecio (precios globales de envío y armado)
            // =======================
            modelBuilder.Entity<ServicioVentaPrecio>(entity =>
            {
                entity.ToTable("ServiciosVentaPrecios");
                entity.Property(e => e.Precio).HasPrecision(18, 2);
                entity.Property(e => e.Costo).HasPrecision(18, 2).HasDefaultValue(0m);
                entity.HasIndex(e => e.Tipo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
            });

            // =======================
            // AcuerdoPagoImputacion (intención de imputar un pago de acuerdo a una cuota vencida)
            // =======================
            modelBuilder.Entity<PagoCuota>()
                .HasIndex(p => p.OperacionExternaId)
                .IsUnique()
                .HasFilter("[OperacionExternaId] IS NOT NULL");

            modelBuilder.Entity<AcuerdoPagoCuotaCubierta>(entity =>
            {
                entity.ToTable("AcuerdoPagoCuotasCubiertas");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.CapitalCubierto).HasPrecision(18, 2);
                entity.Property(e => e.PunitorioCubierto).HasPrecision(18, 2);
                entity.HasOne(e => e.AcuerdoPago)
                    .WithMany(a => a.CuotasCubiertas)
                    .HasForeignKey(e => e.AcuerdoPagoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Cuota)
                    .WithMany()
                    .HasForeignKey(e => e.CuotaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => new { e.AcuerdoPagoId, e.CuotaId }).IsUnique();
                entity.HasIndex(e => e.CuotaId);
            });

            modelBuilder.Entity<AcuerdoPagoImputacion>(entity =>
            {
                entity.ToTable("AcuerdoPagoImputaciones");
                entity.HasIndex(e => e.OperacionId).IsUnique();
                entity.Property(e => e.Monto).HasPrecision(18, 2);
                entity.Property(e => e.MontoAplicado).HasPrecision(18, 2);
                entity.Property(e => e.MedioPago).HasMaxLength(50);
                entity.Property(e => e.Comprobante).HasMaxLength(100);
                entity.HasIndex(e => new { e.AcuerdoPagoId, e.Estado });
                // Un pago del libro respalda una sola imputación: nunca se cuenta dos veces.
                entity.HasIndex(e => e.PagoCuotaId)
                    .IsUnique()
                    .HasFilter("[PagoCuotaId] IS NOT NULL");
                entity.HasOne(e => e.AcuerdoPago)
                    .WithMany()
                    .HasForeignKey(e => e.AcuerdoPagoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // PrefijoNumeracion (prefijos configurables de los números de documento)
            // =======================
            modelBuilder.Entity<PrefijoNumeracion>(entity =>
            {
                entity.ToTable("PrefijosNumeracion");
                entity.Property(e => e.Prefijo).HasMaxLength(10);
                entity.HasIndex(e => e.Tipo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
            });

            // =======================
            // AlertaCobranza
            // =======================
            modelBuilder.Entity<AlertaCobranza>(entity =>
            {
                entity.ToTable("AlertasCobranza");
                entity.HasKey(e => e.Id);

                // Propiedades de precisión decimal
                entity.Property(e => e.MontoVencido).HasPrecision(18, 2);
                entity.Property(e => e.MontoMoraCalculada).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotal).HasPrecision(18, 2);
                entity.Property(e => e.MontoPromesaPago).HasPrecision(18, 2);

                // Ignorar propiedades calculadas
                entity.Ignore(e => e.Leida);
                entity.Ignore(e => e.DiasDesdeAlerta);
                entity.Ignore(e => e.PromesaVencida);

                // Relaciones
                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Credito)
                    .WithMany()
                    .HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Cuota)
                    .WithMany()
                    .HasForeignKey(e => e.CuotaId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Índices
                entity.HasIndex(e => e.FechaAlerta);
                entity.HasIndex(e => e.Tipo);
                entity.HasIndex(e => e.Prioridad);
                entity.HasIndex(e => e.Resuelta);
                entity.HasIndex(e => e.EstadoGestion);
                entity.HasIndex(e => e.GestorAsignadoId);
                entity.HasIndex(e => new { e.ClienteId, e.Resuelta });
                entity.HasIndex(e => new { e.CreditoId, e.Tipo, e.Resuelta })
                    .HasDatabaseName("IX_AlertasCobranza_Credito_Tipo_Resuelta");
            });

            // =======================
            // HistorialContacto
            // =======================
            modelBuilder.Entity<HistorialContacto>(entity =>
            {
                entity.ToTable("HistorialContactos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MontoPromesaPago).HasPrecision(18, 2);

                entity.HasOne(e => e.AlertaCobranza)
                    .WithMany(a => a.HistorialContactos)
                    .HasForeignKey(e => e.AlertaCobranzaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.AlertaCobranzaId);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.FechaContacto);
                entity.HasIndex(e => e.TipoContacto);
                entity.HasIndex(e => e.Resultado);
            });

            // =======================
            // AcuerdoPago
            // =======================
            modelBuilder.Entity<AcuerdoPago>(entity =>
            {
                entity.ToTable("AcuerdosPago");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MontoDeudaOriginal).HasPrecision(18, 2);
                entity.Property(e => e.MontoMoraOriginal).HasPrecision(18, 2);
                entity.Property(e => e.MontoCondonado).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotalAcuerdo).HasPrecision(18, 2);
                entity.Property(e => e.MontoEntregaInicial).HasPrecision(18, 2);
                entity.Property(e => e.MontoEntregaPagada).HasPrecision(18, 2);
                entity.Property(e => e.MontoCuotaAcuerdo).HasPrecision(18, 2);
                entity.Property(e => e.DiasGraciaIncumplimiento).HasDefaultValue(3);

                entity.HasOne(e => e.AlertaCobranza)
                    .WithMany(a => a.Acuerdos)
                    .HasForeignKey(e => e.AlertaCobranzaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Credito)
                    .WithMany()
                    .HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.NumeroAcuerdo).IsUnique();
                // Un solo acuerdo vigente (Borrador=1 / Activo=2) por crédito: la regla no depende de que dos operadores
                // no confirmen a la vez.
                entity.HasIndex(e => e.CreditoId)
                    .IsUnique()
                    .HasDatabaseName("UX_AcuerdosPago_CreditoVigente")
                    .HasFilter("IsDeleted = 0 AND Estado IN (1, 2)");
                entity.HasIndex(e => e.AlertaCobranzaId);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.FechaCreacion);
            });

            // =======================
            // CuotaAcuerdo
            // =======================
            modelBuilder.Entity<CuotaAcuerdo>(entity =>
            {
                entity.ToTable("CuotasAcuerdo");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MontoCapital).HasPrecision(18, 2);
                entity.Property(e => e.MontoMora).HasPrecision(18, 2);
                entity.Property(e => e.MontoTotal).HasPrecision(18, 2);
                entity.Property(e => e.MontoPagado).HasPrecision(18, 2);

                entity.HasOne(e => e.AcuerdoPago)
                    .WithMany(a => a.Cuotas)
                    .HasForeignKey(e => e.AcuerdoPagoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.AcuerdoPagoId);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.FechaVencimiento);
                entity.HasIndex(e => new { e.AcuerdoPagoId, e.NumeroCuota }).IsUnique();
            });

            // =======================
            // PlantillaNotificacionMora
            // =======================
            modelBuilder.Entity<PlantillaNotificacionMora>(entity =>
            {
                entity.ToTable("PlantillasNotificacionMora");
                entity.HasKey(e => e.Id);

                entity.HasIndex(e => new { e.Tipo, e.Canal, e.Activa });
                entity.HasIndex(e => e.Activa);
            });

            // =======================
            // AlertaStock
            // =======================
            modelBuilder.Entity<AlertaStock>(entity =>
            {
                entity.ToTable("AlertasStock");
                entity.HasKey(e => e.Id);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(e => e.StockActual).HasPrecision(18, 2);
                entity.Property(e => e.StockMinimo).HasPrecision(18, 2);
                entity.Property(e => e.CantidadSugeridaReposicion).HasPrecision(18, 2);

                entity.HasIndex(e => e.ProductoId)
                    .HasDatabaseName("IX_AlertasStock_ProductoId");

                // A lo sumo 1 alerta activa por producto: IsDeleted = 0 AND FechaResolucion IS NULL
                entity.HasIndex(e => e.ProductoId)
                    .HasDatabaseName("UX_AlertasStock_Producto_Activa")
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0 AND [FechaResolucion] IS NULL");

                entity.HasIndex(e => e.FechaAlerta);
                entity.HasIndex(e => e.Tipo);
                entity.HasIndex(e => e.Prioridad);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.NotificacionUrgente);
            });

            // =======================
            // ConfiguracionMora
            // =======================
            modelBuilder.Entity<ConfiguracionMora>(entity =>
            {
                entity.ToTable("ConfiguracionesMora");
                entity.HasKey(e => e.Id);

                // Cálculo de mora
                entity.Property(e => e.TasaMoraBase).HasPrecision(8, 4);
                entity.Property(e => e.TasaPrimerMes).HasPrecision(8, 4);
                entity.Property(e => e.TasaSegundoMes).HasPrecision(8, 4);
                entity.Property(e => e.TasaTercerMesEnAdelante).HasPrecision(8, 4);
                entity.Property(e => e.ValorTopeMora).HasPrecision(18, 2);
                entity.Property(e => e.MoraMinima).HasPrecision(18, 2);

                // Clasificación
                entity.Property(e => e.MontoParaPrioridadMedia).HasPrecision(18, 2);
                entity.Property(e => e.MontoParaPrioridadAlta).HasPrecision(18, 2);
                entity.Property(e => e.MontoParaPrioridadCritica).HasPrecision(18, 2);

                // Gestión
                entity.Property(e => e.PorcentajeMinimoEntrega).HasPrecision(5, 2);
                entity.Property(e => e.PorcentajeMaximoCondonacion).HasPrecision(5, 2);
                entity.Property(e => e.DiasGraciaIncumplimientoAcuerdo).HasDefaultValue(3);

                // Bloqueos
                entity.Property(e => e.MontoMoraParaBloquear).HasPrecision(18, 2);

                // Score
                entity.Property(e => e.PuntosRestarPorDiaMora).HasPrecision(8, 4);
                entity.Property(e => e.PorcentajeRecuperacionScore).HasPrecision(5, 2);

                // Campos deprecated (compatibilidad con DB existente)
#pragma warning disable CS0618 // Type or member is obsolete
                entity.Property(e => e.PorcentajeRecargo).HasPrecision(5, 2);
#pragma warning restore CS0618
            });

            // =======================
            // AlertaMora
            // =======================
            modelBuilder.Entity<AlertaMora>(entity =>
            {
                entity.ToTable("AlertasMora");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Descripcion)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.ColorAlerta)
                    .IsRequired()
                    .HasMaxLength(7); // #RRGGBB

                entity.HasOne(e => e.ConfiguracionMora)
                    .WithMany()
                    .HasForeignKey(e => e.ConfiguracionMoraId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // ConfiguracionCredito
            modelBuilder.Entity<ConfiguracionCredito>(entity =>
            {
                entity.ToTable("ConfiguracionesCredito");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.LimiteCreditoDefault).HasPrecision(18, 2);
                entity.Property(e => e.LimiteCreditoMinimo).HasPrecision(18, 2);
                entity.Property(e => e.MontoMoraParaNoApto).HasPrecision(18, 2);
                entity.Property(e => e.MontoMoraParaRequerirAutorizacion).HasPrecision(18, 2);
                entity.Property(e => e.PorcentajeCupoMinimoRequerido).HasPrecision(5, 2);
                entity.Property(e => e.PuntajeRiesgoMinimo).HasPrecision(5, 2);
                entity.Property(e => e.PuntajeRiesgoMedio).HasPrecision(5, 2);
                entity.Property(e => e.PuntajeRiesgoExcelente).HasPrecision(5, 2);
                entity.Property(e => e.RelacionCuotaIngresoMax).HasPrecision(5, 4);
                entity.Property(e => e.UmbralCuotaIngresoBajo).HasPrecision(5, 4);
                entity.Property(e => e.UmbralCuotaIngresoAlto).HasPrecision(5, 4);
                entity.Property(e => e.MontoRequiereGarante).HasPrecision(18, 2);
                entity.Property(e => e.PuntajeMinimoParaAprobacion).HasPrecision(5, 2);
                entity.Property(e => e.PuntajeMinimoParaAnalisis).HasPrecision(5, 2);
                entity.Property(e => e.SemaforoFinancieroRatioVerdeMax).HasPrecision(5, 4);
                entity.Property(e => e.SemaforoFinancieroRatioAmarilloMax).HasPrecision(5, 4);
            });

            modelBuilder.Entity<ConfiguracionRentabilidad>(entity =>
            {
                entity.ToTable("ConfiguracionesRentabilidad");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MargenBajoMax)
                    .HasPrecision(5, 2)
                    .HasDefaultValue(20m);

                entity.Property(e => e.MargenAltoMin)
                    .HasPrecision(5, 2)
                    .HasDefaultValue(35m);
            });

            modelBuilder.ConfigurarMoneda();
            modelBuilder.ConfigurarCreditosDolares();
            modelBuilder.ConfigurarGeografia();

            // =======================
            // LogMora
            // =======================
            modelBuilder.Entity<LogMora>(entity =>
            {
                entity.ToTable("LogsMora");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.TotalMora).HasPrecision(18, 2);
                entity.Property(e => e.TotalRecargosAplicados).HasPrecision(18, 2);

                entity.HasIndex(e => e.FechaEjecucion);
                entity.HasIndex(e => e.Exitoso);
            });

            // =======================
            // Caja
            // =======================
            modelBuilder.Entity<Caja>(entity =>
            {
                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");
            });

            // =======================
            // CajaVendedor (N:N Caja <-> Vendedor)
            // =======================
            modelBuilder.Entity<CajaVendedor>(entity =>
            {
                entity.HasOne(e => e.Caja)
                    .WithMany(c => c.Vendedores)
                    .HasForeignKey(e => e.CajaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Vendedor)
                    .WithMany()
                    .HasForeignKey(e => e.VendedorUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CajaId, e.VendedorUserId }).IsUnique();
            });

            // =======================
            // AperturaCaja
            // =======================
            modelBuilder.Entity<AperturaCaja>(entity =>
            {
                // Fase 4.8: fondo inicial en dólares billete (0 = sin dólares; las aperturas anteriores quedan en 0).
                entity.ToTable(t => t.HasCheckConstraint("CK_AperturasCaja_MontoInicialUsd", "[MontoInicialUsd] >= 0"));
                entity.Property(e => e.MontoInicialUsd).HasDefaultValue(0m);
                entity.HasOne(e => e.Caja)
                    .WithMany(c => c.Aperturas)
                    .HasForeignKey(e => e.CajaId)
                    .OnDelete(DeleteBehavior.Restrict);

                // D-04: defensa en la base. AbrirCajaAsync ya serializa con locks de aplicación (H-05/H-11), pero nada impedía que
                // otra vía de escritura dejara dos aperturas vigentes de la misma caja. Como máximo UNA apertura sin cerrar por caja.
                entity.HasIndex(e => new { e.CajaId, e.Cerrada }).HasDatabaseName("IX_AperturasCaja_CajaId_Cerrada");
                entity.HasIndex(e => e.CajaId)
                    .IsUnique()
                    .HasFilter("[Cerrada] = 0 AND [IsDeleted] = 0")
                    .HasDatabaseName("UX_AperturasCaja_CajaId_Abierta");
            });

            // =======================
            // MovimientoCaja
            // =======================
            modelBuilder.Entity<MovimientoCaja>(entity =>
            {
                entity.HasOne(e => e.AperturaCaja)
                    .WithMany(a => a.Movimientos)
                    .HasForeignKey(e => e.AperturaCajaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Venta)
                    .WithMany(v => v.MovimientosCaja)
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.FechaMovimiento);
                entity.HasIndex(e => e.Tipo);
                entity.HasIndex(e => e.Concepto);
                entity.HasIndex(e => e.AperturaCajaId);
                entity.HasIndex(e => e.VentaId);
                entity.HasIndex(e => new { e.AperturaCajaId, e.TipoPago });

                // Cheques recibidos: acreditación/rechazo asentados en la caja vigente referencian el ingreso original.
                entity.HasOne(e => e.MovimientoOrigen)
                    .WithMany()
                    .HasForeignKey(e => e.MovimientoOrigenId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.MovimientoOrigenId, e.Concepto })
                    .IsUnique()
                    .HasFilter("[MovimientoOrigenId] IS NOT NULL")
                    .HasDatabaseName("IX_MovimientosCaja_MovimientoOrigenId_Concepto");

                // H-IDEM-1: garantía persistente contra duplicar un movimiento manual por reintento/doble clic.
                entity.HasIndex(e => e.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL");
            });

            // MovimientoCajaDolares (fase 4.8): libro de dólares billete de la apertura, aparte del de pesos.
            modelBuilder.Entity<MovimientoCajaDolares>(entity =>
            {
                entity.ToTable("MovimientosCajaDolares", t =>
                {
                    t.HasCheckConstraint("CK_MovimientosCajaDolares_Monto", "[MontoUsd] > 0");
                    t.HasCheckConstraint("CK_MovimientosCajaDolares_TipoCambio",
                        "([TipoCambio] IS NULL AND [EquivalentePesos] IS NULL) OR ([TipoCambio] IS NOT NULL AND [TipoCambio] > 0 AND [EquivalentePesos] IS NOT NULL AND [EquivalentePesos] >= 0)");
                });
                entity.HasOne(e => e.AperturaCaja)
                    .WithMany(a => a.MovimientosDolares)
                    .HasForeignKey(e => e.AperturaCajaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Venta)
                    .WithMany()
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.AperturaCajaId);
                entity.HasIndex(e => e.VentaId);
                entity.HasIndex(e => e.PagoCuotaId);
                entity.HasOne(e => e.MovimientoCajaPesos)
                    .WithMany()
                    .HasForeignKey(e => e.MovimientoCajaPesosId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.MovimientoCajaPesosId)
                    .IsUnique()
                    .HasFilter("[MovimientoCajaPesosId] IS NOT NULL");
                entity.HasIndex(e => e.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL");
            });

            // CobroDolaresPendiente (fase 4.8, D48-04): cobro en dólares declarado y todavía no recibido. Bloquea el cierre de la caja.
            // Fase 4.8: traslados de dólares billete entre cajas (dos pasos: enviar y recibir o anular).
            modelBuilder.Entity<TrasladoDolares>(entity =>
            {
                entity.ToTable("TrasladosDolares", t =>
                {
                    t.HasCheckConstraint("CK_TrasladosDolares_Monto", "[MontoUsd] > 0");
                    t.HasCheckConstraint("CK_TrasladosDolares_CajasDistintas", "[CajaOrigenId] <> [CajaDestinoId]");
                });
                entity.Property(e => e.Estado).HasConversion<int>();
                entity.HasOne(e => e.CajaOrigen).WithMany().HasForeignKey(e => e.CajaOrigenId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.CajaDestino).WithMany().HasForeignKey(e => e.CajaDestinoId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.AperturaOrigen).WithMany().HasForeignKey(e => e.AperturaOrigenId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.AperturaResolucion).WithMany().HasForeignKey(e => e.AperturaResolucionId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.MovimientoSalida).WithMany().HasForeignKey(e => e.MovimientoSalidaId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.MovimientoResolucion).WithMany().HasForeignKey(e => e.MovimientoResolucionId).OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => e.IdempotencyKey).IsUnique();
                entity.HasIndex(e => new { e.CajaDestinoId, e.Estado });
                entity.HasIndex(e => new { e.CajaOrigenId, e.Estado });
                entity.HasIndex(e => e.AperturaOrigenId);
            });

            modelBuilder.Entity<CobroDolaresPendiente>(entity =>
            {
                entity.ToTable("CobrosDolaresPendientes", t =>
                    t.HasCheckConstraint("CK_CobrosDolaresPendientes_Operacion",
                        "([VentaId] IS NOT NULL AND [PagoCuotaId] IS NULL) OR ([VentaId] IS NULL AND [PagoCuotaId] IS NOT NULL)"));
                entity.HasOne(e => e.AperturaCaja)
                    .WithMany()
                    .HasForeignKey(e => e.AperturaCajaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => new { e.AperturaCajaId, e.Estado });
                // Una sola declaración abierta por operación (la base lo garantiza aun con dos pedidos simultáneos).
                entity.HasIndex(e => e.VentaId)
                    .IsUnique()
                    .HasFilter("[VentaId] IS NOT NULL AND [Estado] = 0");
                entity.HasIndex(e => e.PagoCuotaId)
                    .IsUnique()
                    .HasFilter("[PagoCuotaId] IS NOT NULL AND [Estado] = 0");
            });

            // =======================
            // CierreCaja
            // =======================
            modelBuilder.Entity<CierreCaja>(entity =>
            {
                // Fase 4.8: el arqueo en dólares es todo o nada (null = la apertura no tuvo dólares).
                entity.ToTable(t => t.HasCheckConstraint("CK_CierresCaja_ArqueoDolares",
                    "([ArqueoDolaresEsperado] IS NULL AND [ArqueoDolaresContado] IS NULL AND [ArqueoDolaresDiferencia] IS NULL) OR " +
                    "([ArqueoDolaresInicial] IS NOT NULL AND [ArqueoDolaresIngresos] IS NOT NULL AND [ArqueoDolaresEgresos] IS NOT NULL " +
                    "AND [ArqueoDolaresEsperado] IS NOT NULL AND [ArqueoDolaresContado] IS NOT NULL AND [ArqueoDolaresContado] >= 0 AND [ArqueoDolaresDiferencia] IS NOT NULL)"));
                entity.HasOne(e => e.AperturaCaja)
                    .WithOne(a => a.Cierre)
                    .HasForeignKey<CierreCaja>(e => e.AperturaCajaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.FechaCierre);
                entity.HasIndex(e => e.TieneDiferencia);
            });

            // =======================
            // Notificacion
            // =======================
            modelBuilder.Entity<Notificacion>(entity =>
            {
                entity.HasIndex(e => e.UsuarioDestino);
                entity.HasIndex(e => e.Leida);
                entity.HasIndex(e => e.FechaNotificacion);
                entity.HasIndex(e => e.Tipo);
                entity.HasIndex(e => e.Prioridad);
            });

            // =======================
            // SeguridadEventoAuditoria
            // =======================
            modelBuilder.Entity<SeguridadEventoAuditoria>(entity =>
            {
                entity.ToTable("SeguridadEventosAuditoria");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.FechaEvento)
                    .HasColumnType("datetime2");

                entity.Property(e => e.UsuarioId)
                    .HasMaxLength(450);

                entity.Property(e => e.UsuarioNombre)
                    .IsRequired()
                    .HasMaxLength(256);

                entity.Property(e => e.Modulo)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Accion)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Entidad)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.Detalle)
                    .HasMaxLength(1000);

                entity.Property(e => e.DireccionIp)
                    .HasMaxLength(64);

                entity.HasIndex(e => e.FechaEvento);
                entity.HasIndex(e => e.Modulo);
                entity.HasIndex(e => e.Accion);
                entity.HasIndex(e => e.UsuarioNombre);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // =======================
            // RolMetadata
            // =======================
            modelBuilder.Entity<RolMetadata>(entity =>
            {
                entity.ToTable("RolesMetadata");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.RoleId)
                    .IsRequired()
                    .HasMaxLength(450);

                entity.Property(e => e.Descripcion)
                    .HasMaxLength(500);

                entity.Property(e => e.Activo)
                    .HasDefaultValue(true)
                    .ValueGeneratedNever();

                entity.HasIndex(e => e.RoleId)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasOne(e => e.Role)
                    .WithOne()
                    .HasForeignKey<RolMetadata>(e => e.RoleId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            // DevolucionDetalle
            modelBuilder.Entity<DevolucionDetalle>(entity =>
            {
                entity.ToTable("DevolucionDetalles");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.PrecioUnitario).HasPrecision(18, 2);
                entity.Property(e => e.Subtotal).HasPrecision(18, 2);

                // Trazabilidad individual (Fase 10.3)
                entity.HasOne(e => e.ProductoUnidad)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoUnidadId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasIndex(e => e.ProductoUnidadId)
                    .HasDatabaseName("IX_DevolucionDetalles_ProductoUnidadId");
            });

            // NotaCredito
            modelBuilder.Entity<NotaCredito>(entity =>
            {
                entity.ToTable("NotasCredito");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MontoTotal).HasPrecision(18, 2);
                entity.Property(e => e.MontoUtilizado).HasPrecision(18, 2);

                // P-02 / P3 (preparado): una NC fiscal externa se vincula a una sola NC interna.
                entity.Property(e => e.FiscalExternaImporte).HasPrecision(18, 2);
                entity.HasIndex(e => new { e.FiscalExternaPuntoVenta, e.FiscalExternaTipo, e.FiscalExternaNumero })
                    .IsUnique()
                    .HasFilter("[FiscalExternaNumero] IS NOT NULL")
                    .HasDatabaseName("IX_NotasCredito_FiscalExterna");
            });

            // NotaCreditoUso (H4-E2): canje de una nota de crédito como medio de pago de una venta
            modelBuilder.Entity<NotaCreditoUso>(entity =>
            {
                entity.ToTable("NotasCreditoUso");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Monto).HasPrecision(18, 2);
                entity.Property(e => e.Usuario).HasMaxLength(256);
                entity.Property(e => e.MotivoReversion).HasMaxLength(500);

                // Una venta canjea una sola vez: garantía de última línea de la idempotencia.
                entity.HasIndex(e => e.VentaId)
                    .IsUnique()
                    .HasDatabaseName("IX_NotasCreditoUso_VentaId");
                entity.HasIndex(e => e.NotaCreditoId);

                entity.HasOne(e => e.NotaCredito)
                    .WithMany()
                    .HasForeignKey(e => e.NotaCreditoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Venta)
                    .WithMany()
                    .HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // RMA
            modelBuilder.Entity<RMA>(entity =>
            {
                entity.ToTable("RMAs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MontoReembolso).HasPrecision(18, 2);
            });

            // SolicitudAutorizacion
            modelBuilder.Entity<SolicitudAutorizacion>(entity =>
            {
                entity.ToTable("SolicitudesAutorizacion");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ValorPermitido).HasPrecision(18, 2);
                entity.Property(e => e.ValorSolicitado).HasPrecision(18, 2);
            });

            // UmbralAutorizacion
            modelBuilder.Entity<UmbralAutorizacion>(entity =>
            {
                entity.ToTable("UmbralesAutorizacion");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ValorMaximo).HasPrecision(18, 2);
            });

            // =======================
            // ListaPrecio
            // =======================
            modelBuilder.Entity<ListaPrecio>(entity =>
            {
                entity.ToTable("ListasPrecios");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Codigo).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Descripcion).HasMaxLength(500);

                entity.Property(e => e.MargenPorcentaje).HasPrecision(5, 2);
                entity.Property(e => e.RecargoPorcentaje).HasPrecision(5, 2);

                // Fix de warning de precisión
                entity.Property(e => e.MargenMinimoPorcentaje).HasPrecision(5, 2);

                entity.Property(e => e.ReglasJson)
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.HasIndex(e => e.Codigo)
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.HasIndex(e => e.Activa);
                // A lo sumo una lista predeterminada entre las no eliminadas (D-01): la garantiza la base, no solo el servicio.
                entity.HasIndex(e => e.EsPredeterminada)
                    .IsUnique()
                    .HasFilter(Database.IsSqlServer()
                        ? "[IsDeleted] = 0 AND [EsPredeterminada] = 1"
                        : "IsDeleted = 0 AND EsPredeterminada = 1");
                entity.HasIndex(e => e.Orden);
            });

            // =======================
            // ProductoPrecioLista
            // =======================
            modelBuilder.Entity<ProductoPrecioLista>(entity =>
            {
                entity.ToTable("ProductosPrecios");
                entity.HasKey(e => e.Id);

                entity.HasIndex(e => new { e.ProductoId, e.ListaId, e.VigenciaDesde })
                    .IsUnique()
                    .HasFilter("IsDeleted = 0");

                entity.Property(e => e.Costo).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.Precio).IsRequired().HasPrecision(18, 2);

                entity.Property(e => e.MargenPorcentaje).HasPrecision(5, 2);
                entity.Property(e => e.MargenValor).HasPrecision(18, 2);

                entity.Property(e => e.CreadoPor).HasMaxLength(50);
                entity.Property(e => e.Notas).HasMaxLength(500);

                // Enforce invariant: only one vigente price per (ProductoId, ListaId)
                // (soft-deleted rows do not participate)
                var vigenteFilter = Database.IsSqlServer()
                    ? "[IsDeleted] = 0 AND [EsVigente] = 1"
                    : "IsDeleted = 0 AND EsVigente = 1";

                entity.HasIndex(e => new { e.ProductoId, e.ListaId })
                    .IsUnique()
                    .HasFilter(vigenteFilter);

                // Supporting index for common lookups
                entity.HasIndex(e => new { e.ProductoId, e.ListaId, e.EsVigente });
                entity.HasIndex(e => e.VigenciaDesde);
                entity.HasIndex(e => e.VigenciaHasta);
                entity.HasIndex(e => e.BatchId);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Lista)
                    .WithMany(l => l.Precios)
                    .HasForeignKey(e => e.ListaId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Batch)
                    .WithMany()
                    .HasForeignKey(e => e.BatchId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // =======================
            // PriceChangeBatch
            // =======================
            modelBuilder.Entity<PriceChangeBatch>(entity =>
            {
                entity.ToTable("PriceChangeBatches");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ValorCambio).HasPrecision(18, 2);

                entity.Property(e => e.AlcanceJson)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.ListasAfectadasJson)
                    .IsRequired()
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.SimulacionJson)
                    .HasColumnType(Database.IsSqlServer() ? "nvarchar(max)" : "TEXT");

                entity.Property(e => e.SolicitadoPor).IsRequired().HasMaxLength(50);
                entity.Property(e => e.AprobadoPor).HasMaxLength(50);
                entity.Property(e => e.AplicadoPor).HasMaxLength(50);
                entity.Property(e => e.RevertidoPor).HasMaxLength(50);
                entity.Property(e => e.MotivoRechazo).HasMaxLength(500);
                entity.Property(e => e.Notas).HasMaxLength(1000);

                entity.Property(e => e.PorcentajePromedioCambio).HasPrecision(5, 2);

                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.TipoCambio);
                entity.HasIndex(e => e.FechaSolicitud);
                entity.HasIndex(e => e.FechaAplicacion);
                entity.HasIndex(e => e.SolicitadoPor);
                entity.HasIndex(e => e.BatchPadreId);

                // Relación self-referencing para reversiones
                entity.HasOne(e => e.BatchPadre)
                    .WithOne(e => e.BatchReversion)
                    .HasForeignKey<PriceChangeBatch>(e => e.BatchPadreId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // PriceChangeItem
            // =======================
            modelBuilder.Entity<PriceChangeItem>(entity =>
            {
                entity.ToTable("PriceChangeItems");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ProductoCodigo).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ProductoNombre).IsRequired().HasMaxLength(200);

                entity.Property(e => e.PrecioAnterior).HasPrecision(18, 2);
                entity.Property(e => e.PrecioNuevo).HasPrecision(18, 2);
                entity.Property(e => e.DiferenciaValor).HasPrecision(18, 2);
                entity.Property(e => e.DiferenciaPorcentaje).HasPrecision(5, 2);

                entity.Property(e => e.Costo).HasPrecision(18, 2);
                entity.Property(e => e.MargenAnterior).HasPrecision(5, 2);
                entity.Property(e => e.MargenNuevo).HasPrecision(5, 2);

                entity.Property(e => e.MensajeAdvertencia).HasMaxLength(500);

                entity.HasIndex(e => e.BatchId);
                entity.HasIndex(e => e.ProductoId);
                entity.HasIndex(e => e.ListaId);
                entity.HasIndex(e => e.TieneAdvertencia);

                entity.HasOne(e => e.Batch)
                    .WithMany(b => b.Items)
                    .HasForeignKey(e => e.BatchId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Lista)
                    .WithMany()
                    .HasForeignKey(e => e.ListaId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // CambioPrecioEvento
            // =======================
            modelBuilder.Entity<CambioPrecioEvento>(entity =>
            {
                entity.ToTable("CambioPrecioEventos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Usuario).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Alcance).IsRequired().HasMaxLength(20);
                entity.Property(e => e.ValorPorcentaje).HasPrecision(18, 2);
                entity.Property(e => e.Motivo).HasMaxLength(1000);
                entity.Property(e => e.RevertidoPor).HasMaxLength(100);

                entity.HasIndex(e => e.Fecha);
                entity.HasIndex(e => e.Usuario);
                entity.HasIndex(e => e.RevertidoEn);
            });

            // =======================
            // CambioPrecioDetalle
            // =======================
            modelBuilder.Entity<CambioPrecioDetalle>(entity =>
            {
                entity.ToTable("CambioPrecioDetalles");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.PrecioAnterior).HasPrecision(18, 2);
                entity.Property(e => e.PrecioNuevo).HasPrecision(18, 2);

                entity.HasIndex(e => e.EventoId);
                entity.HasIndex(e => e.ProductoId);

                entity.HasOne(e => e.Evento)
                    .WithMany(e => e.Detalles)
                    .HasForeignKey(e => e.EventoId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Producto)
                    .WithMany()
                    .HasForeignKey(e => e.ProductoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // Ticket
            // =======================
            modelBuilder.Entity<Ticket>(entity =>
            {
                entity.ToTable("Tickets");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Titulo).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Descripcion).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.ModuloOrigen).HasMaxLength(100);
                entity.Property(e => e.VistaOrigen).HasMaxLength(200);
                entity.Property(e => e.UrlOrigen).HasMaxLength(500);
                entity.Property(e => e.ContextKey).HasMaxLength(200);
                entity.Property(e => e.Resolucion).HasMaxLength(4000);
                entity.Property(e => e.ResueltoPor).HasMaxLength(100);

                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.Tipo);
                entity.HasIndex(e => e.CreatedAt);
            });

            // =======================
            // TicketAdjunto
            // =======================
            modelBuilder.Entity<TicketAdjunto>(entity =>
            {
                entity.ToTable("TicketAdjuntos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NombreArchivo).IsRequired().HasMaxLength(200);
                entity.Property(e => e.RutaArchivo).IsRequired().HasMaxLength(500);
                entity.Property(e => e.TipoMIME).HasMaxLength(100);

                entity.HasOne(e => e.Ticket)
                    .WithMany(t => t.Adjuntos)
                    .HasForeignKey(e => e.TicketId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // TicketChecklistItem
            // =======================
            modelBuilder.Entity<TicketChecklistItem>(entity =>
            {
                entity.ToTable("TicketChecklistItems");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Descripcion).IsRequired().HasMaxLength(500);
                entity.Property(e => e.CompletadoPor).HasMaxLength(100);

                entity.HasIndex(e => new { e.TicketId, e.Orden });

                entity.HasOne(e => e.Ticket)
                    .WithMany(t => t.ChecklistItems)
                    .HasForeignKey(e => e.TicketId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // NotaRapida
            // =======================
            modelBuilder.Entity<NotaRapida>(entity =>
            {
                entity.ToTable("NotasRapidas");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.UsuarioId).IsRequired().HasMaxLength(450);
                entity.Property(e => e.Texto).IsRequired().HasMaxLength(1000);

                entity.HasIndex(e => new { e.UsuarioId, e.CreatedAt });
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<NotaRapidaItem>(entity =>
            {
                entity.ToTable("NotaRapidaItems");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Texto).IsRequired().HasMaxLength(500);

                entity.HasIndex(e => e.NotaRapidaId);
                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.NotaRapida)
                    .WithMany(n => n.Items)
                    .HasForeignKey(e => e.NotaRapidaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // =======================
            // ProductoUnidad
            // =======================
            modelBuilder.Entity<ProductoUnidad>(entity =>
            {
                entity.ToTable("ProductoUnidades");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CodigoInternoUnidad)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.NumeroSerie)
                    .HasMaxLength(100);

                entity.Property(e => e.UbicacionActual)
                    .HasMaxLength(200);

                entity.Property(e => e.Observaciones)
                    .HasMaxLength(500);

                entity.HasIndex(e => e.ProductoId);
                entity.HasIndex(e => e.Estado);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.VentaDetalleId);

                entity.HasIndex(e => new { e.ProductoId, e.CodigoInternoUnidad })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoUnidades_CodigoInterno")
                    .HasFilter("[IsDeleted] = 0");

                entity.HasIndex(e => new { e.ProductoId, e.NumeroSerie })
                    .IsUnique()
                    .HasDatabaseName("UX_ProductoUnidades_NumeroSerie")
                    .HasFilter("[IsDeleted] = 0 AND [NumeroSerie] IS NOT NULL");

                entity.HasOne(e => e.VentaDetalle)
                    .WithMany()
                    .HasForeignKey(e => e.VentaDetalleId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.Cliente)
                    .WithMany()
                    .HasForeignKey(e => e.ClienteId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // =======================
            // ProductoUnidadMovimiento
            // =======================
            modelBuilder.Entity<ProductoUnidadMovimiento>(entity =>
            {
                entity.ToTable("ProductoUnidadMovimientos");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Motivo)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(e => e.OrigenReferencia)
                    .HasMaxLength(200);

                entity.Property(e => e.UsuarioResponsable)
                    .HasMaxLength(200);

                entity.HasIndex(e => new { e.ProductoUnidadId, e.FechaCambio })
                    .HasDatabaseName("IX_ProductoUnidadMovimientos_UnidadFecha");

                entity.HasIndex(e => e.EstadoNuevo);

                entity.HasOne(e => e.ProductoUnidad)
                    .WithMany(u => u.Historial)
                    .HasForeignKey(e => e.ProductoUnidadId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Módulo MercadoLibre (configuración aislada en el módulo)
            MercadoLibreModelConfiguration.Configure(modelBuilder, Database.IsSqlServer());

            // Seed de datos inicial
            SeedData(modelBuilder);
        }

        // Seed
        // =======================

        private void SeedData(ModelBuilder modelBuilder)
        {
            var seedUtc = SeedCreatedAtUtc;

            modelBuilder.Entity<AlicuotaIVA>().HasData(
                new AlicuotaIVA
                {
                    Id = 1,
                    Codigo = "IVA_21",
                    Nombre = "IVA 21%",
                    Porcentaje = 21m,
                    Activa = true,
                    EsPredeterminada = true,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                },
                new AlicuotaIVA
                {
                    Id = 2,
                    Codigo = "IVA_10_5",
                    Nombre = "IVA 10.5%",
                    Porcentaje = 10.5m,
                    Activa = true,
                    EsPredeterminada = false,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                },
                new AlicuotaIVA
                {
                    Id = 3,
                    Codigo = "IVA_27",
                    Nombre = "IVA 27%",
                    Porcentaje = 27m,
                    Activa = true,
                    EsPredeterminada = false,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                },
                new AlicuotaIVA
                {
                    Id = 4,
                    Codigo = "IVA_EXENTO",
                    Nombre = "Exento 0%",
                    Porcentaje = 0m,
                    Activa = true,
                    EsPredeterminada = false,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                }
            );

            modelBuilder.Entity<Categoria>().HasData(
                new Categoria
                {
                    Id = 1,
                    Codigo = "ELEC",
                    Nombre = "Electrónica",
                    Descripcion = "Productos electrónicos",
                    ControlSerieDefault = true,
                    Activo = true,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                },
                new Categoria
                {
                    Id = 2,
                    Codigo = "FRIO",
                    Nombre = "Refrigeración",
                    Descripcion = "Heladeras, freezers y aire acondicionado",
                    ControlSerieDefault = true,
                    Activo = true,
                    CreatedAt = seedUtc,
                    CreatedBy = "System",
                    IsDeleted = false
                }
            );

            modelBuilder.Entity<PuntajeCreditoLimite>().HasData(
                // Puntaje 0 = cliente nuevo. Cupo máximo inicial $200.000 (parametrizable, editable por Javo).
                new PuntajeCreditoLimite
                {
                    Id = 6,
                    Puntaje = 0,
                    LimiteMonto = 200000m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                },
                // Puntaje 1–5: cupo configurable por Javo (default 0 hasta configurar).
                new PuntajeCreditoLimite
                {
                    Id = 1,
                    Puntaje = 1,
                    LimiteMonto = 0m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                },
                new PuntajeCreditoLimite
                {
                    Id = 2,
                    Puntaje = 2,
                    LimiteMonto = 0m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                },
                new PuntajeCreditoLimite
                {
                    Id = 3,
                    Puntaje = 3,
                    LimiteMonto = 0m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                },
                new PuntajeCreditoLimite
                {
                    Id = 4,
                    Puntaje = 4,
                    LimiteMonto = 0m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                },
                new PuntajeCreditoLimite
                {
                    Id = 5,
                    Puntaje = 5,
                    LimiteMonto = 0m,
                    Activo = true,
                    FechaActualizacion = seedUtc,
                    UsuarioActualizacion = "System"
                }
            );

            modelBuilder.Entity<ConfiguracionCreditoMontoPorPuntaje>().HasData(
                new ConfiguracionCreditoMontoPorPuntaje { Id = 101, Puntaje = 0,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = true,  Activo = true, Orden = 0,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 102, Puntaje = 1,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = true,  Activo = true, Orden = 1,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 103, Puntaje = 2,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 2,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 104, Puntaje = 3,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 3,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 105, Puntaje = 4,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 4,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 106, Puntaje = 5,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 5,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 107, Puntaje = 6,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 6,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 108, Puntaje = 7,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 7,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 109, Puntaje = 8,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 8,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 110, Puntaje = 9,  MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 9,  FechaActualizacion = seedUtc, UsuarioActualizacion = "System" },
                new ConfiguracionCreditoMontoPorPuntaje { Id = 111, Puntaje = 10, MontoMaximoFinanciable = 0m,  RequiereAnalisis = false, Activo = true, Orden = 10, FechaActualizacion = seedUtc, UsuarioActualizacion = "System" }
            );
        }

        private void ConfigurarMotorDocumental(ModelBuilder modelBuilder)
        {
            var textoLargo = Database.IsSqlServer() ? "nvarchar(max)" : "TEXT";

            modelBuilder.Entity<TipoDocumento>(entity =>
            {
                entity.ToTable("TiposDocumento");
                entity.Property(e => e.Codigo).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Descripcion).HasMaxLength(500);
                entity.Property(e => e.Prefijo).IsRequired().HasMaxLength(10);
                entity.HasIndex(e => e.Codigo).IsUnique().HasFilter("IsDeleted = 0");
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<PlantillaDocumento>(entity =>
            {
                entity.ToTable("PlantillasDocumento");
                entity.Property(e => e.Codigo).IsRequired().HasMaxLength(80);
                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Descripcion).HasMaxLength(500);
                entity.Property(e => e.FirmantesRequeridos).HasMaxLength(200);
                entity.HasIndex(e => e.Codigo).IsUnique().HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.TipoDocumentoId);
                entity.HasQueryFilter(e => !e.IsDeleted);
                entity.HasOne(e => e.TipoDocumento).WithMany().HasForeignKey(e => e.TipoDocumentoId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlantillaDocumentoVersion>(entity =>
            {
                entity.ToTable("PlantillasDocumentoVersion");
                entity.Property(e => e.Contenido).IsRequired().HasColumnType(textoLargo);
                entity.Property(e => e.VariablesRequeridas).HasMaxLength(1000);
                entity.Property(e => e.Comentario).HasMaxLength(300);
                entity.HasIndex(e => new { e.PlantillaDocumentoId, e.Numero }).IsUnique();
                entity.HasQueryFilter(e => !e.IsDeleted);
                entity.HasOne(e => e.PlantillaDocumento).WithMany(p => p.Versiones)
                    .HasForeignKey(e => e.PlantillaDocumentoId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PaqueteDocumental>(entity =>
            {
                entity.ToTable("PaquetesDocumentales");
                entity.Property(e => e.Codigo).IsRequired().HasMaxLength(80);
                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Descripcion).HasMaxLength(500);
                entity.HasIndex(e => e.Codigo).IsUnique().HasFilter("IsDeleted = 0");
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<PaqueteDocumentalItem>(entity =>
            {
                entity.ToTable("PaquetesDocumentalesItems");
                entity.HasIndex(e => e.PaqueteDocumentalId);
                entity.HasIndex(e => e.PlantillaDocumentoId);
                entity.HasQueryFilter(e => !e.IsDeleted);
                entity.HasOne(e => e.PaqueteDocumental).WithMany(p => p.Items)
                    .HasForeignKey(e => e.PaqueteDocumentalId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.PlantillaDocumento).WithMany()
                    .HasForeignKey(e => e.PlantillaDocumentoId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ReglaDocumento>(entity =>
            {
                entity.ToTable("ReglasDocumento");
                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
                entity.Property(e => e.EventoCodigo).IsRequired().HasMaxLength(50);
                entity.Property(e => e.GrupoExclusion).HasMaxLength(50);
                entity.Property(e => e.CondicionJson).HasColumnType(textoLargo);
                entity.HasIndex(e => new { e.EventoCodigo, e.Activa, e.Prioridad });
                entity.HasQueryFilter(e => !e.IsDeleted);
                entity.HasOne(e => e.PlantillaDocumento).WithMany()
                    .HasForeignKey(e => e.PlantillaDocumentoId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.PaqueteDocumental).WithMany()
                    .HasForeignKey(e => e.PaqueteDocumentalId).OnDelete(DeleteBehavior.Restrict);
            });

            // =======================
            // Importación de maestros y Calidad de datos
            // =======================
            modelBuilder.Entity<RegistroOrigen>(entity =>
            {
                entity.ToTable("RegistrosOrigen");
                // Sin filtro: una clave de origen se vincula una sola vez, aunque el registro del ERP se dé de baja después.
                entity.HasIndex(e => new { e.SistemaOrigen, e.EntidadTipo, e.ClaveOrigen })
                    .IsUnique()
                    .HasDatabaseName("UX_RegistrosOrigen_Clave");
                entity.HasIndex(e => new { e.EntidadTipo, e.EntidadId });
                entity.HasOne(e => e.ImportacionLote)
                    .WithMany()
                    .HasForeignKey(e => e.ImportacionLoteId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<ImportacionLote>(entity =>
            {
                entity.ToTable("ImportacionLotes");
                entity.HasIndex(e => new { e.Tipo, e.Estado });
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<ImportacionLoteItem>(entity =>
            {
                entity.ToTable("ImportacionLoteItems");
                entity.HasOne(e => e.ImportacionLote)
                    .WithMany(l => l.Items)
                    .HasForeignKey(e => e.ImportacionLoteId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(e => new { e.ImportacionLoteId, e.Accion });
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<InconsistenciaDato>(entity =>
            {
                entity.ToTable("InconsistenciasDatos");
                // A lo sumo una abierta por registro, regla y campo (mismo patrón que la alerta de stock activa).
                entity.HasIndex(e => new { e.EntidadTipo, e.EntidadId, e.Regla, e.Campo })
                    .IsUnique()
                    .HasDatabaseName("UX_InconsistenciasDatos_Abierta")
                    .HasFilter("[IsDeleted] = 0 AND [Estado] = 1");
                entity.HasIndex(e => new { e.Estado, e.EntidadTipo, e.Regla });
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<EmpresaConfiguracion>(entity =>
            {
                entity.ToTable("EmpresasConfiguracion");
                entity.Property(e => e.Nombre).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Cuit).HasMaxLength(20);
                entity.Property(e => e.Dni).HasMaxLength(20);
                entity.Property(e => e.Domicilio).IsRequired().HasMaxLength(300);
                entity.Property(e => e.Ciudad).IsRequired().HasMaxLength(120);
                entity.Property(e => e.Jurisdiccion).IsRequired().HasMaxLength(200);
                entity.Property(e => e.InteresMoraDiarioPorcentaje).HasPrecision(8, 4);
                entity.HasQueryFilter(e => !e.IsDeleted);
            });

            modelBuilder.Entity<DocumentoGenerado>(entity =>
            {
                entity.ToTable("DocumentosGenerados");
                entity.Property(e => e.Numero).IsRequired().HasMaxLength(50);
                entity.Property(e => e.EventoOrigen).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ClaveIdempotencia).IsRequired().HasMaxLength(200);
                entity.Property(e => e.UsuarioGeneracion).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ContentHash).HasMaxLength(128);
                entity.Property(e => e.FirmantesRequeridos).HasMaxLength(200);
                entity.Property(e => e.CanceladoPor).HasMaxLength(100);
                entity.Property(e => e.MotivoCancelacion).HasMaxLength(500);
                entity.Property(e => e.ContenidoRenderizado).IsRequired().HasColumnType(textoLargo);
                entity.Property(e => e.DatosSnapshotJson).IsRequired().HasColumnType(textoLargo);
                entity.Property(e => e.MetadataJson).HasColumnType(textoLargo);
                entity.Property(e => e.FirmasJson).HasColumnType(textoLargo);

                // Numeración única por tipo, e idempotencia por clave (carreras / reintentos).
                entity.HasIndex(e => new { e.TipoDocumentoId, e.Numero }).IsUnique().HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.ClaveIdempotencia).IsUnique().HasFilter("IsDeleted = 0");
                entity.HasIndex(e => e.VentaId);
                entity.HasIndex(e => e.CreditoId);
                entity.HasIndex(e => e.PagoCuotaId);
                entity.HasIndex(e => e.ClienteId);
                entity.HasIndex(e => e.GrupoImpresionId);
                entity.HasIndex(e => e.FechaGeneracionUtc);
                entity.HasQueryFilter(e => !e.IsDeleted);

                entity.HasOne(e => e.TipoDocumento).WithMany().HasForeignKey(e => e.TipoDocumentoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.PlantillaDocumento).WithMany().HasForeignKey(e => e.PlantillaDocumentoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.PlantillaDocumentoVersion).WithMany().HasForeignKey(e => e.PlantillaDocumentoVersionId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Venta).WithMany().HasForeignKey(e => e.VentaId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Credito).WithMany().HasForeignKey(e => e.CreditoId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Cliente).WithMany().HasForeignKey(e => e.ClienteId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }

        /// <summary>
        /// Cotización con la que se le mostraron los importes a quien escribe precios en pesos, cuando no hay una
        /// petición HTTP que la declare. Ver <see cref="ProyeccionPrecios"/>.
        /// </summary>
        internal string? IngresoEnPesosDeclarado { get; set; }

        /// <summary>Solo para el motor de conversión, que toma el bloqueo exclusivo y verifica su propia integridad.</summary>
        internal bool ProyeccionSuspendida { get; set; }

        /// <summary>
        /// Suspende la revalidación de Calidad de datos al guardar. Lo usa el importador de maestros, que revalida por su
        /// cuenta cuando el registro de origen ya está escrito.
        /// </summary>
        public bool RevalidacionCalidadSuspendida { get; set; }

        private bool _revalidandoCalidad;

        /// <summary>Usuario con que se sellan la auditoría y las resoluciones de Calidad de datos.</summary>
        public string UsuarioAuditoria => _httpContextAccessor?.HttpContext?.User?.Identity?.Name ?? "System";

        /// <summary>La operación comercial en curso ya retiene el bloqueo compartido de precios en esta conexión.</summary>
        internal bool PreciosAsegurados { get; set; }

        private string? TokenMonetarioDeclarado()
        {
            if (IngresoEnPesosDeclarado != null)
                return IngresoEnPesosDeclarado;

            var request = _httpContextAccessor?.HttpContext?.Request;
            if (request == null)
                return null;

            if (request.HasFormContentType && request.Form.TryGetValue(ProyeccionPrecios.CampoToken, out var campo))
                return campo.ToString();

            return request.Headers.TryGetValue(ProyeccionPrecios.EncabezadoToken, out var encabezado)
                ? encabezado.ToString()
                : null;
        }

        /// <summary>
        /// Lo fija únicamente <c>ICompuertaCreditosDolarizados.AutorizarAsync</c> (lo verifica una prueba de arquitectura). Sin esto,
        /// <see cref="CreditosDolaresSaveGuard"/> rechaza guardar cualquier dato de créditos en dólares.
        /// </summary>
        public bool CreditosEnDolaresAutorizados
        {
            get => OperacionAutorizada != 0;
            // Atajo para pruebas y para el laboratorio: autoriza las dos operaciones. La compuerta real autoriza una por vez.
            set => OperacionAutorizada = value
                ? TheBuryProject.Services.Moneda.OperacionCreditoDolares.Otorgar | TheBuryProject.Services.Moneda.OperacionCreditoDolares.Cobrar
                : 0;
        }

        /// <summary>Operación(es) que la compuerta autorizó para este contexto: otorgar no autoriza cobrar y al revés (C-01 B).</summary>
        public TheBuryProject.Services.Moneda.OperacionCreditoDolares OperacionAutorizada { get; set; }

        /// <summary>
        /// Lo fija únicamente <c>MercadoLibreModoService</c> mientras guarda un cambio del modo de operación de Mercado Libre (lo verifica una
        /// prueba de arquitectura). Sin esto <see cref="MercadoLibreModoSaveGuard"/> rechaza cambiar <c>ModoSimulacion</c>.
        /// </summary>
        public bool CambioModoMercadoLibrePermitido { get; set; }

        // Las otras dos sobrecargas de EF delegan en estas dos.
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            CreditosDolaresSaveGuard.Verificar(this);
            VentaPactoUsdSaveGuard.Verificar(this);
            VentaEnvioDomicilioSaveGuard.Verificar(this);
            MercadoLibreModoSaveGuard.Verificar(this);
            var pendiente = ProyeccionSuspendida ? null : ProyeccionPrecios.Detectar(this);
            if (pendiente is null || pendiente.Vacio)
                return base.SaveChanges(acceptAllChangesOnSuccess);

            // ASP.NET Core no tiene contexto de sincronización: esperar la versión asíncrona no puede bloquearse.
            return GuardarConProyeccionAsync(
                pendiente, acceptAllChangesOnSuccess,
                () => Task.FromResult(base.SaveChanges(false)), CancellationToken.None).GetAwaiter().GetResult();
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            CreditosDolaresSaveGuard.Verificar(this);
            VentaPactoUsdSaveGuard.Verificar(this);
            VentaEnvioDomicilioSaveGuard.Verificar(this);
            // Calidad de datos: se detecta antes (después del guardado los Added ya no se distinguen) y se revalida al final.
            // Solo con aceptación de cambios: si el llamador la maneja, el guardado interno volvería a escribir sus entidades.
            var calidad = acceptAllChangesOnSuccess && !RevalidacionCalidadSuspendida && !_revalidandoCalidad
                ? CalidadDatosAlGuardar.Detectar(this)
                : null;
            // Lo decidible en memoria lanza acá mismo, como los otros guards; solo una entidad desconectada espera a la base.
            var verificacionModo = MercadoLibreModoSaveGuard.VerificarAsync(this, cancellationToken);
            var guardado = verificacionModo.IsCompletedSuccessfully
                ? GuardarSinGuardsAsync(acceptAllChangesOnSuccess, cancellationToken)
                : GuardarTrasVerificarModoAsync(verificacionModo, acceptAllChangesOnSuccess, cancellationToken);
            return calidad is null ? guardado : GuardarYRevalidarCalidadAsync(guardado, calidad, cancellationToken);
        }

        private async Task<int> GuardarYRevalidarCalidadAsync(
            Task<int> guardado, CalidadDatosAlGuardar.Tocados tocados, CancellationToken cancellationToken)
        {
            var filas = await guardado;
            var ids = CalidadDatosAlGuardar.Ids(tocados);
            if (Database.CurrentTransaction != null)
            {
                // Dentro de la transacción del llamador no se revalida: se hace al confirmarla (o nada, si se revierte).
                _calidadTrasConfirmar ??= new Dictionary<TheBuryProject.Models.Enums.EntidadMaestra, HashSet<int>>();
                foreach (var (entidad, deEsa) in ids)
                {
                    if (!_calidadTrasConfirmar.TryGetValue(entidad, out var acumulados))
                        _calidadTrasConfirmar[entidad] = acumulados = new HashSet<int>();
                    acumulados.UnionWith(deEsa);
                }
                return filas;
            }

            _revalidandoCalidad = true;
            try
            {
                await CalidadDatosAlGuardar.RevalidarAsync(this, ids, UsuarioAuditoria);
            }
            finally
            {
                _revalidandoCalidad = false;
            }
            return filas;
        }

        private Dictionary<TheBuryProject.Models.Enums.EntidadMaestra, HashSet<int>>? _calidadTrasConfirmar;

        /// <summary>
        /// Revalida lo guardado durante la transacción que se acaba de confirmar. Corre con un contexto y una conexión propios:
        /// este todavía tiene la transacción confirmada como actual. Nunca lanza: el negocio ya quedó confirmado.
        /// </summary>
        internal async Task RevalidarCalidadTrasConfirmarAsync()
        {
            var pendiente = _calidadTrasConfirmar;
            _calidadTrasConfirmar = null;
            if (pendiente == null || pendiente.Count == 0)
                return;
            try
            {
                await using var propio = new AppDbContext(_opciones, _httpContextAccessor);
                await CalidadDatosAlGuardar.RevalidarAsync(propio, pendiente, UsuarioAuditoria);
            }
            catch (Exception ex)
            {
                var fabrica = Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetInfrastructure<IServiceProvider>(this)
                    .GetService(typeof(Microsoft.Extensions.Logging.ILoggerFactory)) as Microsoft.Extensions.Logging.ILoggerFactory;
                if (fabrica != null)
                    Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(fabrica.CreateLogger("TheBuryProject.CalidadDatos"), ex,
                        "No se pudo revalidar Calidad de datos después de confirmar; la próxima revisión integral lo corrige.");
            }
        }

        internal void DescartarCalidadTrasConfirmar() => _calidadTrasConfirmar = null;

        private async Task<int> GuardarTrasVerificarModoAsync(Task verificacionModo, bool aceptar, CancellationToken cancellationToken)
        {
            await verificacionModo;
            return await GuardarSinGuardsAsync(aceptar, cancellationToken);
        }

        private Task<int> GuardarSinGuardsAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
        {
            var pendiente = ProyeccionSuspendida ? null : ProyeccionPrecios.Detectar(this);
            if (pendiente is null || pendiente.Vacio)
                return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

            return GuardarConProyeccionAsync(
                pendiente, acceptAllChangesOnSuccess,
                () => base.SaveChangesAsync(false, cancellationToken), cancellationToken);
        }

        private async Task<int> GuardarConProyeccionAsync(
            ProyeccionPrecios.Pendiente pendiente, bool aceptar, Func<Task<int>> guardar,
            CancellationToken cancellationToken)
        {
            // La proyección y el guardado comparten transacción para que el bloqueo dure hasta el commit. Una transacción
            // del llamador no se confirma acá.
            var propia = Database.IsRelational() && Database.CurrentTransaction == null
                ? await Database.BeginTransactionAsync(cancellationToken)
                : null;
            await using (propia)
            {
                await ProyeccionPrecios.AplicarAsync(this, pendiente, TokenMonetarioDeclarado, cancellationToken);
                var filas = await guardar();
                if (propia != null)
                    await propia.CommitAsync(cancellationToken);
                if (aceptar)
                    ChangeTracker.AcceptAllChanges();
                return filas;
            }
        }

        /// <summary>
        /// Interceptor para auditoría automática antes de guardar cambios
        /// </summary>
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var currentUser =
                _httpContextAccessor?.HttpContext?.User?.Identity?.Name ?? "System";

            foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    // Preservar valores explícitos (ej. imports) si ya vienen seteados.
                    if (entry.Entity.CreatedAt == default)
                        entry.Entity.CreatedAt = DateTime.UtcNow;

                    if (string.IsNullOrWhiteSpace(entry.Entity.CreatedBy))
                        entry.Entity.CreatedBy = currentUser;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.UpdatedAt = DateTime.UtcNow;
                    entry.Entity.UpdatedBy = currentUser;

                    entry.Property(e => e.CreatedAt).IsModified = false;
                    entry.Property(e => e.CreatedBy).IsModified = false;
                }
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
