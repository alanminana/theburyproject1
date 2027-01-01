using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data.Esquema;
using TheBuryProject.Models.Constants;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Inicializador de base de datos para crear roles, permisos y usuarios por defecto
    /// </summary>
    public static class DbInitializer
    {
        /// <summary>
        /// Inicializa roles, módulos, permisos y usuario administrador
        /// </summary>
        /// <returns>false si el esquema es incompatible con este código: en ese caso no se siembra nada.</returns>
        public static async Task<bool> Initialize(IServiceProvider serviceProvider, bool migracionesExplicitas = false)
        {
            using var scope = serviceProvider.CreateScope();
            var services = scope.ServiceProvider;

            try
            {
                var context = services.GetRequiredService<AppDbContext>();
                var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
                var logger = services.GetRequiredService<ILogger<Program>>();

                logger.LogInformation("Iniciando inicialización de base de datos...");

                var toleradas = VerificadorEsquema.LeerToleradas(services.GetRequiredService<IConfiguration>());

                // Una base con migraciones que este código no conoce no se migra ni se siembra (ni una que no se pudo leer; una nueva sigue de largo).
                var previo = await VerificadorEsquema.VerificarAntesDeMigrarAsync(context, toleradas);
                if (previo.Desconocidas.Count > 0)
                {
                    logger.LogCritical("Inicialización omitida, no se modificó nada: {Detalle}", previo.Describir());
                    return false;
                }

                // Base recién creada (o vacía): todavía no tiene historial de migraciones. Solo a ella se le ajustan los valores iniciales.
                var esBaseNueva = previo.Verificado && !previo.TieneHistorial;

                // Protección de bases reales: sin habilitación explícita no se migra una base con historial (ver MigracionesGuard).
                await MigracionesGuard.AsegurarAutorizadoAsync(context, services.GetRequiredService<IConfiguration>(), migracionesExplicitas);

                // Aplicar migraciones pendientes
                // Evitar intentar aplicar migraciones si las tablas ya existen pero falta la tabla __EFMigrationsHistory
                var connection = context.Database.GetDbConnection();
                await connection.OpenAsync();
                try
                {
                    using var cmd = connection.CreateCommand();
                    cmd.CommandText = "SELECT OBJECT_ID(N'dbo.AspNetRoles', N'U')";
                    var objId = await cmd.ExecuteScalarAsync();

                    var hasAspNetRoles = objId != null && objId != DBNull.Value;

                    var shouldMigrate = true;

                    if (hasAspNetRoles)
                    {
                        // Si existen las tablas de Identity, verificar si existe el historial de migraciones
                        try
                        {
                            cmd.CommandText = "SELECT COUNT(*) FROM [__EFMigrationsHistory]";
                            var countObj = await cmd.ExecuteScalarAsync();
                            var count = 0;
                            if (countObj != null && countObj != DBNull.Value)
                                count = Convert.ToInt32(countObj);

                            if (count == 0)
                            {
                                shouldMigrate = false;
                                logger.LogWarning("La base de datos contiene tablas de Identity pero no tiene entradas en __EFMigrationsHistory. Se omitirá ApplyMigrations para evitar conflictos.");
                            }
                        }
                        catch
                        {
                            // Si la consulta falla (por ejemplo, la tabla __EFMigrationsHistory no existe), evitar migrar
                            shouldMigrate = false;
                            logger.LogWarning("No se pudo leer __EFMigrationsHistory. Se omitirá ApplyMigrations para evitar conflictos con tablas existentes.");
                        }
                    }

                    if (shouldMigrate && hasAspNetRoles)
                    {
                        try
                        {
                            var knownMigrations = context.Database.GetMigrations().ToHashSet();
                            var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
                            var hasAnyKnown = appliedMigrations.Any(m => knownMigrations.Contains(m));
                            if (!hasAnyKnown)
                            {
                                shouldMigrate = false;
                                logger.LogWarning("El historial de migraciones no corresponde al proyecto actual. Se omitira ApplyMigrations para evitar conflictos.");
                            }
                        }
                        catch
                        {
                            shouldMigrate = false;
                            logger.LogWarning("No se pudo validar el historial de migraciones. Se omitira ApplyMigrations para evitar conflictos.");
                        }
                    }

                    if (shouldMigrate)
                    {
                        try
                        {
                            await context.Database.MigrateAsync();
                            logger.LogInformation("Migraciones aplicadas exitosamente");
                        }
                        catch (SqlException ex) when (ex.Number == 2714)
                        {
                            logger.LogWarning(ex, "Se omitieron migraciones porque ya existen tablas en la base de datos.");
                        }
                    }
                    else
                    {
                        logger.LogInformation("Se omitió la aplicación de migraciones porque ya existen tablas en la base de datos sin historial de migraciones.");
                    }
                }
                finally
                {
                    await connection.CloseAsync();
                }

                // Los casos que omiten la migración arriba (sin historial, error 2714) no deben terminar sembrando un esquema incompleto.
                var posterior = await VerificadorEsquema.VerificarAsync(context, toleradas);
                if (!posterior.EsCompatible)
                {
                    logger.LogCritical("No se siembran datos: {Detalle}", posterior.Describir());
                    return false;
                }

                // Una base nueva nace con la semilla de las migraciones (puntaje 0 = $200.000, 1 a 5 = $0), una grilla que la regla de
                // límites crecientes rechaza. Decisión del propietario: el crédito arranca cerrado, con los seis cupos en $0
                // (docs/cierre-credito-cupos-cero-20261122.md §1). Las bases existentes no se tocan.
                if (esBaseNueva)
                    await PonerCuposInicialesEnCeroAsync(context, logger);

                // Ejecutar seeder de roles, módulos y permisos
                await RolesPermisosSeeder.SeedAsync(context, roleManager);
                await SucursalesSeeder.SeedAsync(context, logger);
                await EnsureRoleMetadataAsync(context, roleManager, logger);
                await EnsurePlantillaContratoDefaultAsync(context, logger);
                // El sistema documental NO se siembra al arrancar: plantillas, reglas, paquetes y tipos se configuran a mano
                // (Configuración → Documentos). DocumentoSeeder.EnsureAsync queda como configuración de ejemplo para los tests.
                await Services.Documentos.DocumentoSeeder.AsegurarEmpresaAsync(context, logger);
                logger.LogInformation("Roles, módulos, permisos y sucursales inicializados exitosamente");

                // Crear usuario administrador si no existe (lee credenciales desde configuración/secret)
                await CreateAdminUserAsync(services, logger);

                logger.LogInformation("Inicialización de base de datos completada");
                return true;
            }
            catch (Exception ex)
            {
                var logger = services.GetRequiredService<ILogger<Program>>();
                if (ex is MigracionesNoAutorizadasException) logger.LogCritical("{Mensaje}", ex.Message); else logger.LogError(ex, "Error durante la inicialización de la base de datos");
                throw;
            }
        }

        /// <summary>Cupo de la semilla para el puntaje 0 (<c>HasData</c> de <see cref="PuntajeCreditoLimite"/>, Id 6).</summary>
        internal const decimal CupoSemillaPuntajeCero = 200000m;

        internal const string UsuarioSemilla = "System";

        /// <summary>
        /// Lleva a $0 el cupo del puntaje 0 solo si todavía tiene el valor de la semilla y lo escribió la semilla: lo que alguien haya
        /// editado no se toca. Idempotente: con el cupo ya en $0 no escribe nada. Devuelve si cambió algo.
        /// </summary>
        internal static async Task<bool> PonerCuposInicialesEnCeroAsync(AppDbContext context, ILogger logger)
        {
            // El importe se compara en memoria: SQLite (pruebas) guarda los decimales como texto.
            var semilla = (await context.PuntajesCreditoLimite
                    .Where(p => p.Puntaje == 0 && p.UsuarioActualizacion == UsuarioSemilla)
                    .ToListAsync())
                .Where(p => p.LimiteMonto == CupoSemillaPuntajeCero)
                .ToList();
            if (semilla.Count == 0)
                return false;

            foreach (var fila in semilla)
            {
                fila.LimiteMonto = 0m;
                fila.FechaActualizacion = DateTime.UtcNow;
            }

            await context.SaveChangesAsync();
            logger.LogInformation("Base nueva: el cupo inicial del puntaje 0 quedó en $0, como los puntajes 1 a 5.");
            return true;
        }

        private static async Task EnsureRoleMetadataAsync(
            AppDbContext context,
            RoleManager<IdentityRole> roleManager,
            ILogger logger)
        {
            var roles = await roleManager.Roles
                .AsNoTracking()
                .ToListAsync();

            var metadatas = await context.RolMetadatas
                .IgnoreQueryFilters()
                .ToDictionaryAsync(m => m.RoleId);

            var changes = false;

            foreach (var role in roles)
            {
                if (!metadatas.TryGetValue(role.Id, out var metadata))
                {
                    context.RolMetadatas.Add(new RolMetadata
                    {
                        RoleId = role.Id,
                        Descripcion = RolMetadataDefaults.GetDescripcion(role.Name),
                        Activo = true,
                        IsDeleted = false
                    });
                    changes = true;
                    continue;
                }

                if (metadata.IsDeleted)
                {
                    metadata.IsDeleted = false;
                    changes = true;
                }

                if (string.IsNullOrWhiteSpace(metadata.Descripcion))
                {
                    metadata.Descripcion = RolMetadataDefaults.GetDescripcion(role.Name);
                    changes = true;
                }
            }

            if (changes)
            {
                await context.SaveChangesAsync();
                logger.LogInformation("Metadata de roles sincronizada correctamente");
            }
        }

        /// <summary>
            /// Crea el usuario administrador por defecto con rol SuperAdmin.
        /// Lee credenciales desde IConfiguration: "Admin:Email" y "Admin:Password".
        /// En desarrollo, si no están definidas, se puede usar la contraseña por defecto (sólo dev).
        /// Nunca registra la contraseña en logs.
        /// </summary>
        internal static async Task CreateAdminUserAsync(IServiceProvider services, ILogger logger)
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var env = services.GetService<IWebHostEnvironment>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var context = services.GetRequiredService<AppDbContext>();

            var adminEmail = configuration["Admin:Email"] ?? "admin@thebury.com";
            var adminUserName = configuration["Admin:UserName"] ?? "admin";
            var adminPassword = configuration["Admin:Password"]; // debe venir de user-secrets / ENV
            var adminUser = await userManager.FindByNameAsync(adminUserName)
                ?? await userManager.FindByEmailAsync(adminEmail);
            // Con administración estructuralmente activa (un bloqueo de login no cuenta como ausencia) el arranque
            // no aprovisiona nada: una cuenta retirada, renombrada o con otro email no reaparece como SuperAdmin.
            if (adminUser == null && await HaySuperAdminUtilizableAsync(context))
            {
                logger.LogInformation("La cuenta administradora configurada no existe pero la instalación ya tiene un SuperAdmin activo: no se aprovisiona ninguna cuenta.");
                return;
            }
            if (env?.IsProduction() == true && adminUser == null)
            {
                TheBuryProject.Helpers.ProductionSecrets.Require(adminEmail, "Admin:Email");
                TheBuryProject.Helpers.ProductionSecrets.Require(adminPassword, "Admin:Password (primer despliegue)");
            }
            var sucursalDefault = await context.Sucursales
                .AsNoTracking()
                .Where(s => s.Activa)
                .OrderBy(s => s.Id)
                .FirstOrDefaultAsync(s => s.Nombre == SucursalesSeeder.GetDefaultSucursalName())
                ?? await context.Sucursales
                    .AsNoTracking()
                    .Where(s => s.Activa)
                    .OrderBy(s => s.Id)
                    .FirstOrDefaultAsync();

            // Fallback seguro: permitir el valor por defecto sólo en entorno Development
            if (adminUser == null && string.IsNullOrWhiteSpace(adminPassword))
            {
                if (env != null && env.IsDevelopment())
                {
                    adminPassword = "Admin123!"; // único fallback para desarrollo
                    logger.LogWarning("No se encontró Admin:Password en configuración. Usando contraseña por defecto SOLO en Development.");
                }
                else
                {
                    logger.LogWarning("No se creó el usuario administrador automático: 'Admin:Password' no está configurado en la configuración/variables de entorno.");
                    logger.LogWarning("Configure 'Admin:Password' mediante user-secrets o variable de entorno antes de ejecutar en producción.");
                    return;
                }
            }

            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminUserName,
                    Email = adminEmail,
                    EmailConfirmed = true,
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow,
                    SucursalId = sucursalDefault?.Id,
                    Sucursal = sucursalDefault?.Nombre
                };

                var (_, result) = await AprovisionarPrimerSuperAdminAsync(context, userManager, adminUser, adminPassword!, logger);

                if (!result.Succeeded)
                {
                    logger.LogError("Error al crear usuario administrador: {Errors}",
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                    if (env?.IsProduction() == true)
                        throw new InvalidOperationException("No se pudo crear el administrador inicial. Revisar la configuración de bootstrap.");
                }
            }
            else
            {
                logger.LogInformation("Usuario administrador ya existe: {UserName} ({Email})", adminUser.UserName, adminEmail);

                var adminUpdated = false;
                if (!string.Equals(adminUser.UserName, adminUserName, StringComparison.OrdinalIgnoreCase))
                {
                    var userNameOwner = await userManager.FindByNameAsync(adminUserName);
                    if (userNameOwner == null || userNameOwner.Id == adminUser.Id)
                    {
                        adminUser.UserName = adminUserName;
                        adminUpdated = true;
                    }
                    else
                    {
                        logger.LogWarning("No se pudo sincronizar el usuario administrador a '{UserName}' porque ya existe otro usuario con ese nombre.", adminUserName);
                    }
                }
                if (sucursalDefault != null &&
                    (adminUser.SucursalId != sucursalDefault.Id ||
                     !string.Equals(adminUser.Sucursal, sucursalDefault.Nombre, StringComparison.Ordinal)))
                {
                    adminUser.SucursalId = sucursalDefault.Id;
                    adminUser.Sucursal = sucursalDefault.Nombre;
                    adminUpdated = true;
                }

                // Verificar que tenga el rol SuperAdmin
                // Solo si la instalación no tiene ya administración utilizable: con otro SuperAdmin activo, una
                // degradación deliberada de la cuenta configurada no se revierte en cada arranque.
                if (!await userManager.IsInRoleAsync(adminUser, Roles.SuperAdmin))
                {
                    if (!await HaySuperAdminUtilizableAsync(context))
                    {
                        var rolExistente = await userManager.AddToRoleAsync(adminUser, Roles.SuperAdmin);
                        if (!rolExistente.Succeeded)
                        {
                            logger.LogError("No se pudo asignar el rol SuperAdmin al usuario existente {Email}: {Errors}",
                                adminEmail, string.Join(", ", rolExistente.Errors.Select(e => e.Description)));
                            throw new InvalidOperationException("No se pudo asignar el rol SuperAdmin a la cuenta administradora configurada.");
                        }
                        logger.LogInformation("Rol 'SuperAdmin' asignado al usuario existente {Email}", adminEmail);
                    }
                    else
                    {
                        logger.LogInformation("La cuenta {Email} no tiene el rol SuperAdmin y la instalación ya dispone de un SuperAdmin activo: no se reasigna.", adminEmail);
                    }
                }

                if (await RecuperarSuperAdminConfiguradoAsync(context, userManager, adminUser, logger))
                {
                    adminUpdated = true;
                }

                if (adminUpdated)
                {
                    await userManager.UpdateAsync(adminUser);
                    logger.LogInformation("Sucursal base sincronizada para usuario administrador {Email}", adminEmail);
                }
            }
        }

        /// <summary>
        /// Aprovisiona la primera cuenta SuperAdmin de una instalación sin administración activa. Atómico: usuario y rol
        /// se confirman juntos o ninguno (un fallo del rol lanza y revierte). En SQL Server serializa arranques
        /// concurrentes con un applock de transacción y re-verifica bajo el lock, de modo que no se crea una cuenta
        /// privilegiada si otra instancia ya la aprovisionó. Nunca registra la contraseña.
        /// </summary>
        internal static async Task<(bool Creado, IdentityResult Resultado)> AprovisionarPrimerSuperAdminAsync(
            AppDbContext context, UserManager<ApplicationUser> userManager, ApplicationUser adminUser, string adminPassword, ILogger logger)
        {
            await using var tx = await context.Database.BeginTransactionAsync();

            if (context.Database.IsSqlServer())
            {
                await context.Database.ExecuteSqlRawAsync(
                    "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'thebury:aprovisionar-superadmin', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 30000; " +
                    "IF @r < 0 THROW 50000, N'No se pudo obtener el bloqueo de aprovisionamiento del SuperAdmin.', 1;");
            }

            if (await HaySuperAdminUtilizableAsync(context))
            {
                logger.LogInformation("Otra instancia ya aprovisionó un SuperAdmin activo: no se crea la cuenta {UserName}.", adminUser.UserName);
                return (false, IdentityResult.Success);
            }

            var result = await userManager.CreateAsync(adminUser, adminPassword);
            if (!result.Succeeded) return (false, result);

            var rol = await userManager.AddToRoleAsync(adminUser, Roles.SuperAdmin);
            if (!rol.Succeeded)
            {
                logger.LogError("No se pudo asignar el rol SuperAdmin a {UserName}: {Errors}. Se revierte el aprovisionamiento.",
                    adminUser.UserName, string.Join(", ", rol.Errors.Select(e => e.Description)));
                context.Entry(adminUser).State = EntityState.Detached; // la BD se revierte al salir; no dejar la entidad rastreada
                throw new InvalidOperationException("No se pudo asignar el rol SuperAdmin al administrador inicial; el aprovisionamiento se revirtió.");
            }

            await tx.CommitAsync();
            logger.LogInformation("Usuario administrador creado con rol SuperAdmin: {UserName} ({Email})", adminUser.UserName, adminUser.Email);
            logger.LogWarning("⚠️ Credenciales provisionales creadas. Cambiar la contraseña inmediatamente si es necesario.");
            return (true, result);
        }

        /// <summary>Hay al menos una cuenta activa con el rol SuperAdmin asignado y activo.</summary>
        private static async Task<bool> HaySuperAdminUtilizableAsync(AppDbContext context)
        {
            var normalizado = Roles.SuperAdmin.ToUpperInvariant();
            return await (
                from u in context.Users.AsNoTracking()
                join ur in context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                join r in context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                join m in context.RolMetadatas.AsNoTracking() on r.Id equals m.RoleId into metadatos
                from m in metadatos.DefaultIfEmpty()
                where r.NormalizedName == normalizado && u.Activo && (m == null || m.Activo)
                select u.Id).AnyAsync();
        }

        /// <summary>
        /// Recuperación acotada: si la instalación quedó SIN ningún SuperAdmin activo (cuenta activa con el rol
        /// asignado y activo), la cuenta administradora configurada (Admin:UserName/Email, con el rol SuperAdmin)
        /// se reactiva y se desbloquea. Si hay al menos un SuperAdmin activo no toca nada: una baja deliberada
        /// no se revierte en cada arranque. No crea cuentas ni contraseñas.
        /// </summary>
        internal static async Task<bool> RecuperarSuperAdminConfiguradoAsync(
            AppDbContext context, UserManager<ApplicationUser> userManager, ApplicationUser adminUser, ILogger logger)
        {
            var haySuperAdminActivo = await HaySuperAdminUtilizableAsync(context);

            if (haySuperAdminActivo || !await userManager.IsInRoleAsync(adminUser, Roles.SuperAdmin))
                return false;

            adminUser.Activo = true;
            adminUser.FechaDesactivacion = null;
            adminUser.DesactivadoPor = null;
            adminUser.MotivoDesactivacion = null;
            adminUser.LockoutEnd = null;
            adminUser.AccessFailedCount = 0;

            // Si el rol mismo estaba inactivo, reactivar la cuenta no alcanza: seguiría sin haber un SuperAdmin utilizable.
            var normalizado = Roles.SuperAdmin.ToUpperInvariant();
            var metadata = await (
                from m in context.RolMetadatas
                join r in context.Roles on m.RoleId equals r.Id
                where r.NormalizedName == normalizado && !m.Activo
                select m).ToListAsync();
            foreach (var m in metadata) m.Activo = true;
            if (metadata.Count > 0) await context.SaveChangesAsync();

            logger.LogWarning("La instalación no tenía ningún SuperAdmin activo: se reactivó y desbloqueó la cuenta administradora configurada {UserName}.", adminUser.UserName);
            return true;
        }

        private static async Task EnsurePlantillaContratoDefaultAsync(AppDbContext context, ILogger logger)
        {
            var existe = await context.PlantillasContratoCredito.AnyAsync();
            if (existe)
                return;

            context.PlantillasContratoCredito.Add(new Models.Entities.PlantillaContratoCredito
            {
                Nombre                      = "Plantilla base",
                Activa                      = true,
                NombreVendedor              = "Nombre del vendedor / comercio",
                DomicilioVendedor           = "Domicilio del vendedor",
                DniVendedor                 = null,
                CuitVendedor                = null,
                CiudadFirma                 = "Ciudad",
                Jurisdiccion                = "Provincia",
                InteresMoraDiarioPorcentaje = 0m, // sin tasa por defecto: el interés por mora sale de los punitorios vigentes
                VigenteDesde                = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                VigenteHasta                = null,
                CreatedBy                   = "sistema",
                TextoContrato = @"CONTRATO DE COMPRAVENTA A CRÉDITO PERSONAL

En {{COMPRADOR_LOCALIDAD}}, el día {{FECHA_OPERACION}}, entre:

VENDEDOR: {{VENDEDOR_NOMBRE}}, con domicilio en {{VENDEDOR_DOMICILIO}}, CUIT {{VENDEDOR_CUIT}} (en adelante ""el Vendedor""),

y

COMPRADOR: {{COMPRADOR_NOMBRE}}, {{COMPRADOR_TIPO_DOCUMENTO}} {{COMPRADOR_DNI}}, con domicilio en {{COMPRADOR_DOMICILIO}}, localidad {{COMPRADOR_LOCALIDAD}}, teléfono {{COMPRADOR_TELEFONO}} (en adelante ""el Comprador""),

se conviene el siguiente contrato de compraventa a crédito:

CLÁUSULA 1 — OBJETO
El Vendedor vende al Comprador los siguientes bienes:

{{PRODUCTOS_DETALLE}}

Precio total de contado: {{PRECIO_TOTAL}}

CLÁUSULA 2 — PRECIO Y CONDICIONES DE PAGO
El Comprador abonará el precio en {{CANTIDAD_CUOTAS}} cuotas mensuales de {{VALOR_CUOTA}} cada una.
Total a pagar: {{SALDO_FINANCIADO}}

Plan de cuotas:
{{PLAN_CUOTAS}}

CLÁUSULA 3 — INTERÉS POR MORA
Respecto del atraso en el pago de cualquier cuota: {{INTERES_MORA_TEXTO}}.

CLÁUSULA 4 — JURISDICCIÓN
Las partes se someten a la jurisdicción de los tribunales ordinarios de {{VENDEDOR_DOMICILIO}}.

Número de contrato: {{NUMERO_CONTRATO}}
Emitido el: {{FECHA_HORA_EMISION}}
Operador: {{USUARIO_GENERACION}}",
                TextoPagare = @"PAGARÉ N° {{NUMERO_PAGARE}}

Monto: {{SALDO_FINANCIADO}}
En {{CANTIDAD_CUOTAS}} cuotas de {{VALOR_CUOTA}}

Yo, {{COMPRADOR_NOMBRE}}, {{COMPRADOR_TIPO_DOCUMENTO}} {{COMPRADOR_DNI}}, domiciliado en {{COMPRADOR_DOMICILIO}},

DEBO Y PAGARÉ a la orden de {{VENDEDOR_NOMBRE}} la suma indicada en las fechas establecidas en el plan de cuotas.

Fecha de emisión: {{FECHA_HORA_EMISION}}
Lugar de pago: {{VENDEDOR_DOMICILIO}}"
            });

            await context.SaveChangesAsync();
            logger.LogInformation("Plantilla de contrato base creada");
        }

        /// <summary>
        /// Crea usuarios de prueba para cada rol (solo en desarrollo)
        /// </summary>
        /// <summary>Las cuentas de prueba (contraseñas conocidas) solo se permiten en Development; sin información de entorno (host mínimo de pruebas) se permite.</summary>
        internal static bool PermiteUsuariosDePrueba(IWebHostEnvironment? entorno) => entorno == null || entorno.IsDevelopment();

        public static async Task CreateTestUsersAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var services = scope.ServiceProvider;
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var context = services.GetRequiredService<AppDbContext>();
            var logger = services.GetRequiredService<ILogger<Program>>();
            // Defensa en profundidad: estas cuentas tienen contraseñas conocidas. Los llamadores ya filtran por Development, pero la propia
            // rutina se niega a ejecutarse en cualquier otro entorno (Production, Staging) para que un llamador futuro no las cree por error.
            var entorno = services.GetService<IWebHostEnvironment>();
            if (!PermiteUsuariosDePrueba(entorno))
            {
                logger.LogWarning("Se ignoró la creación de usuarios de prueba: solo se permite en Development (entorno actual: {Entorno}).", entorno?.EnvironmentName);
                return;
            }

            var sucursalDefault = await context.Sucursales
                .AsNoTracking()
                .Where(s => s.Activa)
                .OrderBy(s => s.Id)
                .FirstOrDefaultAsync(s => s.Nombre == SucursalesSeeder.GetDefaultSucursalName())
                ?? await context.Sucursales
                    .AsNoTracking()
                    .Where(s => s.Activa)
                    .OrderBy(s => s.Id)
                    .FirstOrDefaultAsync();

            var testUsers = new[]
            {
                new { UserName = "administrador", Email = "administrador@thebury.com", Password = "Admin123!", Role = Roles.Administrador },
                new { UserName = "gerente", Email = "gerente@thebury.com", Password = "Gerente123!", Role = Roles.Gerente },
                new { UserName = "vendedor", Email = "vendedor@thebury.com", Password = "Vendedor123!", Role = Roles.Vendedor },
                new { UserName = "cajero", Email = "cajero@thebury.com", Password = "Cajero123!", Role = Roles.Cajero },
                new { UserName = "repositor", Email = "repositor@thebury.com", Password = "Repositor123!", Role = Roles.Repositor },
                new { UserName = "tecnico", Email = "tecnico@thebury.com", Password = "Tecnico123!", Role = Roles.Tecnico },
                new { UserName = "contador", Email = "contador@thebury.com", Password = "Contador123!", Role = Roles.Contador }
            };

            foreach (var testUser in testUsers)
            {
                var user = await userManager.FindByNameAsync(testUser.UserName)
                    ?? await userManager.FindByEmailAsync(testUser.Email);
                if (user == null)
                {
                    user = new ApplicationUser
                    {
                        UserName = testUser.UserName,
                        Email = testUser.Email,
                        EmailConfirmed = true,
                        Activo = true,
                        FechaCreacion = DateTime.UtcNow,
                        SucursalId = sucursalDefault?.Id,
                        Sucursal = sucursalDefault?.Nombre
                    };

                    var result = await userManager.CreateAsync(user, testUser.Password);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(user, testUser.Role);
                        logger.LogInformation("Usuario de prueba creado: {UserName} ({Email}) con rol {Role}",
                            testUser.UserName, testUser.Email, testUser.Role);
                    }
                }
                else
                {
                    var userUpdated = false;
                    if (!string.Equals(user.UserName, testUser.UserName, StringComparison.OrdinalIgnoreCase))
                    {
                        var userNameOwner = await userManager.FindByNameAsync(testUser.UserName);
                        if (userNameOwner == null || userNameOwner.Id == user.Id)
                        {
                            user.UserName = testUser.UserName;
                            userUpdated = true;
                        }
                    }

                    if (sucursalDefault != null &&
                        (user.SucursalId != sucursalDefault.Id ||
                         !string.Equals(user.Sucursal, sucursalDefault.Nombre, StringComparison.Ordinal)))
                    {
                        user.SucursalId = sucursalDefault.Id;
                        user.Sucursal = sucursalDefault.Nombre;
                        userUpdated = true;
                    }

                    if (userUpdated)
                    {
                        await userManager.UpdateAsync(user);
                    }
                }
            }

            logger.LogWarning("Usuarios de prueba creados - ⚠️ SOLO PARA DESARROLLO");
        }
    }
}
