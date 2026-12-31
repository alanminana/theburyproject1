using System.Globalization;
using AutoMapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TheBuryProject.Data;
using TheBuryProject.Data.Esquema;
using TheBuryProject.Extensions;
using TheBuryProject.Helpers;
using TheBuryProject.Hubs;
using TheBuryProject.Middleware;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// LOG-D-001: la consola incluye scopes (TraceId/SpanId del request) y hora UTC, de modo que el Request ID que ve el usuario
// en la página de error pueda buscarse en los logs.
builder.Logging.AddSimpleConsole(o =>
{
    o.IncludeScopes = true;
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "yyyy-MM-ddTHH:mm:ssZ ";
});

// Importación de maestros por consola: los servicios de dominio registran cada alta con su documento («Cliente creado …
// Documento …»). En miles de filas eso vuelca datos personales a la consola; el informe del importador ya trae lo necesario.
if (args.Contains("--importar-maestros"))
{
    builder.Logging.AddFilter("TheBuryProject.Services", LogLevel.Warning);
    builder.Logging.AddFilter("TheBuryProject.Services.ImportacionMaestros", LogLevel.Information);
}

// 0. Alícuota general de IVA (fallback interno, no visible en UI). Configurable por
// appsettings "Iva:PorcentajeDefault"; si no está definida se mantiene 21.
ProductoIvaResolver.Configurar(builder.Configuration.GetValue<decimal?>("Iva:PorcentajeDefault"));

// 1. Infra
builder.Services.AddHttpContextAccessor();

// 1.1 Data Protection: persistir claves para que los tokens cifrados de Mercado Libre,
// las cookies de autenticación y los tokens antiforgery sobrevivan a reinicios y se
// compartan entre instancias. En contenedores, montar un volumen en DataProtection:KeysPath.
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("TheBuryProject");
// En Testing se usa el almacén efímero por defecto (evita I/O y contención de
// claves entre tests de integración en paralelo). En el resto, persistir a disco.
if (!builder.Environment.IsEnvironment("Testing"))
{
    var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
    if (string.IsNullOrWhiteSpace(dataProtectionKeysPath))
    {
        dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, "keys");
    }
    Directory.CreateDirectory(dataProtectionKeysPath);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}

// P-02: activación de ENSAYO de CriterioFiscalV2 en una instancia aislada (solo Development; en cualquier otro entorno la clave aborta el arranque).
var ensayoCriterioFiscal = EnsayoCriterioFiscal.Resolver(builder.Environment, builder.Configuration[EnsayoCriterioFiscal.Clave]);
if (ensayoCriterioFiscal.HasValue)
{
    CriterioFiscalRegistry.ActivarEnsayo(ensayoCriterioFiscal.Value);
    Console.WriteLine($"[ENSAYO] CriterioFiscal vigente = {ensayoCriterioFiscal.Value} (instancia de ensayo; NO usar con datos reales).");
}

// P-02 / P6: activación PRODUCTIVA de CriterioFiscalV2 desde la fecha real de puesta en marcha (Fiscal:CriterioV2Desde). Sin la clave rige V1;
// un valor inválido impide arrancar. No aplica a operaciones ya emitidas: cada venta conserva la versión con la que se creó.
var criterioV2Desde = ActivacionCriterioFiscal.Resolver(builder.Configuration[ActivacionCriterioFiscal.Clave]);
var versionFiscalAlArrancar = CriterioFiscalRegistry.ConfigurarV2Desde(criterioV2Desde);
if (criterioV2Desde.HasValue)
{
    Console.WriteLine($"[FISCAL] Fiscal:CriterioV2Desde={criterioV2Desde.Value:O}; CriterioFiscal vigente en este proceso = V{versionFiscalAlArrancar}.");
    if (versionFiscalAlArrancar == CriterioFiscalRegistry.VersionInicial)
        Console.WriteLine("[FISCAL] AVISO: el instante configurado todavía no llegó; este proceso seguirá en V1 hasta el próximo reinicio posterior a ese instante (la versión no cambia en caliente).");
}

// 2. EF Core (evitar mezclar AddDbContext + AddDbContextFactory)
// Docker/produccion: la cadena base va sin credenciales y el login SQL dedicado llega por ErpDb:User / ErpDb:Password
// (SqlConnectionStringBuilder escapa cualquier caracter). Sin ErpDb:* se usa la cadena tal cual (LocalDB/Windows Auth en desarrollo).
var defaultConnectionString = ProductionSecrets.ConnectionString(builder.Configuration, builder.Environment.IsProduction());
if (builder.Environment.IsProduction() && !string.IsNullOrEmpty(builder.Configuration["MercadoLibre:ClientId"]))
    ProductionSecrets.Require(builder.Configuration["MercadoLibre:ClientSecret"], "MercadoLibre:ClientSecret");

// Laboratorio de dolarización: la copia de trabajo marcada solo puede usar su base exclusiva (ver LaboratorioGuard).
// En Testing no se valida la cadena al arrancar porque las pruebas reemplazan el DbContext; el interceptor sigue puesto,
// así que una conexión real armada con el registro de abajo también se rechaza.
var esLaboratorio = LaboratorioGuard.EsLaboratorio(
    builder.Configuration, builder.Environment.ContentRootPath, AppContext.BaseDirectory);
