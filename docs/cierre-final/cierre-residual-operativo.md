# Cierre residual y preparación operativa (2026-12-16)

Trabajo paralelo a la consolidación de la PR #414, sobre `main` `eeaf55c7`, en la rama local `task/cierre-residual-operativo`. Se usaron
solo bases sintéticas, contenedores descartables y dobles de prueba: sin Ubuntu, producción, cuentas reales, Mercado Libre real ni
el dólar activado. Las evidencias están en `D:\git\QA-AUDITORIA\cierre-residual-operativo-20261216\`.

Cada código se reporta en tres partes: lo **resuelto**, lo **validado localmente** y lo que **requiere operación real**.

## Resultado por código

| Código | Resuelto | Validado localmente | Requiere operación real |
|---|---|---|---|
| **DEF-15.** Diferencias de cambio | **Defecto corregido** (`e76f8586`): el CSV del reporte no neutralizaba las celdas que empiezan con `= + - @` (CWE-1236). Un cliente, medio de pago o comprobante así se ejecutaba como fórmula en Excel o LibreOffice. Ahora usa la regla del CSV de Devoluciones y los importes siguen saliendo como números | Pruebas HTTP del controlador: la compuerta fuera del laboratorio (404 aun para SuperAdmin); ver, exportar y vincular con los siete roles reales (el Contador ve y exporta, pero no vincula porque no tiene `creditos.configure`: es el diseño de permisos vigente); el CSV igual a la pantalla con cada fila cuadrada; la neutralización, y el vínculo de comprobantes. Prueba de coherencia contable: tres cobros parciales de US$ 50 a 1600, 800 y 1000,5, más uno con 10 % de recargo, dan +17.738,39 y −4.000. Cierran contra la cuota a origen, la caja y los subtotales del reporte. 46/46 y 1/1 | La pantalla en la instancia real: depende del tratamiento fiscal de la diferencia de cambio (D1 del [cuestionario del contador](cuestionario-contador.md), C-13 y VP-06) y de que se active el dólar, que no está autorizado |
| **MON-03.** Criterio V2, redondeos, IVA, recargos y rentabilidad | Sin defectos. La conciliación integral F4 solo corría con V1; ahora también corre con `CriterioFiscalV2` real (`7c0e9f15`) | Caja, ventas, facturas, devoluciones, notas de crédito, cuotas y reportes: 80/80 (39 con V1 y 41 con V2). Las ventas del escenario nacen con la versión 2. Con 999,99, V1 trunca a 999 y V2 redondea a 1.000, y en los dos se reintegra exactamente lo cobrado | Nada propio. El criterio fiscal sigue sujeto a las respuestas del contador (F1 a F11) |
| **MON-04.** Contratos y pagarés en dólares | Sin defectos (`08a7a378`, solo prueba) | Con una cotización de origen no redonda (1.437,25) y un anticipo de $ 500, el capital es US$ 1,74 y la equivalencia es «$ 2500,82», no «$ 2.500». Cada cuota impresa coincide con la persistida; el total en números y en letras, entre contrato, pagaré y plan; las condiciones de pago; ningún importe en pesos se ofrece como deuda. 1/1 | La validación legal del crédito y de los documentos en dólares (L6 y L7 del [cuestionario del abogado](cuestionario-abogado.md)) y activar el dólar |
| **OP-04.** Actualización de SQL Server | Procedimiento y ensayo reproducible (`daec8096`): [sqlserver-actualizacion.md](../sqlserver-actualizacion.md) y `scripts/qa/ensayo-actualizacion-sqlserver.sh`. La revisión de Codex encontró dos problemas en el script, ya corregidos: podía borrar recursos de otra corrida y la contraseña de `sa` quedaba en los argumentos del proceso. La segunda revisión encontró dos fallas parciales de la limpieza, también corregidas. Detalle en «Revisión independiente» | Ensayo de CU27 16.0.4295.3 a CU28-GDR1 16.0.4335.5 (KB5133578) sobre una pila P-07 descartable: 0 fallas. Sana en 29 s. Respaldo previo verificado en 1 s y copia en frío en 2 s. Huella de todas las tablas, CHECKDB, invariantes, migraciones y salud sin cambios. Se repitió con el script corregido: 0 fallas. Vueltas atrás: **R1** oficial (respaldo previo en la imagen anterior) y **R2** de plataforma (copia en frío) restauran la huella previa. **R3 y R4 también funcionaron, pero no están soportados**: no se usan | La decisión de actualizar y la PR que cambia el digest, con las 4 suites SQL Server del CI. El ensayo sobre la copia de la base real (PR-06) y sus tiempos. La ventana en el servidor |
| **OP-09.** Monitoreo externo | Elegido **Healthchecks.io** (`40317511`): está fuera del sitio, no se instala ni se parchea y el ERP solo le manda un ping. `monitor.py` y `activar-canales.sh` ya lo soportan. Uptime Kuma queda descartado y Gatus, como alternativa propia ([monitoreo-alertas.md](../monitoreo-alertas.md#observador-externo-elección-op-09-2026-12-16)) | Trivy 0.70.0, altas y críticas (críticas con arreglo publicado): Kuma 2 tiene 1281 y 21 (12); Kuma 2-slim, 259 y 13 (8); Gatus v5.38.0, 13 y 0; Healthchecks, 65 y 0. Con el código real de `monitor.py` contra Healthchecks autoalojado: entrega, `/fail`, recuperación y aviso de caída tras 50 s sin pings | Crear la cuenta (plan gratuito, sin contratar nada), cargar Telegram, `activar-canales.sh --heartbeat` y probar desenchufando el servidor |
| **T2-08.** Licencia de AutoMapper | **Defecto corregido** (`c51059c5`). El control del despliegue buscaba la línea de licencia en el log, pero AutoMapper valida en segundo plano al crear su configuración, y el `IMapper` se creaba recién con el primer uso. Un log recién desplegado podía no tener ninguna línea (medido: aparecía a los 18–20 s). Además, con `Default=Warning` la confirmación de una clave válida nunca se escribía. Ahora el `IMapper` se crea al iniciar y la categoría de licencia queda en `Information`. El preflight avisa si el modo es `community` sin clave | `LicenciaAutoMapperArranqueHttpTests` 3/3, en rojo sin el cambio. Sin ningún pedido, la línea de licencia ya está en el log. Una clave corrupta deja un Error sin escribir la clave. Los detalles de la clave quedan en Debug, oculto (verificado en el IL de AutoMapper 16.3.0). `test-preflight-licencia.sh` 5/5, agregado al CI. Con claves sintéticas: sin clave da advertencia; una corrupta, error; una ajena, crítico. En el contenedor de P-07 con la imagen de la rama, la línea aparece 0,7 s después de arrancar, antes de que Kestrel escuche | Registrar la licencia Community, cargar la clave en el servidor y hacer la primera verificación positiva ([licencias.md](licencias.md), pasos 2 a 3.4) |
| **QA-02.** Validaciones sin evidencia suficiente | Matriz única de brechas (abajo). El pendiente «SimularPlanVenta con 400 deja "Calculando…"» queda diagnosticado, con ficha | El inventario, contrastado con las evidencias del 15 y el 16 de diciembre. La ronda automatizada de interfaz no se pudo correr en este equipo (fila 4) | Las filas marcadas como propietario o servidor |

## QA-02. Brechas de evidencia

Se juntaron C1 a C6 de [aceptacion-propietario.md](aceptacion-propietario.md), las superficies `NO VALIDADA` de
[UI-REFACTOR-STATUS-historial.md](../ui/historial/UI-REFACTOR-STATUS-historial.md) y los pendientes de las tandas del 15 y el 16 de diciembre. No se repite lo que ya
tiene evidencia: P-07 (131 recorridos sobre SQL Server), QA-01 (F-2 con tarjeta), DEF-14 (Mercado Libre con el simulador), I-10, I-18 y
los cierres de B7.

| # | Brecha | Tipo | Evidencia que ya existe | Falta | Quién y dónde |
|---|---|---|---|---|---|
| 1 | Flujos F-1 a F-7 y recorrido por módulo (C1) | Funcional y visual | P-07, QA-01, conciliación F4 con V1 y V2 y la ronda automatizada del 2026-11-24 | El juicio del propietario: que cada pantalla sirva para el trabajo diario | Propietario, en la previsualización |
| 2 | Dispositivos reales (C2): iPhone, Android, iPad y Mac con Safari, `datetime-local`, toque en tablas y diálogos, arrastrar y soltar, firma con el dedo (Documentos), botones de solo ícono (Tickets e Inventario) | Físico | Solo emulación (WebKit de Playwright, `hasTouch`) | Todo: la emulación no reemplaza un dispositivo | Propietario, antes de producción ([dispositivos-fisicos.md](dispositivos-fisicos.md)) |
| 3 | Lector de pantalla (C3): NVDA y VoiceOver, guion de seis pasos | Accesibilidad | axe y `a11y-global.js` en tres motores | El guion completo con un lector real | Propietario |
| 4 | Ronda automatizada de accesibilidad e interfaz sobre el commit fusionado (C3) | Accesibilidad y visual | La ronda del 2026-11-24 ([qa-ronda-interfaz-20261124.md](../qa-ronda-interfaz-20261124.md)). Desde entonces cambió mucha interfaz | Correrla sobre el commit fusionado. En este equipo no se pudo: `run-ui-stack.sh` usa la red de anfitrión, que Docker Desktop no tiene activada. Además, con unos 4 GB libres de 31,5, el intento con una copia adaptada se detuvo por falta de memoria antes de llegar a los navegadores | **Corrida en la integración (PR #415)**, con `regresion-manual.yml`, suite `todo`, sobre el candidato `7678a08f` (run 49934992189). P-07 131/131; DR con datos conocidos 47/47; recorrido de páginas en los tres navegadores con 0 errores 4xx/5xx, 0 desbordes y 0 violaciones de CSP; impresión sin fallos; SignalR por `wss`. **Una sola falla**, en los tres navegadores: axe `label-content-name-mismatch` (serious) en el enlace de marca del sidebar. Su `aria-label` («TheBuryProject — Inicio») no contenía el texto visible («TheBuryProject SISTEMA GESTIÓN»), lo que incumple WCAG 2.5.3. Estaba en `main` desde `e6339269` (GLOB-01B, 2026-12-09) y no lo detectó ninguna ronda anterior porque `ronda.sh` instala `axe-core` sin versión fija y la 4.14.1 ya aplica esa regla con las etiquetas WCAG. Corregido en la integración: el nombre sale del texto visible más «Inicio» en `sr-only`. La ronda se repitió sobre el commit corregido; el resultado está en la PR #415 |
| 5 | Papel (C4): contrato, pagaré, recibo, comprobante, presupuesto y cierre de caja | Físico | `impresion-render.js` (A4, PDF válido); MON-04 para los importes del contrato y el pagaré en dólares | Comparar el PDF con la hoja impresa | Propietario, con la impresora del local |
| 6 | Mercado Libre con cuenta real (C5): OAuth, importación con CSP Enforce, borrador, webhooks, mensajes de un pack y desconexión | Funcional | DEF-14 y OP-11 con el simulador en tres motores | La cuenta real. Responder el mensaje de un pack: hoy se envía al id de la orden y Mercado Libre podría pedir el del pack | Propietario, en el servidor, después del despliegue |
| 7 | Diferencias de cambio en la instancia real | Funcional | DEF-15 (arriba) | D1 fiscal y activar el dólar | Contador y propietario |
| 8 | Pantallas de moneda (`ConfiguracionMoneda`, `ConversionMoneda`, `PreciosDolares`) | Visual | Cierre técnico | La aceptación visual del propietario | Propietario, cuando se active el dólar |
| 9 | `Reporte/Index` sin `reportes.stock`; paso «Términos y Condiciones» del ingreso; redirección real a «Acceso bloqueado» | Visual | La lógica por código y pruebas HTTP; las páginas por URL directa. **Vistas renderizadas el 2026-12-18** a 1366 y 390 px | — | Hecho: [pasada visual del 2026-12-18](#qa-02-filas-9-y-10-pasada-visual-del-2026-12-18) |
| 10 | Proveedores: baja bloqueada por órdenes o cheques y conflicto de concurrencia. Unidades globales con unidades y paginación de Movimientos. Pestaña activa cortada en Órdenes de compra a 390 px (`_ModuloTabs`, vista una vez y no reproducida). Venta y devolución de una unidad serializada desde el navegador | Visual | Pruebas automatizadas; el resto de cada pantalla, validado en su cierre. **Vistas con datos el 2026-12-18** a 1366 y 390 px | La baja bloqueada por cheques (se vio la de órdenes, el mismo aviso) | Hecho, con dos observaciones: [pasada visual del 2026-12-18](#qa-02-filas-9-y-10-pasada-visual-del-2026-12-18) |
| 11 | `SimularPlanVenta` con 400 deja «Calculando…» | Defecto | Ficha abajo | — | Corregido en la estabilización residual del 2026-12-17 ([estabilizacion-residual.md](estabilizacion-residual.md)) |

### QA-02, filas 9 y 10: pasada visual del 2026-12-18

Hecha en la preparación de la instalación definitiva, sobre una previsualización propia (`scripts/previsualizacion-erp.ps1`,
base LocalDB sintética nueva y descartada al terminar). Chrome por Playwright, a 1366 y 390 px. Los estados se produjeron en esa base
sintética: a Contador se le quitó `reportes.stock`, `repositor` quedó con `LockoutEnd` futuro y ningún usuario tenía aceptados los
Términos. Los datos de la fila 10 se cargaron por la aplicación: proveedores, orden de compra, entrada en el Kardex, 3 unidades con
serie, venta, factura y devolución.

| Superficie | Resultado |
|---|---|
| Paso «Términos y Condiciones» | Aparece después del usuario y la contraseña; sin nombre ni casilla muestra los dos mensajes; al aceptar entra al Panel |
| `Reporte/Index` sin `reportes.stock` | Sin «Movimientos valorizados»; el grupo Stock queda con «Valoración de stock». La URL directa lleva a «Acceso denegado» |
| «Acceso bloqueado» | El ingreso de una cuenta bloqueada redirige a `/Identity/Account/Lockout`, con el texto de bloqueo temporal |
| Baja de proveedor con orden de compra | Se rechaza con «No se puede eliminar el proveedor porque tiene órdenes de compra asociadas» |
| Conflicto de concurrencia (dos sesiones editan el mismo proveedor) | La segunda recibe «El proveedor fue modificado por otro usuario. Recargá la página y volvé a intentar.» en el resumen del panel |
| Unidades globales | Lista las 3 unidades con sus estados. Movimientos: 57, la tabla muestra 50 y el resumen dice «mostrando los 50 más recientes» |
| Pestaña activa de Órdenes de compra a 390 px | **No se reproduce**: la barra se desplaza y deja la pestaña entera y centrada. El detalle y el alta de la orden no tienen barra (usan migas) |
| Venta de una unidad serializada | El asistente exige elegir la unidad y solo ofrece las que están en stock. Confirmada y facturada (B) desde «Editar»; la unidad pasa a «Vendida» |
| Devolución de esa unidad | «Crear Devolución» → aprobar (genera la nota de crédito) → completar. La unidad queda «Devuelta» y, por volver defectuosa, no vuelve al stock vendible |

En las dos medidas: sin desborde horizontal ni errores de consola o de servidor. Las capturas y los resultados quedaron fuera del
repositorio, en `D:\git\QA-AUDITORIA\instalacion-definitiva-20261218\qa02\`.

**Observaciones (preexistentes, fuera del alcance de la tanda; no bloquean la instalación):**

- **H-QA02-1.** El detalle de la venta (`Venta/Details`) no dice qué unidad física se vendió. El ViewModel ya trae
  `ProductoUnidadCodigoInterno`. Hoy la unidad se ve en Unidades del producto, en Inventario global y en el detalle de la devolución.
- **H-QA02-2.** En Unidades del producto, la columna «Cliente / venta» muestra `· #<VentaDetalleId>` (`Views/Producto/Unidades.cshtml:223`).
  Se lee como número de venta, pero es el id de la línea: la venta `VTA-202612-000001` aparecía como «#2».
