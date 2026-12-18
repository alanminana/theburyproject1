"""Pruebas de scripts/install/cerrar-credito-inicial.py contra un ERP FALSO local (solo stdlib, sin red ni base):
ingreso en dos fases, Terminos y Condiciones (nunca a nombre de un usuario de prueba), origen de la contrasena y guardado de los cupos en $0.

    python3 -m unittest discover -s scripts/install -p 'test_cerrar_credito_inicial.py'
"""
import http.server
import json
import os
import re
import subprocess
import sys
import tempfile
import threading
import unittest
import urllib.parse

AQUI = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(AQUI, "cerrar-credito-inicial.py")
USUARIO, CLAVE = "admin", "Clave.Sintetica.9x!"
TOKEN = "tok-sintetico"


class ErpFalso(http.server.BaseHTTPRequestHandler):
    """Lo minimo de las pantallas reales: Login (con el paso de Terminos), Clientes y «Limites por puntaje»."""
    estado: dict = {}  # cada prueba lo reemplaza por el suyo (subclase propia)

    def log_message(self, format, *args):  # noqa: A002  (firma de BaseHTTPRequestHandler)
        pass

    def _html(self, cuerpo, code=200, headers=None):
        b = cuerpo.encode()
        self.send_response(code)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Content-Length", str(len(b)))
        for k, v in (headers or {}).items():
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(b)

    def _redir(self, to, cookie=None):
        self.send_response(302)
        self.send_header("Location", to)
        if cookie:
            self.send_header("Set-Cookie", cookie)
        self.send_header("Content-Length", "0")
        self.end_headers()

    def _logueado(self):
        return "sesion=ok" in (self.headers.get("Cookie") or "")

    def _form_login(self):
        return ('<form method="post" action="/Identity/Account/Login">'
                f'<input name="__RequestVerificationToken" type="hidden" value="{TOKEN}">'
                '<input name="Input.UserName" value=""><input name="Input.Password" type="password"></form>')

    def _form_terminos(self):
        return ('<form method="post" action="/Identity/Account/Login">'
                f'<input name="__RequestVerificationToken" type="hidden" value="{TOKEN}">'
                '<input name="Input.UserName" type="hidden" value="admin"><input name="Input.NombreCompleto" value="">'
                '<input name="Input.AceptaTerminos" type="checkbox" value="true"></form>')

    def do_GET(self):
        p = urllib.parse.urlparse(self.path).path
        if p == "/Identity/Account/Login":
            return self._html(self._form_login())
        if not self._logueado():
            return self._redir("/Identity/Account/Login")
        if p == "/":
            return self._html("<h1>Inicio</h1>")
        if p == "/Cliente":
            return self._html(f'<form><input name="__RequestVerificationToken" type="hidden" value="{TOKEN}"></form>')
        if p == "/Cliente/LimitesPorPuntajePartial":
            filas = "".join(
                f'<input name="Items[{i}].Id" value="{i + 1}"><input name="Items[{i}].Puntaje" value="{i}">'
                f'<input name="Items[{i}].Activo" value="true"><input name="Items[{i}].LimiteMonto" value="{m}">'
                for i, m in enumerate(self.estado["montos"]))
            return self._html(f"<div>{filas}</div>")
        return self._html("no", 404)

    def do_POST(self):
        n = int(self.headers.get("Content-Length") or 0)
        campos = urllib.parse.parse_qsl(self.rfile.read(n).decode(), keep_blank_values=True)
        d = dict(campos)
        p = urllib.parse.urlparse(self.path).path
        if p == "/Identity/Account/Login":
            if "Input.NombreCompleto" in d:  # segunda fase: Terminos
                self.estado["terminos_a_nombre_de"] = d["Input.NombreCompleto"]
                self.estado["terminos_aceptados"] = d.get("Input.AceptaTerminos") == "true"
                return self._redir("/", "sesion=ok; Path=/")
            if d.get("Input.UserName") != USUARIO or d.get("Input.Password") != CLAVE:
                return self._html(self._form_login() + "<p>Usuario o contrasena incorrectos</p>")
            if not self.estado["terminos_aceptados"]:
                return self._html(self._form_terminos())
            return self._redir("/", "sesion=ok; Path=/")
        if p == "/Cliente/LimitesPorPuntajeGuardar":
            if not self._logueado() or self.headers.get("RequestVerificationToken") != TOKEN:
                return self._html('{"ok": false}', 400)
            self.estado["guardados"].append(campos)
            self.estado["montos"] = [d[k] for k in sorted(d) if k.endswith(".LimiteMonto")]
            return self._html(json.dumps({"ok": True, "mensaje": "Limites guardados"}))
        return self._html("no", 404)


