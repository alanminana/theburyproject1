# Configuración: diagnóstico

> Fase 3 de la reevaluación integral (METODOLOGIA.MD §12), aprobada con el plan el 2026-12-31. Describe el estado
> **antes de los cambios** (`main` 2fddc6c3); las líneas citadas son de ese commit. Las causas R1 a R10 salen del código
> (A1, A2, A4, A6/A8, verificadas por el coordinador) y las cifras, de la medición en el navegador (A3 y A5). Lo
> implementado y medido después está en [validacion.md](validacion.md). Las capturas quedan fuera del repositorio.

## 1. Resumen ejecutivo

**Qué encontré.**
- **El núcleo está sano.** Unas 30 vistas usan el kit `erp-legible`, sin estilos ni scripts en línea, con `<dialog>` nativos y navegación con `aria-current`. No hay desbordes en ningún ancho, ningún texto del contenido baja de 4,5:1 y Lighthouse da 100 en las 6 pantallas medidas.
- **El problema central es de orientación, no de legibilidad.** No se ve qué falta configurar, diez mensajes mandan a lugares que no existen y la entrada solo aparece con un permiso.
- **El segundo problema son las 8 pantallas sueltas**, fuera del marco: la plantilla del contrato llega a 12 px y 5,3 pantallas de alto en el teléfono.
- **El riesgo más grave es de datos:** Crédito personal guarda en 6 pasos sin transacción.

**Qué funciona bien:** Medios de pago como se aprobó el 21/12, las 4 vistas del Dólar, los controles de las operaciones riesgosas del dólar (vista previa, huella, motivo y casillas) y Calidad de datos.

**Qué funciona mal, por prioridad:** R4 (guardado a medias), R1 y R2 (orientación), R3 (pantallas sueltas), R5 (clics de más) y R6 (avisos que faltan). El detalle está en §4.

## 2. Cómo se midió

- **Entorno:** instancia de pruebas con base sintética, solo lectura. A3 midió con Playwright a 1366×768 y 1920×1080. A5 midió con Chrome DevTools a 390×844, 360×800, 768×1024 y 1366×768, con zoom de 150 y 200 %, foco y Lighthouse.
- **Rol:** Administrador, que en la semilla ve casi todo en solo lectura. Por eso varias tareas llegan hasta el botón final sin poder apretarlo, y C-08, C-16 y C-19 dieron «Acceso denegado».
- **Pantallas de desplazamiento:** alto total de la página dividido por el alto de la ventana.
- **Letra:** tamaño calculado de los textos visibles del contenido. El mínimo global de 10 px es el globo de notificaciones del encabezado común, fuera del módulo.
- **Clics:** desde el Dashboard. Cuentan los clics en enlaces, botones, plegables y en el campo que se edita; no cuenta el tipeo.

## 3. Mediciones

### 3.1 Alto de página

| Pantalla | 1366 | 1920 | 390 (px · pantallas) |
|---|---|---|---|
| C-01 Medios de pago | 1 | 1 | 1017 · 1,2 |
| C-02 Envíos y armados | 1,67 | 1,19 | 2141 · 2,5 |
| C-03 Rentabilidad | 1,10 | 1 | 1120 · 1,3 |
| C-04 Dólar de hoy | 1,46 | 1,04 | 1937 · 2,3 |
| C-05 Ajustes del dólar | 1,15 | 1 | 1144 · 1,4 |
| C-06 Precios en dólares | 1,19 | 1 | 1073 · 1,3 |
| C-07 Historial del dólar | 1,72 (2,67 con todo abierto) | 1,23 | 3619 · 4,3 |
| C-11 Precios por producto | 1 | 1 | 844 · 1 |
| C-13 Crédito personal | 1,55 (3,75 con todo abierto) | 1,10 | 1623 · 1,9 |
| C-14 Plantilla del contrato | 2,90 | 2,04 | 4478 · 5,3 |
| C-17 Ventas a crédito sin confirmar | 2,67 | 1,90 | 5613 · 6,7 |
| C-18 Mora | 1,35 | 1 | 1421 · 1,7 |
| C-20 Datos de cliente | 1 | 1 | 1003 · 1,2 |
| C-21 Prefijos | 2,34 | 1,66 | 2495 · 3,0 |
| C-22 Plantillas de documentos | 1,09 | 1 | 1697 · 2,0 |
| C-23 Editar plantilla | 1,90 | 1,62 | 2265 · 2,7 |
| C-30 Datos de la empresa | 1,70 | 1,21 | 1770 · 2,1 |
| C-31 Variables | 2,07 (13,58 con todo abierto) | 1,47 | no medido |
| C-32 Calidad de datos | 5,17 | 2,60 | 10066 · 11,9 |
| C-33 Corregir | 1,45 | 1,03 | no medido |

