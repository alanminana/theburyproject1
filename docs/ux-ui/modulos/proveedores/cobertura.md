# Proveedores: alcance y cobertura

> Estado al 2026-12-31, **antes del rediseño** (reevaluación integral, METODOLOGIA.MD §1.4). El alcance resume las matrices de [descubrimiento.md](descubrimiento.md). La cobertura es la del recorrido real en una instancia descartable: commit 2fddc6c3, base clonada de la instancia de pruebas, con datos ficticios. El diagnóstico está en [diagnostico.md](diagnostico.md) y la propuesta en [plan.md](plan.md).

## 1. Alcance e inventario

Las cuatro pestañas del menú Proveedores (`Helpers/NavegacionModulos.cs:126-133`) suman **79 interfaces**. Clasificación: **A** propia, **B** compartida, **C** dependencia necesaria, **D** relacionada y fuera de alcance, **E** posible obsoleta o duplicada.

| Pestaña | Interfaces | A | B | C | D | E |
|---|---|---|---|---|---|---|
| Proveedores | PRV-01 a PRV-22 | 19 | 0 | 2 | 0 | 1 |
| Órdenes de compra | OC-01 a OC-22 | 21 | 0 | 0 | 0 | 1 |
| Cuentas por pagar | CXP-01 a CXP-24 | 23 | 1 | 0 | 0 | 0 |
| Tesorería | TES-01 a TES-08 | 8 | 0 | 0 | 0 | 0 |
| Transversales | TRV-01 a TRV-03 | 0 | 3 | 0 | 0 | 0 |
| **Total** | **79** | **71** | **4** | **2** | **0** | **2** |

Se marcan E las rutas GET que solo redirigen: `Proveedor/Create`, `Edit` y `Delete` (PRV-21) y `OrdenCompra/Recepcionar` (OC-21). Hay otras dos interfaces A que duplican a otras, aunque no son obsoletas. El listado de órdenes dentro de la ficha (OC-02) es la misma vista que el general (OC-01). Las tres pantallas «paso 1: elegí el proveedor» (CXP-06, CXP-11 y CXP-15) son iguales. El plan las trata en las oportunidades de simplificación.

| Grupo | Interfaces | Clase |
|---|---|---|
| Listado de proveedores, búsqueda en vivo, filtros, orden, paginación, error de carga, vacíos, menú de fila, eliminar | PRV-01 a PRV-07 | A |
| Drawers de alta y edición, plegables, selector de productos, confirmación de descarte | PRV-08 a PRV-12 | A |
| Ficha: Resumen, productos que le compramos, encabezado de contexto, «Más», pestañas, ayuda | PRV-13 a PRV-18 | A |
| Aviso de Calidad de datos; «Importar / Exportar» | PRV-19, PRV-20 | C |
| GET que solo redirigen; endpoints JSON | PRV-21, PRV-22 | E, A |
| Listado de OC (general y en la ficha), búsqueda, «Más filtros», vistas con conteo, vacíos | OC-01 a OC-06 | A (OC-02 duplica OC-01) |
| Acción de fila, «Más», cancelar | OC-07 a OC-09 | A |
| Nueva y editar OC, buscador de productos, errores | OC-10 a OC-14 | A |
| Ficha de la OC, «Más», cambio de estado, modo recepción, impresión, eliminar, ayuda | OC-15 a OC-20, OC-22 | A |
| `Recepcionar` GET | OC-21 | E |
| Listado de comprobantes, «Más filtros», atajos, vacíos, fila | CXP-01 a CXP-05 | A |
| Nuevo comprobante (2 pasos), detalle de factura, ND y NC, anulaciones | CXP-06 a CXP-10 | A |
| Registrar pago (2 pasos), vacíos, detalle de pago | CXP-11 a CXP-14 | A |
| Anticipo (2 pasos), detalle, aplicar anticipo, aplicar NC | CXP-15 a CXP-19 | A |
| Cuenta corriente, antigüedad, alertas y resumen de errores, ayuda | CXP-20 a CXP-23 | A |
| 404 de registros inexistentes | CXP-24 | B |
| Tesorería: resumen, «Otro período», orígenes, eliminar, alta y edición, vacíos, ayuda | TES-01 a TES-08 | A |
| Barra de pestañas del módulo, ayuda general, páginas 403, 404 y 500 | TRV-01 a TRV-03 | B |

