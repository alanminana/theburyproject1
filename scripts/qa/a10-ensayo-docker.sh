#!/usr/bin/env bash
# A10: ensayo en Docker + SQL Server 2022 con bases DESCARTABLES (proyectos Compose propios, secretos sinteticos, volumenes propios).
# No usa LocalDB, la base de desarrollo, .env real, la notebook ni produccion. Al terminar elimina contenedores y volumenes (las imagenes no).
#
# Verifica:
#   M1  145 -> 164: migrate de la imagen nueva SIN autorizacion de fase 4 falla cerrado (nada cambia); con ella aplica 19 migraciones,
#       la huella de datos se conserva y la instalacion queda DESAUTORIZADA por defecto.
#   M2  163 -> 164: idem desde el esquema de la dolarizacion sin A10 (imagen de main).
#   M3  preflight SQL de la fase 6 en cada estado (145, 163, 164) sin BLOQUEO; tras cada B-1, el migrate no deja sesiones abiertas.
#   R   rollback.sh completo contra Docker: sin operaciones en dolares (se acepta), con operaciones y destino sin etiqueta (se rechaza con
#       exit 9, la app actual sigue sana y la base no cambia) y con operaciones y destino que declara soporte (se acepta).
#
# Uso (desde WSL/Linux, raiz del repo):
#   bash scripts/qa/a10-ensayo-docker.sh --img-145 <tag> --img-163 <tag> --img-new <tag> [--keep]
#   img-145: imagen de la release con 145 migraciones (sin dolarizacion); img-163: dolarizacion sin A10; img-new: esta rama (con A10).
set -uo pipefail
cd "$(dirname "$0")/../.."
REPO="$PWD"
IMG145=""; IMG163=""; IMGNEW=""; KEEP=0
while [ $# -gt 0 ]; do case "$1" in
  --img-145) IMG145=$2; shift 2 ;; --img-163) IMG163=$2; shift 2 ;; --img-new) IMGNEW=$2; shift 2 ;; --keep) KEEP=1; shift ;;
  *) echo "argumento desconocido: $1" >&2; exit 2 ;; esac; done
[ -n "$IMG145" ] && [ -n "$IMG163" ] && [ -n "$IMGNEW" ] || { echo "faltan --img-145/--img-163/--img-new" >&2; exit 2; }
for i in "$IMG145" "$IMG163" "$IMGNEW"; do docker image inspect "$i" >/dev/null 2>&1 || { echo "imagen inexistente: $i" >&2; exit 2; }; done

TMP="$(mktemp -d)"; FAIL=0; P=""; ENVF=""
rnd() { openssl rand -base64 24 | tr -dc 'A-Za-z0-9' | cut -c1-20; }
ok()  { echo "  PASS  $*"; }
bad() { echo "  FAIL  $*"; FAIL=$((FAIL+1)); }
DB="TheBuryProjectDb"; MIG_USER="erp_mig"
DC() { docker compose --progress quiet --env-file "$ENVF" -p "$P" -f "$REPO/docker-compose.yml" "$@"; }
SQL() { DC exec -T db bash -c "SQLCMDPASSWORD=\"\$MSSQL_SA_PASSWORD\" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d $DB -I -h -1 -W -s '|' -b -Q \"SET NOCOUNT ON; $1\"" 2>&1; }
SQLF() { DC exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$0" -I -b -f 65001 -h -1 -W -s "|" -i /dev/stdin' "$DB" < "$1" 2>&1 | tr -d '\r'; }
escalar() { SQL "$1" | tr -d '[:space:]'; }
subred() { local used n; used="$(docker network ls -q | xargs -r docker network inspect --format '{{range .IPAM.Config}}{{.Subnet}} {{end}}' 2>/dev/null)"
  for _ in $(seq 1 100); do n=$((RANDOM % 200 + 20)); case " $used " in *" 172.31.$n.0/24 "*) continue ;; esac; echo "172.31.$n.0/24"; return; done; return 1; }