Las demás pantallas medidas (C-15, C-24 a C-29) entran en una pantalla a 1366 o apenas la pasan (hasta 1,4).

### 3.2 Letra

- **Mínimo dentro del contenido:** 12 px solo en la plantilla del contrato y su listado (rótulos `pl-label`, ayudas `pl-hint`, etiquetas `pl-chip`). En el resto, 13 px: insignias `badge-erp`, encabezados de tabla, «Columnas» y «Volver a Precios en dólares».
- **Textos menores a 14 px a 1366:** C-14, 52 de 73 · C-32, 58 de 288 · C-17, 15 de 141 · C-15, 12 de 19 · C-02, 12 de 59 · C-33, 10 de 33 · C-04, 8 de 58 · C-22, 8 de 41 · C-07, 7 de 98 · C-28, 7 de 35. En las otras pantallas, 0 o 1.
- **Títulos:** 22 px en el marco, 20 en la plantilla del contrato y 28 en Precios en dólares por producto.

### 3.3 Controles

- **En el marco:** los grupos miden 44 px y las secciones, 40 (`btn-erp-sm`).
- **Menores a 40 px a 1366:** el plegable «Cuotas sin recargo: ninguna» de Crédito personal (28), «Con datos de ejemplo · Cambiar» del editor (32), «Columnas» en Historial y Plantillas (36), «Volver a Precios en dólares» (36), «Importar / Exportar» y «Más» de Calidad de datos (36). El panel «Columnas» tiene 32 flechas de 36 px.
- **A 390:** «Ver todo el historial» mide 24 px de alto; el chip del dólar, 30×40.
- **Confirmación común:** «Cancelar» y «Sí, quitar» miden 36 px de alto y la X, 32×33.
- **Diferencia entre agentes:** A5, que cuenta también los enlaces de las tablas, encontró 28 controles menores a 40 px en Sin confirmar y 25 en Calidad de datos a 1366. A3, que cuenta botones y campos, da 0 y 2.

### 3.4 Primera pantalla y zoom

- **A 1366×768**, el encabezado del ERP, la barra de grupos y secciones y el título ocupan unos 307 px de 768 (40 %). El título está en y=255.
- **Con zoom de 200 %** (683×384 útiles), el título queda en y=303 de 384: la primera pantalla muestra solo la navegación.
- **Con zoom de 150 %:** capturas de Medios y de «Cargar el dólar a mano»; posiciones no medidas.
- **Barra de guardado fija** (Mora, Datos de la empresa y el editor de plantillas): 108 px de 844 a 390 y 72 px a 1366.

### 3.5 Desbordes

Ninguno a 390, 360, 768 ni 1366 (A5), ni a 1366 y 1920 (A3). Las ventanas medidas entran enteras: «Cargar el dólar a mano» a 390 mide 352×715 con los botones a la vista, y la confirmación común entra en el ancho.

### 3.6 Contraste

Ningún par del contenido baja de 4,5:1 ni de 7:1 en las pantallas medidas. La excepción es la confirmación común: el botón rojo da 4,79:1 (blanco sobre `#d23651`) y el primario, 1,67:1.

### 3.7 Foco y teclado

- Hay 17 tabulaciones hasta el contenido; «Ir al contenido principal» las evita.
- Todos los elementos de Medios, Crédito personal y Dólar de hoy muestran foco.
- El script marcó como débil el anillo de la pestaña activa (1,15:1), de las opciones de Medios y del salto al contenido (1,03:1). En la captura, el contorno se ve por fuera del elemento: no es un defecto confirmado.
- En Crédito personal, el orden de tabulación sube 307 px entre «Límite de crédito por puntaje» y «Perfiles de clientes».
- Una captura a 390 muestra el foco tapado por la barra de guardado fija en Datos de la empresa. No se midió en otras pantallas.

### 3.8 Estructura

- Crédito personal no tiene ningún `h2` y sus 9 plegables visibles no llevan encabezado.
- 9 tablas visibles sin nombre (ni `caption` ni rótulo) en 7 pantallas: Envíos, Plantillas, el historial de Crédito personal, Ventas sin confirmar, Calidad de datos, y dos en Dólar de hoy y dos en Historial del dólar.
- Cada página tiene entre 5 y 21 regiones vivas: Envíos tiene 21, Prefijos 20 y el editor de plantillas 11. Varias están sueltas (`role=alert` y `status` sin contexto).

