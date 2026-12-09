#!/usr/bin/env python3
"""Verificacion posterior al despliegue, de SOLO LECTURA (solo GET, aparte del ingreso). Solo stdlib.

Ingresa con una cuenta real y abre: todo lo que su menu ofrece, las pestanas de cada modulo y las pantallas clave de
navegacion, inventario, ventas, creditos, facturacion y caja. Se corre una vez por rol del circuito.

  python3 scripts/deploy/verificar-post-despliegue.py --base https://tbp-prov:8443 --ca raiz.crt --usuario <cuenta>

La clave se pide por teclado (o ERP_CLAVE). No acepta terminos y condiciones en nombre de nadie: si la cuenta todavia no
los acepto, se detiene. Salida 0 = sin fallas; 1 = alguna pantalla ofrecida por el menu falla o niega el acceso.
"""
import argparse, getpass, os, re, ssl, sys, urllib.parse, urllib.request
from html.parser import HTMLParser

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "qa", "p07"))
from erp_http import Erp, _NoRedirect  # noqa: E402

CLAVE = [  # (area, ruta): se informa "sin acceso" si el rol no la tiene; solo es falla un error.
    ("navegacion", "/Dashboard"),
    ("inventario", "/Catalogo"), ("inventario", "/Catalogo?tab=categorias"), ("inventario", "/MovimientoStock"),
    ("ventas", "/Venta"), ("ventas", "/Cotizacion"), ("ventas", "/Cliente"),
    ("creditos", "/Credito"),
    ("facturacion", "/Reporte/Ventas"),
    ("caja", "/Caja"),
]
ERRORES = ("An unhandled exception", "Ha ocurrido un error inesperado", "SqlException", "Invalid column name", "Invalid object name")

# Muchas pantallas atrapan la excepcion y responden 200 con la lista vacia y un aviso: eso tambien es una falla.
AVISO_DE_CARGA = re.compile(r"(?i)error al (cargar|obtener|listar|consultar)|no se pud(o|ieron) (cargar|obtener)|ocurri[oó] un error")


class _TextoVisible(HTMLParser):
    """Texto fuera de script/style/template y fuera de cualquier subarbol oculto (atributo o clase `hidden`)."""
    VACIOS = {"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"}

    def __init__(self):
        super().__init__()
        self.pila, self.partes = [], []

    def handle_starttag(self, tag, attrs):
        if tag in self.VACIOS:
            return
        a = dict(attrs)
        oculto = tag in ("script", "style", "template") or "hidden" in a or "hidden" in (a.get("class") or "").split()
        self.pila.append((tag, oculto or bool(self.pila and self.pila[-1][1])))

    def handle_endtag(self, tag):
        for i in range(len(self.pila) - 1, -1, -1):
            if self.pila[i][0] == tag:
                del self.pila[i:]
                return

    def handle_data(self, data):
        if not (self.pila and self.pila[-1][1]):
            self.partes.append(data)


def con_error_de_carga(pagina):
    if re.search(r"data-[a-z-]*error-carga", pagina):
        return True
    t = _TextoVisible()
    t.feed(pagina)
    return bool(AVISO_DE_CARGA.search(" ".join(t.partes)))


def ingresar(erp, usuario, clave):
    pg = erp.get("/Identity/Account/Login")
    f = erp.forms(pg.text)[0]
    campos = [x for x in f["fields"] if x[0] not in ("Input.UserName", "Input.Password")]
    campos += [["Input.UserName", usuario], ["Input.Password", clave]]
    r = erp.post(urllib.parse.urljoin(pg.url, f["attrs"].get("action") or pg.url), campos)
    if "Input.AceptaTerminos" in r.text:
        sys.exit("DETENIDO: la cuenta todavia no acepto los terminos. Ingrese una vez con el navegador y vuelva a correr.")
    if "Input.Password" in r.text:
        sys.exit("DETENIDO: ingreso rechazado.")


def estado(erp, ruta):
    r = erp.get(ruta)
    if "AccessDenied" in r.url or r.status == 403:
        return "SIN ACCESO", r
    if r.status != 200 or "/Account/Login" in r.url or any(e in r.text for e in ERRORES) or con_error_de_carga(r.text):
        return "FALLA %s" % r.status, r
    return "OK", r


def enlaces(html_texto, patron):
    """href internos de los bloques que coinciden con `patron` (menu principal o pestanas de modulo)."""
    out = []
    for bloque in re.findall(patron, html_texto, re.S):
        for href in re.findall(r'href="(/[^"#]*)"', bloque):
            href = href.replace("&amp;", "&")
            if href not in out and not re.search(r"(?i)logout|exportar|descargar|eliminar|delete", href):
                out.append(href)
    return out


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--base", required=True)
    a.add_argument("--usuario", required=True)
    a.add_argument("--ca", help="certificado raiz de Caddy (https con CA interna)")
    args = a.parse_args()
    erp = Erp(args.base)
    if args.ca:
        ctx = ssl.create_default_context(cafile=args.ca)
        erp.op = urllib.request.build_opener(urllib.request.HTTPSHandler(context=ctx), urllib.request.HTTPCookieProcessor(erp.jar), _NoRedirect)
    ingresar(erp, args.usuario, os.environ.get("ERP_CLAVE") or getpass.getpass("Clave de %s: " % args.usuario))

    fallas = []
    for ruta in ("/health/live", "/health/ready"):
        r = erp.get(ruta)
        print("%-10s %-13s %s" % ("OK" if r.status == 200 else "FALLA %s" % r.status, "salud", ruta))
        if r.status != 200:
            fallas.append(ruta)

    inicio = erp.get("/Dashboard")
    menu = enlaces(inicio.text, r'<nav aria-label="Menú principal".*?</nav>') or enlaces(inicio.text, r'<nav aria-label="Men[^"]*principal".*?</nav>')
    if not menu:
        fallas.append("menu")
        print("FALLA      menu          no se encontro el menu principal")
    vistas = set()
    for ruta in menu:
        e, r = estado(erp, ruta)
        vistas.add(ruta)
        print("%-10s %-13s %s" % (e, "menu", ruta))
        if e != "OK":
            fallas.append(ruta)   # el menu no debe ofrecer lo que la cuenta no puede abrir
        for sub in enlaces(r.text, r'<nav[^>]*data-modulo-tabs.*?</nav>'):
            if sub in vistas:
                continue
            vistas.add(sub)
            es, _ = estado(erp, sub)
            print("%-10s %-13s %s" % (es, "pestana", sub))
            if es != "OK":
                fallas.append(sub)
    for area, ruta in CLAVE:
        e, _ = estado(erp, ruta)
        print("%-10s %-13s %s" % (e, area, ruta))
        if e.startswith("FALLA"):
            fallas.append(ruta)

    print("\n%s: %d pantalla(s) con falla%s" % ("OK" if not fallas else "FALLA", len(fallas), (" -> " + ", ".join(fallas)) if fallas else ""))
    return 1 if fallas else 0


if __name__ == "__main__":
    sys.exit(main())