class CerrarCreditoInicialTests(unittest.TestCase):
    def setUp(self):
        self.estado = {"montos": ["200000", "150000", "0"], "terminos_aceptados": False, "terminos_a_nombre_de": None, "guardados": []}
        manejador = type("H", (ErpFalso,), {"estado": self.estado})
        self.srv = http.server.ThreadingHTTPServer(("127.0.0.1", 0), manejador)
        threading.Thread(target=self.srv.serve_forever, daemon=True).start()
        self.base = f"http://127.0.0.1:{self.srv.server_address[1]}"
        self.tmp = tempfile.mkdtemp()

    def tearDown(self):
        self.srv.shutdown()
        self.srv.server_close()

    def correr(self, *args, env_extra=None):
        env = {k: v for k, v in os.environ.items() if k != "ADMIN_PASSWORD"}
        env.update(env_extra or {})
        r = subprocess.run([sys.executable, "-I", SCRIPT, "--base", self.base, *args], env=env, stdin=subprocess.DEVNULL,
                           capture_output=True, text=True, timeout=60)
        salida = r.stdout + r.stderr
        self.assertNotIn(CLAVE, salida, "el script nunca imprime la contrasena")
        return r.returncode, salida

    def env_file(self, texto):
        ruta = os.path.join(self.tmp, "instalacion.env")
        with open(ruta, "w", encoding="utf-8") as f:
            f.write(texto)
        return ruta

    def test_terminos_pendientes_sin_nombre_se_detiene_sin_aceptar_ni_guardar(self):
        rc, out = self.correr("--user", USUARIO, env_extra={"ADMIN_PASSWORD": CLAVE})
        self.assertNotEqual(rc, 0)
        self.assertIn("todavia no acepto los Terminos", out)
        self.assertIsNone(self.estado["terminos_a_nombre_de"])
        self.assertEqual(self.estado["guardados"], [])

    def test_con_nombre_acepta_a_ese_nombre_y_lleva_todos_los_cupos_a_cero(self):
        rc, out = self.correr("--user", USUARIO, "--nombre-completo", "  Ana Instaladora Sintetica ", env_extra={"ADMIN_PASSWORD": CLAVE})
        self.assertEqual(rc, 0, out)
        self.assertEqual(self.estado["terminos_a_nombre_de"], "Ana Instaladora Sintetica")
        self.assertNotIn("Usuario de prueba", self.estado["terminos_a_nombre_de"])
        self.assertEqual(len(self.estado["guardados"]), 1)
        enviado = self.estado["guardados"][0]
        self.assertTrue(all(v == "0" for k, v in enviado if k.endswith(".LimiteMonto")))
        self.assertEqual([v for k, v in enviado if k.endswith(".Id")], ["1", "2", "3"], "conserva los demas campos de cada fila")
        # segunda corrida: Terminos ya aceptados y cupos en $0 -> idempotente, no escribe
        rc2, out2 = self.correr("--user", USUARIO, env_extra={"ADMIN_PASSWORD": CLAVE})
        self.assertEqual(rc2, 0, out2)
        self.assertIn("nada que hacer", out2)
        self.assertEqual(len(self.estado["guardados"]), 1)

    def test_usuario_y_contrasena_desde_el_env_file_con_comillas(self):
        ruta = self.env_file(f'MSSQL_DATABASE=x\nADMIN_USERNAME={USUARIO}\nADMIN_PASSWORD="{CLAVE}"\n')
        rc, out = self.correr("--env-file", ruta, "--nombre-completo", "Ana Instaladora Sintetica")
        self.assertEqual(rc, 0, out)
        self.assertEqual(len(self.estado["guardados"]), 1)

    def test_sin_contrasena_ni_terminal_se_detiene(self):
        rc, out = self.correr("--user", USUARIO, "--nombre-completo", "Ana Instaladora Sintetica")
        self.assertNotEqual(rc, 0)
        self.assertIn("falta la contrasena", out)
        self.assertEqual(self.estado["guardados"], [])

    def test_contrasena_incorrecta(self):
        rc, out = self.correr("--user", USUARIO, "--nombre-completo", "Ana Instaladora Sintetica", env_extra={"ADMIN_PASSWORD": "otra"})
        self.assertNotEqual(rc, 0)
        self.assertIn("el login fallo", out)
        self.assertEqual(self.estado["guardados"], [])

    def test_nombre_demasiado_corto_se_rechaza_antes_de_conectar(self):
        rc, out = self.correr("--user", USUARIO, "--nombre-completo", "ab", env_extra={"ADMIN_PASSWORD": CLAVE})
        self.assertNotEqual(rc, 0)
        self.assertIn("minimo 3", out)
        self.assertIsNone(self.estado["terminos_a_nombre_de"])

    def test_sin_usuario_se_detiene(self):
        rc, out = self.correr("--nombre-completo", "Ana Instaladora Sintetica", env_extra={"ADMIN_PASSWORD": CLAVE})
        self.assertNotEqual(rc, 0)
        self.assertIn("falta el usuario", out)

    def test_ayuda_sin_valores_del_laboratorio(self):
        with open(SCRIPT, encoding="utf-8") as f:
            texto = f.read()
        self.assertIsNone(re.search(r"tbp-prov|prov-admin", texto), "la ayuda no usa el servidor ni la cuenta de laboratorio")


if __name__ == "__main__":
    unittest.main()