**Superficies indirectas** (fuera de las 79; detalle en [descubrimiento.md](descubrimiento.md), parte 3):

| Superficie | Dónde vive | Clase |
|---|---|---|
| Planillas de proveedores: bajar, subir, revisar el lote, aplicar, deshacer | `PlanillasController`, vistas `Lote*` | C |
| Calidad de datos de proveedores, plantilla de corrección | `CalidadDatosController` | C |
| Inicio › «Reponer»; Alertas de stock y Catálogo › «Generar orden de compra» | Tablero, Inventario, Catálogo | C |
| Movimientos de stock y Kardex con enlaces a la OC y al proveedor | Inventario | C |
| Buscador de localidad, provincias | compartidos | B |
| Reclamo al proveedor (RMA) desde una devolución | Devoluciones | D |
| Reportes de IVA de compras, valoración y márgenes | Reportes | D |
| Caja (no registra pagos a proveedores) | Cajas | D |
| Cheques emitidos: servicio, permisos y ViewModels sin pantalla | `IChequeService` | E |
| Órdenes pendientes que el tablero calcula y no muestra | `DashboardService` | E |

**Límites.** Inventario es dueño del stock y del Kardex que mueve la recepción. Catálogo es dueño del producto y de su precio de compra. Configuración aporta la numeración y Calidad de datos. Seguridad reparte los permisos. Caja no participa: los pagos a proveedores son un registro administrativo (`Views/CuentaPorPagar/Pagar_tw.cshtml:36`).

## 2. Entorno de la exploración

- **Instancia:** temporal y de esta tarea, en `127.0.0.1:5370`, con el commit 2fddc6c3 (versión visible 2026.12.30 · 2fddc6c3), la CSP en modo de bloqueo y el criterio fiscal V2 vigente.
- **Base:** `TheBury_proveedores_Preview`, restaurada de un respaldo `COPY_ONLY` de la instancia de pruebas, que es sintética. No se usó la base con datos reales ni la instancia de pruebas. La copia de seguridad de partida se conserva fuera del repositorio como línea base.
- **Datos ficticios**, cargados por la pantalla o por la planilla del propio ERP (estado final):
  - 155 proveedores: 4 de la semilla, 150 por la planilla de altas con CUIT válidos, uno por el drawer con todos los campos y uno mínimo. Hay nombres largos, proveedores sin datos (19 «por completar»), 15 inactivos y uno eliminado por la pantalla. Hay 12 asociaciones con productos y marcas.
  - 13 órdenes de compra en todos los estados: 2 Borrador, 3 Enviada, 3 Confirmada, 2 En tránsito (una recibida en parte), 2 Recibida (una en dos veces) y 1 Cancelada. Dos tienen la entrega vencida y una se eliminó.
  - 39 comprobantes: facturas y notas de débito pendientes, con pago parcial, pagadas, anuladas y vencidas; notas de crédito sin aplicar, aplicadas en parte y aplicadas.
  - 12 pagos, uno a tres facturas y 3 anulados; 6 anticipos, aplicados y sin aplicar, y uno anulado; aplicaciones de anticipo y de NC anuladas.
  - 7 orígenes de fondos, uno inactivo. Diciembre tiene egresos; octubre y enero no.
  - 6 movimientos de stock que salen de recepciones, con sus enlaces a la OC.
- **SQL**, solo en esta base y solo para estados que la pantalla no permite:
  - 14 proveedores de la planilla desactivados de una vez, para tener inactivos sin pasar 14 veces por el drawer. La desactivación por la pantalla se probó aparte con otro proveedor;
  - fechas pasadas en dos OC, para que queden con la entrega vencida;
  - orígenes desactivados durante 6 segundos, para ver «sin orígenes activos». Se restauraron y se verificó.

  Las facturas vencidas se cargaron por la pantalla, con fechas de emisión y vencimiento pasadas.

  Cada sentencia figura en los informes de trabajo.
