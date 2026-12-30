# Etapa 3, tanda 3: Dólar y «Para empezar» (notas del ejecutor)

Rama `task/manual-moneda`, desde 6ba9dd10. Escritas leyendo el código (vistas, JS, controllers, servicios y `[PermisoRequerido]`), sin
navegador ni instancia. Las secciones 1 y 11 de `cobertura.md` están reescritas abajo para que el coordinador las copie.
Captura: pendiente en todas las guías nuevas (no se declaró ninguna).

## Lo que cambió en el catálogo

- **Módulo `moneda` mudado** a `Helpers/Ayuda/Modulos/AyudaMoneda.cs`, como `AyudaVentas.cs`: el módulo, el recorrido de pantalla
  `moneda-cotizaciones` y las tres guías (`tres-monedas`, `actualizar-cotizacion`, `automatica-y-vuelto`) pasaron sin cambios de texto.
  `CatalogoAyuda.cs` registra `AyudaMoneda.Modulo` en el mismo lugar y suma `.. AyudaMoneda.Recorridos` y `.. AyudaMoneda.Guias`; se quitaron
  los campos que solo usaba Moneda (`VentasVer`, `MonedaVer`, `MonedaActualizar`, `MonedaConfigurar`, `VentaCreate`, `VentaEdit`,
  `MonedaIndex`). `DashboardIndex` queda: lo usan `primeros-pasos` y `alertas-de-stock`.
- **«Para empezar»**: recorrido nuevo `menu-y-encabezado` (asignado a `primeros-pasos`) y guía común nueva `planillas-importar-exportar`.
  Para no depender de los campos de Inventario y Proveedores, que esas tandas mudan, usan campos propios (`CentroDeAyuda`,
  `ListadoClientes`, `ListadoProveedores`, `ListadoInventario`, `UsanPlanillas`).

### Guías nuevas de Moneda (parciales en `Views/Ayuda/Guias/Moneda/`)

| Clave | Título | Parcial | Permisos (alcanza uno) | Pantallas | Recorrido |
|---|---|---|---|---|---|
| historial-del-dolar | Ver el historial del dólar y las consultas a la fuente | `_HistorialDelDolar` | `moneda.view` | `ConfiguracionMoneda/Index` | — (solo consulta; la pantalla ya tiene `moneda-cotizaciones`) |
| precios-en-dolares | Pasar los precios a dólares o volver a pesos | `_PreciosEnDolares` | `moneda.activate` | `ConfiguracionMoneda/Index`, `ConversionMoneda/VistaPrevia`, `Detalle`, `Recuperar` | — |
| cuando-cambia-el-dolar | Qué pasa con los precios cuando cambia el dólar | `_CuandoCambiaElDolar` | `moneda.revalue`, `moneda.configure` | `ConfiguracionMoneda/Index`, `ConversionMoneda/VistaPrevia`, `Detalle` | — |

Por defecto `moneda.activate`, `moneda.revalue` y `moneda.configure` los tiene solo SuperAdmin (`RolesPermisosSeeder.cs:572`): el
Administrador ve en el diálogo 4 guías (pestañas) y el SuperAdmin 6 (la lista «¿Qué querés hacer?»).

### Diálogo «¿Cómo funciona el dólar en el sistema?» (`Views/ConfiguracionMoneda/_AyudaMoneda.cshtml`)

Seis guías con grupo, en este orden: «La cotización» (`actualizar-cotizacion` «La cotización», `historial-del-dolar` «Historial»,
`automatica-y-vuelto` «Automática y vuelto»), «Los precios» (`precios-en-dolares` «Pasar a dólares», `cuando-cambia-el-dolar` «Cuando
cambia el dólar») y «Las monedas de una operación» (`tres-monedas` «Las monedas»). Con `moneda.view` solo, quedan 4 y se ven como
pestañas; con los permisos de precios, 6 en la lista. No hizo falta ninguna ancla nueva en `Views/ConfiguracionMoneda`.

### Recorrido `menu-y-encabezado` (de pantalla, todos «Mirar»)

