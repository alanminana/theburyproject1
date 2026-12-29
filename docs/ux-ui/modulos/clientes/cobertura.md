# Clientes: alcance y cobertura

> Estado al 2026-12-28, **antes del rediseño** (reevaluación integral, METODOLOGIA.MD §1.4). El alcance resume las matrices de [descubrimiento.md](descubrimiento.md). La cobertura es la del recorrido real en una instancia descartable: commit 80040eb0, base clonada de la instancia de pruebas, con datos ficticios.

## 1. Alcance e inventario

Las cuatro pestañas del menú Clientes (`Helpers/NavegacionModulos.cs:81-96`) suman **113 interfaces**. Clasificación: **A** propia, **B** compartida, **C** dependencia necesaria, **D** relacionada y fuera de alcance, **E** posible obsoleta o duplicada.

| Pestaña | Interfaces | A | B | C | D | E |
|---|---|---|---|---|---|---|
| Clientes | CLI-01 a CLI-35 | 24 | 3 | 2 | 4 | 2 |
| Créditos | CRE-01 a CRE-28 | 12 | 6 | 1 | 4 | 5 |
| Cobranza y mora | MOR-01 a MOR-29 | 21 | 1 | 2 | 1 | 4 |
| Documentación | DOC-01 a DOC-21 | 12 | 1 | 2 | 3 | 3 |
| **Total** | **113** | **69** | **11** | **7** | **12** | **14** |

Cuatro interfaces marcadas A también se marcaron E por duplicar otra: las páginas `Create` y `Edit` (CLI-08 y CLI-09) duplican los drawers; la tabla de límites del listado y la de la ficha son la misma (CLI-17); la subida en página (CLI-26, DOC-12) duplica el diálogo. CLI-26 y DOC-12 son la misma página vista desde dos pestañas y se cuentan en las dos. La revisión independiente comprobó que la página de subida tiene enlaces vivos: «Ir a documentación» del asistente de la venta y «Reemplazar». Por eso el plan la conserva.

| Grupo | Interfaces | Clase |
|---|---|---|
| Listado, filtros, tabla y tarjetas, menú de fila, marcados | CLI-01 a CLI-05 | A |
| Alta y edición en drawer; alta y edición en página; baja | CLI-06 a CLI-10 | A (páginas: A/E) |
| Ficha: encabezado, Resumen, garante, BCRA, Crédito, puntaje manual, límites, Documentación, Datos, referencias | CLI-11 a CLI-21 | A |
| Diálogos compartidos «Actualizar datos» y «Completar datos del cliente» | CLI-22, CLI-23 | B |
| Legajo documental, detalle y subida (los mismos que Documentación) | CLI-24 a CLI-26 | A |
| Acciones sin interfaz; asignar límite directo | CLI-27, CLI-28 | E |
| Importar / Exportar; aviso de Calidad de datos; buscador de localidad | CLI-29 a CLI-31 | C, C, B |
| Configuración de datos de cliente; enlaces a Mora, Créditos y buscadores de Ventas | CLI-32 a CLI-35 | D |
| Cartera, En mora, panel del cliente con pago múltiple | CRE-01 a CRE-03 | A |
| Detalle de crédito, punitorios, cancelar; pagar cuota, resultado, adelanto | CRE-05, CRE-08 a CRE-12 | A |
| Aprobar y Rechazar (estado que nada produce), `PanelCliente`, `CuotasVencidas`, acciones retiradas | CRE-04, CRE-06, CRE-07, CRE-13, CRE-24 | E |
| Configurar el crédito de una venta (página, embebido, simulación, datos contractuales), componente Documentos, recibo, impresión | CRE-14 a CRE-16, CRE-19, CRE-22, CRE-23, CRE-25 | B (simulación: C) |
| Dólares: modalidad, comprobante, documento de prueba | CRE-17, CRE-20, CRE-21 | A |
| Contrato, recepción de billetes, ventas sin confirmar, cobro de acuerdo | CRE-18, CRE-26 a CRE-28 | D |
| Panel, KPI, alertas recientes, últimas ejecuciones, ejecutar proceso | MOR-01 a MOR-05 | A |
| Bandeja de clientes en mora, KPI, filtros | MOR-06 a MOR-08 | A |
| Ficha de mora: resumen, créditos, alertas, promesas, acuerdos, pago del acuerdo, contacto, promesa, crear acuerdo | MOR-09 a MOR-18 | A |
| Alertas y sus acciones; registro de procesos | MOR-19 a MOR-21 | A |
| Aviso de mora en la venta; configuración; procesos programados; confirmador global | MOR-22, MOR-23, MOR-28, MOR-29 | D, C, C, B |
| GET sin pantalla, configuración heredada, alias, JSON | MOR-24 a MOR-27 | E |
| Listado agrupado, listado de un cliente, filtros, diálogo del cliente, fila, paginación | DOC-01 a DOC-06 | A |
| Subir y reemplazar, rechazar, detalle, vista previa, acciones, página de subida, descarga | DOC-07 a DOC-13 | A (vista previa: B) |
| Panel de faltantes y diálogo de la venta; pestaña de la ficha | DOC-14 a DOC-16 | D |
| Verificar todos, lotes y lecturas JSON | DOC-17 a DOC-19 | E |
| Vencimiento automático; bloqueo de archivos estáticos | DOC-20, DOC-21 | C |