if (esLaboratorio && !builder.Environment.IsEnvironment("Testing"))
{
    LaboratorioGuard.VerificarArranque(builder.Environment.EnvironmentName, defaultConnectionString);
}

builder.Services.AddDbContextFactory<AppDbContext>(options =>
{
    options.UseSqlServer(defaultConnectionString);
    options.AddInterceptors(new GuardDdlFase4Interceptor(builder.Configuration));
    if (esLaboratorio)
        options.AddInterceptors(LaboratorioGuard.Interceptor);
});

// Si tu app ya inyecta AppDbContext en servicios/scopes (MVC), crealo desde el factory:
builder.Services.AddScoped<AppDbContext>(sp =>
    sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

// 3. Identity
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    // Contraseña
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = TheBuryProject.Helpers.IdentityPasswordPolicy.RequiredLength(
        builder.Environment.IsProduction(), builder.Configuration["Identity:Password:RequiredLength"]);

    // Bloqueo de cuenta
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // Usuario
    options.User.RequireUniqueEmail = true;

    // IMPORTANTE: NO requerir email confirmado para login (útil para testing)
    options.SignIn.RequireConfirmedEmail = false;
    options.SignIn.RequireConfirmedAccount = false;

    // El esquema real (migraciones) usa nvarchar(450) en las claves compuestas de AspNetUserLogins/Tokens.
    // Identity.UI fija MaxLengthForKeys=128 en runtime, lo que hacía divergir el modelo del snapshot;
    // EF Core 9+ lo trata como error (PendingModelChangesWarning) en MigrateAsync. 0 = sin límite explícito,
    // idéntico al modelo de diseño con el que se generaron las migraciones (sin cambio de esquema).
    options.Stores.MaxLengthForKeys = 0;
})
.AddRoles<IdentityRole>()
.AddSignInManager<TheBuryProject.Services.ActiveUserSignInManager>()
// Errores de Identity en español: Usuarios, Seguridad y la auditoría muestran su descripción (antes en inglés).
.AddErrorDescriber<TheBuryProject.Services.IdentityErrorDescriberEs>()
.AddEntityFrameworkStores<AppDbContext>();

// Revocación inmediata: un usuario con Activo=false pierde la sesión en el siguiente request.
// Se ejecuta ANTES del SecurityStampValidator estándar (que sólo revalida cada 30 min) y sin caché.
builder.Services.ConfigureApplicationCookie(options =>
{
    var securityStampValidator = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = async context =>
    {
        await TheBuryProject.Services.ActiveUserCookieValidator.ValidateAsync(context);
        if (context.Principal != null && securityStampValidator != null)
            await securityStampValidator(context);
    };
});

// Claims (factory + transformation)
builder.Services.AddScoped<IClaimsTransformation, PermissionClaimsTransformation>();

// 4. AutoMapper
// AutoMapper 16.1.1 no autodetectaba la variable de entorno con MapperConfiguration directo; desde 16.2.0 la usa como respaldo
// (el valor explicito de cfg.LicenseKey tiene prioridad). Se mantiene la lectura explicita aqui, que ademas cubre user-secrets.
// La key viene de configuracion externa (env AUTOMAPPER_LICENSE_KEY, user-secrets). Nunca se versiona ni se registra.
var autoMapperLicenseKey = builder.Configuration["AUTOMAPPER_LICENSE_KEY"];
builder.Services.AddSingleton<IMapper>(sp =>
{
    var loggerFactory = sp.GetService<ILoggerFactory>();
    var config = new MapperConfiguration(cfg =>
    {
        if (!string.IsNullOrWhiteSpace(autoMapperLicenseKey))
            cfg.LicenseKey = autoMapperLicenseKey;
        cfg.AddProfile<MappingProfile>();
        cfg.AddProfile<MercadoLibreMappingProfile>();
    }, loggerFactory);
    return config.CreateMapper();
});

// Fuente temporal única para reglas de negocio (Micro-lote 6). TimeProvider.System en producción;
// RelojComercial resuelve la fecha comercial de Argentina de forma portable.
// E2E/CI: con E2E:AcotarDiaComercial=true (solo docker-compose.ci.yml) el reloj no cruza la medianoche comercial del
// dia de arranque; sin esa clave es TimeProvider.System (ver TimeProviderDiaComercialAcotado).
var timeProviderApp = TimeProviderDiaComercialAcotado.Resolver(builder.Configuration, TimeProvider.System);
builder.Services.AddSingleton(timeProviderApp);
builder.Services.AddSingleton<IRelojComercial, RelojComercial>();

// 5. Servicios (DI)
builder.Services.AddCoreServices();
builder.Services.AddVentaServices();
builder.Services.AddCreditoServices();
builder.Services.AddTicketServices();
builder.Services.AddMercadoLibreModule(builder.Configuration);
builder.Services.AddMonedaModule();
builder.Services.AddGeografiaModule();

