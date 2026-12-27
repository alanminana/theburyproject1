# Backups y recuperación — TheBuryProject (Docker + SQL Server Express)

Objetivo: poder **perder el servidor y recuperar el ERP**, no solo tener un `.bak`. Todo el código está en
[`scripts/backup/`](../scripts/backup/) (versionado); la infraestructura (directorio de backups, herramientas) está en
`docker-compose.yml` (servicios del profile `tools`, que **nunca** arrancan con `docker compose up`).

Requisitos del host: Linux con `bash`, Docker Engine y **Docker Compose ≥ 2.24** (usa `env_file: required: false`).
Si los scripts no conservaron el bit ejecutable (clonado desde Windows): `git update-index --chmod=+x scripts/backup/*.sh` o `chmod +x scripts/backup/*.sh`.

## 1. Qué se respalda y por qué

| Dato | Dónde vive | Crítico | Si se pierde | Cómo se respalda |
|---|---|:-:|---|---|
| Base `TheBuryProjectDb` | volumen `bury-sqldata` | **Sí, irrecuperable** | se pierde el negocio | `BACKUP DATABASE` full diario + `BACKUP LOG` cada 15 min |
| Claves Data Protection | volumen `bury-keys` (`/keys`) | **Sí** | Se invalidan cookies y antiforgery **y los tokens de Mercado Libre guardados cifrados en la DB quedan ilegibles** (re-OAuth). Verificado: sin las claves, una sesión previa deja de valer | tar de archivos |
| `uploads` (documentos/imágenes de clientes) | volumen `bury-uploads` | **Sí, no regenerable** | se pierden los documentos | tar de archivos |
| `App_Data` (contratos de venta a crédito generados) | volumen `bury-appdata` | **Sí, no regenerable** | se pierden los contratos emitidos | tar de archivos |
| `caddy-data` (CA interna de Caddy + certificados) | volumen `caddy-data` | No — *acelera* la recuperación | Caddy regenera su CA y certificados internos; **los clientes deberán volver a confiar en la nueva CA raíz** (por eso conviene respaldar `caddy-data`) | tar de archivos (incluido, `BACKUP_INCLUDE_CADDY`); la clave privada de la CA puede sellarse aparte con `BACKUP_CA_KEY=seal` (`docs/backup-ca-key-custodia.md`) |
| `caddy-config` | volumen `caddy-config` | No | se regenera desde el `Caddyfile` | **no** se respalda |
| Esquema/seeds (roles, permisos, plantilla) | migraciones en la imagen | No | los recrea el servicio `migrate` | no |
| **`.env` y `backup-offsite.env`** | el servidor | **Sí** | sin ellos no se puede levantar el stack ni **descargar** la copia externa | **NO están en los backups** (son secretos): guardarlos en un gestor de contraseñas fuera del servidor |

## 2. Estrategia

| Elemento | Valor | Razón |
|---|---|---|
| Recovery model de la DB | **FULL** (ya lo es: hereda de `model`) | Permite recuperar hasta el último log backup. **Con FULL y solo fulls diarios el `.ldf` crece sin límite**, así que los log backups no son opcionales |
| SQL full | diario 02:30 (hora local) | Base chica (72 MB) → segundos; la ventana nocturna no molesta |
| SQL log | cada 15 min | RPO ≈ 15 min. Cada log sale de pocos KB a pocos MB |
| Differential | **no** | Con esta base un full es barato; agregarlo suma pasos de restore sin beneficio real |
| Archivos | diario, junto al full, con `app` detenida ~10–15 s | Par SQL+archivos consistente (ver §7) |
| Retención local | 14 días (por nombre, UTC) y **siempre** los 3 más recientes de cada tipo | Cubre "descubrí tarde que estaba mal"; el mínimo evita vaciar el directorio si los backups dejan de generarse |
| Retención remota | 30 días | Más larga: es la copia que sobrevive al servidor |
| Copia externa | rclone (SFTP / S3 / B2 / Azure Blob…). `install.sh` deja `BACKUP_REQUIRE_OFFSITE=false`; se pasa a `true` después de un `restore-test.sh --offsite` en verde ([instalacion-definitiva.md](instalacion-definitiva.md), N-13) | Un backup solo en el mismo servidor no protege de perder el servidor |
| Prueba de restore | semanal, automática (`restore-test.sh`) | `RESTORE VERIFYONLY` **no** demuestra que el backup se pueda restaurar |
| RPO | ≈ 15 min (datos SQL); archivos: hasta 24 h (lo subido tras el último backup diario de archivos se pierde) | |

Si la base pasara a `SIMPLE`: solo se podría recuperar hasta el último full (RPO 24 h) y no hay log backups; `backup.sh log`
lo detecta y lo informa con `WARN` (no falla).

**Express**: no soporta `BACKUP … WITH COMPRESSION` (error 1844, verificado). `BACKUP_SQL_COMPRESSION=auto` lo omite en Express y
lo usa en otras ediciones. Límite de 10 GB de datos por base (el log no cuenta).

## 3. Backup manual

```bash
# desde la raíz del repo, con el stack corriendo
scripts/backup/backup.sh            # = all: full SQL + archivos (detiene app unos segundos) + copia externa + retención
scripts/backup/backup.sh full       # solo full SQL (online)
scripts/backup/backup.sh log        # solo log de transacciones (online)
scripts/backup/backup.sh files      # solo archivos (detiene app unos segundos)
echo $?                             # 0 = OK; ver códigos en §12
```

Qué hace `all`, en orden: prerequisitos → lock → **detiene `app`** → `BACKUP DATABASE … WITH CHECKSUM` → existencia y tamaño > 0 →
`RESTORE VERIFYONLY … WITH CHECKSUM` → `sha256` → tar de archivos (+ `gzip -t`, listado del tar, `sha256`) → **`app` vuelve a arrancar
y se espera a `healthy`** (también si algo falló: `trap`) → copia externa + verificación → retención (solo si todo lo anterior fue
OK). Si `app` estaba apagada antes, no se la arranca.

## 4. Backup automático

```bash
scripts/backup/install-schedule.sh --print                  # revisar qué se instalaría
sudo scripts/backup/install-schedule.sh --install           # /etc/cron.d/bury-backup
sudo scripts/backup/install-schedule.sh --uninstall
# opciones: --full-at 02:30  --log-every 15  --restore-test-day 0  --user root
```

Instala: `backup.sh all` diario, `backup.sh log` cada 15 min y `restore-test.sh` semanal. Los horarios de cron usan la **hora local
del servidor**; los nombres de archivo usan **UTC** siempre. stdout se descarta (va a `backup.log`); stderr va a
`/var/log/bury-backup-errors.log`. `--install` deja ese log con owner = usuario del cron (0600) e instala `/etc/logrotate.d/bury-backup`; la prueba de restore semanal publica `monitor-status/restore-test.json` para el monitor. Detalle y checklist: `docs/offsite-monitoring-activacion.md`. Un `log` que coincide con un `all` en curso sale con código 4 (omitido, sin ruido). Al revés (el `all`/`full`/`files` diario encuentra el lock tomado por un `log`: el cron de las 02:30 y el de */15 arrancan en el mismo segundo), el `all` **espera** el lock hasta `BACKUP_LOCK_WAIT_SEC` (default 180 s); si sigue ocupado sale con código 4 y deja un `[ERROR]` en `/var/log/bury-backup-errors.log`, porque un respaldo diario que no corrió es un fallo, no un aviso (2026-11-20: en la VM de preproducción el diario de las 02:30 se omitió en silencio por esta carrera).
Alternativa a cron: un `systemd` timer que ejecute los mismos tres comandos.

## 5. Ubicación

