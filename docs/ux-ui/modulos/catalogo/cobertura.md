# Catálogo (Inventario): alcance y cobertura

> El alcance (resumen de la matriz CAT-01 a CAT-68 de [descubrimiento.md](descubrimiento.md)) es el del plan aprobado el
> 2026-12-27. La matriz de cobertura es la del cierre del rediseño, 2026-12-28.

## 4. Alcance e inventario (resumen de la matriz CAT-01 a CAT-68)

La matriz completa del Agente 1 se guarda en `docs/ux-ui/modulos/catalogo/descubrimiento.md` después de aprobar. Clasificación: **A** propio, **B** compartido, **C** dependencia necesaria, **D** relacionado y fuera de alcance, **E** posible obsoleto o duplicado.

| Grupo | Interfaces | Clase |
|---|---|---|
| Shell y pestañas `/Catalogo?tab=` | CAT-01 | A |
| Productos: lista, filtros, selección, columnas, menú de fila | CAT-02 a CAT-05 | A (columnas B) |
| Producto: Nuevo, Editar, Crédito personal, Comisión, Historial de precios, Ajustar precio base, Movimientos y costos, Eliminar | CAT-06 a CAT-13 | A |
| Mercado Libre desde la fila | CAT-14 | D |
| Categorías y Marcas, con `_EntidadDialogo` | CAT-15 y CAT-16 | A |
| Paneles Alertas y Movimientos; diálogo Registrar ajuste (5 vistas); confirmaciones | CAT-17 a CAT-20 | A (confirmaciones B) |
| Ficha de inventario y sus formularios en línea; Unidades (ver, agregar, conciliar, trazabilidad, gestionar); historial de unidad; «Inventario global» | CAT-21 a CAT-29 | A (CAT-22 duplica CAT-19) |
| `/AlertaStock`: Index, Details, Críticos, Estadísticas, PorProducto, Generar | CAT-30 a CAT-35 | A (Index: E condicionado) |
| `/MovimientoStock`: Index, Kardex, Create | CAT-36 a CAT-38 | A (Index: E condicionado; Create: E) |
| `/ListaPrecio`: Index, Form, Baja, Precios, FijarPrecio, Ayuda | CAT-39 a CAT-44 | A |
| `/CambiosPrecios`: Index, Simular, Preview, Autorizar, Aplicar, Revertir, Historial | CAT-45 a CAT-51 | A |
| Planillas: menú «Importar / Exportar» y sus ventanas (`PlanillasMenu`), descargas y vistas previas `Planillas/Lote*`. `Index`, `Precios` y `Stock` solo redirigen al listado (#459) | CAT-52 a CAT-58 | B (compartido entre listados) |
| Calidad de datos, Precios en dólares, Valoración de stock, orden de compra, API de unidades | CAT-59 a CAT-64 | D (nota de cotización CAT-62: B) |
| Redirecciones heredadas y endpoints sin consumidor | CAT-65 a CAT-68 | E |

**Componentes (§27.2.3).**
- **Propios del módulo:** `inventario-ui.js` (`InvUI.panelFormulario`, `InvUI.confirmar`, `data-inv-confirm`), `inventario-ui.css`, `inventario-pantallas.css`, `catalogo-module.css`, `catalogo-index.js`, `inventario-productos.js`, los scripts `producto-*` y `precio-aumento-modal.js`, `ajuste-stock-modal.js` (5 vistas), `ficha-inventario.js`, `kardex.js`, `inventario-global.js` y `lista-precio-ayuda.js`.
- **Compartidos que consume:** `erp-tabla-columnas.*` (7 módulos), `shared-ui.js` (avisos, `anclarPopover`, tabs), `erp-listado.*`, `erp-legible.css`, `modulo-tabs.*`, `horizontal-scroll-affordance.*`, `_ConfirmModal`, `_ModuloTabs` y `NotaCotizacionAplicada`.

**Límites.** Ventas, Cotización y Devoluciones solo consumen la API de unidades. Compras entra por la orden de compra. Configuración aporta Calidad de datos y la moneda; Reportes, la Valoración. Mercado Libre crea borradores.

---

## Matriz de cobertura al cierre (2026-12-28)

Estados: **V** revisado en el navegador, en la previsualización con datos de prueba · **C** analizado en código y cubierto por
pruebas automáticas, sin revisión visual propia en esta tanda · **NV** NO VALIDADA, con su motivo. «zoom» es 150 y 200 %
(911×512 y 683×384). La matriz del inicio, con lo que faltaba por falta de datos, está en el §5 del plan
([plan.md](plan.md) la resume).

| Superficie | CAT | Estado | Anchos y estados revisados | NV y motivo |
|---|---|---|---|---|
| Pestañas y marco (catálogo, `/AlertaStock`, `/MovimientoStock`) | 01, 30, 36 | V | 390, 768, 1366, 1920 y zoom; con el contador de alertas; Administrador, Gerente, Vendedor y Repositor | — |
| Lista de productos | 02 | V | 390, 768, 1366, 1920 y zoom. Filtros rápidos con su cantidad, «Más filtros (n)», búsqueda, orden, paginación; filas agotadas, con stock bajo, con número de serie, con precio de lista y en modo dólar | Zoom 200 %: la primera fila queda debajo del borde (residuo) |
| Barra de acciones de Productos (en chico, pedido del 2026-12-28) | 02 | V | 390, 768, 1366, 1920 y zoom; «Aumentar precios» e «Importar / Exportar» abren lo suyo | — |
| Barra de selección | 03 | V | 1366; selección que sigue en otra página | — |
| Panel «Columnas» desde el encabezado de las acciones | 04 | V | 1366: abre, se maneja con teclado y devuelve el foco. En tarjetas no se ofrece | — |
| Menú «Más» de la fila | 05 | V | 1366; Vendedor (sin acciones que no puede hacer); producto con número de serie | Crear borrador en Mercado Libre: se ve la confirmación, no se envía (servicio externo) |
| Panel «Producto» (Ver) | 01b | V | 390, 768, 1366, 1920 y zoom; Vendedor, Repositor y Gerente (sin costo); lista predeterminada (mismo precio que la fila); modo dólar con y sin lista | — |
| Nuevo y Editar (formulario único) | 06, 07 | V | 1366, 390 y zoom 200 %; alta con errores (resumen y foco); dos ediciones a la vez (aviso a la vista y con foco); guardar sin tocar la comisión la conserva | — |
| Aumentar precios | 11 | V | 390, 768, 1366, 1920 y zoom; sin filtro, sin alcance, filtrado, paso 2, aplicar y Deshacer | — |
| Ajustar stock | 19 | V | 1366 y 390; entrada, salida con falta, conteo, búsqueda de producto; desde la fila, el panel, la alerta, la ficha, el Kardex y Movimientos; Repositor; rechazo del servidor (stock insuficiente) | — |
| Eliminar producto | 13 | C | La confirmación no cambió | Ejecución: destructiva, no se hace sobre datos para QA |
| Categorías · Marcas (dos vistas, pedido del 2026-12-28) | 15, 16 | V | 390 y 1366 cada vista; zoom 200 % y teléfono en el bloque 4 (con las dos secciones juntas); filas con «Editar» y «Más» | Guardar y eliminar desde sus diálogos: los diálogos no cambiaron en esta tanda |
| Panel Alertas | 17 | V | 390, 768, 1366 y zoom; 84 alertas; filtro «Críticas»; menú de fila; ajuste desde la alerta | — |
| Alertas por producto | 34 | V | 1366 y 390; acciones con texto | — |
| Detalle de alerta y Estadísticas | 31, 33 | C | — | Sin revisión visual propia en esta tanda |
| Panel Movimientos | 18 | V | 390, 768, 1366, 1920 y zoom; «Más filtros»; «Historial» con texto | — |
| Kardex («Movimientos de stock») | 37 | V | 1366; ajuste desde el Kardex | Imprimir |
| `/MovimientoStock/Create` | 38 | C | Respaldo sin enlaces | — |
| Ficha «Stock y unidades» | 21, 22 | V | 1366; ajuste desde la ficha; texto nuevo | — |
| Unidades de un producto | 23-27 | V | 1366: ver, agregar (carga de 3 números de serie con vista previa y confirmación), «Gestionar» e «Historial» con texto | Conciliar, Trazabilidad y los cambios de estado de una unidad: sin revisión visual propia |
| Historial de una unidad | 28 | C | — | Sin revisión visual propia |
| «Unidades físicas» (antes «Inventario global») | 29 | C | Renombrada; pruebas de la vista | Sin captura propia |
| Listas de precios | 39-44 | V | 1366, teléfono y zoom 200 %: listas, crear, editar con «Opciones avanzadas», precios de una lista con precios fijados | Dar de baja una lista: destructiva |
| Cambios por lotes | 45-51 | V | 1366: lista, simular, simular sin listas (también 390), vista previa, autorizar, aplicar, revertir, historial; teléfono y zoom 200 % de la lista | — |
| Menú «Importar / Exportar» | 52-58 | V | 1366: abre desde Productos. Sus ventanas y vistas previas las validó #459 y no cambiaron | — |
| Calidad de datos con «Volver a Inventario» | 59 | V | 1366: el aviso lleva a Calidad de datos y la vuelta conserva el filtro | — |
| Precios en dólares con «Volver a Inventario» | 60 | V | 1366 con la dirección directa: ofrece la vuelta y rechaza otra web u otro módulo. El guardado la conserva (prueba HTTP) | Guardar desde el navegador en modo dólar |
| Nota de cotización con la vuelta | 62 | C | Pruebas HTTP | Solo aparece con una cotización aplicada |
| Valoración de stock · API de unidades | 61, 64 | NO APLICA | Fuera de alcance | — |
| Heredado | 65-68 | NO APLICA | Sin interfaz | — |
| Teclado | — | V | Foco de vuelta al «Más» de la fila, «Columnas» con teclado, foco al error en el alta, en el conflicto de edición y en el ajuste rechazado | Recorrido completo de cada pantalla |
| Lector de pantalla | — | NV | — | No probado |
| Roles | — | V | Administrador, Gerente, Vendedor y Repositor | Cajero y Contador: no aplican (no tienen permisos de Inventario) |
| Modo dólar | — | V | Panel, Editar y lista, con el modo activado por SQL en la base de prueba y restaurado desde el respaldo | — |

axe-core 4.11.3 sin violaciones en todas las superficies revisadas (detalle en [validacion.md](validacion.md)).
