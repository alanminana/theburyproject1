# Etapa 3 «Reportes» y «Mercado Libre»: guías, recorridos y problemas de uso

> Notas del ejecutor (2026-12-30), escritas sobre `task/manual-reportes-ml` (desde 12c6bb62). Si estas notas y el código difieren, vale el
> código. Los problemas de uso están informados, no corregidos. Nada de esto se probó en el navegador: la QA la hace el coordinador.

## Guías nuevas

Ninguna guía existente se modificó. Permisos: alcanza con uno. Todas sin capturas («Captura: pendiente» en todas).

| Clave | Título | Parcial (`Views/Ayuda/Guias/…`) | Permisos | Recorrido |
|---|---|---|---|---|
| `reportes-ventas` | Armar el reporte de ventas y exportarlo | `Reportes/_ReporteVentas` | `reportes.view` | — |
| `reportes-margenes-iva-comisiones-morosidad` | Ver los márgenes, el IVA, las comisiones y la morosidad | `Reportes/_MargenesIvaComisionesMorosidad` | `reportes.view` | — |
| `reportes-movimientos-valorizados` | Ver los movimientos de stock valorizados | `Reportes/_MovimientosValorizados` | `reportes.stock` | — |
| `reportes-valoracion-stock` | Consultar la valoración de stock | `Reportes/_ValoracionStock` | `valoracionstock.view` | — |
| `reportes-diferencias-cambio` | Revisar las diferencias de cambio | `Reportes/_DiferenciasCambio` | `reportes.view` | — |
| `mercadolibre-panel-modo` | El panel de Mercado Libre y el modo simulación o real | `MercadoLibre/_PanelYModo` | `mercadolibre.view` | — |
| `mercadolibre-conexion` | Conectar o desconectar la cuenta de Mercado Libre | `MercadoLibre/_Conexion` | `mercadolibre.connect`, `mercadolibre.sync` | — |
| `mercadolibre-publicaciones` | Vincular y sincronizar las publicaciones | `MercadoLibre/_Publicaciones` | `mercadolibre.sync`, `mercadolibre.link` | `mercadolibre-sincronizar` |
| `mercadolibre-borradores` | Preparar una publicación nueva (borrador) | `MercadoLibre/_Borradores` | `mercadolibre.sync` | — (propuesto) |
| `mercadolibre-ordenes` | Atender una orden de Mercado Libre | `MercadoLibre/_Ordenes` | `mercadolibre.orders` | `mercadolibre-orden-a-venta` |
| `mercadolibre-atencion` | Responder preguntas y mensajes | `MercadoLibre/_Atencion` | `mercadolibre.orders` | — |
| `mercadolibre-aumentos` | Aumentar precios en Mercado Libre por lote | `MercadoLibre/_Aumentos` | `mercadolibre.sync` | `mercadolibre-simular-aumento` |
| `mercadolibre-configuracion` | Configurar Mercado Libre y pasar a modo real | `MercadoLibre/_Configuracion` | `mercadolibre.config`, `mercadolibre.realmode` | — |

Catálogo: `Helpers/Ayuda/Modulos/AyudaReportes.cs` (módulo `reportes`, sin recorridos, como `AyudaDocumentos`) y
`Helpers/Ayuda/Modulos/AyudaMercadoLibre.cs` (módulo `mercadolibre`). En `CatalogoAyuda.cs`, solo las líneas que los registran (los dos
módulos antes de `AyudaSeguridad.Modulo`, `.. AyudaMercadoLibre.Recorridos` y `.. AyudaReportes.Guias` / `.. AyudaMercadoLibre.Guias`).

Criterios:

- **Se juntaron filas en una guía** cuando son la misma pantalla: las dos de Conexión (conectar y desconectar) van en
  `mercadolibre-conexion`, y las dos de publicaciones (sincronizar y vincular; finalizar y fotos) en `mercadolibre-publicaciones`. 15 filas,
  13 guías.
- **Textos que se arman con datos** no van en `<strong>«…»</strong>`, porque la prueba de rótulos fallaría: «Modo: Simulación» / «Modo: Real»
  (`_MercadoLibre1Layout.cshtml:92`) y el botón de la vista previa, que se cita como «Simular sync» y «Aplicar sync» (los dos literales
  existen en `SyncPreview.cshtml:120`).
- **Jerga de la pantalla (U-29)**: la guía de Conexión no cita «User ID», «Site», «Token expira» ni «Refresh automático», y la de Órdenes no
  cita «Generar QA» («botones para crear órdenes de prueba»).
