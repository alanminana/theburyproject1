#!/usr/bin/env bash
# Circuito de permisos Vendedor -> Cajero sobre la instalacion Docker (SQL Server en contenedor). Equivale a permisos-circuito-venta.ps1
# (que es para SQL con autenticacion de Windows). Seguro por defecto: sin modo, no hace nada; preflight y verificar son solo lectura.
#
#   scripts/ops/permisos-circuito-venta.sh preflight --env-file F --project P
#   scripts/ops/permisos-circuito-venta.sh aplicar   --env-file F --project P --autorizado PERM49-<yyyyMMdd de HOY> [--conservar-invoice]
#   scripts/ops/permisos-circuito-venta.sh verificar --env-file F --project P [--conservar-invoice]
#   scripts/ops/permisos-circuito-venta.sh rollback  --env-file F --project P --autorizado PERM49-<yyyyMMdd de HOY>
#
# `aplicar` exige un respaldo full de menos de 120 minutos (scripts/backup/backup.sh full). Los permisos rigen en el siguiente
# request: no hace falta reiniciar. Codigos de salida: 0 ok | 1 uso | 2 NO-GO / diferencias (no se cambio nada) | 3 sin respaldo reciente
# shellcheck source=../deploy/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/../deploy/lib.sh"

MODO="${1:-}"; shift || true
AUTORIZADO=""; CONSERVAR=0; PROJECT_SET=0
while (( $# )); do
  case "$1" in
    --env-file) DP_ENV_FILE="${2:-}"; shift 2 ;;
    --project) DP_PROJECT="${2:-}"; PROJECT_SET=1; shift 2 ;;
    --autorizado) AUTORIZADO="${2:-}"; shift 2 ;;
    --conservar-invoice) CONSERVAR=1; shift ;;
    *) die $EX_USAGE "argumento desconocido: $1" ;;
  esac
done
case "$MODO" in preflight|aplicar|verificar|rollback) ;; *) sed -n '2,12p' "$0"; exit $EX_USAGE ;; esac
(( PROJECT_SET )) || die $EX_USAGE "falta --project"
[[ -f "$DP_ENV_FILE" ]] || die $EX_USAGE "no existe el archivo de entorno: $DP_ENV_FILE"

env_value() { sed -n "s/^$1=//p" "$DP_ENV_FILE" | tail -n1 | tr -d '\r' | sed -E "s/^\"(.*)\"$/\1/; s/^'(.*)'$/\1/"; }
DB_NAME=$(env_value MSSQL_DATABASE); DB_NAME=${DB_NAME:-TheBuryProjectDb}
[[ "$DB_NAME" =~ ^[A-Za-z_][A-Za-z0-9_]{0,127}$ ]] || die $EX_USAGE "MSSQL_DATABASE invalido"

if [[ "$MODO" == aplicar || "$MODO" == rollback ]]; then
  [[ "$AUTORIZADO" == "PERM49-$(date +%Y%m%d)" ]] || die 2 "NO-GO: se espera --autorizado PERM49-$(date +%Y%m%d)"
fi
if [[ "$MODO" == aplicar ]]; then
  reciente=$(dc exec -T db find /backups/sql -maxdepth 1 -name "${DB_NAME}_full_*.bak" -mmin -120 2>/dev/null | tr -d '\r' | head -n1)
  [[ -n "$reciente" ]] || die $EX_BACKUP "NO-GO: no hay un respaldo full de menos de 120 minutos (correr scripts/backup/backup.sh full)"
  log INFO "respaldo reciente: ${reciente##*/}"
fi

log INFO "permisos: modo=$MODO base=$DB_NAME proyecto=$DP_PROJECT"
rc=0
# La password de sa no sale del contenedor `db`.
dc exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U sa -f 65001 -y 0 -V 16 -d "$0" -v Modo="$1" Conservar="$2" -i /dev/stdin' \
  "$DB_NAME" "$MODO" "$CONSERVAR" <"$REPO_DIR/scripts/sql/permisos-circuito-venta.sql" | tr -d '\r' || rc=$?
(( rc == 0 )) || die 2 "NO-GO / DIFERENCIAS (ver el mensaje anterior)"
log INFO "permisos $MODO: OK"