builder.Services.AddScoped<ICategoriaService, CategoriaService>();
builder.Services.AddScoped<IMarcaService, MarcaService>();
builder.Services.AddScoped<IProductoService, ProductoService>();
builder.Services.AddScoped<IProductoCreditoRestriccionService, ProductoCreditoRestriccionService>();
builder.Services.AddScoped<IProductoCreditoPersonalConfigService, ProductoCreditoPersonalConfigService>();
builder.Services.AddScoped<ICreditoRangoProductoService, CreditoRangoProductoService>();
builder.Services.AddScoped<ICreditoConfiguracionVentaService, CreditoConfiguracionVentaService>();
builder.Services.AddScoped<ICreditoSimulacionVentaService, CreditoSimulacionVentaService>();
builder.Services.AddScoped<ICreditoUiQueryService, CreditoUiQueryService>();
builder.Services.AddScoped<ICatalogLookupService, CatalogLookupService>();
builder.Services.AddScoped<ICatalogoService, CatalogoService>();
builder.Services.AddScoped<IPrecioHistoricoService, PrecioHistoricoService>();
builder.Services.AddScoped<IProveedorService, ProveedorService>();
builder.Services.AddScoped<IOrdenCompraService, OrdenCompraService>();
builder.Services.AddScoped<IMovimientoStockService, MovimientoStockService>();
builder.Services.AddScoped<IMovimientoStockReferenciaResolver, MovimientoStockReferenciaResolver>();
builder.Services.AddScoped<IClienteService, ClienteService>();
builder.Services.AddScoped<TheBuryProject.Services.ImportacionMaestros.ImportadorMaestrosService>();
builder.Services.AddScoped<TheBuryProject.Services.CalidadDatos.CalidadDatosService>();
builder.Services.AddScoped<TheBuryProject.Services.CalidadDatos.CorreccionCsvService>();
builder.Services.AddScoped<TheBuryProject.Services.Planillas.PlanillaService>();
builder.Services.AddScoped<TheBuryProject.Services.Planillas.ListadosPlanillaService>();
builder.Services.AddScoped<IGaranteService, GaranteService>();
builder.Services.AddScoped<IClienteReferenciaService, ClienteReferenciaService>();
builder.Services.AddScoped<ICuentaPorPagarService, CuentaPorPagarService>();
builder.Services.AddScoped<ITesoreriaService, TesoreriaService>();
builder.Services.AddScoped<IValoracionStockGerencialService, ValoracionStockGerencialService>();
builder.Services.AddScoped<ICreditoService, CreditoService>();
builder.Services.AddScoped<ICreditoLecturaConfiguracion>(sp => (CreditoService)sp.GetRequiredService<ICreditoService>());
builder.Services.AddScoped<IPagoCuotaBackfillService, PagoCuotaBackfillService>();
builder.Services.AddScoped<IConfiguracionPunitorioService, ConfiguracionPunitorioService>();
builder.Services.AddScoped<IPunitorioCalculator, PunitorioCalculator>();
builder.Services.AddScoped<IPunitorioService, PunitorioService>();
builder.Services.AddScoped<IVentaService, VentaService>();
// Fase 4.9 (circuito de permisos): edición de borradores propios (ventas.editdraft) y huella de la venta que revisó quien confirma.
builder.Services.AddScoped<IVentaEdicionAutorizacion, VentaEdicionAutorizacion>();
builder.Services.AddScoped<ConfirmacionEsperada>();
builder.Services.AddScoped<IVentaEnvioService, VentaEnvioService>();
builder.Services.AddScoped<IVentaCostoServiciosService, VentaCostoServiciosService>();
builder.Services.AddScoped<IServicioVentaPrecioService, ServicioVentaPrecioService>();
// Configuración → Inicio: resumen de solo lectura de lo que falta configurar.
builder.Services.AddScoped<IConfiguracionResumenService, ConfiguracionResumenService>();
builder.Services.AddScoped<IPrefijoNumeracionService, PrefijoNumeracionService>();
builder.Services.AddScoped<IConfiguracionPagoService, ConfiguracionPagoService>();
builder.Services.AddScoped<ICreditoPersonalConfiguracionGuardado, CreditoPersonalConfiguracionGuardado>();
builder.Services.AddScoped<IConfiguracionPagoGlobalAdminService, ConfiguracionPagoService>();
builder.Services.AddScoped<IConfiguracionPagoGlobalQueryService, ConfiguracionPagoGlobalQueryService>();
builder.Services.AddScoped<ICotizacionPagoCalculator, CotizacionPagoCalculator>();
builder.Services.AddScoped<ICotizacionService, CotizacionService>();
builder.Services.AddScoped<IBorradorCreditoVencimientoService, BorradorCreditoVencimientoService>();
builder.Services.AddScoped<ICotizacionConversionService, CotizacionConversionService>();
builder.Services.AddSingleton<ICotizacionPdfService, CotizacionPdfService>();
builder.Services.AddScoped<IPlantillaContratoCreditoService, PlantillaContratoCreditoService>();
builder.Services.AddScoped<IContratoVentaCreditoService, ContratoVentaCreditoService>();
builder.Services.AddScoped<IDescuentoVisibilidadService, DescuentoVisibilidadService>();
builder.Services.AddScoped<IClienteDatosContractualesService, ClienteDatosContractualesService>();