Empieza en el centro de ayuda (`Ayuda/Index`): `AyudaController` solo pide `[Authorize]`, así que lo abre cualquiera con sesión y
`PermisosPantalla` queda vacío. Ninguna otra pantalla sirve: `Dashboard/Index` pide `dashboard.view` y ya tiene `inicio-panel`.
`primeros-pasos` suma `Ayuda/Index` a sus pantallas y sigue sin permisos. Se ofrece con «Recorrer esta pantalla» del panel general y con
el botón del recorrido de la página de la guía (`/Ayuda?recorrido=menu-y-encabezado`).

| # | Ancla | Título | Cuándo se salta |
|---|---|---|---|
| 1 | `#sidebar` | El menú | En el celular, con el menú cerrado (`inert`) |
| 2 | `#toggleSidebar` | El menú en el celular | En la computadora (`lg:hidden`) |
| 3 | `#collapseSidebar` | Achicar el menú | En el celular (`hidden lg:flex`) |
| 4 | `[data-page-title]` | Dónde estás | — |
| 5 | `[data-cotizaciones-encabezado]` | El dólar | — (lo ve todo usuario con sesión, D-4) |
| 6 | `#btn-open-notificaciones` | Avisos | Sin `notificaciones.view` |
| 7 | `#btn-open-notas` | Notas rápidas | — |
| 8 | `#btn-open-ticket-panel` | Incidentes | Sin `tickets.view` |
| 9 | `#btn-ayuda` | ¿Cómo funciona? | — |
| 10 | `[data-user-menu-toggle]` | Tu usuario | — |

Ningún paso es `Opcional`: los recorridos de pantalla saltan solos lo que no se ve (`erp-recorrido.js`, `visible()`), como
`moneda-cotizaciones`. En una vista cualquiera se ven 8 de los 10.

**Ids que faltan en el layout** (no se tocó `_Layout.cshtml`; los dueños son el coordinador):

| Elemento | Dónde | Ancla propuesta | Para qué |
|---|---|---|---|
| Logo «Inicio» del menú | `Views/Shared/_Layout.cshtml:116` (`<a asp-controller="Home" … title="TheBuryProject — Inicio">`) | `data-ayuda-ancla="layout-inicio"` | Un paso propio «Volver al Inicio»; hoy lo explica el paso del menú |
| Navegación del menú | `Views/Shared/_Layout.cshtml:139` (`<nav aria-label="Menú principal">`) | `data-ayuda-ancla="layout-modulos"` | Señalar solo los módulos; hoy el paso 1 marca la barra lateral entera (marca, versión y botón de plegar) |
| Pestañas de cada módulo | `_ModuloTabs` | — | No se dibujan en `Ayuda/Index`: el paso 4 las nombra en el texto. Un paso propio necesitaría que el recorrido empiece en otra pantalla |

### Guía común `planillas-importar-exportar` (módulo `inicio`)

«Importar y exportar con una planilla», parcial `Views/Ayuda/Guias/Inicio/_PlanillasImportarExportar.cshtml`. Pantallas:
`Cliente/Index`, `Proveedor/Index`, `Catalogo/Index`.

**Listados con «Importar / Exportar»** (`PlanillasMenuViewComponent`, confirmado en el código):

| Listado | Vista | Entidad |
|---|---|---|
| Clientes | `Views/Cliente/_ClientesResultados.cshtml:107` | Cliente |
| Proveedores | `Views/Proveedor/Index_tw.cshtml:80` | Proveedor |
| Inventario › Productos | `Views/Catalogo/_Productos.cshtml:96` | Producto (con precios y stock contado) |
| Inventario › Categorías | `Views/Catalogo/_Categorias.cshtml:19` | Categoria |
| Inventario › Marcas | `Views/Catalogo/_Marcas.cshtml:16` | Marca |

**Permisos** (alcanza uno): `clientes.export`, `clientes.importar`, `proveedores.export`, `proveedores.importar`, `productos.export`,
`productos.importar`, `movimientos.create`. Es el conjunto mínimo que cubre `PlanillasUi.VeElMenu`: bajar exige ver + exportar; subir,
ver + `importar` + crear o editar; categorías y marcas van con los de productos; la planilla de precios exige `productos.export`; la de
stock, `movimientos.view` + `movimientos.create`. Como el catálogo combina con «alguno», quien tenga solo `movimientos.create` sin
`movimientos.view` ve la guía sin ver el menú: caso raro, aceptado. El parcial explica las planillas de precios y de stock solo a quien
puede usarlas (`PlanillasUi.PuedeCambiarPrecios` y `PuedeCargarStock`), como la ventana «?». En el manual de otro rol (`?rol=`) esas dos
partes siguen al usuario que mira, igual que `_DiferenciasCambio`.

