#!/usr/bin/env bash
# Estabilizacion residual: preflight.sh rechaza los ajustes y simuladores de prueba (variables E2E__*, servicio bcra-sim) en una instalacion
# real, SIN docker real (un doble en el PATH contesta todo con exito y, para `compose config`, la configuracion sintetica de cada caso) y con
# .env sinteticos. Uso: bash scripts/deploy/test-preflight-simuladores.sh
set -u
AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
mkdir -p "$T/bin"
# `docker compose ... config` (sin --quiet) imprime $T/config.yml; todo lo demas termina bien sin salida.
cat >"$T/bin/docker" <<DOBLE
#!/usr/bin/env bash
quiet=0; config=0
for a in "\$@"; do [[ "\$a" == config ]] && config=1; [[ "\$a" == --quiet ]] && quiet=1; done
if [[ \$config -eq 1 && \$quiet -eq 0 && -f "$T/config.yml" ]]; then cat "$T/config.yml"; fi
exit 0
DOBLE
chmod +x "$T/bin/docker"

FALLAS=0
ok()   { echo "ok   - $1"; }
falla(){ echo "FALLA - $1"; FALLAS=$((FALLAS+1)); }
BASE='MSSQL_SA_PASSWORD=x
MSSQL_DATABASE=d
ERP_DB_USER=u
ERP_DB_PASSWORD=p
ERP_MIGRATION_USER=m
ERP_MIGRATION_PASSWORD=q
ADMIN_EMAIL=a@example.invalid
ERP_DOMAIN=ejemplo.invalid
AUTOMAPPER_LICENSE_MODE=community'
LIMPIA='services:
  app:
    environment:
      ASPNETCORE_ENVIRONMENT: Production
  caddy:
    image: caddy:2-alpine'

caso() { # caso <descripcion> <lineas extra del .env> <config de compose> <rc esperado> <patron que debe aparecer>
  local desc=$1 extra=$2 config=$3 esperado=$4 debe=$5 salida rc
  printf '%s\n%s\n' "$BASE" "$extra" >"$T/.env"
  printf '%s\n' "$config" >"$T/config.yml"
  # DP_LABORATORIO=1: .env sintetico (correo .invalid, permisos por defecto); los controles de instalacion real: test-preflight-instalacion.sh
  salida="$(PATH="$T/bin:$PATH" DP_STATE_DIR="$T/estado" DP_LOG_DIR="$T/log" DP_LABORATORIO=1 \
    bash "$AQUI/preflight.sh" --image imagen-sintetica:estab --env-file "$T/.env" --project bury-estab 2>&1)"; rc=$?
  [[ $rc -eq $esperado ]] || { falla "$desc: salida $rc, se esperaba $esperado"; echo "$salida" | grep -E 'FAIL' | sed 's/^/    /'; return; }
  grep -q -- "$debe" <<<"$salida" || { falla "$desc: falta «$debe»"; return; }
  ok "$desc"
}

caso "instalacion real sin ajustes de prueba: pasa"            ""  "$LIMPIA"  0 "OK   la configuracion de Compose no trae ajustes ni simuladores de prueba"
caso "env limpio: lo informa"                                   ""  "$LIMPIA"  0 "OK   sin variables de prueba E2E_\* en"
caso "env con E2E__BcraBaseUrl: falla"                          "E2E__BcraBaseUrl=http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/" "$LIMPIA" 1 "FAIL .* define variables de prueba E2E_"
caso "env con export E2E__AcotarDiaComercial: falla"            "export E2E__AcotarDiaComercial=true" "$LIMPIA" 1 "FAIL .* define variables de prueba E2E_"
caso "compose con E2E__BcraBaseUrl en la app: falla"            ""  "$LIMPIA
      E2E__BcraBaseUrl: http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/" 1 "FAIL la configuracion de Compose trae ajustes de prueba"
caso "compose con el servicio bcra-sim: falla"                  ""  "$LIMPIA
  bcra-sim:
    image: caddy:2-alpine" 1 "FAIL la configuracion de Compose trae ajustes de prueba"

echo; [[ $FALLAS -eq 0 ]] && echo "test-preflight-simuladores: todo OK" || echo "test-preflight-simuladores: $FALLAS falla(s)"
exit $(( FALLAS > 0 ))
