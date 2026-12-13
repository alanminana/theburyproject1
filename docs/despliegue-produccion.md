# Despliegue a producción — TheBuryProject

Guía operativa para llevar el ERP a producción de forma segura. Complementa el
hardening aplicado en código (DataProtection, headers, rate limiting, health check).

> Para instalar, actualizar o recuperar un servidor seguir [instalacion-servidor.md](instalacion-servidor.md) y
> [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md). Este documento es la referencia de configuración y hardening.

## 1. Variables de entorno / secretos (obligatorias)

Nunca commitear secretos. Proveer por variables de entorno, user-secrets o el
gestor de secretos de la plataforma. Claves esperadas:

| Clave | Descripción |
|-------|-------------|
| `ConnectionStrings__DefaultConnection` | Cadena de conexión a SQL Server de producción. |
| `ErpDb__User` / `ErpDb__Password` | Obligatorios en Production, sin `sa` ni `CHANGE_ME`. Se aplican sobre la cadena base sin credenciales mediante `SqlConnectionStringBuilder`. Development/Testing mantienen LocalDB/Windows Auth. |
| `Admin__Email` | Email del usuario administrador inicial (SuperAdmin). |
| `Admin__Password` | Obligatoria en Production si el administrador todavía no existe; su ausencia impide completar el bootstrap. Retirarla después del primer login y cambio de contraseña. Un administrador existente permite migrar sin este secreto. |
| `Admin__UserName` | (Opcional) username del admin; default `admin`. |
| `MercadoLibre__ClientId` | App ID de Mercado Libre. |
| `MercadoLibre__ClientSecret` | Secret de la app de Mercado Libre. |
| `MercadoLibre__RedirectUri` | URL pública de callback OAuth (debe coincidir con la app ML). |
| `DataProtection__KeysPath` | Ruta persistente para las claves de Data Protection (ver §3). |

> En contenedor usar `__` (doble guion bajo) como separador de sección.

Inventario, separación por servicio, permisos de archivos, rotación y evidencia de pruebas:
[Secretos y configuración sensible](secretos-produccion.md). User-secrets se reserva para Development.

## 2. Base de datos

- **Docker**: las migraciones y seeds (roles, permisos, sucursales, plantilla de contrato, usuario admin si
  `Admin:Password` está configurado) los ejecuta el servicio one-shot `migrate` (`TheBuryProyect.dll --migrate`,
  mismo `DbInitializer`); `app` arranca con `Database:InitializeOnStartup=false` y no toca el esquema. Orden:
  `db → db-init → migrate → app → caddy`. Si `migrate` termina con código ≠ 0, `app` no arranca.
- **Desarrollo Windows (LocalDB)**: sin cambios; `Database:InitializeOnStartup` no está definido (default `true`)
  y la app migra/siembra al arrancar como siempre.
- **Primera vez**: apuntar a una base vacía. `DbInitializer` evita migrar sobre una base
  con tablas pero sin historial `__EFMigrationsHistory` (para no chocar con esquemas ajenos).