> **Antes de levantar contenedores**: `scripts/backup/prepare-dir.sh` (lo invocan `install.sh` y `deploy.sh`). Si `BACKUP_DIR` no existe, `docker compose up db`
> lo crea como `root:root` y los scripts (usuario normal) dejan de poder escribir (reproducido). El script crea el directorio con tu usuario (700) o, si ya existe,
> **solo valida**: nunca cambia modo ni dueño de un directorio con datos; si es de root imprime el comando exacto de remediación sin ejecutarlo.


`BACKUP_DIR` en `.env` (default `./backups`; **en producción usar una ruta fuera del repo, idealmente otro disco**, p. ej.
`/srv/bury-backups`):

```text
$BACKUP_DIR/
  sql/    TheBuryProjectDb_full_2026-09-21_233000Z.bak (+ .sha256)   TheBuryProjectDb_log_2026-09-21_234500Z.trn (+ .sha256)
  files/  files_2026-09-21_233000Z.tar.gz (+ .sha256)     keys/ uploads/ appdata/ caddy-data/
  logs/   backup.log (rota a 5 MB, conserva 3)
  .bury-backup-root   marca sin la cual la retención se niega a borrar nada
```

`sql/` se monta en `db` como `/backups/sql` (separado de `bury-sqldata`). Permisos (verificados en Linux): `BACKUP_DIR` `700`;
`sql/` `750` dueño `10001` (usuario `mssql`), `.bak` `640`; `files/` `600 root`. Un usuario cualquiera del host **no** puede leerlos.
Para copiar fuera del servidor a mano: `sudo rsync -a $BACKUP_DIR/ destino:` (o usar la copia externa automática).

### 5.1 Dos instalaciones en el mismo servidor

Cada instalación necesita su propio clon, `BACKUP_DIR`, proyecto Compose y cron. Definir `COMPOSE_PROJECT_NAME` en el entorno o en el `.env` del clon
(el `docker-compose.yml` fija `name: theburyproject`; sin la variable un clon apunta a la pila de la otra) e instalar el cron con
`install-schedule.sh --install --project <proyecto> [--log-offset N]`. Los scripts abortan (exit 8) si el `db` del proyecto efectivo no monta el `BACKUP_DIR`
del clon, y un destino extraíble solo lo usa la instalación que lo reclamó. Detalle, pruebas y riesgos: [p06-cierre-tecnico-dos-instalaciones.md](p06-cierre-tecnico-dos-instalaciones.md).

## 6. Copia externa

Un solo mecanismo (rclone, en un contenedor `backup-offsite`) con destino configurable; **el proveedor lo elige el usuario** (ver 6.1).
Las credenciales viven solo en `backup-offsite.env` (0600, fuera de Git y de la imagen); en `.env` solo van `BACKUP_REMOTE` y flags.
**Siempre cifrar** (remoto `crypt`, 6.3): los backups contienen datos de clientes y las claves de Data Protection.

### 6.1 Qué ubicación elegir

| Opción | Ventajas | Riesgos / costo | Cuándo |
|---|---|---|---|
| **Disco USB externo / NAS** en el mismo local (backend `local`, overlay `docker-compose.offsite-disk.yml`) | Sin cuenta ni Internet; barato; restauración rápida (red local/USB) | Mismo sitio: **no protege de incendio, robo o inundación**; el disco desconectado deja el punto de montaje vacío (por eso el centinela, 6.2); hay que rotar/llevar el disco | Mínimo viable; complemento de una copia fuera del local |
| **SFTP a otro equipo / otra sede** | Sin cuenta cloud; otro sitio físico; control propio | Hay que mantener ese servidor (disco, SO, clave SSH); sin hash remoto → verificación byte a byte (más lenta); fijar la host key | Si ya existe otra sede o un VPS propio |
| **Nube S3 compatible / Backblaze B2 / Azure Blob** | Otro sitio, durabilidad gestionada, hashes remotos, versionado/object-lock opcional | Cuenta y facturación; salida a Internet; una access key robada borra todo si no se limita al bucket (usar clave solo-bucket; ideal sin permiso de borrado + retención por el proveedor) | **Recomendado como copia fuera del local** |

Recomendación para un uso local: **dos copias externas** — disco externo cifrado (restauración rápida) + nube cifrada con clave limitada
al bucket (sobrevive al local). El script sube a un solo `BACKUP_REMOTE`; para dos destinos se encadena un remoto `union`/segunda tarea
(no implementado: hoy se elige uno y el segundo se copia a mano con `rsync`/`rclone sync`).
Sea cual sea: guardar `.env`, `backup-offsite.env` y las **dos passwords de crypt** en un gestor de contraseñas **fuera del servidor**.

### 6.2 Procedimiento: disco externo / NAS (probado el 2026-10-29)

**Disco USB en el servidor Linux (desde el 2026-12-26):** `scripts/backup/preparar-disco-externo.sh` hace los pasos 1 a 4. `preparar`
formatea y monta por UUID con `nofail`; `configurar` escribe el `.env`, `backup-offsite.env` y el centinela; `comprobar` revisa todo. Los
comandos están en [instalacion-definitiva.md](instalacion-definitiva.md) N-13. Los pasos de abajo quedan para un NAS o un montaje propio.

1. Montar el disco/NAS en el host (Linux: `/mnt/bury-offsite` por `fstab`/`systemd.mount`; Windows+WSL2: ruta visible en WSL). Debe ser **otro
   disco o equipo**, no `BACKUP_DIR` ni el volumen de datos.
2. En `.env` (el cron/Task Scheduler no heredan variables de entorno: va todo aquí):

   ```text
   COMPOSE_PATH_SEPARATOR=,
   COMPOSE_FILE=docker-compose.yml,docker-compose.offsite-disk.yml
   BACKUP_OFFSITE_DISK_DIR=/mnt/bury-offsite
   BACKUP_REMOTE=secure:erp
   BACKUP_REQUIRE_OFFSITE=true
   BACKUP_OFFSITE_MARKER=.bury-offsite-ok
   ```

3. En `backup-offsite.env` (`chmod 600`): `RCLONE_CONFIG_OFFSITE_TYPE=local` y el bloque `crypt` de 6.3 con `RCLONE_CONFIG_SECURE_REMOTE=offsite:/offsite-disk/erp`.
4. Crear el centinela **una vez, con el disco montado**: `docker compose run --rm -T --no-deps backup-offsite touch secure:erp/.bury-offsite-ok`.
   Si el disco se desconecta, el directorio queda vacío; sin centinela rclone escribiría igual en el disco del servidor y el log diría
   «subida y VERIFICADA» (reproducido). Con `BACKUP_OFFSITE_MARKER` el backup falla con exit 6 antes de subir nada.
5. Probar: `scripts/backup/backup.sh full` → `copia externa sql: subida y VERIFICADA`, exit 0; `scripts/backup/fetch-offsite.sh --list`.

Desde el 2026-12-26, además del centinela, `backup.sh` exige que `BACKUP_OFFSITE_DISK_DIR` exista y esté en otro dispositivo que `/` y que
`BACKUP_DIR` (`stat -c %d`). Si no, sale con exit 6 antes de subir nada (estado `offsite-disk` del monitor). La guarda rige aunque
`BACKUP_OFFSITE_MARKER` no esté configurado.

### 6.3 Cifrado (crypt) y otros proveedores

Generar dos passwords (una vez) y ofuscarlas: `docker run --rm rclone/rclone obscure "<password>"` (instrucciones y bloques SFTP/S3/B2/Azure
en `backup-offsite.env.example`). El remoto `secure` cifra **contenido y nombres**: en el destino solo se ven nombres opacos
(verificado). Sin las dos passwords los backups son ilegibles — es la propiedad buscada y también el riesgo: respaldarlas fuera del servidor.
SFTP/nube: completar el bloque `offsite` del proveedor, `BACKUP_REMOTE=secure:erp` (con `RCLONE_CONFIG_SECURE_REMOTE=offsite:<bucket-o-ruta>`)
y, en SFTP, la host key (`KNOWN_HOSTS_FILE`); el centinela no hace falta.