- **Diferencias de cambio** respeta el criterio pendiente C-13 como `_TresMonedas`: sin el criterio habilitado, el parcial solo dice que el
  reporte no está en uso. Con él, la parte de exportar y la de vincular comprobantes se muestran **solo a quien tiene el permiso**
  (`reportes.export` y `creditos.configure`). Motivo: `DiferenciasCambioHttpTests.EnElLaboratorio_PermisosPorRolReal` comprueba que
  «Exportar CSV» y «Vincular comprobante» no aparezcan en el HTML de un rol sin permiso, y el diálogo de ayuda forma parte de esa página. No se
  tocó la prueba.
- **Buscador**: «comprobante» es sinónimo de «factura» y «cambio» de «vuelto»; con «comprobante» en las palabras clave de Diferencias de cambio
  fallaba `AyudaCatalogoTests.Buscar_ExigeTodasLasPalabras_YOrdenaPorTitulo` («vuelto factura» tiene que dar vacío). Se sacó la palabra.

## Diálogos

- `Views/Reporte/_AyudaReportes.cshtml` (`ayuda-reportes`, «¿Cómo funcionan los reportes?», 5 guías → lista «¿Qué querés hacer?» con los
  grupos «Ventas y cobranza» y «Stock»). Incluido en `Views/Reporte/Index_tw`, `Ventas_tw`, `Iva_tw`, `Margenes_tw`,
  `ComisionesVendedores_tw`, `Morosidad_tw`, `MovimientosValorizados_tw`, `Views/ValoracionStock/Index_tw` y `Views/DiferenciasCambio/Index_tw`.
- `Views/MercadoLibre1/_AyudaMercadoLibre.cshtml` (`ayuda-mercadolibre`, «¿Cómo funciona Mercado Libre?», 8 guías → lista con «Para
  empezar», «Publicaciones» y «Ventas y atención»). Incluido en las 19 vistas de `Views/MercadoLibre1` que no son parciales ni el layout.
- **El botón «¿Cómo funciona?»**: `_MercadoLibre1Layout.cshtml` no tiene encabezado propio, anida en `_Layout` (`Layout = "_Layout"`, L13), así
  que el botón `#btn-ayuda` del encabezado común está en todas las pestañas. No hizo falta tocar el layout.
- **Para el coordinador**: `AyudaCatalogoTests.ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio` no tiene filas para estos
  dos diálogos. No se agregaron para no chocar con las otras tareas de la tanda. Filas propuestas:
  `[InlineData("Views/Reporte/_AyudaReportes.cshtml", "reportes", "Reporte", "Index")]` y
  `[InlineData("Views/MercadoLibre1/_AyudaMercadoLibre.cshtml", "mercadolibre", "MercadoLibre", "Orden")]`.

## La ayuda vieja de Valoración de stock

Referencias de `_AyudaValoracionStock.cshtml` (búsqueda en vistas, JS, CSS, pruebas, `e2e*`, `docs`):

| Dónde | Qué |
|---|---|
| `Views/ValoracionStock/Index_tw.cshtml:300` | La incluía. **Reemplazada** por `~/Views/Reporte/_AyudaReportes.cshtml` |
| `Views/ValoracionStock/Index_tw.cshtml:303` | Carga `wwwroot/js/valoracion-stock-ayuda.js`. **Se dejó**: el script no se toca (contrato de la pantalla) |
| `wwwroot/js/valoracion-stock-ayuda.js` | Depende de la ayuda vieja (`#ayuda-valoracion`, `vs-sim-*`, `data-vs-out`, `data-vs-simular-url`). Como sin el diálogo sale en la primera línea (`if (!dialogo) return;`), queda sin efecto |
| `Controllers/ValoracionStockController.cs:64-80` (`Simular`) | La llamaba el simulador. Ahora no la llama nadie |
| `docs/ui/ui-frontend-inventory.csv:367`, `:572`; `docs/ux-ui/modulos/catalogo/descubrimiento.md:124` | Inventarios |
| `TheBuryProyect.Tests/Integration/AyudaModulosEjemplosTests.cs:143-165` | Prueban `ValoracionStockSimulador` directo, no el diálogo: siguen pasando |
| `docs/ui/UI-COMPONENT-REGISTRY.md`, `e2e*`, CSS | Ninguna referencia |

