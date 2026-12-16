#!/usr/bin/env bash
# OP-04 - Ensayo de actualizacion de SQL Server y de sus caminos de vuelta, SOLO sobre una pila Docker DESCARTABLE.
#
#   bash scripts/qa/ensayo-actualizacion-sqlserver.sh --project <pila> --env-file <.env de la pila> --hacia <imagen@sha256:...> [--out DIR]
#
# La pila tiene que existir, estar sana y tener datos: por ejemplo la que deja `scripts/qa/p07/run-p07.sh --keep` (datos sinteticos), o
# la pila de recuperacion donde se restauro la copia del respaldo real (PR-06). La guarda rechaza cualquier proyecto que no se llame
# buryp07<6 hex> o bury-ensayo-<nombre>: nunca corre sobre la instalacion (`theburyproject`) ni sobre otra pila. Cada contenedor, volumen y
# respaldo que crea lleva el proyecto y un id aleatorio de la corrida; si el nombre ya existe, ese paso falla y nada ajeno se reutiliza ni
# se borra. Al terminar solo quita lo que creo; si se corta, quita sus contenedores y lista los volumenes que dejo. La contraseña de sa
# nunca va en los argumentos de un proceso.
#
# Hace, en este orden, con las herramientas del propio despliegue:
#   1. Estado previo con la imagen actual: version, propiedades de la base, CHECKDB, invariantes y verificacion de instalacion.
#   2. Congela escrituras (scripts/deploy/escrituras.sh), toma el respaldo previo WITH CHECKSUM y lo verifica.
#   3. Detiene db (cierre ordenado) y copia en frio el volumen de datos.
#   4. Actualiza: misma pila, mismo volumen, solo cambia la imagen de db y db-init (archivo de override; el compose no se toca).
#   5. Verifica: version nueva, mismas propiedades, CHECKDB, huella de datos identica, db-init y migrate sin cambios, app sana.
#   6. Respaldo con la imagen nueva.
#   7. Vueltas atras en contenedores aparte (la pila no se toca):
#        R1 OFICIAL     restaurar el respaldo PREVIO en la imagen anterior (Express).
#        R2 PLATAFORMA  la copia en frio del volumen con la imagen que la genero.
#        R3 EXPERIMENTAL restaurar el respaldo hecho con la imagen NUEVA en la anterior (Microsoft: no soportado).
#        R4 EXPERIMENTAL arrancar la imagen anterior sobre una copia del volumen YA actualizado.
#   Cada vuelta atras compara la huella de datos con la del congelamiento y corre CHECKDB.
#
# Salida: resumen en pantalla y resultado.json/estado-*.txt en --out. No borra la pila (la destruye quien la creo).
# Requisitos: bash, docker compose v2. En Windows, Git Bash.
set -uo pipefail
export MSYS_NO_PATHCONV=1

PROJECT=""; ENVF=""; HACIA=""; OUT=""
while [ $# -gt 0 ]; do
  case "$1" in
    --project) PROJECT="$2"; shift ;;
    --env-file) ENVF="$2"; shift ;;
    --hacia) HACIA="$2"; shift ;;
    --out) OUT="$2"; shift ;;
    *) echo "opcion desconocida: $1"; exit 2 ;;
  esac
  shift