### 6.4 Integridad, retención y fallo (comportamiento verificado)

- Cada subida se **verifica**: con hash remoto, `rclone check`; sin hash (SFTP, `crypt`, disco local cifrado), byte a byte con `--download`.
  Al descargar (`fetch-offsite.sh`) se comparan además los `.sha256` calculados en origen. Un byte alterado en el remoto cifrado hace fallar la
  descarga (`failed to authenticate decrypted block`, exit 6) — probado.
- La subida cubre **todos los backups locales aún no subidos** (no solo los de esta corrida): si un `.trn` no pudo subirse (remoto caído),
  la corrida siguiente lo repone y la cadena de logs remota no queda con un hueco. La verificación activa solo cubre los archivos de la corrida.
- Retención remota (ver §8.1): por **tipo**, por el timestamp del nombre, con un **mínimo de copias completas** (`BACKUP_REMOTE_MIN_KEEP`, 3) y solo
  tras subir y verificar lo de esa corrida. Archivos ajenos, otras bases y subdirectorios no se tocan (probado). Con crypt/SFTP el borrado se hace por
  nombre exacto (`rclone deletefile`), nunca con comodines. La cuenta del servidor sigue pudiendo borrar el remoto: para ransomware o un servidor
  comprometido usar además la retención/inmutabilidad del proveedor (versionado u «object lock»); esta guarda no la reemplaza.
- `BACKUP_REQUIRE_OFFSITE=true`: exit 6 si `BACKUP_REMOTE` está vacío **o** el remoto no responde (SFTP caído, disco sin centinela, credenciales
  inválidas); el mensaje de `backup.log` incluye la causa real (`connection refused`, `no such host`, `permission denied`).
  Tras un fallo no corre la retención local por días: no se borra historial por antigüedad.
- Si la **única** falla de la corrida es la copia externa (exit 6 con el respaldo local bien), sí corre la retención por **capacidad** (§8.2),
  desde el 2026-12-26. Solo borra cuando el disco no alcanza (`BACKUP_MIN_FREE_GB` o `BACKUP_MAX_TOTAL_GB` mayores que 0) y nunca baja de
  `BACKUP_CAPACITY_MIN_CHAINS`. El motivo: con un disco externo ausente varios días, el disco del servidor, donde está también la base, no
  puede llenarse. El costo: puede borrar cadenas locales que nunca llegaron afuera. El monitor marca la corrida como CRITICAL.
  La retención remota no corre.
- Sin `BACKUP_REMOTE`, cada corrida avisa con `WARN` que los backups están solo en este servidor.

### 6.5 SFTP: configuración y simulacros (2026-11-12)

Para un SFTP externo basta `backup-offsite.env` y `.env` (host, puerto, usuario, contraseña o clave privada, `known_hosts`). El overlay
`docker-compose.offsite-sftp.yml` monta en solo lectura `BACKUP_OFFSITE_SSH_DIR` (directorio 700 fuera del repo con `known_hosts` y, opcional,
la clave privada) como `/config` en los contenedores rclone. **Fijar siempre la host key**: sin `known_hosts` rclone acepta cualquier servidor
(`backup.sh` lo avisa con WARN). **Con crypt, `BACKUP_OFFSITE_MARKER` es obligatorio**: una password crypt errónea no falla al subir, deja un
árbol paralelo ilegible. Detalle y resultados en `docs/backup-sftp-simulacros.md`.

Arnés `scripts/backup/test-offsite-sftp.sh` (Linux/WSL2, SFTP descartable con credenciales sintéticas, también en CI: `backup-offsite-sftp.yml`):
subida cifrada con nombres opacos, `deletefile` sobre crypt+SFTP con mínimo de copias, borrado denegado (exit 6 sin borrar más), cinco fallos de
conexión con causa legible y recuperación en la corrida siguiente, corrupción remota/local rechazada, pérdida total recuperada solo desde el SFTP
(misma base y archivos), password crypt errónea. No prueba un proveedor real (inmutabilidad, cuotas, cortes largos).

### 6.6 Custodia de claves y alertas

Las claves de descifrado y el material de recuperación **no** van junto a los respaldos cifrados ni en el servidor de backup: modelo, rotación y
actuación ante compromiso en `docs/backup-custodia.md`. `scripts/backup/check-custody.sh` (semanal por cron/tarea) verifica permisos, archivos con aspecto de
clave en `BACKUP_DIR`/destino offsite, secretos en logs, passwords crypt distintas y presencia de `BACKUP_REQUIRE_OFFSITE`; sale con 11 si falla y escribe
`monitor-status/custody.json`. `restore-test.sh --offsite` baja el último full desde el remoto (pasando por crypt) y lo restaura en una base aislada
`<db>_OffsiteRestoreTest`. `monitor.py` alerta `backup.custody` (8/15 d) y `backup.offsite-restore-test` (35/45 d; se programa mensual con
`install-schedule.sh --offsite-restore-test-dom N`, [backup-custodia.md](backup-custodia.md)).

### 6.7 PC Windows como destino SFTP temporal (2026-11-26)

Decisión del propietario para el piloto: la PC administradora recibe las copias (sin nube). **No es una copia fuera del local**: un robo o siniestro que alcance
a las dos máquinas se lleva todo. El servidor sube cifrado (`crypt`) y la PC solo guarda datos ilegibles.

1. En el servidor, clave dedicada en un directorio 700 fuera del repo (`~/.bury-offsite-sftp/id_ed25519`); pasar a la PC solo la parte pública.
2. En la PC, como administrador: `scripts/backup/destino-pc-windows.ps1 -ClienteIp <ip del servidor> -ClavePublica <.pub> -Raiz E:\bury-respaldo-pc -TopeGB 50`.
   Usuario sin privilegios, SFTP encerrado en la carpeta, solo clave y solo desde esa IP, puerto 2022 (el 22 puede estar tomado por WSL), cuota NTFS como tope.
   El informe imprime la clave de host: es la que va en `known_hosts` del servidor (nunca `ssh-keyscan` sin comparar). `-Quitar` cierra el acceso sin borrar copias.
3. En el servidor: `.env` con `COMPOSE_PATH_SEPARATOR=,`, `COMPOSE_FILE=docker-compose.yml,docker-compose.offsite-sftp.yml`, `BACKUP_OFFSITE_SSH_DIR`,
   `BACKUP_REMOTE=secure:erp`, `BACKUP_REQUIRE_OFFSITE=true`, `BACKUP_OFFSITE_MARKER=.bury-offsite-ok`, `BACKUP_REMOTE_RETENTION_DAYS=14`; `backup-offsite.env`
   (0600) con `OFFSITE_TYPE=sftp`, `PORT=2022`, `SHELL_TYPE=none`, `SECURE_REMOTE=offsite:/datos`, dos passwords crypt y `SECURE_DIRECTORY_NAME_ENCRYPTION=false`
   (solo quedan legibles los nombres de carpeta `sql/` y `files/`, que el observador usa para saber qué dejó de llegar).
   **Antes de activar la copia programada, crear el centinela una vez** (sin él cada copia externa falla con exit 6 sin subir nada):
   `docker compose run --rm -T --no-deps backup-offsite touch secure:erp/.bury-offsite-ok`.
   **Obligatorio en `backup-offsite.env`** si el destino puede apagarse: `RCLONE_CONTIMEOUT=10s`, `RCLONE_TIMEOUT=60s`, `RCLONE_RETRIES=1`,
   `RCLONE_LOW_LEVEL_RETRIES=2`. Con los valores por defecto `rclone` **no se rindió en 15 minutos** contra un destino que no responde: la corrida retiene el
   bloqueo, las siguientes se omiten y la diaria (que espera 180 s) tampoco corre, es decir, se pierden también las copias **locales**. Con los límites falla
   con exit 6 en ~40 s (medido el 2026-11-26). Si la PC estaba apagada a las 03:00, la base pendiente se repone con la siguiente copia de logs, pero el tar de
   archivos espera a la próxima corrida `all`/`files` (o ejecutarla a mano).