**Límites.** Ventas consume el cupo, la aptitud, la documentación y la configuración del crédito (CRE-14 a CRE-19). Caja recibe los cobros y exige la caja abierta del usuario. Configuración aporta la mora, los planes y el plazo de datos. Seguridad reparte los permisos. Calidad de datos y Planillas son compartidos con otros maestros.

## 2. Entorno de la exploración

- **Instancia:** temporal y de esta tarea, en `127.0.0.1:5360`, con el commit 80040eb0 y la CSP en modo de bloqueo.
- **Base:** `TheBury_clientes_Preview`, clon con `COPY_ONLY` de la instancia de pruebas, que es sintética. No se usó la base con datos reales ni la instancia de pruebas.
- **Datos ficticios:**
  - 200 clientes cargados por la planilla de altas del propio ERP. Los documentos y CUIL son válidos y hay homónimos, nombres y domicilios largos, clientes sin teléfono, 11 con área 000, una localidad fuera de la lista oficial, inactivos y tipos LE, pasaporte y CUIT.
  - Situación BCRA guardada a mano para cada estado: normal, 2, 3, 5, error con la última consulta válida y sin consulta.
  - 22 documentos ficticios, PDF y JPG, en los cuatro estados.
  - Cobros parciales, totales, múltiples y un adelanto; un punitorio aplicado y anulado; una cancelación.
  - Proceso de mora ejecutado, un contacto, una promesa, un acuerdo activo con un pago y uno incumplido, alertas leídas y resueltas.
  - Dos ventas a crédito ficticias, creadas por la misma vía que la prueba financiera, con tres planes de crédito personal cargados en la base descartable: una de un cliente con los datos completos y otra de un cliente sin teléfono y con situación BCRA 2, que pidió autorización. Ninguna se confirmó.
  - Altas, ediciones, bajas, referencias y un garante.
- **BCRA:** la URL del simulador de las regresiones no resuelve fuera de Docker. El registro de la instancia confirma la configuración y que no hubo ningún pedido a `api.bcra.gob.ar`.
- **Usuarios:** Administrador, Gerente, Vendedor, Cajero y Contador del sembrador. El Cajero tiene caja abierta. El Gerente no, porque no tiene permiso de abrirla. Al Administrador se le abrió una caja de prueba recién al final, para cobrar el acuerdo y crear las ventas; los rechazos por caja cerrada se capturaron antes.
- **Capturas:** 547, en 1366×768, 390×844, 768×1024, 1920×1080, 911×512 (zoom 150 %) y 683×384 (zoom 200 %). Las capturas originales no se versionan; quedan en la carpeta de trabajo de la tarea, con su página de evidencias. Las mediciones son por captura: tamaños de letra, alto de los controles, desborde horizontal, alto del contenido, axe-core 4.11.3 (WCAG 2.2 AA) y consola.

## 3. Matriz de cobertura

Estados: **V** visto en el navegador, con captura · **C** analizado en código, sin revisión visual propia · **NV** NO VALIDADA, con su motivo · **NA** sin interfaz o fuera de alcance. «6 anchos» son 390, 768, 1366, 1920 y zoom de 150 y 200 %.