**Conflicto con `AyudaCatalogoTests` (cambiado a propósito, revisalo):** `CadaGuia_TieneModuloParcialYPermisos` exigía que una guía de
`inicio` no tenga permisos. La ficha pide que la guía refleje quién usa el menú, así que la prueba suma una excepción nombrada
(`GuiasGeneralesConPermisos = ["planillas-importar-exportar"]`, `TheBuryProyect.Tests/Unit/AyudaCatalogoTests.cs:19,46-52`): el resto de
las guías generales sigue sin permisos y las de módulo siguen pidiéndolos. También se actualizó el comentario de
`CatalogoAyuda.ModuloGeneral` (`Helpers/Ayuda/CatalogoAyuda.cs:103-106`). Alternativa, si preferís no tener la excepción: dejar la guía
sin permisos (la vería todo usuario, también quien no tiene el menú) y revertir esos dos cambios.

**Diálogos donde va (los agrega el coordinador):** `Views/Cliente/_AyudaClientes.cshtml`, `Views/Catalogo/_AyudaInventario.cshtml` y
`Views/Proveedor/_AyudaProveedores.cshtml` (los tres se incluyen en su listado: `Cliente/Index_tw.cshtml:268`,
`Catalogo/Index_tw.cshtml:186`, `Proveedor/Index_tw.cshtml:99`). `_AyudaClientes` y `_AyudaProveedores` también se dibujan en otras
pantallas (Calidad de datos, Créditos, el detalle del proveedor), donde la guía de planillas sobraría; quizá convenga sumarla con una
condición o solo en el listado. Dos cosas antes de sumarla:

1. `ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio` exige que toda pestaña sea del módulo del diálogo
   (`Assert.All(pestanas, c => Assert.Equal(modulo, …))`): hay que aceptar también `CatalogoAyuda.ModuloGeneral`.
2. `PlanillaStockHttpTests.cs:246` comprueba que `/Catalogo` no diga «Importar stock contado» a un usuario con `movimientos.create` sin
   `movimientos.view`: con el parcial condicional no lo dice (sin `PuedeCargarStock` no se dibuja esa parte), pero conviene correr
   `PlanillaStockHttpTests` y `PlanillasHttpTests` después de sumarla al diálogo de Inventario.

Se superpone con `clientes-planillas` (módulo clientes): la común explica el menú en los cinco listados; la de Clientes puede quedar como
el detalle de las columnas de clientes o retirarse. Filas de `cobertura.md` que tienen que nombrarla: 103 (Clientes), 176 (Inventario,
«Artículo común»), 186 (Categorías y marcas, «sin … planillas») y 208 (Proveedores, «Artículo común»).

## Tareas sin recorrido y por qué

| Tarea | Motivo |
|---|---|
| Pasar los precios a dólares o volver a pesos | Irreversible: cambia todos los precios juntos. La vista previa ya es el paso a paso y la guía la recorre |
| Elegir qué pasa con los precios cuando cambia el dólar | Uno o dos pasos evidentes: «Cambiar» → elegir → «Guardar» |
| Actualizar los precios al dólar de hoy | Irreversible (recalcula todos los precios juntos) y depende del estado: el botón aparece solo con los precios en dólares y un dólar de hoy distinto del aplicado |
| Consultar el historial y las consultas a la fuente | Solo consulta; `moneda-cotizaciones` ya señala «Historial» y «Consultas a la fuente» |
| Cargar la cotización a mano | Sigue sin recorrido de tarea propio: cada guía tiene un solo recorrido y `actualizar-cotizacion` ya lleva el de pantalla. Para sumarlo habría que pasar `moneda-cotizaciones` a otra guía (por ejemplo `historial-del-dolar`) y darle a `actualizar-cotizacion` uno de tarea. Queda como propuesta |
| Importar y exportar con una planilla | «Propuesto (tarea)»: necesita anclas en el componente compartido `Views/Shared/Components/PlanillasMenu/Default.cshtml` (el botón «Importar / Exportar», «Importar planilla…», el campo del archivo, «Subir y revisar»), fuera de esta ficha. El recorrido terminaría en «Subir y revisar» sin tocarlo |

