#!/usr/bin/env bash
# Pruebas de scripts/monitoring/instalar-servicio.sh sobre un arbol SINTETICO (sin root, systemd ni /etc reales): idempotencia, permisos,
# secretos de monitor.env intactos y nunca impresos, CA de Caddy en la unidad y rechazo de parametros invalidos.
#   bash scripts/monitoring/test-instalar-servicio.sh        (exit 0 = todo OK)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; S="$HERE/instalar-servicio.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
PASS=0 FAIL=0
ok() { PASS=$((PASS+1)); echo "PASS $1"; }
ko() { FAIL=$((FAIL+1)); echo "FAIL $1"; }
si() { local n=$1; shift; if "$@"; then ok "$n"; else ko "$n"; fi; }
modo() { stat -c %a "$1" 2>/dev/null; }
POSIX=1; touch "$T/p"; chmod 600 "$T/p"; [ "$(modo "$T/p")" = 600 ] || POSIX=0   # Git Bash/NTFS no respeta chmod
# instalar-servicio.sh es solo para Linux (systemd, permisos POSIX): en un filesystem sin chmod real no hay nada que probar (CI corre en Linux).
[ "$POSIX" = 1 ] || { echo "SKIP instalar-servicio tests: el filesystem no respeta chmod (solo Linux)"; exit 0; }
export BURY_INSTALL_ANY_USER=1 BURY_MONITOR_ETC_ROOT="$T/etc" BURY_MONITOR_UNIT_DIR="$T/units"
mkdir -p "$T/etc" "$T/units"
A=(--project theburyproject-prod --backup-dir /srv/bury-backups-prod --base-url https://erp.empresa-sintetica.com.ar --database TheBuryProjectDb)
printf -- '-----BEGIN CERTIFICATE-----\nQUJD\n-----END CERTIFICATE-----\n' >"$T/ca.crt"

si "bash -n" bash -n "$S"
# 1) primera instalacion
out1="$(bash "$S" "${A[@]}" --ca-file "$T/ca.crt" 2>&1)"; rc=$?
si "primera instalacion: exit 0" test "$rc" = 0
E="$T/etc/bury-monitor"; U="$T/units/bury-monitor.service"
si "crea config.json, monitor.env, ca.crt y la unidad" test -f "$E/config.json" -a -f "$E/monitor.env" -a -f "$E/ca.crt" -a -f "$U"
if [ "$POSIX" = 1 ]; then
  si "permisos: directorio 0700, config.json y monitor.env 0600, unidad y CA 0644" \
    bash -c '[ "$(stat -c %a "$1")" = 700 ] && [ "$(stat -c %a "$1/config.json")" = 600 ] && [ "$(stat -c %a "$1/monitor.env")" = 600 ] && [ "$(stat -c %a "$2")" = 644 ] && [ "$(stat -c %a "$1/ca.crt")" = 644 ]' _ "$E" "$U"
else echo "skip - permisos: el filesystem no respeta chmod"; fi
si "config.json: proyecto, respaldos, URL y base de ESTA instalacion; sin ventanas de copia externa" python3 -c '
import json,sys; c=json.load(open(sys.argv[1]))
assert (c["project"],c["backup_dir"],c["base_url"],c["database"],c["state_dir"])==("theburyproject-prod","/srv/bury-backups-prod","https://erp.empresa-sintetica.com.ar","TheBuryProjectDb","/var/lib/bury-monitor")
assert "offsite-sql" not in c["backup_windows"] and c["offsite_restore_test"]=={"enabled":False}' "$E/config.json"
si "monitor.env nace del ejemplo: estilo Healthchecks.io y sin valores" bash -c 'grep -qx "BURY_MONITOR_HEARTBEAT_STYLE=healthchecks" "$1" && ! grep -qE "^BURY_MONITOR_(WEBHOOK|TOKEN|HEARTBEAT)=.+" "$1"' _ "$E/monitor.env"
si "unidad: SSL_CERT_FILE de la CA propia, justo despues del EnvironmentFile" bash -c 'grep -A1 "^EnvironmentFile=/etc/bury-monitor/monitor.env" "$1" | grep -qx "Environment=SSL_CERT_FILE=/etc/bury-monitor/ca.crt"' _ "$U"
si "unidad: conserva las restricciones de la versionada" bash -c 'grep -qx "ProtectSystem=strict" "$1" && grep -qx "MemoryMax=192M" "$1" && grep -qx "NoNewPrivileges=true" "$1"' _ "$U"

# 2) segunda corrida: secretos cargados (como activar-canales.sh) y config ajustada a mano -> nada se pisa, permisos corregidos
printf 'BURY_MONITOR_WEBHOOK=http://127.0.0.1:9/hook\nBURY_MONITOR_TOKEN=SECRETO-SINTETICO-SVC\nBURY_MONITOR_HEARTBEAT=https://hc.invalid/ping/HBSECRETO\nBURY_MONITOR_HEARTBEAT_STYLE=healthchecks\n' >"$E/monitor.env"
python3 -c 'import json,sys; p=sys.argv[1]; c=json.load(open(p)); c["interval_seconds"]=45; json.dump(c,open(p,"w"))' "$E/config.json"
h_env=$(sha256sum "$E/monitor.env" | cut -d' ' -f1); h_cfg=$(sha256sum "$E/config.json" | cut -d' ' -f1); h_unit=$(sha256sum "$U" | cut -d' ' -f1)
chmod 0644 "$E/monitor.env" "$E/config.json"; chmod 0755 "$E"
out2="$(bash "$S" "${A[@]}" 2>&1)"; rc=$?
si "segunda corrida: exit 0" test "$rc" = 0
si "monitor.env con secretos: contenido intacto" test "$(sha256sum "$E/monitor.env" | cut -d' ' -f1)" = "$h_env"
si "config.json ajustado a mano: se conserva" test "$(sha256sum "$E/config.json" | cut -d' ' -f1)" = "$h_cfg"
si "sin --ca-file pero con la CA ya instalada: la unidad no cambia" test "$(sha256sum "$U" | cut -d' ' -f1)" = "$h_unit"
si "informa 'sin cambios' en la unidad" grep -q "sin cambios: " <<<"$out2"
if [ "$POSIX" = 1 ]; then
  si "permisos corregidos aunque existieran (0700 / 0600)" bash -c '[ "$(stat -c %a "$1")" = 700 ] && [ "$(stat -c %a "$1/monitor.env")" = 600 ] && [ "$(stat -c %a "$1/config.json")" = 600 ]' _ "$E"
fi
si "nunca imprime los secretos de monitor.env" bash -c '! grep -qE "SECRETO-SINTETICO-SVC|HBSECRETO|127.0.0.1:9/hook" <<<"$1"' _ "$out1$out2"
# 3) config de OTRO proyecto: se conserva con aviso
out3="$(bash "$S" --project otro-proyecto --backup-dir /srv/x --base-url https://x.invalid 2>&1)"; rc=$?
si "config.json de otro proyecto: no se pisa y se avisa" bash -c '[ "$1" = 0 ] && grep -q "AVISO: .*theburyproject-prod" <<<"$2" && [ "$(sha256sum "$3" | cut -d" " -f1)" = "$4" ]' _ "$rc" "$out3" "$E/config.json" "$h_cfg"
# 4) --keep-offsite conserva las ventanas de la copia externa (instalacion nueva)
export BURY_MONITOR_ETC_ROOT="$T/etc2" BURY_MONITOR_UNIT_DIR="$T/units2"; mkdir -p "$T/etc2" "$T/units2"
bash "$S" "${A[@]}" --keep-offsite >/dev/null 2>&1
si "--keep-offsite: conserva offsite-sql y la prueba de restore remota" python3 -c '
import json,sys; c=json.load(open(sys.argv[1])); assert "offsite-sql" in c["backup_windows"] and c["offsite_restore_test"]!={"enabled":False}' "$T/etc2/bury-monitor/config.json"
si "sin --ca-file ni CA previa: la unidad no define SSL_CERT_FILE" bash -c '! grep -q SSL_CERT_FILE "$1"' _ "$T/units2/bury-monitor.service"
# 5) parametros invalidos: rechazo sin tocar nada
export BURY_MONITOR_ETC_ROOT="$T/etc3" BURY_MONITOR_UNIT_DIR="$T/units3"; mkdir -p "$T/etc3" "$T/units3"
for bad in "--project Prod-X" "--backup-dir rel/dir" "--backup-dir /srv/a/../b" "--base-url ftp://x" "--database 1x;drop" "--ca-file $T/no-existe.crt"; do
  k=${bad%% *}; v=${bad#* }; args=("${A[@]}")
  if [ "$k" = --ca-file ]; then args+=(--ca-file "$v"); else for i in "${!args[@]}"; do [ "${args[$i]}" = "$k" ] && args[$((i+1))]="$v"; done; fi
  bash "$S" "${args[@]}" >/dev/null 2>&1; rc=$?
  si "rechaza $bad (exit 2) y no crea nada" bash -c '[ "$1" = 2 ] && [ -z "$(ls -A "$2")" ] && [ -z "$(ls -A "$3")" ]' _ "$rc" "$T/etc3" "$T/units3"
done
ln -s "$T/etc" "$T/etc3/bury-monitor"
bash "$S" "${A[@]}" >/dev/null 2>&1; rc=$?
si "un /etc/bury-monitor que es enlace simbolico: se rechaza sin seguirlo" test "$rc" = 2
# systemd-analyze verify rechaza un archivo sin sufijo de unidad (mktemp -> /tmp/tmp.XXXX): el sandbox no corre systemd, se fija el contrato.
si "systemd-analyze verify recibe un archivo con nombre de unidad (bury-monitor.service)" bash -c 'grep -qF "UNIT_TMP=\"\$UNIT_TMP_DIR/bury-monitor.service\"" "$1" && grep -qF "systemd-analyze verify \"\$UNIT_TMP\"" "$1"' _ "$S"

echo; echo "instalar-servicio tests: $PASS PASS, $FAIL FAIL"; (( FAIL == 0 ))