### Clientes

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Listado, filtros, tabla y tarjetas | CLI-01 a 03 | V | 6 anchos; antes y después de importar; búsqueda, sin resultados, página 2, inactivos; Administrador, Vendedor (1366 y 390), Cajero, Gerente y Contador | — |
| Menú de fila | CLI-04 | V | 1366 y 390 | — |
| Marcados | CLI-05 | V | 1366 y 390; exportar a Excel, desactivar y reactivar ejecutados; confirmación de baja masiva a 1366 y 390 | Baja masiva: no se ejecutó (la baja individual sí, CLI-10) |
| Drawer de alta | CLI-06 | V | Paso 1 a 1366, 390 y zoom 200 %; errores del paso 1 a 1366 y 390; pasos 2 a 5 a 1366; alta completa ejecutada | Pasos 2 a 5 a 390: vistos en el drawer de edición, que usa el mismo formulario |
| Drawer de edición | CLI-07 | V | 1366 y 390, las cinco solapas; corrección de un teléfono con área 000 ejecutada | — |
| Páginas Nuevo y Editar | CLI-08, 09 | V | 1366 y 390 | Envío: no se probó desde la página (sí desde el drawer, mismo servicio) |
| Dar de baja | CLI-10 | V | 1366 y 390; bloqueada por deuda a 1366 y 390; baja ejecutada | — |
| Ficha: encabezado y Resumen | CLI-11, 12 | V | 6 anchos; con mora, sin créditos, BCRA situación 3, error con la última consulta válida, sin CUIL, inactivo, nombre largo con área 000, ancla `#referencias-card`, vista de impresión; Vendedor, Cajero, Gerente y Contador | — |
| Garante | CLI-13 | V | Diálogo a 1366 y 390; búsqueda con resultados; asignación ejecutada | Quitar el garante: no se probó |
| Situación BCRA | CLI-14 | V | Todos los estados guardados | «Actualizar BCRA»: no se consulta un servicio externo |
| Solapas Crédito, Documentación y Datos | CLI-15, 18, 20 | V | 1366 y 390 | — |
| Puntaje manual y Límites por puntaje | CLI-16, 17 | V | 1366 y 390, desde el listado y desde la ficha | Guardar: no se probó (cambia la configuración global) |
| Diálogos de documento en la ficha | CLI-19 | V | Subir y rechazar a 1366 y 390; subida y verificación ejecutadas desde la ficha | Rechazo desde la ficha: solo abierto (el rechazo se ejecutó desde Documentación) |
| Referencias | CLI-21 | V | Alta de dos, verificación y diálogo de baja, a 1366 y 390 | Baja de una referencia: no se ejecutó |
| «Actualizar datos» (aviso periódico) | CLI-22 | NV | — | Ningún cliente de la base tenía los datos vencidos |
| «Completar datos del cliente» | CLI-23 | V | Desde la configuración del crédito de un cliente sin teléfono, a 1366 y 390; envío vacío con su error | Guardar: no se probó |
| Legajo, detalle y página de subida | CLI-24 a 26 | V | Ver Documentación | — |
| Acciones sin interfaz; asignar límite directo | CLI-27, 28 | NA | Sin interfaz | — |
| Importar / Exportar | CLI-29 | V | Menú a 1366 y 390, ayuda a 1366 y 390; importación completa a 1366 (subir, revisión con 5 errores, confirmar, aplicada); planilla rechazada por ser la versión anterior | — |
| Aviso «por completar» | CLI-30 | V | Botón con el contador (69 y 70) | La pantalla de Calidad de datos no se abrió: es compartida y está validada aparte |
| Buscador de localidad | CLI-31 | C | Compartido, validado en #461 | — |
| Configuración y enlaces a otros módulos | CLI-32 a 35 | NA | Fuera de alcance; Mora y Créditos se cubren en sus pestañas | — |

