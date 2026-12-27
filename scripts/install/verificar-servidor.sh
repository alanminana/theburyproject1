#!/usr/bin/env bash
# VERIFICADOR DE UNA INSTALACION DEL ERP (provisional o definitiva). SOLO LECTURA: no cambia nada, nunca imprime secretos.
# Agrupa en una sola corrida lo que hoy se comprueba a mano: salud, migraciones, aislamiento de puertos, HTTPS con la CA propia,
# respaldos y su programacion, custodia, verificadores SQL, firewall y arranque automatico. Se repite tal cual en el servidor definitivo.
#
#   scripts/install/verificar-servidor.sh [--project <proyecto>] [--env-file .env] [--ca caddy-root-ca.crt]
#                                         [--lan-cidr <CIDR de la LAN>] [--fw-chain <cadena>] [--cierre] [--sudo-cmd "sudo -n"]
#
#   --project    proyecto Compose de ESTA instalacion (default: COMPOSE_PROJECT_NAME o el de install.sh)
#   --ca         CA publica de Caddy (default: ./caddy-root-ca.crt, la deja install.sh)
#   --lan-cidr   origenes autorizados, separados por coma; admite CIDR@INTERFAZ como en firewall.conf (p. ej. 192.168.1.0/24,100.64.0.0/10@tailscale0): cada uno debe
#                poder entrar por tcp y udp y NINGUN otro origen puede estar permitido. Solo IPv4 (si Caddy publica en IPv6, falla).
#                Sin --lan-cidr se toman los de ALLOW_FROM en /etc/bury/firewall.conf (o firewall-<nombre>.conf de --fw-chain), los que dejo el bootstrap
#   --fw-chain   cadena de DOCKER-USER de esta instalacion (default BURY-ERP; una segunda instalacion usa otra)
#   --cierre     cierre de la instalacion (SOLO produccion): exige el credito cerrado con p07-verificar-credito-cerrado.sql @Cierre=1 (V07; sin --cierre un
#                credito abierto es WARN, lo normal despues de abrirlo por pantalla), p07-verificar-cuentas.sql @Cierre=1 (>= 2 SuperAdmin reales,
#                0 cuentas sinteticas) y que ADMIN_PASSWORD ya no este en el .env (V24)
#   --sudo-cmd   como obtener root para leer ufw/iptables/sshd (default "sudo -n"; si no hay permiso esas comprobaciones se marcan SKIP)
# Tambien: Tailscale (V25, si esta conectado: modo nodivert y, si ERP_DOMAIN es una IP, su ruta /32 anunciada y aprobada) y el equipo
# (V26: SSH sin contrasena, sin suspension, zona horaria local).
#
# Salida: PASS / FAIL / WARN / SKIP / INFO por comprobacion y un resumen. Exit 0 = ningun FAIL; 1 = hay FAIL; 2 = no se pudo empezar.
# WARN = condicion conocida y aceptada o pendiente de la persona responsable (p. ej. sin copia externa); no invalida la instalacion tecnica.
set -uo pipefail
REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
PROJECT="" ENV_FILE="$REPO_DIR/.env" CA="$REPO_DIR/caddy-root-ca.crt" LAN_CIDR="" FW_CHAIN="BURY-ERP" CIERRE=0 SUDO="sudo -n"
need() { [[ $# -ge 2 && -n "${2:-}" ]] || { echo "falta el valor de $1 (ver --help)" >&2; exit 2; }; }
while [[ $# -gt 0 ]]; do
  case "$1" in
    --project) need "$@"; PROJECT="$2"; shift 2 ;; --env-file) need "$@"; ENV_FILE="$2"; shift 2 ;; --ca) need "$@"; CA="$2"; shift 2 ;;
    --lan-cidr) need "$@"; LAN_CIDR="$2"; shift 2 ;; --fw-chain) need "$@"; FW_CHAIN="$2"; shift 2 ;; --cierre) CIERRE=1; shift ;;
    --sudo-cmd) [[ $# -ge 2 ]] || { echo "falta el valor de --sudo-cmd (puede ser vacio: --sudo-cmd \"\")" >&2; exit 2; }; SUDO="$2"; shift 2 ;; -h|--help) sed -n '2,/^set -uo/{/^#/p}' "$0"; exit 0 ;;
    *) echo "argumento desconocido: $1" >&2; exit 2 ;;
  esac
done
[[ -f "$ENV_FILE" ]] || { echo "no existe $ENV_FILE" >&2; exit 2; }
command -v docker >/dev/null 2>&1 || { echo "falta docker" >&2; exit 2; }
envv() { grep -E "^$1=" "$ENV_FILE" | tail -1 | cut -d= -f2-; }          # lee una variable del .env (sin imprimirla salvo que se pida)
PROJECT="${PROJECT:-$(envv COMPOSE_PROJECT_NAME)}"; PROJECT="${PROJECT:-theburyproject}"
DOMAIN="$(envv ERP_DOMAIN)"; PORT="$(envv ERP_HTTPS_PORT)"; PORT="${PORT:-443}"; BDIR="$(envv BACKUP_DIR)"; BDIR="${BDIR:-/srv/bury-backups}"
dc() { docker compose --progress quiet -p "$PROJECT" --env-file "$ENV_FILE" -f "$REPO_DIR/docker-compose.yml" "$@"; }

NP=0 NF=0 NW=0 NS=0
pass() { NP=$((NP+1)); echo "PASS  $1"; }
fail() { NF=$((NF+1)); echo "FAIL  $1"; }
warn() { NW=$((NW+1)); echo "WARN  $1"; }
skip() { NS=$((NS+1)); echo "SKIP  $1"; }
info() { echo "INFO  $1"; }
check() { local n=$1; shift; if "$@" >/dev/null 2>&1; then pass "$n"; else fail "$n"; fi; }

# funciones puras de validacion de puertos publicados y de la cadena de firewall (con su test: test-verificar-servidor.sh)
source "$(dirname "${BASH_SOURCE[0]}")/verificar-servidor-lib.sh"
# shellcheck source=../lib/dotenv.sh
source "$(dirname "${BASH_SOURCE[0]}")/../lib/dotenv.sh"   # dotenv_val: el .env como lo lee Compose
# fw_conf_de_cadena CADENA: el firewall.conf de esa cadena, como lo nombra bury-firewall.sh (BURY-ERP -> firewall.conf; BURY-ERP-<N> ->
#   firewall-<n>.conf). BURY_FW_CONF lo fija (igual que en bury-firewall.sh). Vacio si no existe.
fw_conf_de_cadena() {
  local d="/etc/bury" f n
  if [[ -n "${BURY_FW_CONF:-}" ]]; then printf '%s' "$BURY_FW_CONF"; return 0; fi
  if [[ "$1" == BURY-ERP ]]; then [[ -e "$d/firewall.conf" ]] && printf '%s' "$d/firewall.conf"; return 0; fi
  for f in "$d"/firewall-*.conf; do
    [[ -e "$f" ]] || continue
    n=${f##*/firewall-}; n=${n%.conf}
    [[ "BURY-ERP-${n^^}" == "$1" ]] && { printf '%s' "$f"; return 0; }
  done
  return 0
}

echo "== verificar-servidor: proyecto=$PROJECT dominio=$DOMAIN https=$PORT respaldos=$BDIR =="
# --- 1. contenedores y salud
# Recien instalado, el chequeo de salud de Docker esta en «starting» unos segundos aunque /health/ready ya responda: se espera hasta
# BURY_VERIF_ESPERA_SALUD segundos (120 por defecto, consultando cada 5) a que pase a otro estado antes de juzgarlo.
for s in db app caddy; do
  st="$(docker inspect -f '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{end}}' "${PROJECT}-${s}-1" 2>/dev/null)"
  espera=0
  while [[ "$st" == "running starting" ]] && (( espera < ${BURY_VERIF_ESPERA_SALUD:-120} )); do
    sleep "${BURY_VERIF_PASO_SALUD:-5}"; espera=$((espera + 5))
    st="$(docker inspect -f '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{end}}' "${PROJECT}-${s}-1" 2>/dev/null)"
  done
  (( espera == 0 )) || info "V01 $s arrancando: se espero ${espera} s a su chequeo de salud"
  case "$s:$st" in db:"running healthy"|app:"running healthy") pass "V01 $s en ejecucion y healthy" ;; caddy:running*) pass "V01 caddy en ejecucion" ;; *) fail "V01 $s: estado '${st:-inexistente}'" ;; esac