- **H-QA02-3 (menor).** A 390 px, el asistente de venta recorta en los controles nativos el producto elegido y la unidad
  («QA-HEL-360-U-0002 - Serie: SN…»).

Las tres se corrigieron el 2026-12-18 en la rama `task/frontend-p0-hqa02` (historial de STATUS, `## Corrección de defectos de
frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`).

**Prueba de la fila 10, hecha el 2026-12-18:** en la previsualización de aceptación, con un cheque sintético vigente de un proveedor,
la baja se bloquea con el aviso «…tiene cheques vigentes asociados»; con el cheque anulado, la baja procede. Queda la observación O-1:
la interfaz no permite registrar cheques de proveedor (`docs/agentes/STATE.md` §3). Antecedente:

**Prueba pendiente (fila 10):** la baja de proveedor bloqueada por **cheques** vigentes no se vio en navegador, porque la pila
sintética no tenía un cheque vigente de un proveedor. La regla («…tiene cheques vigentes asociados») la cubre
`BajaProveedorYOrdenMlSqlServerTests` contra SQL Server. Para cerrarla: registrar un cheque vigente de un proveedor sintético, intentar
la baja a 1366 y 390 px y comprobar el aviso. Observaciones y prueba quedan en los pendientes de `docs/agentes/STATE.md` §3.

