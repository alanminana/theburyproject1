#!/usr/bin/env bash
# Controles de preflight.sh para una instalacion REAL (Ruta N, docs/instalacion-definitiva.md): correo de ejemplo, edicion Developer de
# SQL Server, permisos del .env, B-1 (AllowDolarizacionFase4) y copia externa exigida sin destino; y que DP_LABORATORIO=1 solo rebaja
# lo que corresponde. SIN docker real (un doble en el PATH) y con .env sinteticos. Uso: bash scripts/deploy/test-preflight-instalacion.sh
set -u
AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
mkdir -p "$T/bin"
# Doble de docker: todo responde con exito; `compose ... config` (sin --quiet) imprime FAKE_COMPOSE_CONFIG (la configuracion efectiva).
cat >"$T/bin/docker" <<'DOBLE'
#!/usr/bin/env bash
if [[ " $* " == *" compose "* && " $* " == *" config"* && " $* " != *" --quiet"* ]]; then printf '%s\n' "${FAKE_COMPOSE_CONFIG:-services: {}}"; fi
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
ERP_DOMAIN=erp.empresa-sintetica.com.ar
AUTOMAPPER_LICENSE_MODE=community
MSSQL_PID=Express
ADMIN_EMAIL=responsable@empresa-sintetica.com.ar'
ES_LINUX=0; [[ "$(uname -s)" == Linux ]] && ES_LINUX=1

# caso <descripcion> <rc esperado> <patron que debe aparecer> <patron que NO debe aparecer|""> [CLAVE=valor que reemplaza o agrega | -CLAVE que quita...]
# Variables de entorno opcionales del caso: LAB=1 (DP_LABORATORIO), MODO (permisos del .env, default 600), CFG (configuracion efectiva).
caso() {
  local desc=$1 esperado=$2 debe=$3 nodebe=$4; shift 4
  printf '%s\n' "$BASE" >"$T/.env"
  local l k
  for l in "$@"; do   # CLAVE=valor reemplaza o agrega; -CLAVE la quita
    if [[ "$l" == -* ]]; then sed -i "/^${l#-}=/d" "$T/.env"; else k=${l%%=*}; sed -i "/^${k}=/d" "$T/.env"; printf '%s\n' "$l" >>"$T/.env"; fi
  done
  chmod "${MODO:-600}" "$T/.env"
  local salida rc
  salida="$(PATH="$T/bin:$PATH" DP_STATE_DIR="$T/estado" DP_LOG_DIR="$T/log" DP_LABORATORIO="${LAB:-0}" FAKE_COMPOSE_CONFIG="${CFG:-}" \
    bash "$AQUI/preflight.sh" --image imagen-sintetica:instalacion --env-file "$T/.env" --project bury-tpi 2>&1)"; rc=$?
  [[ $rc -eq $esperado ]] || { falla "$desc: salida $rc, se esperaba $esperado"; grep -E 'FAIL|WARN' <<<"$salida" | sed 's/^/        /' | head -6; return; }
  [[ -z "$debe" ]] || grep -qE -- "$debe" <<<"$salida" || { falla "$desc: falta «$debe»"; return; }
  [[ -z "$nodebe" ]] || ! grep -qE -- "$nodebe" <<<"$salida" || { falla "$desc: no deberia decir «$nodebe»"; return; }
  ok "$desc"
}

