#!/usr/bin/env bash
# T2-08: lo que preflight.sh dice de la licencia de AutoMapper segun AUTOMAPPER_LICENSE_MODE y AUTOMAPPER_LICENSE_KEY, SIN docker real (un doble en el
# PATH contesta todo con exito) y con .env sinteticos. Comprueba que nunca imprime la clave. Uso: bash scripts/deploy/test-preflight-licencia.sh
set -u
AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
mkdir -p "$T/bin"
printf '#!/usr/bin/env bash\nexit 0\n' >"$T/bin/docker"; chmod +x "$T/bin/docker"

FALLAS=0
ok()   { echo "ok   - $1"; }
falla(){ echo "FALLA - $1"; FALLAS=$((FALLAS+1)); }
CLAVE='CLAVE.SINTETICA.T208.no-es-real'
BASE='MSSQL_SA_PASSWORD=x
MSSQL_DATABASE=d
ERP_DB_USER=u
ERP_DB_PASSWORD=p
ERP_MIGRATION_USER=m
ERP_MIGRATION_PASSWORD=q
ADMIN_EMAIL=a@example.invalid
ERP_DOMAIN=ejemplo.invalid'

caso() { # caso <descripcion> <modo> <clave> <rc esperado> <patron que debe aparecer> [patron que NO debe aparecer]
  local desc=$1 modo=$2 clave=$3 esperado=$4 debe=$5 nodebe=${6:-}
  printf '%s\nAUTOMAPPER_LICENSE_MODE=%s\nAUTOMAPPER_LICENSE_KEY=%s\n' "$BASE" "$modo" "$clave" >"$T/.env"
  local salida rc
  # DP_LABORATORIO=1: .env sintetico (correo .invalid, permisos por defecto); los controles de instalacion real: test-preflight-instalacion.sh
  salida="$(PATH="$T/bin:$PATH" DP_STATE_DIR="$T/estado" DP_LOG_DIR="$T/log" DP_LABORATORIO=1 \
    bash "$AQUI/preflight.sh" --image imagen-sintetica:t208 --env-file "$T/.env" --project bury-t208 2>&1)"; rc=$?
  [[ $rc -eq $esperado ]] || { falla "$desc: salida $rc, se esperaba $esperado"; return; }
  grep -q -- "$debe" <<<"$salida" || { falla "$desc: falta «$debe»"; return; }
  [[ -z "$nodebe" ]] || ! grep -q -- "$nodebe" <<<"$salida" || { falla "$desc: no deberia decir «$nodebe»"; return; }
  ! grep -q -F -- "$CLAVE" <<<"$salida" || { falla "$desc: imprimio la clave"; return; }
  ok "$desc"
}

caso "community sin clave: pasa, con aviso de registrarla"        community ""        0 "\[WARN\] AutoMapper Community sin AUTOMAPPER_LICENSE_KEY"
caso "community con clave: pasa sin aviso"                         community "$CLAVE"  0 "con AUTOMAPPER_LICENSE_KEY presente" "\[WARN\] AutoMapper"
caso "community entre comillas y clave en blanco: aviso"           '"community"' '"  "' 0 "\[WARN\] AutoMapper Community sin AUTOMAPPER_LICENSE_KEY"
caso "comercial sin clave: falla"                                  ""          ""        1 "FAIL Required production setting AUTOMAPPER_LICENSE_KEY is missing"
caso "comercial con clave: pasa sin aviso"                         ""          "$CLAVE"  0 "OK   variable presente: AUTOMAPPER_LICENSE_KEY" "\[WARN\] AutoMapper"

echo; [[ $FALLAS -eq 0 ]] && echo "test-preflight-licencia: todo OK" || echo "test-preflight-licencia: $FALLAS falla(s)"
exit $(( FALLAS > 0 ))
