# Checklist operativo de infraestructura (2026-12-16)

Este checklist tiene dos partes:

- **Parte A. Desarrollo local:** lo que se verificó en Windows, con Docker Desktop y con bases sintéticas descartables. Es lo que acompaña el cierre del desarrollo.
- **Parte B. Futura instalación real:** lo que queda preparado y pendiente para el día en que se instale. **Nada de la Parte B bloquea el desarrollo**: ni el servidor, ni las licencias de producción, ni las validaciones fiscales o legales externas.

La lista de producción PR-01 a PR-22 sigue en [preparacion-produccion.md](preparacion-produccion.md). Este documento le agrega el estado de hoy y los comandos de cada paso. Los procedimientos de esta carpeta salen de los cuatro commits documentales `fbc44f2d`..`99ef08e5`, integrados en la PR #412.

**El servidor Ubuntu es solo de pruebas.** No se usó, no se consultó y no hace falta encenderlo para cerrar el desarrollo (B0).

**Alcance.** Hubo dos intervenciones el 2026-12-16, en hora local:

1. De 00:20 a 00:40, consultas de solo lectura para la Parte B: el observador y el destino de copias en la PC, los paquetes de custodia (solo su `sha256`), el repositorio, el CI en GitHub y los registros públicos de imágenes.
2. De 02:08 a 02:46, el laboratorio local de la Parte A.

En ninguna de las dos se tocó un servidor, una configuración real, la base `TheBuryProjectDb` de la LocalDB, las bases de las otras terminales ni Notion. Todo lo que creó el laboratorio se borró al terminar (A0).

Marcas:

- **[V]**: verificado hoy.
- **[CI]**: verificado por el CI de `main` `ed0c618e`. Los 6 workflows terminaron en verde y se reutilizan sin repetir.
- **[P]**: verificado antes y no repetido. Se indica la fecha y la fuente.
- **[PREP]**: preparado. El comando está listo y revisado, pero no se ejecutó.
- **[PEND]**: falta ejecutarlo. Se indica quién lo autoriza.
- **[BLOQ]**: bloqueado. Se indica qué lo levanta.

# Parte A. Desarrollo local

## A0. Cómo se ejecutó

**Revisiones:**

- Revisión probada: `main` `ed0c618e`, con 164 migraciones. Se construyó la imagen `theburyproject/erp:infra-ed0c618e` (87 s) y un build de Debug en el worktree `D:\git\theburyproject1-infra`.
- Origen de las actualizaciones: `1ba62e7a`, la revisión del piloto, con 145 migraciones. Se usaron dos cosas:
  - un build en un worktree aparte, para crear la base sintética de LocalDB;
  - la imagen `a10-r145`, que ya existía, para el ensayo en Docker.

**Bases y motores:**

- LocalDB 17.0.4025.3 con la base sintética `TbpInfraLab145_qa`. Se creó con el `--migrate` documentado de 1ba62e7a, en Development, con un administrador sintético. Tenía 145 migraciones, 8 usuarios (el administrador y los de prueba) y 587 permisos activos.
- Docker Desktop 29.6.2 con proyectos de Compose descartables (`bury-infra-*`, `bury-a10-*`, `bury-instlimpia-*` y `buryhi*`). SQL Server es el del digest fijado: 2022 CU27, 16.0.4295.3, Developer.

**Recursos del equipo:**

- Las pruebas pesadas corrieron con el turno tomado: `D:\git\_agent-coord\theburyproject1\turno-pesado.txt`, de 02:08 a 02:43.
- La memoria libre estuvo entre 5,2 y 6,5 GB.

**Limpieza al terminar:**

- Se borraron la base sintética, el worktree de `1ba62e7a`, `D:\tmp\infra-lab-20261216` y el volumen del laboratorio.
- Se borraron también las imágenes `infra-ed0c618e`, la auxiliar y `docker:29-cli`.
- Quedan cero contenedores, volúmenes y bases del laboratorio.
- No se tocaron `a10-r145` ni `a10-r163`, que ya existían antes.

**Hallazgo del entorno: la integración de Docker Desktop con WSL está rota desde el 08/12** [V]:

- En las distribuciones `Ubuntu` y `Ubuntu-24.04`, `docker` responde «not found»: `/usr/bin/docker` apunta a `/mnt/wsl/docker-desktop/cli-tools`, que está vacío.
- El socket responde `_ping`, pero las llamadas a la API devuelven 500.
- En la configuración (consultada sin cambiarla) la integración figura habilitada.

No se reinició Docker Desktop porque las otras terminales lo estaban usando. Los scripts de Bash del repositorio (`instalacion-limpia.sh`, `a10-ensayo-docker.sh` y `test-host-independence.sh`) se corrieron desde un contenedor auxiliar.

El contenedor auxiliar tiene el cliente de Docker y monta el volumen del laboratorio **en el mismo camino que tiene dentro del motor**. Así, los `-v $LAB/...:/x` que arman los scripts apuntan a un directorio que el motor encuentra:

```powershell
@'
FROM docker:29-cli
RUN apk add --no-cache bash openssl coreutils iproute2 curl git findutils grep sed gawk tar util-linux procps python3 jq ncurses
'@ | docker build -t bury-infra-helper:local -
```

```bash
# Git Bash. Para test-host-independence.sh (usa mktemp en /tmp) agregar -v /tmp:/tmp.
V=bury-infra-lab; L=/var/lib/docker/volumes/$V/_data
MSYS_NO_PATHCONV=1 docker run --rm -i --network host -e TMPDIR=$L/tmp -e LAB=$L \
  -v /var/run/docker.sock:/var/run/docker.sock -v $V:$L -w $L bury-infra-helper:local bash -c '<comando>'
```

Dentro de `$LAB` se clona el commit que se quiere probar (`git clone --depth 1`).

## A1. Resumen

| Frente | Resultado | Marca | Detalle |
|---|---|---|---|
| Instalación limpia | `instalacion-limpia.sh` en 65 s: 164 migraciones, 1 SuperAdmin, sin datos comerciales | [V] | A2 |
| Actualización 145 → 164 | En Docker y en LocalDB: sin la autorización falla y no aplica nada. Con B-1 llega a 164, y repetirla no cambia nada. Se quitan 0 permisos y se agregan 33 | [V] | A3 |
| Permisos: limpia frente a actualizada | Solo difieren en `Vendedor` `ventas.invoice`. Con `permisos-circuito-venta.ps1` quedan iguales, y su reversión deja la base como estaba | [V] | A3 |
| Reversión | Docker: `rollback.sh` R1 a R4 bien. LocalDB: restaurar el respaldo devuelve la base a 145 idéntica | [V] | A4 |
| Preflight de la ventana en el ensayo A10 | **Resuelto (L1).** La «sesión ajena» era una sesión huérfana que dejaba `migrate` con MARS. Con `migrate` sin MARS: 2 corridas del ensayo sin fallos, 0 sesiones y 0 reintentos | [V] | A4 |
| Esquema físico | Las bases limpia y actualizada coinciden: 0 nuevas, 0 resueltas, 163 conocidas, y 0 diferencias entre ellas. `EsquemaSqlServerTests` 7/7 | [V] | A5 |
| Diagnósticos de documentos y de unidades con serie | DIAG-DOC-01, DIAG-UNI-01 y DEF01-SQL-01 en RCSI 0 y 1; contrato de solo lectura y verificador de archivos | [CI] | A6 |
| Usuarios, permisos y recuperación de acceso | Ensayo P-03: 23 OK y 2 informativos. Último SuperAdmin SA-00 a SA-10 en CI | [V] [CI] | A7 |
| Respaldo, restauración y recuperación | `respaldo-local.ps1` Respaldar y Probar bien. Independencia del equipo en Docker Desktop 48/48 | [V] | A8 |
| AutoMapper | Sin clave: solo el aviso de «development and testing», sin errores | [V] | A9 |
| Cierre operativo local (OP-03, OP-04, OP-06 a OP-10 y T2-08) | Parche de seguridad listo y sin desplegar, con Caddy, rclone y alpine actualizados (OP-03); glibc del anfitrión y SQL Server a decisión del propietario (OP-04); cuentas de prueba y SuperAdmin de recuperación ensayados (OP-07); firewall y monitor simulados en aislamiento, con la prueba en Docker-in-Docker arreglada; CSP sin violaciones con `Enforce` y piloto P-07 con V2 131/131 (OP-10); documentos recuperados desde el respaldo | [V] | A12 |

## A2. Instalación limpia

```bash
ERP_IMAGE=theburyproject/erp:infra-ed0c618e bash scripts/qa/instalacion-limpia.sh   # fijar siempre ERP_IMAGE para no pisar :local
```

Se corrió dos veces y las dos terminaron en rc 0, la primera en 65 s [V]. Resultado:

- 164 migraciones, iguales a las del repositorio.
- Un único usuario SuperAdmin (`admin`) y ningún dato comercial.
- Las tablas de D-01 a D-03 existen.
- SQL Server 16.0.4295.3 Developer.
- 619 permisos activos. **Medido de nuevo el 2026-12-18** sobre la instalación limpia de la tanda de instalación definitiva
  (`test-host-independence.sh`, sección 2b): **620**, por el permiso del modo real de Mercado Libre que agregó 604fea2b (#418). Por rol:
  Administrador 184, Cajero 25, Contador 28, Gerente 112, Repositor 17, SuperAdmin 195, Técnico 23 y Vendedor 36.

El esquema exportado tiene 151 tablas.

## A3. Actualización 145 → 164 (B-1) y permisos

**Docker** [V]. Sobre un proyecto conservado se hizo esta secuencia:

1. `db-init` y `migrate` con la imagen `a10-r145` (145 migraciones).
2. Foto de los permisos.
3. `migrate` con la imagen nueva **sin** autorización: rc 1, se queda en 145.
4. B-1 (`run --rm -e Database__AllowDolarizacionFase4=true migrate`): rc 0 en 10 s, llega a 164.
5. `migrate` repetido: rc 0, sin cambios.
6. La app quedó lista (`ready` 200) en unos 6 s.

Tardó 71 s en total. Los controles SQL posteriores dieron:

- `consulta-cuentas-2fa.sql`: 0 filas.
- `p02-verificar-instalacion.sql`: sin FALLA.
- `p07-verificar-cuentas.sql`: FALLA, como se esperaba en el laboratorio. El `admin` sintético sigue activo y, con `@Cierre = 1`, además hay un solo SuperAdmin.
- `permisos-circuito-venta.sh preflight`: OK.

**LocalDB, con el procedimiento de [desarrollo-local.md](../desarrollo-local.md)** [V]. Primero se corrió `scripts\qa\ensayo-actualizacion-esquema.ps1 -Origen TbpInfraLab145_qa -Puerto 5391`: ENSAYO OK en 34 s, sobre un clon. Comprobó lo siguiente:

- La app desactualizada responde `live` 200, y `ready` y el login 503.
- `--migrate` sin autorización termina con exit 1 y no aplica nada. Con autorización llega a 164.
- De los 428 agregados comparados, solo cambian los de permisos: `AccionesModulo` pasa de 182 a 194, `ModulosSistema` de 36 a 37 y `RolPermisos` de 587 a 620.
- `CHECKDB` OK, `ready` 200, `/Dashboard` y `/Venta` 200, y 0 errores en el log.

Después, el `--migrate` documentado sobre la base sintética:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=<base>;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
dotnet bin\Debug\net10.0\TheBuryProyect.dll --migrate                                         # rc 1: «[migrate] FALLO», sigue en 145
$env:Database__AllowDolarizacionFase4 = 'true'; dotnet bin\Debug\net10.0\TheBuryProyect.dll --migrate   # rc 0 en 12 s: 164
Remove-Item Env:Database__AllowDolarizacionFase4; dotnet bin\Debug\net10.0\TheBuryProyect.dll --migrate # rc 0: sin cambios
```

**Permisos** [V]:

- La actualización pasa de 587 a 620 permisos: **no quita ninguno** y agrega 33. Por rol: Administrador 8, Cajero 2, Gerente 6, SuperAdmin 12 y Vendedor 5.
- Entre los agregados están `clientes.deletedocs`, `clientes.rejectdocs`, `clientes.verifydocs`, `documentos.regeneratesigned` y `ventas.editdraft`.
- El Vendedor no tiene `ventas.confirm` ni en 145 ni en 164.

La instalación limpia tenía 619 permisos (620 desde #418; ver arriba). La única diferencia es `Vendedor` `ventas.invoice`, porque el sembrador solo agrega. Es el caso que resuelve `scripts\ops\permisos-circuito-venta.ps1` ([fase-4-9-venta-comercial-usd.md](../dolarizacion/fase-4-9-venta-comercial-usd.md)). Se ensayó sobre la base sintética migrada:

| Modo | Resultado |
|---|---|
| `Preflight` | rc 0; plan: revocar `Vendedor` `ventas.invoice` |
| `Respaldo` | rc 0 |
| `Aplicar -Autorizado PERM49-<hoy>` | rc 0; revoca 1 fila y no agrega ninguna, porque el `migrate` ya las sembró |
| `Verificar` | rc 0, «el estado coincide con el modelo»; quedan **619 permisos, idénticos a los de la instalación limpia (0 diferencias)** |
| `Rollback` | rc 0; quedan 620, **idénticos a los de antes de aplicar** |
| `Verificar` después del `Rollback` | rc 2 con 1 diferencia. Es lo correcto: la base volvió a diferir del modelo |

## A4. Reversión

**Docker: `scripts/qa/a10-ensayo-docker.sh`** con `a10-r145`, `a10-r163` e `infra-ed0c618e`. Se corrió dos veces, en 262 s y 306 s [V]. Los cuatro casos de `rollback.sh` pasaron en las dos:

| Caso | Resultado |
|---|---|
| R1 | Se acepta volver a la imagen 163. La app vieja queda sana sobre el esquema 164 y la base no se toca |
| R2 | Se rechaza (exit 9) volver a una imagen sin soporte de dólares. La app actual sigue sana y la base no cambia |
| R3 | Se acepta volver a una imagen con soporte |
| R4 | No hay opción para saltear la guarda: se sigue rechazando con exit 9 |

También pasaron en las dos corridas, y en cada uno de los dos caminos (145 → 164 y 163 → 164):

- el rechazo sin autorización;
- B-1;
- A10 desautorizada;
- el modo pesos;
- el `migrate` repetido.

**LocalDB: volver atrás una actualización local** [V]. Se restauró el respaldo de `respaldo-local.ps1`, tomado en 145, sobre la base ya migrada a 164:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -b -Q "ALTER DATABASE [<base>] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [<base>] FROM DISK = N'<carpeta del respaldo>\<base>.bak' WITH REPLACE, CHECKSUM, RECOVERY; ALTER DATABASE [<base>] SET MULTI_USER;"
```

La base volvió de 164 a 145 en 0,3 s. Al respaldarla de nuevo, el manifiesto quedó igual al original: 140 de 140 tablas con la misma huella y la misma lista de migraciones. El comando se agregó a [desarrollo-local.md](../desarrollo-local.md), «Aplicar migraciones a una base con datos», que pedía restaurar sin dar el comando.

**Hallazgo: el preflight de la ventana falla en el ensayo A10 por una sesión ajena** [V]:

- Primera corrida: 42 PASS y 1 FAIL («preflight 164: hay BLOQUEO» en 145 → 164).
- Segunda corrida: 41 PASS y 2 FAIL (en 145 → 164 y en 163 → 164).

En los tres casos, el único BLOQUEO es «Sesiones activas: 1 sesión ajena». Para la segunda corrida se registraron las sesiones cada 3 s:

- La sesión es la del login `erp_mig` del contenedor `migrate` de la imagen nueva, después de un B-1 exitoso (`program_name` `EFCore/10.0.16`, `host_name` = el id del contenedor).
- Sigue figurando como `sleeping` 73 s después de que el contenedor desapareció en 145 → 164, y unos 2 minutos después de su último pedido en 163 → 164.
- El preflight del ensayo reintenta solo 60 s (12 veces cada 5 s).
- Las sesiones del `migrate` de la imagen del piloto (EFCore 10.0.13) y del `migrate` rechazado de la imagen nueva desaparecieron al terminar.

Una reproducción aislada (145 y B-1, 36 muestras en 3 minutos) no mostró ninguna sesión: el fenómeno es intermitente. [activacion-comercial-a10.md](../dolarizacion/activacion-comercial-a10.md) lo prevé, pero dice «unos segundos»; en Docker Desktop llegó a unos 2 minutos.

No afecta datos. Quedó como pendiente L1 y se resolvió (abajo). Los «2 minutos» resultaron no ser un tope: con más corridas, la sesión siguió más de 4 minutos.

**Resolución de L1: `migrate` sin MARS** [V] (commit `987574c5`, integrado en la consolidación final del 2026-12-16):

Causa. Con `MultipleActiveResultSets=true`, SQL Server 2022 (Linux) a veces conserva la sesión del usuario de migraciones después de que el proceso terminó:

- La sesión queda `sleeping` y sigue en `sys.dm_exec_connections` (transporte TCP, sin conexiones MARS hijas), pero el contenedor de SQL Server ya no tiene ningún socket para ese cliente (`/proc/net/tcp`). Una conexión viva de control sí aparece, como ESTABLISHED.
- En la captura de paquetes, esas conexiones cerraron con un FIN del cliente seguido enseguida de un RST, sin FIN del servidor. Lo normal es un FIN de cada lado (151 de las 164 conexiones del `migrate` en la captura). Cerraron con FIN y RST 13, y dos de ellas quedaron huérfanas.
- No se va esperando: duró más de 4 minutos, hasta que el ensayo bajó la base. Por eso alargar la espera del preflight no lo resuelve; una espera de 180 s también falló.

Medición. Se corrió `migrate` muchas veces sobre una base descartable, por el camino rechazado y por el exitoso, alternando las variantes:

| `migrate` | Corridas que dejaron una sesión huérfana |
|---|---|
| Con MARS (como estaba) | 13 de 102 |
| Sin MARS | 0 de 70 |

Descartado: vaciar el pool de SqlClient al salir (`SqlConnection.ClearAllPools()`). Dejó sesiones huérfanas igual que sin el cambio (3 de 16 en cada imagen), y dos de tres corridas del ensayo con esa imagen fallaron. No se dejó.

Cambio:

- `docker-compose.yml`: la cadena de `migrate` va con `MultipleActiveResultSets=false`. `migrate` no usa MARS; la app no cambia.
- `scripts/qa/a10-ensayo-docker.sh`:
  - el preflight pasa solo con `RESULTADO: GO` y sin BLOQUEO;
  - reintenta solo si todas las sesiones ajenas son del login de migraciones, inactivas y sin transacción, y como mucho 60 s; cualquier otro caso falla en el acto;
  - después de cada B-1 verifica que no quede ninguna sesión del login de migraciones;
  - borra la etiqueta `a10-soporte-*` que creaba y dejaba.

Verificación:

- Control: la imagen de `ed0c618e` con la cadena anterior y el script nuevo. Dio 2 FAIL en 163 → 164: la sesión siguió abierta 4 min 17 s y el preflight falló cerrado después de 180 s.
- Con el cambio, dos corridas del ensayo A10. La imagen tenía el código de `ed0c618e`, porque el cambio está en el compose y no en la imagen. Resultado: 45 PASS y 0 FAIL cada una, en 197 s y 211 s. Después de cada B-1 no quedó ninguna sesión, y ningún preflight necesitó reintentos. En el registro de sesiones, ninguna sesión de `migrate` sobrevivió a su contenedor.
- `instalacion-limpia.sh`, porque la instalación usa el mismo `migrate`: 164 migraciones, 1 SuperAdmin y ningún dato de negocio, en 67 s.

La app también usa MARS. En los registros, al reemplazar su contenedor durante la reversión quedaron sesiones `erp_app` sin contenedor hasta que se bajó la base. En una ventana real no bloquean: `escrituras.sh congelar` detiene la app, deshabilita su login y cierra sus sesiones antes del preflight. No se cambió.

## A5. Esquema físico

**Exportación** con `scripts/qa/esquema/exportar-esquema.sql` (`sqlcmd -y 0`) y **comparación** con `InformeDesdeArchivo` [V]:

```powershell
$env:QA_ESQUEMA_ARCHIVO = '<export>.jsonl'           # opcional: $env:QA_ESQUEMA_REFERENCIA = '<otro export>.jsonl'
dotnet test TheBuryProyect.Tests --no-build --filter "FullyQualifiedName~InformeDesdeArchivo"
```

| Base | Contra | Nuevas | Resueltas | Conocidas |
|---|---|---|---|---|
| Instalación limpia (164) | Modelo y línea base | 0 | 0 | 163 |
| Actualizada 145 → 164 | Modelo y línea base | 0 | 0 | 163 |
| Actualizada 145 → 164 | Instalación limpia | 0 diferencias | | |

Las dos exportaciones difieren en 6 bytes: el nombre de la base.

**`EsquemaSqlServerTests`: 7 de 7 en 99 s** [V], contra un SQL Server descartable del digest fijado, publicado solo en `127.0.0.1:14391` y borrado al terminar. Cubre:

- una base recién migrada sin novedades;
- cada divergencia provocada, detectada una sola vez;
- una conocida que desaparece, informada como resuelta;
- lo que no es divergencia, no informado;
- otra intercalación;
- una base en una versión anterior comparada contra otra de la misma versión;
- los permisos mínimos.

```powershell
$env:QA_ESQUEMA_SQL = 'Server=127.0.0.1,<puerto>;User Id=sa;Password=<del contenedor descartable>;TrustServerCertificate=True;Encrypt=True'
dotnet test TheBuryProyect.Tests --no-build --filter "FullyQualifiedName~EsquemaSqlServerTests"
Remove-Item Env:QA_ESQUEMA_SQL
```

La prueba solo acepta un servidor en loopback con puerto explícito, nunca una LocalDB.

## A6. Diagnósticos de documentos y de unidades con número de serie

Se reutilizan sin repetir, porque no hubo cambios desde que pasaron [CI]:

- En `fin-dev-sqlserver` (corrida 49714767671, SQL Server 2022), en RCSI 0 y 1, pasaron tres pruebas:
  - **DIAG-DOC-01**: `documentos-diagnostico-referencias.sql` marca cada caso sintético, no marca los sanos y no escribe;
  - **DIAG-UNI-01**: lo mismo con `diagnostico-unidades-serie.sql`;
  - **DEF01-SQL-01**: permisos documentales por equivalencia, idempotente y sin revivir lo quitado.
- `DiagnosticosSqlSoloLecturaContractTests` corre en el CI general y cubre el contrato de solo lectura de los cuatro scripts, incluido `documentos-cliente-listado-archivos.sql`.
- `compose-validate` corre `scripts/documentos/test-verificar-archivos-documentos-cliente.sh`.

Que esas tres pruebas corrieron se confirmó en el TRX, porque el paso «no omitidos» del workflow solo controla R-06 a R-14.

No hacía falta correrlos sobre la base actualizada: su esquema es idéntico al de la instalación limpia (A5), así que los scripts se comportan igual.

## A7. Usuarios, permisos y recuperación de acceso

**Ensayo P-03** sobre un clon `_p03` de la base sintética ya en 164, en Staging: **23 OK y 2 informativos, en 19 s**. El clon y el directorio de build se borraron al terminar [V].

```powershell
Copy-Item -Recurse bin\Debug\net10.0 bin\p03run      # el script escribe un centinela ahí y lo borra con -Limpiar
$env:P03_ADMIN_PASSWORD = '<contraseña del admin de la base de origen>'   # nunca en el repositorio ni en el chat
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\qa\p03-ensayo-transicion-cuentas.ps1 -BaseOrigen <base> -BaseClon <nombre>_p03 `
  -CarpetaTrabajo <carpeta> -Prefijo tbp_p03_<algo> -Puerto <libre> -Entorno Staging -DirectorioBuild (Resolve-Path bin\p03run).Path `
  -SalidaJson <archivo>.json -CrearClon -Ejecutar -Limpiar
Remove-Item Env:P03_ADMIN_PASSWORD
```

Lo que comprobó el ensayo:

- **Altas:** rechaza una contraseña corta y da de alta el SuperAdmin principal y el de recuperación desde Seguridad → Usuarios. Cada uno ingresa por su cuenta y acepta los Términos.
- **Rotación:** al rotar la contraseña de `admin`, su sesión abierta se cierra en el siguiente pedido, la clave vieja deja de servir y la nueva funciona.
- **Bajas:** al desactivar `admin`, `administrador` y las cuentas de prueba, sus sesiones se cierran. Siguen activos al menos 2 SuperAdmin. Desactivar o eliminar al último SuperAdmin se rechaza.
- **Recuperación:** con la cuenta de recuperación se reactiva al propietario y se reactiva `admin` con contraseña nueva.
- **Diagnóstico:** `/Diagnostico` responde en Staging.

Además:

- `consulta-cuentas-2fa.sql` devuelve 0 filas [V].
- Último SuperAdmin, SA-00 a SA-10, en RCSI 0 y 1 [CI].

## A8. Respaldo, restauración y recuperación local

**LocalDB: `scripts\respaldo-local.ps1`** [V], con una raíz sintética (`keys\`, `wwwroot\uploads\` y `App_Data\` con archivos de prueba):

- **Respaldar** tardó 52 s y generó 5 archivos, con 140 tablas.
- **Probar** tardó 28 s y comprobó:
  - `SHA256` y `VERIFYONLY`;
  - la restauración en una base nueva, con `CHECKDB` y `CHECKCONSTRAINTS`;
  - 145 migraciones y las huellas de las 140 tablas;
  - 1 SuperAdmin y saldos en 0;
  - los 5 archivos con el mismo `SHA256` y las claves de protección de datos.

  La base de prueba se borra sola.

**Docker: `scripts/install/test-host-independence.sh --image theburyproject/erp:infra-ed0c618e`**, en Docker Desktop: **48 de 48 en 184 s** [V]. La corrida anterior en Windows 11 fue el 14/11 [P]. Cubre:

- **Instalación:** `install.sh` completo, `.env` en `600` sin `CHANGE_ME` y con secretos distintos, HTTPS por Caddy solo en loopback, y `db` y `app` sin puertos publicados.
- **Primer ingreso:** primer ingreso con Términos.
- **Reinicios y caídas:** con `down`/`up` y con `SIGKILL` de `app`, `db` y `caddy` (se recuperan en 4 a 7 s), el marcador escrito en SQL Server y la sesión del administrador sobreviven.
- **Respaldo y restauración:** `backup.sh full` (`VERIFYONLY` y `sha256`), `restore-test.sh` (restauración aislada y `CHECKDB`) y `restore-sql.sh`, cuyo `.bak` restaurado contiene el marcador.

No dejó contenedores, volúmenes ni carpetas temporales.

Ya verificado y que no se repite [P], porque entre ese commit y `ed0c618e` no cambió `scripts/backup`:

- recuperación integral;
- rotación de claves;
- custodia de la clave de la CA;
- copia SFTP.

Todo pasó en el CI sobre `b913d984` (14/12).

**Límite comprobado:** un `.bak` de SQL Server 2022 en Docker (Linux) **no se puede restaurar en la LocalDB 17**. Falla con «Msg 1855 System table sysfiles1 is corrupted» y deja la base en `RECOVERY_PENDING`. No es un procedimiento documentado: los respaldos de Docker se restauran en Docker (`restore-sql.sh`, `restore-test.sh`), y los de LocalDB con `respaldo-local.ps1` y el `RESTORE` de A4.

## A9. AutoMapper

En desarrollo no hay clave y no hace falta [V]:

- `AUTOMAPPER_LICENSE_KEY` no está en los user-secrets ni en las variables de usuario o de máquina. Se revisó por nombre, sin leer valores.
- `Program.cs` asigna `cfg.LicenseKey` solo si la clave no está vacía.
- Los registros locales y los de la app del laboratorio muestran solo el aviso `LuckyPennySoftware.AutoMapper.License … allowed for development and testing`, sin errores ni críticos.

La clave es para la instalación real (B, F7).

## A10. Pendientes del entorno local

Ninguno bloquea el desarrollo.

| # | Pendiente | Propuesta | Quién |
|---|---|---|---|
| L1 | Sesión ajena después del `migrate` (A4) | **Resuelto** [V]: `migrate` sin MARS en `docker-compose.yml` y preflight del ensayo más estricto (A4). Commit `987574c5`, integrado en la consolidación final del 2026-12-16 | — |
| L2 | Integración de Docker Desktop con WSL rota desde el 08/12 (A0) | Reiniciar Docker Desktop o volver a activar la integración cuando ninguna terminal lo esté usando. Hasta entonces, el contenedor auxiliar de A0 | Propietario o la terminal que coordine Docker |
| L3 | Un `.bak` de Docker no se restaura en la LocalDB (A8) | Documentado; no hay que corregir nada | — |

## A11. Evidencias de la Parte A

En `D:\git\QA-AUDITORIA\infra-local-20261216\`, fuera del repositorio y sin contraseñas:

| Ruta | Contenido |
|---|---|
| `ci-ed0c618e.txt` | Los 6 workflows de `main` `ed0c618e` y los resultados reutilizados de cada TRX |
| `docker\instalacion-limpia.log`, `docker\limpia\` | Las dos instalaciones limpias y los permisos de la limpia |
| `docker\actualizacion.log`, `docker\actualizacion\` | Actualización 145 → 164: `migrate` por etapas, permisos 145, 164 y agregados, y log de la app |
| `docker\a10-ensayo.log`, `docker\a10-ensayo-2.log`, `docker\sesion\` | Las dos corridas del ensayo A10, la reproducción aislada y el registro de sesiones |
| `l1\` | L1: el control con la imagen anterior, las corridas con el pool vaciado y las finales sin MARS (`a10-*.log` y sus `vigia-*.log`), las reproducciones (`repro-*.log`, con la captura de FIN y RST en `repro-4-tcp.log`), la instalación limpia y el build |
| `docker\host-independence.log`, `docker\host-independence\` | Independencia del equipo: instalación, respaldo, restauraciones y perfil del equipo |
| `esquema\` | Exportaciones, informes de comparación y log de `EsquemaSqlServerTests` |
| `localdb\` | `respaldo-local`, `ensayo-actualizacion-esquema`, P-03 (log y JSON), manifiestos antes y después de la restauración, y permisos con el procedimiento del circuito de venta y sus logs |
| `op\` | A12: dependencias (`dependencias\`), Trivy de las imágenes de soporte (`trivy\`, con `resumen.txt` y `candidatas\`), monitor con fallas, suite P-05 y firewall en Docker-in-Docker, simulacro SFTP, piloto P-07 (`p07\`, `p07.log`) y sus controles y la recuperación de documentos (`p07-post\`) |

## A12. Cierre operativo local: OP-03, OP-04, OP-06 a OP-10 y T2-08

Intervención del 2026-12-16 por la tarde, sobre el código de `main` `13f3afef`, con el turno pesado de 15:33 a 16:10. Reutiliza A2 a A9 y el CI de `13f3afef` (8 jobs en verde) sin repetirlos. Cada punto se separa en lo **finalizado en desarrollo local** y lo **diferido a la operación real**, que está en la Parte B y no bloquea el desarrollo.

Qué es cada código. El propietario fijó el significado de OP-03, OP-04, OP-07 y OP-10 el 2026-12-16, en la consolidación final. La primera versión de esta sección los había deducido, porque no figuraban en ningún documento, y la evidencia se reubicó según esta tabla:

| Código | Qué es | Dónde estaba antes en esta sección |
|---|---|---|
| **OP-03** | Despliegue del parche de seguridad: .NET 10.0.16 y glibc de la imagen ([redespliegue-net-10016.md](../redespliegue-net-10016.md)), más las imágenes de soporte | «OP-03 y OP-04. Dependencias y actualización» |
| **OP-04** | Actualización de la glibc del anfitrión y de SQL Server | Mezclado en esa misma fila, en la columna de operación |
| **OP-06** | Diagnóstico de documentos históricos (B4 del plan del 2026-12-15) | Sin cambios |
| **OP-07** | Cuentas de prueba y SuperAdmin de recuperación | Se había tomado como «CSP» |
| **OP-08** | Respaldos y recuperación | Sin cambios |
| **OP-09** | Firewall y monitoreo | Sin cambios |
| **OP-10** | CSP `Enforce` y piloto operativo | Se había tomado como «Piloto con datos sintéticos»; la CSP estaba en OP-07 |

| Punto | Desarrollo local: finalizado | Operación real: diferida |
|---|---|---|
| **OP-03.** Despliegue del parche de seguridad | **Parche de la imagen:** .NET 10.0.16 con SDK 10.0.405, la última versión del canal 10, de seguridad, del 08/12, y la glibc de la imagen corregida para CVE-2026-136270: preparado y probado en aislamiento ([redespliegue-net-10016.md](../redespliegue-net-10016.md)) y ya en `main` [V].<br>**Paquetes:** NuGet sin vulnerables ni obsoletos en la app ni en las pruebas; npm de desarrollo sin avisos; las bibliotecas de `wwwroot/lib` (jQuery 3.6.0, jquery-validation 1.22.1, unobtrusive 4.0.0, SignalR 8.0.7) sin avisos [V].<br>**Imagen del ERP:** Trivy, 0 altas y críticas en el sistema y en .NET [CI].<br>**Imágenes de soporte:** con Trivy local tenían altas y críticas con arreglo publicado. Se actualizaron a la versión vigente de su mismo tag (commit `134dfc4e`): Caddy 2.11.4 → 2.11.9, de 49 (1 crítica) a 17 sin críticas; rclone 1.75.1 → 1.76.1, de 27 a 2; alpine 3.24.2 → 3.25.1, de 10 a 0 [V] | **No desplegado en ningún servidor.** El despliegue va en una ventana que autoriza el propietario, por uno de los dos caminos de [redespliegue-net-10016.md](../redespliegue-net-10016.md) §2, sin mezclarlos.<br>Trivy de la imagen de la versión, en PR-05.<br>Paquetes, Docker y Compose del equipo (F0) |
| **OP-04.** glibc del anfitrión y SQL Server | **No se ejecutó, por instrucción:** no se intervino Ubuntu ni se actualizó SQL Server.<br>Lo medido: la imagen de SQL Server 2022 CU27 tiene 97 altas; CU28-GDR1 baja a 19. Su glibc es 2.35-0ubuntu3.14 y la corregida, 3.19 [V] | **Anfitrión:** actualización de seguridad de `libc6` y `libc-bin` y reinicio, en una ventana acordada ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §1).<br>**SQL Server CU28-GDR1:** cambiarla no tiene vuelta atrás sobre los volúmenes. Lo decide el propietario antes de la instalación, con PR propia, las 4 suites SQL Server del CI y el ensayo sobre la copia (PR-06)<br>**2026-12-16, ensayo de SQL Server:** CU27 a CU28-GDR1 sobre una pila descartable con los datos de P-07, 0 fallas, y cuatro vueltas atrás probadas: las soportadas son el respaldo previo (oficial) y la copia en frío del volumen (de plataforma); las otras dos funcionaron, pero Microsoft no las soporta y el procedimiento las descarta ([sqlserver-actualizacion.md](../sqlserver-actualizacion.md)) |
| **OP-06.** Documentos históricos | Los scripts siguen validados en CI (A6).<br>**Prueba completa** sobre la base del piloto (OP-10), con los 3 documentos que subió la app:<br>1. Listado y verificador: 0 problemas. Las referencias DOC-C1 a DOC-E7 dan 0.<br>2. Se borra un archivo y se pisa otro: el verificador marca `FALTANTE` y `TAMANO_DISTINTO`.<br>3. Contra el respaldo: **2 de 2 `RECUPERABLE`** [V]. El respaldo se tomó copiando `uploads/` en solo lectura, que equivale a extraerlo de `files_<fecha>.tar.gz`; `backup.sh files` ya está validado en A8 | F3, sobre la copia del ensayo (PR-06) y después de cargar datos (PR-20). Reponer un archivo lo decide el propietario |
| **OP-07.** Cuentas de prueba y SuperAdmin de recuperación | Ensayo P-03 (A7): **23 OK y 2 informativos**. Alta del SuperAdmin principal y del de recuperación, rotación de la contraseña de `admin` con cierre de su sesión, baja de `admin`, `administrador` y las cuentas de prueba con sus sesiones cerradas, y recuperación con la cuenta de recuperación [V].<br>Último SuperAdmin, SA-00 a SA-10, en RCSI 0 y 1 [CI]. `consulta-cuentas-2fa.sql`: 0 filas [V] | PR-08: el propietario crea su SuperAdmin y el de recuperación, guarda la contraseña de recuperación fuera del equipo y recién entonces se desactiva `prov-admin`. Las cuentas de prueba no pasan a la instalación real. PR-09: Vendedor, Cajero, Gerente y el padrón de cada caja |
| **OP-08.** Respaldos y recuperación | A8 [V] y recuperación en CI [P].<br>Hoy, con rclone 1.76.1 y alpine 3.25.1, el simulacro SFTP completo (`test-offsite-sftp.sh`): copia cifrada, retención remota, fallos de conexión y de clave, corrupción y pérdida total con restauración: **89 de 89 en 450 s**, sobre el commit `3fb63323`, sin residuos [V] | F1: abrir el paquete con la passphrase de la custodia, `restore-test` local y contra la copia externa en el equipo, copia LUKS y copia fuera del local |
| **OP-09.** Firewall y monitoreo | **Simulación aislada:**<br>- Firewall `DOCKER-USER` real en un Docker-in-Docker descartable: **18 de 18**, después de arreglar la prueba (ver abajo).<br>- Suite P-05 `--in-dind`, 6 de 6 bloques: Tailscale 131, modelo de acceso 44, instalador 117, portabilidad 9, Caddy TLS 14 (con el Caddy nuevo) y firewall 18.<br>- Monitor con fallas reales (`isolated_smoke.py`, imagen de `13f3afef`): SQL, app y Caddy detenidos y recuperados en 9 casos, con 8 alertas, sus 8 `resolved` y sin repeticiones. No corre en el CI.<br>- Observador de la PC (`test-observador.ps1`): 49 de 49. Tampoco corre en el CI [V].<br>Cierre por defecto y vigilancia con systemd real: `network-security` de `13f3afef` [CI] y VM 26.04 del 27/11, 62 y 84 de 84 [P] | FW-1 con consola y `sudo`, `verificar-servidor.sh`, canal de alertas externo, energía y UPS, IP reservada y Tailscale (F2).<br>**Uptime Kuma sigue sin instalar** hasta resolver su riesgo residual: la 2.x vigente baja de 4.490 altas y críticas a 1.303, casi todas del Chromium que trae. Las condiciones para instalarlo están en [aceptacion-propietario.md](aceptacion-propietario.md), «Riesgos residuales conciliados»<br>**2026-12-16, observador externo:** Uptime Kuma descartado (2-slim: 8 críticas con arreglo publicado). Elegido Healthchecks.io, que no se instala y ya soporta `monitor.py`; validado contra Healthchecks autoalojado. Falta el registro del propietario y la prueba real con Telegram ([monitoreo-alertas.md](../monitoreo-alertas.md), «Observador externo: elección») |
| **OP-10.** CSP `Enforce` y piloto operativo | **CSP:** el CI de `13f3afef` corre con `ReportOnly` y el control de CSP da 0 [CI]. La terminal de aceptación hizo todo su QA de navegador con `Enforce`, en su propia instancia sintética: **ninguna violación atribuible a la app**. La única, `style-src-elem` en WebKit, la provoca la captura de pantalla de Playwright y ya estaba documentada el 14/12. Esta intervención no tocó `Security/Csp.cs`, las vistas ni los documentos de CSP.<br>**Piloto, ensayado con datos sintéticos:** **P-07** sobre la imagen de `13f3afef`, con V2 vigente desde el 15/12 como arranca el piloto: **131 de 131 en 56 s**. Recorre clientes, compras, stock, apertura de caja y cobros, cotización, venta, devoluciones y notas de crédito, crédito con documentos y cuotas, cierre de caja, reportes y permisos. Interfaz: 48 de 48, en 1366 y 390 px.<br>Sobre esa base:<br>- invariantes financieros: 14 en 0;<br>- unidades con número de serie: 13 en 0;<br>- documentos: 12 en 0;<br>- `p02-verificar-instalacion.sql`: sin FALLA. Las 5 ventas son V2, Subtotal + IVA = Total, V2 nunca es retroactiva y cada factura coincide con su venta [V] | **CSP:** ventana de al menos 10 días hábiles en `ReportOnly` con uso real, navegadores y dispositivos reales (G1 a G8 de [csp-enforce-activacion.md](../csp-enforce-activacion.md)). Activar `Enforce` lo autoriza el propietario.<br>**Piloto operativo:** usuarios y cajas reales (OP-07, PR-07 a PR-09), carga inicial y PR-22, que empieza con la primera operación real |
| **T2-08.** AutoMapper y licencias | En desarrollo no hace falta clave (A9).<br>P5 está respondida: elegibilidad Community confirmada el 15/12 ([licencias.md](licencias.md)).<br>[desarrollo-local.md](../desarrollo-local.md) explica cómo cargar la clave en user-secrets, si se quiere, sin que quede en el historial, y cómo comprobarla por nombre sin ver el valor. Se probó en un proyecto descartable: agrega la clave sin borrar los otros secretos [V] | Registro y clave (propietario), carga en PR-11 y verificación en PR-16 (F7)<br>**2026-12-16:** la licencia se valida al iniciar, el log confirma la clave válida con su vencimiento y el preflight avisa si falta la clave Community. La verificación del paso 3.4 de [licencias.md](licencias.md) pasa a ser positiva |

**Hallazgos de esta intervención, ya corregidos** (commits `134dfc4e` y `3fb63323`):

1. **Imágenes de soporte con vulnerabilidades altas y una crítica que ya tenían arreglo** (OP-03): se actualizaron Caddy, rclone y alpine, como figura en la tabla. El digest cambió en el compose y en todas sus copias: las pruebas de respaldo, firewall y DR, y las imágenes que descargan de antemano los workflows de respaldo. Cualquier PR que toque el compose dispara en CI la independencia del equipo, el simulacro SFTP, la rotación de claves y la DR integral.
2. **`test-firewall-isolation.sh --in-dind` no funcionaba.** Desde que el firewall falla cerrado, `bury-firewall.sh` toma su bloqueo con `flock -w`, y el `flock` de BusyBox del Docker-in-Docker no tiene `-w`: `apply` y `remove` fallaban y la prueba daba 5 FAIL. El CI no lo veía porque no usa Docker-in-Docker. Ahora instala el `flock` de util-linux.
3. **`isolated_smoke.py` validaba el monitor con una app vieja**, porque la imagen estaba fija. Ahora la toma de `BURY_SMOKE_IMAGE`.
4. **Observación falsa del smoke de interfaz de P-07** en el Dashboard a 1366 px. La página de llegada después del ingreso es el Dashboard: el smoke navegaba enseguida y cortaba su negotiate de SignalR y el pedido de notificaciones (`net::ERR_ABORTED`), que aparecían como fallidos. Se confirmó aparte que con la página quieta no falla nada. Ahora el smoke espera.
5. **`run-p07.sh` solo levantaba V1.** `P07_FISCAL_V2_DESDE` permite ensayar con V2, como arranca el piloto.

**No se actualizó, por decisión:**

- **La línea .NET 11:** EF e Identity 11.0.1, SqlClient 8 y AutoMapper 17. .NET 10 es LTS y está al día.
- **QuestPDF 2026.9.2:** antes hay que releer su licencia.
- **Las herramientas de prueba** (xunit 2.5.3, Test.Sdk 17.8.0, runner 2.5.3, coverlet 6.0.0): no tienen vulnerabilidades, y cambiarlas altera cómo se descubren y cuentan las pruebas que controlan los manifiestos del CI. Van en un lote propio, con el CI completo.
- **jQuery 3.6.0 y el cliente de SignalR 8.0.7:** no tienen avisos.

**En la PC quedan instalados los runtimes 10.0.8, 10.0.14 y 10.0.15.** La app usa 10.0.16, porque `global.json` y el runtime eligen el último parche. Desinstalarlos requiere administrador: es opcional y lo hace el propietario.

**Para repetir en Windows:**

- `test-p05-suite.sh` se corre desde Git Bash **sin** exportar `MSYS_NO_PATHCONV`. Con la variable, el Python de Windows recibe rutas `/tmp/...` que no encuentra, y Tailscale y el modelo de acceso fallan. En Linux, con el mismo árbol, dan 131 y 44 de 44.
- `test-offsite-sftp.sh` pide Linux. Como el Docker de WSL no funciona (L2), se corrió desde el contenedor auxiliar de A0.

# Parte B. Ruta U: actualizar la notebook de pruebas

**Para un servidor nuevo, seguir [instalacion-definitiva.md](../instalacion-definitiva.md) (Ruta N, vigente desde el 2026-12-18).** Esta parte queda para la Ruta U: actualizar
la notebook de 145 a 164 migraciones, con B-1 y la ventana FW-1. Nada de esta parte bloquea el desarrollo; siempre con autorización del
propietario.

## B0. El servidor Ubuntu de pruebas

La notebook `«IP de la notebook»` es **solo de pruebas**. Tiene dos instancias: `theburyproject-prov` (puerto 8443) y `theburyproject-notebook` (puerto 443). No se usa, no se consulta y no hace falta encenderla para cerrar el desarrollo.

La plataforma de referencia es Ubuntu con Docker Engine (AGENTS.md) y el servidor definitivo se instala con la Ruta N ([instalacion-definitiva.md](../instalacion-definitiva.md)). Los comandos de §2 usan la instancia de pruebas como ejemplo.

Último estado conocido, por si se vuelve a usar:

| Hecho | Marca |
|---|---|
| La notebook no responde por SSH ni por ping (00:24 y 00:31) y no figura en la tabla ARP de la PC | [V] 00:31 |
| El observador registró `CORRIENTE_PERDIDA` el 12/12 a las 17:48:59 y `EQUIPO_CAIDO` el 13/12 a las 03:08:58 («funcionaba a batería (2 %)») | [V] 00:31 |
| Lo último que llegó a la PC: el respaldo completo del 13/12 a las 03:00 (SQL y archivos, marcas `_ok-sql` y `_ok-files` de las 03:01) | [V] 00:31 |
| La base no tiene datos comerciales: un usuario y cero clientes, productos y ventas | [P] 12/12 |
| El corte de las 17:48 coincidió con la conexión de un adaptador USB con lector. Lo más probable es que se haya desenchufado el cargador, pero no está confirmado. El corte de las 16:24 sigue sin explicación | [P] 12/12 |

Si se vuelve a usar:

- Primero, F0.
- Con el equipo a batería no se abre ninguna ventana (PR-03).
- Mientras está caído, el observador conserva `"erp": "up"` en `estado.json`, porque es el último dato que tiene. No es una falla.

## 1. Resumen por frente

| Frente | Verificado | Preparado | Falta ejecutar | Bloqueo para la instalación real |
|---|---|---|---|---|
| Versiones y actualizaciones | Lo fijado en el repositorio y lo publicado hoy [V]; lo instalado en el servidor de pruebas [P] 12/12 (§3) | F0 | Según la plataforma que se elija: paquetes del sistema, Docker y Compose, y SQL Server CU28-GDR1. Caddy 2.11.9, rclone 1.76.1 y alpine 3.25.1 ya están fijados desde `134dfc4e` (A12) | Plataforma (P-04); cada ventana de mantenimiento requiere autorización |
| Respaldo y restauración | En local: `respaldo-local.ps1`, independencia del equipo 48/48 y reversión (A4, A8) [V]. En CI: recuperación, rotación de claves y SFTP [P] 14/12. Última copia del servidor de pruebas en la PC del 13/12 03:00 y los 6 paquetes de custodia con `sha256` OK [V] | F1 | `restore-test` local y contra la copia externa en el equipo real; prueba de la passphrase desde la custodia | Passphrases solo en el servidor de pruebas; copia fuera del local |
| Firewall, monitoreo, alertas y energía | Pruebas de firewall (aislamiento, cierre por defecto, vigilancia) en verde en el CI [V]; en local, firewall real en Docker-in-Docker 18/18, suite P-05 6/6, monitor con fallas 9/9 y observador 49/49 (A12) [V]; observador en ejecución [V]; firewall de la notebook que falla abierto y sin vigilancia [P] 12/12 | F2 | Ventana de firewall; canal de alertas externo; UPS | Energía; custodia de la passphrase; consola física y `sudo` |
| Documentos históricos y unidades con número de serie | Scripts validados en CI (A6) [CI]; prueba completa sobre la base del piloto: 2 de 2 archivos dañados `RECUPERABLE` desde el respaldo (A12) [V] | F3 | Sobre la copia del ensayo (PR-06) y después de cargar datos (PR-20) | Equipo real |
| Esquema físico | Comparador validado en local contra SQL Server, 7/7; las bases limpia y actualizada coinciden (A5) [V] | F4 | Exportar y comparar la copia migrada en PR-06 | Equipo real |
| Usuarios, permisos, 2FA y SuperAdmin | Transición de cuentas P-03 ensayada en laboratorio (A7) y procedimiento de permisos del circuito de venta con su reversión (A3) [V] | F5 | PR-07, PR-08 y el circuito de venta (PR-09 y PR-17) | Las personas las define el propietario |
| Migraciones | 145 en `1ba62e7a`; 164 en `main` `ed0c618e`; faltan 19, todas de moneda y dólares. B-1 ensayado hoy en Docker y LocalDB (A3) [V] | F6 | Ensayo B-1 sobre la copia (PR-06) y B-1 en la ventana (PR-13) | Autorización; aceptación |
| AutoMapper | La clave recorre `.env` → `docker-compose.yml` → `Program.cs` → `cfg.LicenseKey`; el preflight respeta `AUTOMAPPER_LICENSE_MODE`; AutoMapper 16.3.0 [V] | F7 | Registro y clave (propietario); carga en PR-11; verificación en PR-16 | La clave del propietario (no impide operar) |
| Despliegue, reversión y piloto | CI de `main` `ed0c618e` 6/6 en verde [V]; `rollback.sh` R1 a R4 en local (A4) [V]; los 14 scripts del procedimiento pasan `bash -n` [V]; piloto P-07 con V2 vigente, 131/131 e interfaz 48/48, con invariantes y `p02-verificar-instalacion.sql` sin falla (A12) [V] | F8 | PR-01 a PR-22 | Aceptación; equipo y energía |

## 2. Checklist con comandos

Los comandos usan la instancia de pruebas como ejemplo (B0).

**Desde la PC** (PowerShell). SSH con el cliente de Windows y la clave cargada en `ssh-agent`, porque el `ssh` de Git Bash no la ve:

```powershell
$S='«usuario»@«IP de la notebook»'; $SSH='C:\Windows\System32\OpenSSH\ssh.exe'; $SCP='C:\Windows\System32\OpenSSH\scp.exe'
```

**En el servidor**, al abrir cada sesión, desde el clon de la instancia. Estas funciones solo leen: la contraseña de `sa` no sale del contenedor `db`, y `sqlro` es la misma técnica que usa `verificar-servidor.sh`:

```bash
cd ~/theburyproject-prov
export PROY=theburyproject-prov ENVF="$PWD/.env" COMPOSE_PROJECT_NAME=theburyproject-prov COMPOSE_ENV_FILES="$PWD/.env"
DBN=$(sed -n 's/^MSSQL_DATABASE=//p' "$ENVF" | tail -n1); DBN=${DBN:-TheBuryProjectDb}
sqlq()  { docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$1" -h -1 -W -Q "SET NOCOUNT ON; $0"' "$1" "$DBN"; }
sqlro() {  # sqlro <archivo.sql> [cierre]: con «cierre», @Cierre = 1 en una copia; el original no cambia
  local t; t=$(mktemp)
  if [ "${2:-}" = cierre ]; then sed 's/DECLARE @Cierre bit = 0/DECLARE @Cierre bit = 1/' "$1" >"$t"; else cp "$1" "$t"; fi
  chmod 644 "$t"; docker cp "$t" "$PROY-db-1:/tmp/ro.sql" >/dev/null; rm -f "$t"
  docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$0" -I -b -W -s "|" -i /tmp/ro.sql' "$DBN"
}
```

El clon del servidor de pruebas está en `ea7229d8`, y a ese commit le faltan varios scripts de este checklist [V]:

- `consulta-cuentas-2fa.sql`
- `diagnostico-unidades-serie.sql`
- `documentos-diagnostico-referencias.sql`
- `documentos-cliente-listado-archivos.sql`
- `dolarizacion-f6-preflight.sql`
- `exportar-esquema.sql`
- `escrituras.sh`
- `permisos-circuito-venta.sh`
- `verificar-archivos-documentos-cliente.sh`

**No actualizar el clon para conseguirlos:** de él leen los cron de respaldo, y actualizarlo es parte del despliegue. Los SQL se copian a `/tmp` desde la PC, desde el worktree del commit aceptado:

```powershell
$R='D:\git\theburyproject1-infra'   # o el worktree del commit aceptado
& $SSH $S 'mkdir -p /tmp/infra-ro'
& $SCP "$R\scripts\sql\consulta-cuentas-2fa.sql" "$R\scripts\sql\p07-verificar-cuentas.sql" "$R\scripts\sql\p07-verificar-credito-cerrado.sql" `
       "$R\scripts\sql\diagnostico-unidades-serie.sql" "$R\scripts\sql\documentos-diagnostico-referencias.sql" `
       "$R\scripts\sql\documentos-cliente-listado-archivos.sql" "$R\scripts\sql\verificar-invariantes-financieros.sql" `
       "$R\scripts\sql\dolarizacion-f6-preflight.sql" "$R\scripts\qa\esquema\exportar-esquema.sql" "${S}:/tmp/infra-ro/"
```

### F0. Reencendido e inventario (solo lectura) — PR-03 y PR-04

Desde la PC:

```powershell
Test-Connection «IP de la notebook» -Count 2
Get-Content D:\bury-observador\eventos.log -Tail 6        # EQUIPO_RECUPERADO y CORRIENTE_RESTABLECIDA
curl.exe -s -o NUL -w "%{http_code}`n" --cacert D:\bury-observador\ca.crt --resolve tbp-prov:8443:«IP de la notebook» https://tbp-prov:8443/health/ready   # 200
```

En el servidor:

```bash
cat /sys/class/power_supply/AC/online /sys/class/power_supply/BAT0/capacity    # 1 y más de 80 antes de cualquier ventana
journalctl --list-boots --no-pager | tail -3
. /etc/os-release; echo "$PRETTY_NAME"; uname -r; [ -f /var/run/reboot-required ] && echo "REINICIO PENDIENTE"
stat -c '%y %n' /var/lib/apt/lists/*InRelease | sort | tail -1                # antigüedad del índice de paquetes
apt list --upgradable 2>/dev/null | tail -n +2 | wc -l                         # actualizables, según ese índice
apt list --upgradable 2>/dev/null | grep -c -- '-security'                     # de seguridad
docker version --format '{{.Server.Version}}'; docker compose version --short
cat .deploy-state/$PROY/current-image; git rev-parse --short HEAD; git status --porcelain
docker inspect --format '{{.Config.Image}} {{.Image}}' "$(docker compose ps -q app)"
docker compose exec app dotnet --list-runtimes
docker compose exec app dpkg-query -W libc6 libc-bin
docker compose exec db dpkg-query -W libc6
sqlq "SELECT SERVERPROPERTY('ProductVersion'), SERVERPROPERTY('ProductUpdateLevel'), SERVERPROPERTY('Edition')"
sqlq "SELECT COUNT(*), MAX(MigrationId) FROM __EFMigrationsHistory"
sqlq "SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()"   # PR-04: RCSI
df -h / /srv; free -h
```

Valores esperados, según el último estado conocido [P] 12/12:

| Componente | Valor esperado |
|---|---|
| Sistema | Ubuntu 26.04.1 LTS, kernel 7.0.0-48, sin reinicio pendiente |
| Paquetes | 107 actualizables, 0 de seguridad |
| Docker / Compose | 29.10.0 / 5.8.0 |
| Imagen y clon | `current-image` `theburyproject/erp:20261125-1ba62e7a`; clon `ea7229d8` sin cambios |
| App | .NET 10.0.13; glibc 2.39-0ubuntu8.9 |
| SQL Server | 16.0.4295.3 (CU27), Express; glibc 2.35-0ubuntu3.14 |
| Migraciones | **145**, la última `20261120015427_P02NotaCreditoFiscalExterna` |
| Disco | Al 22 % |

El RCSI nunca se consultó en el servidor: queda pendiente. Si resulta 0, el caso A2 sigue abierto ([aceptacion-propietario.md](aceptacion-propietario.md)), y activarlo es una decisión aparte.

**Detenerse** en cualquiera de estos casos ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §3):

- el commit de `current-image` no es `1ba62e7a`;
- `app` corre otra imagen;
- el clon tiene cambios;
- la cantidad de migraciones no es 145.

Para refrescar el índice de paquetes (`sudo apt update`) hace falta autorización: es un cambio en el equipo, aunque no instale nada.

### F1. Respaldo y restauración — PR-03, PR-12 y PR-20

Solo lectura, en el servidor:

```bash
B=/srv/bury-backups-prov
sqlq "SELECT TOP 4 type, backup_finish_date FROM msdb.dbo.backupset WHERE database_name = DB_NAME() ORDER BY backup_finish_date DESC"
grep -E 'copia externa (sql|files): subida y VERIFICADA' $B/logs/backup.log | tail -2
cat /etc/cron.d/bury-backup-prov; crontab -l | grep -i restore-test
lsblk -o NAME,SIZE,TYPE,FSTYPE,MOUNTPOINT; ls /dev/mapper/                       # copia LUKS: el disco no aparece desde el 28/11
```

Desde la PC:

```powershell
Get-ChildItem E:\bury-respaldo-pc\datos\erp\_ok-sql, E:\bury-respaldo-pc\datos\erp\_ok-files | Sort-Object LastWriteTime -Descending | Select-Object -First 2 Name, LastWriteTime
Select-String -Path D:\bury-observador\eventos.log -Pattern 'COPIA' | Select-Object -Last 4
```

Integridad de los paquetes de custodia, sin la passphrase. Hoy dio **6 de 6 OK** [V]:

```bash
cd /d/custodia-B-tbp && for f in */*.gpg; do [ "$(awk '{print $1}' "$f.sha256")" = "$(sha256sum "$f" | awk '{print $1}')" ] && echo "OK $f" || echo "FALLA $f"; done
```

Faltan ejecutar:

| Paso | Comando | Marca |
|---|---|---|
| Comprobar que la passphrase guardada **fuera** del equipo abre el paquete vigente (`bury-recovery_20261127-035932Z_74d1ce1c`) | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md) §8.1 y §8.2: `scripts/backup/recovery-package.sh verify <paquete>` desde WSL, con la frase sacada del gestor de contraseñas | [PEND] propietario. Hoy las passphrases están solo en el servidor de pruebas: si se pierde la notebook, las copias de la PC no se pueden leer |
| Prueba de restauración local y desde la copia externa. La última fue el 27/11 (local) y el 26/11 (externa); no se hicieron las semanales del 29/11, 06/12 y 13/12 ni la mensual del 01/12 | `scripts/backup/restore-test.sh && scripts/backup/restore-test.sh --offsite` | [PEND] con autorización. Restaura en `<db>_RestoreTest` y `<db>_OffsiteRestoreTest`, valida y las borra. No toca la base viva, pero escribe en el servidor. Fuera de 02:15–04:15. En local ya pasó dentro del arnés de independencia (A8) |
| Respaldo completo antes de cada cambio | `scripts/backup/backup.sh all` (detiene `app` unos segundos) | [PREP]; se corre en cada ventana |
| Copia LUKS | Reconectar el disco y verificarlo, o decidir reemplazarlo | [PEND] propietario |
| Copia fuera del local | Hoy la PC y el servidor están en el mismo lugar | [PEND] propietario: destino o aceptación escrita del riesgo |

### F2. Firewall, monitoreo, alertas y energía — PR-19

Solo lectura, sin `sudo`, en el servidor:

```bash
systemctl is-active docker bury-firewall bury-firewall-prov bury-firewall-watch bury-monitor   # hoy watch no existe [P]
sha256sum /usr/local/sbin/bury-firewall | cut -c1-16        # 9290e777… = versión que falla abierta; la de `main` es 1b03926c…
systemctl cat docker.service | grep bury-firewall            # «ExecStartPost=-…» = falla abierta
docker ps --format '{{.Names}} {{.Ports}}' | grep -E '0\.0\.0\.0|:::'   # solo Caddy, en 443 y 8443
systemctl show bury-monitor -p MemoryCurrent -p MemoryMax    # el 12/12 usaba 177 de 192 MiB
upower -i "$(upower -e | grep -m1 BAT)" | grep -E 'state|percentage|energy-full|capacity'
```

Desde la PC:

```powershell
22,443,8443,1433,8080,2019 | ForEach-Object { '{0} {1}' -f $_, (Test-NetConnection «IP de la notebook» -Port $_ -WarningAction SilentlyContinue).TcpTestSucceeded }   # True solo 22, 443 y 8443
(Get-ScheduledTask BuryObservador).State     # Running [V]
```

Faltan ejecutar:

| Paso | Procedimiento | Marca |
|---|---|---|
| **FW-1: ventana de firewall**, después de PR-03 y antes de cargar datos | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md) §1 a §7, en este orden:<br>1. Clon aparte `~/bury-fw` en el commit de `main`.<br>2. `check-config` y `verify` antes de cambiar nada.<br>3. Instalación.<br>4. Corte desde un origen no autorizado.<br>5. Vigilancia que repone una regla borrada.<br>6. Reinicio con la consola delante. | [PEND] con autorización. Requiere consola física, `sudo`, batería sobre 80 %, la PC encendida y la passphrase ya en custodia (§8). La lista PR-01 a PR-22 solo pide verificarlo (PR-19): **sin FW-1, PR-19 no puede pasar** |
| Verificación integral | `scripts/install/verificar-servidor.sh --project "$PROY" --lan-cidr 192.168.50.0/24 --fw-chain BURY-ERP-PROV --sudo-cmd sudo` | [PREP]; esperado: 0 FAIL |
| Alertas externas | Hoy solo avisan en la PC. El repositorio trae el reenvío a Telegram (`scripts/monitoring/telegram_relay.py`, `activar-canales.sh`) y el observador externo ([monitoreo-alertas.md](../monitoreo-alertas.md), «Uptime Kuma»), sin instalar | [PEND] propietario: canal, token y quién recibe |
| Energía | Cargador fijo, causa de los cortes y UPS. Batería con 40,3 de 45,7 Wh de diseño y 258 ciclos [P] 12/12 | [BLOQ] propietario |
| Red | IP reservada en el router para el servidor y la PC. Hoy usan Wi-Fi y DHCP | [PEND] propietario |
| Tailscale | Sin instalar; solo acceso por la red local | [PEND] decisión del propietario |

### F3. Documentos históricos y unidades con número de serie — PR-06 y PR-20

Los scripts ya están validados (A6). El resultado útil sale sobre la copia del ensayo (PR-06) y después de cargar datos reales (PR-20).

```bash
sqlro /tmp/infra-ro/diagnostico-unidades-serie.sql           # 13 controles; Hallazgos = 0
sqlro /tmp/infra-ro/documentos-diagnostico-referencias.sql   # DOC-C1..C5 y DOC-E1..E7; Hallazgos = 0
sqlro /tmp/infra-ro/verificar-invariantes-financieros.sql    # Violaciones = 0
# Archivos: el listado se genera sin encabezados y se compara con el volumen montado en solo lectura
docker cp /tmp/infra-ro/documentos-cliente-listado-archivos.sql "$PROY-db-1:/tmp/l.sql"
docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$0" -I -b -h -1 -W -w 65535 -i /tmp/l.sql -o /tmp/listado.txt' "$DBN"
mkdir -m 700 /tmp/docs-diag && docker cp "$PROY-db-1:/tmp/listado.txt" /tmp/docs-diag/
docker run --rm --network none --entrypoint bash \
  -v "${PROY}_bury-uploads:/w/uploads:ro" -v /tmp/docs-diag:/t:ro -v "$HOME/bury-fw/scripts/documentos:/s:ro" \
  "$(cat .deploy-state/$PROY/current-image)" /s/verificar-archivos-documentos-cliente.sh /t/listado.txt /w
```

Notas sobre el último paso:

- Usa la imagen del ERP ya instalada, que trae `bash`, para no descargar otra. La guía ([documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md) §2) usa `bash:5`.
- El script se toma del clon aparte `~/bury-fw` (FW-1), porque el de la instancia no lo trae.
- El listado y la salida identifican clientes: borrar `/tmp/docs-diag` y `/tmp/infra-ro` al terminar.
- Cualquier corrección de datos se autoriza aparte.

### F4. Esquema físico — PR-06

1. Exportar en el equipo, en solo lectura, sobre la base de la copia migrada del ensayo (proyecto de Compose `<ensayo>`). Tarda menos de un segundo y trae nombres de tablas y columnas, sin datos:

   ```bash
   docker exec -i "<ensayo>-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -b -y 0 -S localhost -U sa -d "$0"' "$DBN" \
     < /tmp/infra-ro/exportar-esquema.sql > ~/esquema-ensayo-$(date +%Y%m%d).jsonl
   ```

2. Traerlo a la PC y compararlo, con el comando de A5 y el turno tomado (§6). Criterio: **0 NUEVAS** ([scripts/qa/esquema/README.md](../../scripts/qa/esquema/README.md)). Si se pasa `QA_ESQUEMA_REFERENCIA` con la exportación de una instalación limpia de la misma versión, el criterio es 0 diferencias.

La base del servidor de pruebas (145) no se puede comparar contra la línea base (164). La comparación de una versión anterior contra otra de la misma versión ya está validada en local (A5, `BaseEnUnaVersionAnterior`). La comparación que decide es la del paso 1, después de B-1.

### F5. Usuarios, permisos, 2FA y SuperAdmin — PR-07, PR-08 y PR-09

```bash
sqlro /tmp/infra-ro/consulta-cuentas-2fa.sql                # 0 filas (el propietario decidió no usar 2FA). Con filas: decide el propietario cuenta por cuenta
sqlro /tmp/infra-ro/p07-verificar-cuentas.sql               # informativo
sqlro /tmp/infra-ro/p07-verificar-cuentas.sql cierre        # hoy debe FALLAR: hay un solo SuperAdmin (prov-admin) [P]
sqlro /tmp/infra-ro/p07-verificar-credito-cerrado.sql       # crédito cerrado, punitorio 0 % / 30 / 12 y control 1b (R-D1)
```

En pantalla: Mora → Configuración, con gracia 12 (criterio 9; ya se cargó el 26/11 [P]).

En pantalla: Configuración de pagos → Crédito personal (`/ConfiguracionPago/CreditoPersonal`), revisar y guardar una vez, para que la configuración de crédito exista antes del primer uso. Si falta, la app la crea con los valores por defecto en el primer pedido que la necesita (ADV2-1, [aceptacion-propietario.md](aceptacion-propietario.md), «Riesgos residuales conciliados»).

| Paso | Qué | Marca |
|---|---|---|
| PR-08 | El propietario crea, desde Seguridad → Usuarios, su SuperAdmin y uno de recuperación. Los dos ingresan, y la contraseña de recuperación se guarda fuera del equipo. Recién entonces se cambia y se desactiva `prov-admin` ([piloto-30-dias-preparacion.md](../piloto-30-dias-preparacion.md) §3). Control final: `verificar-servidor.sh … --cierre` sin FAIL. La secuencia completa ya se ensayó en laboratorio (A7) | [PEND] propietario |
| PR-09 | Quiénes son Vendedor, Cajero y Gerente, y el padrón de cada caja | [PEND] propietario |
| PR-09 → PR-17 | `scripts/ops/permisos-circuito-venta.sh preflight` | **Se mueve a la ventana (PR-17).** El script no está en el clon `ea7229d8`, y los permisos que revisa (`ventas.confirm` y los demás) los siembra el `migrate` de la versión nueva. Antes de migrar no da un resultado útil |
| PR-17 | `permisos-circuito-venta.sh preflight`, después `aplicar --autorizado PERM49-<yyyyMMdd>` **sin** `--conservar-invoice` (el Vendedor deja de facturar; respondida A el 13/12) y `verificar` | [PREP]; `aplicar` exige un respaldo completo de menos de 120 minutos. La versión de PowerShell, con su reversión, se ensayó en local (A3) |

Cuando migre, **el Vendedor deja de confirmar ventas**, porque hace falta `ventas.confirm` y su rol no lo recibe. Es el circuito Vendedor → Cajero → Gerente que ya aprobó el propietario ([preparacion-produccion.md](preparacion-produccion.md), D5).

### F6. Migraciones — PR-06, PR-13 a PR-15

| Revisión | Migraciones | Última |
|---|---|---|
| `1ba62e7a` (imagen instalada) y `ea7229d8` (clon) | 145 | `20261120015427_P02NotaCreditoFiscalExterna` |
| `8386d5fb` (previsualización), `main` `5ef4f0a2` y `main` `ed0c618e` | 164 | `20261209164330_Moneda_A10_AutorizacionInstalacionDolares` |

Faltan 19, todas de moneda y dólares, listadas en [preparacion-produccion.md](preparacion-produccion.md) D5. Ninguna PR posterior a `8386d5fb` agregó o cambió una migración [V].

- **No se aplican con `deploy.sh` ni con `install.sh`.** Se aplican con B-1, solo con autorización: escrituras congeladas, respaldo y `ERP_IMAGE=<tag> docker compose --env-file "$ENVF" -p "$PROY" run --rm -e Database__AllowDolarizacionFase4=true migrate` ([fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5).
- Los controles previos y posteriores salen de `dolarizacion-f6-preflight.sql`. Necesitan un login con `VIEW SERVER STATE` (`sa`): `sqlro /tmp/infra-ro/dolarizacion-f6-preflight.sql` debe dar `RESULTADO: GO`. El control C3 admite exactamente 145, 163 o 164.
- El `docker-compose.yml` que se instale tiene que incluir la corrección de L1: `migrate` sin MARS (A4). Es un cambio del compose, no de la imagen. Sin ella, `migrate` puede dejar una sesión huérfana que no se va esperando, y el preflight responde NO-GO.
- Si igual informa «1 sesión ajena» del usuario de migraciones justo después del `migrate`, esperar y repetir, sin saltear el bloqueo.
- Ensayos que ya pasaron y no se repiten [P]: 145 → 163 con `deploy.sh`, `rollback.sh` y restauración (8 y 9/12); 145 → 164 con datos sintéticos y control de esquema (11/12).
- Hoy se ensayaron 145 → 164 con la imagen de `ed0c618e` y la reversión, en Docker y en LocalDB (A3 y A4) [V].
- Falta el ensayo con la copia de la base real y la imagen exacta (PR-06).

### F7. AutoMapper — PR-11 y PR-16

Verificado hoy en `main` `ed0c618e` [V]:

- `.env.example` trae `AUTOMAPPER_LICENSE_MODE` y `AUTOMAPPER_LICENSE_KEY`.
- `docker-compose.yml` le pasa la clave solo a `app`.
- `Program.cs` la lee de la configuración y la asigna a `cfg.LicenseKey` solo si no está vacía, sin escribirla en el log.
- `preflight.sh` no exige la clave con `community` y la exige con el modo vacío, sin imprimirla.
- AutoMapper 16.3.0.

| Paso | Qué | Marca |
|---|---|---|
| Registro y clave anual | [licencias.md](licencias.md) §2. La clave va al gestor de contraseñas, nunca a un chat ni al repositorio | [PEND] propietario |
| PR-11, con `app` detenida | Editar el `.env` con un editor (no con `echo`), con permisos `600`: `AUTOMAPPER_LICENSE_MODE=community` y `AUTOMAPPER_LICENSE_KEY=<clave>` | [PREP] |
| PR-16 | `docker compose --env-file "$ENVF" -p "$PROY" logs app --since 15m \| grep -i -E 'luckypenny\|license'` → ninguna línea de aviso o error | [PREP] |

Nunca usar `docker compose config`, `docker inspect` ni `env` para comprobarla: imprimen la clave. Sin clave, la aplicación funciona igual y solo deja un aviso en el log (A9).

### F8. Despliegue, reversión y piloto — PR-01 a PR-22

Los pasos y sus criterios de corte están en [preparacion-produccion.md](preparacion-produccion.md) D6. El estado de hoy:

| Paso | Estado hoy | Marca |
|---|---|---|
| PR-01 Aceptación definitiva | Sobre `main` `ed0c618e` (incluye la PR #412), con su CI 6/6 en verde [V] | [PEND] propietario |
| PR-02 Contador (F1, F2, F4) y abogado (L1, L4) | Sin respuesta. No bloquea el desarrollo | [PEND] |
| PR-03 Energía y respaldos al día | Depende del equipo que se elija (B0) | [PEND] |
| FW-1 Ventana de firewall | Ver F2 | [PEND] |
| PR-04 Estado de partida y RCSI | F0 | [PREP] |
| PR-05 Imagen del commit aceptado, escaneada | Se construye en un clon aparte, no en el de la instancia, en tres pasos:<br>1. `git switch --detach <SHA> && TAG=theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD) && docker build -t "$TAG" .`<br>2. `scripts/deploy/preflight.sh --image "$TAG" --env-file "$ENVF" --project "$PROY"`<br>3. Trivy ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §8). La documentación fija Trivy 0.70.0 (la última publicada es 0.77.0): se usa la fijada, salvo que se decida otra cosa.<br>Conservar la imagen anterior; nunca `prune` | [PREP]; requiere el SHA aceptado |
| PR-06 Ensayo sobre la copia del último respaldo | En un proyecto de Compose aparte: B-1 145 → 164, `migrate` repetido sin pendientes, preflight SQL, F3, F4 e invariantes. Con datos sintéticos ya pasó en local (A3 a A5) | [PREP] |
| PR-07 a PR-09 | F5 | [PREP] y [PEND] |
| PR-10 Fecha y hora | 60 minutos, fuera del horario de ventas; a los 40 minutos sin PR-15 en verde, se vuelve atrás | [PEND] propietario |
| PR-11 a PR-18 Ventana | Comandos en D6 y en [fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5 y §14. Se agregan F7 (PR-11 y PR-16) y el `preflight` de permisos (PR-17) | [PREP] |
| Reversión | **Imagen:** `scripts/deploy/rollback.sh --confirm-compatible --env-file "$ENVF" --project "$PROY"` (ensayado en local, A4). Vuelve a la imagen anterior sin deshacer el esquema y **reintroduce** .NET 10.0.13 y glibc 8.9, así que es temporal.<br>**Base:** solo si B-1 falla, restaurando el completo de PR-12, con autorización.<br>Usar el `rollback.sh` del clon ya actualizado: el de `ea7229d8` tiene el defecto que corrigió #382 | [PREP] |
| PR-19 Firewall y monitoreo | Depende de FW-1 | [PEND] |
| PR-20 Respaldo nocturno, copia a la PC y diagnósticos | F1 y F3 | [PREP] |
| PR-21 Mercado Libre real y el caso D-1 en un teléfono | Después del despliegue | [PEND] |
| PR-22 Piloto de 30 días | Empieza con la primera operación real: verificar la versión fiscal 2 y que Subtotal + IVA = Total (`p02-verificar-instalacion.sql`). Generar un paquete de recuperación nuevo y custodiarlo | [PEND] |

## 3. Inventario de versiones

| Componente | Instalado en el servidor de pruebas ([P] 12/12) | Fijado en `main` `ed0c618e` [V] | Publicado hoy [V] | Qué hace falta |
|---|---|---|---|---|
| Sistema operativo del equipo | Ubuntu 26.04.1 LTS, kernel 7.0.0-48; 107 actualizables, 0 de seguridad; glibc 2.43-2ubuntu2.8 | — | No se puede consultar con el equipo apagado | Según la plataforma elegida (P-04): ventana de mantenimiento con autorización |
| Docker Engine / Compose | 29.10.0 / 5.8.0 | — | 29.10.2 (10/12) / 5.8.1 (27/11) | Ventana de mantenimiento con autorización, antes del despliegue |
| Imagen del ERP | `20261125-1ba62e7a`: .NET 10.0.13, glibc 2.39-0ubuntu8.9 | `aspnet:10.0` con digest `e4f02c02…` (10.0.16, compilada el 08/12). El `Dockerfile` exige glibc 2.39-0ubuntu8.13 o posterior y falla el build si no la alcanza | `aspnet:10.0.16` recompilada el 15/12 (`70aed277…`, misma versión de .NET); no hay 10.0.17 | El despliegue (PR-05 a PR-15) trae 10.0.16 y el glibc corregido. Actualizar el digest es un lote de dependencias aparte (T2-06) |
| SQL Server | 2022 CU27, 16.0.4295.3, Express; glibc 2.35-0ubuntu3.14 | `mssql/server@sha256:4402d880…` = `2022-CU27-ubuntu-22.04` (16.0.4295.3, compilada el 26/08). **Desde el 2026-12-18 el repositorio fija `aa8b3d8c…` = `2022-CU28-GDR1-ubuntu-22.04`** (16.0.4335.5) | `2022-CU27-GDR2` (16.0.4315.2, 22/10) y `2022-CU28-GDR1` (16.0.4335.5, 05/12; es `2022-latest`) | **Hay dos compilaciones de seguridad (GDR) posteriores a la instalada.** Cambiarla requiere una PR propia: el digest está en `docker-compose.yml`, que también usan `db-init` y los respaldos. Esa PR necesita las 4 suites SQL Server del CI, ensayo sobre la copia y ventana. Antes de decidir, leer la nota de Microsoft de cada GDR. Trivy 0.70.0 del 16/12: CU27 97 altas y críticas con arreglo (glibc, openssl, apt, Go); CU28-GDR1 (`aa8b3d8c…`) 19 (A12). La red de la base es interna. Decide el propietario y no forma parte del despliegue del ERP |
| Caddy | — | `caddy:2-alpine`, `de23def3…` = v2.11.4 (desde el 22/09) | v2.11.9 | **Actualizada en `134dfc4e`** a `003a9780…` = v2.11.9. Trivy: de 49 altas y críticas con arreglo (1 crítica) a 17, sin críticas (A12) |
| rclone | — | `rclone/rclone:1`, `45401ad7…` = 1.75.1 (desde el 22/09) | 1.76.1 | **Actualizada en `134dfc4e`** a `62dae32d…` = 1.76.1. Trivy: de 27 a 2 (A12). La copia externa se probó con el simulacro SFTP local; el CI de la tanda lo repite |
| alpine | — | `alpine:3`, `294b683c…` = 3.24.2 (compilada el 17/09) | 3.25.1 | **Actualizada en `134dfc4e`** a `deacde40…` = 3.25.1. Trivy: de 10 a 0 (A12) |
| Trivy (escaneo) | — | 0.70.0 en la documentación | 0.77.0 | Decidir si se actualiza antes de PR-05 |
| Migraciones | 145 | 164 | — | F6 |

En la PC de desarrollo [V]:

- Docker Desktop 29.6.2.
- LocalDB 17.0.4025.3.
- .NET SDK con runtime 10.0.16, el del build de `ed0c618e`.

## 4. Bloqueos de la instalación real

Ninguno bloquea el desarrollo.

| # | Bloqueo | Impide | Evidencia | Lo levanta |
|---|---|---|---|---|
| B1 | Equipo de la instalación real sin decidir (P-04). El servidor de pruebas está apagado desde el 13/12 03:08 y usa Wi-Fi y DHCP | Todo lo que se ejecuta en el equipo: F0 a F6 en vivo, PR-03 en adelante | B0 | Propietario: equipo, energía estable y red |
| B2 | (Resuelto el 16/12) El CI de `main` `ed0c618e` terminó en verde, 6/6 | — | `ci-ed0c618e.txt` (A11) | — |
| B3 | Aceptación sin ejecutar | PR-01 | [aceptacion-propietario.md](aceptacion-propietario.md) | Propietario |
| B4 | Validaciones F1, F2, F4, L1 y L4 sin responder | PR-02 | [cuestionario-contador.md](cuestionario-contador.md), [cuestionario-abogado.md](cuestionario-abogado.md) | Contador y abogado |
| B5 | Passphrases solo en el servidor de pruebas | La prueba de custodia y FW-1 | [P] 12/12; los paquetes de la PC están íntegros [V] | Propietario (§8 del documento del firewall) |
| B6 | Firewall que falla abierto, sin vigilancia (servidor de pruebas) | PR-19 | [P] 12/12 | FW-1, con consola física y `sudo` |
| B7 | Copia LUKS caída y nada fuera del local | Recuperar ante robo o incendio | [P] 12/12 | Propietario |
| B8 | Un solo SuperAdmin | `p07 --cierre` y el piloto | [P] 12/12 | Propietario (PR-08; ensayado en A7) |
| B9 | Clave de AutoMapper | Quitar el aviso del log (no impide operar) | [licencias.md](licencias.md) | Propietario |
| B10 | `sudo` y la contraseña de `«usuario»` sin cambiar desde el 24/11 | FW-1 y cualquier verificación con root en ese equipo | [P] | Propietario |
| B11 | Actualizaciones de SQL Server, Docker y del sistema (Caddy, rclone y alpine ya actualizados, A12) | Cerrar las brechas de §3 | §3 [V] | Decisión del propietario sobre SQL Server y una ventana de mantenimiento del equipo |

## 5. Autorizaciones que van a hacer falta, en orden

1. Elegir el equipo de la instalación real (P-04). Si es la notebook de pruebas: ninguna autorización para enchufarla y encenderla, y después F0 en solo lectura.
2. Prueba de restauración local y desde la copia externa (F1).
3. Ventana de mantenimiento del equipo (paquetes, Docker y Compose), si se decide hacerla antes del despliegue.
4. FW-1: ventana de firewall.
5. SQL Server CU28-GDR1: **decidido y fijado en el repositorio el 2026-12-18** (las 4 suites SQL Server del CI en la PR de la instalación definitiva). Una instalación limpia nace en CU28-GDR1; en la notebook (CU27, Ruta U) falta el ensayo sobre la copia y la ventana ([sqlserver-actualizacion.md](../sqlserver-actualizacion.md) §3). Caddy, rclone y alpine ya están actualizados (A12).
6. PR-05 y PR-06: construir la imagen y ensayar sobre una copia en el equipo.
7. La ventana PR-11 a PR-18, nombrando imagen, fecha y hora, con las 19 migraciones y el cambio de permisos.
8. Activar RCSI, si PR-04 lo muestra apagado (decisión aparte).
9. Qué hacer con la instancia de laboratorio en el puerto 443 (`theburyproject-notebook`).

## 6. Coordinación con las otras terminales

**Worktree y alcance:**

- Esta intervención trabajó en su propio worktree, `D:\git\theburyproject1-infra`, rama local `task/preparacion-infraestructura`, sobre `main` `ed0c618e`.
- No tocó los worktrees de la última tanda, de la aceptación ni de la dolarización. Tampoco la previsualización (`:5288`), la base `TheBuryProjectDb` de la LocalDB ni las bases ajenas.

**Turno único para pruebas pesadas**, acordado el 2026-12-16 entre las terminales activas:

- Cuenta como pesado: la suite .NET, un bloque SQL, contenedores de SQL o de la app, un arnés grande o una restauración.
- Antes de algo pesado, mirar si existe `D:\git\_agent-coord\theburyproject1\turno-pesado.txt`.
- Si no existe, crearlo con una línea «sesión | qué | hora de inicio», y borrarlo al terminar. Si existe, esperar.
- La Parte A lo tomó de 02:08 a 02:43 y lo liberó. A12 esperó a que la terminal de aceptación lo liberara y lo tomó de 15:33 a 16:10, con aviso a esa terminal al soltarlo.

**CSP (OP-10), con la terminal de aceptación:** esa terminal hizo su QA de navegador con `Enforce` y anota sus resultados de CSP en su informe y en [aceptacion-propietario.md](aceptacion-propietario.md). Esta intervención no tocó `Security/Csp.cs`, las vistas ni `csp-enforce-*.md`, para no duplicar trabajo.

**Integración:** los cambios documentales (este checklist y [desarrollo-local.md](../desarrollo-local.md)) se integraron en la consolidación final del 2026-12-16, junto con la rama `task/cierre-funcional-seguridad-local`.

**Pruebas pesadas en el equipo real:** el ensayo PR-06, Trivy y el rendimiento C10 corren en ese equipo y no compiten con la PC, pero solo dentro de las ventanas autorizadas.

## 7. Evidencias

**Parte A:** ver A11.

**Parte B:** en `D:\git\QA-AUDITORIA\infraestructura-20261216\`, fuera del repositorio:

| Archivo | Contenido |
|---|---|
| `servidor-observador.txt` | SSH y ping sin respuesta, `estado.json` y eventos del observador desde el 12/12, archivos más nuevos del destino de copias, tarea del observador, `sshd` y espacio libre en `E:` |
| `custodia-sha256.txt` | Los 6 paquetes de `D:\custodia-B-tbp` con su `sha256` OK |
| `inventario-versiones.txt` | Digests y versiones de MCR y Docker Hub, versiones publicadas en GitHub, imágenes fijadas, migraciones por revisión, hashes del firewall y scripts cambiados desde las últimas corridas de recuperación en CI |
| `scripts-estatico.txt` | `bash -n` y opciones de los 14 scripts del procedimiento |
| `ci.txt` | Workflows y jobs de `main` `5ef4f0a2`, corridas de recuperación, SFTP e independencia del equipo, y la PR abierta |

Evidencias anteriores que se reutilizan:

- `D:\tmp\preparacion-servidor-20261212\INFORME.md` y `INFORME-2-diagnostico-operativo.md`: estado del servidor de pruebas del 12/12.
- `D:\git\QA-AUDITORIA\cierre-final-20261215\preparacion-definitiva\`: diagnósticos y esquema sobre la previsualización.