- **Usuarios:** Administrador, Gerente, Contador, Repositor, Vendedor, Cajero y Técnico del sembrador, con los términos del primer ingreso aceptados.
- **Capturas:** 974, más 2 impresiones en PDF, en 1366×768, 390×844, 360×800, 768×1024, 1280, 1440, 1536 y 1920×1080, más 911×512 (zoom 150 %) y 683×384 (zoom 200 %). Las de foco y teclado no llevan ancho en el nombre. Las capturas no se versionan; quedan en la carpeta de trabajo de la tarea, con su página de evidencias.
- **Mediciones por captura:** tamaños de letra, alto de los controles, desborde horizontal, alto del contenido en pantallas (medido sobre `#main-content`, que es el que desplaza), primera fila visible, axe-core 4.11.3 (WCAG 2.2 AA) y consola. Los recorridos se contaron con un registro de clics, teclas, campos, decisiones, desplazamiento y cambios de contexto.
- **Resultado global:** 0 errores HTTP no buscados, 0 errores de consola del módulo y 0 violaciones de axe en las cuatro pestañas, a 1366 y a 390, con drawers, diálogos y menús abiertos. Tampoco hubo desborde horizontal del documento de 360 a 1920 ni con zoom de 150 y 200 %. Solo apareció un aviso pasajero de SignalR al navegar. Movimientos de stock, que es de Inventario, tiene 1 violación propia.

## 3. Matriz de cobertura

Estados: **V** visto en el navegador, con captura · **C** analizado en código, sin revisión visual propia · **NV** NO VALIDADA, con su motivo · **NA** sin interfaz o fuera de alcance. «10 anchos» son 1280, 1366, 1440, 1536, 1920, 768, 390, 360 y zoom de 150 y 200 %.

### Proveedores

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Listado, búsqueda en vivo, filtros, orden y paginación | PRV-01 a 03 | V | 10 anchos y 320 px. Activos, Inactivos y Todos; página 2; búsqueda por nombre, por CUIT con y sin guiones, sin tildes y por contacto (sin resultados); volver con Atrás y con la miga. Administrador, Gerente y Contador; Repositor, Vendedor, Cajero y Técnico reciben 403 | — |
| Error de carga del listado | PRV-04 | C | Fijado por `ProveedorIndexErrorCargaHttpTests` | Hace falta una base caída: no se provocó |
| Estados vacíos | PRV-05 | V | Búsqueda sin resultados a 1366 y 390 | «Sin ningún proveedor» e «Inactivos vacío»: la base tiene datos en las tres vistas |
| Menú «Más» de fila | PRV-06 | V | 1366 y 390; teclado (Enter, Tab, Esc, flechas) | — |
| Eliminar proveedor | PRV-07 | V | Diálogo a 1366; baja ejecutada sobre un ficticio sin movimientos; rechazo de un proveedor con órdenes, también con Gerente | — |
| Drawer de alta | PRV-08 | V | 1366, 390, 360, 768, 1920, zoom 150 y 200 %. Vacío; errores por campo; CUIT con dígito mal; CUIT repetido; email mal y con tilde; teléfono con letras; alta completa y mínima ejecutadas | — |
| Drawer de edición | PRV-09 | V | 1366 y 390; edición y desactivación ejecutadas; CUIT inválido del servidor | Reactivar: no se ejecutó (es la misma casilla) |
| Plegables, selector de productos, confirmación de descarte | PRV-10 a 12 | V | Todos abiertos (1.732 px a 1366); 4 y 5 productos y una marca asociados con teclado; «Solo marcadas»; Esc con y sin cambios | — |
| Ficha: Resumen y productos | PRV-13, 14 | V | 10 anchos; con deuda, NC y anticipos sin aplicar; sin movimientos; nombre largo; inactivo; con y sin productos; «Editar» del producto hacia Catálogo. Gerente y Contador | — |
| Encabezado de contexto, «Más» y pestañas | PRV-15 a 17 | V | 1366 y 390, y 320 (pestañas desplazadas); las tres pestañas con Administrador, Gerente y Contador | — |
| Ayuda | PRV-18 | V | 1366; foco y Esc | — |
| Aviso de Calidad de datos | PRV-19 | V | Contador «19 por completar»; la pantalla de Calidad de datos a 10 anchos; recorrido hasta cargar una dirección | — |
| Importar / Exportar | PRV-20 | V | Menú a 1366; planilla de altas descargada, completada con 150 proveedores, subida, revisada y aplicada; lote a 10 anchos | Exportar con datos: no se abrió el archivo descargado. Deshacer el lote: no se ejecutó |
| GET que solo redirigen | PRV-21 | C | Redirigen al listado o a la ficha | — |
| Endpoints JSON | PRV-22 | V | Usados por los drawers y la ficha; el Contador recibe 200 en `GetProductos` | — |

