#!/usr/bin/env bash
# Lectura de un .env con la misma sintaxis que Docker Compose (se hace `source`; no ejecuta nada).
# Comprobado contra `docker compose config` el 2026-12-18: gana la ultima aparicion de la clave; se aceptan `export`, espacios al
# inicio y alrededor del `=`; un valor sin comillas termina en un `#` precedido de espacio (`V=Developer # nota` vale `Developer`,
# `V=Developer#x` vale `Developer#x`). Un valor entre comillas simples o dobles sigue en las lineas siguientes hasta la comilla de
# cierre (lo que hay adentro NO son asignaciones), `\'` o `\"` no cierran, `\\` es una barra y lo que sigue al cierre se ignora.
# No se expanden secuencias como `\n`. Una comilla sin cerrar la rechaza Compose; aqui el valor llega hasta el final del archivo.

# dotenv_val ARCHIVO CLAVE: imprime el valor de CLAVE (sin salida si falta la clave o no se puede leer el archivo). Siempre exit 0
# (seguro con set -e/pipefail). No imprime nada mas: sirve para secretos sin exponerlos.
dotenv_val() {
  [[ -r "$1" ]] || return 0
  awk -v k="$2" -v sq="'" '
    # cierre(s): agrega a acc el contenido entre comillas hasta la comilla q de cierre; 1 si la encontro en s
    function cierre(s,   i, n, c, d) {
      n = length(s)
      for (i = 1; i <= n; i++) {
        c = substr(s, i, 1)
        if (c == "\\" && i < n) { d = substr(s, i + 1, 1); if (d == q || d == "\\") { acc = acc d; i++; continue } }
        if (c == q) return 1
        acc = acc c
      }
      return 0
    }
    { # dentro de comillas el CR de un .env con CRLF es parte del valor (como en Compose); fuera, se descarta
      if (abierta) { acc = acc "\n"; if (cierre($0)) { abierta = 0; if (mia) { val = acc; hay = 1 } }; next }
      l = $0; cr = sub(/\r$/, "", l)
      if (l ~ /^[ \t]*(#|$)/) next
      sub(/^[ \t]+/, "", l); sub(/^export[ \t]+/, "", l)
      i = index(l, "="); if (!i) next
      key = substr(l, 1, i - 1); sub(/[ \t]+$/, "", key); mia = (key == k)
      v = substr(l, i + 1); sub(/^[ \t]+/, "", v); q = substr(v, 1, 1)
      if (q == "\"" || q == sq) { acc = ""; if (cierre(substr(v, 2))) { if (mia) { val = acc; hay = 1 } } else { abierta = 1; if (cr) acc = acc "\r" }; next }
      if (!mia) next
      sub(/[ \t]+#.*$/, "", v); sub(/[ \t]+$/, "", v); val = v; hay = 1 }
    END { if (abierta && mia) { val = acc; hay = 1 }; if (hay) print val }' "$1"
}