Como el JS depende de ella, **el archivo `_AyudaValoracionStock.cshtml` no se borró**, ni el script ni la acción `Simular`. Decisión del
coordinador: (a) borrar los tres juntos, o (b) devolver el simulador a la guía. Para (b) no alcanza el formato de guía: el simulador genérico
(`data-ayuda-sim`, `erp-ayuda.js:10-70`) muestra cada valor con `String(valor)`, y `ValoracionStock/Simular` devuelve números sin formato y
`null` (`Services/ValoracionStockSimulador.cs:35-44`). Haría falta un `Simular` que devuelva textos, como `AyudaMonedaSimulador`. Se pasó el
texto útil a la guía («Lo básico», «Dos importes distintos», «Las etiquetas», con los nombres reales de `EtiquetaEstado`), sin el simulador.

## Recorridos

Todos de tarea, empiezan en un listado sin id y terminan señalando el botón que envía, sin tocarlo (el motor no deja enviar formularios).

| Clave | Inicio | Permisos de pantalla | Pasos |
|---|---|---|---|
| `mercadolibre-sincronizar` | `MercadoLibre/Listings` | `mercadolibre.view` | 1. Tocar «Vinculadas» (`mercadolibre-vinculadas`, Navega) · 2. Completar «Qué sincronizar» (`mercadolibre-sync-tipo`) · 3. Completar la tabla (`mercadolibre-publicaciones`, opcional: sin publicaciones no hay tabla) · 4. Mirar `#syncPrev` «Previsualizar sync», termina |
| `mercadolibre-orden-a-venta` | `MercadoLibre/Ordenes` | `mercadolibre.view`, `mercadolibre.orders` | 1. Tocar «Pendientes» (`mercadolibre-ordenes-pendientes`, Navega) · 2. Tocar «Abrir orden» (`mercadolibre-orden-abrir`) · 3. Mirar «Items de la orden» (`mercadolibre-orden-items`, Orden) · 4. Mirar «Venta y caja» (`mercadolibre-orden-venta`, Orden) · 5. Mirar «Crear venta» (`mercadolibre-orden-acciones`, Orden, opcional: el botón solo está si se puede crear la venta), termina |
| `mercadolibre-simular-aumento` | `MercadoLibre/Aumentos` | `mercadolibre.view`, `mercadolibre.sync` | 1. Tocar «Nuevo lote» (`mercadolibre-aumento-nuevo`) · 2. Completar «Nombre del lote» · 3. Completar «Origen del precio nuevo» · 4. Completar «Ajuste» · 5. Completar «Filtros» · 6. Mirar «Simular lote» (`mercadolibre-aumento-simular`), termina. Pasos 2-6 en `AumentoNuevo` |

- **Sincronizar** no llega a «Simular sync», como proponía la matriz: «Previsualizar sync» envía un formulario (POST a `SyncPreview`) y el
  recorrido termina ahí. «Aplicar sync» nunca se señala.
- **De la orden a la venta**: «Crear venta» se señala como último paso y no se toca (descuenta stock también en simulación).
- **Simular un aumento**: «Simular lote» crea el lote (en simulación, sin enviar nada) y no se toca. «Aplicar» no aparece.
- **Preparar un borrador: queda propuesto.** «Crear borrador» envía un formulario y crea el registro, así que el recorrido no puede seguir en
  el borrador nuevo. Se puede armar empezando en la fila de un borrador existente (Borradores → «Abrir borrador» → «Título», «Precio», «Stock a
  publicar» → «Guardar borrador»), pero hacen falta anclas en `Borradores.cshtml` (fila) y `Borrador.cshtml` (campos `asp-for`, sin `id`
  literal). Se dejó por tiempo.

Sin recorrido y por qué: los 5 de Reportes son pantallas de consulta; el panel es consulta; conectar es un botón y la salida a otro sitio;
desconectar, finalizar una publicación, aplicar fotos y pasar a modo real no se deshacen; responder una pregunta son dos pasos evidentes.

Anclas nuevas (todas `data-ayuda-ancla`, puestas justo después del nombre de la etiqueta): `Listings.cshtml` L39, L46, L84;
`Ordenes.cshtml` L47, L147; `Orden.cshtml` L31, L58, L159; `Aumentos.cshtml` L15; `AumentoNuevo.cshtml` L30, L35, L42, L49, L97. En
`Listings.cshtml:84` queda `class="tbl" data-erp-cards` junto, como estaba.

## Filas de `cobertura.md` reescritas

### 9. Reportes

