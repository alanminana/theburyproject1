#!/usr/bin/env bash
# P-08 / N-16: configura e instala el servicio BASE del monitor (bury-monitor) de una instalacion, de forma IDEMPOTENTE. Automatiza el bloque
# manual de docs/monitoreo-alertas.md («Instalacion en el host definitivo»). El codigo lo copia antes scripts/monitoring/instalar-agente.sh.
#
#   sudo scripts/monitoring/instalar-servicio.sh --project <proyecto> --backup-dir <dir> --base-url https://<dominio>[:<puerto>] \
#       [--database TheBuryProjectDb] [--ca-file caddy-root-ca.crt] [--keep-offsite] [--enable]
#
# - /etc/bury-monitor en 0700. config.json (0600) se GENERA desde config.example.json solo si no existe: uno existente se conserva (se avisa si
#   su proyecto difiere). monitor.env (0600) se crea desde monitor.env.example solo si no existe: los secretos ya cargados NUNCA se pisan ni se
#   imprimen; activar-canales.sh carga Telegram y el heartbeat despues. Los permisos se corrigen aunque los archivos ya existan.
# - --ca-file: CA publica de Caddy de ESTA instalacion -> /etc/bury-monitor/ca.crt y Environment=SSL_CERT_FILE en la unidad (sin ella
#   collector.tls queda CRITICAL si el sistema no confia en esa CA). Sin --keep-offsite se retiran las ventanas de la copia externa.
# - Unidad /etc/systemd/system/bury-monitor.service derivada de la versionada; se verifica con systemd-analyze verify (si esta disponible).
# - --enable: daemon-reload + enable --now y comprueba que quede activo. Sin --enable solo deja todo listo (daemon-reload).
# Pruebas: scripts/monitoring/test-instalar-servicio.sh (arbol sintetico; BURY_MONITOR_ETC_ROOT, BURY_MONITOR_UNIT_DIR, BURY_INSTALL_ANY_USER).
set -euo pipefail
SRC="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="" BACKUP_DIR="" BASE_URL="" DATABASE="TheBuryProjectDb" CA_FILE="" KEEP_OFFSITE=0 ENABLE=0
ETC_ROOT="${BURY_MONITOR_ETC_ROOT:-/etc}" UNIT_DIR="${BURY_MONITOR_UNIT_DIR:-/etc/systemd/system}" PY="${BURY_INSTALL_PYTHON:-python3}"
SANDBOX="${BURY_INSTALL_ANY_USER:-}"
usage() { sed -n '2,17p' "${BASH_SOURCE[0]}" >&2; exit 2; }
while [ $# -gt 0 ]; do
  case "$1" in
    --project) PROJECT="${2:-}"; shift 2;; --backup-dir) BACKUP_DIR="${2:-}"; shift 2;; --base-url) BASE_URL="${2:-}"; shift 2;;
    --database) DATABASE="${2:-}"; shift 2;; --ca-file) CA_FILE="${2:-}"; shift 2;; --keep-offsite) KEEP_OFFSITE=1; shift;;
    --enable) ENABLE=1; shift;; -h|--help) usage;; *) echo "argumento desconocido: $1" >&2; usage;;
  esac