// Motor documental configurable (tipos, plantillas versionadas, reglas, paquetes, documentos emitidos)
builder.Services.AddScoped<IDocumentoNumeracionService, TheBuryProject.Services.Documentos.DocumentoNumeracionService>();
builder.Services.AddScoped<IPlanCuotasProyector, PlanCuotasProyector>();
builder.Services.AddScoped<TheBuryProject.Services.Documentos.IDocumentosEmitidosTracker, TheBuryProject.Services.Documentos.DocumentosEmitidosTracker>();
builder.Services.AddScoped<TheBuryProject.Services.Documentos.DocumentoContextoBuilder>();
builder.Services.AddScoped<IDocumentoContextoBuilder>(sp => sp.GetRequiredService<TheBuryProject.Services.Documentos.DocumentoContextoBuilder>());
// Fase 4.5 (C-12): vistas previas de PRUEBA de documentos de créditos en dólares (solo laboratorio; la emisión definitiva sigue bloqueada).
builder.Services.AddScoped<IDocumentoPruebaDolaresBuilder>(sp => sp.GetRequiredService<TheBuryProject.Services.Documentos.DocumentoContextoBuilder>());
builder.Services.AddScoped<IDocumentoPdfService, TheBuryProject.Services.Documentos.DocumentoPdfService>();
builder.Services.AddScoped<IDocumentoService, TheBuryProject.Services.Documentos.DocumentoService>();
builder.Services.AddScoped<IDocumentoConfiguracionService, TheBuryProject.Services.Documentos.DocumentoConfiguracionService>();
builder.Services.AddScoped<IConfiguracionMoraService, ConfiguracionMoraService>();
builder.Services.AddScoped<IRolService, RolService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<IGuardiaPrivilegiosService, GuardiaPrivilegiosService>();
builder.Services.AddScoped<ISeguridadAuditoriaService, SeguridadAuditoriaService>();
builder.Services.AddScoped<ITerminosCondicionesService, TerminosCondicionesService>();

builder.Services.AddScoped<IPrecioService, PrecioService>();
builder.Services.AddScoped<IPrecioVigenteResolver, PrecioVigenteResolver>();

builder.Services.AddScoped<IChequeService, ChequeService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IMoraService, MoraService>();
builder.Services.AddScoped<IDocumentoClienteService, DocumentoClienteService>();
builder.Services.AddScoped<IAlertaStockService, AlertaStockService>();
builder.Services.AddScoped<IConfiguracionRentabilidadService, ConfiguracionRentabilidadService>();
builder.Services.AddScoped<IConfiguracionActualizacionDatosClienteService, ConfiguracionActualizacionDatosClienteService>();
builder.Services.AddScoped<IReporteService, ReporteService>();
builder.Services.AddScoped<IAutorizacionService, AutorizacionService>();
builder.Services.AddScoped<IDevolucionService, DevolucionService>();
builder.Services.AddScoped<INotaCreditoFiscalExternaService, NotaCreditoFiscalExternaService>();
builder.Services.AddScoped<ICajaService, CajaService>();
builder.Services.AddScoped<IChequeRecibidoService, CajaService>();
builder.Services.AddScoped<ICajaVendedorService, CajaVendedorService>();
builder.Services.AddScoped<INotificacionService, NotificacionService>();
builder.Services.AddScoped<IDocumentacionService, DocumentacionService>();
builder.Services.AddScoped<IClienteLookupService, ClienteLookupService>();
builder.Services.AddScoped<IProductoUnidadService, ProductoUnidadService>();
builder.Services.AddScoped<VentaViewBagBuilder>();

// 5.4 BCRA Central de Deudores. La dirección es siempre la API real; E2E:BcraBaseUrl (solo el overlay de QA
// scripts/qa/bcra-sim) la cambia por el simulador de las regresiones y cualquier otro valor impide el arranque.
var bcraEndpoint = BcraEndpoint.Resolver(builder.Configuration);
builder.Services.AddSingleton(bcraEndpoint);
builder.Services.AddHttpClient<ISituacionCrediticiaBcraService, SituacionCrediticiaBcraService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
});

// 5.5 SignalR
TheBuryProject.Security.CspOptionsRegistration.AddCspOptions(builder.Services, builder.Configuration);
builder.Services.AddSignalR();

// 5.7 Rate limiting: protege el webhook anónimo de Mercado Libre de floods que
// inflen la tabla de eventos. Límite holgado para no afectar tráfico legítimo.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // D-05: /csp-report es anónimo; un límite por IP evita que inunde el log.
    options.AddPolicy(TheBuryProject.Security.CspPolicy.PoliticaRateLimit, ctx =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            { Window = TimeSpan.FromMinutes(1), PermitLimit = 30, QueueLimit = 0 }));
    options.AddFixedWindowLimiter("mercadolibre-webhook", o =>
    {
        o.Window = TimeSpan.FromMinutes(1);
        o.PermitLimit = 1000;
        o.QueueLimit = 0;
    });
});

// 5.8 Health checks. Liveness y readiness separados por tag:
//   live  -> solo prueba que el proceso ASP.NET responde; NO depende de SQL ni de nada externo.
//   ready -> ademas verifica que AppDbContext puede conectarse a SQL Server (CanConnectAsync: abre la conexion configurada, no lee ni escribe datos)
//            y que el historial de migraciones es compatible con este código (Data/Esquema; docs/compatibilidad-esquema.md).
builder.Services.AddHealthChecks()
    .AddCheck<EsquemaHealthCheck>("esquema", tags: new[] { "ready" })
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "live" })
    .AddDbContextCheck<AppDbContext>("sqlserver", failureStatus: HealthStatus.Unhealthy, tags: new[] { "ready" });
