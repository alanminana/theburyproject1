#!/usr/bin/env bash
# Preflight de deploy/rollback: valida TODO lo posible antes de tocar la aplicacion. Falla rapido (exit 1) sin efectos secundarios.
#
#   scripts/deploy/preflight.sh --image <tag> [--env-file .env] [--project theburyproject] [--require-db-up]
#
# No imprime secretos. No modifica nada: es seguro de ejecutar en cualquier momento.
# DP_LABORATORIO=1 (solo pilas sinteticas de prueba): correo de dominio reservado, MSSQL_PID=Developer y .env legible por otros pasan a WARN.
# shellcheck source=lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

IMAGE=""
REQUIRE_DB_UP=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --image) IMAGE="$2"; shift 2 ;;
    --env-file) DP_ENV_FILE="$2"; shift 2 ;;
    --project) DP_PROJECT="$2"; shift 2 ;;
    --require-db-up) REQUIRE_DB_UP=1; shift ;;
    -h|--help) sed -n '2,7p' "$0"; exit 0 ;;
    *) die $EX_USAGE "argumento desconocido: $1" ;;
  esac
done

recompute_state_paths # --project pudo haber cambiado DP_PROJECT recien arriba; ver comentario en lib.sh

FAIL=0
check() { # check "descripcion" comando...
  local desc=$1; shift
  if "$@" >/dev/null 2>&1; then
    log INFO "OK   $desc"
  else
    log ERROR "FAIL $desc"
    FAIL=1
  fi
}

log INFO "=== preflight (proyecto=$DP_PROJECT imagen=${IMAGE:-<sin especificar>}) ==="

# --- imagen ---
if [[ -z "$IMAGE" ]]; then
  log ERROR "FAIL --image es obligatorio"; FAIL=1
else
  case "$IMAGE" in
    *:latest|*:LATEST) log ERROR "FAIL --image no puede usar el tag 'latest' (sin identidad de release)"; FAIL=1 ;;
  esac
  case "$IMAGE" in
    *:local|*:LOCAL) log ERROR "FAIL --image no puede usar el tag 'local' (reservado para build de desarrollo)"; FAIL=1 ;;
  esac
  if [[ "${IMAGE^^}" == *CHANGE_ME* ]]; then
    log ERROR "FAIL --image contiene un marcador de plantilla (CHANGE_ME)"; FAIL=1
  fi
  if image_exists_locally "$IMAGE"; then
    log INFO "OK   imagen disponible localmente: $IMAGE"
  else
    log ERROR "FAIL imagen no encontrada localmente: $IMAGE (build once / docker image load antes de deploy)"; FAIL=1
  fi
fi

