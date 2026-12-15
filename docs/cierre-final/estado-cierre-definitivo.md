# Preparación del cierre definitivo: estado (2026-12-15, actualizado al cierre de la intervención)

Trabajo hecho mientras otra intervención publica y verifica el consolidado `8386d5fb`. No se tocó la PR activa ni sus worktrees, no hubo push, despliegue, migración real ni activación del dólar, y no se usó otra base que `TheBuryProject_Preview`. Evidencias: `D:\git\QA-AUDITORIA\cierre-final-20261215\preparacion-definitiva\` (fuera del repositorio).

## Estado por punto

| Bloque | Punto | Estado | Dónde |
|---|---|---|---|
| 1. Aceptación | Instancia de previsualización | **Lista y en ejecución**: candidato `8386d5fb`, 164 migraciones, criterio fiscal V2, `http://preview.localhost:5288` | [previsualizacion.md](previsualizacion.md) |
| 1. Aceptación | Datos representativos | **Cargados** desde la aplicación: productos con y sin número de serie, venta facturada, devolución pendiente, cobro de cuota con recargo, documentos verificado y pendiente, ticket con adjunto, lista de precios, cierre de caja con faltante. Sin cargar: venta nueva a crédito personal (el dataset trae 50 créditos), alertas de cobranza (el servicio corrió y no generó ninguna), cheques y Mercado Libre | [previsualizacion.md](previsualizacion.md), «Aceptación preliminar en curso» |
| 1. Aceptación | Lista del propietario | **Lista**: acceso, flujos de punta a punta, recorrido por módulo con prioridad, dispositivos, accesibilidad, impresión, Mercado Libre y licencias | [aceptacion-propietario.md](aceptacion-propietario.md) |
| 1. Aceptación | Preliminar frente a definitiva | **Definido**: preliminar sobre `8386d5fb`; la definitiva reutiliza resultados solo si `git diff --quiet 8386d5fb <main>` | [aceptacion-propietario.md](aceptacion-propietario.md), C0 |
| 1. Aceptación | Ejecución de la aceptación | **Pendiente del propietario.** Ninguna fila tiene resultado | — |
| 1. Aceptación | O-1 venta con tarjeta en cuotas | **Defecto pendiente, sin corregir**: con una tarjeta «con interés» sin tasa y con planes, la venta en cuotas no se confirma. Ficha con reproducción, causa y alcance | [aceptacion-propietario.md](aceptacion-propietario.md), «Ficha del defecto O-1» |
| 1. Aceptación | Dispositivos físicos (C2) | **Preparado**: se prueban antes de producción, sobre la previsualización. Android por cable (`adb reverse`, sin abrir la red) o red local por unas horas, con autorización en el momento; casos D-1 a D-10 | [dispositivos-fisicos.md](dispositivos-fisicos.md) |
| 2. Licencias | AutoMapper y QuestPDF | **Elegibilidad Community confirmada** por el propietario (facturación anual máxima estimada USD 200.000). Falta registrar la cuenta de AutoMapper y cargar la clave en la ventana (PR-11) | [licencias.md](licencias.md) |
| 3. Fiscal y legal | Criterios operativos | **Registrados**: los 12 criterios aprobados por el propietario el 2026-12-15 y las 10 decisiones que se mantienen, con lo que hace hoy el sistema y la validación profesional que queda en cada uno. No se vuelven a preguntar | [criterios-operativos.md](criterios-operativos.md) |
| 3. Fiscal y legal | Cuestionario del contador | **Actualizado**: solo validaciones profesionales. Quedan 7 para operar en pesos (F1, F2, F4, F6, F7, F10, F11) y 2 para el dólar (D1, D2). F3, F5, F8, F9 y D3 quedaron cerradas por los criterios | [cuestionario-contador.md](cuestionario-contador.md) |
| 3. Fiscal y legal | Cuestionario del abogado | **Actualizado**: solo validaciones legales, 5 en pesos (L1 a L5) y 3 en dólares (L6 a L8). L1, L5 y L7 validan decisiones ya tomadas (criterio 2, sin descuento por adelanto, criterio 10) | [cuestionario-abogado.md](cuestionario-abogado.md) |
| 3. Fiscal y legal | Decisiones P7, P9, P11 y P14 | **Cerradas**: el propietario confirmó la opción A en las cuatro (2026-12-15). P7 y P14 no requieren desarrollo (P14 es un procedimiento manual); P9 y P11 quedan como correcciones pendientes | [criterios-operativos.md](criterios-operativos.md) |
| 3. Fiscal y legal | Punitorios en la instalación real (criterio 9) | **Agregado a PR-07**: la instalación no siembra 0 % / 30 días / gracia 12 ni la gracia de mora 12; se verifican en solo lectura y, si faltan, se cargan por pantalla antes del piloto | [preparacion-produccion.md](preparacion-produccion.md), PR-07 |
| 4. Operación | Diagnóstico de documentos históricos | Procedimiento existente; corrido hoy sobre la previsualización (no se repitió). Sobre la base real: PR-06 y PR-20 | [documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md) |
| 4. Operación | Diagnóstico de unidades con número de serie | **Verificado** sobre la previsualización: 13 controles en 0. Base real: PR-06 y PR-20 | `scripts/sql/diagnostico-unidades-serie.sql` |
| 4. Operación | Comparación del esquema físico | **Verificado** sobre la previsualización: 0 nuevas, 0 resueltas, 163 conocidas. Base real: sobre la copia migrada del ensayo (PR-06) | [README del comparador](../../scripts/qa/esquema/README.md) |
| 4. Operación | Actualización de infraestructura | Documentada: camino B de `redespliegue-net-10016.md` (con migraciones). Sin ejecutar | [preparacion-produccion.md](preparacion-produccion.md), D3 y PR-05 |
| 4. Operación | Respaldos y restauración | Documentados; incluidos en la ventana (PR-12) y en el ensayo (PR-06). Sin ejecutar | D4 |
| 4. Operación | Firewall, monitoreo y alertas | Documentados; verificación después del despliegue (PR-19) | D3 |
| 4. Operación | SuperAdmin de recuperación | Procedimiento en PR-08. `p07-verificar-cuentas.sql` probado sobre la previsualización: falla como corresponde en una base de prueba | D6 |
| 4. Operación | Cuentas con 2FA | El propietario decidió no usar 2FA por ahora. Consulta probada sobre la previsualización (0 filas); sobre la base real, PR-07 | D6 |
| 4. Operación | Migraciones pendientes | **Corregido**: el paso 145 → 164 exige el procedimiento B-1 con `Database__AllowDolarizacionFase4=true` y escrituras congeladas, no un `deploy.sh` común; el despliegue además cambia permisos | D5 |
| 4. Operación | Despliegue, reversión y piloto | Lista ordenada PR-01 a PR-22 con autorización y criterio de corte por paso | D6 |
| 4. Operación | Activación futura del dólar | Bloqueos con su pregunta o cambio de código | D7 |