## Filas reescritas para `cobertura.md`

### Sección 1. Para empezar (inicio)

Texto de arriba de la tabla: «Módulo general de la ayuda (`CatalogoAyuda.ModuloGeneral`): sin permisos, lo ve cualquiera con sesión,
salvo la guía común de planillas, que pide los permisos del menú «Importar / Exportar». Entrar y salir: sección 14.»

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Moverse con el menú lateral y las pestañas de cada módulo (plegar el menú; botón de menú en el teléfono) | `_Layout`, `_ModuloTabs` | con sesión | primeros-pasos | `menu-y-encabezado` (de pantalla, empieza en `Ayuda/Index`; pasos «El menú», «El menú en el celular», «Achicar el menú», «Dónde estás») | P-cat | — |
| Reconocer la barra de arriba: el nombre de la pantalla, el dólar, la campana, «Notas rápidas», «Incidentes», «¿Cómo funciona?» y tu usuario | `_Layout`, `DolarCotizacion/Encabezado` | con sesión (la campana, `notificaciones.view`; «Incidentes», `tickets.view`) | primeros-pasos (sección «La barra de arriba», nueva) | `menu-y-encabezado` (pasos 4 a 10) | P-cat | — |
| Pedir ayuda: «¿Cómo funciona?», «Recorrer esta pantalla» y el centro de ayuda con su buscador | `#btn-ayuda` de `_Layout`, `Ayuda/Index`, panel general | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir o guardar en PDF el manual: «Manual para imprimir» → «Imprimir o guardar como PDF»; «Imprimir esta guía» | `Ayuda/Manual`, `Ayuda/Guia` | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | Parcial — `AyudaManualHttpTests` y PDF con Playwright (2026-12-29); texto sin verificar contra la pantalla | — |
| Saber por qué no ves un módulo, un botón o una guía | todas | con sesión | primeros-pasos | No requiere: solo consulta | P-cat | — |
| Importar y exportar con una planilla: «Importar / Exportar» → «Exportar a Excel» o «Exportar en CSV»; «Importar planilla…» → «Bajá la planilla», «¿Qué columnas?», «Elegí el archivo» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla»; «Importar precios…»; «Importar stock contado…»; «Deshacer la planilla»; el «?» del menú | `PlanillasMenu` de `Cliente/Index`, `Proveedor/Index` y `Catalogo/Index` (Productos, Categorías, Marcas); `Planillas/Lote*` | alguno de `clientes`, `proveedores` o `productos` `.export` / `.importar`, o `movimientos.create`; precios: `productos.export` + `precios.view` + `precios.importar` + `precios.apply`; stock: `movimientos.view` + `movimientos.create` | planillas-importar-exportar | Propuesto (tarea): faltan anclas en el componente compartido `PlanillasMenu/Default.cshtml` | P-cat | Recorrido; sumarla a los diálogos de Clientes, Inventario y Proveedores |

### Sección 11. Dólar (Moneda)