done
[[ "$PROJECT" =~ ^(buryp07[0-9a-f]{6}|bury-ensayo-[a-z0-9-]{1,40})$ ]] || { echo "proyecto no descartable: '$PROJECT' (se acepta buryp07<6 hex> o bury-ensayo-<nombre>)"; exit 2; }
[[ -f "$ENVF" ]] || { echo "no existe el .env: $ENVF"; exit 2; }
[[ "$HACIA" =~ ^mcr\.microsoft\.com/mssql/server@sha256:[0-9a-f]{64}$ ]] || { echo "--hacia debe ser mcr.microsoft.com/mssql/server@sha256:<digest>"; exit 2; }
command -v docker >/dev/null || { echo "falta docker"; exit 2; }

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
win() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else echo "$1"; fi; }
OUT="${OUT:-$(mktemp -d)}"; mkdir -p "$OUT"
W="$(mktemp -d)"; chmod 700 "$W"
# Solo se limpia lo que esta corrida creo (y registro). Un recurso sale del registro recien cuando Docker confirma que lo borro. Si el
# ensayo se corta, los contenedores aparte se quitan pero los volumenes quedan y se listan: la copia en frio es la vuelta atras de la
# pila hasta que el ensayo termine.
CREADOS_C=(); CREADOS_V=()
al_salir() {
  local c quedan=()
  for c in "${CREADOS_C[@]}"; do docker rm -f "$c" >/dev/null 2>&1 || quedan+=("$c"); done
  ((${#quedan[@]})) && echo "  [INFO] contenedores de esta corrida que no se pudieron quitar: ${quedan[*]}"
  ((${#CREADOS_V[@]})) && echo "  [INFO] volumenes de esta corrida que quedan (borrarlos a mano cuando ya no hagan falta): ${CREADOS_V[*]}"
  rm -rf "$W"
}
trap al_salir EXIT
envv() { sed -n "s/^$1=//p" "$ENVF" | tail -n1 | tr -d '\r'; }
DB="$(envv MSSQL_DATABASE)"; DB="${DB:-TheBuryProjectDb}"
APP_PORT="$(envv APP_PORT)"
ALPINE='alpine@sha256:294b683cb724975bec92580e1e685676bd4b50bda910ddb8c51d4cabeaec77e6'
# Identificador unico de la corrida: hora + 6 hex aleatorios. Va en el nombre de cada contenedor, volumen y respaldo junto con el proyecto,
# asi dos ensayos (o restos de otro dia) nunca comparten un nombre.
RUN_ID="$(date +%H%M%S)-$(od -An -N3 -tx1 /dev/urandom | tr -d ' \n')"
SUFIJO="${PROJECT}-${RUN_ID}"

cat > "$W/override.yml" <<EOF
services:
  db:
    image: $HACIA
  db-init:
    image: $HACIA
EOF
dc()  { docker compose --progress quiet -p "$PROJECT" --env-file "$(win "$ENVF")" -f "$(win "$REPO/docker-compose.yml")" -f "$(win "$REPO/docker-compose.ci.yml")" "$@"; }
dcn() { dc -f "$(win "$W/override.yml")" "$@"; }
DBC="${PROJECT}-db-1"
DESDE="$(docker inspect -f '{{.Config.Image}}' "$DBC" 2>/dev/null)" || { echo "no existe $DBC"; exit 2; }
DESDE_ID="$(docker inspect -f '{{.Image}}' "$DBC")"
HACIA_ID="$(docker image inspect -f '{{.Id}}' "$HACIA" 2>/dev/null)" || { echo "la imagen destino no esta descargada: docker pull $HACIA"; exit 2; }
[[ "$DESDE_ID" != "$HACIA_ID" ]] || { echo "db ya corre con la imagen destino"; exit 2; }
SA="$(envv MSSQL_SA_PASSWORD)"

declare -A R=()
paso() { echo; echo "== $* =="; }
ok()   { echo "  [OK ] $*"; }
mal()  { echo "  [FALLA] $*"; FALLAS=$((FALLAS + 1)); }
FALLAS=0

# sql <contenedor> <base> <consulta>: la contraseña de sa no sale del contenedor (sqlcmd la toma de su entorno). Se conecta a 127.0.0.1 y no a
# localhost: en los contenedores de las vueltas atras (--network none) el driver ODBC 18 no resuelve "localhost" (TCP 0x2AFA) y cada intento colgaba.
sql() {
  docker exec -i "$1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S 127.0.0.1 -l 10 -U sa -f 65001 -h -1 -W -s "|" -d "$0" -Q "SET NOCOUNT ON; $1"' "$2" "$3" 2>&1 | tr -d '\r'
}
sqlf() { # sqlf <contenedor> <base> <archivo.sql>
  docker exec -i "$1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S 127.0.0.1 -l 10 -U sa -f 65001 -h -1 -W -s "|" -d "$0" -i /dev/stdin' "$2" <"$3" 2>&1 | tr -d '\r'
}
huella() { sqlf "$1" "$DB" "$REPO/scripts/sql/dolarizacion-f6-huella-datos.sql" | sed -E 's/[[:space:]]+$//' | grep '|'; }
VERSION_Q="SELECT CONCAT(CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(64)),' ',CAST(SERVERPROPERTY('ProductUpdateLevel') AS nvarchar(64)),' ',CAST(SERVERPROPERTY('Edition') AS nvarchar(128)))"
PROPS_Q="SELECT CONCAT(N'compat=',compatibility_level,N' rcsi=',CAST(is_read_committed_snapshot_on AS int),N' snapshot=',snapshot_isolation_state_desc COLLATE DATABASE_DEFAULT,N' collation=',collation_name COLLATE DATABASE_DEFAULT,N' recovery=',recovery_model_desc COLLATE DATABASE_DEFAULT,N' page_verify=',page_verify_option_desc COLLATE DATABASE_DEFAULT,N' dbversion=',CAST(DATABASEPROPERTYEX(name,'Version') AS int),N' estado=',state_desc COLLATE DATABASE_DEFAULT) FROM sys.databases WHERE name = DB_NAME()"
checkdb() { sql "$1" "$DB" "DBCC CHECKDB (N'$DB') WITH NO_INFOMSGS, ALL_ERRORMSGS; SELECT 'CHECKDB_OK'" | grep -q '^CHECKDB_OK$'; }
esperar_sql() { # esperar_sql <contenedor> <segundos>: plazo por reloj (un intento fallido puede tardar hasta el -l de sqlcmd)
  local fin=$((SECONDS + $2)); while ((SECONDS < fin)); do sql "$1" master "SELECT 'LISTO'" 2>/dev/null | grep -q '^LISTO$' && return 0; sleep 2; done; return 1
}
estado() { # estado <contenedor> <etiqueta>: version + propiedades + huella en estado-<etiqueta>.txt. Falla si alguna de las tres consultas falla
  # (sqlcmd -b sale distinto de 0 ante un error de SQL o de conexion; con pipefail el codigo llega hasta aca) o si la huella no trae filas:
  # dos salidas de error iguales no pueden pasar por un estado igual al previo.
  local v p r=0
  v="$(sql "$1" master "$VERSION_Q")" || r=1
  p="$(sql "$1" "$DB" "$PROPS_Q")" || r=1
  { echo "version: $v"; echo "base:    $p"; huella "$1" || r=1; } >"$OUT/estado-$2.txt"
  return $r
}
control_sql() { # control_sql <archivo de salida> <archivo.sql>: corre un control sobre $DBC; falla si sqlcmd falla o si no devuelve ninguna fila
  sqlf "$DBC" "$DB" "$2" >"$1" && grep -q '|' "$1"
}
nuevo_volumen() { # nuevo_volumen <nombre>: lo crea y lo registra; si ya existe falla (nunca se reutiliza ni se borra uno ajeno)
  docker volume inspect "$1" >/dev/null 2>&1 && { echo "  [FALLA] ya existe el volumen $1: no se reutiliza"; return 1; }
  docker volume create "$1" >/dev/null && CREADOS_V+=("$1")
}
quitar_volumen() { # quitar_volumen <nombre>: solo si lo creo esta corrida; si Docker no lo borra, sigue registrado y cuenta como falla
  local v resto=() r=0
  for v in "${CREADOS_V[@]}"; do
    if [[ "$v" == "$1" ]]; then docker volume rm "$1" >/dev/null && continue; mal "no se pudo borrar el volumen $1"; r=1; fi
    resto+=("$v")
  done
  CREADOS_V=("${resto[@]}"); return $r
}
contenedor_aparte() { # contenedor_aparte <nombre> <imagen> <volumen>: SQL Server suelto, sin red ni puertos, edicion Express (la de produccion)
  docker container inspect "$1" >/dev/null 2>&1 && { echo "  [FALLA] ya existe el contenedor $1: no se reutiliza"; return 1; }
  # La contraseña viaja por el entorno del proceso docker (-e sin valor), no por sus argumentos: no se ve con ps. Se registra apenas se
  # crea y antes de arrancarlo: si el arranque falla, la limpieza igual lo quita.
  MSSQL_SA_PASSWORD="$SA" docker create --name "$1" --network none -e ACCEPT_EULA=Y -e MSSQL_PID=Express -e MSSQL_SA_PASSWORD \
    --entrypoint /opt/mssql/bin/sqlservr -v "$3":/var/opt/mssql "$2" >/dev/null || return 1
  CREADOS_C+=("$1")
  docker start "$1" >/dev/null || { mal "no arranco el contenedor $1"; return 1; }
}
quitar_contenedor() { # quitar_contenedor <nombre>: solo si lo creo esta corrida; si Docker no lo quita, sigue registrado y cuenta como falla
  local c resto=() r=0
  for c in "${CREADOS_C[@]}"; do
    if [[ "$c" == "$1" ]]; then docker rm -f "$1" >/dev/null && continue; mal "no se pudo quitar el contenedor $1"; r=1; fi
    resto+=("$c")
  done
  CREADOS_C=("${resto[@]}"); return $r
}
copiar_volumen() { # copiar_volumen <origen> <destino nuevo>: en frio, conserva dueño y permisos (mssql = 10001)
  nuevo_volumen "$2" && docker run --rm -v "$1":/desde:ro -v "$2":/hacia "$ALPINE" sh -c 'cp -a /desde/. /hacia/'
}
VOL="${PROJECT}_bury-sqldata"
BAKDIR="$(envv BACKUP_DIR)/sql"

# ------------------------------------------------------------------------------------------------ 1. estado previo
paso "1. Estado previo con $DESDE"
docker inspect -f '{{.State.Health.Status}}' "$DBC" | grep -qx healthy || { echo "db no esta sana"; exit 1; }
estado "$DBC" previo || { echo "no se pudo leer el estado previo (ver $OUT/estado-previo.txt): sin linea de base no hay ensayo"; exit 1; }
R[version_previa]="$(sed -n 's/^version: //p' "$OUT/estado-previo.txt")"
R[props_previas]="$(sed -n 's/^base:    //p' "$OUT/estado-previo.txt")"
ok "version ${R[version_previa]}"; ok "base ${R[props_previas]}"
checkdb "$DBC" && ok "CHECKDB sin errores" || mal "CHECKDB con errores antes de actualizar"
control_sql "$OUT/invariantes-previo.txt" "$REPO/scripts/sql/verificar-invariantes-financieros.sql" \
  && ok "invariantes financieros leidos" || mal "invariantes financieros: la consulta fallo antes de actualizar (ver invariantes-previo.txt)"
if control_sql "$OUT/instalacion-previo.txt" "$REPO/scripts/sql/p02-verificar-instalacion.sql"; then
  grep -q "|FALLA" "$OUT/instalacion-previo.txt" && mal "p02-verificar-instalacion con FALLA antes de actualizar" || ok "p02-verificar-instalacion sin FALLA"
else
  mal "p02-verificar-instalacion: la consulta fallo antes de actualizar (ver instalacion-previo.txt)"
fi

# ------------------------------------------------------------------------------------------------ 2. congelar y respaldo previo
paso "2. Congelar escrituras y respaldo previo"
export DP_STATE_DIR="$W/estado-deploy"
# escrituras.sh es del servidor Linux: en Git Bash necesita que MSYS convierta sus rutas /d/... (el resto del guion no la quiere).
escrituras() { env -u MSYS_NO_PATHCONV bash "$REPO/scripts/deploy/escrituras.sh" "$@"; }
escrituras congelar --env-file "$ENVF" --project "$PROJECT" >"$OUT/congelar.log" 2>&1 \
  && ok "congelado: app detenida y login de la app deshabilitado" || { mal "no se pudo congelar (ver congelar.log)"; exit 1; }
PREVIO="ensayo-previo-${SUFIJO}.bak"
T0=$SECONDS
sql "$DBC" master "BACKUP DATABASE [$DB] TO DISK = N'/backups/sql/$PREVIO' WITH INIT, CHECKSUM, COPY_ONLY, STATS = 100; SELECT 'BAK_OK'" | grep -q '^BAK_OK$' \
  && sql "$DBC" master "RESTORE VERIFYONLY FROM DISK = N'/backups/sql/$PREVIO' WITH CHECKSUM; SELECT 'VERIFY_OK'" | grep -q '^VERIFY_OK$' \
  && ok "respaldo previo $PREVIO verificado ($((SECONDS - T0)) s)" || { mal "respaldo previo"; exit 1; }
CABECERA_Q="SELECT TOP 1 CONCAT(software_major_version,'.',software_minor_version,'.',software_build_version,' dbversion=',database_version) FROM msdb.dbo.backupset ORDER BY backup_set_id DESC"
R[respaldo_previo_cabecera]="$(sql "$DBC" master "$CABECERA_Q" | head -1)"

# ------------------------------------------------------------------------------------------------ 3. cierre ordenado y copia en frio
paso "3. Cierre ordenado de db y copia en frio del volumen"
dc stop -t 60 db >/dev/null && ok "db detenida" || { mal "no se detuvo db"; exit 1; }
docker logs --tail 5 "$DBC" 2>&1 | tr -d '\r' >"$OUT/cierre-db.txt"
SNAP="bury-ensayo-snap-${SUFIJO}"
T0=$SECONDS; copiar_volumen "$VOL" "$SNAP" && ok "copia en frio $SNAP ($((SECONDS - T0)) s)" || { mal "copia del volumen"; exit 1; }

# ------------------------------------------------------------------------------------------------ 4. actualizacion
paso "4. Actualizacion: db con $HACIA sobre el mismo volumen"
T0=$SECONDS
dcn up -d --no-deps --wait --wait-timeout 600 db >/dev/null 2>&1 && ok "db sana con la imagen nueva ($((SECONDS - T0)) s hasta healthy)" || { mal "db no quedo sana con la imagen nueva"; dcn logs --tail 60 db >"$OUT/db-nueva-falla.log" 2>&1; }
R[segundos_hasta_sana]=$((SECONDS - T0))
docker exec "$DBC" cat /var/opt/mssql/log/errorlog 2>/dev/null | tr -d '\r\000' | grep -i -E "upgrad|script level|recovery is complete|error" | head -60 >"$OUT/errorlog-actualizacion.txt"

# ------------------------------------------------------------------------------------------------ 5. verificacion
paso "5. Verificacion con la imagen nueva"
estado "$DBC" actualizado; ESTADO_NUEVO=$?
R[version_nueva]="$(sed -n 's/^version: //p' "$OUT/estado-actualizado.txt")"; R[props_nuevas]="$(sed -n 's/^base:    //p' "$OUT/estado-actualizado.txt")"
if ((ESTADO_NUEVO == 0)); then
  ok "version ${R[version_nueva]}"
  [[ "${R[props_nuevas]}" == "${R[props_previas]}" ]] && ok "propiedades de la base sin cambios" || mal "propiedades cambiaron: ${R[props_nuevas]}"
  cmp -s <(sed 1,2d "$OUT/estado-previo.txt") <(sed 1,2d "$OUT/estado-actualizado.txt") && ok "huella de datos identica (todas las tablas)" || mal "la huella de datos cambio"
else
  mal "no se pudo leer el estado con la imagen nueva (ver estado-actualizado.txt)"
fi
escrituras verificar --env-file "$ENVF" --project "$PROJECT" >"$OUT/verificar.log" 2>&1 \
  && ok "escrituras.sh verificar: sin escrituras desde el congelamiento" || mal "escrituras.sh verificar (ver verificar.log)"
checkdb "$DBC" && ok "CHECKDB sin errores" || mal "CHECKDB con errores despues de actualizar"
if control_sql "$OUT/invariantes-actualizado.txt" "$REPO/scripts/sql/verificar-invariantes-financieros.sql"; then
  cmp -s "$OUT/invariantes-previo.txt" "$OUT/invariantes-actualizado.txt" && ok "invariantes financieros: misma salida que antes" || mal "invariantes financieros distintos"
else
  mal "invariantes financieros: la consulta fallo despues de actualizar (ver invariantes-actualizado.txt)"
fi
escrituras descongelar --env-file "$ENVF" --project "$PROJECT" >"$OUT/descongelar.log" 2>&1 && ok "descongelado" || mal "descongelar"
dcn run --rm --no-deps db-init >"$OUT/db-init.log" 2>&1 && ok "db-init con la imagen nueva (idempotente)" || mal "db-init (ver db-init.log)"
dcn run --rm --no-deps migrate >"$OUT/migrate.log" 2>&1 && ok "migrate: termina bien" || mal "migrate (ver migrate.log)"
grep -i -q -E "Applying migration|Aplicando" "$OUT/migrate.log" && mal "migrate aplico migraciones (no deberia haber pendientes)" || ok "migrate: sin migraciones pendientes"
T0=$SECONDS
dcn up -d --no-deps --wait --wait-timeout 300 app >/dev/null 2>&1 && ok "app sana ($((SECONDS - T0)) s)" || mal "app no quedo sana"
for ruta in /health/live /health/ready /Identity/Account/Login; do
  codigo="$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$APP_PORT$ruta")"
  [[ "$codigo" == 200 ]] && ok "GET $ruta = 200" || mal "GET $ruta = $codigo"
done
if control_sql "$OUT/instalacion-actualizado.txt" "$REPO/scripts/sql/p02-verificar-instalacion.sql"; then
  grep -q "|FALLA" "$OUT/instalacion-actualizado.txt" && mal "p02-verificar-instalacion con FALLA" || ok "p02-verificar-instalacion sin FALLA"
else
  mal "p02-verificar-instalacion: la consulta fallo con la imagen nueva (ver instalacion-actualizado.txt)"
fi

# ------------------------------------------------------------------------------------------------ 6. respaldo con la imagen nueva
paso "6. Respaldo con la imagen nueva"
NUEVO="ensayo-actualizado-${SUFIJO}.bak"
sql "$DBC" master "BACKUP DATABASE [$DB] TO DISK = N'/backups/sql/$NUEVO' WITH INIT, CHECKSUM, COPY_ONLY, STATS = 100; SELECT 'BAK_OK'" | grep -q '^BAK_OK$' \
  && sql "$DBC" master "RESTORE VERIFYONLY FROM DISK = N'/backups/sql/$NUEVO' WITH CHECKSUM; SELECT 'VERIFY_OK'" | grep -q '^VERIFY_OK$' \
  && ok "respaldo $NUEVO verificado" || mal "respaldo con la imagen nueva"
R[respaldo_nuevo_cabecera]="$(sql "$DBC" master "$CABECERA_Q" | head -1)"
ok "cabeceras: previo ${R[respaldo_previo_cabecera]} / nuevo ${R[respaldo_nuevo_cabecera]}"

# ------------------------------------------------------------------------------------------------ 7. vueltas atras (contenedores aparte)
restaurar_en() { # restaurar_en <contenedor> <archivo .bak> -> 0 si restauro
  docker cp "$(win "$BAKDIR/$2")" "$1:/var/opt/mssql/data/$2" >/dev/null 2>&1 || docker cp "$BAKDIR/$2" "$1:/var/opt/mssql/data/$2" >/dev/null || return 1
  docker exec -u 0 "$1" chown mssql /var/opt/mssql/data/"$2" >/dev/null 2>&1 || true
  local mov
  mov="$(sql "$1" master "RESTORE FILELISTONLY FROM DISK = N'/var/opt/mssql/data/$2'" | awk -F'|' 'NF>2 {printf "MOVE N%s%s%s TO N%s/var/opt/mssql/data/r_%s%s, ", "\x27",$1,"\x27","\x27",$1,"\x27"}')"
  sql "$1" master "RESTORE DATABASE [$DB] FROM DISK = N'/var/opt/mssql/data/$2' WITH ${mov} CHECKSUM, RECOVERY; SELECT 'RESTORE_OK'" >"$OUT/restore-$1.txt" 2>&1
  grep -q '^RESTORE_OK$' "$OUT/restore-$1.txt"
}
comparar_con_previo() { # comparar_con_previo <contenedor> <etiqueta>
  if estado "$1" "$2"; then
    cmp -s <(sed 1,2d "$OUT/estado-previo.txt") <(sed 1,2d "$OUT/estado-$2.txt") && ok "$2: huella de datos igual a la previa" || mal "$2: huella distinta de la previa"
  else
    mal "$2: no se pudo leer el estado (ver estado-$2.txt)"
  fi
  checkdb "$1" && ok "$2: CHECKDB sin errores" || mal "$2: CHECKDB con errores"
  ok "$2: $(sed -n 's/^version: //p' "$OUT/estado-$2.txt")"
}

paso "7a. R1 OFICIAL: respaldo previo restaurado en la imagen anterior"
C="bury-ensayo-r1-${SUFIJO}"
if nuevo_volumen "$C" && contenedor_aparte "$C" "$DESDE" "$C" && esperar_sql "$C" 180 && restaurar_en "$C" "$PREVIO"; then ok "R1: restaurado"; comparar_con_previo "$C" r1; R[r1]=OK; else mal "R1: no restauro (ver restore-$C.txt)"; R[r1]=FALLA; fi
quitar_contenedor "$C"; quitar_volumen "$C"

paso "7b. R2 PLATAFORMA: copia en frio del volumen con la imagen que la genero"
C="bury-ensayo-r2-${SUFIJO}"
if contenedor_aparte "$C" "$DESDE" "$SNAP" && esperar_sql "$C" 180; then comparar_con_previo "$C" r2; R[r2]=OK; else mal "R2: no arranco"; docker logs --tail 40 "$C" >"$OUT/r2.log" 2>&1; R[r2]=FALLA; fi
quitar_contenedor "$C"

paso "7c. R3 EXPERIMENTAL: respaldo hecho con la imagen nueva, restaurado en la anterior"
C="bury-ensayo-r3-${SUFIJO}"
if nuevo_volumen "$C" && contenedor_aparte "$C" "$DESDE" "$C" && esperar_sql "$C" 180 && restaurar_en "$C" "$NUEVO"; then ok "R3: restauro (no soportado por Microsoft aunque funcione)"; comparar_con_previo "$C" r3; R[r3]=RESTAURO; else echo "  [INFO] R3: no restauro: $(grep -m1 -i 'msg' "$OUT/restore-$C.txt" | cut -c1-160)"; R[r3]=NO_RESTAURO; fi
quitar_contenedor "$C"; quitar_volumen "$C"

paso "7d. R4 EXPERIMENTAL: imagen anterior sobre una copia del volumen ya actualizado"
dc stop -t 60 app db >/dev/null
COPIA_ACT="bury-ensayo-act-${SUFIJO}"; C="bury-ensayo-r4-${SUFIJO}"
if copiar_volumen "$VOL" "$COPIA_ACT" && contenedor_aparte "$C" "$DESDE" "$COPIA_ACT" && esperar_sql "$C" 180; then
  R[r4]=ARRANCO; ok "R4: arranco (no documentado para contenedores; equivale a un downgrade de paquete)"
  docker exec "$C" cat /var/opt/mssql/log/errorlog 2>/dev/null | tr -d '\r\000' | grep -i -E "downgrad|script level|upgrad|error|is newer" | head -40 >"$OUT/errorlog-r4.txt"
  comparar_con_previo "$C" r4
else
  R[r4]=NO_ARRANCO; echo "  [INFO] R4: no arranco"; docker logs --tail 60 "$C" >"$OUT/r4.log" 2>&1
fi
quitar_contenedor "$C"; quitar_volumen "$COPIA_ACT"; quitar_volumen "$SNAP"
dcn up -d --no-deps --wait --wait-timeout 300 db app >/dev/null 2>&1 && ok "pila original otra vez arriba con la imagen nueva" || mal "la pila no volvio a levantar"

# ------------------------------------------------------------------------------------------------ resumen
{
  printf '{\n  "proyecto": "%s",\n  "desde": "%s",\n  "hacia": "%s",\n' "$PROJECT" "$DESDE" "$HACIA"
  for k in "${!R[@]}"; do printf '  "%s": "%s",\n' "$k" "${R[$k]//\"/\'}"; done
  printf '  "fallas": %d\n}\n' "$FALLAS"
} >"$OUT/resultado.json"
echo; echo "== RESUMEN: $FALLAS fallas. R1=${R[r1]} R2=${R[r2]} R3=${R[r3]} R4=${R[r4]}. Detalle en $OUT =="
exit $(( FALLAS > 0 ))
