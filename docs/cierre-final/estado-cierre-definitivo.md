# Preparación del cierre definitivo: estado (2026-12-15)

Trabajo hecho mientras otra intervención publica y verifica el consolidado `8386d5fb`. No se tocó la PR activa ni sus worktrees, no hubo push, despliegue, migración real ni activación del dólar, y no se usó otra base que `TheBuryProject_Preview`. Evidencias: `D:\git\QA-AUDITORIA\cierre-final-20261215\preparacion-definitiva\` (fuera del repositorio).

## Estado por punto

| Bloque | Punto | Estado | Dónde |
|---|---|---|---|
| 1. Aceptación | Instancia de previsualización | **Lista y en ejecución**: candidato `8386d5fb`, 164 migraciones, criterio fiscal V2, `http://preview.localhost:5288` | [previsualizacion.md](previsualizacion.md) |
| 1. Aceptación | Datos representativos | **Cargados** desde la aplicación: productos con y sin número de serie, venta facturada, devolución pendiente, cobro de cuota con recargo, documentos verificado y pendiente, ticket con adjunto, lista de precios, cierre de caja con faltante. Sin cargar: venta nueva a crédito personal (el dataset trae 50 créditos), alertas de cobranza (el servicio corrió y no generó ninguna), cheques y Mercado Libre | [previsualizacion.md](previsualizacion.md), «Aceptación preliminar en curso» |
| 1. Aceptación | Lista del propietario | **Lista**: acceso, flujos de punta a punta, recorrido por módulo con prioridad, dispositivos, accesibilidad, impresión, Mercado Libre y licencias | [aceptacion-propietario.md](aceptacion-propietario.md) |
| 1. Aceptación | Preliminar frente a definitiva | **Definido**: preliminar sobre `8386d5fb`; la definitiva reutiliza resultados solo si `git diff --quiet 8386d5fb <main>` | [aceptacion-propietario.md](aceptacion-propietario.md), C0 |
| 1. Aceptación | Ejecución de la aceptación | **Pendiente del propietario.** Ninguna fila tiene resultado | — |
| 1. Aceptación | O-1 venta con tarjeta en cuotas | **Observación abierta**: con la tarjeta sintética no se confirma. Verificar con las tarjetas reales | [previsualizacion.md](previsualizacion.md), O-1 |
| 2. Licencias | AutoMapper y QuestPDF | **Procedimiento listo.** Las dos cumplen con facturación menor a USD 1 millón. Falta que el propietario registre la cuenta de AutoMapper y cargue la clave en la ventana | [licencias.md](licencias.md) |
| 3. Fiscal y legal | Cuestionario del contador | **Listo**: 11 preguntas para operar en pesos (F1 a F11) y 3 para el dólar (D1 a D3), sin duplicados ni preguntas ya respondidas | [cuestionario-contador.md](cuestionario-contador.md) |
| 3. Fiscal y legal | Cuestionario del abogado | **Listo**: 5 para operar en pesos (L1 a L5) y 3 para el dólar (L6 a L8) | [cuestionario-abogado.md](cuestionario-abogado.md) |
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
| F1 a F5, L1 y L4 sin responder | Operar el piloto con criterios validados (PR-02) | Contador y abogado |
| F6, F7, L2, L3 y L5 sin responder | Dar el primer crédito personal con textos y criterios validados | Contador y abogado |
| O-1 | Vender con tarjeta en cuotas, si se repite con las tarjetas reales | Prueba F-2 del propietario; si falla, una ficha de corrección |
| Clave de AutoMapper | Quitar el aviso de licencia del log (la aplicación funciona igual) | El propietario |
| Equipo y energía del servidor | Abrir la ventana (PR-03) | El propietario |

## Autorizaciones que hacen falta

Ninguna se pidió ni se usó en este trabajo.

1. Publicar estos documentos: push de la rama `task/cierre-preparacion-definitiva` (commit local, sin PR) y PR, o sumarlos a la tanda siguiente.
2. Dispositivos físicos: hacer C2 sobre el servidor después del despliegue (recomendado) o exponer la previsualización en la red local.
3. Conectar una cuenta real de Mercado Libre (C5), después del despliegue.
4. Cada paso de la lista de producción que toca el servidor o la base real: PR-05 a PR-22.
5. Decisiones comerciales abiertas, sin urgencia: P7, P9, P11 y P14 ([preparacion-produccion.md](preparacion-produccion.md), «Fuera del alcance»).
6. Activar RCSI si PR-04 muestra que está apagado.

## Coordinación con la otra intervención

- Memoria libre al empezar: 3,5 GB; se esperó a tener más de 4 GB para preparar e iniciar la previsualización.
- Turno pesado tomado a las 14:50 (hora local) para preparar la previsualización y liberado cerca de las 15:15 con el procedimiento de `REGLAS-EJECUTORES.md`. Lo retuve más de lo necesario: la compilación terminó a los pocos minutos y el resto fue carga de datos por pantalla. A las 15:09 empezó una corrida de pruebas ajena (un `testhost` de 12,6 GB) y la memoria libre bajó a 0,7 GB; no se tocó y desde entonces no se corrió nada pesado.
- Al cerrar, la previsualización sigue en ejecución para que el propietario la use (unos 80 MB en memoria). Se detiene con `scripts\previsualizacion-erp.ps1 -Accion Detener`.