### Ficha: `SimularPlanVenta` con 400 deja «Calculando…»

| Campo | Detalle |
|---|---|
| Dónde | Configurar venta a crédito (`wwwroot/js/configurar-venta-credito.js`), embebida en Nueva venta y en `Credito/ConfigurarVenta` |
| Causa | Al cargar y con cada cambio del anticipo, `mostrarCalculando()` pone «Calculando…» en el saldo a financiar (`#txt-monto-financiado`). Ese texto solo lo reemplazan `actualizarPlanResumen` (respuesta correcta) o `resetPlanResumen`. Cuando el servidor rechaza la simulación (400 con `{ error }`) o no responde, `simularPlan` llama solo a `mostrarErrorPlan`: el mensaje se muestra, pero el saldo queda en «Calculando…» y la tabla de cuotas vacía |
| Impacto | Medio, sin riesgo para los datos. Confirmar queda deshabilitado, como corresponde, pero la pantalla parece seguir calculando junto a un error |
| Propuesta | En las ramas de error de `simularPlan` (`!resp.ok` y `catch`), dejar el resumen en un estado neutro (`—` en el saldo; no `$ 0,00`, que sugiere un saldo calculado) antes de `mostrarErrorPlan`. Prueba: un caso en el arnés `e2e-js` que responda 400 con `page.route` y compruebe que el error se ve y el saldo ya no dice «Calculando…». No cambia el servidor ni el contrato del 400 |
| Corrección (2026-12-17) | Hecha como se propuso, más cancelación del pedido anterior, tiempo límite de 15 s y ninguna respuesta vieja (con éxito o con error, también durante la espera antes de la nueva) que pise la vigente. Arnés `e2e-js/credito-simulacion-errores.spec.js` (8 casos) |