### 3.9 Lighthouse

100 en accesibilidad, buenas prácticas y SEO en Medios, Dólar de hoy, Crédito personal, Plantillas de documentos, Plantilla del contrato y Precios en dólares por producto. Lighthouse no mide el tamaño de la letra ni de los controles.

### 3.10 Clics por tarea

| Tarea | Medido hoy | Estimado de A4 | Pantallas | Nota |
|---|---|---|---|---|
| a. Cambiar los recargos de N cuotas de una tarjeta | 4+3N | 3N+2 | 2 | Medidos los 2 primeros. La base no tenía un medio con tarjetas: el resto se contó sobre el marcado. La diferencia de 2 es la entrada |
| b. Cargar el dólar a mano | 6 por la barra · 5 por el chip · 4 por la tarjeta del Dashboard | 5 (4 por el chip) | 3 · 2 · 2 | Hasta «Usar este valor», sin apretarlo |
| c. Ver qué dólar usa el sistema | 3 por la barra · 1 por el chip · 0 en el Dashboard | — | 3 · 1 · 1 | — |
| d. Cambiar el precio de un envío | 5 | 4 | 3 | El rol no ofrece «Guardar»; cuenta como 1 |
| e. Agregar un plan de crédito personal | 6-7 | 5 | 3 | Llegó a la pantalla en 3; el rol no ofrece «Agregar un plan» |
| f. Cambiar el recargo por atraso | 7 | 6 | 3 | Llegó al plegable en 4; el rol no ofrece «Cambiar» |
| g. Cambiar la configuración de mora | 6 | 5 | 4 | Hasta «Guardar cambios»; pasa por Crédito personal |
| h. Llegar a Datos de la empresa | 6 | 7 | 5 | Por Datos de cliente, Documentos y «Más» |

La medición da un clic más que A4 en b, d, e, f y g porque cuenta el clic en el campo. En h, A4 sobreestimó un clic.

## 4. Diagnóstico por causa raíz (§12.5)

| # | Causa | Evidencia (verificada) | Severidad | Tanda |
|---|---|---|---|---|
| R1 | Mensajes que mandan a rutas inexistentes; rechazos sin camino | «Tipos de Pago»: `CreditoConfiguracionVentaService.cs:13`, `ConfiguracionPagoService.cs:754,762`, `ContratoVentaCreditoService.cs:506`, `VentaService.cs:1796`, `CreditoController.cs:741`. «Administracion -> Credito Personal»: `ConfiguracionPagoService.cs:26`, `CreditoConfiguracionVentaService.cs:437`. «Punitorios»: `InteresMoraContractual.cs:29`, `ConfiguracionContratoCredito/Index_tw.cshtml:210`, `PlantillaContratoCredito/CreateEdit.cshtml:224`, `Index.cshtml:111`. Ruta en texto: `PermisosDolares.cs:32` | ALTO | T1 (textos); B-9 (enlaces) |
| R2 | Entrada oculta | `_Layout.cshtml:104, 330-343`; `cfgActive` omite VencimientoCreditos, ConversionMoneda y PreciosDolares | ALTO | T2 |
| R3 | Pantallas huérfanas fuera del kit | `plantillas-contrato.css:209,214,223` (12 px); `dolar-cotizacion.css:112-113`; 47 utilidades `text-xs/sm`; alertas de Tailwind crudo; paginador `text-slate-400` | ALTO | T3 |
| R4 | Crédito personal guarda a medias; ventanas que guardan todo | `ConfiguracionPagoController.cs:625-709`; `CreditoPersonal_tw.cshtml:470,520,589`; U-R13 | CRÍTICO | T5 |
| R5 | Lo frecuente a varios clics; lo de instalación escondido | `_MediosPlanes.cshtml:52-53` (una ventana por cuota); `DocumentosConfig/_Secciones.cshtml:25-35` («Más» de tercer nivel) | ALTO | T2, T4 |
| R6 | Acciones riesgosas sin la consecuencia | `ScoringGlobal_tw.cshtml:57-62`; DF-5 (`ConfiguracionPagoService.cs:1029-1032`); DF-6 (`:1737-1743`, intencional, sin aviso) | ALTO | T4, T5 |
| R7 | Excepciones al usuario | `catch (Exception)` genérico en `MoraController.cs:514,538`, `ServiciosVentaController.cs:71`, `ConfiguracionRentabilidadController.cs:39,74`, `ConfiguracionPagoController.cs:205,390,1071` | MEDIO | T1 |
| R8 | Accesibilidad técnica | Crédito personal sin `h2` navegables; errores como regiones vivas sueltas; `scope="colgroup"` mal puesto (`ServiciosVenta:72,100`); tablas sin `caption`; Esc pierde lo escrito en las ventanas; `_ConfirmModal` de unos 36 px | MEDIO | T1, T4, T5 |
| R9 | Datos que se cargan en dos lugares | Vendedor: `DocumentoConfiguracionService.cs:134-143` y `PlantillaContratoCreditoService.cs:133-136,172-173`. Prefijo de contrato y pagaré: `ContratoVentaCreditoService.cs:760-777` | MEDIO | T3 (aviso); B-8 |
| R10 | Auditoría despareja | Sin registro: tarjetas, edición de medios, planes de crédito personal, envíos, rentabilidad, mora, prefijos, datos de cliente y colores de simulación | MEDIO | B-6 |

