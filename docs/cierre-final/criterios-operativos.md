# Criterios operativos aprobados por el propietario

Aprobados expresamente el 2026-12-15. **No se vuelven a preguntar.** Este documento es el registro único: los cuestionarios y la lista de producción remiten acá.

Dos cosas distintas:

- **Decisión operativa**: cómo trabaja la empresa. La toma el propietario y está cerrada.
- **Validación profesional**: si la decisión cumple las normas fiscales, contables o legales. La da el contador o el abogado. Si un profesional encuentra un problema, lo informa con la norma y la regla que corresponde, y el propietario decide el cambio. Nada se cambia solo.

Una decisión no cambia código ni configuración por sí misma. El estado de cada una se verificó en el código del candidato `8386d5fb`, solo leyendo.

## Los doce criterios

| # | Criterio | Qué hace hoy el sistema | Validación profesional pendiente |
|---|---|---|---|
| 1 | Diferencias de redondeo absorbidas en el IVA informativo | Vigente (criterio fiscal V2): el total se cobra en pesos enteros y la diferencia se descuenta del IVA para que neto + IVA = total | Ninguna: el IVA del ERP es informativo y la factura fiscal se emite afuera |
| 2 | Recargos y descuentos configurables por medio de pago, sujetos a las restricciones legales aplicables. En V2, descuentos únicamente sobre productos | Vigente: se configuran en `/ConfiguracionPago/MediosPago`; el descuento no toca envío ni armado. El sistema aplica el porcentaje cargado sin controlar si está permitido | Legal: qué restricciones aplican ([L1](cuestionario-abogado.md)). Fiscal: alícuota del recargo ([F1](cuestionario-contador.md)) |
| 3 | Capital, intereses y recargos discriminados, sin duplicar ingresos | Vigente: el recibo de cobro muestra capital, interés, punitorio y recargo por separado; la factura de la venta lleva el capital y la cuota no lo vuelve a facturar | Fiscal: si el interés y el recargo de cada cuota necesitan comprobante fiscal, cuándo y con qué alícuota ([F6](cuestionario-contador.md)) |
| 4 | Ganancia calculada con costo de compra incluyendo IVA | Vigente en los reportes de ganancia y margen | Ninguna: es un reporte de gestión |
| 5 | Envíos y armados con IVA del 21 % configurable | Vigente: 21 %, congelado en cada venta. Se configura en el servidor con `Iva:PorcentajeDefault`, no por pantalla. Ese mismo valor es la alícuota de los productos sin alícuota propia: separarlas sería un cambio de código | Ninguna. Si el contador indicara otra alícuota, se cambia la configuración con autorización |
| 6 | Diferencias de cambio positivas y negativas registradas por separado, sin modificar la operación original | Programado (comprobante de diferencia de cambio aparte); bloqueado fuera del laboratorio | Fiscal: si llevan IVA o son resultado financiero ([D1](cuestionario-contador.md)). El código exige esta definición del contador (C-13/VP-06) |
| 7 | Comprobante interno en pesos con cotización congelada al confirmar la venta | Programado: la cotización pactada queda fija al confirmar. Dólar desactivado | Fiscal: cotización y leyenda de la factura fiscal externa ([D2](cuestionario-contador.md)). El código exige esta definición del contador (C-13/VP-05) |
| 8 | Devolución en la moneda originalmente pagada y nota de crédito interna a la cotización original de la operación | **Falta programar**: hoy se rechaza devolver una venta en dólares | Fiscal: la nota de crédito fiscal externa, dentro de D2 |
| 9 | Punitorios al 0 %, configurables para el futuro, con 12 días de gracia sin retroactividad | Programado: gracia real sin retroactividad (el día 13 devenga). **La configuración no se siembra**: 0 % / 30 días / gracia 12, y gracia de mora 12, se cargan por pantalla y se verifican en PR-07 de [preparacion-produccion.md](preparacion-produccion.md) | Solo antes de cargar una tasa mayor a 0 %: IVA del punitorio ([F7](cuestionario-contador.md)), base de cálculo ([L2](cuestionario-abogado.md)) y contratos ya firmados ([L3](cuestionario-abogado.md)) |
| 10 | Contratos en dólares con equivalente informativo en pesos, cotización, fuente y fecha | **Falta programar**: no hay contrato, pagaré ni recibo definitivo en dólares; una prueba impide habilitar esos créditos sin ellos | Legal: viabilidad ([L6](cuestionario-abogado.md)) y cláusulas y aceptación ([L7](cuestionario-abogado.md)). El código exige la definición del abogado (C-12) |
| 11 | AutoMapper Community | Elegibilidad declarada por el propietario | Ninguna. Falta registrar la cuenta y cargar la clave ([licencias.md](licencias.md)) |
| 12 | QuestPDF Community | Elegibilidad declarada por el propietario; ya configurada en el código | Ninguna |