// Con SQL caido el connect puede colgar hasta el timeout de SqlClient (15 s); el check se corta antes que el timeout del HEALTHCHECK de Docker (5 s).
builder.Services.Configure<HealthCheckServiceOptions>(options =>
{
    foreach (var registration in options.Registrations.Where(r => r.Name == "sqlserver"))
    {
        registration.Timeout = TimeSpan.FromSeconds(4);
    }
});

// 5.6 Background services (están bien: crean scope por iteración)
builder.Services.AddHostedService<MoraBackgroundService>();
builder.Services.AddHostedService<AcuerdoIncumplimientoBackgroundService>();
builder.Services.AddHostedService<BorradorCreditoVencimientoBackgroundService>();
builder.Services.AddHostedService<AlertaStockBackgroundService>();
builder.Services.AddHostedService<DocumentoVencidoBackgroundService>();
builder.Services.AddHostedService<CotizacionVencimientoBackgroundService>();

// 5.9 Compatibilidad de esquema (independiente de Database:InitializeOnStartup). Mientras no sea compatible la app no atiende y los
// servicios de fondo no arrancan. Testing usa SQLite sin historial de migraciones: es el único entorno que nace compatible.
// Debe quedar después del último AddHostedService (incluidos los de AddMercadoLibreModule y AddMonedaModule).
builder.Services.CondicionarHostedServicesAlEsquema();
builder.Services.AddSingleton(new EstadoEsquema(compatibleDeEntrada: builder.Environment.IsEnvironment("Testing")));
builder.Services.AddHostedService<MonitorEsquemaHostedService>();

// 6. MVC
// Binder decimal invariante-flexible global: los inputs type="number" postean con punto
// y el binding por cultura del servidor (es-AR) multiplicaba x100. Ver DecimalModelBinderProvider.
var mvcBuilder = builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new DecimalModelBinderProvider());
    // Mismo problema que el decimal de arriba pero para <input type="date">: siempre
    // postea ISO 8601 sin importar la cultura del navegador (ver DateOnlyModelBinder).
    options.ModelBinderProviders.Insert(0, new DateOnlyModelBinderProvider());
    // Abre como PDF los documentos emitidos por cualquier acción que termine redirigiendo (cobro, confirmación, entrega…).
    options.Filters.Add<TheBuryProject.Filters.DocumentosEmitidosFilter>();
    // Deja en la auditoría de Seguridad cada cambio que hace una persona (toda acción que no sea GET y termine bien).
    options.Filters.Add<TheBuryProject.Filters.RegistroAccionesFilter>();

    // Mensajes de binding en español: sin esto un campo vacío o un valor de otro tipo mostraba "The value '' is invalid."
    // en inglés (p. ej. proveedor sin elegir en una orden de compra, o un valor de enum inexistente).
    var mensajes = options.ModelBindingMessageProvider;
    mensajes.SetValueMustNotBeNullAccessor(_ => "Este campo es obligatorio");
    mensajes.SetMissingBindRequiredValueAccessor(campo => $"Falta completar {campo}");
    mensajes.SetMissingKeyOrValueAccessor(() => "Falta completar un valor obligatorio");
    mensajes.SetMissingRequestBodyRequiredValueAccessor(() => "La solicitud llegó vacía");
    mensajes.SetValueIsInvalidAccessor(valor => string.IsNullOrWhiteSpace(valor)
        ? "Falta completar un campo obligatorio"
        : $"El valor '{valor}' no es válido");
    mensajes.SetAttemptedValueIsInvalidAccessor((valor, campo) => string.IsNullOrWhiteSpace(valor)
        ? $"{campo} es obligatorio"
        : $"El valor '{valor}' no es válido para {campo}");
    mensajes.SetUnknownValueIsInvalidAccessor(campo => $"El valor ingresado no es válido para {campo}");
    mensajes.SetValueMustBeANumberAccessor(campo => $"{campo} debe ser un número");
    mensajes.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número");
    mensajes.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido");
    mensajes.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor ingresado no es válido");
});
if (builder.Environment.IsDevelopment())
    mvcBuilder.AddRazorRuntimeCompilation();

// Rework visual Mercado Libre: el MercadoLibreController sirve las vistas de
// /Views/MercadoLibre1/ (copia exacta del standalone) con fallback al folder original.
mvcBuilder.AddRazorOptions(options =>
    options.ViewLocationExpanders.Add(new TheBuryProject.Extensions.MercadoLibre1ViewLocationExpander()));

// 7. Razor Pages (Identity UI). SEC-04: del área Identity solo se sirven las páginas de la lista blanca; el resto responde 404.
builder.Services.AddRazorPages(options => options.Conventions.AddAreaFolderApplicationModelConvention(
    "Identity", "/", TheBuryProject.Areas.Identity.Pages.PaginasIdentityPermitidas.DeshabilitarLasDemas));