## Bloqueos

| Bloqueo | Impide | Lo levanta |
|---|---|---|
| El consolidado no está fusionado | La aceptación definitiva y todo PR-xx | La otra intervención (CI en verde y fusión autorizada) |
| Aceptación sin ejecutar | PR-01 | El propietario |
| F1, F2, F4, L1 y L4 sin responder | Operar el piloto con criterios validados (PR-02) | Contador y abogado |
| F6, L2 y L5 sin responder | Dar el primer crédito personal con textos y criterios validados | Contador y abogado |
| F7 y L3 sin responder | Cargar una tasa de punitorios mayor a 0 % (hoy no se carga: criterio 9) | Contador y abogado |
| O-1 (defecto pendiente) | Vender con tarjeta en cuotas con tarjetas «con interés» sin tasa | Prueba F-2 con las tarjetas reales; si falla, la corrección es requisito del despliegue |
| P9-A y P11-A sin implementar | Que el detalle de la venta muestre el recargo real (P9) y que una orden con factura o cheque no cambie de proveedor (P11). Mientras tanto, P11 se cubre con una instrucción al personal | Una ficha de corrección, al coordinar la integración |
| Clave de AutoMapper | Quitar el aviso de licencia del log (la aplicación funciona igual) | El propietario |
| Equipo y energía del servidor | Abrir la ventana (PR-03) | El propietario |

## Autorizaciones que hacen falta

Ninguna se pidió ni se usó en este trabajo.

1. Integrar estos documentos: push de la rama `task/cierre-preparacion-definitiva` (commits locales, sin PR) y PR, o sumarlos a la tanda siguiente, cuando se coordine la integración definitiva.
2. Dispositivos físicos: si se usa la red local (camino B de [dispositivos-fisicos.md](dispositivos-fisicos.md)), autorizar en el momento el reenvío del puerto 5288 y la regla temporal del firewall de esta PC.
3. Conectar una cuenta real de Mercado Libre (C5), después del despliegue.
4. Cada paso de la lista de producción que toca el servidor o la base real: PR-05 a PR-22.
5. Activar RCSI si PR-04 muestra que está apagado.
6. Programar las correcciones de P9 y P11, ya decididas.

## Coordinación con la otra intervención

- Memoria libre al empezar: 3,5 GB; se esperó a tener más de 4 GB para preparar e iniciar la previsualización.
- Turno pesado tomado a las 14:50 (hora local) para preparar la previsualización y liberado cerca de las 15:15 con el procedimiento de `REGLAS-EJECUTORES.md`. Lo retuve más de lo necesario: la compilación terminó a los pocos minutos y el resto fue carga de datos por pantalla. A las 15:09 empezó una corrida de pruebas ajena (un `testhost` de 12,6 GB) y la memoria libre bajó a 0,7 GB; no se tocó y desde entonces no se corrió nada pesado.
- Al cerrar, la previsualización sigue en ejecución por pedido del propietario (unos 80 MB en memoria). Se detiene con `scripts\previsualizacion-erp.ps1 -Accion Detener`.