### Órdenes de compra

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Listado general | OC-01 | V | 10 anchos; vistas con conteo (Todas, Por enviar, Esperando mercadería, Recibidas, Canceladas); «Solo vencidas»; búsqueda; Administrador, Gerente y Contador | Paginación: hay 13 órdenes y entran en una página |
| Listado dentro de la ficha | OC-02 | V | Proveedor con órdenes a 10 anchos; proveedor sin órdenes a 1366 y 390 | — |
| Búsqueda en vivo, «Más filtros», vistas | OC-03 a 05 | V | 1366 y 390; «Más filtros (1)» con un filtro aplicado | — |
| Estados vacíos | OC-06 | V | Búsqueda sin resultados y proveedor sin órdenes, a 1366 y 390 | «Ninguna orden en el sistema»: la base tiene datos |
| Acción de fila, «Más» y cancelar | OC-07 a 09 | V | Enviar, confirmar, recibir y cancelar desde la fila, con sus diálogos; vuelta al listado | — |
| Nueva OC (vacía, desde la ficha, desde un producto) | OC-10, 11 | V | 1366, 390, 768, 1920 y zoom. Guardar vacía y sin productos; producto no asociado; cantidades 2,5, -3 y 0; mismo producto dos veces; fechas; cambio de proveedor; descuento mayor al subtotal; salir con productos cargados; proveedor inactivo; desde Inicio, Catálogo y Alertas | — |
| Editar OC | OC-12 | V | Borrador editado a 1366 | Editar una OC Enviada: no se probó |
| Buscador de productos y errores | OC-13, 14 | V | Teclado completo; avisos de no asociado y sin resultados | — |
| Ficha de la OC por estado | OC-15 a 17 | V | Los seis estados, recibida en parte y con entrega vencida, a 1366, 390, 768 y 1920; dos pestañas con datos viejos | — |
| Modo recepción | OC-18 | V | Parcial, total en dos veces, de más, negativo, decimal, vacío, todo en 0, «Recibir todo lo que falta»; 1366, 390, 768, 1920 y zoom 200 % | Productos con número de serie: no hay en la base |
| Impresión | OC-19 | V | Media print y PDF de una OC recibida en parte | — |
| Eliminar borrador | OC-20 | V | Página de explicación y baja ejecutada | Eliminar una OC no Borrador por URL: no se intentó (ver diagnóstico) |
| `Recepcionar` GET | OC-21 | C | Redirige a la ficha con `#recibir` | — |
| Ayuda | OC-22 | V | 1366 | — |