caso "instalacion real completa: pasa sin avisos de laboratorio"        0 "OK   ADMIN_EMAIL con un dominio real" "laboratorio|FAIL"
caso "...y declara la edicion y la exigencia de copia externa"          0 "OK   MSSQL_PID=express"               ""
caso "MSSQL_PID vacio: Express por defecto del compose"                  0 "MSSQL_PID=<ausente"                    "FAIL" "MSSQL_PID="
caso "sin la clave MSSQL_PID (como el .env de un arnes viejo): no aborta"  0 "MSSQL_PID=<ausente"                    "FAIL" "-MSSQL_PID"
caso "sin ADMIN_EMAIL: la falta la informa el control de obligatorias"    1 "FAIL falta variable obligatoria en env-file: ADMIN_EMAIL" "dominio reservado" "-ADMIN_EMAIL"
# correo de ejemplo o de prueba (RFC 2606 / 6761)
caso "ADMIN_EMAIL de .env.example (admin@example.com): falla"            1 "FAIL ADMIN_EMAIL usa un dominio reservado" "" "ADMIN_EMAIL=admin@example.com"
caso "ADMIN_EMAIL en un subdominio de example.org: falla"                1 "FAIL ADMIN_EMAIL usa un dominio reservado" "" "ADMIN_EMAIL=x@sub.example.org"
caso "ADMIN_EMAIL .invalid entre comillas y en mayusculas: falla"        1 "FAIL ADMIN_EMAIL usa un dominio reservado" "" 'ADMIN_EMAIL="Admin@Pruebas.INVALID"'
caso "ADMIN_EMAIL .test: falla"                                          1 "FAIL ADMIN_EMAIL usa un dominio reservado" "" "ADMIN_EMAIL=a@tbp.test"
caso "ADMIN_EMAIL examples.com (dominio real parecido): pasa"            0 "OK   ADMIN_EMAIL con un dominio real" "FAIL" "ADMIN_EMAIL=a@examples.com"
LAB=1 caso "...el mismo correo con DP_LABORATORIO=1: WARN, no falla"     0 "WARN.*laboratorio declarado.*ADMIN_EMAIL" "FAIL" "ADMIN_EMAIL=a@tbp.test"
# edicion de SQL Server
caso "MSSQL_PID=Developer: falla"                                        1 "FAIL MSSQL_PID=Developer"             "" "MSSQL_PID=Developer"
caso "MSSQL_PID='developer' (comillas, minusculas): falla"               1 "FAIL MSSQL_PID=Developer"             "" "MSSQL_PID='developer'"
LAB=1 caso "MSSQL_PID=Developer en un laboratorio declarado: WARN"       0 "WARN.*laboratorio declarado.*MSSQL_PID=Developer" "FAIL" "MSSQL_PID=Developer"
# misma sintaxis que Compose (medida con docker compose config): comentario final y export no esconden el valor efectivo
caso "MSSQL_PID=Developer con comentario al final: falla"               1 "FAIL MSSQL_PID=Developer"             "" "MSSQL_PID=Developer # solo pruebas"
caso "export MSSQL_PID=Developer (la ultima aparicion gana): falla"      1 "FAIL MSSQL_PID=Developer"             "" "export MSSQL_PID=Developer"
caso "MSSQL_PID=Developer y otro valor de varias lineas con 'export MSSQL_PID=Express' adentro: falla" 1 "FAIL MSSQL_PID=Developer" "" "MSSQL_PID=Developer" $'NOTA_SINTETICA="linea 1\nexport MSSQL_PID=Express\n"'
caso "MSSQL_PID=Developer#x (sin espacio no es comentario): no es Developer" 0 "" "FAIL MSSQL_PID=Developer" "MSSQL_PID=Developer#x"
caso "ADMIN_EMAIL reservado con comentario al final: falla"              1 "FAIL ADMIN_EMAIL usa un dominio reservado" "" "ADMIN_EMAIL=admin@example.com # nota"
# permisos del .env (solo Linux)
if (( ES_LINUX )); then
  MODO=644 caso ".env 644 (lo leen otros): falla"                         1 "FAIL .*con permisos 644"              ""
  MODO=640 caso ".env 640 (lo lee el grupo): falla"                       1 "FAIL .*con permisos 640"              ""
  MODO=400 caso ".env 400 (solo lectura del dueno): pasa"                 0 "con permisos 400 \(solo el dueno\)"  "FAIL"
  LAB=1 MODO=644 caso ".env 644 en un laboratorio declarado: WARN"        0 "WARN.*laboratorio declarado.*permisos 644" "FAIL"