Facturación anual máxima estimada: USD 200.000.

## Decisiones anteriores que se mantienen

| Decisión | Qué hace hoy el sistema | Validación profesional pendiente |
|---|---|---|
| Facturación fiscal externa, sin integración con ARCA ni CAE | Vigente | Procedimiento para cargar la factura de una venta con recargo ([F2](cuestionario-contador.md)) |
| Comprobantes internos | Vigente, con la leyenda «COMPROBANTE INTERNO — DOCUMENTO NO VÁLIDO COMO FACTURA» | Fiscal: que el impreso no pueda tomarse por una factura ([F4](cuestionario-contador.md)) |
| Notas de crédito fiscales externas imputadas informativamente al mes de emisión | Vigente: el Reporte de IVA resta la devolución en el mes de la nota de crédito fiscal cargada | Ninguna |
| Fecha comercial argentina | Vigente | Ninguna |
| Dólar oficial comprador | Programado; dólar desactivado | Ninguna |
| Pagos mixtos permitidos | Programado en la etapa 2 de dolarización ([etapa-2.md](../dolarizacion/etapa-2.md), decisión 4): «Pesos y dólares» al confirmar, con los billetes cubriendo una parte, sin vuelto, y el resto en pesos. Aceptado en pantalla el 2026-12-16 sobre una copia sintética. Rige cuando se active el dólar | Ninguna |
| Vuelto en pesos | Rige cuando se active el dólar | Ninguna |
| Sin refinanciación de créditos en dólares | Vigente: bloqueado por código | Ninguna |
| Sin descuento de intereses por adelanto de cuotas | Vigente: no hay cancelación anticipada; las cuotas futuras se pagan completas | Legal: si alguna norma obliga a descontar ([L5](cuestionario-abogado.md)) |
| Sin 2FA por ahora | Vigente; PR-07 solo verifica que ninguna cuenta lo tenga activo | Ninguna |

Siguen vigentes, además, las respuestas anteriores que estos criterios no reemplazan: redondeo a pesos (hasta $0,50 hacia abajo), política comercial de devoluciones (72 h en el local, 30 días en Mercado Libre), cheques de clientes solo informativos y punitorios en dólares sobre el equivalente en pesos.

## Preguntas que estos criterios cerraron

| Pregunta | Cerrada por |
|---|---|
| F3, redondeo | Criterio 1 |
| F5, alícuota de envío y armado | Criterio 5 |
| F8, IVA de las compras en la ganancia | Criterio 4 |
| F9, mes de la nota de crédito | Decisión mantenida: mes de emisión |
| D3, cotización de la nota de crédito en dólares | Criterio 8 (la interna); la fiscal pasa a D2 |
| En F6, facturar el total de la cuota | Criterio 3: repetiría el capital |

## Decisiones P7, P9, P11 y P14

Confirmadas definitivamente por el propietario el 2026-12-15, todas con la opción A. Quedan cerradas: no se vuelven a consultar.

| Decisión | Qué se decidió | Qué falta |
|---|---|---|
| P7-A | El Gerente no resuelve tickets; queda como está. Resuelven Administrador y SuperAdmin | Nada. Un comentario del código (`RolesPermisosSeeder`) dice que el Gerente puede resolver: es inexacto y no cambia ningún permiso |
| P9-A | Corregir el detalle de la venta para que muestre el recargo que realmente integra el total, una sola vez. No cambia ningún importe guardado ni cobrado | Nada: **corregido** en la [última tanda](ultima-tanda.md) |
| P11-A | Una orden de compra con factura o cheque sin anular no puede cambiar de proveedor: antes hay que anular la factura o el cheque | Nada: **corregido** en la [última tanda](ultima-tanda.md). Ya no hace falta la instrucción al personal |
| P14-A | La unidad devuelta por Mercado Libre que se marca para reparar, descartar o devolver al proveedor se descuenta a mano, con un ajuste de stock, como hoy. **No se desarrolla automatización** | Nada técnico: aplicar el procedimiento de abajo |

### Procedimiento manual de P14

Cuándo: al completar en Devoluciones una devolución de Mercado Libre con una unidad que no se puede vender (para reparar, descartar o devolver al proveedor). Mercado Libre ya sumó esa unidad al stock, así que hay que restarla.

1. Inventario → «Registrar ajuste de stock» (`/MovimientoStock/Create`; permiso `movimientos.create`).
2. Producto: el de la devolución. Tipo de movimiento: **Salida** (resta). Cantidad: las unidades no vendibles.
3. Motivo: «Devolución Mercado Libre no vendible: reparar», «descartar» o «devolver al proveedor», según el caso. Referencia: el número de la devolución (`DEV-…`).
4. En un producto con número de serie, revisar después en la ficha del producto que el stock y las unidades coincidan.

No se usa el tipo **Ajuste**: fija el stock en el valor indicado en lugar de restar.
