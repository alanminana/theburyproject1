# shellcheck shell=bash
# Lectura de un .env con la misma sintaxis que Docker Compose (se hace `source`; no ejecuta nada).
# Comprobado contra `docker compose config` el 2026-12-18: gana la ultima aparicion de la clave; se aceptan `export`, espacios al
# inicio y alrededor del `=`; un valor entre comillas simples o dobles se toma sin ellas; en un valor sin comillas, un `#` precedido de
# espacio inicia un comentario (`V=Developer # nota` vale `Developer`, `V=Developer#x` vale `Developer#x`).

# dotenv_val ARCHIVO CLAVE: imprime el valor de CLAVE (sin salida si falta la clave o no se puede leer el archivo). Siempre exit 0
# (seguro con set -e/pipefail). No imprime nada mas: sirve para secretos sin exponerlos.
dotenv_val() {
  [[ -r "$1" ]] || return 0
  awk -v k="$2" -v sq="'" '
    { sub(/\r$/, ""); l = $0
      if (l ~ /^[ \t]*(#|$)/) next
      sub(/^[ \t]+/, "", l); sub(/^export[ \t]+/, "", l)
      i = index(l, "="); if (!i) next
      key = substr(l, 1, i - 1); sub(/[ \t]+$/, "", key); if (key != k) next
      v = substr(l, i + 1); sub(/^[ \t]+/, "", v); q = substr(v, 1, 1)
      if (q == "\"" || q == sq) { r = substr(v, 2); j = index(r, q); v = j ? substr(r, 1, j - 1) : r }
      else { sub(/[ \t]+#.*$/, "", v); sub(/[ \t]+$/, "", v) }
      val = v; hay = 1 }
    END { if (hay) print val }' "$1"
}
