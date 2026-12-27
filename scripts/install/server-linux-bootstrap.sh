#!/usr/bin/env bash
# Prepara un Ubuntu Server LTS (24.04 o 26.04; Docker Engine tambien admite 22.04) como anfitrion de TheBuryProject:
# Docker Engine + Compose v2, firewall de los puertos publicados, cierre ordenado de SQL Server y, opcionalmente, Tailscale.
# NO instala el ERP (eso es scripts/install/install.sh) ni toca datos. Es idempotente.
#
#   sudo scripts/install/server-linux-bootstrap.sh --user bury --allow-from 192.168.1.0/24[,100.64.0.0/10]
#        [--admin-from 192.168.1.20,100.101.2.3] [--https-port 443] [--backup-dir /srv/bury-backups] [--tailscale]
#        [--harden-ssh] [--no-sleep] [--timezone America/Argentina/Buenos_Aires] [--console]
#        [--allow-lan-admin] [--skip-docker] [--no-ufw] [--dry-run]
#
# Servidor nuevo (equipo fisico): sudo scripts/install/server-linux-bootstrap.sh --user bury --allow-from <red LAN> --admin-from <IP LAN de la PC
#   del administrador> --backup-dir /srv/bury-backups --tailscale --harden-ssh --no-sleep --timezone America/Argentina/Buenos_Aires
# Con Tailscale ya conectado (scripts/install/tailscale-conectar.sh) se repite agregando la tailnet:
#   --allow-from <red LAN>,100.64.0.0/10 --admin-from <IP LAN de la PC>,<IP 100.x del equipo del administrador>
#
#   --user USER        usuario que administra el ERP; es el dueño de --backup-dir y queda en el grupo docker, que EQUIVALE A ROOT
#                      en el servidor (un miembro puede montar el disco o vaciar las reglas del firewall): usar solo la cuenta de administracion [obligatorio]
#   --allow-from LIST  redes con acceso HTTPS al ERP (CSV de IPv4/CIDR[@interfaz]; 100.64.0.0/10 se ata a tailscale0). Se aplica en DOCKER-USER (ver bury-firewall.sh)  [obligatorio]
#   --admin-from LIST  quien puede administrar por SSH (22). Si se omite NO se activa ufw (evita dejar la VM sin acceso por error).
#                      Preferir la IP /32 de Tailscale del administrador (p. ej. 100.101.2.3): con el rango 100.64.0.0/10 la capa del host NO distingue entre el
#                      administrador y el usuario remoto (solo la politica de Tailscale los separa).
#                      MINIMO PRIVILEGIO: solo (a) la red de Tailscale (100.64.0.0/10 o una IP/subred dentro de ella; se ata a tailscale0, igual que
#                      --allow-from) o (b) EQUIPOS concretos privados (IPv4 /32 en 10/8, 172.16/12, 192.168/16; p. ej. el host Hyper-V que instala la VM). Una red LAN completa se RECHAZA: los
#                      usuarios de la LAN solo tienen acceso a la web HTTPS, nunca a la administracion (ver docs/p05-permisos-acceso-remoto.md).
#   --allow-lan-admin  excepcion consciente: permite una red completa (no Tailscale, no /32) en --admin-from. No recomendado.
#   --backup-dir DIR   crea el directorio de backups (700, dueño --user) si no existe; nunca cambia uno existente
#                      Las reglas de SSH llevan el comentario de ufw 'bury-ssh': al repetir el bootstrap, DESPUES de agregar las nuevas, se quitan las
#                      marcadas que ya no estan en --admin-from (nunca se queda sin ninguna; las reglas sin la marca no se tocan, solo se avisan).
#                      Antes de activar ufw se comprueba que la sesion SSH actual este dentro de --admin-from; si no se puede detectar su origen,
#                      el bootstrap se DETIENE salvo --console.
#   --console          estoy en la consola fisica del servidor (no por SSH): permite activar ufw aunque no se detecte ninguna sesion SSH
#   --tailscale        instala el paquete y habilita tailscaled (NO lo conecta: eso lo hace scripts/install/tailscale-conectar.sh --lan-ip <IP del servidor>)
#   --harden-ssh       SSH solo con clave: escribe /etc/ssh/sshd_config.d/10-bury-solo-clave.conf (sin contrasena, sin root, sin X11), lo valida con
#                      'sshd -t' y recarga ssh. Se NIEGA si --user no tiene un ~/.ssh/authorized_keys con alguna clave. Probar en OTRA terminal antes de salir.
#   --no-sleep         el servidor no se suspende: enmascara sleep/suspend/hibernate/hybrid-sleep.target y escribe
#                      /etc/systemd/logind.conf.d/50-bury-servidor.conf (tapa, tecla de suspension e inactividad en ignore)
#   --timezone TZ      zona horaria (timedatectl set-timezone; el cron de respaldos usa la hora local). Sin la opcion, UTC o Etc/* se avisa.
#   --skip-docker      no instala Docker (ya esta instalado)       --no-ufw   no configura ufw       --dry-run   solo informa
#
# Controles del equipo: arquitectura distinta de x86_64 = error (la imagen de SQL Server es amd64). Solo aviso: menos de 8 GB de RAM, menos de
# 20 GB libres en /, arranque grafico (Ubuntu Desktop: graphical.target).
# Docker queda FIJADO (apt-mark hold docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin): un 'apt upgrade' no lo
# cambia, porque un dockerd nuevo puede reordenar sus reglas de iptables y disparar el «falla cerrado» del firewall (el ERP queda detenido).
# Actualizarlo a proposito, con respaldo y en un horario sin uso:
#   sudo apt-mark unhold docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
#   sudo apt-get update && sudo apt-get install --only-upgrade docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
#   repetir este bootstrap (vuelve a fijarlas) y correr scripts/install/verificar-servidor.sh
set -Eeuo pipefail

