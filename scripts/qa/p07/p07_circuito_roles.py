#!/usr/bin/env python3
"""Circuito aprobado Vendedor -> Cajero -> Gerente (si hace falta autorizar) sobre una instalacion DESCARTABLE con datos
(despues de p07_recorridos.py). Version nueva de la aplicacion. Misma guardia de destino que p07_recorridos.py.

  P07_VENDEDOR_FACTURA=si|no   si todavia tiene ventas.invoice (antes de aplicar el procedimiento de permisos) o ya no.
"""
import os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import p07_recorridos as p  # noqa: E402
from p07_recorridos import chk, denied, q1, sec, sql  # noqa: E402

VENDEDOR_FACTURA = os.environ.get("P07_VENDEDOR_FACTURA", "no") == "si"


def main():
    p.guardia_descartable(exigir_vacia=False)
    ven = p.new_session("vendedor", "Vendedor123!")
    caj = p.new_session("cajero", "Cajero123!")
    ger = p.new_session("gerente", "Gerente123!")
    cid = int(q1("select Id from Clientes where NumeroDocumento='11122233'"))
    pid = int(q1("select Id from Productos where Codigo='P07-HEL-001'"))
    caja = int(q1("select Id from Cajas where Codigo='CAJA-P07'"))
    sql("set quoted_identifier on; update Productos set StockActual = StockActual + 5 where Id=%d" % pid)

    sec("V1 Caja del cajero")
    # Cajero y vendedor deben figurar en el padron de la caja: el cajero para abrirla, el vendedor para preparar ventas en
    # la caja que abrio el cajero (AperturaParaPrepararVenta). Es un paso de configuracion previo al circuito.
    adm = p.new_session("administrador", "Admin123!")
    usuarios = [q1("select Id from AspNetUsers where UserName='%s'" % u) for u in ("cajero", "vendedor")]
    adm.submit("/Caja/Edit/%d" % caja, {"VendedoresGestionados": "true", "VendedorIds": usuarios}, action_contains="/Caja/Edit", follow=False)
    chk("V1.0", "el administrador asigna cajero y vendedor al padron de la caja",
        q1("select count(*) from CajaVendedores where CajaId=%d and IsDeleted=0" % caja) == "2")
    if q1("select count(*) from AperturasCaja where CajaId=%d and Cerrada=0" % caja) == "0":
        caj.submit("/Caja/Abrir?cajaId=%d" % caja, {"MontoInicial": "50000"}, action_contains="/Caja/Abrir", follow=False)
    chk("V1.1", "el cajero tiene la caja abierta", q1("select count(*) from AperturasCaja where CajaId=%d and Cerrada=0" % caja) == "1")

    sec("V2 Vendedor carga la venta")
    ov = {"ClienteId": str(cid), "TipoPago": "1", "Detalles[0].ProductoId": str(pid), "Detalles[0].Cantidad": "1",
          "Detalles[0].PrecioUnitario": "181500", "Detalles[0].Descuento": "0", "Detalles[0].Subtotal": "181500",
          "Subtotal": "150000", "IVA": "31500", "Total": "181500"}
    r, _ = ven.submit("/Venta/Create", ov, action_contains="/Venta/Create", follow=False)
    if not chk("V2.1", "el vendedor crea la venta", r.status == 302, "%s %s" % (r.status, r.location)):
        return
    v = int(r.location.rsplit("/", 1)[1])
    estado = lambda: q1("select Estado from Ventas where Id=%d" % v)
    pg = ven.get("/Venta/Details/%d" % v)
    r = ven.post("/Venta/Confirmar", {"id": str(v), "__RequestVerificationToken": ven.token(pg.text)}, follow=False)
    chk("V2.2", "el vendedor NO puede confirmar (la venta no cambia)", estado() == "0", "estado=%s %s" % (estado(), r.status))
    r = ven.get("/Venta/Confirmacion/%d" % v, follow=False)
    chk("V2.3", "el vendedor NO abre la pantalla de Confirmacion", denied(r), "%s %s" % (r.status, r.location))

    sec("V3 Cajero confirma y factura desde Confirmacion")
    pg = caj.get("/Venta/Confirmacion/%d" % v)
    chk("V3.1", "el cajero abre la pantalla de Confirmacion", pg.status == 200 and "/Venta/Confirmacion" in pg.url, pg.url)
    caj.submit("/Venta/Confirmacion/%d" % v, {"accionConfirmacion": "confirmar"}, action_contains="/Venta/Confirmacion", follow=False)
    chk("V3.2", "el cajero confirma la venta", estado() == "2", estado())
    r = ven.get("/Venta/Facturar/%d" % v, follow=False)
    chk("V3.3", "el vendedor %s facturar" % ("todavia PUEDE" if VENDEDOR_FACTURA else "NO puede"),
        (not denied(r)) if VENDEDOR_FACTURA else denied(r), "%s %s" % (r.status, r.location))
    caj.submit("/Venta/Details/%d" % v, {}, action_contains="/Venta/Facturar", follow=False)
    chk("V3.4", "el cajero factura: venta Facturada con factura vigente",
        estado() == "3" and q1("select count(*) from Facturas where VentaId=%d and Anulada=0" % v) == "1", estado())
    chk("V3.5", "el cobro entra a la caja", q1("select count(*) from MovimientosCaja where VentaId=%d and Tipo=0" % v) == "1")

    sec("V4 Autorizacion: credito sin referencias verificadas")
    sql("set quoted_identifier on; update ClienteReferencias set EstadoVerificacion = 1 where ClienteId=%d" % cid)
    sim = {"Productos": [{"ProductoId": pid, "Cantidad": 1}], "ClienteId": cid, "IncluirCreditoPersonal": True}
    r = ven.post_json("/api/cotizacion/guardar", {"Simulacion": sim, "OpcionSeleccionada": {"MedioPago": 5, "Plan": "3 cuotas", "CantidadCuotas": 3}, "Observaciones": "circuito roles"})
    cot = r.json["id"] if r.json else 0
    r = ven.post_json("/api/cotizacion/%d/conversion/convertir" % cot, {"UsarPrecioCotizado": True, "ConfirmarVenta": False, "Facturar": False})
    if not chk("V4.1", "el vendedor convierte la cotizacion en venta a credito", r.json and r.json.get("exitoso"), "%s %s" % (r.status, r.text[:200])):
        return
    vc = r.json["ventaId"]
    aut = lambda: sql("select EstadoAutorizacion,RequiereAutorizacion,isnull(UsuarioAutoriza,'') from Ventas where Id=%d" % vc)[0]
    antes = aut()
    if not chk("V4.2", "la venta queda pendiente de autorizacion", antes[1] == "1" and antes[2] == "", antes):
        return
    r = ven.get("/Venta/Autorizar/%d" % vc, follow=False)
    chk("V4.3", "el vendedor NO puede autorizar", denied(r) and aut() == antes, "%s %s" % (r.status, r.location))
    pg = ger.get("/Venta/Autorizar/%d" % vc)
    chk("V4.4", "el gerente abre la autorizacion", pg.status == 200 and "/Venta/Autorizar" in pg.url, pg.url)
    razones = re.findall(r'name="razones" value="(\d+)"', pg.text)
    ger.submit("/Venta/Autorizar/%d" % vc, {"motivo": "autorizacion sintetica del circuito"}, action_contains="/Venta/Autorizar", follow=False)
    chk("V4.5a", "sin marcar la razon, la excepcion no se autoriza", aut() == antes, aut())
    ger.submit("/Venta/Autorizar/%d" % vc, {"motivo": "autorizacion sintetica del circuito", "razones": razones}, action_contains="/Venta/Autorizar", follow=False)
    despues = aut()
    chk("V4.5", "el gerente autoriza: queda registrado quien autorizo", despues[2] == "gerente", despues)


if __name__ == "__main__":
    main()
    bad = [r for r in p.RESULTS if not r["ok"]]
    print("\n== RESUMEN CIRCUITO: %d comprobaciones, %d OK, %d con falla ==" % (len(p.RESULTS), len(p.RESULTS) - len(bad), len(bad)))
    for b in bad:
        print("  FALLA %s %s -> %s" % (b["id"], b["descripcion"], b["evidencia"]))
    sys.exit(1 if bad else 0)