done
[[ "$PROJECT" =~ ^[a-z0-9][a-z0-9_-]*$ ]] || { echo "FALLA: --project invalido (el nombre EXACTO del proyecto Compose)" >&2; exit 2; }
[[ "$BACKUP_DIR" =~ ^/[A-Za-z0-9._/-]+$ && "$BACKUP_DIR" != *..* ]] || { echo "FALLA: --backup-dir debe ser una ruta absoluta simple" >&2; exit 2; }
[[ "$BASE_URL" =~ ^https?://[A-Za-z0-9._:-]+(/[A-Za-z0-9._~/-]*)?$ ]] || { echo "FALLA: --base-url invalido" >&2; exit 2; }
[[ "$DATABASE" =~ ^[A-Za-z_][A-Za-z0-9_]{0,127}$ ]] || { echo "FALLA: --database invalido" >&2; exit 2; }
[ -z "$CA_FILE" ] || grep -q 'BEGIN CERTIFICATE' "$CA_FILE" 2>/dev/null || { echo "FALLA: --ca-file no es un certificado PEM legible" >&2; exit 2; }
for f in config.example.json monitor.env.example bury-monitor.service; do
  [ -f "$SRC/$f" ] || { echo "FALLA: arbol incompleto (falta $f)" >&2; exit 2; }
done
[ "$(id -u)" = 0 ] || [ -n "$SANDBOX" ] || { echo "FALLA: requiere root (sudo)" >&2; exit 2; }
[ -n "$SANDBOX" ] || "$PY" -c 'import sys; compile(open(sys.argv[1], "rb").read(), sys.argv[1], "exec")' /opt/theburyproject/scripts/monitoring/monitor.py 2>/dev/null \
  || { echo "FALLA: monitor.py no esta instalado en /opt/theburyproject/scripts/monitoring (correr antes instalar-agente.sh)" >&2; exit 2; }

ETC_DIR="$ETC_ROOT/bury-monitor"; UNIT="$UNIT_DIR/bury-monitor.service"
for p in "$ETC_DIR" "$ETC_DIR/config.json" "$ETC_DIR/monitor.env" "$ETC_DIR/ca.crt" "$UNIT"; do
  [ ! -L "$p" ] || { echo "FALLA: $p es un enlace simbolico; no se sigue" >&2; exit 2; }
done
umask 077
# 1) directorio de configuracion y secretos
if [ -d "$ETC_DIR" ]; then chmod 0700 "$ETC_DIR"; echo "conservado: $ETC_DIR (0700)"
else install -d -m 0700 "$ETC_DIR"; echo "creado: $ETC_DIR (0700)"; fi

# 2) config.json: se genera solo si falta
if [ -f "$ETC_DIR/config.json" ]; then
  chmod 0600 "$ETC_DIR/config.json"
  actual="$("$PY" -c 'import json,sys; print(json.load(open(sys.argv[1], encoding="utf-8")).get("project",""))' "$ETC_DIR/config.json" 2>/dev/null || true)"
  if [ "$actual" != "$PROJECT" ]; then echo "AVISO: $ETC_DIR/config.json es del proyecto '${actual:-?}', no '$PROJECT': se conserva (revisarlo o borrarlo y repetir)" >&2
  else echo "conservado: $ETC_DIR/config.json (0600)"; fi
else
  tmp="$(mktemp "$ETC_DIR/.config.XXXXXX")"
  "$PY" - "$SRC/config.example.json" "$tmp" "$PROJECT" "$BACKUP_DIR" "$BASE_URL" "$DATABASE" "$KEEP_OFFSITE" <<'PYEOF'
import json, sys
src, dst, project, backup_dir, base_url, database, keep = sys.argv[1:8]
with open(src, encoding="utf-8") as f:
    cfg = json.load(f)
cfg.update(project=project, backup_dir=backup_dir, base_url=base_url, database=database, state_dir="/var/lib/bury-monitor")
if keep != "1":  # sin copia externa: sus ventanas y la prueba de restore remota no aplican (se reactivan con --keep-offsite)
    for k in ("offsite-sql", "offsite-files"):
        cfg.get("backup_windows", {}).pop(k, None)
    cfg["offsite_restore_test"] = {"enabled": False}
with open(dst, "w", encoding="utf-8") as f:
    json.dump(cfg, f, indent=2); f.write("\n")
PYEOF
  chmod 0600 "$tmp"; mv -f "$tmp" "$ETC_DIR/config.json"; echo "creado: $ETC_DIR/config.json (0600; proyecto $PROJECT)"
fi

# 3) monitor.env: nunca se pisa (tiene los secretos del canal); solo se crea desde el ejemplo si falta
if [ -f "$ETC_DIR/monitor.env" ]; then chmod 0600 "$ETC_DIR/monitor.env"; echo "conservado: $ETC_DIR/monitor.env (0600; contenido sin tocar)"
else install -m 0600 "$SRC/monitor.env.example" "$ETC_DIR/monitor.env"; echo "creado: $ETC_DIR/monitor.env (0600, vacio: cargar con activar-canales.sh)"; fi

# 4) CA publica de Caddy y unidad
# systemd-analyze verify exige un nombre de unidad valido: el temporal se llama bury-monitor.service dentro de un directorio temporal.
UNIT_TMP_DIR="$(mktemp -d)"; UNIT_TMP="$UNIT_TMP_DIR/bury-monitor.service"; trap 'rm -f "$UNIT_TMP"; rmdir "$UNIT_TMP_DIR" 2>/dev/null' EXIT
cp "$SRC/bury-monitor.service" "$UNIT_TMP"
if [ -n "$CA_FILE" ]; then
  install -m 0644 "$CA_FILE" "$ETC_DIR/ca.crt"
  sed -i "s#^EnvironmentFile=.*#&\\nEnvironment=SSL_CERT_FILE=/etc/bury-monitor/ca.crt#" "$UNIT_TMP"
  echo "instalada: $ETC_DIR/ca.crt (0644) y SSL_CERT_FILE en la unidad"
elif [ -f "$ETC_DIR/ca.crt" ]; then
  sed -i "s#^EnvironmentFile=.*#&\\nEnvironment=SSL_CERT_FILE=/etc/bury-monitor/ca.crt#" "$UNIT_TMP"   # una CA ya instalada se sigue usando
  echo "conservada: $ETC_DIR/ca.crt (SSL_CERT_FILE en la unidad)"
fi
if command -v systemd-analyze >/dev/null 2>&1 && [ -z "$SANDBOX" ]; then
  systemd-analyze verify "$UNIT_TMP" >/dev/null 2>&1 || { echo "FALLA: systemd-analyze verify rechaza la unidad generada; no se instalo" >&2; exit 1; }
  echo "verificada: unidad (systemd-analyze verify)"
fi
if [ -f "$UNIT" ] && cmp -s "$UNIT_TMP" "$UNIT"; then echo "sin cambios: $UNIT"
else install -m 0644 "$UNIT_TMP" "$UNIT"; echo "instalada: $UNIT (0644)"; fi

# 5) systemd
if [ -n "$SANDBOX" ]; then echo "(sandbox: sin systemctl)"; exit 0; fi
systemctl daemon-reload
if [ "$ENABLE" = 1 ]; then
  systemctl enable --now bury-monitor
  systemctl is-active --quiet bury-monitor && echo "OK: bury-monitor activo" || { echo "FALLA: bury-monitor no quedo activo (journalctl -u bury-monitor -n 30)" >&2; exit 1; }
else
  echo "Listo. Activar con: sudo systemctl enable --now bury-monitor (o repetir con --enable)"
fi
echo "Siguiente: cargar Telegram y el heartbeat con activar-canales.sh (docs/instalacion-definitiva.md, N-16 a N-18)."