else
  echo "skip - permisos del .env: solo se comprueban en Linux (aqui $(uname -s))"
fi
# B-1: nunca en el .env ni en la configuracion efectiva, ni siquiera en un laboratorio
caso "Database__AllowDolarizacionFase4 en el .env: falla"                1 "FAIL .*define AllowDolarizacionFase4"  "" "Database__AllowDolarizacionFase4=true"
LAB=1 caso "...tambien en un laboratorio declarado"                      1 "FAIL .*define AllowDolarizacionFase4"  "" "Database__AllowDolarizacionFase4=false"
CFG='services:
  migrate:
    environment:
      Database__AllowDolarizacionFase4: "true"' \
caso "la configuracion efectiva de Compose trae AllowDolarizacionFase4: falla" 1 "FAIL la configuracion de Compose trae AllowDolarizacionFase4" ""
caso "sin B-1 en ninguna parte: lo informa"                              0 "OK   la configuracion de Compose no habilita B-1" "FAIL"
# copia externa
caso "BACKUP_REQUIRE_OFFSITE=true sin BACKUP_REMOTE: falla"              1 "FAIL BACKUP_REQUIRE_OFFSITE=true sin BACKUP_REMOTE" "" "BACKUP_REQUIRE_OFFSITE=true"
caso "...con BACKUP_REMOTE vacio entre comillas: falla"                  1 "FAIL BACKUP_REQUIRE_OFFSITE=true sin BACKUP_REMOTE" "" "BACKUP_REQUIRE_OFFSITE=\"TRUE\"" 'BACKUP_REMOTE=""'
caso "BACKUP_REQUIRE_OFFSITE=true con BACKUP_REMOTE: pasa"               0 "OK   copia externa: exigencia coherente" "FAIL" "BACKUP_REQUIRE_OFFSITE=true" "BACKUP_REMOTE=secure:erp"
caso "solo copias locales (false sin destino): pasa"                     0 "OK   copia externa: exigencia coherente" "FAIL" "BACKUP_REQUIRE_OFFSITE=false"
# el laboratorio no tapa las demas fallas
LAB=1 caso "DP_LABORATORIO=1 no rebaja un CHANGE_ME"                     1 "FAIL .*CHANGE_ME"                      "" "ERP_DB_PASSWORD=CHANGE_ME"
LAB=1 caso "DP_LABORATORIO=1 no rebaja la copia externa sin destino"     1 "FAIL BACKUP_REQUIRE_OFFSITE=true sin BACKUP_REMOTE" "" "BACKUP_REQUIRE_OFFSITE=true"
# L1: el migrate de la instalacion corre sin MARS (la app con MARS); contrato del compose versionado
mig_mars=$(awk '/^  migrate:/{m=1} /^  [a-z]/&&!/^  migrate:/{m=0} m&&/DefaultConnection/' "$AQUI/../../docker-compose.yml")
app_mars=$(awk '/^  app:/{m=1} /^  [a-z]/&&!/^  app:/{m=0} m&&/DefaultConnection/' "$AQUI/../../docker-compose.yml")
[[ "$mig_mars" == *"MultipleActiveResultSets=false"* ]] && ok "L1: migrate con MultipleActiveResultSets=false en docker-compose.yml" || falla "L1: el migrate de docker-compose.yml no fija MultipleActiveResultSets=false"
[[ -n "$app_mars" && "$app_mars" != *"MultipleActiveResultSets=false"* ]] && ok "L1: la app conserva su cadena propia" || falla "L1: no se encontro la cadena de la app o quedo sin MARS"

echo; [[ $FALLAS -eq 0 ]] && echo "test-preflight-instalacion: todo OK" || echo "test-preflight-instalacion: $FALLAS falla(s)"
exit $(( FALLAS > 0 ))