4. **Regenerar el paquete de recuperación** (`recovery-package.sh create`) y llevar copia fuera del servidor: sin las passwords crypt las copias no se leen.
5. Programar `restore-test.sh --offsite` mensual: `install-schedule.sh --offsite-restore-test-dom N` ([backup-custodia.md](backup-custodia.md)).
6. Alertas: el observador de la PC (`instalar-observador.ps1 -DestinoRuta E:\bury-respaldo-pc\datos\erp`) avisa si el servicio cae, si dejan de llegar los logs
   (45 min), si falta la copia diaria (27 h) y por espacio (80 % / 95 % del tope). El monitor del servidor marca además `backup.offsite-*` y `backup.run-*`.

Límite de tamaño: la retención remota es por días; el tope real es la cuota. Si se llena, la subida falla (exit 6), se avisa y las copias locales siguen.

## 7. Consistencia de los archivos

Solo `app` escribe en `keys`, `uploads` y `App_Data`. Se eligió la opción más simple y segura: **detener `app` ~10–15 s** durante
`backup.sh all`/`files`, leer los volúmenes en **solo lectura** con tar y volver a arrancarla. Así (a) no hay archivos a medias y
(b) el full SQL y el tar son un **par coherente** (los documentos referenciados por la DB existen en el tar). Snapshots de
volumen/LVM lo evitarían, pero exigen infraestructura que no se asume. `caddy-data` se lee sin detener Caddy (escrituras raras y
atómicas). Para no detener `app`: `BACKUP_STOP_APP=false` (aceptando que el par SQL/archivos puede diferir por segundos).

### 7.1 Si el backup muere con `app` detenida

`stop_app` escribe `$BACKUP_DIR/.app-stopped-by-backup` **antes** de detener `app` y la borra solo cuando `app` vuelve `healthy`. Si el proceso muere
(SIGKILL, corte de luz) la marca queda. **Cualquier** corrida siguiente de `backup.sh` (incluido `log`, cada 15 min) toma el lock, ve la marca y
levanta `app` (probado con SIGKILL real: marca + `app` detenida → `backup.sh log` la recupera y borra la marca). Con `restart: unless-stopped`, Docker
**no** reinicia un contenedor detenido a mano tras reiniciar el host; por eso hace falta la marca. Reglas:

- Sin marca, `backup.sh` **no** arranca una `app` detenida (p. ej. detenida por el operador para un restore).
- `restore-files.sh` (con el lock tomado y `app` detenida) borra la marca: el operador asume el control. `--list` no la toca.
- Si `app` no llega a `healthy`, la marca **persiste** y se reintenta en la siguiente corrida (exit 10; no queda en silencio).
- El lock es `flock` (el kernel lo libera aunque el proceso muera; los hijos de `docker` no heredan el descriptor). `restore-files.sh` y `restore-sql.sh`
  (este último solo cuando el destino es la base de producción) toman **el mismo lock** y borran la marca bajo él: un restore no corre a la vez que un backup
  ni deja que una corrida programada arranque `app` a mitad (probado: `restore-sql` con un backup en curso sale con exit 4). **Sin `flock` (util-linux) los
  scripts rechazan operar** (exit 8); el lock por directorio solo existe con `BURY_ALLOW_DIR_LOCK=1` para tests/desarrollo porque dos recuperadores sucesivos de un
  lock huérfano podrían entrar a la vez.
- Cobertura real: un corte del **host completo** se recupera en la siguiente corrida programada; si el Programador de tareas o Docker no arrancan tras el
  reinicio, nada corre: hace falta la alerta por ausencia de éxito reciente (`docs/monitoreo-alertas.md`).

## 8. Retención

`backup.sh` la aplica al final de cada `all`/`full`/`files` exitoso:

- Se borran solo archivos cuyo **nombre coincide exactamente** con el patrón que generan los scripts (`<db>_full_<UTC>.bak`,
  `<db>_log_<UTC>.trn`, `files_<UTC>.tar.gz`) y su `.sha256`. Archivos ajenos, otras bases y subdirectorios **no se tocan**.
- Antigüedad por el **timestamp del nombre**, no por mtime.
- Siempre se conservan los `BACKUP_RETENTION_MIN_KEEP` (3) más recientes de cada tipo.
- Los `.trn` solo se borran si son anteriores al full más antiguo que se conserva.
- Guardas: `RETENTION_DAYS` entero ≥ 1, `DB_NAME` validado, rutas literales dentro del contenedor y marca `.bury-backup-root`
  obligatoria (si el volumen no está montado, no borra nada).

### 8.1 Retención remota (reescrita 2026-11-07)

Antes borraba por `mtime` **ambos tipos en cualquier modo ≠ `log`** y sin mínimo: una corrida `files` borraba también los fulls SQL remotos
(reproducido). Ahora (`backup.sh`, `remote_retention` + `remote_prune_plan` en `lib.sh`):

| Regla | Detalle |
|---|---|
| Por tipo | `full` y `files` se podan solo si **esta corrida** subió **y verificó** ese tipo (modos `all`/`full` → fulls y logs; `all`/`files` → tars). El modo `log` **nunca** borra. Un `files` jamás toca `sql/`. |
| Edad | Por el **timestamp del nombre** (UTC), no por `mtime`; `BACKUP_REMOTE_RETENTION_DAYS=0` = no borrar nada. |
| Mínimo | Se conservan **siempre** los `BACKUP_REMOTE_MIN_KEEP` (3) más recientes por tipo. Con menos de ese número de copias *completas* no se borra nada (`GUARD`). |
| «Completa» | Principal y `.sha256` presentes y no vacíos. **No** prueba que se restaure (eso lo hacen `VERIFYONLY` + `rclone check` de la corrida que lo subió y `restore-test.sh`): `MIN_KEEP` garantiza *N copias completas*, no *N restaurables*. |
| Logs `.trn` | Solo se borran los anteriores al full retenido más antiguo **y** al corte de edad. |
| Dos fases | Primero se listan y planifican **todos** los tipos; solo si todo salió bien se ejecuta. Un fallo de subida, verificación, listado o plan ⇒ **cero borrados** (probado, incluso «SQL bien y files fallido»). Si `deletefile` falla a mitad, se detiene y el mensaje dice cuántos se borraron. |
| Listado válido | Debe contener principal y `.sha256` de lo de esta corrida; un listado vacío/parcial sin ellos aborta. Con password `crypt` equivocada el remoto «parece» casi vacío y la guarda de mínimo impide borrar (probado). |
| Reloj | Un nombre con fecha futura (> ahora + 10 min) o imposible (`02-30`) en el remoto anula la poda de ese tipo. Un reloj *adelantado* en el servidor haría «viejas» copias válidas, pero el mínimo de 3 y el principio «solo tras subir esta corrida» acotan el daño; mantener NTP. |
| Pares conservados | El manifiesto `set_<ts-tar>_<ts-full>.txt` (§10.2) se borra junto con su tar. Los **fulls que referencia el manifiesto de un tar que se conserva no se borran** (ni local ni remotamente): si no, fulls independientes más nuevos (p. ej. previos a un deploy) desplazarían el full de un par recuperable. Se calcula después de decidir qué tars se podan en la misma corrida; el piso de los logs incluye esos fulls protegidos. Probado local y remoto. |
| Ajenos | Otras bases, sufijos extra, subdirectorios, `*.failed-verify`, notas: nunca se proponen. |