baja() { [ -n "$P" ] && DC down -v --remove-orphans >/dev/null 2>&1; rm -rf "$TMP/$P"; }
alta() { # alta <nombre>: proyecto nuevo, db + db-init (base vacia con sus logins)
  baja; P="bury-a10-$1-$RANDOM"; ENVF="$TMP/$P.env"; mkdir -p "$TMP/$P/backups/sql" "$TMP/$P/backups/files" "$TMP/$P/backups/logs"; chmod 777 "$TMP/$P/backups/sql"
  SA="Sa1!$(rnd)"; DBP="Ap1!$(rnd)"; MP="Mg1!$(rnd)"; ADM="Adm1!$(rnd)x"
  cat > "$ENVF" <<EOF
MSSQL_SA_PASSWORD=$SA
MSSQL_DATABASE=$DB
ERP_DB_USER=erp_app
ERP_DB_PASSWORD=$DBP
ERP_MIGRATION_USER=$MIG_USER
ERP_MIGRATION_PASSWORD=$MP
MSSQL_PID=Developer
ADMIN_EMAIL=admin-prueba@example.invalid
ADMIN_USERNAME=admin
ADMIN_PASSWORD=$ADM
ERP_DOMAIN=localhost
BURY_NET_SUBNET=$(subred)
BACKUP_DIR=$TMP/$P/backups
CSP_MODE=Off
AUTOMAPPER_LICENSE_MODE=community
EOF
  ERP_IMAGE="$IMG145" DC up -d db >/dev/null 2>&1 && ERP_IMAGE="$IMG145" DC run --rm -T db-init >/dev/null 2>&1
}
migrar() { # migrar <imagen> [--fase4] -> rc de migrate
  local img=$1 extra=()
  [ "${2:-}" = "--fase4" ] && extra=(-e Database__AllowDolarizacionFase4=true)
  ERP_IMAGE="$img" DC run --rm -T "${extra[@]}" migrate 2>&1 | tail -4 | sed 's/^/        /'
  return "${PIPESTATUS[0]}"
}
n_hist() { escalar "SELECT COUNT(*) FROM __EFMigrationsHistory"; }
huella_hash() { SQLF scripts/sql/dolarizacion-f6-huella-datos.sql | grep -vE '^(TOTAL|__EFMigrationsHistory\|)' | sort | sha256sum | cut -c1-16; }
# Sesiones ajenas con el mismo criterio que el control «Sesiones activas» del preflight: login|estado|transacciones|programa|equipo.
sesiones_ajenas() { SQL "SELECT CONCAT(s.login_name,'|',s.status,'|',s.open_transaction_count,'|',s.program_name,'|',s.host_name) FROM sys.dm_exec_sessions s WHERE s.is_user_process = 1 AND s.session_id <> @@SPID AND (s.database_id = DB_ID() OR EXISTS (SELECT 1 FROM sys.dm_tran_locks l WHERE l.request_session_id = s.session_id AND l.resource_database_id = DB_ID()) OR EXISTS (SELECT 1 FROM sys.dm_tran_session_transactions st JOIN sys.dm_tran_database_transactions dt ON dt.transaction_id = st.transaction_id WHERE st.session_id = s.session_id AND dt.database_id = DB_ID()))" | tr -d '\r'; }
preflight() { # preflight <estado>: RESULTADO GO, sin BLOQUEO.
  # Solo se reintenta (procedimiento de la fase 6, paso 6) si el unico BLOQUEO son sesiones ajenas y todas son del login de migraciones,
  # inactivas y sin transaccion abierta: un migrate que termina. Como mucho 60 s: una sesion huerfana no se va esperando (se vio pasar los
  # 4 minutos, L1); cualquier otro bloqueo o sesion falla en el acto.
  local out ses t0=$SECONDS t r=0
  while :; do
    out="$(SQLF scripts/sql/dolarizacion-f6-preflight.sql)"; ses=""
    echo "$out" | grep -q '^BLOQUEO' || break
    echo "$out" | grep '^BLOQUEO' | grep -qvE '^BLOQUEO\|Sesiones activas\|[0-9]+ sesion\(es\) ajena\(s\)' && break
    ses="$(sesiones_ajenas)"
    [ -n "$ses" ] && echo "$ses" | grep -qv "^$MIG_USER|sleeping|0|" && break
    [ $((SECONDS - t0)) -ge 60 ] && break
    sleep 5; r=$((r + 1))
  done
  t=$((SECONDS - t0))
  echo "$out" | grep -E "Historial de migraciones" | sed 's/^/        /'
  if echo "$out" | grep -q '^BLOQUEO' || ! echo "$out" | grep -q '^RESULTADO: GO'; then
    bad "preflight $1: NO-GO tras $r reintentos ($t s)"; echo "$out" | grep -E '^(BLOQUEO|RESULTADO|Msg )' | sed 's/^/        /'
    [ -n "$ses" ] && echo "$ses" | sed 's/^/        sesion ajena: /'
  else ok "preflight SQL fase 6 en $1: GO, sin BLOQUEO ($r reintentos)"; fi
}
# Terminado el contenedor, no queda ninguna sesion del login de migraciones (su cadena va sin MARS en docker-compose.yml, ver L1).
cierre_migrate() { local n i
  for i in $(seq 0 10); do n="$(escalar "SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND login_name = '$MIG_USER'")"; [ "$n" = "0" ] && break; sleep 1; done
  if [ "$n" = "0" ]; then ok "$1: el migrate no dejo sesiones abiertas (${i} s)"
  else bad "$1: quedan $n sesion(es) del login de migraciones tras terminar el migrate"
    SQL "SELECT CONCAT(login_name,'|',status,'|',program_name,'|',host_name) FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND login_name = '$MIG_USER'" | tr -d '\r' | sed 's/^/        sesion: /'; fi
}
IMGSOP=""
trap 'baja; [ -n "$IMGSOP" ] && docker rmi "$IMGSOP" >/dev/null 2>&1; if [ "$KEEP" = 0 ]; then rm -rf "$TMP"; fi; echo "limpieza hecha"' EXIT

