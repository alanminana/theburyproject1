#!/usr/bin/env bash
# Une el servidor Linux a la tailnet con la configuracion de TheBuryProject. Opcion A del propietario: la MISMA direccion https://<IP LAN>
# en el local y afuera. El servidor anuncia UNA sola ruta /32 a su propia IP de la LAN; afuera, los equipos de la tailnet llegan a esa IP por
# Tailscale (Windows, macOS, Android e iOS aceptan las rutas de subred por defecto; un Linux cliente necesita --accept-routes).
#
#   sudo scripts/install/tailscale-conectar.sh --lan-ip <IP del servidor> [--hostname tbp] [--dry-run]
#        scripts/install/tailscale-conectar.sh --lan-ip <IP del servidor> --verificar     (solo comprueba; no cambia nada)
#
#   --lan-ip IP     IP del servidor en la LAN (la reservada en el router): privada (10/8, 172.16/12, 192.168/16) y asignada a una interfaz de
#                   este equipo. Es la direccion del ERP (ERP_DOMAIN) y la unica ruta que se anuncia (IP/32)              [obligatorio]
#   --hostname H    nombre del servidor en la tailnet (default: tbp)
#   --verificar     no conecta: comprueba nodivert, la ruta anunciada (y si ya fue aprobada) y muestra la IP 100.x
#   --dry-run       muestra el comando sin ejecutarlo
#
# Ejecuta: tailscale up --hostname=<H> --advertise-tags=tag:erp --advertise-routes=<IP>/32 --accept-dns=false --accept-routes=false
#          --ssh=false --netfilter-mode=nodivert
# El inicio de sesion lo imprime tailscale (un enlace para abrir en el navegador con la cuenta ADMINISTRADORA de la tailnet): nunca se pasan
# claves de autenticacion por argumentos. ANTES: la politica (deploy/tailscale/policy.hujson, con tag:erp y el alias erp-lan = <IP>/32) ya
# aplicada en la consola; si no, Tailscale rechaza la etiqueta tag:erp.
# Se mantiene: sin autoApprovers (la ruta se aprueba A MANO), sin exit node, sin Funnel, sin Tailscale SSH. --netfilter-mode=nodivert es
# obligatorio: con el modo por defecto ufw y DOCKER-USER no ven el trafico de la tailnet (docs/p05-tailscale-acceso-remoto.md 9b).
# Exit 0 = conectado y comprobado; 1 = fallo una comprobacion; 2 = error de uso.
set -Eeuo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=verificar-servidor-lib.sh
source "$HERE/verificar-servidor-lib.sh"   # es_ipv4, es_privada_rfc1918, ts_netfilter, json_lista

LAN_IP="" TS_HOST=tbp DRY=0 SOLO_VERIFICAR=0
log() { printf '%s\n' "$*"; }
uso() { printf 'ERROR: %s (ver --help)\n' "$*" >&2; exit 2; }
die() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }
while (( $# )); do
  case "$1" in
    --lan-ip|--hostname) [[ $# -ge 2 && -n "${2:-}" ]] || uso "falta el valor de $1" ;;&
    --lan-ip) LAN_IP="$2"; shift 2 ;;
    --hostname) TS_HOST="$2"; shift 2 ;;
    --verificar) SOLO_VERIFICAR=1; shift ;;
    --dry-run) DRY=1; shift ;;
    -h|--help) sed -n '2,/^set -Eeuo/{/^#/p}' "$0"; exit 0 ;;
    *) uso "argumento desconocido: $1" ;;
  esac
done
[[ -n "$LAN_IP" ]] || uso "--lan-ip es obligatorio (IP del servidor en la LAN)"
es_privada_rfc1918 "$LAN_IP" || uso "--lan-ip '$LAN_IP' no es una IPv4 privada (10/8, 172.16/12, 192.168/16): la ruta anunciada no puede salir de la LAN"
[[ "$TS_HOST" =~ ^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$ ]] || uso "--hostname '$TS_HOST' invalido (minusculas, numeros y guiones)"
command -v python3 >/dev/null 2>&1 || die "falta python3"

# La IP tiene que ser de ESTE equipo y de su LAN (no de tailscale0, de Docker ni de una interfaz virtual).
IFACE_LINE="$(ip -o -4 addr show 2>/dev/null | awk -v ip="$LAN_IP" '{ split($4, a, "/"); if (a[1] == ip) { print $2, $4; exit } }')" || IFACE_LINE=""
[[ -n "$IFACE_LINE" ]] || die "la IP $LAN_IP no esta asignada a ninguna interfaz de este equipo (ip -4 addr): usar la IP del servidor reservada en el router"
IFACE="${IFACE_LINE%% *}" LAN_CIDR_IF="${IFACE_LINE#* }"
[[ ! "$IFACE" =~ ^(lo|tailscale|docker|br-|veth|virbr|cni|flannel|wg) ]] || die "la IP $LAN_IP esta en la interfaz $IFACE, que no es la de la LAN"
LAN_NET="$(python3 -I -c 'import ipaddress, sys; print(ipaddress.ip_interface(sys.argv[1]).network)' "$LAN_CIDR_IF" 2>/dev/null)" || LAN_NET="<red LAN>"
RUTA="$LAN_IP/32"
log "servidor: $LAN_IP en $IFACE (red $LAN_NET); ruta a anunciar: $RUTA; nombre en la tailnet: $TS_HOST"

UP=(tailscale up "--hostname=$TS_HOST" --advertise-tags=tag:erp "--advertise-routes=$RUTA" --accept-dns=false --accept-routes=false
    --ssh=false --netfilter-mode=nodivert)