### Cuentas por pagar

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Listado, «Más filtros», atajos y paginación | CXP-01 a 03 | V | 10 anchos; 39 comprobantes en 2 páginas; los seis atajos; proveedor y estado Anulado; búsqueda con 1, 0 y 14 resultados; Contador; Gerente recibe 403 | — |
| Estados vacíos | CXP-04 | V | Búsqueda y filtros sin resultados | — |
| Fila y su «Más» | CXP-05 | V | 1366 y 390 | — |
| Nuevo comprobante | CXP-06, 07 | V | 10 anchos. Elegir proveedor; desde el listado, la ficha y una OC; factura, ND y NC; número repetido; vencimiento anterior a la emisión; campos vacíos; punto de miles; emisión futura | — |
| Detalle de factura, ND y NC | CXP-08, 09 | V | Pendiente, pago parcial, pagado, anulado, vencido; NC sin aplicar, aplicada en parte y aplicada; con pagos (no se puede anular). Contador | — |
| Anulaciones (5) | CXP-10 | V | Las cinco ejecutadas con motivo; motivo vacío; 1366 y 390 | — |
| Registrar pago | CXP-11 a 13 | V | 10 anchos. Sin proveedor; sin deuda; sin orígenes activos; una factura, parcial y tres juntas; más que el saldo; punto de miles; doble clic; fecha futura; medio Cheque sin cheques; dos pestañas; Atrás y reenviar | Cheque elegible: no hay cheques en la base y no hay pantalla para cargarlos |
| Detalle de pago | CXP-14 | V | Vigente y anulado | — |
| Anticipo y su detalle | CXP-15 a 17 | V | Vacío, lleno, sin orígenes; sin aplicar, aplicado, anulado | Atrás y reenviar en el anticipo: no se probó (se infiere del código) |
| Aplicar anticipo y aplicar NC | CXP-18, 19 | V | Vacío, «Completar», exceso rechazado | — |
| Cuenta corriente | CXP-20 | V | 10 anchos; con NC y anticipos sin aplicar, con anulaciones, con un pago de fecha futura, sin movimientos; impresión del navegador | — |
| Antigüedad de deuda | CXP-21 | V | 10 anchos; todos y un proveedor; los cuatro tramos con datos | — |
| Alertas y resumen de errores | CXP-22 | V | Errores del navegador y del servidor en comprobante, pago, anticipo y Tesorería | — |
| Ayuda | CXP-23 | V | Administrador y Contador | — |
| 404 de registros inexistentes | CXP-24 | C | Fijado por las pruebas de integración de CxP | No se abrió un id inexistente |

### Tesorería

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Resumen por período y «Otro período» | TES-01, 02 | V | 10 anchos; este mes, mes pasado, octubre y enero sin egresos, marzo de 2027 con un pago futuro, período al revés. Contador | — |
| Orígenes de fondos, alta, edición y eliminar | TES-03 a 06 | V | 1366 y 390, y zoom; vacío, lleno, código repetido, código con espacios, envío vacío; con movimientos; desactivar y eliminar ejecutados | — |
| Estados vacíos | TES-07 | V | Mes sin egresos (todos los orígenes en $ 0) | «Sin ningún origen»: no se borraron todos; se vio «sin orígenes activos» en el pago |
| Ayuda | TES-08 | V | 1366 | — |

### Transversal

| Superficie | Id | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Barra de pestañas del módulo | TRV-01 | V | 10 anchos y 320 px; con cuatro y con dos pestañas (Gerente) | — |
| Ayuda general | TRV-02 | C | Es el panel de ayuda del layout, que muestra la página Eliminar orden (OC-20) porque no trae una propia. La página se vio a 1366 y 390 | El panel no se abrió en esa página |
| Páginas 403, 404 y 500 | TRV-03 | V / NV | 403 con Contador, Gerente, Repositor, Vendedor, Cajero y Técnico, a 1366 y 390 | 404 y 500: no se provocaron |
| Entradas desde otros módulos | — | V | Inicio «Reponer», Catálogo y Alertas «Generar orden de compra», Movimientos de stock y Kardex, Calidad de datos, reclamo al proveedor desde una devolución | Enviar el reclamo al proveedor: no se envió |

### Lo que quedó sin validar