### Créditos

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Cartera | CRE-01 | V | 6 anchos; búsqueda a 1366 y 390, sin resultados a 1366 y 390, solo vencidas a 1366 y 390, filtro por un estado que el listado oculta; Cajero (1366 y 390), Gerente, Vendedor y Contador | — |
| En mora | CRE-02 | V | 1366, 390 y zoom 200 % | — |
| Panel del cliente y pago múltiple | CRE-03 | V | Cliente abierto a 1366, 390 y zoom 200 %; crédito desplegado a 1366 y 390; pago de dos cuotas ejecutado por el Cajero | — |
| `PanelCliente` | CRE-04 | NA | Sin consumidor | — |
| Detalle de crédito | CRE-05 | V | 6 anchos; con mora, sin deuda, cuota parcial, pagado, cancelado y «Solicitado»; vista de impresión a 1366 y 390; Gerente, Vendedor y Contador | — |
| Aprobar y Rechazar | CRE-06, 07 | V | 1366, con el estado «Solicitado» puesto a mano en la base descartable y restaurado | Envío: no se probó; nada produce ese estado |
| Cancelar crédito | CRE-08 | V | Diálogo a 1366 y 390; cancelación ejecutada | — |
| Punitorios por cuota | CRE-09 | V | Panel a 1366 y 390; aplicar sin motivo (error), aplicar y anular ejecutados | — |
| Pagar cuota y resultado | CRE-10, 11 | V | 1366, 390, 768 y zoom 200 %; pago parcial y total ejecutados por el Cajero; rechazo por caja cerrada (Administrador y Gerente) | — |
| Adelantar cuota | CRE-12 | V | 1366 y 390; adelanto ejecutado | — |
| `CuotasVencidas` | CRE-13 | V | 1366 y 390 (sin ningún enlace que lleve ahí) | — |
| Configurar el crédito de una venta | CRE-14 | V | 1366, 390 y zoom 200 %; sin planes activos, con planes, venta que espera autorización (1366 y 390) y plan guardado | — |
| Configurador embebido en el asistente de Ventas | CRE-15 | NV | — | Vive dentro del asistente de Ventas; las ventas se crearon por HTTP, como en la prueba financiera |
| Contrato y datos contractuales | CRE-18, 19 | V | Página del contrato a 1366 y 390, con los datos completos y con datos faltantes | Generar el PDF: no se probó (CRE-18 es de Ventas) |
| Simulación del plan | CRE-16 | C | Endpoint JSON | — |
| Dólares: modalidad, comprobante, documento de prueba, recepción de billetes | CRE-17, 20, 21, 26 | NV | — | El modo dólar no está activo en esta base |
| Componente Documentos y apertura del recibo | CRE-22, 23 | V / C | Componente visto en el detalle («Generar pendientes», sin documentos) | Apertura automática del recibo tras cobrar: no se verificó |
| Acciones retiradas | CRE-24 | V | `/Credito/Create` vuelve a la cartera sin el aviso que deja la acción | — |
| Impresión | CRE-25 | V | Emulada a 1366 y 390 | Papel real: no se imprimió |
| Ventas sin confirmar; cobro de acuerdo | CRE-27, 28 | NA | Fuera de alcance; el cobro de acuerdo se cubre en MOR-15 | — |

### Cobranza y mora

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Panel | MOR-01 a 04 | V | 6 anchos | — |
| Ejecutar proceso | MOR-05 | V | Ejecutado; no pide confirmación | — |
| Bandeja de clientes en mora | MOR-06 a 08 | V | 6 anchos; prioridad crítica a 1366 y 390, sin resultados a 1366 y 390, «con acuerdo», página 2; Cajero, Gerente, Vendedor y Contador | — |
| Ficha de mora | MOR-09 a 12 | V | 6 anchos; con acuerdo activo y con acuerdo incumplido, a 1366 y 390; Cajero, Gerente y Contador (el Vendedor recibe «Acceso denegado») | — |
| Promesas | MOR-13 | V | Registrada | Marcar cumplida o incumplida: no se probó |
| Acuerdos | MOR-14 | V | Activar e incumplir ejecutados, sin confirmación | Cancelar un acuerdo: no se probó |
| Pago del acuerdo | MOR-15 | V | 1366: rechazo por caja cerrada; confirmación y cobro efectivo de la primera cuota, con el Administrador y una caja de prueba | El Cajero no puede cobrarlo (permiso de gestionar la mora) |
| Registrar contacto, promesa y crear acuerdo | MOR-16 a 18 | V | Abiertos a 1366 y 390; los tres ejecutados; acuerdo con una entrega de 999.999.999, que el filtro compartido de importes deja en el valor anterior antes de enviar | Pérdida de lo escrito ante un error del servidor: no se logró provocar el error; queda como análisis de código |
| Alertas y sus acciones | MOR-19, 20 | V | 1366, 390 y zoom 200 %; filtradas a 1366 y 390; marcar leída y resolver ejecutados, sin confirmación | — |
| Registro de procesos | MOR-21 | V | 1366 y 390 | — |
| Aviso de mora en la venta | MOR-22 | NA | En Ventas | — |
| Configuración de mora | MOR-23 | V | 1366 y 390 | Guardar: no se probó (configuración global) |
| GET sin pantalla | MOR-24 | V | `/Mora/RegistrarContacto` vuelve a la bandeja con «Cliente no encontrado» | — |
| Heredados, alias y JSON | MOR-25 a 27 | NA | Sin interfaz | — |
| Procesos programados | MOR-28 | C | — | — |
| Confirmador global | MOR-29 | V | En marcados (Clientes) y al eliminar un documento | — |

