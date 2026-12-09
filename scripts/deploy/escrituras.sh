#!/usr/bin/env bash
# Congelamiento de escrituras para la ventana de migracion: garantiza que NADA se escriba entre el respaldo definitivo y la migracion.
#
#   scripts/deploy/escrituras.sh congelar    --env-file F --project P   detiene `app`, DESHABILITA su login SQL y guarda la huella de los datos
#   scripts/deploy/escrituras.sh verificar   --env-file F --project P   falla si algo cambio desde `congelar` (correr justo antes de migrar)
#   scripts/deploy/escrituras.sh descongelar --env-file F --project P   vuelve a habilitar el login (antes de deploy.sh o rollback.sh)
#
# Con el login deshabilitado, aunque algo vuelva a arrancar `app` (reinicio del equipo, recuperacion del backup, un `up`), no puede
# conectarse ni escribir. backup.sh no reinicia una `app` que ya estaba detenida. Siguen pudiendo escribir `sa` y el usuario de
# migraciones: por eso la prueba es la huella, no el bloqueo. --project es obligatorio (no hay proyecto por defecto).
#
# Codigos de salida: 0 ok | 1 uso/config | 3 los datos cambiaron o el congelamiento no esta vigente | 10 docker/SQL fallo
# shellcheck source=lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

CMD="${1:-}"; shift || true
PROJECT_SET=0
while (( $# )); do
  case "$1" in
    --env-file) DP_ENV_FILE="${2:-}"; shift 2 ;;
    --project) DP_PROJECT="${2:-}"; PROJECT_SET=1; shift 2 ;;
    *) die $EX_USAGE "argumento desconocido: $1" ;;
  esac
done
case "$CMD" in congelar|verificar|descongelar) ;; *) sed -n '2,13p' "$0"; exit $EX_USAGE ;; esac
(( PROJECT_SET )) || die $EX_USAGE "falta --project (la instalacion se nombra siempre de forma explicita)"
[[ -f "$DP_ENV_FILE" ]] || die $EX_USAGE "no existe el archivo de entorno: $DP_ENV_FILE"
recompute_state_paths
ensure_state_dir

env_value() { sed -n "s/^$1=//p" "$DP_ENV_FILE" | tail -n1 | tr -d '\r' | sed -E "s/^\"(.*)\"$/\1/; s/^'(.*)'$/\1/"; }
DB_NAME=$(env_value MSSQL_DATABASE); DB_NAME=${DB_NAME:-TheBuryProjectDb}
APP_LOGIN=$(env_value ERP_DB_USER)
ident='^[A-Za-z_][A-Za-z0-9_]{0,127}$'
[[ "$DB_NAME" =~ $ident && "$APP_LOGIN" =~ $ident ]] || die $EX_USAGE "MSSQL_DATABASE o ERP_DB_USER ausentes o invalidos en $DP_ENV_FILE"

HUELLA="$DP_STATE_DIR/huella-congelada.txt"
HUELLA_SQL="$REPO_DIR/scripts/sql/dolarizacion-f6-huella-datos.sql"

# La password de sa no sale del contenedor `db`: sqlcmd la toma de su propio entorno.
sqlq() { # sqlq <base> <consulta>
  dc exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U sa -f 65001 -h -1 -W -d "$0" -Q "SET NOCOUNT ON; $1"' "$1" "$2" 2>&1 | tr -d '\r'
}
huella_actual() {
  local out
  out=$(dc exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U sa -f 65001 -h -1 -W -d "$0" -i /dev/stdin' "$DB_NAME" <"$HUELLA_SQL" | tr -d '\r' | sed -E 's/[[:space:]]+$//' | grep '|') || return 1
  grep -q '^TOTAL|' <<<"$out" || return 1
  printf '%s\n' "$out"
}
app_running() { [[ -n "$(dc ps -q --status running app 2>/dev/null)" ]]; }
login_disabled() { sqlq master "SELECT CAST(is_disabled AS varchar(1)) FROM sys.server_principals WHERE name = N'$APP_LOGIN'" | grep -qx 1; }

case "$CMD" in
  congelar)
    [[ ! -f "$HUELLA" ]] || die $EX_USAGE "ya hay un congelamiento ($HUELLA): usar 'verificar' o 'descongelar'"
    log INFO "deteniendo app (proyecto $DP_PROJECT)"
    dc stop -t 30 app >/dev/null || die $EX_PREREQ "no se pudo detener app"
    ! app_running || die $EX_PREREQ "app sigue corriendo"
    log INFO "deshabilitando el login de la aplicacion y cerrando sus sesiones"
    sqlq master "IF SUSER_ID(N'$APP_LOGIN') IS NULL RAISERROR(N'no existe el login de la aplicacion', 16, 1);
      ELSE BEGIN ALTER LOGIN [$APP_LOGIN] DISABLE;
        DECLARE @k nvarchar(max) = N''; SELECT @k += N'KILL ' + CAST(session_id AS nvarchar(10)) + N';' FROM sys.dm_exec_sessions WHERE login_name = N'$APP_LOGIN'; EXEC (@k); END" >/dev/null \
      || die $EX_PREREQ "no se pudo deshabilitar el login $APP_LOGIN"
    out=$(huella_actual) || { sqlq master "ALTER LOGIN [$APP_LOGIN] ENABLE" >/dev/null || true; die $EX_PREREQ "no se pudo calcular la huella (el login se volvio a habilitar)"; }
    printf '%s\n' "$out" >"$HUELLA"
    log INFO "CONGELADO. Huella: $(grep '^TOTAL|' "$HUELLA") -> $HUELLA" ;;
  verificar)
    [[ -f "$HUELLA" ]] || die $EX_BACKUP "no hay congelamiento vigente en $DP_PROJECT: correr 'congelar' antes del respaldo"
    ! app_running || die $EX_BACKUP "app esta corriendo: el congelamiento no esta vigente"
    login_disabled || die $EX_BACKUP "el login $APP_LOGIN esta habilitado: el congelamiento no esta vigente"
    out=$(huella_actual) || die $EX_PREREQ "no se pudo calcular la huella"
    if [[ "$out" != "$(cat "$HUELLA")" ]]; then
      diff <(cat "$HUELLA") <(printf '%s\n' "$out") | grep '^[<>]' | grep -v 'TOTAL|' | cut -c1-120 >&2 || true
      die $EX_BACKUP "LOS DATOS CAMBIARON desde el congelamiento: descongelar, volver a congelar y repetir el respaldo"
    fi
    log INFO "sin escrituras desde el congelamiento: $(grep '^TOTAL|' "$HUELLA")" ;;
  descongelar)
    sqlq master "ALTER LOGIN [$APP_LOGIN] ENABLE" >/dev/null || die $EX_PREREQ "no se pudo habilitar el login $APP_LOGIN"
    [[ ! -f "$HUELLA" ]] || mv -f "$HUELLA" "$HUELLA.$(date -u +%Y%m%dT%H%M%SZ)"
    log INFO "login $APP_LOGIN habilitado. app sigue detenida: la levanta deploy.sh, rollback.sh o 'docker compose up -d app'" ;;
esac