### Hallazgos por causa

| Id | Causa | Sev. | Problema y medición |
|---|---|---|---|
| H-01 | R1 | ALTO | Diez mensajes nombran «Administración → Tipos de Pago», «Administracion -> Credito Personal» o «Configuración → Punitorios», que no existen. El rechazo de un crédito en dólares cuesta 10 clics o más sin enlace; la falta de cotización tampoco trae enlace (A4) |
| H-02 | R1 | MEDIO | Textos que confunden: dos «días de gracia» con significados distintos (Mora y Recargo por atraso); tres nombres para cada operación del dólar (botón, título e historial); «Punitorios» y «snapshot» en la plantilla del contrato |
| H-03 | R2 | ALTO | La entrada pide `configuracion.view` y cae siempre en Medios: quien tiene solo Documentos, Dólar, Mora o Calidad de datos no tiene camino. Toda tarea arranca con 2 clics (menú y Configuración) |
| H-04 | R2 | ALTO | No se ve qué falta configurar (recargo general, plantilla activa, recargo por atraso, dólar, envíos con precio 0) hasta que una venta lo rechaza |
| H-05 | R3 | ALTO | Plantilla del contrato (C-14): 12 px, 52 de 73 textos menores a 14 px, 2,9 pantallas a 1366 y 5,3 a 390. Sin barra; su listado (C-15) también llega a 12 px |
| H-06 | R3 | MEDIO | Precios en dólares por producto (C-11, C-12): sin barra ni ayuda, título de 28 px y «Volver» de 13 px y 36 de alto |
| H-07 | R3 | MEDIO | Conversiones (C-08 a C-10): fuera del marco, con utilidades de tamaño fijo y alertas sin el kit. No se vieron en el navegador (acceso denegado o sin datos): evidencia de código |
| H-08 | R4 | CRÍTICO | El guardado de la barra hace 6 pasos sin transacción (DF-4): un error a mitad deja la configuración a medias |
| H-09 | R4 | ALTO | «Agregar el plan» y «Agregar el perfil» envían la pantalla entera: un error en otra sección impide agregar (U-R13). La semilla de límites hace fallar el primer guardado (DF-1). El error no abre la sección donde está. No se pudo reproducir con el rol usado |
| H-10 | R5 | ALTO | Recargos de una tarjeta: una ventana por cuota, 4+3N clics desde el Dashboard |
| H-11 | R5 | ALTO | Datos de la empresa, Tipos y Variables, en el «Más» de Documentos: 6 clics y 5 pantallas para llegar a Datos de la empresa |
| H-12 | R5 | MEDIO | Cargar el dólar a mano: 6 clics por la barra y 5 por el chip, que no ofrece «Cargar a mano». Mora: 6 clics y 4 pantallas, pasando por Crédito personal |
| H-13 | R6 | ALTO | «Aplicar» los puntajes nuevos se puede usar sin «Ver qué cambiaría». No se vio en el navegador (acceso denegado) |
| H-14 | R6 | ALTO | Eliminar el medio «Crédito personal» muestra la confirmación genérica, sin decir qué se pierde (DF-5) |
| H-15 | R6 | MEDIO | Cambiar las cuotas de un plan le quita los dólares sin avisar (DF-6, intencional) |
| H-16 | R7 | MEDIO | Ocho `catch (Exception)` muestran el texto de la excepción. Los mensajes de `ConfiguracionPagoService` van sin acentos y con nombres internos |
| H-17 | R8 | MEDIO | Confirmación común: botones de 36 px, primario a 1,67:1 y rojo a 4,79:1 |
| H-18 | R8 | MEDIO | Crédito personal: sin `h2`, 9 plegables sin encabezado y un salto de foco de 307 px hacia arriba |
| H-19 | R8 | MEDIO | 9 tablas sin nombre, `scope="colgroup"` mal puesto en Envíos, regiones vivas sueltas (hasta 21 en una página) y Esc que pierde lo escrito |
| H-20 | R8 | BAJO | Anillos de foco marcados débiles por el script, que en la captura se ven; foco tapado por la barra fija en un caso a 390 |
| H-21 | R9 | MEDIO | Datos del vendedor en Empresa y en la plantilla, con copias en los dos sentidos. El prefijo de contrato y pagaré se cambia en Prefijos y no tiene efecto cuando rigen los tipos. Los límites por puntaje también se cargan en Clientes (A2) |
| H-22 | R10 | MEDIO | Nueve tipos de cambio no quedan registrados |