if (( ! SOLO_VERIFICAR )); then
  if (( DRY )); then
    log "[dry-run] ${UP[*]}"
  else
    [[ $EUID -eq 0 ]] || die "ejecutar con sudo (o --dry-run / --verificar)"
    command -v tailscale >/dev/null 2>&1 || die "Tailscale no esta instalado: sudo scripts/install/server-linux-bootstrap.sh ... --tailscale"
    systemctl is-active -q tailscaled 2>/dev/null || die "tailscaled no esta en marcha: sudo systemctl enable --now tailscaled"
    log "Conectando. Si Tailscale muestra un enlace, abrirlo en el navegador y entrar con la cuenta administradora de la tailnet."
    "${UP[@]}" || die "tailscale up fallo. Si rechaza tag:erp, aplicar antes la politica en la consola (Access controls). Si pide repetir otras opciones, el nodo ya tenia otra configuracion: revisarla con 'tailscale debug prefs'"
  fi
fi
if (( DRY )); then
  log "[dry-run] despues: comprobar NetfilterMode=nodivert y AdvertiseRoutes=$RUTA (tailscale debug prefs) y mostrar la IP 100.x"
  exit 0
fi

# --- comprobaciones (tambien con --verificar)
command -v tailscale >/dev/null 2>&1 || die "Tailscale no esta instalado"
TMPD="$(mktemp -d)"; trap 'rm -rf "$TMPD"' EXIT
tailscale debug prefs >"$TMPD/prefs.json" 2>/dev/null || die "no se pudo leer la configuracion de Tailscale (tailscale debug prefs): repetir con sudo"
tailscale status --json >"$TMPD/status.json" 2>/dev/null || : >"$TMPD/status.json"
MAL=0
NF="$(ts_netfilter "$TMPD/prefs.json")"
if [[ "$NF" == nodivert ]]; then log "OK    netfilter en modo nodivert (ufw y DOCKER-USER deciden tambien sobre el trafico de la tailnet)"
else log "FALLA netfilter en modo '$NF': debe ser nodivert -> sudo tailscale set --netfilter-mode=nodivert"; MAL=1; fi
if json_lista_tiene "$TMPD/prefs.json" AdvertiseRoutes "$RUTA"; then log "OK    ruta $RUTA anunciada"
else log "FALLA la ruta $RUTA no esta anunciada (anunciadas: $(json_lista "$TMPD/prefs.json" AdvertiseRoutes | paste -sd ' ' -))"; MAL=1; fi
OTRAS="$(json_lista "$TMPD/prefs.json" AdvertiseRoutes | grep -vxF -- "$RUTA" || true)"
[[ -z "$OTRAS" ]] || { log "FALLA se anuncian otras rutas ademas de $RUTA: $(paste -sd ' ' - <<<"$OTRAS") (solo debe anunciarse la IP del servidor)"; MAL=1; }
if json_lista "$TMPD/prefs.json" AdvertiseRoutes | grep -Eq '^(0\.0\.0\.0/0|::/0)$'; then log "FALLA el servidor se ofrece como exit node"; MAL=1; fi
ESTADO="$(json_lista "$TMPD/status.json" BackendState)"
TSIP="$(json_lista "$TMPD/status.json" Self.TailscaleIPs | grep -E '^100\.' | head -1 || true)"
if [[ "$ESTADO" == Running ]]; then log "OK    conectado a la tailnet; IP del servidor en Tailscale: ${TSIP:-?}"
else log "FALLA Tailscale no esta conectado (estado: ${ESTADO:-?})"; MAL=1; fi
json_lista_tiene "$TMPD/status.json" Self.Tags tag:erp && log "OK    etiqueta tag:erp" || log "AVISO el servidor no figura con la etiqueta tag:erp (revisar en la consola: Machines)"
APROBADA=0
if json_lista_tiene "$TMPD/status.json" Self.PrimaryRoutes "$RUTA" || json_lista_tiene "$TMPD/status.json" Self.AllowedIPs "$RUTA"; then
  APROBADA=1; log "OK    ruta $RUTA aprobada en la consola"
else log "PENDIENTE aprobar la ruta $RUTA en la consola"; fi

cat <<EOF

Siguientes pasos:
EOF
(( APROBADA )) || cat <<EOF
  * Consola de Tailscale -> Machines -> $TS_HOST -> Edit route settings: aprobar $RUTA (es la unica ruta; no marcar "Use as exit node").
EOF
cat <<EOF
  * Consola de Tailscale -> Machines -> $TS_HOST -> Disable key expiry (si no, el servidor sale de la tailnet sin aviso).
  * Repetir el bootstrap con la tailnet y el SSH de minimo privilegio (desde una sesion SSH que entre por una de esas IP):
      sudo scripts/install/server-linux-bootstrap.sh --user <usuario> --allow-from $LAN_NET,100.64.0.0/10 \\
           --admin-from <IP LAN de la PC del administrador>,<IP 100.x del equipo del administrador> --backup-dir <dir> [--https-port <puerto>]
    (la IP 100.x de cada equipo: 'tailscale ip -4' en ese equipo o la consola, Machines)
  * Politica: en deploy/tailscale/policy.hujson poner las identidades reales y "erp-lan": "$RUTA"; validar y pegarla en Access controls:
      python3 scripts/install/tailscale-policy-check.py <politica> --profile linux-vm --require-real-identities --lan-ip $LAN_IP
  * Comprobar: scripts/install/verificar-servidor.sh (V25: nodivert y la ruta) y, desde afuera, https://$LAN_IP con Tailscale activo.
EOF
exit "$MAL"