## Pruebas

| Qué | Resultado |
|---|---|
| Suite .NET completa sobre la rama (sin las variables de licencia en el entorno) | 11.213 correctas, 0 con error, 405 omitidas (las de SQL Server, que corre el CI); 13 min |
| P-07 con la imagen de la rama (`cro-03f80cc3`) | 131/131 |
| DEF-15: `DiferenciasCambioHttpTests` y `OtorgamientoDolaresTests.F47`; coherencia `Def15_` | 46/46; 1/1 |
| MON-03: `FiscalConciliacionF4` con V1 y V2 | 80/80 |
| MON-04: `Mon04_` | 1/1 |
| T2-08: `LicenciaAutoMapperArranqueHttpTests`; `test-preflight-licencia.sh` | 3/3 (0/3 sin el cambio); 5/5 (3 fallas con el preflight original) |
| OP-04: ensayo completo, antes y después de la revisión de Codex | 0 fallas las dos veces (42 controles); la segunda, con el script corregido: sana en 30 s, sin contenedores ni volúmenes del ensayo al terminar y sin la contraseña en el log |
| OP-04: errores de SQL en los controles del ensayo (CRO-5; arnés con un `docker` simulado que hace fallar `sqlcmd`, sobre las funciones y los bloques de control tal como están en el script) | 13/13. Una consulta fallida, una conexión caída o una salida sin filas cuentan como falla, y dos salidas de error iguales no pasan como «misma salida». Con el script de `7bd35596`: 8 fallas |
| OP-04: aislamiento del ensayo (arnés con Docker real y un doble que simula fallas) | 19/19. No reutiliza ni borra un volumen o contenedor ajeno y la contraseña no va en los argumentos. Si Docker no logra borrar un recurso, este sigue registrado y la falla se cuenta. Un contenedor que no arranca queda registrado. Con la versión anterior marca las fallas de `rm` y `volume rm`. El camino nuevo (crear, registrar, arrancar) probado con SQL Server real sin red |

