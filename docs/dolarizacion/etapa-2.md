# Dolarización — Etapa 2: completar lo decidido

Fecha: 2026-12-16 · Rama `task/dolarizacion-etapa2` (base `ed0c618e`) · **La operatoria real en dólares sigue desactivada**: ningún criterio de
`CriteriosPendientesDolares` cambió (`Resuelto = false`) y la autorización de cada instalación sigue cerrada por defecto. Sin migraciones.

Alcance fijado por el propietario: completar solo lo que faltaba de pagos mixtos, devoluciones en la moneda pagada, contratos y pagarés en
dólares, registro de diferencias de cambio, comprobantes internos y reportes, y los defectos menores ya identificados, sin volver a pedir
decisiones comerciales. Decisiones aplicadas: las ocho del 2026-12-14 ([decisiones-pendientes.md](decisiones-pendientes.md)). La facturación
fiscal se hace fuera del ERP (ARCA); el comprobante del ERP es interno.

## Resultado por punto

| Punto | Qué faltaba | Qué quedó | Commits |
|---|---|---|---|
| 1. Pagos mixtos (decisión 4) | Un solo medio por venta (D49-04) | «Pesos y dólares billete» al confirmar una venta, en pesos o pactada en dólares: los billetes cubren una parte, sin vuelto, y el resto se cobra en pesos en la misma transacción. También en el anticipo de un crédito en dólares. En la Nueva Venta el selector de moneda de cobro no se cargaba (`moneda-cobro.js`), defecto previo ya presente en `main` | `38d1b13f`, `2bb954a3`, `270a239b` |
| 2. Devoluciones en la moneda pagada (decisión 5, VP-07) | Rechazaba devolver ventas en dólares; un crédito en dólares vigente no impedía devolver (E-05) | Lo cobrado en dólares billete se devuelve en dólares por la caja en dólares, valuado a la cotización con la que se cobró (nunca más de lo cobrado ni de lo reembolsado); el resto en pesos; la nota de crédito queda en pesos. El detalle informa cuánto se devuelve en cada moneda. Un reembolso total devuelve enteros los dólares aplicados. Un crédito en dólares vigente impide devolver, igual que en pesos | `7f854561`, `53bfe788`, `8988d17a`, `c9c88fe4`, `d22876d0` |
| 3. Contratos y pagarés en dólares (C-12, E-04) | No se emitían, y confirmar y facturar no los exigían | Contrato, pagaré y recibo en dólares por el motor documental, con la leyenda provisoria hasta que el asesor apruebe los textos y solo con el criterio abierto (laboratorio). Confirmar y facturar vuelven a exigir el contrato; en dólares, los dos documentos vigentes. Reconfigurar el crédito o cancelar el contrato o el pagaré obligan a regenerar, y la regeneración cancela lo anterior y numera de nuevo. La generación toma los mismos locks que configurar y confirmar | `5e10ae46`, `1f96e4e1`, `e594bbdf`, `be10a4c2`, `14b2ec32`, `56efa25c`, `535ea004` |
| 4. Diferencias de cambio (C-13, opción B) | Nada: la opción B (registro por cobro, reporte, CSV y vinculación manual de comprobantes) ya estaba desde la fase 4.7 | Sin cambios de cálculo. El CSV usa la hora comercial en su nombre. El reporte sigue cerrado fuera del laboratorio hasta que el contador defina el tratamiento fiscal (VP-06) | `2f5a6e91` |
| 5. Comprobantes internos y reportes | El comprobante no decía cuánto se recibió en dólares | El comprobante interno informa lo recibido en dólares billete, su cotización y su equivalente, y el Total vuelve a destacarse. Los reportes exportados llevan la hora comercial (P-1) | `1eeffda0`, `d2368f2f`, `2f5a6e91` |
| 6. Defectos menores | E-03, E-04, E-05, E-06, E-08 del informe fiscal; P-1 a P-6 de la fase 4 | E-03: el resumen por alícuota aclara que no incluye el ajuste del medio de pago (`a4c9d991`). E-04 y E-05: puntos 2 y 3. E-06: la guarda de arquitectura ve las lecturas por `venta.Credito` (`9f0e35a3`). E-08: pantalla de instalación, comentarios y documentos (`c1b0bc9c`). P-1 y P-5 (`2f5a6e91`). P-4 y P-6 ya estaban resueltos en `main`. E-02 ya estaba resuelto (P9-A, PR #412) | ver columna anterior |

## Revisión de Codex

- T1 (dinero): consulta de plan y revisión adversarial. Un hallazgo medio (el reembolso no conservaba el valor), corregido en `c9c88fe4`.
- T2 (documentos): revisión adversarial con dos hallazgos altos: un contrato en dólares se confirmaba con el pagaré cancelado, y la generación
  leía las condiciones sin locks. Los dos están corregidos en `535ea004`, con rojo verificado. La revisión del delta aprobó sin hallazgos.
- Registro: `_agent-coord/theburyproject1/reviews/20261216-0230-dolarizacion-etapa2-T1.md` y `20261216-0705-dolarizacion-etapa2-T2.md`.

## Pruebas nuevas

- Integración: `DevolucionMonedaPagadaTests`, `CobroDolaresAlConfirmarTests.PagoMixto`, `OtorgamientoDolaresTests.AnticipoMixto`,
  `OtorgamientoDolaresTests.Contrato` (incluida la regeneración con el pagaré cancelado), `MovimientoStockReferenciaResolverTests` en las dos
  modalidades, la hora comercial en los archivos exportados y el orden de scripts de las vistas con el cotizador.
- SQL Server: `[CTR-GEN-01]` (la generación del contrato espera el lock del crédito), en RCSI 0 y 1, sumada al paso de conteo exacto de
  `fin-dev-sqlserver.yml`.
- Arnés JS: `moneda-cobro-mixto.spec.js`.
- Cada corrección tuvo su rojo verificado sobre el código anterior.

## QA visual (laboratorio `TheBuryDolar_f5`, 1366 y 390 px)

Validado: el modal de la factura con la aclaración E-03, el detalle de una devolución con la parte en dólares, la moneda de cobro en la Nueva
Venta con «Pesos y dólares billete», el comprobante con la línea de dólares, el contrato y el pagaré en dólares, y el aviso de la pantalla de
instalación (E-08). Sin desbordes.

**Confirmación de contado con «Pesos y dólares billete»: VALIDADA en pantalla el 2026-12-16**, en la consolidación final (D1 del
propietario), sobre la copia sintética aislada `TheBuryConsol_mixto`, restaurada de `TheBuryDolar_f5`. El dólar se autorizó solo en esa copia,
desde la pantalla de instalación (A10); `TheBuryDolar_f5` y toda instalación real siguen sin autorizar. Ver «Aceptación de pagos mixtos» más abajo.

Corrección sobre lo que decía este punto: la pantalla Confirmación **sí se alcanza** desde la interfaz. El Detalle de la venta muestra
«Confirmar venta» a quien puede confirmar pero no editar esa venta, como el rol Cajero, en Cotización, Presupuesto y Pendiente de requisitos
(desde el 2026-12-21, no mientras falte la autorización o el plan de crédito). Quien puede editarla, como el administrador, ve «Editar» en su lugar, y por eso no apareció en la QA del laboratorio.

### Aceptación de pagos mixtos (2026-12-16)

Con el usuario sintético `cajero`, que abrió su propia caja, sobre dos ventas de contado en pesos de $ 12.114,40, preparadas por `admin` con el
asistente y cotización $ 1.590:

| Caso | Resultado |
|---|---|
| «Pesos y dólares» con US$ 5 | La pantalla muestra «US$ 5,00 = $ 7.950,00. Resto en pesos: $ 4.164,40.» |
| US$ 8 y US$ 7,62, que cubren todo el total | En pantalla, «Los dólares cubren todo el total: elegí «Dólares billete»», y el formulario no se envía. Con un POST armado a mano, el servidor rechaza con el mismo criterio. La venta no cambia y la caja queda sin movimientos |
| Sin dólares | En pantalla y en el servidor: «Ingresá los dólares billete que entrega el cliente.» |
| Confirmar, cobrar y facturar con US$ 5 | VTA-202612-000011, Facturada, factura B FA-B-202612-000006. En la caja en pesos, ingreso de $ 12.114,40 y egreso «Cambio por dólares billete» de $ 7.950; en la de dólares, ingreso de US$ 5 a $ 1.590, enlazado a ese egreso y sin vuelto |
| Confirmar sin facturar con US$ 3,50 | VTA-202612-000012, Confirmada, sin factura. En pesos, $ 12.114,40 y egreso de $ 5.565; en dólares, US$ 3,50 |
| Caja | Esperado en pesos: $ 20.713,80 (10.000 + 24.228,80 − 13.515). Dólares esperados: US$ 8,50 |
| Comprobante | «Recibido en dólares billete: US$ 5,00 a $ 1.590,00 = $ 7.950,00.» bajo el Total, con la leyenda de comprobante interno |
| Viewports | 1440, 1366, 1280, 1024, 900, 768, 390 y 360 px: sin desbordes ni errores de consola |

Dos defectos hallados y corregidos en la misma consolidación (`82e02aed`):

- El campo «Dólares que entrega el cliente» de Confirmación usaba una clase que esa pantalla no carga y quedaba sin fondo, borde ni relleno,
  con 20 px de alto. Ahora tiene el estilo de los campos de venta: 46 px de alto, 49 px en móvil.
- El aviso de éxito decía «cobrada en dólares billete (US$ X)» también en el cobro mixto. Ahora agrega «y el resto en pesos».

Después de la corrección se repitió la matriz de viewports, con capturas a 1366, 768 y 390 px, y el arnés `moneda-cobro-mixto.spec.js`
dio 4 de 4. Las ventas **pactadas en dólares** con cobro mixto no se pueden operar fuera del laboratorio (C-13 y VP-05). Esa variante la
cubren `CobroDolaresAlConfirmarTests.PagoMixto`, `OtorgamientoDolaresTests.AnticipoMixto` y el arnés («el mixto se mide contra el total
pactado»). Evidencia: `D:\git\QA-AUDITORIA\consolidacion-final-20261216\pagos-mixtos\`.

## Cerrado por alcance

- **E-01** (DEF-20), cerrado con el alcance ya definido por el propietario: el ERP es de gestión interna y la facturación fiscal se hace en
  ARCA, así que no requiere una validación del contador. En ventas V1 desde presupuesto con recargo de tarjeta, el reparto entre neto e IVA
  guardado difiere del que recalcula el comprobante interno (hasta $0,83 de IVA en 100 ventas simuladas), pero el total coincide en la venta,
  la factura interna, el comprobante y la caja. Con V2, vigente para las operaciones nuevas, neto e IVA coinciden. Las ventas V1 se conservan
  como se registraron: sus importes quedan congelados al momento de la operación y el criterio fiscal nunca es retroactivo
  ([iva-preservacion-historica.md](../iva-preservacion-historica.md)).

## Derivado a la intervención de aceptación

- **P-3** (baja): en el resumen lateral de la configuración del crédito, la tabla «Detalle por cuota» desplaza horizontalmente a 1366 px cuando
  el crédito en dólares financia gastos (cinco columnas en unos 275 px). En la fase 4.6 se mitigó quitando «US$» de cada celda. Resolverlo
  exige cambiar el layout de una pantalla cerrada. **Corregido en el cierre funcional del 2026-12-16**: con el contenedor angosto, Capital,
  Recargo y Gastos pasan a una línea bajo el total de cada cuota (ver [historial de UI-REFACTOR-STATUS](../ui/historial/UI-REFACTOR-STATUS-historial.md), «Cierre funcional
  y seguridad local — P-3»).
- La validación visual de la confirmación de contado con «Pesos y dólares billete»: **hecha el 2026-12-16** (ver «Aceptación de pagos mixtos»).

## Pendientes, sin corregir en esta etapa

- `SimularPlanVenta` con respuesta 400 (por ejemplo, si la cotización cambió desde el pacto) deja «Calculando…» y la tabla vacía.
- En las páginas de Crédito, el menú lateral marca «Clientes». **Es el diseño vigente, no un defecto**: la navegación agrupa Crédito
  dentro del módulo Clientes, con la pestaña «Créditos» (`Helpers/NavegacionModulos.cs`); se deja sin cambios (cierre funcional del
  2026-12-16).
- El comprobante puede cortar un importe negativo entre el signo y el número. **Corregido en el cierre funcional del 2026-12-16**: los
  importes del cuadro de totales van sin corte de línea (Firefox y WebKit partían «-$ 1.234,56» después del signo aun con espacio duro);
  ver [historial de UI-REFACTOR-STATUS](../ui/historial/UI-REFACTOR-STATUS-historial.md), «Cierre funcional y seguridad local — comprobante».
- Reeditar una venta en dólares en presupuesto con unidad física asignada choca con esa unidad.
- Cancelar un documento del contrato de un crédito en pesos no invalida el contrato: el alcance de la regeneración es solo para dólares,
  porque en pesos el contrato tiene su propio texto.

## Qué sigue cerrado

Nada de lo anterior habilita operaciones reales: C-12 (textos del asesor), VP-05 (factura de ventas en dólares) y VP-06 (tratamiento fiscal
de la diferencia de cambio) siguen sin resolver y cierran sus superficies fuera del laboratorio
([activacion-comercial-a10.md](activacion-comercial-a10.md) §3). Tampoco existen en dólares la cuenta corriente, los cheques, la cancelación
anticipada (C-06), los acuerdos ni las refinanciaciones (C-09).