- Nueva migración en producción: se despliega con `install.sh` / `deploy.sh` ([operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §2); `migrate`
  aplica lo pendiente y termina. Un `migrate` sin pendientes es un no-op (seeds idempotentes, sin duplicados).

## 3. Data Protection (CRÍTICO en contenedores / multi-instancia)

Las claves de Data Protection cifran: tokens de Mercado Libre guardados en DB,
cookies de autenticación y tokens antiforgery.

- La app persiste las claves en `DataProtection:KeysPath` (default: `<ContentRoot>/keys`).
- **En Docker/Kubernetes montar un volumen persistente** en esa ruta y compartirlo
  entre instancias. Sin volumen, al reiniliar el contenedor:
  - se invalidan los refresh tokens de ML (obliga re-OAuth),
  - se desloguea a todos los usuarios,
  - se rompen formularios con antiforgery en vuelo.

Ejemplo (docker run): `-e DataProtection__KeysPath=/keys -v bury-keys:/keys`

## 4. Almacenamiento de archivos subidos

`wwwroot/uploads` guarda documentos e imágenes. En contenedor montar un volumen
persistente para no perderlos en cada redeploy.

Ejemplo: `-v bury-uploads:/app/wwwroot/uploads`

## 5. HTTPS / red

- Caddy (servicio `caddy`, `Caddyfile`) termina TLS con su CA interna (`tls internal`, sin ACME público); es lo único publicado
  (443 TCP/UDP; el puerto 80 ya no se publica). `app` (Kestrel, HTTP 8080) y `db` (1433) solo son alcanzables por la red interna `bury-net`.
- `ERP_DOMAIN` es un hostname interno (p. ej. `tbp`), sin DNS público. Instalación privada LAN/VPN: ver `docs/red-privada-lan-vpn.md`
  (resolución en clientes, confianza en la CA, portabilidad de host). Firewall: permitir 443 solo desde LAN/VPN; no exponer 8080 ni 1433.
- Forwarded Headers (`Program.cs`, primer middleware): solo confía en X-Forwarded-* de loopback y de
  `ForwardedHeaders__KnownNetworks` (= `BURY_NET_SUBNET`, subred fija de `bury-net`). No usar `ASPNETCORE_FORWARDEDHEADERS_ENABLED`.
- En no-Development la app aplica HSTS (solo sobre HTTPS resuelto vía forwarded headers). `UseHttpsRedirection()` solo se
  registra si se define `HTTPS_PORT`; con Caddy no hace falta (la redirección es del proxy).
- Desarrollo: `-f docker-compose.dev.yml` publica Kestrel en `127.0.0.1:8080` y no arranca Caddy (salvo `--profile tls`).
- Headers de seguridad activos: `X-Content-Type-Options`, `X-Frame-Options=SAMEORIGIN`,
  `Referrer-Policy=no-referrer`, `X-Permitted-Cross-Domain-Policies=none`.

## 6. Health check

- `GET /health/live`: liveness. Solo confirma que el proceso ASP.NET responde; no depende de SQL Server. 200 `Healthy`.
- `GET /health/ready`: readiness. Ademas verifica que `AppDbContext` puede conectarse a SQL Server (`CanConnectAsync`, sin leer ni escribir datos, timeout 4 s). 200 `Healthy` / 503 `Unhealthy`.
- Las respuestas son texto plano sin detalle de checks, excepciones ni connection string.
- El `HEALTHCHECK` del Dockerfile usa `/health/ready`. `/health` fue retirado.
- Con SQL caido, `app` pasa a `unhealthy` pero no se reinicia (Docker no reinicia por health); se recupera solo cuando SQL vuelve.


## 7. Docker

- `Dockerfile` usa imágenes .NET 10 (`aspnet:10.0` / `sdk:10.0`), alineadas con el target y con `global.json`.
- Recordar montar los volúmenes de §3 y §4.

## 7.1 Backups y recuperación

Documentación completa: **[backup-restore.md](backup-restore.md)**. Resumen operativo:

```bash
scripts/backup/backup.sh                               # backup manual completo (SQL + archivos + copia externa + retención)
sudo scripts/backup/install-schedule.sh --install      # programación: full diario, log cada 15 min, prueba de restore semanal
scripts/backup/restore-test.sh                         # prueba de restore no destructiva (base temporal)
```

- SQL: full diario + backup del log cada 15 min (la DB está en recovery model FULL) → RPO ≈ 15 min. Destino: `BACKUP_DIR` (`.env`),
  fuera del volumen de datos de SQL. Retención local 14 días, remota 30.
- Archivos: `keys` (Data Protection), `uploads`, `App_Data` y `caddy-data`, con `app` detenida ~10–15 s para un par consistente con el SQL.
- Copia externa por rclone (SFTP/S3/B2/Azure…): `backup-offsite.env` + `BACKUP_REMOTE`; en producción `BACKUP_REQUIRE_OFFSITE=true`.
- **`.env` y `backup-offsite.env` no van en los backups**: guardarlos aparte (gestor de contraseñas). Sin ellos no se puede recuperar.
- Recuperación desde cero: `docs/backup-restore.md` §10.

## 7.2 Instalación local en Windows (LocalDB): respaldo y prueba de restauración

Para la instalación que hoy corre con LocalDB y el lanzador `scripts/ejecutar-erp-local.ps1` (sin Docker), `scripts/respaldo-local.ps1`:

```powershell
powershell -NoProfile -File scripts\respaldo-local.ps1 -Accion Respaldar -Raiz D:\git\theburyproject1-run -Destino D:\respaldos-erp
powershell -NoProfile -File scripts\respaldo-local.ps1 -Accion Probar    -Raiz D:\git\theburyproject1-run -Destino D:\respaldos-erp
```

- `Respaldar`: `BACKUP ... COPY_ONLY, CHECKSUM` + `RESTORE VERIFYONLY`, copia `keys\` (Data Protection), `wwwroot\uploads\` y `App_Data\` (contratos) y
  escribe `manifest.json` (SHA256 de cada archivo, migraciones, recuento y huella de cada tabla). No incluye secretos (user-secrets, `ErpDb__*`, `.env`).
- `Probar`: restaura en una base **nueva** descartable y comprueba SHA256 del `.bak`, `VERIFYONLY`, `DBCC CHECKDB`, `DBCC CHECKCONSTRAINTS`, mismas
  migraciones y mismas huellas por tabla, SuperAdmin activo, saldos de caja/stock y recuperación de archivos con SHA256 idéntico. Código de salida 0 solo
  si todo coincide; un `.bak` alterado falla (verificado). Elimina la base de prueba al terminar.
- `Respaldar` calcula las huellas antes y después del `BACKUP` y aborta si la base cambió en el medio: ejecutarlo con la aplicación detenida o sin
  actividad. `Probar` rechaza un `manifest.json` con nombre de base no válido y devuelve error si no puede borrar la base o la carpeta temporal.
- Invariantes financieros (solo lectura, útil sobre un clon tras una corrida de QA o sobre la base real):
  `sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -d <BASE> -i scripts\sql\verificar-invariantes-financieros.sql` (stock, cuotas/pagos, caja, devoluciones, notas de crédito).
- Limitación: no hay copia fuera del equipo ni programación automática; el destino debe ser otro disco y, fuera del equipo, cifrado.
- **Producción real no puede usar LocalDB**: `Production` exige `ErpDb:User/Password` (login SQL) y LocalDB no admite autenticación SQL. Producción =
  la pila Docker de este documento (SQL Server en contenedor) o un SQL Server Express/Standard instalado.

## 7.9 Migraciones: protección de bases reales (2026-11-08)

Mecanismos que pueden migrar: (1) arranque normal (`Database:InitializeOnStartup`, por defecto `true` en LocalDB/desarrollo → `DbInitializer`),
(2) `TheBuryProyect.dll --migrate` (servicio `migrate` de docker-compose), (3) `--configurar-documentos`. **Una base con historial de migraciones y
migraciones pendientes NO se migra** ni se siembra salvo habilitación explícita: `Database:AllowMigrations=true` (env `Database__AllowMigrations=true`)
o el modo `--migrate` (explícito por definición). El arranque se detiene con un error `Critical` que lista las pendientes. Base nueva/vacía: se crea sin pedir nada.
Procedimiento: respaldo → ensayo en clon → habilitar y arrancar (o `--migrate`) → quitar la habilitación.

### 7.9.1 Arranque en Production con la base inexistente (2026-11-14)

**Defecto (reproducido con un SQL Server descartable y un login sin permisos):** con `Database:InitializeOnStartup=true` (valor por defecto), `ASPNETCORE_ENVIRONMENT=Production` y un servidor SQL accesible pero **sin la base** configurada, `MigracionesGuard` la trata como «nada que proteger» y `DbInitializer` falla al abrir la conexión (error 4060). `Program.cs` registraba el error y, fuera de Development, **seguía arrancando**: el proceso quedaba vivo (`/health/live` 200, `/health/ready` 503), arrancaban los servicios en segundo plano contra una base ausente y la inicialización no se reintentaba nunca; un supervisor con `restart: unless-stopped` no detectaba nada. **No crea ni modifica la base** (el login de la app no tiene `CREATE ANY DATABASE` y la conexión falla antes de `MigrateAsync`), así que el impacto es de disponibilidad y de diagnóstico, no de integridad. Con el servidor inalcanzable ya fallaba cerrado (`MigracionesGuard` lanza al verificar el esquema).

**Alcance real:** solo el camino con inicialización activada. Los despliegues reales (`docker-compose.yml` y el host Windows con user-secrets) fijan `Database__InitializeOnStartup=false`: ahí no se inicializa nada y el contrato no cambia (la prueba lo verifica).

**Corrección:** un fallo de inicialización fuera de Development registra `Critical` y termina con **exit 1** (`Program.cs`, igual que ya hacían las migraciones no autorizadas); en Development sigue relanzando la excepción. Pruebas: `ArranqueProductionSinBaseTests` (proceso real contra SQL Server descartable en loopback; exige `QA_ARRANQUE_SQL`; omitida si falta, y el workflow `sec-configurar-venta-sqlserver.yml` exige 2/2 Passed). Mutación: sin la corrección la primera prueba falla (la app sigue viva a los 90 s); con ella pasa y la base sigue sin existir.

## 8. Deuda conocida / mejoras pendientes

- **CSP (Content-Security-Policy)** (D-05, 2026-11-08): implementada pero **apagada por defecto** (`Csp:Mode` = `Off`/`ReportOnly`/`Enforce`;
  variable `Csp__Mode`). `ReportOnly` envía `Content-Security-Policy-Report-Only` con nonce por request (`script-src 'self' 'nonce-…'`, sin
  `unsafe-eval`) y las violaciones se registran en el log (`/csp-report`, WARN `CSP violation`). Medición en clon aislado (151 páginas, Chrome,
  sesión admin): **solo 1 tipo de violación, `script-src-attr` (atributos `onclick=`/`onsubmit=`…, ~98 en 34 vistas)**; ninguna de scripts/estilos
  de elemento, fuentes, imágenes, conexiones ni SignalR. **Actualización 2026-11-08: los ~98 handlers se migraron a `data-action` (`wwwroot/js/csp-actions.js`) y el recorrido de 161 páginas en `ReportOnly` dio 0 violaciones; un test de contrato impide reintroducirlos. **Validación con datos sintéticos (2026-11-08, clon, `scripts/qa/csp-sintetico/`, 1366 y 390 px, 0 violaciones, 0 errores de página):** Unidades (modal Gestionar, pestañas, filtros, acciones), DocumentoCliente (clic, Enter, Espacio, cerrar, botón interno con `stop`), Devolución (paneles Rechazar/Cancelar), Comisiones (expandir/colapsar, enlace con `stop`) y Mercado Libre (confirmaciones canceladas ⇒ diálogo y sin POST en Ordenes, Aumentos, Orden, Listing, Aumento, Index). **NO validado:** `click-id` de DocumentoCliente (estado vacío), pestaña «ver» de Unidades, confirmaciones de mensaje/pregunta de ML en modo REAL (en el clon el modo simulación no las pide, igual que antes), Borrador de ML. Defectos previos descubiertos (no causados por la migración): en Unidades, clicar fuera del modal no lo cierra (el contenedor interno cubre el fondo); en ML Listings el formulario de «Desvincular/Vincular» está anidado dentro de `ml-sync-form` y el navegador lo descarta (el botón no hace nada, ya fallaba con el `onclick` original). **`Enforce` sigue sin activarse.** Antes: **No pasar a `Enforce` hasta migrar esos handlers** (o fijar `Csp:EstrictoAtributosScript=false`
  como excepción consciente, que deja `script-src-attr 'unsafe-inline'`). `style-src-attr 'unsafe-inline'` queda permitido a propósito (>1200 `style=""`).
- **Endpoints de diagnóstico** (`/Diagnostico/*`): ahora solo responden en Development
  (404 en producción). No reactivar sin necesidad.
- **Una sola instancia de la aplicación (verificado 2026-10-29)**: el compose corre una única instancia de `app` y es la
  configuración soportada. Con dos instancias contra la misma base: el job de incumplimiento de acuerdos usa un
  `SemaphoreSlim` por proceso (el segundo marcado choca con `RowVersion`, cuenta un fallo y reintenta: seguro); el
  vencimiento de borradores de crédito se serializa con el lock de crédito en base (seguro); **`MoraBackgroundService`
  ya no guarda su última ejecución solo en memoria (2026-11-05: también consulta `ConfiguracionMora.UltimaEjecucion` y usa hora comercial) pero sigue sin haber índice único de alerta activa por crédito**, así que dos corridas
  verdaderamente simultáneas podrían duplicar alertas (la repetición secuencial es idempotente). Para escalar a más de una
  instancia primero hace falta un `sp_getapplock` alrededor de cada job y ese índice único.
- **Webhook ML** (`/api/mercadolibre/webhook`): anónimo por contrato de ML, protegido con
  rate limiting (1000/min). Evaluar validación adicional por `user_id`/IP si ML lo permite.

## 9. Dependencias y licencias de producción

**AutoMapper (`AutoMapper` 16.3.0, paquete directo en `TheBuryProyect.csproj`; sin otras versiones transitivas; actualizado desde 16.1.1 por GHSA-gpwp-5797-mjff y GHSA-6vhm-j9h7-f9gh).**
Desde que Lucky Penny Software adquirió el proyecto, AutoMapper 15+ es dual-licencia:
Reciprocal Public License 1.5 (RPL-1.5, código abierto pero con obligaciones recíprocas/copyleft)
o licencia comercial por tiers de desarrolladores (Standard 1–10, Professional 11–50, Enterprise
ilimitado; ver [luckypennysoftware.com/faq](https://luckypennysoftware.com/faq) y
[docs.automapper.io/en/latest/License-configuration.html](https://docs.automapper.io/en/latest/License-configuration.html),
consultado 2026-09-22).

- El warning `LuckyPennySoftware.AutoMapper.License` es solo informativo: sin license key no hay
  degradación funcional ni llamadas de red — es un `WARNING` de log únicamente.
- Desarrollo, staging, CI/CD y testing no requieren license key según el fabricante; **solo el
  despliegue en producción** activa la pregunta de licenciamiento.
- RPL-1.5 exige liberar el código fuente (de AutoMapper y, según la cláusula de "External
  Deployment", potencialmente de derivados) si el software se pone a disposición de terceros
  distintos del licenciatario a través de una red. No determinamos con certeza si el uso interno
  actual de este ERP (staff propio, sin portal de clientes) cae fuera de esa cláusula: es una
  decisión legal, no técnica.
- **Clasificación: GO-LIVE BLOCKER EXTERNO condicionado a decisión de negocio/legal**, no un bug.
  No se compró licencia, no se cargó ninguna clave, no se bajó de versión ni se intentó ocultar el
  warning.
- Acción requerida antes de producción: que el negocio decida entre (a) comprar licencia comercial
  Lucky Penny Software (tier según cantidad de desarrolladores con acceso programático), (b)
  obtener una opinión legal de que el uso actual cumple RPL-1.5 sin obligación de liberar código, o
  (c) reemplazar AutoMapper por mapeo manual. Si se opta por (a), la license key se configura vía
  `IServiceCollection`/`MappingConfiguration` (ver doc oficial) y **no debe versionarse**: va como
  variable de entorno/secreto igual que el resto de credenciales de este documento.
- **Actualización 2026-09-24:** se había adoptado (a), licencia comercial (aún por obtener). La configuración sigue disponible: `AUTOMAPPER_LICENSE_KEY` en `.env` del host → servicio `app` → `cfg.LicenseKey` en `Program.cs`, y el preflight de deploy la exige en Production salvo que se declare Community. Detalle y custodia en [secretos-produccion.md](secretos-produccion.md).
- **Actualización 2026-10-03 (vigente): se adopta la licencia Community**, gratuita y de autoservicio (sin aprobación ni key). Según la FAQ oficial de Lucky Penny ([luckypennysoftware.com/faq](https://luckypennysoftware.com/faq)) exige facturación anual bruta menor a USD 5.000.000, no haber recibido más de USD 10.000.000 de capital externo y no ser entidad de gobierno ni universidad; **no obliga a liberar el código**. Uso previsto: personal/propio, sin facturación. En el `.env` del host: `AUTOMAPPER_LICENSE_MODE=community` y `AUTOMAPPER_LICENSE_KEY` vacía; el preflight lo acepta. Si el uso pasa a una organización que no cumpla esos requisitos, hay que cambiar a licencia comercial (quitar `AUTOMAPPER_LICENSE_MODE` y cargar la key). El bloqueo de este punto queda resuelto.
- **Actualización 2026-12-13:** la elección de Community sigue vigente, pero «sin key» ya no coincide con la FAQ del proveedor: el registro es de autoservicio, entrega una key por 12 meses (se renueva confirmando los requisitos) y producción la necesita; desarrollo, CI y pruebas no. Sin key la librería solo registra avisos: no limita funciones. **Pendiente del propietario:** registrarse y cargar `AUTOMAPPER_LICENSE_KEY` en el `.env` del servidor. No exige cambios de código ni de preflight (`AUTOMAPPER_LICENSE_MODE=community` admite la key cargada).
- Estimación de esfuerzo para (c), solo a título informativo (no se implementó en este bloque):
  74 `CreateMap<>` en 2 archivos (`Helpers/AutoMapperProfile.cs`, `Helpers/MercadoLibreMappingProfile.cs`)
  y 90 call sites de `_mapper.Map<>()` en 19 archivos de `Controllers/`/`Services/`. Riesgo medio
  (varios `ForMember` con lógica condicional que habría que portar 1:1); esfuerzo estimado del
  orden de días, no horas.

**Vulnerabilidades de dependencias**: `dotnet list package --vulnerable --include-transitive` sobre
`TheBuryProyect.csproj` y `TheBuryProyect.Tests.csproj` no reportó paquetes vulnerables (2026-09-22).

## Credenciales SQL: administrativa, migraciones y aplicación

| Servicio | Credencial | Tareas |
|---|---|---|
| `db`, `db-init` | `MSSQL_SA_PASSWORD` (`sa`) | Servidor SQL; crear base, logins y usuarios; conceder permisos (`docker/db-init/`). |
| `migrate` | `ERP_MIGRATION_USER` / `ERP_MIGRATION_PASSWORD` | Migraciones EF (DDL) y seeds. Único servicio que recibe `Admin__*`. |
| `app` | `ERP_DB_USER` / `ERP_DB_PASSWORD` | CRUD, Identity, health check. **Sin DDL. No recibe `sa` ni credenciales de migración.** |

| Usuario | db_datareader | db_datawriter | db_ddladmin | db_owner | sysadmin |
|---|:-:|:-:|:-:|:-:|:-:|
| `ERP_DB_USER` (app) | sí | sí | **no** | no | no |
| `ERP_MIGRATION_USER` (migrate) | sí | sí | sí | no | no |

`db-init` es idempotente: crea ambos logins (sin roles de servidor) y usuarios, re-sincroniza sus passwords con `.env`
(rotación: cambiar la variable y `docker compose up -d` con `ERP_IMAGE` definida, [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §0) y **revoca `db_ddladmin`/`db_owner` a la app** si un despliegue
anterior se los había dado. `ERP_DB_USER` y `ERP_MIGRATION_USER` deben ser distintos. Los objetos creados por `migrate`
quedan en `dbo`, por lo que los roles de la app los cubren automáticamente.

Desarrollo local en Windows no cambia: LocalDB con `Trusted_Connection=True`. La autenticación SQL dedicada aplica solo a Docker/producción.