Límites conocidos: un lock local no coordina **otro servidor** que escriba el mismo remoto (un solo escritor por destino); y el timestamp del
nombre no es evidencia de cadena LSN, por eso la poda de logs es conservadora (solo anteriores al full más antiguo retenido).

### 8.2 Retención por capacidad y disco extraíble (2026-11-15)

Estado de la suposición de hardware: **no está confirmado** que el servidor definitivo tenga un segundo disco interno. El mecanismo es **independiente de cuántos discos haya**:
opera sobre el directorio `BACKUP_DIR` (y, si se define, sobre `BACKUP_REMOVABLE_DIR`) y mide el espacio del volumen donde está cada uno. Según el escenario:

| Escenario | Qué configurar | Riesgo que sigue abierto |
|---|---|---|
| Hay un segundo disco interno dedicado | `BACKUP_DIR` en ese disco; `BACKUP_MAX_TOTAL_GB` ≈ 80 % de su capacidad | un solo servidor: no cubre robo, incendio ni fallo del equipo |
| **Un solo disco** (backups en el mismo volumen que SQL Server y Docker) | `BACKUP_MIN_FREE_GB` (p. ej. 20–30 GB) en lugar de un tope total, porque el volumen se comparte con la base y las imágenes | **un fallo de ese disco pierde la base y todas sus copias a la vez**: el disco extraíble (o cualquier destino físicamente separado) pasa de «futuro» a **necesario** |
| Disco extraíble | `BACKUP_REMOVABLE_DIR` + marca; cifrar el disco si sale del servidor | depende de que alguien lo conecte y lo rote |

No se contratan servicios cloud de backups (decisión del propietario), así que sin un destino físicamente separado la recuperación ante la pérdida del disco no está garantizada.
Con los valores por defecto (`0`) la retención por capacidad no hace nada. La retención por días (§8) no
acota el uso de disco: si los backups crecen o se acumulan, el disco se llena y `BACKUP DATABASE` falla. La retención **por capacidad** lo acota
(`scripts/backup/lib-capacity.sh`; la corre `backup.sh` tras la retención por días y puede correrse sola con `retention-capacity.sh`).

#### Variables (en `.env`; `0` = sin límite; si ambos límites son `0` no hace nada)

| Variable | Default | Significado |
|---|:-:|---|
| `BACKUP_MAX_TOTAL_GB` | `0` | Tope de GB que ocupan los backups gestionados de `BACKUP_DIR` (`sql/` + `files/`; acepta decimales, p. ej. `0.5`). No cuenta `logs/`, `monitor-status/` ni archivos ajenos. |
| `BACKUP_MIN_FREE_GB` | `0` | GB libres que debe conservar el filesystem de `BACKUP_DIR` (útil si el disco lo comparten otros datos). |
| `BACKUP_CAPACITY_MIN_CHAINS` | `2` | Cadenas recuperables que la capacidad **nunca** borra (entero ≥ 1; las más nuevas). |
| `BACKUP_REMOVABLE_DIR` | vacío | Ruta **absoluta ya montada** del disco extraíble (ver abajo). Vacío = sin copia extraíble. |
| `BACKUP_REMOVABLE_MARKER` | `.bury-backup-removable` | Archivo-marca en la raíz del extraíble (se crea una vez a mano). |
| `BACKUP_REMOVABLE_REQUIRE_MOUNT` | `true` | Exige que la ruta sea un punto de montaje real (`mountpoint -q`). |
| `BACKUP_REMOVABLE_MAX_TOTAL_GB` / `BACKUP_REMOVABLE_MIN_FREE_GB` | `0` / `0` | Mismos límites, aplicados al extraíble. |

**Convivencia con la retención por días**: primero corre `BACKUP_RETENTION_DAYS`/`BACKUP_RETENTION_MIN_KEEP` (§8; ve *por tipo* de archivo) y después la
capacidad (ve *por cadena*). La capacidad puede borrar cadenas más jóvenes que `BACKUP_RETENTION_DAYS` —para eso existe—, pero **nunca baja de
`BACKUP_CAPACITY_MIN_CHAINS` cadenas**. Conviene `BACKUP_CAPACITY_MIN_CHAINS` ≥ 2: si el último full resultara dañado hay que poder retroceder a otro.

#### Qué es una cadena y cómo se borra

Una **cadena recuperable** es: un full completo (`<db>_full_<ts>.bak` + `.sha256`, ambos no vacíos) + los logs `<db>_log_<ts>.trn` con `ts` en
`[este full, el siguiente full)` + el tar de archivos (`files_<ts>.tar.gz`, `.sha256`, `.caseal`) y el manifiesto `set_<ts-tar>_<ts-full>.txt` que lo acredita.
El **manifiesto manda**: un tar sigue al full que nombra (aunque haya fulls intermedios, §10.2); sin manifiesto, al full anterior por fecha. Reglas:

- Se borra **de la cadena más antigua a la más nueva**, por cadenas enteras: nunca un full dejando huérfanos sus logs, ni logs que ya no se puedan aplicar.
  Los logs anteriores a todo full completo (huérfanos) se borran primero: no sirven a ninguna cadena.
- **La última cadena completa nunca se borra** y tampoco se baja de `BACKUP_CAPACITY_MIN_CHAINS`. Si aun así no se cumple el límite, el backup **falla de forma
  ruidosa**: `exit 7`, `ERROR` en `backup.log` («DISCO INSUFICIENTE: faltan N bytes …»), `monitor-status/capacity.json` con `exit 7`/`verified false` y alerta
  `backup.capacity` CRITICAL del monitor hasta que una corrida posterior cumpla el límite. Las cadenas que sí excedían el límite y no eran necesarias para el mínimo
  se borran igual (liberan espacio; no se pierde nada necesario).
- Un full incompleto (sin `.sha256` o 0 bytes) no cuenta como cadena ni se borra (`WARN`). Un nombre con fecha futura o imposible (`02-30`) anula la decisión
  (`GUARD`): si hay límites configurados y no se puede evaluar, falla ruidosamente en vez de borrar a ciegas.
- «Completa» = principal y `.sha256` presentes (como en §8.1): **no prueba que se restaure**; eso lo hacen `VERIFYONLY` de cada backup y `restore-test.sh`.

#### Seguridad del borrado

Solo toca archivos de `BACKUP_DIR/sql` y `BACKUP_DIR/files` cuyo **nombre canónico exacto** coincide con los que generan los scripts (cualquier otra cosa se ignora). El
plan se valida de nuevo con esa expresión antes de ejecutarse; el borrado corre en el contenedor `backup-files` (`/backups`, igual que `retention.sh`: los `.bak` son
de uid 10001), exige la marca `.bury-backup-root`, rechaza rutas fuera de `sql/`/`files/` (absolutas, `..`, `//`), **no sigue enlaces simbólicos** (un archivo-enlace se
ignora con `WARN`; si `sql/` o `files/` son enlaces no se borra nada). `retention-capacity.sh` resuelve `BACKUP_DIR` con `pwd -P` y rechaza vacío, `/` o un directorio sin marca.
Toma el **mismo lock** que los backups y restores (si hay otra ejecución: exit 4). El log lista cadenas y archivos, sin secretos.

#### Uso manual

```bash
scripts/backup/retention-capacity.sh            # --dry-run (default): muestra qué cadenas/archivos se borrarían; NO toca nada
scripts/backup/retention-capacity.sh --apply    # aplica (toma el lock)
```