Pestañas: Reportes · Valoración de stock (`NavegacionModulos.cs:135-139`). Diálogo «¿Cómo funcionan los reportes?» (`Reporte/_AyudaReportes`),
también en Valoración de stock y Diferencias de cambio. La ayuda vieja de Valoración de stock pasó al catálogo (sin el simulador).

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Generar el reporte de ventas: Hoy / Este mes / Mes anterior / Este año → «Generar reporte» → «Exportar Excel» / «Exportar PDF» | `Reporte/Index`, `Reporte/Ventas` | `reportes.view`; exportar: `reportes.export` | reportes-ventas | No requiere: solo consulta | P-cat | — (U-28, aparte) |
| Ver IVA, márgenes, comisiones y morosidad: «Filtrar», «Configurar umbrales», «Excel» / «PDF» | `Reporte/Iva`, `Margenes`, `ComisionesVendedores`, `Morosidad` | `reportes.view`; exportar: `reportes.export`; umbrales: `configuracion.view`; comisiones de otros: `reportes.viewallcommissions` | reportes-margenes-iva-comisiones-morosidad | No requiere: solo consulta | P-cat | — (U-27, aparte) |
| Ver los movimientos valorizados: «Generar reporte», «Exportar Excel» | `Reporte/MovimientosValorizados` | `reportes.stock` | reportes-movimientos-valorizados | No requiere: solo consulta | P-cat | — (U-28, aparte) |
| Consultar la valoración de stock: «Buscar», «Limpiar filtros», «Exportar a Excel» | `ValoracionStock/Index` | `valoracionstock.view` | reportes-valoracion-stock | No requiere: solo consulta | P-cat | Simulador: borrar la ayuda vieja o devolverlo a la guía (notas) |
| Revisar las diferencias de cambio: filtrar, «Exportar CSV», «Vincular comprobante», «Quitar» | `DiferenciasCambio/Index` (404 si el criterio no está habilitado) | `reportes.view`; exportar: `reportes.export`; vincular y quitar: `creditos.configure` | reportes-diferencias-cambio | No requiere: uno o dos pasos evidentes | P-cat | — (U-22, aparte) |

### 10. Mercado Libre

Vistas en `Views/MercadoLibre1`; pestañas Panel, Publicaciones, Órdenes, Atención, Aumentos, Borradores, Conexión y Configuración. El encabezado
dice «Modo: Simulación» o «Modo: Real». Diálogo «¿Cómo funciona Mercado Libre?» (`MercadoLibre1/_AyudaMercadoLibre`) en todas sus vistas.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el panel y el modo: «Modo: Simulación» / «Modo: Real» | `MercadoLibre/Dashboard` | `mercadolibre.view` | mercadolibre-panel-modo | No requiere: solo consulta | P-cat | — |
| Conectar la cuenta: «Conectar Mercado Libre», «Probar conexión», «Importar publicaciones» | Conexión | `mercadolibre.connect` / `sync` | mercadolibre-conexion | No requiere: uno o dos pasos evidentes | P-cat | — (U-29, aparte) |
| Desconectar la cuenta: «Desconectar» | Conexión | `mercadolibre.connect` | mercadolibre-conexion | No requiere: irreversible | P-cat | — |
| Sincronizar y vincular publicaciones: «Previsualizar sync» → «Simular sync» o «Aplicar sync»; «Vincular», «Crear producto», «Pausar» / «Reactivar», fotos | Publicaciones, `Listing` | `mercadolibre.sync` / `link` | mercadolibre-publicaciones | `mercadolibre-sincronizar` (hasta «Previsualizar sync», sin tocarlo) | P-cat | — (U-23, aparte) |
| Finalizar una publicación o aplicar fotos: «Finalizar (irreversible)», «Aplicar fotos» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | No requiere: irreversible | P-cat | — |
| Preparar un borrador: «Crear borrador», «Validar», «Simular publicación», «Guardar borrador», «Descartar» | Borradores | `mercadolibre.sync` | mercadolibre-borradores | Propuesto (preparar un borrador existente, sin publicar: «Crear borrador» envía un formulario) | P-cat | Recorrido |
| Atender las órdenes: «Importar recientes», «Crear venta» (descuenta stock), «Ignorar», «Actualizar envío», «Registrar en caja», «Resolver» | Órdenes | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-a-venta` (termina en «Crear venta», sin tocarlo) | P-cat | — (U-29, aparte) |
| Responder preguntas: «Responder en ML» o «Simular respuesta» | Atención | `mercadolibre.orders` | mercadolibre-atencion | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aumentar precios por lote: «Nuevo lote» → «Simular lote», «Aplicar», «Cancelar», «Revertir» | Aumentos | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-simular-aumento` (termina en «Simular lote», sin tocarlo) | P-cat | — |
| Configurar y pasar a modo real: «Guardar configuración», «Importar catálogo», «Activar modo real», «Volver a simulación» | Configuración | `mercadolibre.config` / `realmode` | mercadolibre-configuracion | No requiere: irreversible («Activar modo real» opera de verdad) | P-cat | — |