// 7.1 Deny-by-default: cualquier controller/página nueva que se olvide de declarar
// [Authorize]/[PermisoRequerido] queda exigiendo autenticación por defecto, en vez de
// quedar completamente abierta (ver auditoría de permisos, hallazgo estructural). No
// reemplaza a [PermisoRequerido] (que exige el permiso granular específico), es la red
// de seguridad mínima para lo que ningún atributo cubre todavía. Los endpoints que deben
// ser públicos (Home, Login/AccessDenied de Identity, health checks, webhook de Mercado
// Libre) declaran [AllowAnonymous] explícito.
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// PUN-ML9-E: el JS de pago múltiple (fetch con body JSON) manda el antiforgery token en el
// header "RequestVerificationToken" — sin HeaderName configurado, [ValidateAntiForgeryToken]
// sólo mira Request.Form (inexistente en un POST application/json) y rechaza cualquier envío con
// 400, sin importar qué token se mande. Bug real preexistente (nunca funcionó en un navegador
// real), no introducido por esta superficie: se corrige acá, globalmente, porque es la única
// forma correcta de que un fetch JSON pase antiforgery en ASP.NET Core.
// Las cookies de antiforgery y de TempData no llevaban `Secure` aun detrás de HTTPS (verificado con la pila Docker + Caddy).
// SameAsRequest respeta X-Forwarded-Proto (UseForwardedHeaders): Secure bajo HTTPS y sin Secure en desarrollo con HTTP.
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});
builder.Services.Configure<Microsoft.AspNetCore.Mvc.CookieTempDataProviderOptions>(options =>
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

// Compresion de estaticos de texto (css/js/svg) — MOBILE-DEBT-01. tailwind.css pesa 230 KB y en redes
// moviles se nota. Solo estos tipos: HTML y JSON quedan fuera a proposito (pueden reflejar tokens antiforgery;
// comprimirlos sobre HTTPS abre BREACH). Los estaticos no llevan secretos, asi que EnableForHttps es seguro.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = new[] { "text/css", "text/javascript", "application/javascript", "image/svg+xml" };
});

// 7.1 Forwarded Headers (detras de Caddy). Solo se confia en cabeceras que llegan de los proxies conocidos:
// loopback (default del framework) + las redes CIDR de "ForwardedHeaders:KnownNetworks" (la subred de la red Docker
// bury-net, fijada en docker-compose.yml). NO se usa ASPNETCORE_FORWARDEDHEADERS_ENABLED porque vacia las listas y confia en cualquiera.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.ForwardLimit = 1; // un solo salto: Caddy
    var knownNetworks = builder.Configuration["ForwardedHeaders:KnownNetworks"];
    foreach (var cidr in (knownNetworks ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
    }
});

// Cultura de la aplicación: es-AR FIJA, no la del sistema operativo. La aplicación nació en Windows (es-AR), pero en el
// contenedor Linux (despliegue Docker) el SO no tiene cultura y .NET usa la invariante: los importes salían como
// «¤181,500.00» y las fechas en formato invariante en todas las pantallas, PDF y exportes. P-07 (2026-11-14).
// El navegador NO elige la cultura (se quitan los proveedores por Accept-Language/cookie): el sistema es de una sola plaza.
var culturaApp = new CultureInfo("es-AR");
CultureInfo.DefaultThreadCurrentCulture = culturaApp;
CultureInfo.DefaultThreadCurrentUICulture = culturaApp;

var app = builder.Build();
if (timeProviderApp is TimeProviderDiaComercialAcotado acotado)
{
    app.Logger.LogWarning("E2E:AcotarDiaComercial activo: el reloj comercial no pasa de {LimiteUtc:O}. Solo para el stack de CI.", acotado.LimiteUtc);
}
if (bcraEndpoint.EsSimulador)
{
    app.Logger.LogWarning("E2E:BcraBaseUrl activo: la situación crediticia se consulta al simulador de las regresiones {Simulador}. Solo para las pilas de QA.", bcraEndpoint.BaseUri);
}

// 7.2 Modo `--migrate` (servicio one-shot `migrate` de docker-compose): aplica migraciones + seeds con el usuario de migracion
// (ErpDb:User = ERP_MIGRATION_USER, con DDL) y termina SIN levantar Kestrel ni background services. Exit 0 = OK, 1 = fallo.
if (args.Contains("--migrate"))
{
    return await DbMigrationRunner.RunAsync(app);
}

// 7.2 bis Modo `--importar-maestros`: importa un paquete de maestros (validar, simular o aplicar) y termina, sin levantar Kestrel.
// Aplicar exige --base y --confirmar (ver ImportacionMaestrosCli y docs/importacion-maestros/).
if (args.Contains("--importar-maestros"))
{
    return await TheBuryProject.Services.ImportacionMaestros.ImportacionMaestrosCli.RunAsync(app, args);
}