**Ejemplo, disco de backups de 500 GB** dedicado a backups (full de ~30 GB, logs de ~2 GB/día): `BACKUP_MAX_TOTAL_GB=400` (deja 100 GB de margen para el siguiente
full y el crecimiento), `BACKUP_MIN_FREE_GB=60` (nunca menos que ~2 fulls de margen), `BACKUP_CAPACITY_MIN_CHAINS=2`. Con 14 días de retención por días el uso típico son
~14 cadenas ≈ 250 GB y la capacidad no actúa; si el full crece o se acumulan `files`, empieza a podar desde la cadena más antigua sin bajar de 2. Si 2 cadenas ya
superan 400 GB, el backup falla con exit 7 y hay que ampliar el disco. Regla práctica: `MAX_TOTAL_GB` ≥ `MIN_CHAINS` × (full + logs de un ciclo + tar) + un full de margen.

#### Disco extraíble (copia secundaria)

`scripts/backup/copy-removable.sh` (y `backup.sh`, tras cada `all`/`full`/`files` exitoso) copia al extraíble las cadenas completas que falten, **de la más nueva a la más
antigua**, solo los archivos ausentes o de tamaño distinto; cada copia va a `*.partial`, se **verifica por `sha256`** contra el `.sha256` del origen (si el origen no
coincide con su propio `.sha256` no se copia) y se renombra de forma atómica. Estructura en el destino: `<BACKUP_REMOVABLE_DIR>/bury-backup/{sql,files}`.

- **No asume letra de unidad ni ruta**: se configura la ruta de montaje (`/mnt/respaldo`, `/media/<usuario>/<etiqueta>`; en Windows vía WSL, `/mnt/e`). La ruta debe ser
  absoluta, sin espacios ni `:` y fuera de `BACKUP_DIR`. Para una ruta estable en Ubuntu, montar por `UUID` en `/etc/fstab` con `nofail`.
- **Disponible** = la ruta existe, es un punto de montaje real (`BACKUP_REMOVABLE_REQUIRE_MOUNT`), contiene el archivo-marca (`touch /mnt/respaldo/.bury-backup-removable`,
  **una sola vez**, con el disco correcto montado) y es escribible. La marca evita que, con el disco desconectado, se copie al disco del servidor.
- **Nunca falla el backup principal**: sin disco, `WARN` y `monitor-status/removable-copy.json` (`exit 1`, `verified false`, «atrasada: …»). Con `--strict` (manual) devuelve 1.
- **«Al día / atrasada»**: `verified true` solo si la cadena más nueva quedó completa y verificada en el extraíble; el estado conserva `last_success`. El monitor
  (`backup.removable-copy`) mide la antigüedad de ese último éxito: WARNING a 3 días, CRITICAL a 7 (configurable en `removable_copy`). Un disco desconectado unas horas
  no alerta; uno olvidado una semana sí.
- Con `BACKUP_REMOVABLE_MAX_TOTAL_GB`/`_MIN_FREE_GB` se copia solo lo que cabe (la cadena más nueva primero) y el destino se poda con las mismas reglas por cadena
  (nunca la última). La capacidad del origen **no** borra del extraíble (copias independientes). `--dry-run` (default manual) muestra lo que copiaría.
- Windows (host con WSL): montar el disco en Windows y usar la ruta de WSL (`/mnt/<letra>`); la letra la asigna Windows, por eso se configura en `.env` y no se asume.
  `docker compose run -v` monta esa ruta en el contenedor `backup-files`.

**Copia local cifrada en un segundo disco del mismo servidor (P-06, solo local).** `scripts/backup/setup-local-disk-copy.sh` crea un contenedor LUKS2 (archivo) dentro de un volumen ya montado
y lo deja en un punto de montaje propio para usarlo como `BACKUP_REMOVABLE_DIR` (+ `BACKUP_REMOVABLE_MAPPER`, `BACKUP_REMOVABLE_MAX_AGE_HOURS`). `verify-local-copy.sh` (diario)
verifica montaje, cifrado, sha256, antigüedad y espacio y alimenta al monitor (`backup.removable-verify`, CRITICAL inmediato); `restore-test-local-copy.sh` restaura desde esa copia
en un SQL Server descartable. **No es una copia externa.** Detalle y resultados: [`p06-respaldo-disco-local-vm.md`](p06-respaldo-disco-local-vm.md). Con `--name`/`--project` el mismo script crea una copia **independiente por instalacion** (clave, mapper y cron propios); produccion: [`p06-copia-cifrada-produccion.md`](p06-copia-cifrada-produccion.md).

#### Qué se probó y qué NO

Probado (`scripts/backup/test-retention-capacity.sh`, 98 comprobaciones; la parte sintética la corre `test-hardening.sh`, que corre en CI): modelo de cadenas con nombres
reales (full + logs + tar + manifiesto, manifiesto vs fecha, huérfanos, incompletos), borrado de la cadena más antigua, mínimo de cadenas, falla ruidosa, `--dry-run`, rutas
peligrosas, enlaces simbólicos, lock, extraíble ausente/presente/atrasado/corrupto/chico. Con `--db` (SQL Server real descartable, proyecto Compose `bury-bkcap-<rand>`):
4 cadenas reales (full + log) generadas por `backup.sh`, el tope borra **solo** la más antigua, **restore real** (`restore-sql.sh` con logs) del full más antiguo que queda
y del más nuevo, exit 7 + estado del monitor con tope imposible, restore de la última cadena tras la falla, y copia al extraíble por el contenedor `backup-files`.
**No probado**: el disco definitivo del servidor, sea interno dedicado o compartido (rendimiento, permisos); un disco extraíble físico (hot-plug, suspensión USB, NTFS/exFAT: sin `chmod`, lo copiado queda
accesible a quien monte el disco; **cifrar el disco** con BitLocker/LUKS si sale del servidor); ni la interacción con la copia externa real (la capacidad no mira el remoto:
su retención es la de §8.1). La capacidad suma archivos por nombre y tamaño; no es un contador de uso del filesystem (usar `BACKUP_MIN_FREE_GB` si el disco se comparte).


## 9. Restore

### 9.1 Restore de SQL (a una base distinta, no destructivo)

```bash
scripts/backup/restore-sql.sh --list
scripts/backup/restore-sql.sh --backup TheBuryProjectDb_full_2026-09-21_233000Z.bak --target-db TheBuryProjectDb_Check --with-logs
# punto en el tiempo (UTC, como los nombres): hasta el último log <= ese instante
scripts/backup/restore-sql.sh --backup ..._full_....bak --target-db X --with-logs --stopat '2026-09-21 14:05:00'
```

- Sin `--with-logs` recupera solo hasta el full; con `--with-logs` aplica los `.trn` posteriores en orden.
- Antes de restaurar: existe, tamaño > 0, `sha256`, `RESTORE VERIFYONLY`. Los archivos de datos se reubican a
  `/var/opt/mssql/data/<destino>*.mdf|ldf` (no pisan los de otra base).
- **Si la base destino ya existe, aborta** (exit 9). Reemplazarla exige `--overwrite --confirm-overwrite <mismo nombre>` y, si es
  la base del ERP, `app` detenida.

### 9.2 Prueba de restore periódica

```bash
scripts/backup/restore-test.sh      # último full + logs -> <db>_RestoreTest, DBCC CHECKDB, migraciones/tablas, y la elimina
```

Falla (exit 9) si el restore o `DBCC CHECKDB` fallan, si no hay historial de migraciones, o si el backup tiene *más* migraciones que
la base viva. Lo instala `install-schedule.sh` semanalmente. Es la prueba que sustenta el resto: **un backup no probado no existe**.

### 9.3 Restore de archivos