### Resumen por módulo (filas nuevas)

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 9. Reportes | 5 | 5 | 0 | 0 | 0 | 0 | 0 | 5 | 0 | 1 |
| 10. Mercado Libre | 10 | 10 | 0 | 0 | 0 | 3 | 1 | 6 | 0 | 1 |

## Problemas de uso nuevos (para `usabilidad.md`)

Líneas comprobadas en `task/manual-reportes-ml` (antes de agregar anclas; donde hay ancla nueva, la línea es la misma).

1. **Diferencias de cambio, jerga interna en la pantalla.** El encabezado dice «(laboratorio)» y «C-13», y el aviso de cobros viejos, «antes de
   la Fase 4.7» (`Views/DiferenciasCambio/Index_tw.cshtml:39-41`, `:104`). La guía dice «antes de que existiera este reporte».
2. **Conexión de Mercado Libre, mensaje técnico.** «Módulo sin configurar — faltan credenciales MercadoLibre:ClientId / ClientSecret /
   RedirectUri en UserSecrets o variables de entorno.» (`Views/MercadoLibre1/Index.cshtml:26-28`). La guía dice que falta la configuración
   técnica del servidor. Amplía U-29.
3. **«Importar catálogo» pide una ruta de archivo del servidor** («Ruta local del archivo (.json o .json.gz)»,
   `Views/MercadoLibre1/Configuracion.cshtml:208`). Un usuario no la conoce.
4. **Pasar a modo real cita documentos internos:** «Runbook §10» y «Leí los §5, §6 y §8 del runbook» (`Views/MercadoLibre1/ModoReal.cshtml:138`,
   `:146`). La guía dice «Marcá cada punto de «Confirmación»».
5. **Cinco nombres para «esto va de verdad»:** «Envío REAL» (`Listing.cshtml:154`, `:190`, `:211`, `:258`; `Aumento.cshtml:33`), «REAL»
   (`Aumento.cshtml:49`), «Publicación REAL» (`Borrador.cshtml:91`), «Confirmar aplicación real» (`SyncPreview.cshtml:118`) y «Responder de
   forma real» (`Pregunta.cshtml:47`). Cada guía usa el de su pantalla.
6. **«Cancelar» con dos sentidos en Aumentos:** en «Nuevo aumento masivo» vuelve a la lista sin crear nada (`AumentoNuevo.cshtml:96`); en el
   lote, deja el lote sin efecto (`Aumento.cshtml:40`).
7. **Panel de Mercado Libre, abreviaturas y jerga:** «Diagnóstico avanzado · KPIs detallados, webhooks, sync e historiales»
   (`Dashboard.cshtml:189`), «Dif. stock», «Sync error» en las tarjetas.
8. **Valoración de stock, «Kardex»** en el pie (`Views/ValoracionStock/Index_tw.cshtml:295`). La guía dice «historial de movimientos».
9. **Valoración de stock pierde el simulador** mientras no se decida qué hacer con la ayuda vieja (sección de arriba). El script queda cargado
   sin efecto (`Index_tw.cshtml:303`).

## Lo que no se pudo comprobar

- Todo en el navegador: el diálogo en las 9 pantallas de Reportes y las 19 de Mercado Libre, la lista «¿Qué querés hacer?», los tres
  recorridos de punta a punta (con datos: publicaciones vinculadas, una orden pendiente) y Esc.
- Que la pestaña «Valoración de stock» se vea al lado de «Reportes», como dice la guía (sale de `NavegacionModulos.cs:135-139`).
- «Pausar publicación» y «Reactivar publicación» se describen en «Resumen» por su lugar en `Listing.cshtml:75-105`; falta verlo.
- En el recorrido de sincronizar, cómo señala el motor un botón apagado (`#syncPrev` está `disabled` hasta marcar una publicación).
- La guía de Diferencias de cambio con el criterio habilitado se probó solo con `DiferenciasCambioHttpTests` (laboratorio); el centro de ayuda
  con el criterio pendiente muestra la línea corta, sin comprobar en pantalla.
- Capturas: pendientes en las 13 guías.