- **Lector de pantalla real, contraste alto de Windows (`forced-colors`) y pantallas táctiles reales.** El zoom se emuló con el ancho de la ventana. La accesibilidad se midió con axe, con el teclado y con los estilos calculados.
- **Errores 500 y caídas de red al guardar.** No se simularon. Los errores del servidor que sí se provocaron conservan lo escrito.
- **Paginación de órdenes**, **cheques elegibles en un pago**, **productos con número de serie en la recepción**, **editar una OC Enviada**, **reactivar un proveedor**, **exportar con datos** y **deshacer un lote de planilla**. Los motivos están en la matriz.
- **Roles a medida.** Solo existen los roles del sembrador. Las dos combinaciones que darían 403 desde un enlace visible salen del código y no se ejecutaron. Se describen en [descubrimiento.md](descubrimiento.md), parte 2, §3.4.

## 4. Tareas de la lista del manual

Las 30 tareas de la sección Proveedores de `docs/ui/ayuda/manual-usuario/lista-de-tareas.md`, con su superficie y el recorrido medido a 1366 con Administrador. «Est.» marca un conteo derivado del código.

| Tarea (ancla de la guía) | Superficies | Recorrido medido |
|---|---|---|
| Cargar un proveedor (`proveedores-cargar`) | PRV-08 | 2 clics con lo mínimo; 8 clics, 13 campos y 4 desplazamientos con todo |
| Buscar un proveedor y leer su ficha (`proveedores-buscar`) | PRV-01 a 03, PRV-13 | 2 clics y 1 campo |
| Modificar un proveedor (`proveedores-editar`) | PRV-09 | 4 clics y 2 campos |
| Desactivar un proveedor (`proveedores-desactivar`) | PRV-09 | 4 clics; es una casilla dentro de «Editar» |
| Eliminar un proveedor (`proveedores-eliminar`) | PRV-06, 07 | 5 clics; se pierde la búsqueda |
| Hacer una orden de compra (`orden-de-compra`) | OC-10, 11, 13 | 8 clics y 7 campos desde el listado; 5 clics y 4 campos desde la ficha; 12 clics, 5 pantallas y la orden perdida con un producto no asociado |
| Buscar una orden y ver su estado (`compras-seguir`) | OC-01, 03, 05, 15 | 2 clics (est.) |
| Avanzar el estado de una orden (`compras-avanzar-estado`) | OC-07, 17 | 4 clics de Borrador a Confirmada |
| Editar una orden (`compras-editar`) | OC-12 | 5 clics, 2 campos y 215 px para corregir una cantidad |
| Recibir la mercadería (`recibir-mercaderia`) | OC-18 | 3 clics y 2 campos en parte; 7 clics en dos veces |
| Cancelar una orden (`compras-cancelar`) | OC-09 | 3 clics |
| Eliminar una orden en borrador (`compras-eliminar`) | OC-20 | 3 clics y 3 pantallas |
| Registrar un comprobante (`proveedores-registrar-comprobante`) | CXP-06, 07 | 4 clics y 4 campos desde el listado; 3 y 5 desde la ficha o la OC |
| Pagarle a un proveedor (`proveedores-registrar-pago`) | CXP-11 a 13 | 4 clics desde la fila; 8 para tres facturas |
| Registrar un anticipo (`proveedores-registrar-anticipo`) | CXP-15, 16 | 7 clics con su aplicación, desde la ficha |
| Aplicar un anticipo a facturas (`proveedores-aplicar-anticipo`) | CXP-18 | 10 clics, 6 pantallas y salir del pago si se parte de «Registrar pago» |
| Aplicar una nota de crédito (`proveedores-aplicar-nota-credito`) | CXP-19 | 8 clics y 6 pantallas con su registro; 4 clics y 674 px desde la cuenta corriente |
| Anular un comprobante (`proveedores-anular-comprobante`) | CXP-08, 10 | 4 clics y 3 desplazamientos |
| Anular un pago (`proveedores-anular-pago`) | CXP-14, 10 | 3 clics; al pago se llega por su fecha |
| Anular un anticipo (`proveedores-anular-anticipo`) | CXP-17, 10 | 4 clics y 3 desplazamientos |
| Anular la aplicación de un anticipo (`proveedores-anular-aplicacion`) | CXP-17, 10 | 2 clics |
| Anular la aplicación de una NC (`proveedores-anular-aplicacion-nc`) | CXP-09, 10 | 2 clics |
| Ver lo que se les debe (`proveedores-deuda`) | CXP-01 a 03 | 1 clic; lo vencido solo en Antigüedad |
| Ver la cuenta corriente (`proveedores-cuenta-corriente`) | CXP-20 | 2 clics desde la ficha |
| Ver la antigüedad de la deuda (`proveedores-antiguedad`) | CXP-21 | 1 clic |
| Ver cuánto salió de cada origen (`tesoreria-consultar`) | TES-01, 02 | 1 clic; 2 clics y 2 campos para otro período |
| Cargar un origen de fondos (`tesoreria-nuevo-origen`) | TES-05 | 4 clics y 2 campos; 11 clics y 9 pantallas si se descubre en medio de un pago |
| Cambiar un origen de fondos (`tesoreria-editar-origen`) | TES-06 | 3 clics (est.) |
| Desactivar un origen de fondos (`tesoreria-desactivar-origen`) | TES-06 | 3 clics y 405 px |
| Eliminar un origen de fondos (`tesoreria-eliminar-origen`) | TES-04 | 2 clics |