```bash
docker compose stop app                       # obligatorio
scripts/backup/restore-files.sh --list
scripts/backup/restore-files.sh --archive files_2026-09-21_233000Z.tar.gz          # aborta si algún volumen tiene contenido
scripts/backup/restore-files.sh --archive files_2026-09-21_233000Z.tar.gz --force  # vacía keys/uploads/appdata/caddy-data y restaura
docker compose start app
```

Conserva dueños (uid 1654 de `app`). Verifica `sha256` y el tar antes de tocar nada.

## 10. Recuperación completa: "perdí el servidor"

> **Procedimiento completo desde una máquina Ubuntu nueva** (requisitos, secretos, disco cifrado, imagen y puesta en operación):
> [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §6. Antes de `recover.sh` hay que construir la imagen y exportar `ERP_IMAGE`.
> Esta sección conserva el detalle técnico y la evidencia fechada.

Servidor nuevo (Linux + Docker + Compose ≥ 2.24 + `git`). **No** arrancar todavía el stack completo: si `app` arranca antes de restaurar
las claves, genera claves nuevas y las cookies/tokens viejos quedan invalidados.

> **Recomendado: `scripts/backup/recover.sh`** (ensayado 2026-11-24, notebook Ubuntu; `scripts/qa/p07/run-dr-datos.sh`). Orquesta los pasos 2-5 de abajo con salida estricta:
> verifica ANTES de tocar nada que existan el tar, el full y (con `--with-logs`) los logs con su sha256; restaura archivos y SQL; aplica una **compuerta** (base ONLINE, migraciones, ≥ 1 usuario, `DBCC CHECKDB`)
> y solo entonces levanta `app`/`migrate`/`caddy`. **Cualquier fallo detiene la recuperación sin levantar `app`/`migrate`** (si `docker compose up` corriera tras un restore fallido, `migrate` crearía una base **vacía** que
> arrancaría "sana"), deja la marca `BACKUP_DIR/.recovery-incomplete` y `scripts/deploy/preflight.sh` rechaza desplegar mientras exista. `--plan` solo muestra el par elegido; `--no-start` restaura y verifica sin arrancar;
> `--force-files` permite reintentar cuando los archivos ya se repusieron.
>
> **Permisos de los respaldos traídos de un extraíble u offsite.** La copia al extraíble hacía `cp` sin conservar dueño ni modo: `sql/` y los `.bak/.trn` quedaban `root:root` 700/640 y SQL Server (uid 10001) no los podía leer
> (`RESTORE VERIFYONLY` fallaba o "el backup no existe o está vacío"). Corregido en tres capas: `copy-removable` conserva dueño y modo del origen (mejor esfuerzo: NTFS/exFAT no soportan `chown`);
> `restore-sql.sh` corrige dueño/modo del directorio `sql/` y de cada archivo desde un contenedor root (el sha256 ya se verificó) y, si aun así SQL Server no puede leerlos, **aborta**.
> Ya no hace falta ningún `chown` manual.

```bash
# 1. Código y secretos
git clone <repo> /opt/bury && cd /opt/bury
#    ANTES de cualquier `docker compose up`: crear/validar BACKUP_DIR con tu usuario (si no existe, Docker lo crea root:root y los scripts fallan)
scripts/backup/prepare-dir.sh        # no cambia permisos de un directorio existente; si es de root te dice el comando exacto
#    restaurar .env y backup-offsite.env desde el gestor de contraseñas (chmod 600); BACKUP_DIR con espacio suficiente

# 2. Traer los backups desde la copia externa (verifica hashes y sha256)
scripts/backup/fetch-offsite.sh --list
scripts/backup/fetch-offsite.sh

# 3. Archivos persistentes (crea los volúmenes vacíos; app aún no existe)
scripts/backup/restore-files.sh --archive files_<ultimo>.tar.gz

# 4. SQL: levantar SOLO db y restaurar con el nombre real de la base (full + logs)
docker compose up -d --wait db
scripts/backup/restore-sql.sh --backup TheBuryProjectDb_full_<ultimo>.bak --target-db TheBuryProjectDb --with-logs

# 5. Resto del stack, con la imagen construida para este commit. Sin ERP_IMAGE, compose usa theburyproject/erp:local
export ERP_IMAGE="theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD)"
docker build -t "$ERP_IMAGE" .
docker compose up -d --wait
```

### 10.2 ¿Qué full y qué tar van juntos? (decisión explícita)

`restore-files.sh --list` marca los tars que tienen **par acreditado**: `backup.sh all` escribe `set_<ts-tar>_<ts-full>.txt` (nombres exactos, sha256 y si `app`
estuvo detenida) y lo sube con los archivos. `backup.sh full` (p. ej. el backup previo a un deploy) crea fulls *más nuevos* que el último tar: **«el
último de cada uno» no es un par**. Hay dos recuperaciones válidas; elegir y registrar cuál:

| Opción | Cómo | Resultado |
|---|---|---|
| **A. Par coherente** | tar con par acreditado + **su** full, `restore-sql.sh --backup <full-del-par>` **sin** `--with-logs` | Estado exacto de esa corrida: SQL y archivos coinciden. Se pierde lo posterior (hasta 24 h). |
| **B. SQL lo más reciente** | último full + `--with-logs` | Mínima pérdida de datos SQL, pero la base puede **referenciar documentos subidos después del tar** (que no existen) y datos cifrados con claves Data Protection posteriores al tar. |

Demostrado el 2026-11-07 (stack aislado): con logs, la fila posterior al tar existe en SQL y su documento no está en `uploads`; sin logs, ambos faltan y el
estado es coherente. Hoy el RPO de SQL (15 min) **no** es el RPO del ERP: documentos y claves tienen hasta 24 h. Para tars sin manifiesto (anteriores a este
cambio o de `backup.sh files`), el par con un full **no está acreditado**: tratarlo como opción B.

Usar el **último full anterior al desastre** y los logs posteriores. Si el último full o algún log estuviera dañado, el script lo
rechaza (`sha256`/`VERIFYONLY`) y hay que retroceder a un full anterior (el remoto conserva 30 días).

### 10.1 RTO y RPO medidos (ensayo del 2026-10-29, Docker Desktop, base de prueba 13 MB)

Recuperación en una pila **nueva y aislada** (otro proyecto Compose, otros volúmenes/puerto/subred) **solo desde la copia externa**
(`secure:erp` sobre disco externo cifrado; `BACKUP_DIR` vacío): `fetch-offsite.sh` → `restore-files.sh` → `up -d --wait db` → `restore-sql.sh --with-logs`
(full + 2 logs) → `up -d --build --wait`.

| Paso | Tiempo |
|---|---|
| fetch + verificación de integridad (byte a byte y sha256) | 11 s |
| restore de archivos / arranque de `db` / restore SQL (full + 2 logs) | 2 s / 6 s / 8 s |
| db-init + migrate + app + caddy `healthy` | 17 s |
| **Total técnico hasta `/health/ready` = 200** | **44 s** |

Verificado: `/health/live` y `/health/ready` 200; login con el usuario administrador; **conteos y `CHECKSUM_AGG` idénticos** al origen en
`Clientes, Ventas, VentaDetalles, Creditos, Cuotas, MovimientosCaja, AspNetUsers, Productos, __EFMigrationsHistory` (133 migraciones);
una **cookie de sesión emitida en el servidor original sigue válida** en la pila recuperada porque se restauró `bury-keys` (control negativo:
con el volumen de claves vacío la misma cookie es rechazada → 302 al login); roles SQL `app` writer/sin DDL y `migrate` con DDL intactos.
La fila insertada **después del último backup de log** no existe en la pila recuperada (RPO real).

- **RTO**: el tiempo técnico crece con el tamaño de la base y el ancho de banda hacia la copia externa (aprox. descarga + restore); a eso se suma el
  tiempo humano (conseguir el servidor, el `.env`, las passwords de crypt). Con una base del orden de 100 MB-1 GB, esperar minutos, no horas;
  **medirlo con la base real** al activar el destino definitivo.
- **RPO (configuración por defecto)**: datos SQL ≈ **15 min** (backup de log cada 15 min, subido al remoto en la misma corrida; más lo que tarde la subida);
  hasta el último full si el log falla. **Archivos** (uploads, contratos, claves): hasta **24 h** (tar diario). Para un uso local es razonable;
  si se suben documentos/contratos durante el día y 24 h es mucho, ejecutar `backup.sh files` más seguido (detiene `app` ~10-15 s) o agendar un `files` a mediodía.
- Ya queda cubierto el caso «el log remoto quedó con un hueco»: la subida repone los `.trn` pendientes (6.4).

## 11. Verificación de que el restore quedó bien

```bash
curl -fsS https://<dominio>/health/live ; curl -fsS https://<dominio>/health/ready          # 200 / 200
docker compose exec -T db bash -c "SQLCMDPASSWORD=\"\$MSSQL_SA_PASSWORD\" /opt/mssql-tools18/bin/sqlcmd -C -U sa -d TheBuryProjectDb   -Q \"SELECT COUNT(*) AS migraciones FROM __EFMigrationsHistory\""     # = nº de migraciones del commit instalado: ls Migrations/2*.cs | grep -vc Designer
docker compose exec -T db bash -c "SQLCMDPASSWORD=\"\$MSSQL_SA_PASSWORD\" /opt/mssql-tools18/bin/sqlcmd -C -U sa -d TheBuryProjectDb   -Q \"SELECT name, IS_ROLEMEMBER('db_datawriter', name) AS writer, IS_ROLEMEMBER('db_ddladmin', name) AS ddl        FROM sys.database_principals WHERE name IN (N'<ERP_DB_USER>', N'<ERP_MIGRATION_USER>')\""   # app: writer=1 ddl=0 | migraciones: ddl=1
```

Además: iniciar sesión en la UI, abrir Dashboard y un cliente/venta reciente, abrir un documento subido (`/uploads/...`) y un
contrato de `App_Data`; y comprobar que una sesión abierta **antes** del desastre sigue válida (claves DP restauradas).

## 12. Códigos de salida (base para alertas futuras)

| Código | Significado |
|:-:|---|
| 0 | OK |
| 1 | uso/configuración inválida (`BACKUP_DIR` peligroso o no creable, variable mal definida…) |
| 2 | `BACKUP DATABASE`/`BACKUP LOG` falló |
| 3 | verificación falló: archivo ausente/vacío, `VERIFYONLY`, `sha256` (el `.bak` sospechoso se pone en cuarentena como `*.failed-verify`) |
| 4 | otra ejecución en curso (omitido) |
| 5 | backup de archivos falló |
| 6 | copia externa falló, no se pudo verificar, es obligatoria y no está configurada, o la **retención remota** se omitió/interrumpió (el mensaje dice si se borró algo) |
| 7 | retención falló, o la **retención por capacidad** no puede cumplir el límite conservando las cadenas mínimas (disco insuficiente, §8.2) |
| 8 | prerequisito: docker/compose ausente, `db` detenido o SQL sin responder |
| 9 | restore rechazado o fallido (`restore-*.sh`, `restore-test.sh`) |
| 10 | `app` no volvió a `healthy` tras detenerla para el backup, o falló la recuperación de una corrida interrumpida (§7.1) |
| 11 | `check-custody.sh`: la verificación de custodia de claves falló (ver `docs/backup-custodia.md`) |

Nunca se reporta éxito sin haber verificado. Ante cualquier fallo no se ejecuta retención. Logs en `$BACKUP_DIR/logs/backup.log`
(sin passwords ni connection strings: `sa` se lee dentro del contenedor `db`; el proveedor externo solo en `backup-offsite`).

## 13. Seguridad

- Los backups **nunca** se sirven por web: ni `app` ni `caddy` montan `BACKUP_DIR`; verificado que `/backups/...` responde 404.
- Fuera de Git (`/backups/`, `*.bak`, `*.trn`, `backup-offsite.env`) y fuera del build context/imagen (`.dockerignore`): verificado
  con un build de canarios y buscando en la imagen. Los scripts **sí** están versionados.
- `BACKUP_DIR` `700`; los backups contienen datos de clientes **y las claves de Data Protection**: cifrar la copia externa (§6).
- Las herramientas (`backup-files`, `restore-files`, `backup-offsite`) no reciben credenciales de SQL ni del ERP. `sa` solo se usa
  dentro de `db` (`docker compose exec`); no se crearon usuarios ni permisos nuevos.

## 14. Pendientes específicos de backup/restore

- **Proveedor externo real no configurado (decisión del usuario)**: probado el 2026-10-29 y el 2026-11-12 (§6.5, 86 comprobaciones) con (a) disco externo
  simulado (`local` + `crypt`) y (b) servidor SFTP en contenedor (`sftp` + `crypt`), con credenciales sintéticas; recuperación completa desde el SFTP verificada.
  Sigue sin probarse un proveedor real (inmutabilidad, cuotas, cortes largos), ni la custodia real (§6.6: la passphrase y el `.enc` siguen juntos en el
  servidor de preproducción hasta que el propietario arme las dos custodias). Falta elegir destino (6.1), completar `backup-offsite.env`,
  `BACKUP_REQUIRE_OFFSITE=true`, el centinela (disco/NAS) o la host key (SFTP) y repetir el ensayo de 10.1 con la base real.
- Cifrado `crypt`: **probado** (nombres y contenido cifrados; alteración detectada). Falta guardar las dos passwords fuera del servidor.
- Programación cron: `--print` verificado; `--install` **no ejecutado** (no había un Linux con cron en el entorno de prueba). En Windows las tareas
  las crea `install-windows.ps1` (usan `.env`, así que la configuración del overlay de 6.2 también aplica).
- Permisos verificados en Linux (host de pruebas), no en el disco definitivo del servidor.
- **Retención por capacidad y disco extraíble (2026-11-15, §8.2)**: implementadas y ensayadas con cadenas sintéticas y con SQL Server real descartable. Pendiente: confirmar con cuántos discos contará el servidor (§8.2, tabla de escenarios); probarlas en el disco definitivo y con un extraíble físico; fijar `BACKUP_MAX_TOTAL_GB`/`BACKUP_MIN_FREE_GB` según el tamaño real; cifrar el extraíble si sale del servidor.
- El aviso activo ante fallos depende del monitor (`docs/monitoreo-alertas.md`); sin él, un `exit 6` solo queda en `backup.log` y `monitor-status/`.
- Sin retención "mensual/anual": si se necesita histórico largo, definirla (p. ej. conservar el full del día 1 de cada mes).
- El backup no incluye `.env`/`backup-offsite.env`: mantener su copia manual y actualizada.
- **Retención remota, BACKUP_DIR, recuperación de `app` y manifiesto del par (2026-11-07)**: probados con datos sintéticos en un stack aislado con `crypt` sobre un
  remoto `local` y `app` ficticia (incluido SIGKILL real). **No probado con SFTP/proveedor real**: `rclone deletefile` sobre SFTP y `crypt`+SFTP (permiso
  denegado, interrupción entre principal y `.sha256`), ni con Docker Desktop/Task Scheduler tras un reinicio del host.
- Un lock local no coordina otro servidor que escriba el mismo remoto: un solo escritor por destino. La cuenta del servidor puede borrar el remoto
  (ransomware/servidor comprometido): usar retención/inmutabilidad del proveedor además de esta guarda.
