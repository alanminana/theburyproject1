#!/usr/bin/env bash
# Rollback de APLICACION (imagen), no de base de datos. NUNCA reejecuta `migrate` hacia atras ni asume compatibilidad
# automatica. Sin --confirm-compatible el script se detiene en seco (exit 9) y solo explica que hacer.
#
#   scripts/deploy/rollback.sh --to-image theburyproject/erp:<release-id-anterior> --confirm-compatible \
#       [--env-file .env] [--project theburyproject] [--health-timeout 180]
#
# Requisito previo (responsabilidad del operador, ver docs/deploy-rollback.md#3-tipos-de-cambio-de-db):
#   el esquema de la release actual debe ser categoria A (backward-compatible) respecto de --to-image.
#   Si es categoria B o C: NO usar este script. Evaluar forward-fix / migracion correctiva / restore de backup.
#
# Guarda de dolares (A10, T5): si la base ya tiene operaciones en dolares, rechaza (exit 9) volver a una imagen que no declara soporte de dolares
# (etiqueta com.theburyproject.dolares.soporte). No se puede saltear con --confirm-compatible; si no puede consultar la base, tambien rechaza.
#
# No hace: docker compose down -v, restore de base de datos, prune, eliminar la imagen reemplazada.
# Exit codes: ver scripts/deploy/lib.sh (EX_*).
# shellcheck source=lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

TO_IMAGE=""
CONFIRMED=0
HEALTH_TIMEOUT=180

while [[ $# -gt 0 ]]; do
  case "$1" in
    --to-image) TO_IMAGE="$2"; shift 2 ;;
    --env-file) DP_ENV_FILE="$2"; shift 2 ;;
    --project) DP_PROJECT="$2"; shift 2 ;;
    --confirm-compatible) CONFIRMED=1; shift ;;
    --health-timeout) HEALTH_TIMEOUT="$2"; shift 2 ;;
    -h|--help) sed -n '2,12p' "$0"; exit 0 ;;
    *) die $EX_USAGE "argumento desconocido: $1 (ver --help)" ;;
  esac
done
recompute_state_paths # --project pudo haber cambiado DP_PROJECT recien arriba; ver comentario en lib.sh
ensure_state_dir

if [[ -z "$TO_IMAGE" ]]; then
  # Sin previa registrada (primera instalacion: deploy.sh solo la escribe cuando reemplaza una imagen) no hay a que volver con este script.
  [[ -f "$DP_PREVIOUS_FILE" ]] || die $EX_USAGE "--to-image no indicado y no hay previous-image registrada para '$DP_PROJECT' (primera instalacion: no hay version anterior; antes de cargar datos se reinstala, ver docs/instalacion-definitiva.md, «Reversion»)"
  TO_IMAGE=$(cat "$DP_PREVIOUS_FILE")
  log INFO "--to-image no indicado: se usa la previa registrada: $TO_IMAGE"
fi

CURRENT_IMAGE=""
[[ -f "$DP_CURRENT_FILE" ]] && CURRENT_IMAGE=$(cat "$DP_CURRENT_FILE")
[[ -z "$CURRENT_IMAGE" ]] && CURRENT_IMAGE=$(dc ps --format '{{.Image}}' app 2>/dev/null | head -n1 || true)

log INFO "=== rollback: proyecto=$DP_PROJECT actual=${CURRENT_IMAGE:-desconocida} -> destino=$TO_IMAGE ==="

if (( ! CONFIRMED )); then
  cat <<EOF >&2
STOP: rollback no ejecutado.

Este script no puede determinar por si mismo si el esquema de base de datos aplicado por
'${CURRENT_IMAGE:-la release actual}' es compatible con la imagen destino ($TO_IMAGE).

Antes de reintentar con --confirm-compatible, verificar en docs/deploy-rollback.md
(seccion "Tipos de cambio de DB"):
  A. backward-compatible  -> rollback de imagen es seguro. Reintentar con --confirm-compatible.
  B. compatibilidad limitada -> evaluar caso a caso antes de decidir.
  C. breaking/irreversible   -> NO hacer rollback de imagen. Ver forward-fix / restore de backup.

Este script JAMAS hace 'docker compose up' con la imagen anterior sin esta confirmacion explicita.
EOF
  exit $EX_ROLLBACK_REJECTED
fi

bash "$DP_SCRIPT_DIR/preflight.sh" --image "$TO_IMAGE" --env-file "$DP_ENV_FILE" --project "$DP_PROJECT" --require-db-up \
  || die $EX_USAGE "preflight fallo, rollback no iniciado"

acquire_lock || exit $EX_BUSY
cleanup() { release_lock; }
trap cleanup EXIT
trap 'trap_interrupt' INT TERM