done
# --- 2. HTTPS con la CA propia (y rechazo sin ella)
if [[ -f "$CA" ]]; then
  code="$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 --cacert "$CA" --resolve "$DOMAIN:$PORT:127.0.0.1" "https://$DOMAIN:$PORT/health/ready" 2>/dev/null)"
  [[ "$code" = 200 ]] && pass "V02 HTTPS /health/ready = 200 validando con la CA propia" || fail "V02 HTTPS /health/ready = ${code:-sin respuesta} con la CA propia"
  # V03: con un almacen de confianza AISLADO (--cacert con una CA descartable ajena y --capath vacio: curl en Debian/Ubuntu consulta ademas /etc/ssl/certs), el certificado de Caddy debe rechazarse (curl exit 60): prueba que no es una CA publica.
  # No depende del almacen del sistema (el servidor puede haber instalado la CA propia a proposito: eso es una configuracion valida).
  if command -v openssl >/dev/null 2>&1; then
    OTRA="$(mktemp -d)"; openssl req -x509 -newkey rsa:2048 -nodes -subj "/CN=ca-ajena-descartable" -days 1 -keyout "$OTRA/k.pem" -out "$OTRA/ca.pem" >/dev/null 2>&1
    mkdir "$OTRA/vacio"; curl -s -o /dev/null --max-time 15 --cacert "$OTRA/ca.pem" --capath "$OTRA/vacio" --resolve "$DOMAIN:$PORT:127.0.0.1" "https://$DOMAIN:$PORT/health/ready" >/dev/null 2>&1; crc=$?; rm -rf "$OTRA"
    [[ $crc -eq 60 ]] && pass "V03 con otra CA el certificado se rechaza (curl exit 60): no es una CA publica ni de confianza general" || fail "V03 el certificado NO fue rechazado por una CA ajena (curl exit $crc; se esperaba 60)"
  else skip "V03 falta openssl para la prueba de rechazo con una CA ajena"; fi
  lg="$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 --cacert "$CA" --resolve "$DOMAIN:$PORT:127.0.0.1" "https://$DOMAIN:$PORT/Identity/Account/Login" 2>/dev/null)"
  [[ "$lg" = 200 ]] && pass "V04 pantalla de login por HTTPS = 200" || fail "V04 login por HTTPS = ${lg:-sin respuesta}"