verificar_desautorizada() {
  local a; a="$(escalar "SELECT CAST(InstalacionDolaresAutorizada AS int) FROM ConfiguracionesMoneda")"
  local c; c="$(escalar "SELECT COUNT(*) FROM ConfiguracionesMoneda WHERE InstalacionDolaresCambiadaPor IS NOT NULL OR InstalacionDolaresCambiadaUtc IS NOT NULL OR InstalacionDolaresPrimeraAutorizacionUtc IS NOT NULL")"
  local m; m="$(escalar "SELECT CAST(Modo AS int) FROM ConfiguracionesMoneda")"
  [ "$a" = "0" ] && ok "InstalacionDolaresAutorizada = 0 (desautorizada) tras migrar" || bad "InstalacionDolaresAutorizada = '$a' (esperado 0)"
  [ "$c" = "0" ] && ok "sin autor, fecha ni primera autorizacion registrados" || bad "campos de autorizacion con valores: $c"
  [ "$m" = "0" ] && ok "modo de precios = pesos (0): comportamiento en pesos intacto" || bad "Modo = '$m' (esperado 0)"
  local cols; cols="$(escalar "SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('ConfiguracionesMoneda') AND name LIKE 'InstalacionDolares%'")"
  [ "$cols" = "4" ] && ok "las 4 columnas de A10 existen" || bad "columnas A10 = $cols (esperado 4)"
}

