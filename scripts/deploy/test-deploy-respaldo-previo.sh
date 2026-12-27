#!/usr/bin/env bash
# H-21: el respaldo previo a la migracion falla CERRADO. Sin docker ni root: se extrae el paso 3 REAL de deploy.sh y se ejecuta con
# un `dc` simulado (la consulta a SQL Server) y un backup.sh simulado.
#   bash scripts/deploy/test-deploy-respaldo-previo.sh        (exit 0 = todo OK)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEPLOY="$HERE/deploy.sh"
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
PASS=0 FAIL=0
ok()   { PASS=$((PASS+1)); echo "PASS $1"; }
bad()  { FAIL=$((FAIL+1)); echo "FAIL $1"; }
check() { local name=$1; shift; if "$@"; then ok "$name"; else bad "$name"; fi; }

check "bash -n deploy.sh" bash -n "$DEPLOY"
check "bash -n test-deploy-respaldo-previo.sh" bash -n "${BASH_SOURCE[0]}"
# contrato estatico: ninguna consulta de la base se toma por «vacia» ante un error
check "deploy.sh no convierte un error de sqlcmd en 0 (|| echo 0)" bash -c '! grep -nE "sys\.tables.*\|\| *echo 0" "$1"' _ "$DEPLOY"

sed -n '/^# --- 3) backup pre-migracion/,/^# --- 4) migrate/p' "$DEPLOY" >"$T/paso3.sh"
check "se encontro el paso 3 de deploy.sh" grep -q 'contar_tablas_base' "$T/paso3.sh"

mkdir -p "$T/repo/scripts/backup"
cat >"$T/repo/scripts/backup/backup.sh" <<'STUB'
#!/usr/bin/env bash
echo "backup $*" >>"$BACKUP_CALLS"
exit "${FAKE_BACKUP_RC:-0}"
STUB
chmod +x "$T/repo/scripts/backup/backup.sh"
cat >"$T/stubs.sh" <<'STUB'
log() { shift; echo "$*"; }
die() { local c=$1; shift; echo "DIE: $*" >&2; exit "$c"; }
is_uint() { [[ "${1:-}" =~ ^[0-9]+$ ]]; }
EX_BACKUP=3; DP_PROJECT=t
dc() { # simula `docker compose exec -T db ... sqlcmd`
  echo "dc $*" >>"$DC_CALLS"
  case "$FAKE_SQL" in
    falla)   echo "Sqlcmd: Error: Login failed for user 'sa'." >&2; return 1 ;;
    cero)    printf '0\r\n' ;;
    tablas)  printf '12\r\n\r\n' ;;
    basura)  echo "Msg 18456, Level 14, State 1" ;;
    vacio)   : ;;
  esac
}
STUB
printf 'MSSQL_DATABASE=TheBuryProjectDb\n' >"$T/ok.env"
printf 'MSSQL_DATABASE=Base-Con-Guion\n' >"$T/malo.env"

paso3() { # paso3 MODO_SQL [BACKUP_MODE] [ENV] -> ejecuta el paso 3 real; deja rc en $RC y la salida en $T/out
  : >"$T/dc.calls"; : >"$T/backup.calls"
  ( export DC_CALLS="$T/dc.calls" BACKUP_CALLS="$T/backup.calls" FAKE_SQL=$1
    DP_ENV_FILE=${3:-$T/ok.env}; BACKUP_MODE=${2:-auto}; REPO_DIR="$T/repo"
    source "$T/stubs.sh"; source "$T/paso3.sh" ) >"$T/out" 2>&1
  RC=$?
}
backups() { grep -c '^backup full' "$T/backup.calls"; }

paso3 falla
check "la consulta falla -> aborta con exit 3 (EX_BACKUP)" test "$RC" = 3
check "la consulta falla -> no se respalda ni se sigue (ningun backup)" test "$(backups)" = 0
check "la consulta falla -> el mensaje lo explica" grep -q 'no se pudo consultar si la base' "$T/out"
paso3 cero
check "base inexistente o vacia (0) -> sigue sin respaldo (rc=0)" test "$RC" = 0 -a "$(backups)" = 0
check "base vacia -> lo informa" grep -q 'DB nueva/vacia' "$T/out"
paso3 tablas
check "base con tablas (12, con CRLF) -> respalda una vez y sigue" test "$RC" = 0 -a "$(backups)" = 1
check "base con tablas -> informa la cantidad" grep -q 'DB con 12 tablas' "$T/out"
FAKE_BACKUP_RC=1 paso3 tablas
check "base con tablas y backup que falla -> exit 3" test "$RC" = 3
paso3 basura
check "respuesta no numerica (mensaje de error con exit 0) -> exit 3 sin backup" test "$RC" = 3 -a "$(backups)" = 0
paso3 vacio
check "respuesta vacia -> exit 3 sin backup" test "$RC" = 3 -a "$(backups)" = 0
paso3 cero auto "$T/malo.env"
check "nombre de base invalido -> exit 3 sin consultar (falla cerrado)" test "$RC" = 3 -a ! -s "$T/dc.calls"
paso3 falla skip
check "--backup skip no consulta la base (sin cambios)" test "$RC" = 0 -a ! -s "$T/dc.calls"

echo
echo "respaldo previo tests: $PASS PASS, $FAIL FAIL"
(( FAIL == 0 ))