Texto de arriba de la tabla: «Configuración › Dólar: Dólar de hoy · Ajustes · Precios en dólares · Historial (`ConfiguracionMoneda/Index`,
`Helpers/NavegacionConfiguracion.cs:45-50`). Guías y recorrido en `Helpers/Ayuda/Modulos/AyudaMoneda.cs`. Diálogo «¿Cómo funciona el
dólar en el sistema?» (`ConfiguracionMoneda/_AyudaMoneda`), con seis guías en tres grupos: con `moneda.view` solo se ven cuatro, en
pestañas; con los permisos de precios, las seis en la lista «¿Qué querés hacer?».»

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Ver qué dólar usa el sistema y si está al día | Dólar de hoy; encabezado | `moneda.view` | actualizar-cotizacion | `moneda-cotizaciones` (de pantalla) | P-cat | — |
| Actualizar la cotización: «Actualizar ahora» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | P-cat | — |
| Cargar la cotización a mano y quitarla: «Cargar a mano» (valor y motivo); «Quitar el valor a mano» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | P-cat | — |
| Resolver un valor por revisar: «Hay un valor por revisar» → «Revisar» → aceptarlo o no | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | No requiere: irreversible (aceptarlo cambia el dólar que usa el sistema) | P-cat | — |
| Cambiar la actualización automática: frecuencia, vigencia y variación que pide revisión → «Cambiar» | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Actualización automática») | P-cat | — |
| Fijar el tope del vuelto en dólares billete, con motivo | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Vuelto cuando pagan con dólares») | P-cat | — |
| Pasar los precios a dólares o volver a pesos: «Pasar los precios a dólares» → «Activar la dolarización»; «Dejar de seguir al dólar» → «Volver a precios en pesos» → «Revertir a pesos»; si se confirmó por error, «Ver importes» → «¿Se confirmó por error? Recuperar el estado anterior» | Precios en dólares; `ConversionMoneda/VistaPrevia`, `Detalle`, `Recuperar` | `moneda.activate` | precios-en-dolares | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: irreversible (cambia todos los precios juntos) | P-cat | — (U-nuevo-1, aparte) |
| Elegir qué pasa con los precios cuando cambia el dólar: «Cuando cambia el dólar» → «Cambiar» → «¿Qué pasa con los precios?» → «Guardar» | Precios en dólares | `moneda.configure` | cuando-cambia-el-dolar | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: uno o dos pasos evidentes | P-cat | — |
| Actualizar los precios al dólar de hoy: «Actualizar los precios al dólar de hoy» → «Aplicar la cotización a los precios» → «Aplicar la cotización»; los cambios hechos solos; «Cambios de precios por el dólar» → «Ver importes» | Precios en dólares; `ConversionMoneda/VistaPrevia`, `Detalle` | `moneda.revalue` (ver los cambios: `moneda.view`) | cuando-cambia-el-dolar | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: irreversible (recalcula todos los precios juntos) | P-cat | — (U-nuevo-1, aparte) |
| Consultar el historial y las consultas a la fuente: «Todas» / «Oficial» / «Blue», «Columnas», «Más viejas», «Consultas a la fuente» | Historial | `moneda.view` | historial-del-dolar | `moneda-cotizaciones` (pasos «Historial» y «Consultas a la fuente») | P-cat | — |
| Entender las tres monedas y pactar una venta en dólares: «Moneda de la venta», «Moneda de cobro», «Pactar en dólares» | Dólar de hoy, `Venta/Create`, `Venta/Edit` | `moneda.view` o `ventas.view`; pactar: `ventas.pactardolares` | tres-monedas | No requiere: solo consulta | P-cat | — |

La fila «Decidir qué pasa con los precios…» de antes se partió en dos («Elegir…» y «Actualizar…»): tenían permisos distintos
(`moneda.configure` para «Cambiar», `moneda.revalue` para aplicar; la fila vieja decía solo `moneda.revalue`).

### Filas del resumen

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 1. Para empezar (inicio) | 6 | 6 | 0 | 0 | 2 | 0 | 1 | 3 | 0 | 1 |
| 11. Dólar (Moneda) | 11 | 11 | 0 | 0 | 9 | 0 | 0 | 2 | 0 | 0 |

Diferencia contra la fila **Total** de hoy (sin contar las tandas paralelas de Inventario y Proveedores): tareas +3 (155), artículo
completo +6 (139), parcial −3 (7), sin artículo = (9), recorrido de pantalla +3 (18), de tarea hecho = (22), de tarea propuesto = (27:
sale el del menú, entra el de planillas), no requiere = (91), verificadas = (27), con pendiente −2 (49).

Catálogo: +4 guías (3 de Moneda y la de planillas), +1 recorrido de pantalla (`menu-y-encabezado`), ningún diálogo nuevo (el de Moneda
pasa de 3 a 6 guías).

## Problemas de usabilidad nuevos (para `usabilidad.md`)