## Revisión independiente

Registro: `D:\git\_agent-coord\theburyproject1\reviews\20261216-2010-cierre-residual-operativo.md`, nivel N2 (corrección de seguridad en un reporte financiero). No hubo consulta de plan previa: cuando se fijó el nivel, la corrección del CSV ya estaba implementada y probada. Se compensó con el foco de la revisión.

| Job | Alcance | Veredicto | Hallazgos | Disposición |
|---|---|---|---|---|
| `review-mxqqjg2j-ch1qta` | Todo el diff de la rama (CSV, arranque, `appsettings`, preflight, ensayo y procedimiento) | needs-attention | CRO-1 (alta): nombres del ensayo colisionables y borrado de recursos ajenos. CRO-2 (media): la contraseña de `sa` en los argumentos de `docker run` | Confirmados y corregidos (`03f80cc3`). Sin hallazgos sobre el CSV, el arranque ni el preflight |
| Relanzado tras un corte por falta de memoria (el primero, `review-mxqr9c2o-5dm6do`, quedó «running» huérfano) | Solo `03f80cc3` | needs-attention | CRO-3 (media): un recurso salía del registro aunque Docker no lo borrara. CRO-4 (media): un contenedor creado que no arrancaba quedaba sin registrar | Confirmados y corregidos (`49f17c91`), con el arnés y SQL Server real. Sin tercera revisión: el presupuesto es de dos |

| `review-mxqruij8-usc7qb` (integración, revisión independiente pedida por el propietario) | Los 9 commits, `eeaf55c7..7bd35596` | needs-attention | CRO-5 (media): los controles SQL del ensayo ignoraban el código de salida de `sqlcmd`. Un error se informaba como «p02-verificar-instalacion sin FALLA», y dos salidas de error iguales pasaban como «invariantes: misma salida». Confirma que CRO-1 a CRO-4 están corregidos | Confirmado y corregido en la rama de integración: cada control exige que `sqlcmd` termine bien y devuelva filas, y sin un estado previo legible el ensayo se corta antes de tocar nada. Sin hallazgos sobre el CSV, el arranque, el preflight ni las pruebas de MON-03 y MON-04 |

En todos los trabajos, el hash del worktree fue el mismo antes y después.