Tareas reales que la lista no tiene y que el rediseño debería cubrir: asociar productos a un proveedor (10 a 11 clics), registrar la factura de una OC recibida, consultar los pagos hechos (hoy no hay listado), imprimir o enviar el estado de cuenta y corregir los datos que pide Calidad de datos (5 clics hasta poder escribir).

## 5. Conteos (METODOLOGIA §32)

Contados sobre las 79 interfaces: la matriz de §3 para lo visto y la de [plan.md](plan.md) §6 para las decisiones.

| Estado | Interfaces | Cuáles |
|---|---|---|
| Descubiertas | 79 | §1 |
| Analizadas en código | 79 | todas, en [descubrimiento.md](descubrimiento.md) |
| Revisadas visualmente | 74 | todas menos las 5 de la fila siguiente; lo que quedó sin ver de cada una está en §3 |
| Solo en código | 5 | PRV-04 (error de carga), PRV-21 y OC-21 (GET que redirigen), CXP-24 (404) y TRV-02 (el panel de ayuda en OC-20) |
| Bloqueadas | 0 | — |
| Con decisión documentada | 79 | [plan.md](plan.md) §6 |
| Conservadas sin cambios | 17 | CONSERVAR |
| Rediseñadas | 46 | MEJORAR 27, REORGANIZAR 9, RECONSTRUIR 8 y REUBICAR 2 |
| Fusionadas | 9 | FUSIONAR |
| Reemplazadas | 4 | REEMPLAZAR |
| Eliminadas, con tu aprobación | 3 | los tres pasos «¿De qué proveedor…?» (CXP-06, 11 y 15), por A-1 |
| Aprobadas, implementadas o validadas | 0 | el plan espera tu aprobación |
| Pendientes de decisión | 0 | — |

La cobertura no está completa: quedan estados sin ver dentro de interfaces revisadas (§3, «Lo que quedó sin validar»). Cada uno tiene su motivo y la tanda donde se valida ([plan.md](plan.md) §10).

## 6. Las 30 tareas en el diseño propuesto

Ninguna función del módulo queda sin lugar. «La guía cambia» indica si hay que adaptar la guía de ayuda de esa tarea en la tanda que la toca.

