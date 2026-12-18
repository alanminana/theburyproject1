#!/usr/bin/env python3
"""Cierra el credito al inicio de una instalacion NUEVA, por la MISMA pantalla que usa una persona: Clientes -> «Limites por puntaje»
(POST /Cliente/LimitesPorPuntajeGuardar, con sesion de un usuario con `clientes.managecreditlimits` y token antifalsificacion).

Aplica la decision del propietario del 2026-11-22 (docs/cierre-credito-cupos-cero-20261122.md §1): la semilla de las migraciones deja el
puntaje 0 en $200.000 y una instalacion nueva debe llevar TODOS los cupos a $0 antes de operar. No cambia ninguna regla ni ningun otro parametro
(montos financiables, punitorios y planes ya vienen cerrados). Idempotente: si ya estan en $0 no escribe. No escribe por SQL.
Despues se verifica con scripts/sql/p07-verificar-credito-cerrado.sql (exit 0) o con scripts/install/verificar-servidor.sh.

  python3 scripts/install/cerrar-credito-inicial.py --base https://<dominio>[:<puerto>] --ca caddy-root-ca.crt --resolve 127.0.0.1 \
      --env-file .env --nombre-completo "<nombre y apellido de quien instala>"

  - usuario: --user, o ADMIN_USERNAME del --env-file;
  - contrasena: ADMIN_PASSWORD del entorno, del --env-file o, si no hay, se pide por teclado (nunca se imprime). Por eso se corre ANTES
    de cambiar la contrasena inicial y de quitar ADMIN_PASSWORD del .env (docs/instalacion-definitiva.md, N-09);
  - Terminos y Condiciones: si la cuenta todavia no los acepto, se aceptan a nombre de --nombre-completo (la persona que instala y
    corre el script). Sin --nombre-completo el script se detiene: nunca acepta los Terminos a nombre de un usuario de prueba.

Solo contra una instalacion propia, con --ca (CA de Caddy) o con http://127.0.0.1:PUERTO en una pila local. Exit 0 = cerrado; otro = fallo.
"""
import argparse
import getpass
import json
import os
import socket
import ssl
import sys
import urllib.parse
import urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "qa", "p07"))
from erp_http import Erp, TerminosPendientes, _NoRedirect  # noqa: E402  (cliente HTTP con cookies, login en dos fases y formularios)


def leer_env(ruta, clave):
    """Valor de CLAVE en un .env (ultima aparicion, sin comillas envolventes); "" si no esta."""
    val = ""
    with open(ruta, encoding="utf-8") as f:
        for line in f:
            line = line.rstrip("\r\n")
            if line.startswith(clave + "="):
                val = line.split("=", 1)[1].strip()
    if len(val) >= 2 and val[0] == val[-1] and val[0] in "'\"":
        val = val[1:-1]
    return val


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", required=True)
    ap.add_argument("--ca", help="CA publica de Caddy (caddy-root-ca.crt)")
    ap.add_argument("--resolve", help="IP a la que resolver el host de --base (como curl --resolve)")
    ap.add_argument("--user", help="usuario administrador (default: ADMIN_USERNAME del --env-file)")
    ap.add_argument("--env-file", help="lee ADMIN_USERNAME y ADMIN_PASSWORD de este .env")
    ap.add_argument("--nombre-completo", help="nombre y apellido con el que se aceptan los Terminos si la cuenta no lo hizo")
    a = ap.parse_args()
    nombre = (a.nombre_completo or "").strip() or None
    if nombre is not None and len(nombre) < 3:
        sys.exit("--nombre-completo: minimo 3 caracteres (la misma regla de la pantalla de ingreso)")
    user = a.user or (leer_env(a.env_file, "ADMIN_USERNAME") if a.env_file else "")
    if not user:
        sys.exit("falta el usuario (--user o ADMIN_USERNAME en --env-file)")
    pwd = os.environ.get("ADMIN_PASSWORD", "")
    if not pwd and a.env_file:
        pwd = leer_env(a.env_file, "ADMIN_PASSWORD")
    if not pwd and sys.stdin.isatty() and sys.stderr.isatty():  # solo en una sesion interactiva (en Windows NUL tambien "es" terminal)
        pwd = getpass.getpass(f"contrasena de {user}: ")
    if not pwd:
        sys.exit("falta la contrasena (ADMIN_PASSWORD en el entorno o en --env-file, o escribirla cuando se pide)")
    u = urllib.parse.urlparse(a.base)
    if u.scheme == "https" and not a.ca:
        sys.exit("con https hace falta --ca (la CA propia de Caddy)")
    if a.resolve:
        orig = socket.getaddrinfo
        socket.getaddrinfo = lambda host, *r, **k: orig(a.resolve if host == u.hostname else host, *r, **k)
    e = Erp(a.base)
    if u.scheme == "https":
        ctx = ssl.create_default_context(cafile=a.ca)
        # misma politica de redirecciones que Erp (no seguirlas dentro del opener)
        e.op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(e.jar), urllib.request.HTTPSHandler(context=ctx), _NoRedirect)
    try:
        r = e.login(user, pwd, nombre_terminos=nombre)
    except TerminosPendientes:
        sys.exit(f"la cuenta {user} todavia no acepto los Terminos y Condiciones: repetir con --nombre-completo \"<nombre y apellido>\" "
                 "de la persona que instala (se aceptan a ese nombre), o entrar una vez por la pantalla y aceptarlos")
    if "/Login" in r.url:
        sys.exit("el login fallo (usuario o contrasena)")
    tok = e.token(e.get("/Cliente").text)
    part = e.get("/Cliente/LimitesPorPuntajePartial")
    if part.status != 200:
        sys.exit(f"no se pudo abrir «Limites por puntaje» (HTTP {part.status}): el usuario necesita clientes.managecreditlimits")
    import re
    fields, montos = [], {}
    for m in re.finditer(r'<input[^>]*name="(Items\[\d+\]\.(?:Id|Puntaje|Activo|LimiteMonto))"[^>]*value="([^"]*)"', part.text):
        fields.append([m.group(1), m.group(2)])
    for k, v in fields:
        if k.endswith(".LimiteMonto"):
            montos[k] = v
    if not montos:
        sys.exit("no se encontraron limites en la pantalla")
    distintos = {k: v for k, v in montos.items() if str(v) not in ("0", "0.00")}
    print(f"puntajes con cupo: {len(montos)}; con monto > 0: {len(distintos)}")
    if not distintos:
        print("ya estan todos en $0: nada que hacer (idempotente)")
        return 0
    body = [[k, "0" if k.endswith(".LimiteMonto") else v] for k, v in fields]
    body.append(["__RequestVerificationToken", tok or ""])
    resp = e.post("/Cliente/LimitesPorPuntajeGuardar", body, follow=False, headers={"RequestVerificationToken": tok or "", "X-Requested-With": "XMLHttpRequest"})
    try:
        j = json.loads(resp.text)
    except Exception:
        sys.exit(f"respuesta inesperada (HTTP {resp.status})")
    if not j.get("ok"):
        sys.exit("la pantalla rechazo el guardado: " + "; ".join(j.get("errores") or []))
    print("guardado por la pantalla real:", j.get("mensaje"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