RUN_USER="" ALLOW_FROM="" ADMIN_FROM="" HTTPS_PORT=443 BACKUP_DIR="" WANT_TS=0 SKIP_DOCKER=0 NO_UFW=0 DRY=0 LAN_ADMIN=0
HARDEN_SSH=0 NO_SLEEP=0 TIMEZONE="" CONSOLE=0
DOCKER_PKGS=(docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin)
SSH_DROPIN=/etc/ssh/sshd_config.d/10-bury-solo-clave.conf LOGIND_DROPIN=/etc/systemd/logind.conf.d/50-bury-servidor.conf
SLEEP_TARGETS=(sleep.target suspend.target hibernate.target hybrid-sleep.target)
UFW_MARCA=bury-ssh
REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

aptq() { run apt-get -o DPkg::Lock::Timeout=300 "$@"; }
log() { printf '%s %s\n' "[$(date -u +%H:%M:%S)]" "$*"; }
die() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }
run() { if (( DRY )); then log "[dry-run] $*"; else "$@"; fi; }

while (( $# )); do
  case "$1" in
    --user|--allow-from|--admin-from|--https-port|--backup-dir|--timezone) [[ $# -ge 2 ]] || die "falta el valor de $1" ;;&
    --user) RUN_USER="${2:-}"; shift 2 ;;
    --allow-from) ALLOW_FROM="${2:-}"; shift 2 ;;
    --admin-from) ADMIN_FROM="${2:-}"; shift 2 ;;
    --https-port) HTTPS_PORT="${2:-}"; shift 2 ;;
    --backup-dir) BACKUP_DIR="${2:-}"; shift 2 ;;
    --timezone) TIMEZONE="${2:-}"; [[ -n "$TIMEZONE" ]] || die "--timezone vacio (p. ej. America/Argentina/Buenos_Aires)"; shift 2 ;;
    --tailscale) WANT_TS=1; shift ;;
    --harden-ssh) HARDEN_SSH=1; shift ;;
    --no-sleep) NO_SLEEP=1; shift ;;
    --console) CONSOLE=1; shift ;;
    --skip-docker) SKIP_DOCKER=1; shift ;;
    --no-ufw) NO_UFW=1; shift ;;
    --allow-lan-admin) LAN_ADMIN=1; shift ;;
    --dry-run) DRY=1; shift ;;
    -h|--help) sed -n '2,/^set -Eeuo/{/^#/p}' "$0"; exit 0 ;;
    *) die "argumento desconocido: $1" ;;
  esac
done

