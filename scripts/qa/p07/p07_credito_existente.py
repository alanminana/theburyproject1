#!/usr/bin/env python3
"""Credito personal en pesos sobre una instalacion DESCARTABLE que YA tiene datos (despues de p07_recorridos.py).

Sirve para probar que una version cobra un credito creado antes de migrar y otorga uno nuevo sobre el esquema migrado
(compatibilidad de la imagen anterior en un rollback, y de la nueva sobre creditos preexistentes).
Mismas variables de entorno y misma guardia de destino que p07_recorridos.py, salvo que no exige la base vacia.
"""
import base64, os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import p07_recorridos as p  # noqa: E402
from p07_recorridos import chk, dec, q1, sec, sql  # noqa: E402


def main():
    p.guardia_descartable(exigir_vacia=False)
    _, primera, _ = p.fechas_cuotas()
    adm = p.new_session("administrador", "Admin123!")
    cid = int(q1("select Id from Clientes where NumeroDocumento='11122233'"))
    pid = int(q1("select Id from Productos where Codigo='P07-HEL-001'"))
    previo = int(q1("select min(Id) from Creditos where Estado in (8,2)"))
    total = lambda: dec(q1("select isnull(sum(Monto),0) from MovimientosCaja where Tipo=0"))

    sec("C1 Caja")
    caja = int(q1("select Id from Cajas where Codigo='CAJA-P07'"))
    if q1("select count(*) from AperturasCaja where CajaId=%d and Cerrada=0" % caja) == "0":
        adm.submit("/Caja/Abrir?cajaId=%d" % caja, {"MontoInicial": "50000"}, action_contains="/Caja/Abrir", follow=False)
    apert = int(q1("select Id from AperturasCaja where CajaId=%d and Cerrada=0" % caja))
    chk("C1.1", "caja abierta para cobrar", apert > 0, apert)

    def cuota(cr, n, campos="Id,MontoPagado,Estado,MontoTotal,MontoPunitorio"):
        return sql("select %s from Cuotas where CreditoId=%d and NumeroCuota=%d" % (campos, cr, n))[0]

    def pagar(cid_cuota, monto):
        pg = adm.get("/Credito/PagarCuota/%d" % cid_cuota)
        try:
            r, _ = adm.submit("/Credito/PagarCuota/%d" % cid_cuota, {"Input.MontoIngresado": str(monto)}, action_contains="PagarCuota", follow=False)
        except IndexError:
            return pg
        return adm.get(r.location) if r.status == 302 and r.location else r

    def cobrar_y_verificar(cr, n, prefijo, parcial):
        i = int(cuota(cr, n)[0])
        monto_total = dec(cuota(cr, n)[3])
        antes = total()
        pagar(i, parcial)
        f = cuota(cr, n)
        chk(prefijo + ".1", "pago parcial de la cuota %d: queda Parcial y entra a caja" % n,
            dec(f[1]) == parcial and f[2] == "3" and abs(total() - antes - parcial) < 0.01, f)
        pagar(i, dec(monto_total - parcial))
        f = cuota(cr, n)
        chk(prefijo + ".2", "pago del resto: cuota %d Pagada y la caja recibe el total" % n,
            dec(f[1]) == monto_total and f[2] == "1" and abs(total() - antes - monto_total) < 0.01, f)

    sec("C2 Cobranza de un credito creado antes (preexistente #%d)" % previo)
    pendiente = int(q1("select min(NumeroCuota) from Cuotas where CreditoId=%d and Estado<>1" % previo))
    saldo = dec(q1("select SaldoPendiente from Creditos where Id=%d" % previo))
    cobrar_y_verificar(previo, pendiente, "C2", 10000)
    chk("C2.3", "baja el saldo de capital del credito preexistente por el capital de la cuota",
        abs(saldo - dec(q1("select SaldoPendiente from Creditos where Id=%d" % previo)) - dec(cuota(previo, pendiente, "MontoCapital")[0])) < 0.02)

    sec("C3 Cuota vencida: punitorios")
    vencida = pendiente + 1
    # Vencimiento simulado en el pasado: la version de punitorios sintetica (creada el dia del alta) debe regir desde antes.
    sql("set quoted_identifier on; update ConfiguracionesPunitorio set VigenteDesde = dateadd(day,-120,VigenteDesde) where IsDeleted=0 and VigenteDesde > dateadd(day,-60,getdate())")
    sql("set quoted_identifier on; update Cuotas set FechaVencimiento = dateadd(day,-45,cast(getdate() as date)) where CreditoId=%d and NumeroCuota=%d" % (previo, vencida))
    i = int(cuota(previo, vencida)[0])
    pantalla = adm.get("/Credito/PagarCuota/%d" % i)
    chk("C3.1", "la pantalla de cobro de la cuota vencida abre y menciona el punitorio", pantalla.status == 200 and re.search(r"(?i)punitorio", pantalla.text), pantalla.status)
    # El punitorio no se cobra solo: alguien con cobranzas.applyfine lo aplica y recien entonces integra la deuda.
    sup = p.new_session(p.ADMIN_USER, p.ADMIN_PASS)
    rv = base64.b64encode(bytes.fromhex(cuota(previo, vencida, "RowVersion")[0][2:])).decode()
    pg = sup.get("/Credito/Details/%d" % previo)
    r = sup.post("/Credito/%d/Cuotas/%d/Punitorio/Aplicar" % (previo, i),
                 {"Acciones.Aplicar.Motivo": "cuota vencida sintetica", "Acciones.Aplicar.CuotaRowVersionBase64": rv,
                  "__RequestVerificationToken": sup.token(pg.text)}, follow=False)
    importe = q1("select top 1 Importe from PunitoriosAplicados where CuotaId=%d order by Id desc" % i)
    if not chk("C3.2", "se aplica el punitorio calculado por el servidor", r.status == 200 and importe and dec(importe) > 0, "%s %s" % (r.status, r.text[:160])):
        return
    punit = dec(importe)
    antes = total()
    pagar(i, 36300)
    f = cuota(previo, vencida)
    chk("C3.3", "cobrar solo el importe de la cuota no la deja saldada (queda el punitorio)", f[2] != "1" and abs(total() - antes - 36300) < 0.01, f)
    pagar(i, punit)
    f = cuota(previo, vencida)
    chk("C3.4", "cobrando el punitorio (%.2f) la cuota queda Pagada y la caja recibe cuota mas punitorio" % punit,
        f[2] == "1" and abs(total() - antes - 36300 - punit) < 0.01, f)

    sec("C4 Credito nuevo en pesos")
    # El credito preexistente consume el cupo del cliente: se amplia el limite sintetico por la pantalla real (SuperAdmin).
    limites = {}
    for i, m in enumerate([1000000, 2000000, 4000000, 8000000, 15000000, 20000000]):
        limites["LimitesPorPuntaje[%d].LimiteMonto" % i] = str(m)
        limites["LimitesPorPuntaje[%d].Activo" % i] = "true"
    r, _ = sup.submit("/ConfiguracionPago/CreditoPersonal", limites, action_contains="/ConfiguracionPago/CreditoPersonal", follow=False)
    chk("C4.0", "SuperAdmin amplia los limites de credito sinteticos", r.status == 302, r.status)
    sim = {"Productos": [{"ProductoId": pid, "Cantidad": 1}], "ClienteId": cid, "IncluirCreditoPersonal": True}
    r = adm.post_json("/api/cotizacion/guardar", {"Simulacion": sim, "OpcionSeleccionada": {"MedioPago": 5, "Plan": "3 cuotas", "CantidadCuotas": 3}, "Observaciones": "credito sobre datos existentes"})
    cot = r.json["id"] if r.json else 0
    r = adm.post_json("/api/cotizacion/%d/conversion/convertir" % cot, {"UsarPrecioCotizado": True, "ConfirmarVenta": False, "Facturar": False})
    if not chk("C4.1", "conversion a venta de credito con credito asociado", r.json and r.json.get("exitoso") and r.json.get("creditoId"), r.text[:300]):
        return
    v, cr = r.json["ventaId"], r.json["creditoId"]
    r, _ = adm.submit("/Credito/ConfigurarVenta/%d?ventaId=%d" % (cr, v), {"FechaPrimeraCuota": primera}, action_contains="/Credito/ConfigurarVenta", follow=False)
    chk("C4.2", "plan configurado", r.status == 302, "%s %s" % (r.status, r.location))
    pg = adm.get("/ContratoVentaCredito/Preparar?ventaId=%d" % v)
    adm.post("/ContratoVentaCredito/Generar", {"ventaId": str(v), "__RequestVerificationToken": adm.token(pg.text)}, follow=False)
    pg = adm.get("/ContratoVentaCredito/Preparar?ventaId=%d" % v)
    adm.post("/Venta/Confirmar", {"id": str(v), "__RequestVerificationToken": adm.token(pg.text)}, follow=False)
    filas = sql("select NumeroCuota,MontoCapital,MontoTotal from Cuotas where CreditoId=%d order by NumeroCuota" % cr)
    c = sql("select Estado,MontoAprobado,TotalAPagar from Creditos where Id=%d" % cr)[0]
    chk("C4.3", "credito Generado con 3 cuotas; la suma de capital y de totales cierra con el credito",
        c[0] == "8" and len(filas) == 3 and abs(sum(float(x[1]) for x in filas) - float(c[1])) < 0.01 and abs(sum(float(x[2]) for x in filas) - float(c[2])) < 0.01, c)
    chk("C4.4", "venta de credito Confirmada", q1("select Estado from Ventas where Id=%d" % v) == "2")
    adm.submit("/Venta/Details/%d" % v, {}, action_contains="/Venta/Facturar", follow=False)
    chk("C4.5", "venta de credito facturada", q1("select count(*) from Facturas where VentaId=%d and Anulada=0" % v) == "1")
    cobrar_y_verificar(cr, 1, "C5", 15000)
    chk("C5.3", "Details y listado de creditos abren", adm.get("/Credito/Details/%d" % cr).status == 200 and adm.get("/Credito").status == 200)

    sec("C6 Cierre de caja")
    esperado = 50000 + dec(q1("select isnull(sum(case when Tipo=0 then Monto else -Monto end),0) from MovimientosCaja where AperturaCajaId=%d and (TipoPago is null or TipoPago=0)" % apert))
    adm.submit("/Caja/Cerrar?aperturaId=%d" % apert, {"EfectivoContado": "%.2f" % esperado}, action_contains="/Caja/Cerrar", follow=False)
    chk("C6.1", "cierre de caja sin diferencia", q1("select Cerrada from AperturasCaja where Id=%d" % apert) == "1" and dec(q1("select Diferencia from CierresCaja where AperturaCajaId=%d" % apert)) == 0, esperado)


if __name__ == "__main__":
    main()
    bad = [r for r in p.RESULTS if not r["ok"]]
    print("\n== RESUMEN CREDITO: %d comprobaciones, %d OK, %d con falla ==" % (len(p.RESULTS), len(p.RESULTS) - len(bad), len(bad)))
    for b in bad:
        print("  FALLA %s %s -> %s" % (b["id"], b["descripcion"], b["evidencia"]))
    sys.exit(1 if bad else 0)