else skip "V02-V04 no existe la CA ($CA): ejecutar install.sh o pasar --ca"; fi
# --- 3. migraciones y verificadores SQL
DBN="$(envv MSSQL_DATABASE)"; DBN="${DBN:-TheBuryProjectDb}"
# La contrasena de SA NO viaja por argv del host: el shell DENTRO del contenedor la toma de su propio entorno (como scripts/backup/lib.sh).
sqlq() { docker exec "${PROJECT}-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$1" -h -1 -W -Q "SET NOCOUNT ON; $0"' "$1" "$DBN" 2>/dev/null | tr -d '\r' | head -1; }
mig="$(sqlq 'SELECT COUNT(*) FROM __EFMigrationsHistory')"; esperadas="$(ls "$REPO_DIR"/Migrations/20*.cs 2>/dev/null | grep -vc Designer)"
[[ -n "$mig" && "$mig" = "$esperadas" ]] && pass "V05 migraciones aplicadas = $mig (las del repositorio)" || fail "V05 migraciones aplicadas '${mig:-?}' vs repositorio $esperadas"
sqlfile() {  # sqlfile <archivo.sql> [cierre]: con "cierre" fija @Cierre = 1 en una copia temporal (el original no se modifica)
  local src="$REPO_DIR/scripts/sql/$1" tmp; tmp="$(mktemp)"
  if [[ "${2:-}" = cierre ]]; then sed 's/DECLARE @Cierre bit = 0/DECLARE @Cierre bit = 1/' "$src" >"$tmp"; else cp "$src" "$tmp"; fi
  chmod 644 "$tmp"   # mktemp crea 0600: el usuario del contenedor (mssql) debe poder leerlo
  docker cp "$tmp" "${PROJECT}-db-1:/tmp/v-$1" >/dev/null 2>&1; rm -f "$tmp"
  docker exec "${PROJECT}-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$1" -I -b -W -i "$0"' "/tmp/v-$1" "$DBN" >/dev/null 2>&1
}
sqlfile p02-verificar-instalacion.sql && pass "V06 p02-verificar-instalacion.sql (exit 0)" || fail "V06 p02-verificar-instalacion.sql (exit != 0)"
# V07 es obligatorio SOLO con --cierre (cierre de la instalacion): credito cerrado y, ademas, el punitorio 0 %/30/12 y la gracia de mora 12
# (criterio 9) (@Cierre = 1). Sin --cierre es informativo: el propietario abre el credito por pantalla y desde entonces el script ya no da 0.
if [[ $CIERRE = 1 ]]; then
  sqlfile p07-verificar-credito-cerrado.sql cierre && pass "V07 p07-verificar-credito-cerrado.sql @Cierre=1 (credito cerrado; punitorio y gracia de mora del criterio 9)" || fail "V07 p07-verificar-credito-cerrado.sql @Cierre=1 (exit != 0: cupos, punitorio o gracia de mora)"
else
  sqlfile p07-verificar-credito-cerrado.sql && pass "V07 p07-verificar-credito-cerrado.sql (exit 0: credito cerrado)" || warn "V07 credito abierto (p07-verificar-credito-cerrado.sql exit != 0): normal despues de abrirlo por pantalla; solo --cierre lo exige cerrado"
fi
if [[ $CIERRE = 1 ]]; then
  sqlfile p07-verificar-cuentas.sql cierre && pass "V08 p07-verificar-cuentas.sql (>= 2 SuperAdmin reales, sin cuentas sinteticas)" || fail "V08 p07-verificar-cuentas.sql @Cierre=1 (exit != 0)"
else info "V08 p07-verificar-cuentas.sql no se exige (sin --cierre): solo aplica a produccion"; fi
fv="$(envv FISCAL_CRITERIO_V2_DESDE)"; [[ -n "$fv" ]] && info "V09 FISCAL_CRITERIO_V2_DESDE=$fv" || warn "V09 FISCAL_CRITERIO_V2_DESDE sin definir (criterio V1): el instante real lo decide el propietario (B9)"
# --- 4. aislamiento de puertos publicados
PUBF="$(mktemp)"; for sv in db app caddy; do docker port "${PROJECT}-${sv}-1" 2>/dev/null | sed "s/^/$sv /"; done >"$PUBF"
if [[ -n "$(puertos_internos_publicados "$PUBF")" ]]; then fail "V10 un puerto INTERNO esta publicado (aunque el puerto del host sea otro): $(puertos_internos_publicados "$PUBF" | head -2 | tr '\n' ';' | cut -c1-120)"; else pass "V10 db (1433), app (8080) y la API de Caddy (2019) no estan publicados (se mira el puerto del contenedor, no el del host)"; fi
puertos_publicados_ok "$PUBF" "$PORT" && pass "V11 solo se publica el HTTPS de Caddy (443/tcp y 443/udp -> :$PORT)" || fail "V11 los puertos publicados no son solo caddy 443 -> :$PORT ($(tr '\n' ';' <"$PUBF" | cut -c1-140))"
rm -f "$PUBF"
perm="$(stat -c %a "$ENV_FILE" 2>/dev/null)"; [[ "$perm" = 600 ]] && pass "V12 .env con permisos 600" || fail "V12 .env con permisos $perm (debe ser 600)"
# --- 5. firewall / acceso (requiere root)
if $SUDO true >/dev/null 2>&1; then
  FWF="$(mktemp)"; $SUDO iptables -S "$FW_CHAIN" >"$FWF" 2>/dev/null
  [[ -s "$FWF" ]] && pass "V13 existe la cadena $FW_CHAIN" || fail "V13 no existe la cadena $FW_CHAIN en DOCKER-USER"
  fw_dump_chain() { $SUDO iptables -S "$1" 2>/dev/null; }   # la usa cadena_sin_aceptar para inspeccionar las cadenas que preceden a la de esta instalacion
  DUF="$(mktemp)"; $SUDO iptables -S DOCKER-USER >"$DUF" 2>/dev/null
  docker_user_alcanza_cadena "$DUF" "$FW_CHAIN" && pass "V14 $FW_CHAIN esta enganchada en DOCKER-USER y el trafico LLEGA a ella (salto incondicional, sin RETURN/ACCEPT previo)" || fail "V14 $FW_CHAIN no esta enganchada en DOCKER-USER, el salto es condicional o una regla anterior (RETURN/ACCEPT/DROP) evita el filtro"
  rm -f "$DUF"
  # Sin --lan-cidr, los origenes que el bootstrap escribio en firewall.conf (mismo formato que la cadena: 100.64.0.0/10@tailscale0).
  ORIGEN_LAN="--lan-cidr"
  if [[ -z "$LAN_CIDR" ]]; then
    FWCONF="$(fw_conf_de_cadena "$FW_CHAIN")"
    if [[ -n "$FWCONF" ]]; then
      CONFTXT="$(mktemp)"; { cat "$FWCONF" 2>/dev/null || $SUDO cat "$FWCONF" 2>/dev/null; } >"$CONFTXT"
      LAN_CIDR="$(allow_from_de_conf "$CONFTXT")"; rm -f "$CONFTXT"
      [[ -n "$LAN_CIDR" ]] && ORIGEN_LAN="$FWCONF" || info "V15 no se pudo leer ALLOW_FROM de $FWCONF: se toma el origen de la primera regla"
    fi
  fi
  if cadena_firewall_ok "$FWF" "$PORT" "$LAN_CIDR"; then pass "V15 la cadena permite ${LAN_CIDR:-un origen concreto}${LAN_CIDR:+ (de $ORIGEN_LAN)} y DESPUES descarta el resto en :$PORT (tcp y udp, en ese orden)"
  else
    fail "V15 la cadena $FW_CHAIN no restringe :$PORT a ${LAN_CIDR:-un origen concreto}${LAN_CIDR:+ (de $ORIGEN_LAN)} (falta el RETURN permitido, el DROP final o su orden)"
    [[ "$ORIGEN_LAN" == --lan-cidr && ",$LAN_CIDR," =~ ,100\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\.[0-9.]+(/[0-9]+)?, ]] \
      && info "V15 la tailnet en --lan-cidr va con su interfaz, como la deja el bootstrap (p. ej. 100.64.0.0/10@tailscale0); sin --lan-cidr se toma de firewall.conf"
  fi
  rm -f "$FWF"
  $SUDO python3 "$REPO_DIR/scripts/install/access-model-audit.py" >/dev/null 2>&1 && pass "V16 modelo de acceso (ufw activo, SSH solo desde equipos concretos, 1433/8080 no expuestos)" || fail "V16 access-model-audit.py incumple"
  $SUDO systemctl is-enabled docker >/dev/null 2>&1 && pass "V17 Docker arranca con el sistema" || fail "V17 Docker no esta habilitado al arranque"
  DKU="$($SUDO systemctl cat docker.service 2>/dev/null)"
  if grep -qx 'ExecStartPre=/usr/local/sbin/bury-firewall guard' <<<"$DKU" && grep -qx 'ExecStartPost=/usr/local/sbin/bury-firewall verify' <<<"$DKU" \
     && ! grep -q '^ExecStartPost=-.*bury-firewall' <<<"$DKU" && ! $SUDO grep -qs '^ExecStop=.*bury-firewall.* remove' /etc/systemd/system/bury-firewall*.service; then
    pass "V17b el firewall falla cerrado (guard antes de dockerd, verify despues; ninguna unidad lo retira al detenerse)"
  else fail "V17b el firewall NO falla cerrado: repetir scripts/install/server-linux-bootstrap.sh (docs/red-privada-lan-vpn.md 6)"; fi
  FWST="$(cat /var/lib/bury-firewall/estado 2>/dev/null)"; BEAT="$(sed -n 's/^latido=\([0-9]*\) .*/\1/p' <<<"$FWST")"
  if $SUDO systemctl is-active bury-firewall-watch >/dev/null 2>&1 && [[ "$FWST" == *" estado=ok "*"incidente=-"* && -n "$BEAT" ]] && (( $(date +%s) - BEAT <= 60 )); then
    pass "V17d la vigilancia del firewall esta activa, al dia y sin incidentes"
  else fail "V17d vigilancia del firewall ausente, atrasada o con incidente: '${FWST:-sin estado}' (docs/operacion-servidor-ubuntu.md 7)"; fi
  cmp -s "$REPO_DIR/scripts/install/bury-firewall.sh" /usr/local/sbin/bury-firewall && pass "V17c el firewall instalado coincide con el del repositorio" || warn "V17c /usr/local/sbin/bury-firewall difiere del repositorio: repetir el bootstrap (git pull no lo actualiza)"
else skip "V13-V17 sin root ($SUDO): firewall/ufw/arranque no verificados (reintentar con --sudo-cmd 'sudo')"; fi
# --- 6. respaldos, programacion y custodia
suf="${PROJECT#theburyproject}"; suf="${suf#-}"; cron="/etc/cron.d/bury-backup${suf:+-$suf}"
[[ -f "$cron" ]] && grep -q "COMPOSE_PROJECT_NAME=$PROJECT\|backup.sh" "$cron" 2>/dev/null && pass "V18 cron de respaldos de esta instalacion ($cron)" || warn "V18 no se encontro $cron (o no es legible): programar con scripts/backup/install-schedule.sh --project $PROJECT --env-file <ruta absoluta del .env>"
# V18b: CADA tarea del cron lee el .env de ESTA instalacion (su COMPOSE_ENV_FILES o, sin esa variable, el .env del clon donde hace cd)
if [[ -r "$cron" ]]; then
  env_abs="$(cd "$(dirname "$ENV_FILE")" && pwd)/$(basename "$ENV_FILE")"
  if cron_env_ok "$cron" "$env_abs"; then pass "V18b todas las tareas del cron usan el .env de esta instalacion"
  else warn "V18b no todas las tareas del cron usan '$env_abs' (leen: $(cron_env_efectivos "$cron" | sort -u | paste -sd ' ' -)): reprogramar con install-schedule.sh --project $PROJECT --env-file $env_abs"; fi
fi
if [[ -d "$BDIR/sql" ]] || $SUDO test -d "$BDIR/sql" 2>/dev/null; then
  lastfull="$($SUDO ls -1t "$BDIR/sql" 2>/dev/null | grep -E '_full_.*\.bak$' | head -1)"; [[ -z "$lastfull" ]] && lastfull="$(ls -1t "$BDIR/sql" 2>/dev/null | grep -E '_full_.*\.bak$' | head -1)"
  if [[ -n "$lastfull" ]]; then
    ts="$(stat -c %Y "$BDIR/sql/$lastfull" 2>/dev/null || $SUDO stat -c %Y "$BDIR/sql/$lastfull" 2>/dev/null)"; age=$(( ($(date +%s) - ${ts:-0}) / 3600 ))
    [[ $age -le 36 ]] && pass "V19 ultimo respaldo full hace ${age} h (<= 36 h)" || fail "V19 ultimo respaldo full hace ${age} h (> 36 h)"
  elif ! { [[ -r "$BDIR/sql" && -x "$BDIR/sql" ]] || $SUDO test -r "$BDIR/sql" 2>/dev/null; }; then
    skip "V19 sin root no se puede leer $BDIR/sql (la carpeta es de SQL Server): reintentar con --sudo-cmd 'sudo'"
  else warn "V19 todavia no hay un respaldo full en $BDIR/sql (esperable en una instalacion recien hecha; correr backup.sh all)"; fi
else warn "V19 $BDIR/sql no existe o no es legible"; fi
BACKUP_DIR="$BDIR" COMPOSE_PROJECT_NAME="$PROJECT" COMPOSE_ENV_FILES="$ENV_FILE" bash "$REPO_DIR/scripts/backup/check-custody.sh" --no-status --quiet >/dev/null 2>&1 \
  && pass "V20 check-custody.sh sin FAIL (claves fuera de los respaldos, .env 600)" || fail "V20 check-custody.sh reporta FAIL (correr sin --quiet para ver las reglas)"
rem="$(envv BACKUP_REMOVABLE_DIR)"; off="$(envv BACKUP_REMOTE)"
[[ -n "$rem" ]] && info "V21 copia local cifrada en medio extraible: $rem" || warn "V21 sin copia local cifrada (BACKUP_REMOVABLE_DIR vacio)"
[[ -n "$off" ]] && pass "V22 copia externa configurada (BACKUP_REMOTE)" || warn "V22 SIN copia externa independiente del equipo (B4: aceptarlo por escrito o mitigarlo)"
[[ -f /etc/systemd/system/bury-monitor.service || -d /etc/bury-monitor${suf:+-$suf} ]] && pass "V23 monitor de alertas instalado" || warn "V23 monitor de alertas no instalado (B6)"
# --- 7. cierre de la instalacion: la contrasena inicial no queda en el .env (install.sh la deja para el primer ingreso y cerrar-credito-inicial.py)
if [[ ! -r "$ENV_FILE" ]]; then
  if [[ $CIERRE = 1 ]]; then fail "V24 no se puede leer $ENV_FILE para comprobar ADMIN_PASSWORD"; else warn "V24 no se puede leer $ENV_FILE para comprobar ADMIN_PASSWORD"; fi
elif [[ -n "$(dotenv_val "$ENV_FILE" ADMIN_PASSWORD)" ]]; then   # con export, espacios o comillas tambien cuenta: Compose la lee igual
  if [[ $CIERRE = 1 ]]; then fail "V24 ADMIN_PASSWORD sigue en el .env: cambiar la contrasena inicial, quitarla y ejecutar docker compose -p $PROJECT rm -f migrate"
  else warn "V24 ADMIN_PASSWORD sigue en el .env (normal hasta el primer ingreso; --cierre lo exige quitado)"; fi
else pass "V24 ADMIN_PASSWORD ya no esta en el .env"; fi
# --- 8. Tailscale (solo si esta instalado y conectado). Sin nodivert ufw y DOCKER-USER no ven la tailnet (docs/p05-tailscale-acceso-remoto.md 9b).
if command -v tailscale >/dev/null 2>&1; then
  TSD="$(mktemp -d)"
  tailscale status --json >"$TSD/s.json" 2>/dev/null || $SUDO tailscale status --json >"$TSD/s.json" 2>/dev/null || : >"$TSD/s.json"
  tsst="$(json_lista "$TSD/s.json" BackendState)"
  if [[ "$tsst" != Running ]]; then info "V25 Tailscale instalado pero no conectado (estado: ${tsst:-?}): no se comprueba"
  elif tailscale debug prefs >"$TSD/p.json" 2>/dev/null || $SUDO tailscale debug prefs >"$TSD/p.json" 2>/dev/null; then
    nf="$(ts_netfilter "$TSD/p.json")"
    [[ "$nf" == nodivert ]] && pass "V25 Tailscale en modo netfilter nodivert (ufw y DOCKER-USER filtran tambien la tailnet)" \
      || fail "V25 Tailscale en modo netfilter '$nf': debe ser nodivert (sudo tailscale set --netfilter-mode=nodivert)"
    if es_ipv4 "$DOMAIN"; then
      if ! json_lista_tiene "$TSD/p.json" AdvertiseRoutes "$DOMAIN/32"; then
        warn "V25b ERP_DOMAIN=$DOMAIN es una IP y el servidor no anuncia la ruta $DOMAIN/32: desde afuera no se llega a https://$DOMAIN (sudo scripts/install/tailscale-conectar.sh --lan-ip $DOMAIN)"
      elif json_lista_tiene "$TSD/s.json" Self.PrimaryRoutes "$DOMAIN/32" || json_lista_tiene "$TSD/s.json" Self.AllowedIPs "$DOMAIN/32"; then
        pass "V25b la ruta $DOMAIN/32 (la direccion del ERP) esta anunciada y aprobada"
      else warn "V25b la ruta $DOMAIN/32 esta anunciada pero falta aprobarla en la consola (Machines -> el servidor -> Edit route settings)"; fi
    fi
  else skip "V25 no se pudo leer la configuracion de Tailscale (tailscale debug prefs; reintentar con --sudo-cmd 'sudo')"; fi
  rm -rf "$TSD"
fi
# --- 9. el equipo (server-linux-bootstrap.sh --harden-ssh --no-sleep --timezone): solo avisos
if $SUDO true >/dev/null 2>&1; then
  SSHD_BIN="$(command -v sshd 2>/dev/null || echo /usr/sbin/sshd)"
  pa="$($SUDO "$SSHD_BIN" -T 2>/dev/null | sed -n 's/^passwordauthentication //p')"
  case "$pa" in
    no) pass "V26 SSH solo con clave (sshd -T: passwordauthentication no)" ;;
    yes) warn "V26 SSH acepta contrasena (sshd -T: passwordauthentication yes): server-linux-bootstrap.sh --harden-ssh" ;;
    *) skip "V26 no se pudo leer la configuracion efectiva de SSH (sshd -T)" ;;
  esac