### Documentación

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Listado agrupado | DOC-01 | V | 6 anchos; vacío a 1366 y 390; solo pendientes a 1366 y 390 | — |
| Listado de un cliente y fila | DOC-02, 05 | V | 1366, 390 y zoom 200 %; Vendedor y Gerente (Cajero y Contador reciben «Acceso denegado») | — |
| Filtros | DOC-03 | V | Desplegable de clientes con 247 opciones | — |
| Diálogo de los documentos de un cliente | DOC-04 | V | 1366, 390 y zoom 200 % | — |
| Paginación | DOC-06 | V | Página 2 a 1366 y 390 | — |
| Subir y reemplazar | DOC-07 | V | 1366 y 390; envío vacío (errores) a 1366; reemplazar a 1366 y 390 | — |
| Rechazar | DOC-08 | V | 1366 y 390; sin motivo (error) y ejecutado | — |
| Detalle y vista previa | DOC-09, 10 | V | Detalle a 1366, 390 y zoom 200 %; rechazado a 1366 y 390; vista previa a 1366 y 390 | — |
| Acciones del documento | DOC-11 | V | Verificar ejecutado (sin confirmación); confirmación de eliminar a 1366 y 390 | Eliminar: no se ejecutó |
| Página de subida | DOC-12 | V | 1366 y 390; 21 subidas | — |
| Descargar | DOC-13 | C | — | No se descargó el archivo |
| Faltantes de la venta y diálogo de la venta | DOC-14, 16 | NA / V | Documentación abierta desde la venta (con «Volver a la venta») a 1366 y 390 | El panel y el diálogo viven en el asistente de Ventas, fuera de alcance |
| Pestaña de la ficha | DOC-15 | V | Ver CLI-18 y CLI-19 | — |
| Verificar todos, lotes y lecturas JSON | DOC-17 a 19 | NA | Sin interfaz que lleve ahí | — |
| Vencimiento automático | DOC-20 | V / C | Estado «Vencido» puesto a mano en la base descartable | Proceso automático: no se esperó su ejecución |
| Bloqueo de archivos estáticos | DOC-21 | C | — | — |

### Transversal

| Aspecto | Estado | Detalle | NV y motivo |
|---|---|---|---|
| Roles | V | Administrador en todo; Vendedor, Cajero, Gerente y Contador en listados, fichas, cartera, detalle de crédito, bandeja y ficha de mora y documentación; Repositor y Técnico no ven Clientes en el menú y reciben «Acceso denegado» en las cuatro pestañas | — |
| Desborde horizontal | V | Ninguno en las 328 capturas medidas | — |
| Consola | V | Sin errores en los recorridos | — |
| axe (WCAG 2.2 AA) | V | 3 violaciones en las superficies medidas: etiquetas en «Límites por puntaje» (listado y ficha) y contraste del chip de días en «En mora» | — |
| Teclado y foco | V | 17 diálogos, drawers y menús recorridos con teclado: 12 correctos (el foco entra, queda contenido, Escape cierra y vuelve al disparador); fallan «Límites por puntaje» (dos entradas), el menú de fila y los resultados del garante. Las solapas de la ficha y de la cartera siguen el patrón completo de pestañas | Edit y Delete de cliente, Adelantar, punitorios y Alertas: solo tipografía y contraste |
| Letra grande del navegador y espaciado de texto | V | Raíz a 20 px en 6 pantallas (desborda solo el listado de clientes); espaciado WCAG 1.4.12 en 33 superficies, sin recortes nuevos; 320 px en 26 pantallas, sin desborde | Zoom real del navegador: emulado con el tamaño de ventana |
| Colores forzados | V | Emulados en 4 casos: el campo de búsqueda de Mora no muestra foco | Contraste alto real de Windows: no probado |
| Lector de pantalla | NV | — | No probado |
| Permisos heredados de la base | — | En esta base el Vendedor tiene «verificar documentos», heredado de antes de la decisión P6; en una instalación nueva no lo recibe | — |