# =============================================================================================================================== M1
echo "== M1: 145 -> 164 (imagen release 145: $IMG145; nueva: $IMGNEW)"
alta m1 || { bad "no se pudo levantar db/db-init"; exit 1; }
migrar "$IMG145" && ok "migrate con la imagen de 145 termina en 0" || bad "migrate con la imagen de 145 falla"
N145="$(n_hist)"; echo "        migraciones en la base: $N145"
preflight "145"
H0="$(huella_hash)"
echo "  -- imagen nueva SIN autorizacion de la fase 4 (debe fallar cerrada)"
migrar "$IMGNEW"; RC=$?
[ "$RC" != "0" ] && ok "sin autorizacion: migrate rechaza (rc=$RC)" || bad "sin autorizacion: migrate NO rechazo"
[ "$(n_hist)" = "$N145" ] && ok "sin autorizacion: el historial no cambio ($N145)" || bad "sin autorizacion: el historial cambio"
[ "$(huella_hash)" = "$H0" ] && ok "sin autorizacion: la huella de datos no cambio" || bad "sin autorizacion: la huella cambio"
echo "  -- imagen nueva CON autorizacion de la fase 4"
migrar "$IMGNEW" --fase4 && ok "B-1 145 -> 164 termina en 0" || bad "B-1 145 -> 164 falla"
cierre_migrate "B-1 145 -> 164"
N164="$(n_hist)"; echo "        migraciones en la base: $N164"
[ "$N164" = "$((N145 + 19))" ] && ok "se aplicaron 19 migraciones ($N145 -> $N164)" || bad "esperado $((N145 + 19)), hay $N164"
[ "$(escalar "SELECT COUNT(*) FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Moneda_A10_AutorizacionInstalacionDolares'")" = "1" ] && ok "la migracion A10 figura en el historial" || bad "falta la migracion A10"
verificar_desautorizada
preflight "164"
migrar "$IMGNEW" && ok "migrate repetido: 0 pendientes, rc 0" || bad "migrate repetido falla"
[ "$(n_hist)" = "$N164" ] && ok "migrate repetido no agrega migraciones" || bad "migrate repetido cambio el historial"

# =============================================================================================================================== M2
echo "== M2: 163 -> 164 (imagen dolarizacion sin A10: $IMG163)"
alta m2 || { bad "no se pudo levantar db/db-init"; exit 1; }
migrar "$IMG163" --fase4 && ok "migrate con la imagen de 163 termina en 0" || bad "migrate con la imagen de 163 falla"
M163="$(n_hist)"; echo "        migraciones en la base: $M163"
[ "$M163" = "$((N145 + 18))" ] && ok "esquema 163 = 145 + 18 ($M163)" || bad "esperado $((N145 + 18)), hay $M163"
preflight "163"
H1="$(huella_hash)"
echo "  -- imagen nueva SIN autorizacion de la fase 4 (A10 es DDL de dolarizacion: debe fallar cerrada)"
migrar "$IMGNEW"; RC=$?
[ "$RC" != "0" ] && ok "sin autorizacion: migrate rechaza (rc=$RC)" || bad "sin autorizacion: migrate NO rechazo"
[ "$(n_hist)" = "$M163" ] && ok "sin autorizacion: el historial no cambio ($M163)" || bad "sin autorizacion: el historial cambio"
[ "$(huella_hash)" = "$H1" ] && ok "sin autorizacion: la huella de datos no cambio" || bad "sin autorizacion: la huella cambio"
echo "  -- imagen nueva CON autorizacion de la fase 4"
migrar "$IMGNEW" --fase4 && ok "B-1 163 -> 164 termina en 0" || bad "B-1 163 -> 164 falla"
cierre_migrate "B-1 163 -> 164"
[ "$(n_hist)" = "$((M163 + 1))" ] && ok "se aplico 1 migracion ($M163 -> $(n_hist))" || bad "esperado $((M163 + 1)), hay $(n_hist)"
verificar_desautorizada
preflight "164"

# =============================================================================================================================== R
echo "== R: rollback.sh completo contra Docker (imagen nueva -> imagen 163 sin etiqueta)"
IMGSOP="${IMGNEW%%:*}:a10-soporte-$RANDOM"; docker tag "$IMGNEW" "$IMGSOP"
LBL_NEW="$(docker image inspect --format '{{ index .Config.Labels "com.theburyproject.dolares.soporte" }}' "$IMGNEW")"
LBL_OLD="$(docker image inspect --format '{{ index .Config.Labels "com.theburyproject.dolares.soporte" }}' "$IMG163")"
[ "$LBL_NEW" = "1" ] && ok "la imagen nueva declara soporte de dolares (etiqueta=1)" || bad "la imagen nueva no declara la etiqueta ('$LBL_NEW')"
[ -z "$LBL_OLD" ] && ok "la imagen 163 NO declara la etiqueta (destino sin soporte)" || bad "la imagen 163 declara '$LBL_OLD'"

levantar_app() { ERP_IMAGE="$1" DC up -d --no-deps app >/dev/null 2>&1; local i; for i in $(seq 1 60); do
  [ "$(DC exec -T app curl -s -o /dev/null -w '%{http_code}' http://localhost:8080/health/ready 2>/dev/null)" = "200" ] && return 0; sleep 3; done; return 1; }
imagen_app() { docker inspect --format '{{.Config.Image}}' "$(DC ps -q app)" 2>/dev/null; }
RB() { ( export DP_PROJECT="$P" DP_ENV_FILE="$ENVF"; bash "$REPO/scripts/deploy/rollback.sh" --project "$P" --env-file "$ENVF" "$@" ) 2>&1 | sed 's/^/        /' | tail -${LINEAS:-14}; return "${PIPESTATUS[0]}"; }
estado_sin_ops() { SQL "UPDATE ConfiguracionesMoneda SET Modo = 0" >/dev/null; }
estado_con_ops() { SQL "UPDATE ConfiguracionesMoneda SET Modo = 1" >/dev/null; }

levantar_app "$IMGNEW" && ok "app con la imagen nueva sana (health/ready 200)" || bad "la app nueva no quedo sana"

echo "  -- R1: SIN operaciones en dolares: rollback a la imagen 163 se acepta"
estado_sin_ops
RB --to-image "$IMG163" --confirm-compatible; RC=$?
[ "$RC" = "0" ] && ok "R1: rollback aceptado (rc 0)" || bad "R1: rc=$RC (esperado 0)"
[ "$(imagen_app)" = "$IMG163" ] && ok "R1: la app corre la imagen destino ($IMG163)" || bad "R1: la app corre '$(imagen_app)'"
[ "$(DC exec -T app curl -s -o /dev/null -w '%{http_code}' http://localhost:8080/health/ready)" = "200" ] && ok "R1: health/ready 200 sobre el esquema 164" || bad "R1: la app vieja no responde sana"
[ "$(n_hist)" = "$((M163 + 1))" ] && ok "R1: la base no se toco (sigue en 164)" || bad "R1: el historial cambio"

echo "  -- R2: CON operaciones en dolares y destino SIN etiqueta: se rechaza (exit 9) y la app actual sigue sana"
levantar_app "$IMGNEW" || bad "R2: no se pudo volver a la imagen nueva"
estado_con_ops
HR="$(huella_hash)"
RB --to-image "$IMG163" --confirm-compatible; RC=$?
[ "$RC" = "9" ] && ok "R2: rollback rechazado (exit 9)" || bad "R2: rc=$RC (esperado 9)"
[ "$(imagen_app)" = "$IMGNEW" ] && ok "R2: la app sigue con la imagen actual ($IMGNEW)" || bad "R2: la app corre '$(imagen_app)'"
esperar_sana() { local i; for i in $(seq 1 40); do [ "$(DC exec -T app curl -s -o /dev/null -w '%{http_code}' http://localhost:8080/health/ready 2>/dev/null)" = "200" ] && return 0; sleep 3; done; return 1; }
esperar_sana && ok "R2: la app actual sigue sana (health/ready 200)" || bad "R2: la app actual no responde"
[ "$(huella_hash)" = "$HR" ] && ok "R2: la base no cambio" || bad "R2: la base cambio"
( export DP_PROJECT="$P" DP_ENV_FILE="$ENVF"; source "$REPO/scripts/deploy/lib.sh"; recompute_state_paths; grep "etapa=rollback-dolares" "$DP_RECORD_FILE" 2>/dev/null | tail -1 | sed 's/^/        registro: /' )

echo "  -- R3: CON operaciones en dolares y destino que DECLARA soporte: se acepta"
RB --to-image "$IMGSOP" --confirm-compatible; RC=$?
[ "$RC" = "0" ] && ok "R3: rollback aceptado hacia imagen con soporte (rc 0)" || bad "R3: rc=$RC (esperado 0)"
[ "$(imagen_app)" = "$IMGSOP" ] && ok "R3: la app corre la imagen destino" || bad "R3: la app corre '$(imagen_app)'"

echo "  -- R4: no se puede saltear la guarda con --confirm-compatible ni con banderas"
levantar_app "$IMGNEW" || true
RB --to-image "$IMG163" --confirm-compatible --force-dolares >/dev/null 2>&1; RC=$?
[ "$RC" = "1" ] && ok "R4: una bandera de salto no existe (rc 1, argumento desconocido)" || bad "R4: rc=$RC"
RB --to-image "$IMG163" --confirm-compatible >/dev/null 2>&1; RC=$?
[ "$RC" = "9" ] && ok "R4: sigue rechazado con las operaciones presentes (exit 9)" || bad "R4: rc=$RC"

echo
[ "$FAIL" = "0" ] && echo "RESULTADO: OK (migraciones y rollback verificados en Docker + SQL Server 2022)" || echo "RESULTADO: $FAIL fallo(s)"
exit $((FAIL > 0))