# A10 (T5): una imagen que no entiende dolares no puede volver a levantarse sobre una base que ya tiene operaciones en dolares. Se decide con el lock
# tomado y la app DETENIDA (nadie escribe mientras se cuenta): si se consultara antes, una operacion en dolares podria entrar entre la consulta y el
# reemplazo de la imagen. Si se rechaza, se restaura la disponibilidad de la imagen actual.
# La imagen que corre AHORA (no la del registro, que puede estar desactualizada si alguien cambio la app por fuera de deploy.sh/rollback.sh):
# es la que se restaura si la guarda rechaza.
RUNNING_IMAGE=$(docker inspect --format '{{.Config.Image}}' "$(dc ps -q app 2>/dev/null | head -n1)" 2>/dev/null || true)
log INFO "--- deteniendo app (imagen actual: ${RUNNING_IMAGE:-${CURRENT_IMAGE:-desconocida}}) ---"
dc stop -t 30 app || true

DB_NAME_ROLLBACK=$(dp_env_value MSSQL_DATABASE); DB_NAME_ROLLBACK=${DB_NAME_ROLLBACK:-TheBuryProjectDb}
if ! guarda_rollback_dolares "$TO_IMAGE" "$DB_NAME_ROLLBACK"; then
  append_release_record "resultado=RECHAZADO" "etapa=rollback-dolares" "imagen=$TO_IMAGE" "reemplazada=${CURRENT_IMAGE:-desconocida}"
  RESTORE_IMAGE=${RUNNING_IMAGE:-$CURRENT_IMAGE}
  [[ -n "$RESTORE_IMAGE" ]] && export ERP_IMAGE="$RESTORE_IMAGE"
  log WARN "restaurando la aplicacion actual (${RESTORE_IMAGE:-desconocida}) tras el rechazo"
  dc up -d --no-deps app || log ERROR "no se pudo volver a levantar la app actual: levantarla a mano (docker compose up -d app)"
  cat <<EOT >&2
STOP: rollback rechazado por la guarda de dolares. La base tiene operaciones en dolares y '$TO_IMAGE' no declara soporte (etiqueta
$DP_LABEL_DOLARES). Opciones: volver a una imagen que si la declare, corregir hacia adelante (forward-fix) o restaurar un respaldo
anterior a la primera operacion en dolares (se pierde lo posterior). Ver docs/deploy-rollback.md.
EOT
  exit $EX_ROLLBACK_REJECTED
fi

export ERP_IMAGE="$TO_IMAGE"

# El contenedor `migrate` del despliegue anterior conserva la imagen NUEVA. Si alguien lo arranca (`docker compose start`/`restart`, o los
# respaldos de versiones anteriores al hacer `start app`), vuelve a migrar la base ya restaurada. Se lo recrea con la imagen destino SIN
# ejecutarlo. Si no se puede, el rollback no sigue.
log INFO "--- alineando el contenedor migrate con la imagen destino (se crea, no se ejecuta) ---"
dc up --no-start --no-deps --force-recreate migrate || die $EX_PREREQ "no se pudo alinear el contenedor migrate con $TO_IMAGE; no se inicio el rollback"

log INFO "--- levantando app con imagen destino ($TO_IMAGE), sin re-ejecutar migrate ---"
dc up -d --no-deps app || die $EX_HEALTH "no se pudo levantar app con la imagen destino"

log INFO "--- health gate (timeout ${HEALTH_TIMEOUT}s) ---"
if ! wait_health app /health/live "$HEALTH_TIMEOUT" || ! wait_health app /health/ready "$HEALTH_TIMEOUT"; then
  log ERROR "health gate fallo tras el rollback a $TO_IMAGE"
  log ERROR "si el log de app dice ESQUEMA INCOMPATIBLE: la base tiene migraciones posteriores a la imagen; ver docs/compatibilidad-esquema.md"
  dc logs --no-color --tail 60 app | while IFS= read -r l; do log ERROR "  $l"; done
  append_release_record "resultado=FALLO" "etapa=rollback-health" "imagen=$TO_IMAGE" "reemplazada=${CURRENT_IMAGE:-desconocida}"
  die $EX_HEALTH "rollback fallo en el health gate. NO se reintenta automaticamente otra imagen; diagnosticar antes de continuar"
fi
log INFO "health gate OK"

LOGIN_CODE=$(http_code app /Identity/Account/Login)
if [[ "$LOGIN_CODE" != "200" ]]; then
  append_release_record "resultado=FALLO" "etapa=rollback-smoke" "imagen=$TO_IMAGE" "reemplazada=${CURRENT_IMAGE:-desconocida}"
  die $EX_SMOKE "rollback fallo en smoke: /Identity/Account/Login devolvio $LOGIN_CODE"
fi
log INFO "smoke OK"

echo "$TO_IMAGE" >"$DP_CURRENT_FILE"
[[ -n "$CURRENT_IMAGE" ]] && echo "$CURRENT_IMAGE" >"$DP_PREVIOUS_FILE"
append_release_record "resultado=OK" "etapa=rollback" "imagen=$TO_IMAGE" "reemplazada=${CURRENT_IMAGE:-desconocida}"
log INFO "=== rollback OK: $TO_IMAGE (proyecto=$DP_PROJECT) ==="
log WARN "recordatorio: esto es rollback de APLICACION. La base de datos NO fue tocada (no hubo restore ni downgrade de esquema)."
exit $EX_OK