# --- entorno ---
if [[ -f "$DP_ENV_FILE" ]]; then
  log INFO "OK   env-file existe: $DP_ENV_FILE"
  if grep -qi 'CHANGE_ME' "$DP_ENV_FILE"; then
    log ERROR "FAIL $DP_ENV_FILE conserva valores CHANGE_ME sin reemplazar"; FAIL=1
  else
    log INFO "OK   sin marcadores CHANGE_ME en $DP_ENV_FILE"
  fi
  for key in MSSQL_SA_PASSWORD MSSQL_DATABASE ERP_DB_USER ERP_DB_PASSWORD ERP_MIGRATION_USER ERP_MIGRATION_PASSWORD ADMIN_EMAIL ERP_DOMAIN; do
    if grep -qE "^[[:space:]]*${key}=.+" "$DP_ENV_FILE"; then
      log INFO "OK   variable presente: $key"
    else
      log ERROR "FAIL falta variable obligatoria en env-file: $key"; FAIL=1
    fi
  done
  # Licencia de AutoMapper. Con AUTOMAPPER_LICENSE_MODE=community (licencia Community gratuita, de autoservicio) no se exige key: la app
  # funciona igual y la instalacion inicial nace sin ella. Pero la licencia Community tambien se registra y entrega una key anual
  # (docs/cierre-final/licencias.md, pasos 2 y 3): sin ella se avisa (WARN, no falla) para que no llegue a produccion por olvido (T2-08).
  # Cualquier otro valor (o ausente) = licencia comercial: solo se valida que la key exista y no este vacia. Nunca se imprime el valor.
  # Se ignoran espacios y comillas envolventes para que AUTOMAPPER_LICENSE_KEY='' o "" cuenten como vacia.
  am_mode_line=$(grep -E '^[[:space:]]*AUTOMAPPER_LICENSE_MODE=' "$DP_ENV_FILE" | tail -n1 || true)
  am_mode=${am_mode_line#*=}
  am_mode=$(printf '%s' "$am_mode" | tr -d '\r' | sed -E "s/^[[:space:]]+//; s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/" | tr 'A-Z' 'a-z')
  am_line=$(grep -E '^[[:space:]]*AUTOMAPPER_LICENSE_KEY=' "$DP_ENV_FILE" | tail -n1 || true)
  am_val=${am_line#*=}
  am_val=$(printf '%s' "$am_val" | tr -d '\r' | sed -E "s/^[[:space:]]+//; s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/")
  if [[ "$am_mode" == "community" && -n "${am_val//[[:space:]]/}" ]]; then
    log INFO "OK   AutoMapper: licencia Community (AUTOMAPPER_LICENSE_MODE=community) con AUTOMAPPER_LICENSE_KEY presente"
  elif [[ "$am_mode" == "community" ]]; then
    log INFO "OK   AutoMapper: licencia Community (AUTOMAPPER_LICENSE_MODE=community), no se exige AUTOMAPPER_LICENSE_KEY"
    log WARN "AutoMapper Community sin AUTOMAPPER_LICENSE_KEY: en produccion registrarla y cargarla (docs/cierre-final/licencias.md, pasos 2 y 3); la app funciona igual"
  elif [[ -n "${am_val//[[:space:]]/}" ]]; then
    log INFO "OK   variable presente: AUTOMAPPER_LICENSE_KEY"
  else
    log ERROR "FAIL Required production setting AUTOMAPPER_LICENSE_KEY is missing (falta o esta vacia en env-file; para licencia Community definir AUTOMAPPER_LICENSE_MODE=community)"; FAIL=1
  fi
  unset am_mode_line am_mode am_line am_val
  # D-05: CSP_MODE ausente o vacio = Off. Cualquier otro valor debe ser EXACTAMENTE Off, ReportOnly o Enforce (sin distinguir mayusculas):
  # un typo hace que la app NO arranque (Csp:Mode se valida al iniciar). Detectarlo aqui evita descubrirlo con la app ya reemplazada.
  csp_line=$(grep -E '^[[:space:]]*CSP_MODE=' "$DP_ENV_FILE" | tail -n1 || true)
  csp_val=${csp_line#*=}
  csp_val=$(printf '%s' "$csp_val" | tr -d '\r' | sed -E "s/^[[:space:]]+//; s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/")
  csp_low=$(printf '%s' "$csp_val" | tr 'A-Z' 'a-z')
  if [[ -z "$csp_val" ]]; then
    log INFO "OK   CSP_MODE ausente o vacio (CSP apagada: Off)"
  elif [[ "$csp_low" == "off" || "$csp_low" == "reportonly" || "$csp_low" == "enforce" ]]; then
    log INFO "OK   CSP_MODE=$csp_val"
    [[ "$csp_low" == "enforce" ]] && log WARN "CSP_MODE=Enforce: confirmar que se cumplio docs/csp-enforce-activacion.md (observacion en ReportOnly y GO firmado)"
  else
    log ERROR "FAIL CSP_MODE='$csp_val' invalido: use Off, ReportOnly o Enforce (la app no arrancaria)"; FAIL=1
  fi
  unset csp_line csp_val csp_low
  # P-02 / P6: FISCAL_CRITERIO_V2_DESDE ausente o vacio = V1. Si se define debe ser un instante ISO-8601 con zona (Z o +hh:mm): un valor
  # invalido impide que la app arranque (Fiscal:CriterioV2Desde se valida al iniciar). Detectarlo aqui evita descubrirlo con la app reemplazada.
  fv2_line=$(grep -E '^[[:space:]]*FISCAL_CRITERIO_V2_DESDE=' "$DP_ENV_FILE" | tail -n1 || true)
  fv2_val=${fv2_line#*=}
  fv2_val=$(printf '%s' "$fv2_val" | tr -d '\r' | sed -E "s/^[[:space:]]+//; s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/")
  if [[ -z "$fv2_val" ]]; then
    log INFO "OK   FISCAL_CRITERIO_V2_DESDE ausente o vacio (rige CriterioFiscal V1)"
  elif valid_fiscal_v2_desde "$fv2_val"; then
    log INFO "OK   FISCAL_CRITERIO_V2_DESDE=$fv2_val (CriterioFiscal V2 en el proceso que arranque desde ese instante; V1 antes)"
    log WARN "FISCAL_CRITERIO_V2_DESDE definido: confirmar que es la fecha real de puesta en marcha y que no se quitara luego (docs/p02-procedimiento-activacion.md)"
  else
    log ERROR "FAIL FISCAL_CRITERIO_V2_DESDE='$fv2_val' invalido: use un instante ISO-8601 con zona, p. ej. 2026-12-01T03:00:00Z (la app no arrancaria)"; FAIL=1
  fi
  unset fv2_line fv2_val
  # --- configuracion de una instalacion real (Ruta N). DP_LABORATORIO=1 declara una pila sintetica de prueba: rebaja a WARN solo el correo
  # reservado, la edicion Developer y los permisos; el resto sigue fallando. Las instalaciones reales nunca lo definen.
  pf_val() { # valor de una clave del env-file sin espacios ni comillas envolventes; ausente = vacio (siempre exit 0: set -e/pipefail)
    { grep -E "^[[:space:]]*$1=" "$DP_ENV_FILE" || true; } | tail -n1 | cut -d= -f2- | tr -d '\r' | sed -E "s/^[[:space:]]+//; s/[[:space:]]+$//; s/^(['\"])(.*)\1$/\2/"
  }
  pf_lab() { # pf_lab "descripcion": FAIL en una instalacion real, WARN en un laboratorio declarado
    if [[ "${DP_LABORATORIO:-0}" == 1 ]]; then log WARN "laboratorio declarado (DP_LABORATORIO=1): $1"; else log ERROR "FAIL $1"; FAIL=1; fi
  }
  [[ "${DP_LABORATORIO:-0}" == 1 ]] && log WARN "DP_LABORATORIO=1: pila sintetica de prueba; una instalacion real NO lo define"
  adm_mail=$(pf_val ADMIN_EMAIL | tr 'A-Z' 'a-z')
  # Dominios reservados para documentacion y pruebas (RFC 2606 / RFC 6761): el correo de ejemplo de .env.example no es el del responsable.
  if [[ "$adm_mail" =~ @([^@]+\.)?(example\.(com|net|org)|example|invalid|test|localhost)$ ]]; then
    pf_lab "ADMIN_EMAIL usa un dominio reservado de ejemplo o de prueba: poner el correo real del responsable del ERP"
  elif [[ -n "$adm_mail" ]]; then
    log INFO "OK   ADMIN_EMAIL con un dominio real"
  fi
  # Licencia de SQL Server: Developer no se puede usar en produccion (install.sh fija Express; .env.example trae Developer para desarrollo).
  pid=$(pf_val MSSQL_PID | tr 'A-Z' 'a-z')
  if [[ "$pid" == developer ]]; then
    pf_lab "MSSQL_PID=Developer: edicion solo para desarrollo y pruebas; una instalacion real usa Express (la de install.sh) u otra licenciada"
  else
    log INFO "OK   MSSQL_PID=${pid:-<ausente: Express por defecto en docker-compose.yml>}"
  fi
  # El .env tiene todas las contrasenas: solo su dueno lo lee (install.sh lo crea con 600). Solo en Linux: en Windows o en un montaje
  # sin permisos POSIX el modo no significa lo mismo.
  if [[ "$(uname -s)" == Linux ]] && env_mode=$(stat -c %a "$DP_ENV_FILE" 2>/dev/null) && [[ "$env_mode" =~ ^[0-7]{3,4}$ ]]; then
    if (( (8#$env_mode & 8#077) != 0 )); then
      pf_lab "$DP_ENV_FILE con permisos $env_mode: grupo u otros pueden leer las contrasenas (chmod 600)"
    else
      log INFO "OK   $DP_ENV_FILE con permisos $env_mode (solo el dueno)"
    fi
  fi
  # B-1 (Database__AllowDolarizacionFase4) es SOLO para la actualizacion de una base con datos, con su procedimiento y autorizacion:
  # nunca en el .env de una instalacion (PR-16). La configuracion efectiva de Compose se revisa mas abajo.
  if grep -qiE '^[[:space:]]*(export[[:space:]]+)?[A-Za-z_]*AllowDolarizacionFase4' "$DP_ENV_FILE"; then
    log ERROR "FAIL $DP_ENV_FILE define AllowDolarizacionFase4 (B-1): solo se pasa con -e en la corrida autorizada de migrate, nunca en el .env"; FAIL=1
  else
    log INFO "OK   sin AllowDolarizacionFase4 en $DP_ENV_FILE"
  fi
  # Copia externa exigida sin destino: backup.sh fallaria en cada corrida (y el backup previo al deploy aborta el despliegue).
  if [[ "$(pf_val BACKUP_REQUIRE_OFFSITE | tr 'A-Z' 'a-z')" == true && -z "$(pf_val BACKUP_REMOTE)" ]]; then
    log ERROR "FAIL BACKUP_REQUIRE_OFFSITE=true sin BACKUP_REMOTE: configurar y probar la copia externa antes de exigirla (docs/instalacion-definitiva.md, N-13)"; FAIL=1
  else
    log INFO "OK   copia externa: exigencia coherente con el destino configurado"
  fi
  unset -f pf_val pf_lab; unset adm_mail pid env_mode
else
  log ERROR "FAIL env-file no existe: $DP_ENV_FILE"; FAIL=1
fi

# --- compose ---
check "docker disponible" command -v docker
check "docker compose v2 disponible" bash -c 'docker compose version'
if [[ -f "$DP_ENV_FILE" ]]; then
  if dc config --quiet 2>/tmp/.preflight-compose-err; then
    log INFO "OK   docker compose config valido (proyecto=$DP_PROJECT)"
  else
    log ERROR "FAIL docker compose config invalido: $(tr '\n' ' ' </tmp/.preflight-compose-err | cut -c1-300)"; FAIL=1
  fi
  rm -f /tmp/.preflight-compose-err
  # Los ajustes y simuladores de prueba (variables E2E__*: reloj comercial acotado, BCRA simulado...) son solo de las pilas descartables de QA
  # (docker-compose.ci.yml, scripts/qa/bcra-sim). Una instalacion real no los admite: falla si el env-file los declara o si la configuracion
  # efectiva de Compose los trae, o trae el servicio bcra-sim.
  if grep -qE '^[[:space:]]*(export[[:space:]]+)?E2E_' "$DP_ENV_FILE"; then
    log ERROR "FAIL $DP_ENV_FILE define variables de prueba E2E_* (ajustes y simuladores de QA): no van en una instalacion real"; FAIL=1
  else
    log INFO "OK   sin variables de prueba E2E_* en $DP_ENV_FILE"
  fi
  compose_efectivo=$(dc config 2>/dev/null || true)
  if grep -qE 'E2E__|bcra-sim' <<<"$compose_efectivo"; then
    log ERROR "FAIL la configuracion de Compose trae ajustes de prueba (E2E__*) o el simulador bcra-sim: son solo para las pilas de QA"; FAIL=1
  else
    log INFO "OK   la configuracion de Compose no trae ajustes ni simuladores de prueba"
  fi
  if grep -qi 'AllowDolarizacionFase4' <<<"$compose_efectivo"; then
    log ERROR "FAIL la configuracion de Compose trae AllowDolarizacionFase4 (B-1): solo va con -e en la corrida autorizada de migrate"; FAIL=1
  else
    log INFO "OK   la configuracion de Compose no habilita B-1 (AllowDolarizacionFase4)"
  fi
  unset compose_efectivo
fi

# --- DB disponible (si se pide, p.ej. redeploy sobre stack ya levantado) ---
if (( REQUIRE_DB_UP )); then
  if dc ps --status running --services 2>/dev/null | grep -qx db; then
    log INFO "OK   servicio db corriendo"
  else
    log ERROR "FAIL servicio db no esta corriendo (requerido con --require-db-up)"; FAIL=1
  fi
fi

# --- recuperacion incompleta (scripts/backup/recover.sh deja la marca hasta terminar bien) ---
_bd=""
[[ -f "$DP_ENV_FILE" ]] && _bd=$(grep -E '^BACKUP_DIR=' "$DP_ENV_FILE" 2>/dev/null | tail -n1 | cut -d= -f2- | tr -d "\r\"'" || true)
_bd=${_bd:-./backups}; [[ "$_bd" =~ ^(/|[A-Za-z]:[/\]) ]] || _bd="$REPO_DIR/${_bd#./}"   # relativo o ausente -> respecto del repo (igual que backup/lib.sh y Compose)
if [[ -e "$_bd/.recovery-incomplete" ]]; then
  log ERROR "FAIL hay una recuperacion INCOMPLETA ($_bd/.recovery-incomplete): desplegar ahora haria que migrate cree una base vacia. Terminar scripts/backup/recover.sh o, si se descarta, borrar la marca a mano"; FAIL=1
else
  log INFO "OK   sin recuperacion incompleta pendiente"
fi

# --- espacio libre ---
FREE_KB=$(df -Pk "$REPO_DIR" 2>/dev/null | awk 'NR==2{print $4}')
if is_uint "$FREE_KB" && (( FREE_KB > 5 * 1024 * 1024 )); then
  log INFO "OK   espacio libre suficiente (~$(( FREE_KB / 1024 / 1024 )) GiB en $REPO_DIR)"
else
  log ERROR "FAIL espacio libre insuficiente o no determinable en $REPO_DIR (se requieren >5 GiB libres)"; FAIL=1
fi

# --- deploy concurrente ---
ensure_state_dir
if [[ -d "$DP_LOCK_DIR" ]]; then
  pid=$(cat "$DP_LOCK_DIR/pid" 2>/dev/null || true)
  if [[ -n "$pid" ]] && kill -0 "$pid" 2>/dev/null; then
    log ERROR "FAIL hay un deploy/rollback en curso sobre '$DP_PROJECT' (pid $pid)"; FAIL=1
  else
    log INFO "OK   lock presente pero huerfano (se recuperara automaticamente)"
  fi
else
  log INFO "OK   sin deploy/rollback concurrente"
fi

if (( FAIL )); then
  log ERROR "=== preflight FALLO ==="
  exit $EX_USAGE
fi
log INFO "=== preflight OK ==="
exit $EX_OK