// 7.3 Modo `--configurar-documentos`: crea (idempotente, sin pisar lo existente) la configuración documental de la venta a
// crédito (tipos, plantillas v1, paquete "Documentación de Crédito" y reglas) y termina. No corre al iniciar la app. Lo único
// que cambia de lo existente: una plantilla que sigue con un texto por defecto anterior, sin editar, recibe una versión nueva
// con el texto corregido (la anterior queda en el historial; ver DocumentoConfiguracionCredito.ActualizarTextosPorDefectoAsync).
if (args.Contains("--configurar-documentos"))
{
    using var scopeDocumentos = app.Services.CreateScope();
    var contextoDocumentos = scopeDocumentos.ServiceProvider.GetRequiredService<TheBuryProject.Data.AppDbContext>();
    var loggerDocumentos = scopeDocumentos.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ConfiguracionDocumental");
    var toleradas = VerificadorEsquema.LeerToleradas(app.Configuration);
    // Antes de escribir nada: una base más nueva que este código no se toca.
    var previo = await VerificadorEsquema.VerificarAntesDeMigrarAsync(contextoDocumentos, toleradas);
    if (previo.Desconocidas.Count > 0)
    {
        loggerDocumentos.LogCritical("No se configuran documentos: {Detalle}", previo.Describir());
        return 1;
    }
    // Aplica migraciones: exige habilitación explícita igual que el arranque (Database:AllowMigrations=true).
    await TheBuryProject.Data.MigracionesGuard.AsegurarAutorizadoAsync(contextoDocumentos, app.Configuration);
    await contextoDocumentos.Database.MigrateAsync();
    var posterior = await VerificadorEsquema.VerificarAsync(contextoDocumentos, toleradas);
    if (!posterior.EsCompatible)
    {
        loggerDocumentos.LogCritical("No se configuran documentos: {Detalle}", posterior.Describir());
        return 1;
    }
    var resumenDocumentos = await TheBuryProject.Services.Documentos.DocumentoConfiguracionCredito.ConfigurarAsync(contextoDocumentos, loggerDocumentos);
    Console.WriteLine(resumenDocumentos);
    return 0;
}

// T2-08: la licencia de AutoMapper se valida en segundo plano al construir la configuración, y el IMapper es un singleton perezoso: sin esto,
// la validación corría recién con la primera página que lo usa y el control del despliegue (licencias.md, paso 3.4) podía leer un log sin
// ningún mensaje de licencia, igual que con una clave válida. Construirlo acá la dispara al iniciar. Con la categoría
// LuckyPennySoftware.AutoMapper.License en Information (appsettings.json) una clave válida deja su línea con el vencimiento.
_ = app.Services.GetRequiredService<IMapper>();

// 8. Pipeline
// Forwarded Headers PRIMERO: todo lo que dependa de Request.Scheme/Host/RemoteIp (HSTS, redirects, cookies, auth, audit) lo necesita ya resuelto.
app.UseForwardedHeaders();

// Security headers (defensa básica). CSP (D-05): Csp:Mode = Off (defecto) / ReportOnly / Enforce; ver docs/seguridad-web.md.
// No activar Enforce sin haber medido ReportOnly en un entorno aislado.
app.UseMiddleware<TheBuryProject.Security.CspMiddleware>();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "SAMEORIGIN";
    headers["Referrer-Policy"] = "no-referrer";
    headers["X-Permitted-Cross-Domain-Policies"] = "none";
    await next();
});

// Esquema incompatible: 503 genérico antes de estáticos, autenticación y controllers (solo pasa /health/*).
app.UseMiddleware<EsquemaIncompatibleMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

// 404 sin cuerpo en navegación HTML (FE-D-002): se muestra una página con el layout del sistema. Las llamadas
// AJAX/fetch y /api conservan su 404 vacío; el código de estado HTTP se mantiene (re-ejecución, no redirección).
app.UseWhen(
    ctx => HttpMethods.IsGet(ctx.Request.Method)
        && !ctx.Request.Path.StartsWithSegments("/api")
        && !string.Equals(ctx.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
        && ctx.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/Estado", "?code={0}"));

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
}

// La redireccion HTTP->HTTPS la hace Caddy (borde TLS). Kestrel solo escucha HTTP interno y no tiene puerto HTTPS,
// por lo que UseHttpsRedirection() no puede resolver a donde redirigir ("Failed to determine the https port"): se
// registra solo si se configura explicitamente un puerto HTTPS (HTTPS_PORT / ASPNETCORE_HTTPS_PORT), p. ej. Kestrel con TLS propio.
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing")
    && !string.IsNullOrWhiteSpace(app.Configuration["HTTPS_PORT"]))
{
    app.UseHttpsRedirection();
}
app.UseResponseCompression();

// Documentos de clientes (DNI, comprobantes) se guardan bajo wwwroot con nombre predecible
// ({ClienteId}_{Tipo}_{timestamp}); bloqueado ANTES de UseStaticFiles para que solo sean accesibles
// vía DocumentoClienteController.Descargar (autenticado + permiso "clientes.viewdocs"), que lee el
// archivo directo del disco sin pasar por este middleware.
// Adjuntos de tickets (COM-S-005): mismo bloqueo; solo se entregan vía TicketController.DescargarAdjunto
// (autenticado + permiso "tickets.view", por identificador de adjunto).
// En Windows el sistema de archivos normaliza "tickets." / "tickets " a "tickets" y admite nombres 8.3
// ("TICKET~1"), por lo que StartsWithSegments solo no alcanza: se normalizan los segmentos antes de comparar.
static bool EsRutaDeUploadsPrivados(PathString path)
{
    var valor = path.Value ?? string.Empty;

    // Kestrel decodifica %5c a backslash pero su normalizacion de '.'/'..' solo conoce '/', y en Windows el proveedor
    // de archivos trata el backslash como separador ('/uploads%5c.%5ctickets/x' llegaba a disco). Ninguna URL legitima
    // del sitio lleva backslash: se rechaza de plano en lugar de intentar reinterpretarlo.
    if (valor.Contains((char)92))
        return true;

    // Se resuelven '.'/'..' a mano antes de comparar (una ruta que no empieza por /uploads puede terminar ahi).
    var pila = new List<string>();
    foreach (var crudo in valor.Split('/', StringSplitOptions.RemoveEmptyEntries))
    {
        if (crudo == ".") continue;
        if (crudo == "..")
        {
            if (pila.Count > 0) pila.RemoveAt(pila.Count - 1);
            continue;
        }
        var segmento = crudo.TrimEnd('.', ' ');
        if (segmento.Length == 0) continue;     // "...", ". ": el sistema de archivos los reduce a vacio
        pila.Add(segmento);
    }

    if (pila.Count < 2 || !pila[0].Equals("uploads", StringComparison.OrdinalIgnoreCase))
        return false;

    return pila[1].Equals("tickets", StringComparison.OrdinalIgnoreCase)
        || pila[1].Equals("documentos-clientes", StringComparison.OrdinalIgnoreCase)
        || pila[1].Contains('~');
}