| Tarea (ancla de la guía) | Dónde queda | La guía cambia |
|---|---|---|
| `proveedores-cargar` | «+ Nuevo proveedor», junto a la búsqueda, abre un `<dialog>`; al guardar se abre la ficha del nuevo | Sí: el final |
| `proveedores-buscar` | Listado con búsqueda (también por contacto y teléfono) y filtros de trabajo; el estado, en «Más filtros» | Sí: los filtros |
| `proveedores-editar` | Ficha › Más › Editar datos, o el «Más» de la fila | Sí: el panel pasa a `<dialog>` |
| `proveedores-desactivar` | Ficha › Más › Desactivar, con su diálogo y un POST propio; un inactivo tiene «Reactivar» como acción principal | Sí |
| `proveedores-eliminar` | «Más» de la fila › Eliminar, solo para un proveedor sin historia | Sí: el caso del rechazo |
| `orden-de-compra` | «+ Nueva orden»: productos arriba, líneas editables y asociar un producto en el lugar | Sí |
| `compras-seguir` | Listado de órdenes con «Por mandar», «Esperando mercadería» y «Para facturar»; la ficha de la orden con el recorrido de la compra | Sí: rótulos y anclas |
| `compras-avanzar-estado` | «Mandar al proveedor» en la fila; «Marcar como confirmada» y «Marcar en tránsito» en «Más» (Q-42) | Sí: rótulos |
| `compras-editar` | Ficha de la orden › Más › Editar | Poco |
| `recibir-mercaderia` | «Recibir mercadería» en la fila y en la ficha; desde Enviada, si se aprueba A-2 | Sí, si se aprueba A-2 |
| `compras-cancelar` | «Cancelar la orden», a la vista en la ficha (D6 A); en la fila, dentro de «Más» | Sí |
| `compras-eliminar` | Más › Eliminar, solo en Borrador, con su página (D4 A) | No |
| `proveedores-registrar-comprobante` | «Cargar factura o nota», desde la ficha, la orden y Facturas y pagos, con el proveedor en un buscador | Sí: sin el paso de elegir proveedor |
| `proveedores-registrar-pago` | «Registrar pago», desde la ficha, la fila de la factura, la orden y Facturas y pagos | Sí: sin el paso de elegir proveedor |
| `proveedores-registrar-anticipo` | Registrar pago › modo «Adelantar dinero»; también en el «Más» de la ficha | Sí (A-1) |
| `proveedores-aplicar-anticipo` | «Usar saldo a favor», desde el pago, la ficha o el detalle del adelanto | Sí |
| `proveedores-aplicar-nota-credito` | «Usar saldo a favor», también al terminar de registrar la nota de crédito | Sí |
| `proveedores-anular-comprobante` | Detalle del comprobante › Más › Anular, con el motivo | Sí: el lugar del botón |
| `proveedores-anular-pago` | Pagos hechos › Pago n.º … › Anular | Sí |
| `proveedores-anular-anticipo` | Detalle del adelanto › Anular, como hoy | No |
| `proveedores-anular-aplicacion` | Detalle del adelanto › cada uso › Anular esta aplicación, como hoy | No |
| `proveedores-anular-aplicacion-nc` | Detalle de la nota de crédito › cada uso › Anular, como hoy | No |
| `proveedores-deuda` | Facturas y pagos › Facturas, con las cifras arriba; «Sin pagar» y «Pago parcial» en «Más filtros» (Q-42) | Sí |
| `proveedores-cuenta-corriente` | Ficha › Cuenta corriente, con lo que está a favor y el período | Sí |
| `proveedores-antiguedad` | Facturas y pagos › Por proveedor | Sí: el nombre (A-1) |
| `tesoreria-consultar` | Facturas y pagos › Pagos hechos, con `tesoreria.view` | Sí (A-1) |
| `tesoreria-nuevo-origen` | Pagos hechos › Más › Cuentas de pago › Nueva, y desde el pago; el código sigue a la vista (D10 B) | Sí |
| `tesoreria-editar-origen` | Pagos hechos › Más › Cuentas de pago › Editar | Sí |
| `tesoreria-desactivar-origen` | Pagos hechos › Más › Cuentas de pago › Desactivar, como acción propia | Sí |
| `tesoreria-eliminar-origen` | Pagos hechos › Más › Cuentas de pago › Eliminar | Sí |

Sin A-1, las tareas de anticipo y de Tesorería quedan en las pantallas de hoy, y el resto igual.