# CSV de IPv4/CIDR: al menos UN elemento; octetos 0-255 sin ceros a la izquierda; prefijo 1-32 (/0 anularia el filtro). Igual que bury-firewall.sh.
valid_one() {
  [[ "$1" =~ ^([0-9]{1,3})\.([0-9]{1,3})\.([0-9]{1,3})\.([0-9]{1,3})(/([1-9]|[12][0-9]|3[0-2]))?$ ]] || return 1
  local o; for o in "${BASH_REMATCH[1]}" "${BASH_REMATCH[2]}" "${BASH_REMATCH[3]}" "${BASH_REMATCH[4]}"; do
    (( 10#$o <= 255 )) && [[ "$o" == 0 || "$o" != 0* ]] || return 1
  done
}
# --allow-from admite CIDR@interfaz (el origen solo se acepta si entra por esa interfaz; ver bury-firewall.sh).
valid_one_if() { [[ "$1" != *@* || "${1#*@}" =~ ^[A-Za-z0-9_.-]{1,15}$ ]] && valid_one "${1%%@*}"; }
valid_allow() { local s n=0; for s in ${1//,/ }; do valid_one_if "$s" || return 1; n=$((n+1)); done; (( n > 0 )); }
valid_list() { local s n=0; for s in ${1//,/ }; do valid_one "$s" || return 1; n=$((n+1)); done; (( n > 0 )); }
[[ "$RUN_USER" =~ ^[a-z_][a-z0-9_-]*$ ]] || die "--user es obligatorio (usuario Linux valido)"
id "$RUN_USER" >/dev/null 2>&1 || die "el usuario '$RUN_USER' no existe"
[[ -n "$ALLOW_FROM" ]] && valid_allow "$ALLOW_FROM" || die "--allow-from es obligatorio (CSV de IPv4/CIDR[@interfaz])"
# La red de Tailscale (100.64.0.0/10) solo se acepta si el paquete ENTRA por tailscale0 (evita suplantar un origen 100.x desde la LAN).
# Cualquier origen dentro de 100.64.0.0/10 (red, subred o IP suelta) se ata a tailscale0 si no trae interfaz propia.
FW_ALLOW=""; for s in ${ALLOW_FROM//,/ }; do
  if [[ "$s" != *@* && "$s" =~ ^100\.([0-9]{1,3})\. ]] && (( 10#${BASH_REMATCH[1]} >= 64 && 10#${BASH_REMATCH[1]} <= 127 )); then s="$s@tailscale0"; fi
  FW_ALLOW+="$s "
done; FW_ALLOW=${FW_ALLOW% }
[[ -z "$ADMIN_FROM" ]] || valid_list "$ADMIN_FROM" || die "--admin-from invalido (CSV de IPv4/CIDR)"
# Administracion (SSH 22) con minimo privilegio: la red de Tailscale (atada a tailscale0) o equipos concretos (/32). Una red LAN completa abriria
# la administracion a todos los usuarios de la LAN (que solo deben tener HTTPS): se rechaza salvo --allow-lan-admin.
in_tailnet() { # in_tailnet IP[/N]: dentro de 100.64.0.0/10 (segundo octeto 64-127 y prefijo >= 10 si lo trae)
  [[ "$1" =~ ^100\.([0-9]{1,3})\.[0-9]{1,3}\.[0-9]{1,3}(/([0-9]{1,2}))?$ ]] || return 1
  (( 10#${BASH_REMATCH[1]} >= 64 && 10#${BASH_REMATCH[1]} <= 127 )) && { [[ -z "${BASH_REMATCH[3]}" ]] || (( 10#${BASH_REMATCH[3]} >= 10 )); }
}
is_private_host() { # RFC 1918
  [[ "$1" =~ ^([0-9]{1,3})\.([0-9]{1,3})\.[0-9]{1,3}\.[0-9]{1,3}$ ]] || return 1
  local a=$((10#${BASH_REMATCH[1]})) b=$((10#${BASH_REMATCH[2]}))
  (( a == 10 )) || (( a == 172 && b >= 16 && b <= 31 )) || (( a == 192 && b == 168 ))
}
UFW_ADMIN=""; for s in ${ADMIN_FROM//,/ }; do
  if in_tailnet "$s"; then UFW_ADMIN+="$s@tailscale0 "
  elif [[ "$s" != */* || "$s" == */32 ]]; then
    # Equipo concreto: debe ser privado (RFC 1918). Un equipo publico abriria la administracion a Internet (o 0.0.0.0 a todos): se rechaza salvo --allow-lan-admin.
    if ! is_private_host "${s%/32}" && (( ! LAN_ADMIN )); then die "--admin-from: '$s' no es un equipo privado (10/8, 172.16/12, 192.168/16) ni de la tailnet: la administracion no se abre a Internet"; fi
    UFW_ADMIN+="${s%/32} "
  elif (( LAN_ADMIN )); then UFW_ADMIN+="$s "
  else die "--admin-from: '$s' es una red completa. La administracion (SSH) solo se permite desde la red de Tailscale (100.64.0.0/10) o desde equipos concretos (/32); los usuarios de la LAN solo deben tener HTTPS. Use una IP /32 o --allow-lan-admin (no recomendado)"
  fi
done; UFW_ADMIN=${UFW_ADMIN% }
[[ "$HTTPS_PORT" =~ ^[0-9]+$ ]] && (( HTTPS_PORT >= 1 && HTTPS_PORT <= 65535 )) || die "--https-port invalido"
[[ -z "$BACKUP_DIR" || "$BACKUP_DIR" =~ ^/[A-Za-z0-9_./-]+$ ]] || die "--backup-dir debe ser una ruta absoluta sin caracteres especiales"
(( DRY )) || [[ $EUID -eq 0 ]] || die "ejecutar con sudo/root (o --dry-run)"
if [[ -n "$TIMEZONE" ]]; then
  [[ "$TIMEZONE" =~ ^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$ && -f "/usr/share/zoneinfo/$TIMEZONE" ]] || die "--timezone '$TIMEZONE' no es una zona valida (ver: timedatectl list-timezones)"
fi
# La imagen de SQL Server (mcr.microsoft.com/mssql/server) solo existe para amd64.
ARCH=$(uname -m)
[[ "$ARCH" == x86_64 ]] || die "arquitectura $ARCH: el ERP necesita x86_64 (la imagen de SQL Server es solo amd64)"
if (( HARDEN_SSH )); then
  # Sin una clave autorizada, «solo clave» dejaria al administrador sin poder entrar por SSH.
  RUN_HOME=$(getent passwd "$RUN_USER" | cut -d: -f6)
  AUTH_KEYS="${BURY_AUTHORIZED_KEYS:-$RUN_HOME/.ssh/authorized_keys}"   # BURY_AUTHORIZED_KEYS: solo para las pruebas
  [[ -s "$AUTH_KEYS" ]] && grep -Eq '^[[:space:]]*[^#[:space:]]' "$AUTH_KEYS" 2>/dev/null \
    || die "--harden-ssh: $RUN_USER no tiene ninguna clave en $AUTH_KEYS. Desde la PC: ssh-copy-id $RUN_USER@<IP del servidor>, probar que entra sin contrasena y repetir"
fi

# Antes de activar ufw: la sesion SSH actual debe estar dentro de --admin-from (si no, el servidor queda sin acceso remoto: solo la consola fisica).
ip_in_list() { # ip_in_list IP CSV
  command -v python3 >/dev/null 2>&1 || die "falta python3 para comprobar que tu sesion SSH quede dentro de --admin-from"
  python3 - "$1" "${2//,/ }" <<'PY'
import ipaddress, sys
ip = ipaddress.ip_address(sys.argv[1])
sys.exit(0 if any(ip in ipaddress.ip_network(n, strict=False) for n in sys.argv[2].split()) else 1)
PY
}
# Origen de la sesion SSH que lanzo el bootstrap. `sudo` suele descartar SSH_CLIENT (env_reset) y sin tty (ssh servidor 'sudo ...') `who -m` no
# informa: se busca SSH_CONNECTION/SSH_CLIENT en el entorno de los procesos antecesores (/proc/<pid>/environ; root los puede leer).
origen_ssh() {
  local v="${SSH_CONNECTION:-${SSH_CLIENT:-}}" pid=$$ i=0
  while [[ -z "$v" ]] && (( pid > 1 && i < 40 )); do
    pid=$(sed -n 's/^PPid:[[:space:]]*//p' "/proc/$pid/status" 2>/dev/null) || break
    [[ "$pid" =~ ^[0-9]+$ ]] || break
    v=$({ tr '\0' '\n' <"/proc/$pid/environ"; } 2>/dev/null | sed -n 's/^SSH_CONNECTION=//p; s/^SSH_CLIENT=//p' | head -1) || v=""
    i=$((i+1))
  done
  v=${v%% *}; v=${v#::ffff:}
  if [[ -z "$v" ]] && command -v who >/dev/null 2>&1; then v=$(who -m 2>/dev/null | sed -n 's/.*(\([0-9][0-9.]*\)).*/\1/p' | head -1); fi
  printf '%s' "$v"
}
ssh_ip=$(origen_ssh)
if [[ -n "$ADMIN_FROM" ]] && (( ! NO_UFW )); then
  if [[ -n "$ssh_ip" ]]; then
    ip_in_list "$ssh_ip" "$ADMIN_FROM" || die "tu sesion SSH actual ($ssh_ip) no esta dentro de --admin-from ($ADMIN_FROM): ufw te dejaria sin acceso. Agregala o usa --no-ufw"
    log "sesion SSH desde $ssh_ip: dentro de --admin-from"
  elif (( CONSOLE )); then
    log "AVISO: no se detecto ninguna sesion SSH; --console: se asume la consola fisica del servidor"
  elif (( DRY )); then
    log "AVISO: [dry-run] no se detecto el origen de la sesion SSH: la corrida real se detendra aqui salvo --console (consola fisica)"
  else
    die "no se pudo detectar el origen de tu sesion SSH: activar ufw con --admin-from podria dejarte sin acceso. Si estas en la consola fisica del servidor, repetir con --console; si entraste por SSH, revisar la sesion o usar --no-ufw"
  fi
fi
[[ -f /etc/os-release ]] && . /etc/os-release
[[ "${ID:-}" == ubuntu ]] || log "AVISO: sistema no Ubuntu (${ID:-?}); el script esta pensado para Ubuntu Server LTS (24.04 o 26.04)"
export DEBIAN_FRONTEND=noninteractive

# escribir_si_cambia ARCHIVO CONTENIDO: 0 = lo escribio (o lo escribiria, en --dry-run); 1 = ya tenia ese contenido (idempotente)
escribir_si_cambia() {
  if [[ -f "$1" ]] && printf '%s' "$2" | cmp -s - "$1"; then return 1; fi
  if (( DRY )); then log "[dry-run] escribir $1"; return 0; fi
  # Se llama dentro de un 'if' (ahi set -e no actua): cada paso se comprueba a mano.
  { install -d -m 0755 "$(dirname "$1")" && printf '%s' "$2" >"$1.bury-nuevo" && chmod 0644 "$1.bury-nuevo" && mv -f "$1.bury-nuevo" "$1"; } \
    || die "no se pudo escribir $1"
}
tz_actual() {
  local z=""
  z=$(timedatectl show -p Timezone --value 2>/dev/null) || z=""
  [[ -n "$z" ]] || z=$(cat /etc/timezone 2>/dev/null) || z=""
  [[ -n "$z" ]] || z=$(readlink /etc/localtime 2>/dev/null | sed 's#.*/zoneinfo/##') || z=""
  printf '%s' "$z"
}

# ---------------------------------------------------------------- 1. equipo (controles y configuracion del host)
log "1/7 equipo: arquitectura $ARCH"
# Solo avisos: no impiden instalar, pero conviene resolverlos antes de poner el ERP en produccion.
mem_kb=$(sed -n 's/^MemTotal:[[:space:]]*\([0-9][0-9]*\) kB$/\1/p' "${BURY_MEMINFO:-/proc/meminfo}" 2>/dev/null | head -1) || mem_kb=""
if [[ -n "$mem_kb" ]] && (( mem_kb < 7812500 )); then   # 8 GB = 8e9 bytes
  log "AVISO: RAM de $(awk -v k="$mem_kb" 'BEGIN{printf "%.1f", k*1024/1e9}') GB (menos de 8 GB): SQL Server y el ERP quedan justos"
fi
disk_kb=$(df -Pk / 2>/dev/null | awk 'NR==2{print $4}') || disk_kb=""
if [[ "$disk_kb" =~ ^[0-9]+$ ]] && (( disk_kb < 19531250 )); then   # 20 GB
  log "AVISO: quedan $(awk -v k="$disk_kb" 'BEGIN{printf "%.1f", k*1024/1e9}') GB libres en / (menos de 20 GB): no alcanza para imagenes, base y respaldos"
fi
if [[ "$(systemctl get-default 2>/dev/null || true)" == graphical.target ]]; then
  log "AVISO: arranca en modo grafico (graphical.target, Ubuntu Desktop): consume memoria y suspende por su cuenta. Para un servidor: sudo systemctl set-default multi-user.target"
fi
TZ_ACTUAL=$(tz_actual)
if [[ -n "$TIMEZONE" ]]; then
  if [[ "$TZ_ACTUAL" == "$TIMEZONE" ]]; then log "zona horaria $TIMEZONE (ya configurada)"
  else
    log "zona horaria: ${TZ_ACTUAL:-?} -> $TIMEZONE"
    run timedatectl set-timezone "$TIMEZONE"
    run systemctl try-restart cron 2>/dev/null || true   # cron toma la zona al arrancar
  fi
elif [[ -z "$TZ_ACTUAL" || "$TZ_ACTUAL" == UTC || "$TZ_ACTUAL" == Etc/* ]]; then
  log "AVISO: zona horaria ${TZ_ACTUAL:-desconocida}: el cron de respaldos usa la hora LOCAL (las 02:30 serian las 02:30 UTC). Usar --timezone America/Argentina/Buenos_Aires"
fi
if (( NO_SLEEP )); then
  log "sin suspension: ${SLEEP_TARGETS[*]} enmascarados; tapa, tecla de suspension e inactividad en ignore ($LOGIND_DROPIN)"
  run systemctl mask "${SLEEP_TARGETS[@]}"
  LOGIND_CONF=$'# Generado por server-linux-bootstrap.sh --no-sleep: el servidor del ERP no se suspende.\n[Login]\nHandleLidSwitch=ignore\nHandleLidSwitchExternalPower=ignore\nHandleLidSwitchDocked=ignore\nHandleSuspendKey=ignore\nHandleHibernateKey=ignore\nIdleAction=ignore\n'
  if escribir_si_cambia "$LOGIND_DROPIN" "$LOGIND_CONF"; then
    log "logind: rige desde el proximo reinicio (la suspension ya queda bloqueada por las unidades enmascaradas)"
  else log "logind: $LOGIND_DROPIN ya aplicado"; fi
fi
if (( HARDEN_SSH )); then
  SSHD=$(command -v sshd 2>/dev/null || echo /usr/sbin/sshd)
  (( DRY )) || [[ -x "$SSHD" ]] || die "--harden-ssh: no esta instalado openssh-server (sshd)"
  SSH_CONF=$'# Generado por server-linux-bootstrap.sh --harden-ssh: SSH solo con clave. El prefijo 10- gana sobre 50-cloud-init.conf\n# (sshd usa el PRIMER valor que encuentra). Para volver atras: borrar este archivo y sudo systemctl reload ssh.\nPasswordAuthentication no\nKbdInteractiveAuthentication no\nPermitRootLogin no\nX11Forwarding no\n'
  if [[ -f "$SSH_DROPIN" ]] && printf '%s' "$SSH_CONF" | cmp -s - "$SSH_DROPIN"; then
    log "SSH solo con clave: $SSH_DROPIN ya aplicado"
  elif (( DRY )); then
    log "[dry-run] escribir $SSH_DROPIN (PasswordAuthentication no, KbdInteractiveAuthentication no, PermitRootLogin no, X11Forwarding no), validar con sshd -t y recargar ssh"
  else
    grep -Eqi '^[[:space:]]*Include[[:space:]]+/etc/ssh/sshd_config\.d/' /etc/ssh/sshd_config \
      || log "AVISO: /etc/ssh/sshd_config no incluye sshd_config.d/*.conf: $SSH_DROPIN no tendria efecto"
    SSH_PREVIO=""
    if [[ -f "$SSH_DROPIN" ]]; then SSH_PREVIO=$(mktemp); cp -a "$SSH_DROPIN" "$SSH_PREVIO"; fi
    install -d -m 0755 /etc/ssh/sshd_config.d /run/sshd   # sshd -t exige /run/sshd (con la activacion por socket puede no existir todavia)
    printf '%s' "$SSH_CONF" >"$SSH_DROPIN.bury-nuevo"; chmod 0644 "$SSH_DROPIN.bury-nuevo"; mv -f "$SSH_DROPIN.bury-nuevo" "$SSH_DROPIN"
    if ! SSH_ERR=$("$SSHD" -t 2>&1); then
      if [[ -n "$SSH_PREVIO" ]]; then mv -f "$SSH_PREVIO" "$SSH_DROPIN"; else rm -f "$SSH_DROPIN"; fi
      die "--harden-ssh: 'sshd -t' rechazo la configuracion (se dejo como estaba): $SSH_ERR"
    fi
    if [[ -n "$SSH_PREVIO" ]]; then rm -f "$SSH_PREVIO"; fi
    if systemctl is-active -q ssh; then
      systemctl reload ssh
      log "SSH solo con clave: aplicado y ssh recargado. PROBAR en OTRA terminal (ssh $RUN_USER@<IP del servidor>) antes de cerrar esta"
    else log "SSH solo con clave: aplicado (ssh.service inactivo por la activacion por socket: rige desde la proxima conexion)"; fi
  fi
  if (( ! DRY )); then
    SSH_EF=$("$SSHD" -T 2>/dev/null | sed -n 's/^passwordauthentication //p') || SSH_EF=""
    [[ "$SSH_EF" == no ]] || log "AVISO: 'sshd -T' informa passwordauthentication ${SSH_EF:-?}: otra configuracion (un bloque Match o un archivo anterior a 10-) la habilita"
  fi
fi

# ---------------------------------------------------------------- 2. paquetes base
log "2/7 paquetes base"
aptq update -qq
aptq install -y -qq ca-certificates curl git openssl gnupg iptables cron
if [[ "$(systemd-detect-virt 2>/dev/null || true)" == microsoft ]]; then
  # Integration services de Hyper-V (apagado ordenado desde el host, latido, kvp). Mejor esfuerzo: depende del kernel instalado.
  aptq install -y -qq linux-cloud-tools-virtual linux-tools-virtual || log "AVISO: no se pudieron instalar las herramientas de Hyper-V (el apagado ordenado desde el host puede no funcionar)"
fi

# ---------------------------------------------------------------- 3. Docker Engine
if (( ! SKIP_DOCKER )) && { dpkg -s docker.io >/dev/null 2>&1 || { command -v snap >/dev/null 2>&1 && snap list docker >/dev/null 2>&1; }; }; then
  die "hay un Docker que no es docker-ce (docker.io o snap): instalar docker-ce lo reemplazaria y podria cortar contenedores en marcha. Retirarlo a mano o usar --skip-docker"
fi
if (( SKIP_DOCKER )) || { [[ -z "${BURY_FORCE_DOCKER_INSTALL:-}" ]] && command -v docker >/dev/null 2>&1 && docker compose version >/dev/null 2>&1 && dpkg -s docker-ce >/dev/null 2>&1; }; then
  log "3/7 Docker ya presente o --skip-docker: no se instala"
else
  log "3/7 Docker Engine + Compose v2 (repositorio oficial de Docker)"
  run install -m 0755 -d /etc/apt/keyrings
  run curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
  run chmod a+r /etc/apt/keyrings/docker.asc
  if (( ! DRY )); then
    echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu ${VERSION_CODENAME:?sin VERSION_CODENAME} stable" >/etc/apt/sources.list.d/docker.list
  fi
  aptq update -qq
  aptq install -y -qq "${DOCKER_PKGS[@]}"
fi
# Versiones FIJADAS (apt-mark hold): 'apt upgrade' no cambia Docker por su cuenta; actualizarlo a proposito como indica la cabecera.
fijar_docker() {
  local p inst=()
  for p in "${DOCKER_PKGS[@]}"; do
    if [[ "$(dpkg-query -W -f='${Status}' "$p" 2>/dev/null || true)" == "install ok installed" ]]; then inst+=("$p"); fi
  done
  if (( ${#inst[@]} == 0 )); then
    if (( DRY )); then log "[dry-run] apt-mark hold ${DOCKER_PKGS[*]} (y mostrar sus versiones)"
    else log "AVISO: docker-ce no esta instalado desde el repositorio de Docker: no se fijan sus versiones"; fi
    return 0
  fi
  run apt-mark -o DPkg::Lock::Timeout=300 hold "${inst[@]}" || log "AVISO: no se pudieron fijar las versiones de Docker (apt-mark hold ${inst[*]})"
  log "Docker fijado (actualizar a proposito: apt-mark unhold, ver la cabecera). Versiones: $(dpkg-query -W -f='${Package} ${Version}; ' "${inst[@]}" 2>/dev/null || true)"
}
fijar_docker
# Apagado: dockerd espera hasta 60 s a que SQL Server cierre limpio (el valor por defecto son 15 s). No se pisa un daemon.json existente.
if [[ ! -f /etc/docker/daemon.json ]]; then
  run install -m 0755 -d /etc/docker
  if (( DRY )); then log '[dry-run] escribir /etc/docker/daemon.json con "shutdown-timeout": 60 y recargar dockerd'
  else
    printf '{\n  "shutdown-timeout": 60\n}\n' >/etc/docker/daemon.json
    systemctl reload docker 2>/dev/null || systemctl restart docker || true   # shutdown-timeout es recargable (SIGHUP)
  fi
else
  log "AVISO: /etc/docker/daemon.json ya existe: no se modifica (verificar que incluya \"shutdown-timeout\": 60)"
fi
if getent group docker >/dev/null 2>&1 || (( DRY )); then run usermod -aG docker "$RUN_USER"; else log "AVISO: no existe el grupo docker (--skip-docker?): $RUN_USER no podra usar Docker sin sudo"; fi
run systemctl enable --now docker containerd cron

# ---------------------------------------------------------------- 4. directorio de backups
if [[ -n "$BACKUP_DIR" ]]; then
  if [[ -d "$BACKUP_DIR" ]]; then log "4/7 $BACKUP_DIR ya existe: no se modifica"
  else
    log "4/7 creando $BACKUP_DIR (700, dueño $RUN_USER)"
    run install -d -m 0700 -o "$RUN_USER" -g "$RUN_USER" "$BACKUP_DIR"
  fi
else log "4/7 sin --backup-dir: nada que crear"; fi

# ---------------------------------------------------------------- 5. firewall de puertos publicados (DOCKER-USER)
log "5/7 firewall de HTTPS ($HTTPS_PORT) para: $FW_ALLOW"
# Falla cerrado tambien AQUI: el drop-in no actua sobre un dockerd que ya esta en marcha. Si algo falla antes de terminar esta etapa,
# se detiene Docker (y su socket) para no dejar un puerto publicado sin filtro comprobado.
FW_PENDIENTE=0
cerrar_si_fallo() {
  (( FW_PENDIENTE )) || return 0
  echo "ERROR: no se pudo instalar y comprobar el firewall: se DETIENE Docker para no dejar puertos publicados sin filtro (el ERP queda caido)." >&2
  echo "       Corregir la causa y repetir el bootstrap; recuperacion: docs/operacion-servidor-ubuntu.md 7" >&2
  systemctl stop docker.socket docker.service || echo "ERROR: NO se pudo detener Docker: verificar a mano si el puerto $HTTPS_PORT esta expuesto" >&2
}
if (( ! DRY )); then
  FW_PENDIENTE=1; trap cerrar_si_fallo EXIT
  # La vigilancia no debe observar la configuracion a medio escribir; se vuelve a arrancar al terminar la etapa.
  systemctl stop bury-firewall-watch.service 2>/dev/null || true
fi
run install -m 0755 "$REPO_DIR/scripts/install/bury-firewall.sh" /usr/local/sbin/bury-firewall
run install -d -m 0755 /etc/bury
if (( ! DRY )); then
  printf 'ALLOW_FROM="%s"\nHTTPS_PORT=%s\n' "$FW_ALLOW" "$HTTPS_PORT" >/etc/bury/.firewall.conf.nuevo
  mv -f /etc/bury/.firewall.conf.nuevo /etc/bury/firewall.conf
  # Falla cerrado (ver bury-firewall.sh): 'guard' corre antes de dockerd y 'verify' despues; si fallan, Docker no queda en marcha.
  /usr/local/sbin/bury-firewall install-systemd
  systemctl daemon-reload
  # Aplica YA la configuracion nueva ('enable --now' no reaplica una unidad que ya esta activa) y aborta aqui si es invalida,
  # no en el proximo reinicio. No reinicia Docker ni los contenedores.
  /usr/local/sbin/bury-firewall guard
  systemctl enable bury-firewall.service
  systemctl restart bury-firewall.service
  /usr/local/sbin/bury-firewall verify
  systemctl enable bury-firewall-watch.service
  systemctl restart bury-firewall-watch.service
  FW_PENDIENTE=0
else
  log "[dry-run] bury-firewall install-systemd (ExecStartPre=guard y ExecStartPost=verify en docker.service: falla cerrado), guard, restart y verify"
fi

# Reglas de SSH de un bootstrap anterior con otro --admin-from. Se quitan solo las MARCADAS ($UFW_MARCA) que ya no corresponden, DESPUES de
# agregar las vigentes y nunca si no se reconoce al menos una vigente (asi no se queda sin SSH). Las reglas sin la marca no se tocan: se avisan.
# 'ufw show added' lista las reglas como los comandos que las crearon.
UFW_PLAN_PY=$(cat <<'PY'
import ipaddress, re, sys
marca, vigentes = sys.argv[1], sys.argv[2].split()
def clave(src, ifc):
    return (ipaddress.ip_network(src, strict=False), ifc or "")
quiero = set()
for s in vigentes:
    src, _, ifc = s.partition("@")
    quiero.add(clave(src, ifc))
pat = re.compile(r"^ufw allow (?:in on ([A-Za-z0-9_.-]+) )?from ([0-9./]+) to any port 22 proto tcp(?: comment '([^']*)')?$")
quedan, borrar, ajenas = 0, [], []
for linea in sys.stdin:
    linea = linea.strip()
    m = pat.match(linea)
    if not m:
        continue
    ifc, src, com = m.groups()
    try:
        k = clave(src, ifc)
    except ValueError:
        continue
    if k in quiero:
        quedan += (com == marca)
    elif com == marca:
        borrar.append("allow " + (f"in on {ifc} " if ifc else "") + f"from {src} to any port 22 proto tcp")
    else:
        ajenas.append(linea)
if quedan == 0:   # no se reconoce ninguna vigente con la marca (formato inesperado o regla previa sin la marca): no se borra nada
    print("NADA")
    borrar = []
for b in borrar:
    print("BORRAR " + b)
for a in ajenas:
    print("AJENA " + a)
PY
)
limpiar_ssh_viejas() {
  if (( DRY )); then log "[dry-run] quitar las reglas de SSH marcadas '$UFW_MARCA' que ya no esten en --admin-from"; return 0; fi
  local added plan tipo resto sug
  if ! added=$(ufw show added 2>/dev/null); then
    log "AVISO: no se pudo leer 'ufw show added': no se revisaron las reglas de SSH de bootstraps anteriores (sudo ufw status numbered)"; return 0
  fi
  plan=$(python3 -c "$UFW_PLAN_PY" "$UFW_MARCA" "$UFW_ADMIN" <<<"$added") || { log "AVISO: no se pudieron revisar las reglas de SSH viejas"; return 0; }
  while read -r tipo resto; do
    case "$tipo" in
      BORRAR) log "ufw: se quita la regla de SSH vieja (ya no esta en --admin-from): $resto"
              # shellcheck disable=SC2086
              ufw --force delete $resto || log "AVISO: no se pudo quitar: $resto" ;;
      AJENA)  sug=${resto%% comment *}; sug=${sug/ufw allow/ufw delete allow}
              log "AVISO: regla de SSH sin la marca $UFW_MARCA fuera de --admin-from (manual o de un bootstrap viejo): '$resto'. Si ya no corresponde: sudo $sug" ;;
      NADA)   log "AVISO: 'ufw show added' no muestra las reglas de SSH vigentes con la marca $UFW_MARCA: no se quita ninguna regla vieja (revisar: sudo ufw status numbered)" ;;
    esac
  done <<<"$plan"
}

# ---------------------------------------------------------------- 6. ufw (SSH)
if (( NO_UFW )); then
  log "6/7 ufw no configurado (--no-ufw)"
elif [[ -z "$ADMIN_FROM" ]]; then
  log "6/7 ufw no configurado: sin --admin-from se evita bloquear el acceso SSH"
else
  log "6/7 ufw: entrante denegado salvo SSH desde $UFW_ADMIN (el 443 de Caddy lo filtra bury-firewall.sh; la LAN no administra)"
  command -v python3 >/dev/null 2>&1 || (( DRY )) || die "falta python3 (lo usa la revision de las reglas de SSH de ufw)"
  aptq install -y -qq ufw
  run ufw default deny incoming
  run ufw default allow outgoing
  for s in $UFW_ADMIN; do
    # Cada regla lleva la marca $UFW_MARCA (comentario de ufw) para poder retirarla cuando deje de estar en --admin-from.
    if [[ "$s" == *@* ]]; then run ufw allow in on "${s#*@}" from "${s%%@*}" to any port 22 proto tcp comment "$UFW_MARCA"   # Tailscale: solo si entra por tailscale0 (sin suplantacion desde la LAN)
    else run ufw allow from "$s" to any port 22 proto tcp comment "$UFW_MARCA"; fi
  done
  run ufw --force enable
  limpiar_ssh_viejas
fi

# ---------------------------------------------------------------- 7. Tailscale (opcional, sin autenticar)
if (( WANT_TS )); then
  log "7/7 Tailscale: paquete + servicio (sin conectar: sudo scripts/install/tailscale-conectar.sh --lan-ip <IP del servidor>; usa --netfilter-mode=nodivert, sin el ufw/DOCKER-USER no ven la tailnet, ver docs/p05-tailscale-acceso-remoto.md 9b)"
  (( DRY )) || [[ -n "${VERSION_CODENAME:-}" ]] || die "no se pudo determinar VERSION_CODENAME (/etc/os-release) para el repositorio de Tailscale"
  if (( ! DRY )) && ! command -v tailscale >/dev/null 2>&1; then
    curl -fsSL "https://pkgs.tailscale.com/stable/ubuntu/${VERSION_CODENAME}.noarmor.gpg" -o /usr/share/keyrings/tailscale-archive-keyring.gpg
    curl -fsSL "https://pkgs.tailscale.com/stable/ubuntu/${VERSION_CODENAME}.tailscale-keyring.list" -o /etc/apt/sources.list.d/tailscale.list
    apt-get -o DPkg::Lock::Timeout=300 update -qq && apt-get -o DPkg::Lock::Timeout=300 install -y -qq tailscale
  fi
  run systemctl enable --now tailscaled
else log "7/7 sin --tailscale"; fi

# Al repetir el bootstrap (por ejemplo, para sumar Tailscale) el ERP ya esta instalado: install.sh no se vuelve a correr.
if compgen -G "$REPO_DIR/.deploy-state/*/current-image" >/dev/null; then
  log "OK bootstrap completo. El ERP ya esta instalado en este clon: no hace falta repetir install.sh (comprobarlo con scripts/install/verificar-servidor.sh)."
else
  log "OK bootstrap completo. Siguiente: scripts/install/install.sh (como $RUN_USER, sesion nueva para tomar el grupo docker)."
fi