app.Use(async (context, next) =>
{
    if (EsRutaDeUploadsPrivados(context.Request.Path))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseStaticFiles(new StaticFileOptions
{
    // Cache explicito de estaticos (MOBILE-DEBT-01): sin Cache-Control cada visita revalida y en redes moviles
    // el costo se nota. Las URLs con ?v=<hash> (asp-append-version) cambian cuando cambia el contenido, asi que
    // pueden ser inmutables; las fuentes locales no llevan version, por eso solo 30 dias.
    OnPrepareResponse = context =>
    {
        var request = context.Context.Request;
        if (request.Query.ContainsKey("v"))
        {
            context.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
        else if (request.Path.StartsWithSegments("/fonts"))
        {
            context.Context.Response.Headers.CacheControl = "public,max-age=2592000";
        }
    }
});

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culturaApp),
    SupportedCultures = new List<CultureInfo> { culturaApp },
    SupportedUICultures = new List<CultureInfo> { culturaApp },
    RequestCultureProviders = new List<IRequestCultureProvider>()
});

app.UseRouting();

app.UseRateLimiter();

// 8.1 Ver TransientDbUnavailableMiddleware: SQL caído/reiniciando no debe verse como un 500 genérico.
// Antes de Auth porque PermissionClaimsTransformation (dentro de UseAuthentication) es el punto más
// probable donde una caída transitoria de SQL se manifiesta primero en cada request autenticado.
app.UseMiddleware<TheBuryProject.Middleware.TransientDbUnavailableMiddleware>();

// 9. Auth
app.UseAuthentication();
app.UseMiddleware<TerminosCondicionesMiddleware>();
app.UseMiddleware<AuditMiddleware>();
app.UseAuthorization();

// 10. Routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();
app.MapHub<NotificacionesHub>("/hubs/notificaciones");
TheBuryProject.Security.CspReportEndpoint.MapCspReport(app);
// Respuesta de texto plano (Healthy/Unhealthy) sin detalle de checks ni excepciones; Unhealthy -> 503.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();

// 13. Init DB
// Docker/produccion: `Database:InitializeOnStartup=false` (el servicio `migrate` ya aplico migraciones y seeds; el usuario SQL de `app`
// no tiene DDL). Por defecto (LocalDB / desarrollo Windows) sigue inicializando al arrancar, como siempre.
if (!app.Environment.IsEnvironment("Testing") && !app.Configuration.GetValue("Database:InitializeOnStartup", true))
{
    app.Logger.LogInformation("Database:InitializeOnStartup=false: la app no ejecuta migraciones ni seeds (lo hace el servicio migrate).");
}
else if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        // false: esquema incompatible; no se sembró nada y la app queda bloqueada (ver abajo).
        var inicializada = await DbInitializer.Initialize(services);

        if (inicializada && app.Environment.IsDevelopment())
        {
            await DbInitializer.CreateTestUsersAsync(services);
        }
    }
    catch (TheBuryProject.Data.MigracionesNoAutorizadasException)
    {
        // Ya registrado como Critical por DbInitializer. Nunca seguir arrancando con el esquema desactualizado, en ningún entorno.
        return 1;
    }
    catch (Exception ex)
    {
        // En desarrollo es mejor fallar rápido: evita que la app quede "arrancada" pero rota
        // (background services y pantallas van a seguir fallando sin DB).
        if (app.Environment.IsDevelopment())
        {
            logger.LogError(ex, "Error durante la inicialización de la base de datos");
            throw;
        }

        // Fuera de desarrollo también se falla cerrado: antes la app seguía viva (live=200, ready=503) con los servicios en segundo
        // plano corriendo contra una base ausente/inaccesible, sin reintentar jamás la inicialización ni salir (un supervisor con
        // `restart: unless-stopped` no lo detectaba). Con exit 1 el supervisor reintenta y el fallo queda a la vista.
        // No aplica con Database:InitializeOnStartup=false (despliegue Docker/servidor real): ahí no se inicializa nada.
        logger.LogCritical(ex, "Error durante la inicialización de la base de datos: el arranque se detiene (exit 1). Verificar que la base exista y sea accesible.");
        return 1;
    }
}

// Primera comprobación antes de escuchar: con la base al día no hay ninguna ventana de 503. Si falla, MonitorEsquema reintenta.
if (!app.Environment.IsEnvironment("Testing"))
{
    await ComprobacionEsquema.EjecutarAsync(app.Services);
}

app.Run();
return 0;

public partial class Program { }