else skip "V26 sin root ($SUDO): configuracion de SSH no verificada"; fi
if command -v systemctl >/dev/null 2>&1; then
  sl="$(systemctl is-enabled sleep.target suspend.target hibernate.target hybrid-sleep.target 2>/dev/null | sort -u | paste -sd ' ' -)"
  [[ "$sl" == masked ]] && pass "V26b suspension enmascarada (sleep, suspend, hibernate, hybrid-sleep)" \
    || warn "V26b la suspension no esta enmascarada (${sl:-?}): el servidor podria suspenderse (server-linux-bootstrap.sh --no-sleep)"
else skip "V26b sin systemctl: suspension no verificada"; fi
tz="$(timedatectl show -p Timezone --value 2>/dev/null)"; [[ -n "$tz" ]] || tz="$(cat /etc/timezone 2>/dev/null)"
if [[ -z "$tz" || "$tz" == UTC || "$tz" == Etc/* ]]; then
  warn "V26c zona horaria ${tz:-desconocida}: el cron de respaldos usa la hora local (server-linux-bootstrap.sh --timezone America/Argentina/Buenos_Aires)"
else pass "V26c zona horaria $tz"; fi
echo "== resumen: $NP PASS, $NF FAIL, $NW WARN, $NS SKIP =="
[[ $NF -eq 0 ]]