**Por cada causa** (§12.5):
- **Impacto y frecuencia.** R1, R2 y R5 pegan en cada instalación y en cada rechazo de venta por configuración faltante. R4 y R6 son poco frecuentes, pero pueden dejar datos inconsistentes o borrar algo sin aviso. R3 afecta tareas ocasionales con la letra más chica del módulo.
- **Solución.** La de cada tanda del [plan](plan.md): T1 (R1, R7 y piezas de R8), T2 (R2 y parte de R5), T3 (R3 y aviso de R9), T4 (R5, R6 y R8 en Medios, Envíos y Dólar), T5 (R4, R6 y R8 en Crédito personal, Puntajes, Mora y Numeración) y Bloque B (enlaces de R1, R9 y R10).
- **Riesgo.** Bajo en textos y marco. Alto en R4 y en el POST nuevo de cuotas (T4), que tocan dinero y llevan revisión obligatoria.
- **Dependencias.** Las pruebas que fijan contratos ([descubrimiento.md](descubrimiento.md) §8) y la ayuda, que se adapta en cada tanda.
- **Beneficio.** Saber qué falta antes del rechazo, una sola regla de guardado y llegar a lo de instalación en la mitad de los pasos.

## 5. Mediciones que no abren una causa nueva

| Id | Sev. | Observación | Tratamiento |
|---|---|---|---|
| M-01 | MEDIO | Con zoom de 200 %, la navegación llena la primera pantalla (título en y=303 de 384) | La barra está aprobada y se conserva; se revisa en la QA de cada tanda |
| M-02 | BAJO | Listados largos: Calidad de datos, 5,17 pantallas a 1366 y 11,9 a 390; Sin confirmar, 2,67 y 6,7 | Su largo depende de los datos; el plan los conserva |
| M-03 | BAJO | Insignias y encabezados de tabla a 13 px, y secciones de 40 px, en todo el marco | Es el piso de la escala vigente (D9) |

**Pendiente de evidencia:**
- En una de las corridas, el navegador intentó enviar informes de CSP (`/csp-report`) que la exploración bloqueó. No se identificó la pantalla de origen.
- El único error de consola (C-23) lo causó el bloqueo de la vista previa por la propia exploración; no es un defecto.

## 6. Modern Web Guidance (A6/A8)

| Técnica | Estado | Decisión |
|---|---|---|
| `:has()` para bloques que dependen de otro campo | Recálculo y Mora cargan `credito-personal-config.js` | **Aplicar** (T5) |
| `data-prevent-double-submit` | Sin uso en Recálculo | **Aplicar** (T5) |
| Anunciador `aria-live` único y foco al primer error | Regiones vivas sueltas | **Aplicar** (T1) |
| Manejador `cancel` en `<dialog>` | Esc pierde lo escrito | **Aplicar** (T1) |
| `caption` y región en tablas | Tablas sin nombre | **Aplicar** (T4) |
| `popover` | Ya canónico, sin respaldo | **Conservar** |
| `commandfor`, `closedby`, anclaje por CSS, `popover=hint`, `interestfor`, `focusgroup`, `hidden=until-found`, `<details name>`, `::details-content`, `scroll-state` | — | **Descartar** por Baseline |

Escala tipográfica de referencia: 16, 15, 14 y 13 px; título 22 y sección 18; `btn-erp-sm` de 40 px.

## 7. Resumen de severidad

| Severidad | Hallazgos |
|---|---|
| CRÍTICO | 1 (H-08) |
| ALTO | 9 (H-01, H-03, H-04, H-05, H-09, H-10, H-11, H-13, H-14) |
| MEDIO | 12 (H-02, H-06, H-07, H-12, H-15 a H-19, H-21, H-22, M-01) |
| BAJO | 3 (H-20, M-02, M-03) |