| Id provisorio | Módulo | Problema | Dónde | Qué hace la ayuda |
|---|---|---|---|---|
| U-nuevo-1 | Dólar | El mismo paso tiene dos nombres: el botón dice «Pasar los precios a dólares» y la vista previa se titula «Activar la dolarización» (con la palabra técnica «dolarización»); «Volver a precios en pesos» abre «Revertir a pesos»; «Actualizar los precios al dólar de hoy» abre «Aplicar la cotización a los precios», con el botón «Aplicar la cotización» | `Views/ConfiguracionMoneda/_DolarPrecios.cshtml:56,61,98`; `Views/ConversionMoneda/VistaPrevia_tw.cshtml:9,11,13` | Las guías nombran los dos: el botón y el título que se abre |
| U-nuevo-2 | Dólar | Columnas con jerga: «Referencia USD» en la vista previa y el detalle, y «USD antes» en el detalle | `Views/ConversionMoneda/VistaPrevia_tw.cshtml:129`; `Views/ConversionMoneda/Detalle_tw.cshtml:76-77` | La guía dice «en pesos y en dólares» sin citar la columna |
| U-nuevo-3 | Inventario y Dólar | La pantalla de precios por producto (`PreciosDolares/Index`) se titula «Precios en dólares», igual que la pestaña de Configuración › Dólar: dos lugares con el mismo nombre | `Views/PreciosDolares/Index_tw.cshtml:29`; `Helpers/NavegacionConfiguracion.cs:47` | La guía la nombra por su botón, «Ver precios por producto» |
| U-nuevo-4 | Planillas | La ventana «?» manda a «Configuración › Moneda › Precios en dólares»: el grupo se llama «Dólar» | `Views/Shared/Components/PlanillasMenu/_Ayuda.cshtml:99`; `Helpers/NavegacionConfiguracion.cs:43` | La guía común dice «Precios en dólares» |

**Error de la ayuda (candidato a E-n):** la guía `clientes-planillas` dice «tocá <strong>«Subir planilla»</strong>» después de «Elegí el
archivo», pero en la ventana del listado el botón es «Subir y revisar» (`Views/Shared/Components/PlanillasMenu/Default.cshtml:175`);
«Subir planilla» existe solo en la versión sin ventana de `_PlanillaPasos` (`Views/Shared/_PlanillaPasos.cshtml:214`, Calidad de datos),
por eso `AyudaRotulosTests` no lo detecta. Está en `Views/Ayuda/Guias/Clientes/_Planillas.cshtml:19`, fuera de esta ficha.

## Pruebas

En el worktree, contra 6ba9dd10 más estos cambios:

| Prueba | Resultado |
|---|---|
| `dotnet build TheBuryProyect.csproj` | Correcta, 0 errores (1 advertencia previa: `Views/OrdenCompra/Create_tw.cshtml(50,87)` CS8602) |
| `AyudaCatalogoTests`, `AyudaRotulosTests`, `AyudaManualHttpTests`, `AyudaModulosEjemplosTests` | 61 de 61 |
| Pantallas tocadas: `MonedaConfiguracionPantallaHttpTests`, `MonedaCotizacionesHttpTests`, `DolarHoyUiTests`, `NavegacionConfiguracionTests`, `DolarizacionHttpTests`, `PermisosDolaresHttpTests`, `CriteriosYPermisosDolaresTests`, `CotizacionesEncabezadoHttpTests`, `CotizacionesEncabezadoTests`, `MonedaVisualizacionTests`, `LayoutUiContractTests`, `PlanillasHttpTests`, `PlanillaStockHttpTests` | 238 de 238 |
| `Arquitectura`, `Contract`, `Convencion` | 992 de 992 |
| `git diff --check` | Limpio |

Se compararon los textos de las guías nuevas (cuerpo, título y resumen) con los 860 `Assert.DoesNotContain` de las pruebas: ninguno los
contradice en una página donde se dibujan. Specs E2E con las URLs tocadas: `e2e-ayuda/capturas.spec.js` (captura de `/ConfiguracionMoneda`,
espera `#vigente-titulo`), `e2e-js/glob03b-cotizacion-ml.spec.js` (lee `_DolarHoy.cshtml`, no la tocada) y los arneses
`e2e-js/ayuda-buscador-recorrido.spec.js` y `ayuda-recorrido-tarea.spec.js` (contratos de `_AyudaGeneral` y `_DialogoGuias`, sin cambios).
Ninguno usa `getByText` sin acotar sobre textos que citan las guías. No se corrieron.

## Lo que no pude comprobar

- El recorrido `menu-y-encabezado` en el navegador: qué pasos salta a 390 y a 1366, y que el resaltado de `#sidebar` (la barra entera) se
  vea bien con el menú plegado.
- Las guías contra la pantalla real, sobre todo los estados que dependen de datos: la vista previa con bloqueos, «Para revisar», la
  recuperación y la notificación «La cotización no se aplicó a los precios».
- El diálogo de Moneda con seis guías (lista agrupada) y con cuatro (pestañas).
- Capturas: pendientes.
