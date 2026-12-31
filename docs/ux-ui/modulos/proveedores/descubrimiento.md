# Proveedores: descubrimiento técnico y de procesos

> Estado al 2026-12-31, **antes del rediseño** (reevaluación integral, METODOLOGIA.MD §1.4). Lo escribieron los agentes 1 (técnico), 2 (procesos y permisos), el de descubrimiento indirecto y los agentes 6 y 8 (frontend y Modern Web Guidance), en solo lectura, sobre `main` 2fddc6c3. Las citas `archivo:línea` son de ese commit y relativas a la raíz del repositorio. Ningún agente leyó auditorías ni propuestas previas del módulo: el cruce con el historial lo hizo al final la revisión independiente (agente 7, en [diagnostico.md](diagnostico.md)). Lo visto en pantalla y lo que no se pudo validar está en [cobertura.md](cobertura.md); el diagnóstico, en [diagnostico.md](diagnostico.md); la propuesta, en [plan.md](plan.md).

**Alcance.** El módulo Proveedores del menú (`Helpers/NavegacionModulos.cs:126-133`) tiene cuatro pestañas:

| Pestaña | Interfaces | Permiso de la pestaña |
|---|---|---|
| Proveedores | PRV-01 a PRV-22 | `proveedores.view` |
| Órdenes de compra | OC-01 a OC-22 | `ordenescompra.view` |
| Cuentas por pagar | CXP-01 a CXP-24 | `cuentasporpagar.view` |
| Tesorería | TES-01 a TES-08 | `tesoreria.view` |
| Transversales | TRV-01 a TRV-03 | — |

Clasificación de cada interfaz y de cada referencia: **A** propia, **B** compartida, **C** dependencia necesaria, **D** relacionada y fuera de alcance, **E** posible obsoleta o duplicada (resumen en [cobertura.md](cobertura.md) §1).

**Límites de la evidencia.** Cada parte dice qué no verificó. Las afirmaciones sobre comportamiento salen de la lectura del código; las que se confirmaron o se refutaron en pantalla están marcadas en [cobertura.md](cobertura.md) y en [diagnostico.md](diagnostico.md).

## Parte 1. Inventario técnico de las cuatro pestañas (agente 1)

- **Agente:** A1, descubrimiento técnico, solo lectura.
- **Fuente:** el código de `la raíz del repositorio` en `origin/main` 2fddc6c3.
- **Lo que no hice:** no corrí la app, no modifiqué archivos del repo y no leí auditorías ni propuestas previas.
- **Alcance:** las cuatro pestañas del módulo según `Helpers/NavegacionModulos.cs:126-133`:
  - Proveedores (`proveedores.view`);
  - Órdenes de compra (`ordenescompra.view`);
  - Cuentas por pagar (`cuentasporpagar.view`);
  - Tesorería (`tesoreria.view`).

  Incluye todos sus controladores, vistas, parciales y scripts, más el encabezado compartido `_ProveedorContexto`.
- **Fuera de alcance (lo cubren otros agentes):**
  - referencias desde otros módulos;
  - el interior de «Importar / Exportar» y de «Calidad de datos»;
  - RMA y cheques sin pantalla;
  - pruebas;
  - procesos de negocio;
  - arquitectura CSS y JS.

### Cómo leer este informe

- **Pantalla:** tiene URL propia.
- **Componente:** vive dentro de una pantalla (drawer, `<dialog>`, popover, plegable `<details>`, región parcial, estado vacío). No tiene URL propia.
- **Permisos:** se escriben `modulo.accion`. La clase del controlador ya exige el permiso `view` de su pestaña.
- **Conteos de clics:** todos están **derivados del código**. No los medí en el navegador.
- **Celda que no aplica:** se marca «—».

### 1. Cantidad de interfaces

| Área | Pantallas con URL | Componentes sin URL | Total |
|---|---|---|---|
| PRV (Proveedores, ficha y encabezado de contexto) | 2 (más 3 rutas de compatibilidad y 4 endpoints JSON) | 18 | 22 |
| OC (Órdenes de compra) | 6 (Index general, Index en contexto, Create, Edit, Details, Delete) más 1 GET de compatibilidad | 15 | 22 |
| CXP (Cuentas por pagar) | 13 vistas de acción (Index, Crear, Detalle, Pagar, Pago, Anticipar, Anticipo, AplicarAnticipo, ImputarNotaCredito, EstadoCuenta, Antiguedad; Crear, Pagar y Anticipar tienen dos pasos) | 11 | 24 |
| TES (Tesorería) | 3 (Index, Crear, Editar) | 5 | 8 |
| TRV (transversales) | — | 3 | 3 |
| **Total** | | | **79** |

### 2. Matriz de cobertura

#### 2.1 Proveedores (PRV)

| ID | Pantalla o componente | Funcionalidad | URL y parámetros | Controlador.Acción (GET/POST) y permiso | Archivo principal | Cómo se llega | Destinos | Acciones disponibles | Condiciones | Estados posibles | Componentes compartidos | Campos de formulario |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| PRV-01 | Listado de proveedores | Buscar, filtrar y abrir proveedores; alta; menú de fila | `/Proveedor` o `/Proveedor/Index?searchTerm=&estado=activos\|inactivos\|todos&orderBy=&orderDirection=asc&pageNumber=1` (25 por página) | `Proveedor.Index` GET, `proveedores.view` (ProveedorController.cs:42) | Views/Proveedor/Index_tw.cshtml:1-115 | Menú lateral «Proveedores» (grupo «Gestión»); pestaña «Proveedores» de la barra del módulo; miga «Proveedores» de `_ProveedorContexto.cshtml:21` | PRV-13 (fila, nombre o «Ver»); PRV-08; PRV-09; PRV-07; menú PRV-20; aviso PRV-19 | «Buscar», «Nuevo proveedor», «Importar / Exportar», enlace de Calidad de datos, «¿Cómo funciona?» | «Nuevo proveedor» (Index_tw.cshtml:89) requiere `proveedores.create` y que haya filas, un filtro o inactivos ocultos (si no, aparece en el estado vacío). «Importar / Exportar» se oculta si hay error de carga. | Con datos; vacío (PRV-05); error (PRV-04); toasts de TempData Success, Warning y Error | `_ModuloTabs`, `erp-listado.js`, CalidadDatosAviso, PlanillasMenu, `_ProveedorModales`, `_AyudaProveedores`, `modal-form-base.js` | `searchTerm` (search, opcional, placeholder «Nombre, CUIT o email»); ocultos `estado`, `orderBy`, `orderDirection` |
| PRV-02 | Región parcial de búsqueda en vivo | Reemplaza resultados mientras se escribe, sin recargar | El mismo GET con `&parcial=true` (devuelve `_ProveedoresResultados`) | `Proveedor.Index` GET con `parcial` | Views/Proveedor/_ProveedoresResultados.cshtml (`#proveedores-resultados`); wwwroot/js/erp-listado.js:17-44 | Escribir en `searchTerm` y esperar 450 ms | La misma región; `history.replaceState` con la consulta; evento `listado:resultados` | — | La página vuelve a 1 porque el `pageNumber` no viaja en el formulario. Si la respuesta falla, se hace un submit normal. | Ocupado (`aria-busy`); reemplazada; error, que pasa a una navegación completa | `erp-listado.js`, `planillas-menu.js` (toma el filtro nuevo) | — |
| PRV-03 | Filtros rápidos, «Ordenar» y paginación | Activos, Inactivos y Todos con conteo; orden; páginas | `estado`, `orderBy` y `orderDirection`; `pageNumber` | — | _ProveedoresResultados.cshtml:50, :104 («Ordenar»), :235 y :242 («Anterior», «Siguiente») | Están dentro de PRV-01 y PRV-02 | El mismo listado con la consulta cambiada | «Activos (n)», «Inactivos (n)», «Todos (n)»; selector «Ordenar» (Nombre A-Z, Nombre Z-A, CUIT menor, CUIT mayor); «Quitar la búsqueda» (:120); «Anterior», «Página X de Y», «Siguiente» | «Ordenar» se muestra solo si el total es mayor que 1. `proveedor-index.js` traduce el selector a `orderBy` y `orderDirection`. | Filtro activo marcado; una página o varias | — | `filtro-orden` (select) |
| PRV-04 | Error de carga del listado | Aviso cuando falla la consulta | — | `Proveedor.Index`, con `ErrorCarga` en el modelo | _ProveedoresResultados.cshtml:79-86 | Excepción en el servicio | «Reintentar» pide la misma URL | «Reintentar» | `ErrorCarga = true` | «No pudimos cargar los proveedores» | — | — |
| PRV-05 | Estados vacíos del listado (4) | Explican por qué no hay filas | — | — | _ProveedoresResultados.cshtml:253, :269, :280, :285, :293 | Filtro o búsqueda sin resultados; base sin proveedores | `estado=inactivos`; listado sin búsqueda; PRV-08 | «Ver los inactivos», «Quitar la búsqueda», «Nuevo proveedor» | Según el filtro y la búsqueda | «No hay proveedores activos [con esta búsqueda]»; «Ningún proveedor coincide»; «No hay proveedores inactivos»; «Todavía no cargaste proveedores» | — | — |
| PRV-06 | Menú «Más» de fila | Acciones secundarias por proveedor | — (popover `proveedor-mas-{id}`) | — | _ProveedoresResultados.cshtml:148-218 | Botón «Más» de la columna Acciones | PRV-09; PRV-07 | «Editar proveedor» (`proveedores.update`), «Eliminar proveedor» (`proveedores.delete`) | El menú aparece si hay al menos una de las dos acciones. Toda la fila es clicable (`data-row-href`, :149, `proveedor-index.js`). | Abierto y cerrado | Popover `.erp-menu` | — |
| PRV-07 | Confirmación «Eliminar proveedor» | Confirma la baja antes del POST | POST `/Proveedor/Delete/{id}` | `Proveedor.Delete` POST, `proveedores.delete` (ProveedorController.cs:305) | _ProveedoresResultados.cshtml:211-217 (`data-confirm`, `data-confirm-title`, `data-confirm-label`) | PRV-06 → «Eliminar proveedor» | PRV-01 **sin filtros** (ProveedorController.cs:330), con toast | «Eliminar» y cancelar (diálogo compartido) | El servicio bloquea la baja si tiene OC, cheques vigentes o saldo | Texto: «Se da de baja a «X». No se puede si tiene órdenes de compra, cheques vigentes o saldo en la cuenta corriente.»; luego éxito o error | `csp-actions.js` y `TheBury.confirmAction` (shared-ui.js); `data-prevent-double-submit` | — |
| PRV-08 | Drawer «Nuevo proveedor» | Alta por AJAX | POST `/Proveedor/CreateAjax` (JSON) | `Proveedor.CreateAjax` POST, `proveedores.create` (:175) | Views/Proveedor/_ProveedorModales.cshtml:13-47 (`#modal-crear-proveedor`, `div role=dialog`); wwwroot/js/proveedor-crear-modal.js | PRV-01 «Nuevo proveedor»; estado vacío «Nuevo proveedor» | `location.reload()` sobre la misma URL, que conserva los filtros; toast «Proveedor creado: {RazonSocial}» | «Cancelar», «Guardar proveedor», cerrar con Esc | Solo en el listado (la ficha no renderiza el drawer de alta) | Limpio; con cambios (PRV-12); resumen «Revisá los campos marcados»; errores por campo; errores de permiso, sesión y red de `modal-form-base.js` | `modal-form-base.js`, `_ProveedorFormFields` | Ver PRV-10. Obligatorios: `RazonSocial` (texto, máx. 200) y `Cuit` (11 dígitos, regex `^\d{11}$`). `Activo` (checkbox, marcado por defecto). |
| PRV-09 | Drawer «Editar proveedor» | Modificar por AJAX | GET `/Proveedor/GetEditData/{id}` y POST `/Proveedor/EditAjax` | `GetEditData` GET (:217) y `EditAjax` POST (:262), `proveedores.update` | _ProveedorModales.cshtml:55-96 (`#modal-editar-proveedor`, overlay «Cargando datos…» :72); wwwroot/js/proveedor-editar-modal.js | PRV-06 «Editar proveedor»; PRV-15 o PRV-16 «Editar proveedor» (solo en Resumen) | `location.reload()` y toast «Proveedor actualizado: {RazonSocial}» | «Cancelar», «Guardar cambios» | Si falla la carga: «No se pudo cargar el proveedor.» | Cargando; listo; con cambios; errores (por ejemplo «Ya existe otro proveedor con este CUIT»); «No se pudo preparar el selector de productos. Recargá la página e intentá de nuevo.» | Ídem PRV-08 | Los mismos de PRV-10, más `Id` y `RowVersion` ocultos |
| PRV-10 | Plegables del formulario | Agrupan los datos opcionales | — | — | Views/Proveedor/_ProveedorFormFields.cshtml:44 («Dirección»), :78 («Qué le compramos»), :158 («Más datos y notas»), :189 («Proveedor activo») | Dentro de PRV-08 y PRV-09 | — | Abrir y cerrar cada `<details>`; buscador de localidad; checklists de categorías y marcas con filtro y «Solo marcadas» | El resumen del `<summary>` se completa con lo cargado (`data-prov-resumen`) | Cerrado; abierto; con resumen | Buscador de localidades (Q-44, compartido) | `Telefono` (50), `Email` (100, email). **Dirección:** `Direccion` (300), `Ciudad` (100, con buscador), `Provincia` (select, «Sin especificar»), `CodigoPostal` (10). **Qué le compramos:** productos, categorías y marcas. **Más datos y notas:** `NombreFantasia` (200), `Contacto` (200), `Aclaraciones` (2000). Ninguno es obligatorio. |
| PRV-11 | Selector de productos | Asocia productos y marca su categoría y marca | — | Usa los datos del formulario | wwwroot/js/proveedor-product-picker.js | PRV-10 «Qué le compramos» → «Buscar productos» | — | Elegir un resultado; chip «Quitar X» | Hasta 25 resultados | «Mostrando 25 de N. Escribí más para acotar la búsqueda.»; «Sin resultados para esta búsqueda»; aviso «También se marcó … en las listas de abajo; podés destildar lo que no corresponda.» | Dropdown en portal | Productos asociados (ids) |
| PRV-12 | Confirmación de descarte | Evita perder cambios al cerrar el drawer | — | — | wwwroot/js/modal-form-base.js | Cerrar, Esc o «Cancelar» con el formulario modificado | Cierra o vuelve al drawer | Confirmar y volver | El formulario tiene cambios | «Hay cambios sin guardar. Si cerrás ahora, se pierden.» | `TheBury.confirmAction` | — |
| PRV-13 | Ficha del proveedor, pestaña Resumen | Datos, totales, productos asociados y acciones | `/Proveedor/Details/{id}` | `Proveedor.Details` GET, `proveedores.view` (:125). El saldo se carga solo con `cuentasporpagar.view` (:137). Los indicadores se ocultan sin `ordenescompra.view` y `cheques.view` (:154). | Views/Proveedor/Details_tw.cshtml:1-264 | PRV-01: fila, nombre o «Ver». Pestaña «Resumen» de PRV-17. «Proveedor:» en la ficha de la OC (Details_tw.cshtml:153). Enlace «Asociarlos desde el proveedor» del formulario de OC. | CXP-20 («Ver la cuenta corriente», :74); PRV-09; PRV-14; PRV-15, PRV-16 y PRV-17; Catálogo (enlace «Editar» de un producto) | «Ver la cuenta corriente»; la acción principal y «Más» del encabezado | Sin id: 404. Excepción: TempData «Error al cargar los detalles del proveedor. Intentá nuevamente.» y vuelta a PRV-01 sin filtros (:145-146). | «Le debés» o «Saldo a tu favor» con el permiso de CxP; si no, «Total en órdenes» como dato principal (:66, :81). Bloque «Datos del proveedor» o «Sin datos de contacto ni dirección cargados. Usá «Editar proveedor» para agregarlos.» (:164). «Cheques vigentes» solo si hay alguno. | `_ProveedorContexto`, CalidadDatosAviso (:59), `_ProveedorModales` (solo edición, :253), `_AyudaProveedores` | — |
| PRV-14 | Tabla AJAX «Productos que le compramos» | Lista los productos asociados con stock y costo | GET `/Proveedor/GetProductos/{id}` (JSON) | `GetProductos` GET, permiso de clase. Sin `productos.update` se oculta el Precio (:339). | Details_tw.cshtml:218-250; wwwroot/js/proveedor-detalles.js | Se carga sola en PRV-13 | Catálogo: `/Catalogo?searchTerm=&editarProducto=` (sale del módulo) | «Editar» por producto | Columna «Costo» con `productos.update`. «Editar» con `productos.view`, `productos.edit` y `cotizaciones.view`. | «Cargando productos…»; «No hay productos asociados a este proveedor.»; «No se pudieron cargar los productos. Recargá la página para reintentar.»; con filas y contador | — | — |
| PRV-15 | Encabezado de contexto del proveedor | Encabezado común con miga, nombre y una acción principal | — (parcial) | — | Views/Shared/_ProveedorContexto.cshtml:1-131 | PRV-13, OC-02 y CXP-20 | OC-10/11 (`Create?proveedorId`), CXP-13 (`Pagar?proveedorId`), PRV-09 | Principal, según permiso: «Nueva orden», si no «Registrar pago», si no «Editar proveedor» | La miga «Proveedores» exige `proveedores.view`. Varía por pestaña: el CUIT se muestra en Resumen y en Cuenta corriente, no en Órdenes; el chip Activo o Inactivo, solo en Resumen; «Editar proveedor», solo en Resumen (`MostrarEditar`). | Las tres variantes | — | — |
| PRV-16 | Menú «Más» del encabezado | Atajos con el proveedor ya elegido | — (popover `proveedor-contexto-mas`) | — | _ProveedorContexto.cshtml:70-110 | PRV-15 → «Más» | CXP-07 (`Crear?proveedorId`), CXP-13, CXP-16 (`Anticipar?proveedorId`), CXP-21 (`Antiguedad?proveedorId`), PRV-09 | «Nuevo comprobante» (`createinvoice`), «Registrar pago» (`pay`), «Registrar anticipo» (`pay`), «Antigüedad de deuda» (`cuentasporpagar.view`), «Editar proveedor» (si no es la principal) | `hayMas` | Abierto y cerrado | Popover | — |
| PRV-17 | Pestañas Resumen / Órdenes de compra / Cuenta corriente | Navegación de la ficha | `Proveedor/Details/{id}`; `OrdenCompra/Index?ProveedorId={id}`; `CuentaPorPagar/EstadoCuenta?proveedorId={id}` | Cada una con su permiso `view` | _ProveedorContexto.cshtml (nav `modulo-tabs`, `aria-current`) | PRV-15 | PRV-13, OC-02, CXP-20 | Las tres pestañas | Cada pestaña según su permiso | Una activa a la vez | Estilo `modulo-tabs`, sin `data-modulo-tab`: no recuerdan filtros | — |
| PRV-18 | Ayuda «¿Cómo funcionan los proveedores?» | Guías y recorridos | — (`<dialog id="ayuda-proveedores">`) | — | Views/Proveedor/_AyudaProveedores.cshtml | Botón del layout «¿Cómo funciona?» (`#btn-ayuda`, _Layout.cshtml:282) en PRV-01 y PRV-13 | Guías: cargar-un-proveedor, planillas-importar-exportar, orden-de-compra, proveedores-cuenta-corriente, proveedores-registrar-pago | Pestañas de guía, «¿Qué querés hacer?», «Mostrame cómo hacerlo» | — | Abierto y cerrado; recorrido Driver.js en curso | `_DialogoGuias`, `erp-ayuda.js` | — |
| PRV-19 | Aviso de Calidad de datos | Indica proveedores con datos para revisar | — (ViewComponent) | — | Index_tw.cshtml:76; Details_tw.cshtml:59 | Se muestra solo si hay problemas | Calidad de datos («Ver todos en Calidad de datos») | Enlace | (otro agente) | Visible u oculto | CalidadDatosAviso | — |
| PRV-20 | Menú «Importar / Exportar» | Planillas Excel y CSV | — (ViewComponent) | (otro agente) | Index_tw.cshtml:80 | PRV-01 | Exportar e importar; diálogo «?» | Excel, CSV, «Importar planilla», «?» | Oculto si hay `ErrorCarga` | (otro agente) | PlanillasMenu, `planillas-menu.js` | — |
| PRV-21 | Rutas GET de compatibilidad | Redirigen las URL viejas | `/Proveedor/Create`, `/Proveedor/Edit/{id}`, `/Proveedor/Delete/{id}` | `Create` GET :166, `Edit` GET :209, `Delete` GET :295 | ProveedorController.cs:166-298 | URL tipeada o enlace viejo | PRV-01 sin filtros. `Delete` GET agrega TempData Warning «La eliminación de proveedores se confirma desde el listado.» | — | — | — | — | — |
| PRV-22 | Endpoints JSON | Alimentan los drawers y la tabla | `CreateAjax`, `EditAjax`, `GetEditData`, `GetProductos` | ver PRV-08, PRV-09 y PRV-14 | ProveedorController.cs:175-408 | — | — | — | Errores JSON: «Ya existe un proveedor con este CUIT», «Error al crear el proveedor. Intentá nuevamente.», «Error al actualizar el proveedor. Intentá nuevamente.», «Error al obtener productos» (500) | — | — | — |

#### 2.2 Órdenes de compra (OC)

| ID | Pantalla o componente | Funcionalidad | URL y parámetros | Controlador.Acción (GET/POST) y permiso | Archivo principal | Cómo se llega | Destinos | Acciones disponibles | Condiciones | Estados posibles | Componentes compartidos | Campos de formulario |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| OC-01 | Listado general de órdenes | Buscar, filtrar y operar las OC | `/OrdenCompra?SearchTerm=&Vista=&Estado=&ProveedorId=&FechaDesde=&FechaHasta=&MarcaId=&ProductoTerm=&SoloVencidas=&OrderBy=&OrderDirection=&PageNumber=` (25 por página; por defecto FechaEmision descendente) | `OrdenCompra.Index` GET, `ordenescompra.view` (OrdenCompraController.cs:55) | Views/OrdenCompra/Index_tw.cshtml:1-146 | Menú lateral; pestaña «Órdenes de compra» de la barra; miga «Órdenes de compra» de OC-10, OC-15 y OC-20 | OC-15 (número o «Ver»); OC-10 («Nueva orden», :126); OC-04; OC-07 y OC-08 | «Buscar», «Más filtros (n)», «Nueva orden», «¿Cómo funciona?» | «Nueva orden» requiere `ordenescompra.create` y no se muestra en contexto (:121). Si el filtro trae `ProveedorId`, la pantalla **pasa a OC-02** (:58 del controlador; :21-22 de la vista). | Con datos; vacío (OC-06); error: toast «Error al cargar las órdenes de compra» con lista vacía (:91) | `_ModuloTabs`, `erp-listado.js`, `_AyudaOrdenCompra` | `SearchTerm` (search, máx. 100, placeholder «Número, proveedor u observaciones»); ocultos `Vista`, `Estado`, `OrderBy`, `OrderDirection` (y `ProveedorId` en contexto) |
| OC-02 | Listado en contexto de proveedor (pestaña «Órdenes de compra» de la ficha) | Las OC de un proveedor | `/OrdenCompra?ProveedorId={id}` y los demás parámetros de OC-01 | El mismo `Index`; `ProveedorEnContexto` (:58) | Index_tw.cshtml:20-23 (`SinBarraModulo`, `_ProveedorContexto` con `PestanaProveedor.Ordenes`) | PRV-17 «Órdenes de compra». También **cualquier filtro por proveedor del listado general** (OC-04 → «Aplicar filtros»). | Igual que OC-01, más PRV-15 a PRV-17 | La principal del encabezado («Nueva orden», etc.); el menú del encabezado | Sin barra del módulo y sin selector de proveedor en «Más filtros». «Quitar filtros» conserva el `ProveedorId`. | Vacío: «Este proveedor todavía no tiene órdenes de compra» | `_ProveedorContexto`; ayuda de OC (no la de proveedores) | Igual que OC-01 |
| OC-03 | Región parcial de búsqueda en vivo | Igual que PRV-02 | `…&parcial=true` (`_OrdenesResultados`) | `Index` con `parcial`; un error devuelve 500 | Views/OrdenCompra/_OrdenesResultados.cshtml (`#ordenes-resultados`); erp-listado.js | Escribir en `SearchTerm` (Index_tw.cshtml:50) | La misma región, con `replaceState` | — | Vuelve a la página 1 | Ocupado, reemplazada, error | `erp-listado.js` | — |
| OC-04 | Popover «Más filtros» | Filtros avanzados | Los parámetros de OC-01 | — | Index_tw.cshtml:75-117 (`#oc-filtros`, popover) | Botón «Más filtros (n)» | OC-01 u OC-02 filtrado | «Aplicar filtros» | El selector de proveedor no aparece en contexto | n = filtros del panel activos | Popover `.erp-menu` | `FechaDesde` («Emitida desde», date), `FechaHasta` (date), `ProveedorId` (select, «Todos»), `MarcaId` (select, «Todas»), `ProductoTerm` (texto), `SoloVencidas` (checkbox, «Solo las que tienen la entrega vencida», :111). Ninguno es obligatorio. |
| OC-05 | Filtros rápidos, línea de aplicados, total y paginación | Vistas por etapa con conteos | `Vista=PorEnviar\|Esperando\|Recibidas\|Canceladas`; `PageNumber` | — | _OrdenesResultados.cshtml:46-75, :88, :145, :155-163 | Dentro de OC-01 y OC-02 | El mismo listado | «Todas», «Por enviar», «Esperando mercadería», «Recibidas», «Canceladas» (con conteo); «Quitar filtros»; «Anterior», «Página X de Y», «Siguiente» | Los enlaces conservan los demás parámetros (sin `PageNumber` ni `parcial`, :13) | «Total, sin contar las canceladas» | — | — |
| OC-06 | Estados vacíos | Explican la falta de filas | — | — | _OrdenesResultados.cshtml:97-110 | Sin resultados | Listado sin filtros | «Quitar filtros» | Según búsqueda, vista o contexto | «No encontramos órdenes con esa búsqueda»; un texto por vista (por ejemplo «No hay órdenes esperando mercadería»); «Este proveedor todavía no tiene órdenes de compra»; «Todavía no hay órdenes de compra» | — | — |
| OC-07 | Fila con acción principal y confirmación | Avanza la OC desde el listado | POST `/OrdenCompra/CambiarEstado` (`id`, `nuevoEstado`, `desdeIndex=true`) | `CambiarEstado` POST, `ordenescompra.update`. Recibida exige además `receive` y Cancelada exige `cancel` (:383-400). | Views/OrdenCompra/_OrdenCompraFila.cshtml:60-84 | Fila de OC-01 u OC-02 | «Recibir mercadería» lleva a OC-15 `#recibir` (abre OC-18). Un cambio de estado vuelve a **OC-01 sin filtros, sin vista, sin página y sin proveedor** (:386). | «Recibir mercadería», «Marcar como enviada», «Marcar como confirmada» o «Ver» (`PrincipalEnListado`, sin «Registrar factura») | Según `OrdenCompraAccionesUi` y los permisos | Confirmación de tono primario: «La orden {n} pasa a {Estado}. Esto no se puede volver atrás; si te equivocaste, podés cancelarla.» (sin la última frase si el usuario no puede cancelar). Toasts de éxito y error. | `csp-actions.js` (`data-confirm-*`) | Ocultos `id`, `nuevoEstado`, `desdeIndex` |
| OC-08 | Menú «Más» de fila | Acciones secundarias de la OC | — (popover `oc-mas-{id}`) | Ver cada acción | _OrdenCompraFila.cshtml:86-158 | Botón «Más» de la fila | OC-15; OC-12; OC-07 (en tránsito); CXP-07 (`Crear?ordenCompraId`, :125); OC-09; OC-20 | «Ver orden», «Editar», «Marcar en tránsito», «Registrar factura», «Cancelar orden», «Eliminar» | «Editar» en Borrador y Enviada (`update`). «Registrar factura» si el estado no es Borrador ni Cancelada (`cuentasporpagar.createinvoice`). «Cancelar» en estados no terminales (`cancel`). «Eliminar» solo en Borrador (`cancel`). | — | Popover | — |
| OC-09 | Confirmación «Cancelar la orden» | Confirma la cancelación | POST `CambiarEstado` con `nuevoEstado=Cancelada` | `CambiarEstado` POST, `cancel` | _OrdenCompraFila.cshtml:137-146; Details_tw.cshtml:127; ordencompra-details.js | OC-08 o OC-16 → «Cancelar orden» | Desde la fila, OC-01 sin filtros; desde la ficha, OC-15 | «Sí, cancelar la orden», «No, volver» | Estado no terminal | «La orden {n} queda cancelada y no se puede volver atrás. Lo que falta recibir ya no se recibe; lo ya recibido queda en stock.» (tono danger) | Confirmación compartida | — |
| OC-10 | Nueva orden de compra | Alta de una OC con productos | GET `/OrdenCompra/Create`; POST `/OrdenCompra/Create` | `Create` GET :124 y POST :183, `ordenescompra.create` | Views/OrdenCompra/Create_tw.cshtml:1-298; wwwroot/js/ordencompra-form.js | OC-01 «Nueva orden» | Al guardar: OC-15, con «Orden de compra {Numero} creada exitosamente» (:206-207). «Cancelar»: OC-01 sin filtros (:281). | «Agregar producto», «Quitar», plegable «Descuento», «Cancelar», «Guardar orden» | Error al cargar: «Error al cargar el formulario» y vuelta a OC-01 (:174) | Formulario vacío; con productos; con errores (OC-14) | `_AyudaOrdenCompra` | `ProveedorId` (select, **obligatorio**, «Elegí un proveedor»); `FechaEmision` (date, obligatorio, hoy por defecto, entre el 01/01/2000 y hoy); `FechaEntregaEstimada` (date, opcional, no anterior a la emisión y a lo sumo 2 años después); «Ya se la mandé al proveedor» (checkbox: Enviada si está marcado, Borrador si no; solo en el alta, :173); `Observaciones` (1000); líneas `Detalles[i]` con Cantidad (entera > 0, 1 por defecto) y Precio (> 0, precargado con PrecioCompra); `Descuento` («Descuento en pesos», 0 por defecto). Debe haber al menos un producto. |
| OC-11 | Nueva orden con proveedor fijo o con producto precargado | El mismo formulario con datos traídos | `Create?proveedorId={id}`; `Create?productoId={id}` | `Create` GET | Create_tw.cshtml:31, :131-134 (`proveedorFijo`, «Elegir otro proveedor») | PRV-15 «Nueva orden»; con `productoId`, desde otros módulos (otro agente) | Como OC-10. «Elegir otro proveedor» lleva a `Create?productoId`. «Cancelar» lleva a **OC-01 general**, no a la ficha. | Igual que OC-10, más «Elegir otro proveedor» | Cantidad sugerida = techo(StockMínimo×3 − StockActual), mínimo 1 (OrdenCompraController.cs:150-165) | Proveedor fijo; producto precargado | — | Igual que OC-10, con `proveedorFijo=true` oculto |
| OC-12 | Editar orden | Modifica una OC en Borrador o Enviada | GET y POST `/OrdenCompra/Edit/{id}` | `Edit` GET :226 y POST :259, `ordenescompra.update` | Create_tw.cshtml (`esEdicion`) | OC-08 o OC-16 → «Editar» | Al guardar: OC-15, con «Orden de compra {Numero} actualizada exitosamente». «Cancelar»: OC-15. | «Guardar cambios», «Cancelar» | Si no es editable: «Solo se pueden editar órdenes en estado Borrador o Enviada» y vuelta a OC-15 (:239). «Error al cargar la orden para edición». | Igual que OC-10 | — | Igual que OC-10, sin la casilla «Ya se la mandé» |
| OC-13 | Buscador de productos y avisos del formulario | Combobox filtrado por las asociaciones del proveedor | — | Usa `ProductosJson` y `ProveedoresJson` (:525-560) | ordencompra-form.js:164-772 | «Buscar producto» en OC-10 a OC-12 | PRV-13 («Asociarlos desde el proveedor», «Ir a Proveedores») | Elegir un resultado (hasta 8); «Agregar producto» | Filtra productos por proveedor y proveedores por producto | «Ningún proveedor tiene este producto asociado…»; «Falta elegir un producto»; «El producto seleccionado no está asociado al proveedor elegido.»; «La cantidad debe ser mayor a 0.»; «Ingresá una cantidad entera mayor que cero.»; «El precio debe ser mayor a 0.»; «Se actualizó X en la orden existente.»; «X se quitó de la orden.»; bloqueo al enviar: «Estos productos no están asociados al proveedor elegido: …» | — | `inp-buscar`, `inp-cantidad`, `inp-precio` |
| OC-14 | Banner de errores del formulario | Reúne los errores del servidor | — | `Create` o `Edit` POST con un `ModelState` inválido | Create_tw.cshtml:84 | Al guardar con errores | — | — | — | «Corregí estos datos para guardar la orden», más la lista; «Debe agregar al menos un producto a la orden»; «Error al crear la orden de compra» o «Error al actualizar la orden de compra» | — | — |
| OC-15 | Ficha de la orden | Detalle, acción principal, recepción e impresión | `/OrdenCompra/Details/{id}` (`#recibir` abre OC-18) | `Details` GET (:100) | Views/OrdenCompra/Details_tw.cshtml:1-343; wwwroot/js/ordencompra-details.js | OC-01 u OC-02 (número, «Ver» o «Ver orden»); redirecciones posteriores a crear, editar, cambiar de estado o recepcionar | PRV-13 («Proveedor:», :150-153); CXP-07 (:69 o :113); OC-12; OC-20; OC-18; OC-19; miga «Órdenes de compra», que lleva a OC-01 **general** (:46) | Principal: «Recibir mercadería» (`#btn-recibir`, :63), «Registrar factura» (:69) o `#form-cambiar-estado` (:75, «Marcar como enviada» o «Marcar como confirmada»); menú «Más» (OC-16) | Sin permiso de cambio: «Tu usuario no tiene permiso para cambiar el estado de esta orden.» (:162). No encontrada: «Orden de compra no encontrada» y vuelta a OC-01. | Badge de estado; «Entrega vencida» (:56); paneles «Datos de la orden» e «Importes» | `_AyudaOrdenCompra` (:335) | — |
| OC-16 | Menú «Más» de la ficha | Acciones secundarias | — (popover `#oc-mas-acciones`, :90) | Ver cada acción | Details_tw.cshtml:87-145 | OC-15 → «Más» | OC-12, OC-07 (tránsito, `#form-marcar-en-transito` :100), CXP-07 (:113), OC-19, OC-09 (`#form-cancelar-orden` :127), OC-20 (:140) | «Editar», «Marcar en tránsito», «Registrar factura», «Imprimir», «Cancelar orden», «Eliminar» | Siempre visible porque tiene «Imprimir». Las demás, como en OC-08. | — | Popover | — |
| OC-17 | Confirmación de cambio de estado en la ficha | Confirma antes del POST | POST `CambiarEstado` (sin `desdeIndex`) | `CambiarEstado` POST | ordencompra-details.js (`confirmAction`) | Botón principal o «Marcar en tránsito» | OC-15, con «Estado cambiado a {Nombre} exitosamente» (:421) | Confirmar y cancelar | — | El mismo `AvisoCambio` de OC-07. Errores: «No se pudo cambiar el estado», «Error al cambiar el estado», `ex.Message`. | `TheBury.confirmAction` | — |
| OC-18 | Modo recepción | Carga lo recibido, parcial o total | POST `/OrdenCompra/Recepcionar/{id}` (`form-recepcionar`, :248) | `Recepcionar` POST :479, `ordenescompra.receive` | Details_tw.cshtml:172-184 (columna «Recibo ahora»), :310-330 (`#recepcion-panel`); ordencompra-details.js | «Recibir mercadería» (OC-15 o la fila, con `#recibir`) | OC-15, con «Mercadería recepcionada exitosamente» (:505) | «Cerrar sin recibir», «Recibir todo lo que falta», «Confirmar recepción» y la confirmación «Recibir mercadería» | Estado Confirmada o EnTransito | Barra con «Unidades que recibís», «Productos» y «Siguen faltando»; línea «Completo». Mensajes: «La cantidad a recepcionar debe ser un número entero.»; «Se ajustó una cantidad al máximo pendiente permitido para ese producto.»; «Debés ingresar al menos una unidad para recepcionar.»; confirmación «Vas a sumar N unidades al stock de M productos. El stock cambia al confirmar.». Servidor: «Las cantidades a recepcionar deben ser números enteros.», «Debe recepcionar al menos un producto», «Error al recepcionar mercadería». | Barra `erp-barra-accion`; `confirmAction` | `detalles[i].CantidadARecepcionar` (número entero, entre 0 y lo pendiente) |
| OC-19 | Vista de impresión | Imprime la OC en A4 | — | — | ordencompra-module.css:600 (`@media print`); `#btn-imprimir-orden` (Details_tw.cshtml:118) que llama a `window.print()` | OC-16 «Imprimir» | Diálogo de impresión del navegador | — | — | Oculta acciones, miga, notas y recepción. No incluye CUIT ni dirección del proveedor. | — | — |
| OC-20 | Eliminar orden | Confirmación en página propia | GET y POST `/OrdenCompra/Delete/{id}` | `Delete` GET :308 y POST :346, `ordenescompra.cancel` | Views/OrdenCompra/Delete_tw.cshtml:1-82 | OC-08 o OC-16 → «Eliminar» (solo en Borrador) | Éxito: OC-01 **sin filtros**, con «Orden de compra eliminada exitosamente» (:352, :360). Error: la misma pantalla (:365, :371). «Volver a la orden»: OC-15. | «Volver a la orden», «Eliminar la orden» | GET con la orden en tránsito o recibida: «No se puede eliminar una orden en tránsito o recibida». Con mercadería recibida: «No se puede eliminar una orden con mercadería ya recepcionada: … Dejala como Cancelada.» (:321-328). | Bloque «Qué se elimina» con los productos. «No se eliminó: la orden de compra no existe o ya había sido eliminada.» | Usa la ayuda general (TRV-02) | — |
| OC-21 | Recepcionar GET de compatibilidad | Redirige a la ficha | `/OrdenCompra/Recepcionar/{id}` | `Recepcionar` GET :444, `receive` | OrdenCompraController.cs:444-472 | URL vieja | OC-15; o «Solo se pueden recepcionar órdenes confirmadas o en tránsito»; o «Orden no encontrada» y OC-01 | — | — | — | — | — |
| OC-22 | Ayuda «¿Cómo funciona una orden de compra?» | Guías | — (`<dialog id="ayuda-orden-compra">`) | — | Views/OrdenCompra/_AyudaOrdenCompra.cshtml | «¿Cómo funciona?» en OC-01, OC-02, OC-10 a OC-12 y OC-15 | Guías orden-de-compra, recibir-mercaderia, proveedores-registrar-comprobante | Igual que PRV-18 | — | — | `_DialogoGuias` | — |

#### 2.3 Cuentas por pagar (CXP)

| ID | Pantalla o componente | Funcionalidad | URL y parámetros | Controlador.Acción (GET/POST) y permiso | Archivo principal | Cómo se llega | Destinos | Acciones disponibles | Condiciones | Estados posibles | Componentes compartidos | Campos de formulario |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CXP-01 | Listado de comprobantes | Facturas, notas de débito y de crédito con su saldo | `/CuentaPorPagar?Busqueda=&ProveedorId=&Tipo=&Estado=&VencimientoDesde=&VencimientoHasta=&SoloPorPagar=&SoloVencidos=&Pagina=` (25 por página; FechaEmision descendente, Id descendente; sin control de orden) | `CuentaPorPagar.Index` GET, `cuentasporpagar.view` (:36) | Views/CuentaPorPagar/Index_tw.cshtml:1-347 | Menú lateral; pestaña «Cuentas por pagar»; miga «Cuentas por pagar» de todas las vistas de CxP; «Ver sus comprobantes» de CXP-12 | CXP-13 (fila «Pagar», :286, o «Registrar pago», :84); CXP-21 («Antigüedad de deuda», :89); CXP-07 («Nuevo comprobante», :170); CXP-08 o CXP-09 («Ver»); CXP-20 (CXP-05) | «Buscar», «Más filtros (n)», «Registrar pago», «Antigüedad de deuda», «Nuevo comprobante» | «Registrar pago» requiere `pay` y conserva el `ProveedorId`. «Nuevo comprobante» requiere `createinvoice`. **Sin búsqueda en vivo.** El comentario de :5 dice «Toda la fila abre el comprobante», pero no hay `data-row-href` ni script que lo haga (solo `proveedor-index.js` maneja `data-row-href`). | Resumen «Saldo pendiente» y «Comprobantes»; con datos; vacío (CXP-04); una excepción lleva a TRV-03 | `_ModuloTabs`, `_CxpAlertas`, tabla `data-erp-cards`, `_AyudaCuentasPorPagar` (:343) | `Busqueda` (search, máx. 50, placeholder «Número de comprobante», :110); ocultos `SoloVencidos` y `SoloPorPagar` |
| CXP-02 | Popover «Más filtros» | Filtros avanzados | Los parámetros de CXP-01 | — | Index_tw.cshtml:116-160 (`#cxp-filtros`) | «Más filtros (n)» | CXP-01 filtrado | «Aplicar filtros» | — | n = filtros activos | Popover | `ProveedorId` (select), `Tipo` (select: Factura, Nota de débito, Nota de crédito), `Estado` («Sin pagar», «Pago parcial», «Pagado o aplicada», «Anulado»), `VencimientoDesde` y `VencimientoHasta` (date). Ninguno es obligatorio. |
| CXP-03 | Filtros rápidos, línea de aplicados y paginación | Atajos por situación | `Estado`, `SoloPorPagar`, `SoloVencidos`; `Pagina` | — | Index_tw.cshtml:37-55, :181-200, :319-335 | Dentro de CXP-01 | CXP-01 | «Todos», «Por pagar», «Sin pagar», «Pago parcial», «Vencidos», «Pagados» (**sin conteos**); «Quitar filtros», que lleva a Index sin nada (:200); «Anterior», «Página X de Y», «Siguiente» | — | Atajo activo (`actual`, :181) | — | — |
| CXP-04 | Estados vacíos del listado | — | — | — | Index_tw.cshtml:204-221 | Sin filas | CXP-01 sin filtros | «Quitar filtros» | `filtroActivo` | «Ningún comprobante coincide con los filtros» («Probá con otro número o quitá los filtros.»); «Todavía no hay comprobantes de proveedores» («Registrá la primera factura para empezar a llevar la deuda.», con permiso) | — | — |
| CXP-05 | Fila: acción y menú «Más» | Pagar o ver; atajo a la cuenta corriente | — (popover `cxp-mas-{id}`, :244) | — | Index_tw.cshtml:280-312 | Fila de CXP-01 | CXP-13 (`Pagar?proveedorId&comprobanteId`); CXP-08 o CXP-09; CXP-20 | «Pagar» (vigente, con saldo, no NC, con `pay`) o «Ver»; menú con «Ver el comprobante» y «Cuenta corriente del proveedor» | — | «Vencido hace N días» en la columna Vencimiento | Popover | — |
| CXP-06 | Nuevo comprobante, paso 1: elegir proveedor | Elegir el proveedor antes del formulario | GET `/CuentaPorPagar/Crear?tipo=` | `Crear` GET :97, `createinvoice` | Views/CuentaPorPagar/Crear_tw.cshtml:40-60 | CXP-01 «Nuevo comprobante» (con `ProveedorId` si el listado estaba filtrado salta este paso); «Cambiar proveedor» (:31) | CXP-07 («Continuar», :54) | «Continuar» | No hay proveedor elegido | Título «Nuevo comprobante de proveedor». Sin proveedores: «No hay proveedores cargados. Creá uno desde Proveedores para poder registrar comprobantes.» (:58). | `_CxpAlertas` | `proveedorId` (select, obligatorio) |
| CXP-07 | Nuevo comprobante: formulario | Registrar una factura, nota de débito o nota de crédito | GET `Crear?proveedorId=&ordenCompraId=&tipo=Factura`; POST `/CuentaPorPagar/Crear` | `Crear` GET y POST :114, `createinvoice` | Crear_tw.cshtml:64-150; cuenta-por-pagar-comprobante.js | CXP-06; PRV-16 «Nuevo comprobante»; OC-08 y OC-15/16 «Registrar factura» (`ordenCompraId`, que deduce el proveedor); CXP-20 «Registrar un comprobante» (:152) | Al guardar: CXP-08 o CXP-09, con «Comprobante registrado.» (:129-130). «Cancelar»: CXP-01 general (:146). «Cambiar proveedor»: CXP-06. | «Cambiar proveedor», «Cancelar», «Registrar comprobante» | Con errores se vuelve a mostrar la vista con `ViewBag.Errores` o `ViewBag.Error` (sin PRG). El selector de OC incluye todas las OC no canceladas del proveedor, **también las Borrador**. | Título «Nuevo comprobante de {Proveedor}». Error de servicio, por ejemplo «Ya existe un comprobante de ese tipo y número para el proveedor.». | `_CxpAlertas`, `cuenta-por-pagar-errores.js` | `Tipo` (radio, Factura por defecto); `NumeroComprobante` (obligatorio, 50); `OrdenCompraId` (select, «Sin orden de compra»); `FechaEmision` (obligatorio, hoy); `FechaVencimiento` (opcional); `ImporteNeto` (obligatorio); `ImporteIva` (obligatorio, «Sin IVA, escribí 0.»); `ImporteTotal` oculto (calculado); `Observaciones` (1000) |
| CXP-08 | Detalle de factura o nota de débito | Saldo, imputaciones y anulación | `/CuentaPorPagar/Detalle/{id}` | `Detalle` GET :51 (404 si no existe) | Views/CuentaPorPagar/Detalle_tw.cshtml:1-250 | CXP-01 o CXP-05 «Ver»; movimientos de CXP-20; redirecciones de CXP-07 y de las anulaciones | CXP-20 («Cuenta corriente», :37); CXP-13 («Registrar pago», :43); CXP-14 (pagos imputados); CXP-17 (anticipos aplicados); la OC; miga a CXP-01 (:23) | «Cuenta corriente», «Registrar pago», «Anular el comprobante» (CXP-10) | «Registrar pago» si está vigente, tiene saldo y el usuario tiene `pay`. La anulación se bloquea mientras haya imputaciones vigentes. El proveedor se muestra como **texto, sin enlace** a la ficha. | Pendiente, Pago parcial, Pagado o Anulado; secciones «Pagos imputados», «Anticipos aplicados» y «Notas de crédito aplicadas» | `_CxpAlertas`, `_CxpAnular` (:244) | — |
| CXP-09 | Detalle de nota de crédito | Saldo sin aplicar y facturas aplicadas | `/CuentaPorPagar/Detalle/{id}` (tipo NC) | `Detalle` GET | Detalle_tw.cshtml:50, :200-220 | Igual que CXP-08 | CXP-19 («Aplicar a facturas», :50); CXP-10 («Anular aplicación», :214) | «Aplicar a facturas», «Anular aplicación», «Anular el comprobante» | `pay` y saldo sin aplicar | «Sin aplicar», «Aplicada en parte», «Aplicada», «Anulado»; sección «Facturas a las que se aplicó» | `_CxpAnular` | — |
| CXP-10 | Plegable de anulación | Contra-registro con motivo (5 usos) | POST `Anular`, `AnularPago`, `AnularAnticipo`, `AnularAplicacionAnticipo`, `AnularImputacionNotaCredito` | Todas `cuentasporpagar.cancel` (:136, :197, :248, :296, :350) | Views/CuentaPorPagar/_CxpAnular.cshtml (`<details>`, :8; botón :27) | «Anular comprobante», «Anular pago», «Anular anticipo», «Anular aplicación», en CXP-08, CXP-09, CXP-14 y CXP-17 | Ver §4 | Abrir el plegable y «Confirmar anulación» | El motivo es obligatorio | Cerrado y abierto; éxito y error por TempData | — | `motivo` (texto, obligatorio); ocultos `id` y `anticipoId` o `comprobanteId` |
| CXP-11 | Registrar pago, paso 1: elegir proveedor | — | GET `/CuentaPorPagar/Pagar` | `Pagar` GET :147, `pay` | Views/CuentaPorPagar/Pagar_tw.cshtml:45-60 | CXP-01 «Registrar pago» sin filtro de proveedor; «Cambiar proveedor» (:32) | CXP-12 o CXP-13 («Continuar», :58) | «Continuar» | — | «Registrar pago a proveedor» | `_CxpAlertas` | `proveedorId` (select, obligatorio) |
| CXP-12 | Registrar pago: estados vacíos | Bloquean el pago | `Pagar?proveedorId=` | `Pagar` GET | Pagar_tw.cshtml:64-82 | CXP-11, PRV-15 o PRV-16 | CXP-01 filtrado («Ver sus comprobantes», :67); TES-01 («Ir a Tesorería», :80, con `tesoreria.configure`) | «Ver sus comprobantes», «Ir a Tesorería» | Sin saldo pendiente; sin orígenes activos | «{Proveedor} no tiene comprobantes con saldo pendiente.»; «No hay orígenes de fondos activos.» | — | — |
| CXP-13 | Registrar pago: formulario e imputación | Pagar una o varias facturas | GET `Pagar?proveedorId=&comprobanteId=`; POST `/CuentaPorPagar/Pagar` | `Pagar` GET y POST :173, `pay` | Pagar_tw.cshtml:90-192; Views/CuentaPorPagar/_CxpImputacion.cshtml; cuenta-por-pagar-imputacion.js | CXP-05 «Pagar» (precarga el saldo); CXP-08 «Registrar pago»; CXP-20 «Pagar» por fila (:87); PRV-15 o PRV-16 «Registrar pago» | Al guardar: CXP-14, con «Pago registrado.» o «Ese pago ya estaba registrado; no se duplicó.» (:188-191). «Cancelar»: CXP-01 general (:186). | Casilla «Pagar el saldo» por factura, «Cancelar», «Registrar pago» | El cheque solo con medio Cheque; si no, «El número del cheque va en Referencia.». Hay idempotencia (`ClaveIdempotencia`). | «Total del pago» en vivo; error de servicio, por ejemplo «Elegí el origen de los fondos del pago.» o «El pago debe imputarse por completo…» | `_CxpImputacion`, `_CxpAlertas`, `cuenta-por-pagar-errores.js` | Ocultos `ProveedorId`, `ClaveIdempotencia`, `Monto` (suma); imputaciones (importe por factura); `Medio` (radio, Transferencia por defecto); `ChequeId` (select, solo con Cheque); `OrigenFondosId` (obligatorio); `Fecha` (obligatorio, hoy); `Referencia` (100); `Observaciones` (1000) |
| CXP-14 | Detalle de pago | Datos, imputaciones y anulación | `/CuentaPorPagar/Pago/{id}` | `Pago` GET :58 (404 si no existe) | Views/CuentaPorPagar/Pago_tw.cshtml:1-106 | Después de CXP-13; «Pagos imputados» de CXP-08; movimientos de CXP-20 | CXP-20 («Cuenta corriente», :23); comprobantes imputados; miga a CXP-01 (:13) | «Cuenta corriente», «Anular el pago» (CXP-10, :101) | — | Badge Vigente o Anulado; título «Pago a {Proveedor}» | `_CxpAnular`, `_CxpAlertas` | — |
| CXP-15 | Registrar anticipo, paso 1 y vacío | — | GET `/CuentaPorPagar/Anticipar` | `Anticipar` GET :215, `pay` | Views/CuentaPorPagar/Anticipar_tw.cshtml:40-68 | PRV-16 «Registrar anticipo» (llega con proveedor), en el encabezado de Resumen, Órdenes y Cuenta corriente; URL directa; «Cambiar proveedor» (:29). **No hay entrada desde CXP-01 ni desde los detalles de CxP**: la única es _ProveedorContexto.cshtml:89. | CXP-16; TES-01 («Ir a Tesorería», :66) | «Continuar» (:54), «Ir a Tesorería» | — | «Registrar anticipo a proveedor»; «No hay orígenes de fondos activos.» | — | `proveedorId` (select, obligatorio) |
| CXP-16 | Registrar anticipo: formulario | Pago a cuenta sin factura | POST `/CuentaPorPagar/Anticipar` | `Anticipar` POST :224, `pay` | Anticipar_tw.cshtml:76-170 | CXP-15 o PRV-16 | Al guardar: CXP-17, con «Anticipo registrado.» o «Ese anticipo ya estaba registrado; no se duplicó.» (:239-242). «Cancelar»: CXP-01 general (:164). | «Cancelar», «Registrar anticipo» | Hay idempotencia | Errores con `ViewBag` | `_CxpAlertas` | `Monto` (obligatorio, mínimo 0,01); `Fecha` (obligatorio); `Observaciones`; `Medio` (radio); `ChequeId`; `OrigenFondosId` (obligatorio); `Referencia` |
| CXP-17 | Detalle de anticipo | Saldo a favor, aplicaciones y anulación | `/CuentaPorPagar/Anticipo/{id}` | `Anticipo` GET :207, `view` | Views/CuentaPorPagar/Anticipo_tw.cshtml:1-161 | Después de CXP-16, CXP-18 y las anulaciones; tabla «Anticipos» y movimientos de CXP-20; «Anticipos aplicados» de CXP-08 | CXP-18 («Aplicar a facturas», :31); CXP-20 (:25); CXP-10 («Anular aplicación», :126; «Anular el anticipo», :154); miga a CXP-01 | «Aplicar a facturas», «Cuenta corriente», «Anular aplicación», «Anular el anticipo» | «Aplicar» si tiene saldo y el usuario `pay`. La anulación se bloquea mientras haya aplicaciones. | Título «Anticipo a {Proveedor}»; sección «Facturas a las que se aplicó» | `_CxpAnular` | — |
| CXP-18 | Aplicar anticipo a facturas | Imputa el saldo a favor | GET y POST `/CuentaPorPagar/AplicarAnticipo/{id}` | :257 y :266, `pay` | Views/CuentaPorPagar/AplicarAnticipo_tw.cshtml:1-89 | CXP-17 «Aplicar a facturas» | Al guardar: CXP-17, con «Anticipo aplicado a las facturas.» o «Esa aplicación ya estaba registrada; no se duplicó.» (:287-290). «Cancelar»: CXP-17 (:73). | «Completar» por factura, «Cancelar», «Aplicar anticipo» | — | «Disponible para aplicar»; «Aplicás» en vivo; vacíos: «El anticipo está anulado: no se puede aplicar.», «El anticipo no tiene saldo a favor sin aplicar…» (:38), «{Proveedor} no tiene facturas con saldo pendiente para aplicar.» (:46) | `_CxpImputacion` | Imputaciones (importe por factura); `ClaveIdempotencia` |
| CXP-19 | Aplicar nota de crédito | Imputa la NC a facturas | GET y POST `/CuentaPorPagar/ImputarNotaCredito/{id}` | :311 y :320, `pay` | Views/CuentaPorPagar/ImputarNotaCredito_tw.cshtml:1-88 | CXP-09 «Aplicar a facturas» | Al guardar: CXP-09, con «Nota de crédito aplicada.» o «Esa aplicación ya estaba registrada; no se duplicó.» (:341-344). «Cancelar»: CXP-09 (:72). | «Completar», «Cancelar», «Aplicar nota de crédito» | — | Título «Aplicar nota de crédito {n}». Vacíos: NC anulada (:38), sin facturas pendientes (:46). | `_CxpImputacion` | Igual que CXP-18 |
| CXP-20 | Cuenta corriente del proveedor (pestaña de la ficha) | Saldos y libro de movimientos | `/CuentaPorPagar/EstadoCuenta?proveedorId={id}` (sin más parámetros) | `EstadoCuenta` GET :65 (404 si no existe) | Views/CuentaPorPagar/EstadoCuenta_tw.cshtml:1-191 | PRV-17 «Cuenta corriente»; PRV-13 «Ver la cuenta corriente»; CXP-05 «Cuenta corriente del proveedor»; «Cuenta corriente» de CXP-08, CXP-14 y CXP-17; proveedor en CXP-21 (:75) | CXP-13 («Pagar» por fila); CXP-08, CXP-14 o CXP-17 (cada movimiento); CXP-07 («Registrar un comprobante», :152); CXP-17 (tabla «Anticipos»); PRV-15 a PRV-17 | Las del encabezado y «Pagar» | **Sin filtro de fechas y sin paginación** en Movimientos. El ViewModel carga `Pagos` (CuentaPorPagarViewModels.cs:77), pero la vista no los muestra. | «Saldo neto con el proveedor» (:23), «Saldo de comprobantes», «NC sin aplicar», «Anticipos sin aplicar» (:42); secciones «Comprobantes con saldo» (:55), «Movimientos» (:100) y «Anticipos» (:161, solo si hay); vacío «Este proveedor todavía no tiene movimientos.» (:149) | `_ProveedorContexto` (pestaña Cuenta), `_CxpAlertas`, `_AyudaCuentasPorPagar` | — |
| CXP-21 | Antigüedad de deuda | Deuda por tramos de vencimiento | `/CuentaPorPagar/Antiguedad?proveedorId=` | `Antiguedad` GET :83 | Views/CuentaPorPagar/Antiguedad_tw.cshtml:1-112 | CXP-01 «Antigüedad de deuda» (:89, conserva el `ProveedorId`); PRV-16 «Antigüedad de deuda» | CXP-20 (nombre del proveedor, :75); miga a CXP-01 (:15), **también cuando se llegó desde la ficha** | «Ver» (:38), con el selector «Todos los proveedores» | — | «Deuda total», «Vencido hace más de 60 días»; tabla por tramos; vacío «No hay deuda pendiente con proveedores.» (:106) | `_CxpAlertas` | `proveedorId` (select, opcional) |
| CXP-22 | Alertas y resumen de errores | Mensajes de éxito y error | — | — | Views/CuentaPorPagar/_CxpAlertas.cshtml; cuenta-por-pagar-errores.js | Todas las vistas de CxP | Enlaces a los campos con error | — | Lee `TempData["Success"]`, `TempData["Error"]`, `ViewBag.Error` y `ViewBag.Errores` | «Hay N datos para revisar:», «Hay un dato para revisar:»; el respaldo «Datos inválidos.» | — | — |
| CXP-23 | Ayuda de cuentas por pagar | 6 guías en modo lista | — (`<dialog id="ayuda-cxp">`) | — | Views/CuentaPorPagar/_AyudaCuentasPorPagar.cshtml | «¿Cómo funciona?» en todas las vistas de CxP, incluida CXP-20 dentro de la ficha | Guías | «¿Qué querés hacer?» y «Mostrame cómo hacerlo» | — | — | `_DialogoGuias` | — |
| CXP-24 | 404 de registros inexistentes | — | Detalle, Pago, Anticipo, EstadoCuenta, AplicarAnticipo e ImputarNotaCredito con un id que no existe | `NotFound()` y re-ejecución a `/Home/Estado?code=404` (Program.cs:557) | — | URL vieja o tipeada | TRV-03 | — | — | — | — | — |

#### 2.4 Tesorería (TES)

| ID | Pantalla o componente | Funcionalidad | URL y parámetros | Controlador.Acción (GET/POST) y permiso | Archivo principal | Cómo se llega | Destinos | Acciones disponibles | Condiciones | Estados posibles | Componentes compartidos | Campos de formulario |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| TES-01 | Tesorería: resumen por período | Cuánto salió de cada origen | `/Tesoreria?desde=&hasta=` | `Tesoreria.Index` GET, `tesoreria.view` (TesoreriaController.cs:30) | Views/Tesoreria/Index_tw.cshtml:1-100 | Menú lateral; pestaña «Tesorería»; «Ir a Tesorería» de CXP-12 y CXP-15 | TES-02; TES-03 | «Este mes» (:37), «Mes pasado» (:38), «Otro período» | — | «Total del período» (:61); tabla Origen, Pagos, Anticipos, Total, Movimientos; vacío (TES-07) | `_ModuloTabs`, `_AyudaTesoreria` | — |
| TES-02 | Plegable «Otro período» | Rango de fechas libre | `desde` y `hasta` | — | Index_tw.cshtml:42-55 | TES-01 → «Otro período» | TES-01 | «Ver» | — | Abierto y cerrado | `<details>` | `desde` (date), `hasta` (date) |
| TES-03 | Catálogo «Orígenes de fondos» | Lista para administrar los orígenes | — | — | Index_tw.cshtml:103-180 | Dentro de TES-01 | TES-05 («Nuevo origen de fondos», :108); TES-06 («Editar», :154); TES-04 | «Nuevo origen de fondos», «Editar», «Eliminar» | Las acciones requieren `tesoreria.configure`. «Eliminar» solo aparece si el origen tiene 0 movimientos (:155). | Con datos; vacío | — | — |
| TES-04 | Confirmación «Eliminar origen de fondos» | Baja lógica | POST `/Tesoreria/Eliminar/{id}` | `Eliminar` POST :82, `configure` | Index_tw.cshtml:158-162 | TES-03 «Eliminar» | TES-01 **sin el período**, con «Origen de fondos eliminado.» o un error (:86-89) | «Eliminar» y cancelar | 0 movimientos | «Se elimina el origen {Nombre}: deja de aparecer en Tesorería y de ofrecerse para pagos y anticipos a proveedores.» | `csp-actions.js` | — |
| TES-05 | Nuevo origen de fondos | Alta | GET `/Tesoreria/Crear`; POST `/Tesoreria/Guardar` | `Crear` GET :42 y `Guardar` POST :65, `configure` | Views/Tesoreria/Form_tw.cshtml:1-117 | TES-03 «Nuevo origen de fondos» | TES-01 sin el período, con «Origen de fondos creado.» (:75-76). «Cancelar»: TES-01 (:103). | «Cancelar», «Guardar»; plegable «Opciones avanzadas» | Con error, se vuelve a mostrar con `ViewBag.Error` (por ejemplo «Ya existe un origen de fondos con el código {codigo}.») | Título «Nuevo origen de fondos» | `_AyudaTesoreria` (:113) | `Nombre` (obligatorio, 100); `Tipo` (radio: Efectivo, Cuenta bancaria, Otro; Otro por defecto); `Codigo` (obligatorio, 30); **Opciones avanzadas:** `Orden` (0 a 9999), `Descripcion` (500); `Activo` (checkbox, marcado por defecto) |
| TES-06 | Editar origen de fondos | Modificación | GET `/Tesoreria/Editar/{id}`; POST `Guardar` | `Editar` GET :46 (404 si no existe) | Form_tw.cshtml (`EsEdicion`) | TES-03 «Editar» | TES-01 con «Origen de fondos actualizado.» | Igual que TES-05 | Muestra la cantidad de movimientos; `RowVersion` oculto | Título «Editar origen de fondos» | — | Los de TES-05 más `Id` y `RowVersion` |
| TES-07 | Estados vacíos | — | — | — | Index_tw.cshtml:95, :177 | — | TES-05 | «Nuevo origen de fondos» (con permiso) | — | «No hay egresos en el período.»; «Todavía no hay orígenes de fondos.» | — | — |
| TES-08 | Ayuda de Tesorería | 3 guías | — (`<dialog id="ayuda-tesoreria">`) | — | Views/Tesoreria/_AyudaTesoreria.cshtml | «¿Cómo funciona?» en TES-01, TES-05 y TES-06 | Guías | Igual que PRV-18 | — | — | `_DialogoGuias` | — |

#### 2.5 Transversales (TRV)

| ID | Pantalla o componente | Funcionalidad | URL y parámetros | Controlador.Acción (GET/POST) y permiso | Archivo principal | Cómo se llega | Destinos | Acciones disponibles | Condiciones | Estados posibles | Componentes compartidos | Campos de formulario |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| TRV-01 | Barra de pestañas del módulo | Proveedores, Órdenes de compra, Cuentas por pagar, Tesorería | Las cuatro Index | Cada pestaña según su permiso `view` | Views/Shared/_ModuloTabs.cshtml; _Layout.cshtml:377; wwwroot/js/modulo-tabs.js | Solo en las cuatro Index, con al menos 2 pestañas visibles y sin `SinBarraModulo` | PRV-01, OC-01, CXP-01, TES-01 | Las pestañas | Recuerda la consulta de cada pestaña en `sessionStorage` **solo al cargar la página** (modulo-tabs.js:25-27, :51-53). La búsqueda en vivo (`replaceState`) no actualiza lo guardado. | Pestaña activa; pestañas cortadas por el ancho (`data-oculto`) | — | — |
| TRV-02 | Ayuda general | El panel de ayuda del layout cuando la pantalla no trae una propia | — | — | Views/Shared/_AyudaGeneral (_Layout.cshtml:407) | «¿Cómo funciona?» en OC-20 (Delete_tw no incluye ayuda propia) | — | — | — | — | `erp-ayuda.js` | — |
| TRV-03 | Páginas de estado 403, 404 y 500 | Errores | `/Home/Estado?code=`; `/Home/Error` | `PermisoRequerido` devuelve `ForbidResult`; Program.cs:547 y :557 | — | Falta de permiso en una acción; id inexistente; excepción sin capturar (por ejemplo, CXP-01) | — | — | — | — | — | — |

### 3. Grafo de navegación recursivo

Notación:

- «texto del botón» → destino.
- [P] = POST.
- ↺ = redirección después del POST.

```
Menú lateral «Proveedores» / barra del módulo
├─ PRV-01 Listado de proveedores
│  ├─ fila / nombre / «Ver» → PRV-13 Ficha (Resumen)
│  ├─ «Nuevo proveedor» → PRV-08 drawer → [P] CreateAjax ↺ reload PRV-01 (misma URL)
│  ├─ «Más» → «Editar proveedor» → PRV-09 drawer → [P] EditAjax ↺ reload
│  ├─ «Más» → «Eliminar proveedor» → PRV-07 confirmación → [P] Delete ↺ PRV-01 sin filtros
│  ├─ «Importar / Exportar» → PRV-20 (otro agente)
│  └─ aviso de Calidad de datos → Calidad de datos (otro agente)
│
├─ PRV-13 Ficha · Resumen ──┐  PRV-15 encabezado y PRV-17 pestañas (en las 3 pestañas)
│  ├─ «Ver la cuenta corriente» → CXP-20
│  ├─ «Editar» (producto) → Catálogo (sale del módulo)
│  ├─ miga «Proveedores» → PRV-01 sin filtros
│  ├─ principal «Nueva orden» → OC-11 Create?proveedorId
│  │    └─ [P] Create ↺ OC-15 Ficha OC (miga → OC-01 general)
│  │    └─ «Cancelar» → OC-01 general
│  ├─ «Más» → «Nuevo comprobante» → CXP-07 → [P] ↺ CXP-08/09
│  ├─ «Más» → «Registrar pago» → CXP-12/13 → [P] ↺ CXP-14
│  ├─ «Más» → «Registrar anticipo» → CXP-15/16 → [P] ↺ CXP-17
│  ├─ «Más» → «Antigüedad de deuda» → CXP-21 (miga → CXP-01)
│  ├─ pestaña «Órdenes de compra» → OC-02
│  └─ pestaña «Cuenta corriente» → CXP-20
│
├─ OC-01 / OC-02 Listado de OC
│  ├─ número / «Ver» / «Más»→«Ver orden» → OC-15
│  ├─ «Recibir mercadería» → OC-15#recibir → OC-18
│  ├─ «Marcar como enviada|confirmada» / «Más»→«Marcar en tránsito» → confirmación → [P] CambiarEstado(desdeIndex) ↺ OC-01 SIN filtros ni proveedor
│  ├─ «Más» → «Editar» → OC-12 → [P] Edit ↺ OC-15
│  ├─ «Más» → «Registrar factura» → CXP-07 (ordenCompraId) → [P] ↺ CXP-08
│  ├─ «Más» → «Cancelar orden» → OC-09 → [P] ↺ OC-01 sin filtros
│  ├─ «Más» → «Eliminar» → OC-20 → [P] Delete ↺ OC-01 sin filtros
│  ├─ «Más filtros» → Proveedor X → «Aplicar filtros» → OC-02 (el listado pasa a la pestaña de la ficha)
│  └─ «Nueva orden» (solo en el general) → OC-10 → [P] ↺ OC-15
│
├─ OC-15 Ficha OC
│  ├─ principal «Recibir mercadería» → OC-18 → «Confirmar recepción» → confirmación → [P] Recepcionar ↺ OC-15
│  ├─ principal «Registrar factura» (Recibida) → CXP-07
│  ├─ principal «Marcar como enviada|confirmada» → OC-17 → [P] ↺ OC-15
│  ├─ «Más» → «Editar» | «Marcar en tránsito» | «Registrar factura» | «Imprimir» (OC-19) | «Cancelar orden» | «Eliminar»
│  ├─ «Proveedor: X» → PRV-13
│  └─ miga «Órdenes de compra» → OC-01 general
│
├─ CXP-01 Listado de comprobantes
│  ├─ «Pagar» (fila) → CXP-13 precargado → [P] Pagar ↺ CXP-14
│  ├─ «Registrar pago» → CXP-11 (o CXP-13 si estaba filtrado por proveedor)
│  ├─ «Antigüedad de deuda» → CXP-21 → proveedor → CXP-20
│  ├─ «Nuevo comprobante» → CXP-06 → «Continuar» → CXP-07 → [P] ↺ CXP-08/09
│  ├─ «Ver» / «Más»→«Ver el comprobante» → CXP-08/09
│  └─ «Más» → «Cuenta corriente del proveedor» → CXP-20
│
├─ CXP-08 Detalle F/ND → «Registrar pago» → CXP-13 | «Cuenta corriente» → CXP-20 | pago → CXP-14 | anticipo → CXP-17 | OC → OC-15
│     └─ «Anular el comprobante» → CXP-10 → [P] Anular ↺ CXP-08
├─ CXP-09 Detalle NC → «Aplicar a facturas» → CXP-19 → [P] ↺ CXP-09 | «Anular aplicación» → [P] ↺ CXP-09 o la factura
├─ CXP-14 Pago → «Anular el pago» → [P] AnularPago ↺ CXP-14 | «Cuenta corriente» → CXP-20
├─ CXP-17 Anticipo → «Aplicar a facturas» → CXP-18 → [P] ↺ CXP-17 | «Anular aplicación» → [P] ↺ CXP-17 (o CXP-01) | «Anular el anticipo» → [P] ↺ CXP-17
├─ CXP-20 Cuenta corriente → «Pagar» → CXP-13 | movimiento → CXP-08 / CXP-14 / CXP-17 | «Registrar un comprobante» → CXP-07
│
└─ TES-01 Tesorería → «Este mes» / «Mes pasado» / «Otro período» → TES-01
   ├─ «Nuevo origen de fondos» → TES-05 → [P] Guardar ↺ TES-01 sin período
   ├─ «Editar» → TES-06 → [P] Guardar ↺ TES-01 sin período
   └─ «Eliminar» → TES-04 → [P] Eliminar ↺ TES-01 sin período
```

**Ciclos detectados:**

- PRV-13 → CXP-20 → CXP-08 → CXP-20, y desde ahí vuelta a PRV-13 por la pestaña Resumen.
- OC-15 → PRV-13 → OC-02 → OC-15.
- CXP-17 → CXP-18 → CXP-17.
- CXP-09 → CXP-19 → CXP-09.

### 4. Redirecciones POST→GET y qué conservan

| POST | Destino | Conserva filtros, página o contexto | Archivo:línea |
|---|---|---|---|
| Proveedor.CreateAjax / EditAjax | El JS llama a `location.reload()` | **Sí:** la URL, incluida la consulta reemplazada por la búsqueda en vivo | proveedor-crear-modal.js, proveedor-editar-modal.js (`modal-form-base.js`) |
| Proveedor.Delete | `RedirectToAction(Index)` | **No:** pierde búsqueda, estado, orden y página | ProveedorController.cs:330 |
| Proveedor.Details (excepción) | Index | No | ProveedorController.cs:146 |
| OrdenCompra.Create | Details(id) | No vuelve al contexto del proveedor | OrdenCompraController.cs:207 |
| OrdenCompra.Edit | Details(id) | — | :286 |
| OrdenCompra.Delete (éxito o no encontrada) | Index | **No** | :360 |
| OrdenCompra.Delete (error) | Delete(id) | — | :365, :371 |
| OrdenCompra.CambiarEstado con `desdeIndex=true` | Index | **No:** pierde Vista, búsqueda, filtros, página y **ProveedorId** (sale de la ficha) | :385-386 |
| OrdenCompra.CambiarEstado desde la ficha | Details(id) | — | :387 |
| OrdenCompra.Recepcionar (todas las ramas) | Details(id) | — | :493, :500, :506, :511, :517 |
| CuentaPorPagar.Crear (éxito) | Detalle(id nuevo) | — (con error se vuelve a mostrar la vista, sin PRG) | CuentaPorPagarController.cs:130 |
| CuentaPorPagar.Anular | Detalle(id) | — | :140 |
| CuentaPorPagar.Pagar | Pago(id) | No vuelve a la cuenta corriente ni al listado | :191 |
| CuentaPorPagar.AnularPago | Pago(id) | — | :201 |
| CuentaPorPagar.Anticipar | Anticipo(id) | — | :242 |
| CuentaPorPagar.AnularAnticipo | Anticipo(id) | — | :252 |
| CuentaPorPagar.AplicarAnticipo | Anticipo(id) | — | :290 |
| CuentaPorPagar.AnularAplicacionAnticipo | Anticipo(anticipoId), si la aplicación le pertenece; si no, Index | — | :302-304 |
| CuentaPorPagar.ImputarNotaCredito | Detalle(NC) | — | :344 |
| CuentaPorPagar.AnularImputacionNotaCredito | Detalle(comprobante de origen validado, o la NC); si no existe, Index | — | :358-364 |
| Tesoreria.Guardar | Index | **No:** pierde `desde` y `hasta` | TesoreriaController.cs:76 |
| Tesoreria.Eliminar | Index | **No** | :89 |

Los formularios de CxP y Tesorería con errores vuelven a mostrar la vista sin redirigir: `ViewBag.Error` y `ViewBag.Errores`, la misma `ClaveIdempotencia` y los datos cargados.

### 5. Mensajes literales

#### 5.1 TempData y JSON de los controladores

- **Proveedor:**
  - «Proveedor creado: {RazonSocial}»
  - «Proveedor actualizado: {RazonSocial}»
  - «Proveedor eliminado exitosamente»
  - «No se encontró el proveedor a eliminar»
  - «Error al eliminar el proveedor. Intentá nuevamente.»
  - «Error al cargar los detalles del proveedor. Intentá nuevamente.»
  - (Warning) «La eliminación de proveedores se confirma desde el listado.»
  - JSON: «Ya existe un proveedor con este CUIT», «Ya existe otro proveedor con este CUIT», «Error al crear el proveedor. Intentá nuevamente.», «Error al actualizar el proveedor. Intentá nuevamente.», «Error al obtener productos»
  - `ex.Message` de los servicios
- **Orden de compra:**
  - «Error al cargar las órdenes de compra»
  - «Orden de compra no encontrada»
  - «Error al cargar los detalles de la orden»
  - «Error al cargar el formulario»
  - «Debe agregar al menos un producto a la orden»
  - «Orden de compra {Numero} creada exitosamente»
  - «Error al crear la orden de compra»
  - «Solo se pueden editar órdenes en estado Borrador o Enviada»
  - «Error al cargar la orden para edición»
  - «Orden de compra {Numero} actualizada exitosamente»
  - «Error al actualizar la orden de compra»
  - «No se puede eliminar una orden en tránsito o recibida»
  - «No se puede eliminar una orden con mercadería ya recepcionada: el stock ingresado y el Kardex referencian su número. Dejala como Cancelada.»
  - «Error al cargar la orden»
  - «Orden de compra eliminada exitosamente»
  - «No se eliminó: la orden de compra no existe o ya había sido eliminada.»
  - «Error al eliminar la orden de compra»
  - «Marcar una orden como recibida requiere el permiso de recepción de compras.»
  - «Cancelar una orden de compra requiere el permiso de cancelación de compras.»
  - «El estado de la orden cambió o la transición no es válida»
  - «Estado cambiado a {Estado} exitosamente»
  - «No se pudo cambiar el estado»
  - «Error al cambiar el estado»
  - «Orden no encontrada»
  - «Solo se pueden recepcionar órdenes confirmadas o en tránsito»
  - «Las cantidades a recepcionar deben ser números enteros.»
  - «Debe recepcionar al menos un producto»
  - «Mercadería recepcionada exitosamente»
  - «Error al recepcionar mercadería»
- **Cuentas por pagar:**
  - «Comprobante registrado.»
  - «Comprobante anulado.»
  - «Pago registrado.»
  - «Ese pago ya estaba registrado; no se duplicó.»
  - «Pago anulado: los saldos fueron restituidos.»
  - «Anticipo registrado.»
  - «Ese anticipo ya estaba registrado; no se duplicó.»
  - «Anticipo anulado.»
  - «Anticipo aplicado a las facturas.»
  - «Esa aplicación ya estaba registrada; no se duplicó.»
  - «Aplicación anulada: los saldos fueron restituidos.»
  - «Nota de crédito aplicada.»
  - respaldo «Datos inválidos.»
  - los errores llegan con `resultado.Error` del servicio
- **Tesorería:** «Origen de fondos creado.», «Origen de fondos actualizado.», «Origen de fondos eliminado.», más `resultado.Error`.

#### 5.2 Errores de servicio que llegan a la UI (selección)

- «Ya existe un comprobante de ese tipo y número para el proveedor.»
- «Elegí el origen de los fondos del pago.»
- «El pago debe imputarse por completo…»
- «No se puede eliminar el proveedor porque tiene órdenes de compra asociadas»
- «…cheques vigentes asociados»
- «…tiene comprobantes con saldo pendiente o notas de crédito sin aplicar. Cancelá o aplicá esos saldos primero.»
- «Ya existe un origen de fondos con el código {codigo}.»

#### 5.3 Confirmaciones y mensajes de JavaScript

Están citados en la matriz: PRV-07, PRV-11, PRV-12, OC-07, OC-09, OC-13, OC-18, TES-04 y CXP-22.

Además, `modal-form-base.js` tiene estos mensajes:

- «No tenés permiso para esta acción.»
- «Tu sesión venció. Recargá la página e iniciá sesión de nuevo.»
- «No se pudo conectar con el servidor. Revisá tu conexión e intentá de nuevo.»
- Para el CUIT: «Falta 1 número: son 11, sin guiones.», «Faltan N números…», «CUIT completo.» y «Con esos 10 primeros números, el último tendría que ser X y no Y. Revisá que el CUIT esté bien escrito.»

### 6. Listados: paginación, orden, filtros y persistencia

| Listado | Tamaño de página | Orden en la UI | Filtros | Búsqueda en vivo | ¿Sobrevive al volver del detalle? |
|---|---|---|---|---|---|
| PRV-01 Proveedores | 25 (`pageNumber`) | Sí: «Ordenar», con 4 opciones, solo si hay más de 1 | `searchTerm`; `estado` (Activos por defecto) | Sí, a los 450 ms, con `replaceState` | Con el botón Atrás del navegador, sí (la URL quedó reemplazada). Con la miga «Proveedores» de la ficha, **no**: es un enlace limpio y además pisa la memoria de `modulo-tabs.js`. Al guardar en el drawer, sí (`reload`). Al eliminar, no. |
| OC-01 y OC-02 Órdenes | 25 (`PageNumber`) | **No.** El servicio admite `OrderBy` (numero, proveedor, fechaemision, estado, total) y `OrderDirection`, pero no hay control en la pantalla. Por defecto, FechaEmision descendente. | `SearchTerm`, `Vista` (con conteos), `Estado`, `ProveedorId`, `FechaDesde`, `FechaHasta`, `MarcaId`, `ProductoTerm`, `SoloVencidas` | Sí | Atrás: sí. Miga «Órdenes de compra» de la ficha: **no**, y en contexto lleva al listado general (Details_tw.cshtml:46). Cambiar el estado desde la fila: **no** (OrdenCompraController.cs:386). Eliminar o cancelar: no. |
| CXP-01 Comprobantes | 25 (`Pagina`) | No. Orden fijo: FechaEmision descendente, Id descendente. | `Busqueda`, `ProveedorId`, `Tipo`, `Estado`, `VencimientoDesde` y `VencimientoHasta`, `SoloPorPagar`, `SoloVencidos` (atajos **sin conteos**) | **No:** solo con «Buscar» | Atrás: sí, porque cada filtro es un GET completo. Miga «Cuentas por pagar» de Detalle, Pago, Anticipo, Crear, Pagar, Antigüedad, etc.: **no**. «Cancelar» de Pagar, Crear y Anticipar: **no**. |
| CXP-20 Cuenta corriente: movimientos | **Sin paginación** | No | **Sin filtros**, ni siquiera de fechas | — | Es una pestaña de la ficha; no tiene filtros que conservar |
| CXP-21 Antigüedad | — | No | `proveedorId` | No | — |
| TES-01 Resumen | — | No | `desde` y `hasta` (atajos «Este mes» y «Mes pasado») | No | Guardar, editar o eliminar un origen vuelve **sin el período** (TesoreriaController.cs:76, :89) |
| TES-03 Orígenes | Sin paginación | No | — | — | — |

**Memoria de pestañas (TRV-01).** `modulo-tabs.js` guarda la consulta solo al cargar la Index (modulo-tabs.js:51-53). Por eso:

1. Lo que se filtró con la búsqueda en vivo no se recuerda hasta que haya una carga completa.
2. Entrar a una Index por un enlace limpio (una miga, o una redirección después de un POST) pisa los filtros guardados.
3. Las pestañas de la ficha (PRV-17) no usan `data-modulo-tab` y no recuerdan nada.

### 7. Clics y pasos por tarea (derivados del código, no medidos)

Criterios del conteo:

- Un clic es la activación de un control: botón, enlace, opción o casilla.
- Escribir en un campo se cuenta aparte, como «campos».
- El punto de partida es el menú lateral, salvo que se indique otra cosa.

| Tarea | Camino más corto según el código | Clics | Campos mínimos | Pantallas o recargas |
|---|---|---|---|---|
| Alta de proveedor | Menú «Proveedores» → «Nuevo proveedor» → completar → «Guardar proveedor» | 3 | 2 (Razón social y CUIT) | 1 página más el drawer y una recarga. Asociar productos suma 1 clic para abrir «Qué le compramos» y 1 por producto (búsqueda y elección; categoría y marca se marcan solas). |
| Ver la ficha | Menú → fila | 2 (más escribir y esperar 450 ms si hay que buscar) | 0 a 1 | 2 |
| Hacer una OC desde la ficha | Ficha → «Nueva orden» → por cada producto: elegir en «Buscar producto» y «Agregar producto» → «Guardar orden» | 2 + 2 por producto + 1 (desde la ficha: 4 con un producto) | Por producto: búsqueda; la cantidad viene en 1 y el precio, precargado | 3 (ficha, formulario y ficha de la OC) |
| Hacer una OC desde el listado | Menú → pestaña «Órdenes de compra» → «Nueva orden» → elegir proveedor → producto → «Agregar producto» → «Guardar orden» | 6 desde el menú (con un producto) | 1 a 2 | 3 |
| Enviar o confirmar | Fila: «Marcar como enviada» → confirmar. Luego: «Marcar como confirmada» → confirmar. | 2 por estado (4 para Borrador → Confirmada) | 0 | Una recarga del listado **sin filtros** por estado |
| Recibir todo | Fila «Recibir mercadería» (abre el modo con `#recibir`) → «Recibir todo lo que falta» → «Confirmar recepción» → confirmar | 4 | 0 | 2 |
| Recibir una parte | Igual, cargando «Recibo ahora» en cada línea | 3 más cada cantidad | 1 por línea | 2 |
| Factura de una OC | Ficha de la OC (Recibida: principal «Registrar factura»; si no, «Más» → «Registrar factura») → número, neto e IVA → «Registrar comprobante» | 2 a 3 | 3 (número, neto, IVA) | 3 (ficha OC, formulario, detalle) |
| Pagar una factura | CxP → fila «Pagar» (precarga el saldo) → elegir origen → «Registrar pago» | 3 a 4 desde la pestaña (más el origen) | 1 (origen); la fecha viene en hoy y el medio, en Transferencia | 3 (listado, pago, detalle del pago) |
| Pagar varias | CxP «Registrar pago» → elegir proveedor → «Continuar» → «Pagar el saldo» en N facturas → origen → «Registrar pago» | 4 + N | 1 a 2 | 4 |
| Anticipo y aplicación | Ficha → «Más» → «Registrar anticipo» → monto y origen → «Registrar anticipo» → «Aplicar a facturas» → «Completar» → «Aplicar anticipo» | 7 (desde la ficha) | 2 (monto, origen) | 4. **Desde la pestaña Cuentas por pagar no hay entrada:** solo por el «Más» del encabezado de la ficha (cualquiera de sus 3 pestañas) o la URL. |
| Aplicar una NC | Cargarla con «Nuevo comprobante», tipo Nota de crédito (ver «Factura») → en el detalle, «Aplicar a facturas» → «Completar» → «Aplicar nota de crédito» | 3 después de registrarla (6 a 7 en total) | 3 al registrarla | 4 |
| Anular (comprobante, pago, anticipo o aplicación) | En el detalle: abrir «Anular …» → motivo → «Confirmar anulación» | 2 | 1 (motivo) | Recarga del detalle. **No pide un segundo diálogo de confirmación:** el plegable es la confirmación. |
| Ver la cuenta corriente | Ficha → pestaña «Cuenta corriente» (o «Ver la cuenta corriente»); desde CxP: fila «Más» → «Cuenta corriente del proveedor» | 1 desde la ficha; 2 desde CxP | 0 | 1 |
| Ver la antigüedad | CxP → «Antigüedad de deuda»; o ficha → «Más» → «Antigüedad de deuda» | 1 o 2 | 0 | 1 |
| Crear un origen de fondos | Tesorería → «Nuevo origen de fondos» → nombre y código → «Guardar» | 3 desde la pestaña | 2 (Nombre y Código) | 3 (vuelve a Tesorería sin el período) |
| Primer pago sin orígenes cargados | Pagar → «No hay orígenes de fondos activos.» → «Ir a Tesorería» → «Nuevo origen…» → «Guardar» → volver a Pagar a mano | +4, y el contexto del pago se pierde | +2 | +3 |

### 8. Superficies redundantes (con evidencia)

1. **Dos listados de OC que son la misma vista.** El general y la pestaña «Órdenes de compra» de la ficha usan los dos `OrdenCompra/Index_tw`. Cualquier filtro por proveedor del general convierte la pantalla en la pestaña de la ficha (OrdenCompraController.cs:58; Index_tw.cshtml:20-23): desaparece la barra del módulo y el selector de proveedor, y «Quitar filtros» conserva el proveedor.
2. **El saldo con el proveedor aparece en cuatro lugares:**
   - «Le debés» o «Saldo a tu favor» en el Resumen (Details_tw.cshtml:66);
   - «Saldo neto con el proveedor» en la Cuenta corriente (EstadoCuenta_tw.cshtml:23);
   - «Saldo pendiente» en el listado de CxP filtrado por proveedor;
   - «Deuda total» y fila por proveedor en Antigüedad.
3. **«Registrar pago» tiene seis entradas:**
   - el encabezado de CxP (Index_tw.cshtml:84);
   - la fila «Pagar» (:286);
   - el detalle del comprobante (Detalle_tw.cshtml:43);
   - la fila de la Cuenta corriente (EstadoCuenta_tw.cshtml:87);
   - la principal del encabezado de la ficha (_ProveedorContexto.cshtml:51);
   - el «Más» del encabezado (:82).
4. **«Antigüedad de deuda» tiene dos entradas** (Index_tw.cshtml:89; _ProveedorContexto.cshtml:96) y la miga siempre lleva a CxP, aunque se haya llegado desde la ficha.
5. **«Comprobantes con saldo» de la Cuenta corriente** (EstadoCuenta_tw.cshtml:55) es lo mismo que el atajo «Por pagar» de CxP filtrado por el proveedor (`SoloPorPagar`).
6. **Los anticipos se ven dos veces en la Cuenta corriente:** como movimientos «Anticipo {medio}» del libro y en la tabla «Anticipos» (EstadoCuenta_tw.cshtml:161).
7. **A los pagos se llega por tres lados:** los movimientos de la Cuenta corriente, «Pagos imputados» del detalle y la redirección posterior. El ViewModel de la Cuenta corriente además carga `Pagos` sin usarlos (CuentaPorPagarViewModels.cs:77).
8. **«Total en órdenes» no se repite.** Lo refutó la verificación del coordinador. Sin permiso de CxP es el dato principal (Details_tw.cshtml:81); la línea de la lista de datos (:98) sale solo con ese permiso, cuando el dato principal es «Le debés».
9. **Tres pantallas idénticas de «paso 1: elegir proveedor»:** Crear (Crear_tw.cshtml:40-60), Pagar (Pagar_tw.cshtml:45-60) y Anticipar (Anticipar_tw.cshtml:40-56).
10. **«Registrar factura» en tres lugares:** principal de la ficha de la OC (Details_tw.cshtml:69), «Más» de la ficha (:113) y «Más» de la fila (_OrdenCompraFila.cshtml:125). Principal y «Más» se excluyen entre sí (`facturaEnMas`).
11. **Rutas GET que solo redirigen:** Proveedor Create, Edit y Delete (ProveedorController.cs:166, :209, :295) y OrdenCompra Recepcionar (:444).
12. **El listado de comprobantes y la Cuenta corriente** muestran los mismos comprobantes con columnas distintas, sin paginación en la segunda.

### 9. Inconsistencias técnicas observadas (para el diagnóstico)

- **El encabezado «común» de la ficha cambia según la pestaña.** El comentario de _ProveedorContexto.cshtml:2 dice que es el mismo, pero:
  - Órdenes no muestra el CUIT;
  - el chip Activo o Inactivo solo está en Resumen;
  - «Editar proveedor» solo está en Resumen (Details_tw.cshtml:54-57; OrdenCompra/Index_tw.cshtml:22-23; EstadoCuenta_tw.cshtml:11-13).
- **Hay tres ayudas distintas dentro de la misma ficha:** Resumen abre `ayuda-proveedores`, Órdenes abre `ayuda-orden-compra` y Cuenta corriente abre `ayuda-cxp`.
- **El listado de CxP** no tiene búsqueda en vivo ni conteos en los atajos. El comentario dice que la fila es clicable, pero no lo es (Index_tw.cshtml:5). La columna Proveedor se llama `data-col="cliente"`.
- **El listado de OC** no tiene control de orden, aunque el servidor lo admite.
- **El detalle de un comprobante** muestra el proveedor sin enlace a la ficha. La ficha de la OC sí tiene «Proveedor:».
- **El selector de OC en «Nuevo comprobante»** ofrece órdenes Borrador. «Registrar factura» no se ofrece en Borrador (`OrdenCompraAccionesUi`).
- **Los permisos de producto en la ficha no coinciden:** «Costo» usa `productos.update` y «Editar» usa `productos.view`, `productos.edit` y `cotizaciones.view`. Además, «Editar» saca al usuario del módulo hacia Catálogo.
- **No hay entrada a «Registrar anticipo»** desde la pestaña Cuentas por pagar ni desde los detalles de comprobante o de pago. Solo se llega por el «Más» del encabezado de la ficha (_ProveedorContexto.cshtml:89), visible en Resumen, Órdenes y Cuenta corriente.
- **La vista de impresión de la OC** no incluye CUIT ni dirección del proveedor (ordencompra-module.css:600 y la estructura de Details_tw).
- **Los drawers no son `<dialog>`:** son `div role="dialog"` (_ProveedorModales.cshtml:13, :55). Las ayudas sí usan `<dialog>`. La eliminación de OC es una página propia (OC-20), mientras que la de proveedor y la de origen de fondos son diálogos.
- **Cancelar o volver no regresa al punto de partida.** «Cancelar» de Nueva orden, Nuevo comprobante, Registrar pago y Registrar anticipo, abiertos desde la ficha, lleva a los listados generales y no a la ficha.

### 10. Lo que no pude verificar

- **El render real:** layout, tamaños, foco y contraste. Tampoco el aspecto de los diálogos de confirmación compartidos (`csp-actions.js` y `shared-ui.js`), de los popovers y de la vista de impresión. No corrí la app.
- **Los conteos de clics en el navegador:** son derivados del código. Tampoco verifiqué el comportamiento con teclado de los combobox (picker y buscador de OC).
- **Las páginas de estado 403, 404 y 500:** ni el texto ni el aspecto que ve el usuario.
- **El interior de PlanillasMenu y CalidadDatosAviso**, y las entradas desde otros módulos (por ejemplo, `Create?productoId` desde Inventario). Los cubre otro agente.
- **El orden real de los orígenes de fondos y de los selectores de proveedor**, más allá de lo que expone la vista.
- **La lista de cheques de CXP-13 y CXP-16:** si filtra por estado o por permiso.
- **El comportamiento con datos grandes:** Cuenta corriente con muchos movimientos sin paginación; picker con muchos productos.

## Parte 2. Procesos de negocio, permisos y reglas (agente 2)

- Base leída: `la raíz del repositorio` (origin/main 2fddc6c3), solo lectura. No se ejecutó la app ni pruebas.
- Alcance: `ProveedorController`, `OrdenCompraController`, `CuentaPorPagarController`, `TesoreriaController`, sus servicios, entidades, ViewModels, vistas (solo para cruzar permisos y precargas), sembrador de roles y pruebas que fijan reglas.
- No se leyeron auditorías ni propuestas previas (`docs/ux-ui/`, `docs/ui/historial/`, `usabilidad.md`, `decisiones-cierre-integral.md`).
- Las rutas son relativas a la raíz del worktree. «L» = línea.

---

### 0. Resumen

- El módulo son **cuatro libros que no se alimentan entre sí**. Compras (OC) mueve **stock**. Cuentas por pagar (CxP) es un **libro administrativo en pesos**: no mueve Caja, stock, costo ni IVA calculado. Tesorería **solo clasifica egresos**. No hay pantalla de **cheques emitidos**.
- Una compra completa hoy pasa por 6 a 8 pantallas: alta de la OC, marcar enviada, marcar confirmada, recibir, registrar factura (los importes se vuelven a escribir), pagar (se elige el origen) y, aparte, aplicar notas de crédito y anticipos.
- Las reglas de dinero de CxP son sólidas: candado por proveedor, idempotencia, contra-registro con motivo, auditoría en la misma transacción e invariante de saldo. Un rediseño puede reorganizar todo eso. No puede tocar las fórmulas ni las garantías.
- Los riesgos están en Compras: la numeración de la OC, la baja de una OC con factura asociada, el costo visible sin el permiso D7, los cheques sin pantalla y los atajos de estado que el proceso real pide.

---

### 1. Qué hace el usuario (tareas reales)

La frecuencia es **estimación** para un comercio chico o mediano con un solo operador de compras. El riesgo combina el impacto en dinero o stock con la probabilidad de error.

#### 1.1 Alta de proveedor
- **Pasos hoy:** Proveedores › Index › botón «Nuevo» abre un drawer AJAX (`CreateAjax`, ProveedorController.cs L172-206). `Create` GET solo redirige al listado (L166-169). Al guardar, el drawer recarga la página y aparece el aviso (L192-193).
- **Datos:** CUIT de 11 dígitos con verificador módulo 11 (ProveedorService.cs L91-102), razón social, fantasía, email, teléfono, contacto (solo letras, ProveedorViewModel.cs L63-66), dirección, ciudad (con buscador de localidades, `_ProveedorFormFields.cshtml` L56), provincia, CP, aclaraciones, activo, categorías, marcas y productos.
- **Ya conocido o precargable:** provincia desde la localidad (ya existe); marcas y categorías deducibles de los productos elegidos (el picker ya tiene `marcaId` y `categoriaId`, ProveedorController.cs L356-367).
- **Frecuencia:** baja, unas pocas por mes.
- **Riesgo:** bajo. CUIT duplicado: controller L187-188 + servicio L113-116 + índice filtrado (AppDbContext.cs L705-707). El CUIT provisional `00000000000` queda fuera de la unicidad (ProveedorService.cs L307-309).

#### 1.2 Edición, desactivación y reactivación
- **Pasos hoy:** «Editar» abre un drawer. `GetEditData` (L215-256) trae los datos con `rowVersion` en base64 y `EditAjax` (L259-292) guarda.
- **Desactivar no es una acción propia.** Es la casilla `Activo` del mismo formulario. El JS agrega `Activo=false` si la casilla está desmarcada (`wwwroot/js/modal-form-base.js` L424). Ese contrato hay que conservarlo.
- **Datos:** los mismos del alta.
- **Reglas:**
  - El verificador del CUIT se exige solo si el CUIT cambia (ProveedorService.cs L164-168).
  - Las asociaciones con productos, marcas y categorías **se reemplazan enteras, con borrado físico** (L186-195).
  - Hay concurrencia optimista (L146-147, L179, L201-205).
  - Desactivar **no valida nada**: un proveedor con OC abiertas o con deuda se puede desactivar. Está pensado así: lo pendiente se sigue registrando (RestriccionesOperativas.cs L31-45).
- **Frecuencia:** edición mensual; desactivación rara.
- **Riesgo:** bajo-medio. Desactivar no avisa qué deja pendiente.

#### 1.3 Baja (eliminar) de proveedor
- **Pasos hoy:** menú de la fila › «Eliminar» › diálogo `data-confirm` › POST `Delete` (ProveedorController.cs L302-331). El GET `Delete` redirige con un aviso (L295-299).
- **Se rechaza si** tiene cualquier OC no eliminada, aunque esté cancelada (ProveedorService.cs L235-239), cheques vigentes (L242-253), comprobantes con saldo o NC sin aplicar (L257-264), o anticipos con saldo (L266-281).
- Todo eso se decide bajo el candado del proveedor, dentro de una transacción (L222-225). La baja es lógica (L284).
- **Consecuencia:** un proveedor con historia de compras nunca se puede eliminar, solo desactivar.
- **Frecuencia:** muy rara.
- **Riesgo:** bajo.

#### 1.4 Productos, marcas y categorías del proveedor
- **Pasos hoy:** dentro del drawer de alta o edición. La ficha muestra «Productos que le compramos» por AJAX (`GetProductos`, L339-354). Desde ahí se puede abrir el modal del Catálogo para editar el producto (Details_tw.cshtml L23).
- **Efecto funcional:** si el proveedor **tiene** productos asociados, una OC solo admite esos productos. Si no tiene ninguno, admite cualquiera (OrdenCompraService.cs L152-186).
- **Frecuencia:** media al principio, baja después.
- **Riesgo:** medio. Una asociación incompleta bloquea la OC con «Productos no asociados al proveedor» (L183-184).

#### 1.5 Orden de compra de punta a punta
1. **Alta** (OrdenCompra/Create GET, OrdenCompraController.cs L123-177; POST L180-222).
   - El número se genera **al abrir el formulario** (L130-131) y viaja oculto (`Create_tw.cshtml` L111).
   - La OC nace en Borrador, o Enviada con la casilla (OrdenCompraService.cs L106-119; `Create_tw` L168-176).
   - **Datos:** proveedor, fechas de emisión y entrega estimada, líneas (producto, cantidad entera ≥ 1, precio unitario **con IVA incluido**), descuento en pesos y observaciones.
   - **Precargas que ya existen:**
     - proveedor fijo si se llega desde su ficha (L142-146);
     - línea sugerida si se llega desde «Reponer» del tablero o las alertas, con cantidad `StockMinimo*3 - StockActual` y `PrecioCompra` (L149-166);
     - precio de compra de cada producto (ProductosJson, L542-551);
     - filtro de productos por proveedor (ProveedoresJson, L553-564).
   - **Precargable además:** proponer proveedores que tienen el producto cuando se llega desde «Reponer» sin proveedor; esos datos ya están en ProveedoresJson.
2. **Enviada** (CambiarEstado, L382-441), con confirmación porque no hay vuelta atrás (`OrdenCompraUiHelper.cs` L40-43).
3. **Confirmada** (CambiarEstado), con otra confirmación.
4. **En tránsito**: opcional. La recepción parcial también la deja En tránsito (OrdenCompraService.cs L652-655).
5. **Recepción parcial o total** en la ficha (`Details_tw.cshtml` L245-331). Recepcionar GET solo redirige a la ficha (L443-473).
   - **Datos:** «Recibo ahora» por línea, en enteros. Existe el botón «Recibir todo lo que falta».
   - Solo se recibe desde Confirmada o En tránsito. **Si la OC está en Borrador o Enviada, el usuario tiene que marcarla primero 1 o 2 veces.**
6. **Registrar factura**: vínculo a CuentaPorPagar/Crear con `ordenCompraId`. Precarga solo proveedor y OC (CuentaPorPagarController.cs L97-109). **Los importes se escriben de nuevo**, aunque la OC ya tiene total, IVA y lo recibido.
7. **Pagar** (ver 1.8).

- **Frecuencia:** alta de OC varias por semana; recepciones varias por semana, diarias en temporada; factura una por entrega.
- **Riesgo:** alto en la recepción (mueve stock y Kardex, irreversible); medio en el resto.

#### 1.6 Editar, cancelar y eliminar una OC
- **Editar:** solo en Borrador o Enviada (controller L237-241; servicio L233-236), con RowVersion (L224-225, L243).
  - Cambiar de proveedor se bloquea si la OC tiene cheques o comprobantes sin anular (L208-220).
  - Una OC de un proveedor que quedó inactivo se sigue editando; pasarla a un proveedor inactivo, no (L256-261).
- **Cancelar:** desde Borrador, Enviada, Confirmada o En tránsito (OrdenCompraTransiciones.cs L11-17).
  - **No revierte lo recibido.** Deja un evento de auditoría con lo recibido y lo pendiente (OrdenCompraService.cs L499-511).
  - Pide el permiso `cancel` (controller L398-402).
- **Eliminar:** la interfaz lo ofrece solo en Borrador (OrdenCompraUiHelper.cs L127-128). El **servidor** acepta cualquier estado salvo Recibida o En tránsito, siempre que no haya nada recibido, movimientos de stock ni cheques (controller L319-329; servicio L324-345). Usa el permiso **`cancel`**, no existe `delete` (L307, L345).
- **Frecuencia:** cancelar mensual; eliminar raro.
- **Riesgo:** medio (ver defectos D-2 y D-3).

#### 1.7 Comprobantes del proveedor (factura, nota de débito, nota de crédito)
- **Pasos hoy:** CxP › «Nuevo comprobante», o desde la ficha del proveedor o la OC.
  - Si no llega el proveedor, primero aparece una pantalla «¿De qué proveedor es el comprobante?» (`Crear_tw.cshtml` L41-53).
  - Después: tipo, número, OC opcional, fecha de emisión (hoy por defecto), vencimiento opcional, neto e IVA.
  - **El total no se escribe**: es neto + IVA en un campo oculto (`Crear_tw` L119-130).
- **Reglas:**
  - El número se recorta y pasa a mayúsculas (CuentaPorPagarService.cs L70).
  - Es único por (proveedor, tipo, número) entre los no anulados (L119-123; índice en AppDbContext.cs L1304-1306).
  - Neto + IVA = Total con tolerancia de 0,01 (L35, L101-102).
  - El vencimiento no puede ser anterior a la emisión (L80-83).
  - La OC tiene que ser del mismo proveedor (L111-117).
  - El saldo inicial es igual al total (L136).
- **Precargable:** total, neto e IVA de la OC (OrdenCompra.Total e Iva existen) **como sugerencia editable**; vencimiento según un plazo del proveedor (hoy no existe el campo).
- **Frecuencia:** facturas una por entrega; NC y ND mensual.
- **Riesgo:** alto. Una factura duplicada con otro formato de número se paga dos veces (defecto D-4).

#### 1.8 Pago con imputación a varias facturas
- **Pasos hoy:** «Registrar pago» desde CxP, la ficha, la cuenta corriente o el detalle de una factura (este preimputa el saldo de esa factura, controller L155-166).
  - Si no llega el proveedor, aparece la pantalla «¿A qué proveedor le pagás?».
  - Después: tabla de pendientes (casilla «Pagar el saldo» o importe por factura), medio, cheque (solo con medio Cheque), **origen de fondos (obligatorio y sin preselección)**, fecha (hoy por defecto), referencia y observaciones.
  - **El monto no se escribe**: es la suma imputada (`Pagar_tw.cshtml` L3-5, L93).
- **Reglas:**
  - Suma de imputaciones = monto, exacta (CuentaPorPagarService.cs L210-214).
  - Cada imputación ≤ saldo calculado desde la base y no desde `SaldoPendiente` (L252-267).
  - No se imputa a una NC ni a un comprobante anulado o de otro proveedor (L256-261).
  - El origen tiene que existir y estar activo (Anticipos.cs L20-32).
  - El cheque tiene que ser del proveedor, no estar anulado ni rechazado, tener **el mismo importe** y no estar usado (Anticipos.cs L39-59).
  - Idempotencia por `ClaveIdempotencia` (L223-230; GET L152; se conserva al volver por error, L398-399).
- **Precargable:**
  - origen si hay uno solo activo, o el último usado;
  - aviso «tenés NC o anticipos sin aplicar». Ya existen `ObtenerNotasCreditoConSaldoAsync` y `ObtenerAnticiposConSaldoAsync` (CuentaPorPagarService.cs L621; Anticipos.cs L337) y **no los usa ninguna pantalla**.
- **Frecuencia:** semanal.
- **Riesgo:** alto (dinero).

#### 1.9 Anticipo y su aplicación
- **Registrar:** «Registrar anticipo» desde el «Más» del encabezado del proveedor (`_ProveedorContexto.cshtml` L87-93). Pide monto, medio, cheque, origen (obligatorio), fecha, referencia y observaciones. Es idempotente (Anticipos.cs L112-119).
- **Aplicar:** Anticipo › «Aplicar a facturas» (AplicarAnticipo). Total aplicado ≤ saldo del anticipo y cada parte ≤ saldo de su factura; solo facturas o ND del mismo proveedor (L234-252). Es idempotente (L212-218).
- **Precargable:** sugerir que se aplique a la factura más vieja al registrar una factura de un proveedor con anticipo a favor.
- **Frecuencia:** rara.
- **Riesgo:** medio.

#### 1.10 Aplicar una nota de crédito
- **Pasos hoy:** CxP › filtrar tipo NC › Detalle › «Aplicar nota de crédito» (`Detalle_tw.cshtml` L48-53).
  - La cuenta corriente solo muestra el **total** de NC sin aplicar (`EstadoCuenta_tw` L37); **no hay vínculo directo a cada NC**.
- **Reglas:** idempotencia (L361-367); destino factura o ND del mismo proveedor y no anulado; total ≤ saldo de la NC y cada parte ≤ saldo de su destino (L386-404).
- **Frecuencia:** mensual.
- **Riesgo:** medio.

#### 1.11 Anulaciones (comprobante, pago, anticipo, aplicación de anticipo, aplicación de NC)
- **Pasos hoy:** un `<details>` al pie del detalle, con **motivo obligatorio** (`_CxpAnular.cshtml` L24; servicio L154-156, L307-309 y siguientes) y «Confirmar anulación».
- **Reglas:**
  - Un comprobante solo se anula sin imputaciones vigentes (L171-174).
  - Un anticipo, solo sin aplicaciones vigentes (Anticipos.cs L178-180).
  - Anular un pago o una aplicación restituye saldos (L326-336, L453-461; Anticipos.cs L299-307).
  - No se anula un pago ni una aplicación de un proveedor dado de baja (L318-319, L445-446; Anticipos.cs L291-292).
- **Frecuencia:** rara.
- **Riesgo:** alto (reabre deuda).

#### 1.12 Cuenta corriente y antigüedad
- **Cuenta corriente** (EstadoCuenta, L64-80): libro con saldo corrido (CuentaPorPagarService.cs L659-775). Saldo neto = facturas + ND − NC − pagos − anticipos, con las anulaciones como contra-movimiento.
- **Antigüedad** (L82-91): cubetas por vencer, 1-30, 31-60 y más de 60 días, por día comercial (L777-820).
  - Es deuda **bruta**: no descuenta NC ni anticipos sin aplicar.
  - Una factura sin vencimiento queda «por vencer» para siempre (L813-816).
- **Frecuencia:** semanal.
- **Riesgo:** bajo. Es solo lectura, pero hay dos cifras de «deuda» distintas (ver 7).

#### 1.13 Orígenes de fondos y egresos (Tesorería)
- **Pasos hoy:** Tesorería › Index (resumen del mes por origen, TesoreriaService.cs L181-224) › Crear, Editar o Eliminar origen.
- **Reglas:**
  - El código es único, en mayúsculas (L73-77, L91-94).
  - La edición usa RowVersion (L106-108).
  - Un origen con pagos o anticipos no se borra, se desactiva (L159-163), bajo candado (L149-152).
- **Frecuencia:** configuración una vez; consulta mensual.
- **Riesgo:** bajo.

#### 1.14 Otras tareas encontradas
- **Exportar** la lista de proveedores (`proveedores.export`) y **subir planillas** (`proveedores.importar`), por el componente `PlanillasMenu` (Proveedor/Index_tw.cshtml L80; PlanillasUi.cs L83). Las reglas de la importación no se verificaron (otro agente).
- **Imprimir la OC** (`Details_tw` L118-121).
- **Reclamos o RMA al proveedor** desde Devoluciones. Exigen proveedor activo (DevolucionService.cs L1395).
- **Calidad de datos** del proveedor (aviso en la ficha, Details_tw L59).

---

### 2. Estados y transiciones

#### 2.1 Orden de compra (`EstadoOrdenCompra`: Borrador 0, Enviada 1, Confirmada 2, EnTransito 3, Recibida 4, Cancelada 5)

| Desde → Hacia | Cómo | Permiso | Condición | Evidencia |
|---|---|---|---|---|
| (nueva) → Borrador o Enviada | Create | `ordenescompra.create` | Proveedor existente y **activo**; productos asociados; cantidad > 0; precio ≥ 0; 0 ≤ descuento ≤ subtotal; número único | OrdenCompraService.cs L74-98, L106-139 |
| Borrador → Enviada | CambiarEstado | `update` | Transición válida | OrdenCompraTransiciones.cs L13; Service L482-486 |
| Enviada → Confirmada | CambiarEstado | `update` | Transición válida | Transiciones L14 |
| Confirmada → EnTransito | CambiarEstado o recepción parcial | `update` / `receive` | — | Transiciones L15; Service L652-655 |
| Confirmada o EnTransito → Recibida | **solo Recepcionar** | `receive` | Todas las líneas completas | Service L490-494 (CambiarEstado la rechaza), L622-623, L647-651 |
| Borrador, Enviada, Confirmada o EnTransito → Cancelada | CambiarEstado | `update` + `cancel` | No revierte lo recibido; deja auditoría | Controller L398-402; Service L499-511 |
| (cualquiera) → eliminada (IsDeleted) | Delete | `cancel` | No Recibida ni EnTransito; nada recibido; sin movimientos de stock; sin cheques | Controller L307-373; Service L319-354 |
| Editable | Edit | `update` | Borrador o Enviada | Controller L303-304; Service L233-236 |
| Recepcionable | Recepcionar | `receive` | Confirmada o EnTransito; RowVersion | Service L563-572 |

`OrdenCompraAccionesUi.Para` (OrdenCompraUiHelper.cs L106-131) decide qué se **ofrece**; el servidor autoriza por su cuenta. Desde el listado, el controlador vuelve a comprobar que la acción siga ofrecida (L406-416).

#### 2.2 Comprobante del proveedor (`EstadoComprobanteProveedor`: Pendiente 1, ParcialmentePagado 2, Pagado 3, Anulado 4)
- El estado **se deriva** del saldo en `RecalcularAsync` (CuentaPorPagarService.cs L937-959): saldo 0 = Pagado; nada aplicado = Pendiente; si no, Parcial. Un saldo negativo es una invariante violada y revierte todo (L950-952, L881-888).
- En una NC el mismo estado significa sin aplicar, aplicada en parte o aplicada por completo (CuentaPorPagarEnums.cs, comentario del enum).
- **→ Anulado:** `cuentasporpagar.cancel`, con motivo y sin imputaciones vigentes (L152-187). Anular libera el número (índice filtrado `Estado <> 4`).

#### 2.3 Pago (`Anulado` bool)
- **Vigente → Anulado:** `cancel`, con motivo; el proveedor no puede estar dado de baja (L305-341). Restituye los saldos de sus comprobantes. Libera el cheque (índice filtrado, AppDbContext.cs L1332-1335).

#### 2.4 Anticipo (`Anulado` bool; saldo a favor = monto − aplicaciones vigentes)
- **Vigente → Anulado:** `cancel`, con motivo y sin aplicaciones vigentes (Anticipos.cs L159-192).

#### 2.5 Imputaciones (aplicación de anticipo y aplicación de NC; `Anulada` bool)
- **Vigente → Anulada:** `cancel`, con motivo; el proveedor no puede estar dado de baja (Anticipos.cs L277-312; CxP L430-466). Restituye ambos saldos.
- Las imputaciones de un **pago** no se anulan sueltas: se anula el pago entero.

#### 2.6 Proveedor
- **Activo ↔ Inactivo:** edición (`proveedores.update`), sin condiciones.
- **Un inactivo** no recibe OC nuevas ni que se le pasen OC, ni RMA nuevos (RestriccionesOperativas.cs L35-45; OrdenCompraService.cs L89, L260-261; DevolucionService.cs L1395).
- **Un inactivo sí recibe** comprobantes, pagos y anticipos. Además se edita una OC que ya era suya y se recibe.
- **Eliminable:** ver 1.3 (ProveedorService.cs L216-297).

#### 2.7 Origen de fondos
- **Activo ↔ Inactivo:** edición (`tesoreria.configure`). Un inactivo no recibe egresos nuevos (Anticipos.cs L29-30).
- **Eliminado:** solo sin movimientos (TesoreriaService.cs L159-163).

#### 2.8 Cheque emitido (`EstadoCheque`: Emitido, Entregado, Depositado, Cobrado, Rechazado, Anulado)
- **No hay controlador ni pantalla.** `ChequeController` se borró en el commit c4409b1e (2026-10-26). `IChequeService` queda registrado (Program.cs L275) y ningún controlador lo usa.
- Ningún flujo del módulo cambia el estado de un cheque (PagoProveedor.cs, comentario de clase; prueba `Pago_ConChequeDelProveedor_LoReferenciaSinCambiarSuEstado`).

---

### 3. Matriz de permisos

#### 3.1 Mecánica
- `[PermisoRequerido]` admite varios por clase y acción (`AllowMultiple`, PermisoRequeridoAttribute.cs L18). **Se exigen el de la clase y el de la acción a la vez.**
- SuperAdmin pasa siempre (L76-79; PermissionHelper.cs L33-35).
- `update` y `edit` son alias (PermissionAliasHelper.cs L11).
- En Development con `Seguridad:OmitirPermisosEnDev=true` no se controla nada (PermisoRequeridoAttribute.cs L61-73).

#### 3.2 Acción → permiso exigido

**ProveedorController** (clase: `proveedores.view`, L16)

| Acción | Permiso |
|---|---|
| Index GET (incluida la búsqueda en vivo `parcial`) | view |
| Details GET | view. Además, con `ordenescompra.view` ve OC y total en órdenes; con `cheques.view`, los cheques vigentes; con `cuentasporpagar.view`, «Le debés»; con `productos.update`, el costo; con `productos.view` + `productos.edit` + **`cotizaciones.view`**, editar el producto (L137-163; Details_tw L9-23) |
| Create GET, Edit GET, Delete GET | view (solo redirigen) |
| CreateAjax POST | create |
| GetEditData GET, EditAjax POST | update |
| Delete POST (DeleteConfirmed) | delete |
| GetProductos GET | view. El precio se anula sin `productos.update` (L344-346) |

**OrdenCompraController** (clase: `ordenescompra.view`, L17)

| Acción | Permiso |
|---|---|
| Index, Details | view |
| Create GET/POST | create |
| Edit GET/POST | update |
| Delete GET/POST | **cancel** |
| CambiarEstado POST | update; + `receive` si el destino es Recibida (después igual se rechaza); + `cancel` si el destino es Cancelada (L382-402) |
| Recepcionar GET/POST | receive |

**CuentaPorPagarController** (clase: `cuentasporpagar.view`, L19)

| Acción | Permiso |
|---|---|
| Index, Detalle, Pago, EstadoCuenta, Antiguedad, Anticipo GET | view |
| Crear GET/POST | createinvoice |
| Pagar GET/POST, Anticipar GET/POST, AplicarAnticipo GET/POST, ImputarNotaCredito GET/POST | pay |
| Anular, AnularPago, AnularAnticipo, AnularAplicacionAnticipo, AnularImputacionNotaCredito POST | cancel |

**TesoreriaController** (clase: `tesoreria.view`, L17)

| Acción | Permiso |
|---|---|
| Index | view |
| Crear GET, Editar GET, Guardar POST, Eliminar POST | configure |

Todo POST tiene `[ValidateAntiForgeryToken]`. Lo fijan CuentaPorPagarUiContractTests L20, TesoreriaUiContractTests L25 y OrdenCompraUiContractTests L19.

#### 3.3 Roles sembrados → permisos del módulo
Fuente: RolesPermisosSeeder.cs. Catálogo en L195-239; SuperAdmin L553-555; Administrador L559-579; Gerente L581-615; Vendedor L627-648; Cajero L650-667; Repositor L669-681; Técnico L683-697; Contador L699-718.

| Permiso | SuperAdmin | Administrador | Gerente | Contador | Vendedor | Cajero | Repositor | Técnico |
|---|---|---|---|---|---|---|---|---|
| proveedores.view, create, update, delete, export | ✔ | ✔ | ✔ | solo view | — | — | — | — |
| proveedores.importar | ✔ | ✔ | — (L606) | — | — | — | — | — |
| ordenescompra.view | ✔ | ✔ | ✔ | ✔ | — | — | — | — |
| ordenescompra.create, update, receive, cancel | ✔ | ✔ | ✔ | — | — | — | **—** | — |
| cheques.* | ✔ | ✔ | — | — | — | — | — | — |
| cuentasporpagar.view | ✔ | ✔ | **—** | ✔ | — | — | — | — |
| cuentasporpagar.createinvoice, pay, cancel | ✔ | ✔ | — | — | — | — | — | — |
| tesoreria.view | ✔ | ✔ | — | ✔ | — | — | — | — |
| tesoreria.configure | ✔ | ✔ | — | — | — | — | — | — |
| productos.update (ver el costo en la ficha) | ✔ | ✔ | — (solo view y export, L620-624) | — | — | — | — | — |

- El sembrador **solo agrega** y respeta lo que se quitó a mano (L842-846). Una base existente puede diferir. Esta matriz vale para una instalación nueva.
- Pruebas: CuentaPorPagarPermisosSeedTests L60-77 y ProveedorDetailsIndicadoresPermisoHttpTests L154-207.

#### 3.4 Asimetrías y huecos de proceso
1. **El Gerente compra y recibe, pero no ve la deuda ni registra la factura ni paga.** «Registrar factura» desaparece de la OC (PermisosOrdenCompraUi, OrdenCompraUiHelper.cs L60-66) y la ficha muestra «Total en órdenes» en lugar de «Le debés». Es decisión del sembrador (L222-223, «Gerente no lo recibe implícitamente»). El rediseño no debe asumir que un mismo usuario hace todo el ciclo.
2. **El Repositor**, que es quien suele recibir la mercadería, no tiene `ordenescompra.receive`. Solo reciben Administrador, Gerente y SuperAdmin. Es decisión del propietario, no un defecto.
3. **El Contador solo consulta**: no registra comprobantes, la tarea típica de un contador. Es decisión del propietario.
4. **Costo visible sin `productos.update`.** La ficha y `GetProductos` lo ocultan (decisión D7, ProveedorController.cs L344-346; Details_tw L20). El formulario de OC serializa `PrecioCompra` de **todos** los productos activos para quien tiene `ordenescompra.create` (OrdenCompraController.cs L542-551; ordencompra-form.js L80, L324-330). La ficha de la OC muestra precio y subtotal con solo `ordenescompra.view` (Details_tw L230-231). El Gerente ve el costo en Compras y no en Proveedores. Ver D-5.
5. **«Nueva orden» se ofrece como acción principal aunque el proveedor esté inactivo** (`_ProveedorContexto.cshtml` L9, L13, L42-48 no miran `Vigente`). El servidor lo rechaza al guardar (OrdenCompraService.cs L89), después de que el usuario cargó toda la orden. Ver D-9.
6. **«Eliminar» de la OC:** la interfaz lo ofrece solo en Borrador (D6) y el servidor lo acepta en Enviada, Confirmada o Cancelada sin recepción (OrdenCompraController.cs L307-340; Service L319-354). Se llega por URL directa. Ver D-3.
7. **Eliminar una OC usa el permiso `cancel`.** En Seguridad › Roles, «Cancelar» habilita también borrar.
8. **«Registrar factura» desde la OC** mira solo `cuentasporpagar.createinvoice` y no `cuentasporpagar.view`, que exige la clase (OrdenCompraUiHelper.cs L66). Con un rol personalizado da 403. Con los roles sembrados no pasa.
9. **El vínculo a la OC en el detalle del comprobante** no mira `ordenescompra.view` (`Detalle_tw.cshtml` L83-88). Con un rol personalizado da 403.
10. **Editar un producto desde la ficha del proveedor** pide `cotizaciones.view`, un permiso de otro módulo, porque abre el modal del Catálogo (Details_tw L22-23).
11. **«Eliminar proveedor»** se ofrece sin comprobar antes los bloqueos. El servidor rechaza con mensaje y el diálogo los anticipa (`_ProveedoresResultados.cshtml` L211).
12. **CambiarEstado a Recibida** con `receive` pasa el control del controlador (L391) y el servicio lo rechaza siempre (L490-494). Es un control sin efecto, inofensivo.

---

### 4. Reglas que el rediseño NO debe tocar

**Importes, IVA y descuentos (Compras)**
- Precio unitario con IVA incluido; subtotal de línea = cantidad × precio; total = máx(0, subtotal − descuento); el IVA nunca se vuelve a sumar (OrdenCompraService.cs L680-735).
- IVA por línea con la alícuota del producto, guardada como foto (`ProductoIvaResolver`, L717-728).
- Descuento prorrateado para el desglose (L722, L730-731).
- Tope del subtotal (L699-703). Descuento no negativo ni mayor que el subtotal (L131-139).
- La vista previa del formulario no manda: el servidor recalcula (OrdenCompraController.cs L540-541).

**Comprobantes**
- Importes **informados por el proveedor**: el ERP no calcula IVA, no cambia costo, no mueve stock ni Caja (ComprobanteProveedor.cs, comentario de clase). Prueba `Contrato_ElServicioNoReferenciaCajaStockCostoNiIvaDeProductos` (CuentaPorPagarServiceTests L954) y `NoRegresion_...` (L901).
- Neto + IVA = Total, tolerancia 0,01 (CuentaPorPagarService.cs L35, L101-102). No hay campo de percepciones.
- Máximo 2 decimales (L94, L1039). Montos sin ambigüedad (`MontoSinAmbiguedad`, CuentaPorPagarModels.cs L20-25).
- Número normalizado y único entre los no anulados (L70, L119-123; AppDbContext.cs L1304-1306).

**Saldos e imputación**
- Saldo = total − (pagos vigentes + NC recibidas vigentes + anticipos aplicados vigentes). En una NC: total − sus aplicaciones vigentes. Se calcula **desde la base, no desde el tracker** (L903-934).
- `SaldoPendiente` y `Estado` se recalculan en cada operación (L937-959). Un saldo negativo revierte todo (L950-952, L881-888).
- Pago: suma imputada = monto (L210-214); cada parte ≤ saldo (L263-266); sin NC ni anulados ni otro proveedor (L256-261); sin repetir el comprobante (L980-981).
- NC: total ≤ saldo de la NC; cada parte ≤ saldo del destino; no se aplica a sí misma ni a otra NC (L376-404).
- Anticipo: total ≤ saldo a favor; cada parte ≤ saldo de la factura (Anticipos.cs L234-252).
- Contrato de interfaz: el monto del pago y el total del comprobante **no se escriben** (CuentaPorPagarUiContractTests L149, L187).

**Idempotencia**
- `ClaveIdempotencia` por formulario: pagos (L223-230, índice único AppDbContext.cs L1322-1324), anticipos (Anticipos.cs L112-119, índice L1360-1362), aplicaciones de anticipo y de NC (Anticipos.cs L212-218; CxP L361-367; índices no únicos L1378 y L1404, protegidos por el candado).
- La clave se genera en el GET (CuentaPorPagarController.cs L152, L217, L259, L313) y **se conserva** al volver por error (L398-399, L417-418, L434, L450). Un rediseño de varios pasos o con AJAX tiene que mantener **una clave por operación** y reutilizarla al reintentar.
- Pruebas: `Mismo_Formulario_Simultaneo_Registra_Un_Solo_Pago` (CuentaPorPagarSqlServerTests L183) y `Pago_ReenviarElMismoFormulario...` (CuentaPorPagarServiceTests L436).

**Concurrencia y transacciones**
- Candado por proveedor (`UPDLOCK, HOLDLOCK, ROWLOCK`) en **toda** escritura de CxP (CuentaPorPagarService.cs L18-29, L857-896), en la baja del proveedor (ProveedorService.cs L222-225) y en el alta, edición y baja de OC (OrdenCompraService.cs L87-89, L195-200, L208-211, L340-341).
- Candado por origen de fondos (TesoreriaService.cs L16-27; Anticipos.cs L23).
- RowVersion en la edición del proveedor (ProveedorService.cs L146-147, L179; `GetEditData` lo entrega en base64), en la edición de la OC (OrdenCompraService.cs L224-225, L243), en la **recepción**, donde se toca la cabecera para que un reenvío choque (H3-Q1, L563-566, L629), y en la edición de un origen (TesoreriaService.cs L106-108).
- Pruebas: OrdenCompraRecepcionSqlServerTests L103 y L127; CuentaPorPagarSqlServerTests L127-222.

**Stock al recibir**
- Solo `RecepcionarAsync` ingresa stock (OrdenCompraService.cs L555-668): no supera lo pedido (L594-599); cantidades enteras, y si una no se enlaza no se recibe nada (controller L486-494); entrada en Kardex con `OrdenCompraId` y costo informado = precio de la OC (L580-610, L640-645).
- **No cambia el costo del producto** (prueba `Recepcionar_Dolarizado_NoModificaElCostoNiSuReferenciaEnDolares`).
- Bloqueo compartido de precios de moneda de punta a punta (L557; MonedaBloqueo.cs).
- La OC se cierra solo con todas las líneas completas (L622-623).
- CambiarEstado nunca lleva a Recibida (L490-494).

**Bloqueos de baja**
- Proveedor: ver 1.3 (ProveedorService.cs L235-281).
- OC: ver 1.6 (OrdenCompraService.cs L324-345).
- Origen: ver 1.13 (TesoreriaService.cs L159-163).
- Comprobante y anticipo: sin imputaciones vigentes.
- Anular algo de un proveedor dado de baja: prohibido.

**Proveedor inactivo:** RestriccionesOperativas.cs L35-45 (OC y RMA nuevos no; lo pendiente sí).

**Moneda:** CxP y OC operan **solo en pesos** (no hay campo de moneda en ComprobanteProveedor, PagoProveedor ni OrdenCompra). En modo dolarizado, el precio en pesos de la OC es la proyección del costo en USD (Producto.cs L90-96).

**Auditoría**
- CxP y Tesorería agregan el evento **en la misma transacción** que el cambio (CuentaPorPagarService.cs L54-59; TesoreriaService.cs L127, L168). Prueba `Auditoria_CadaOperacionDelLibroDejaSuEventoEnLaMismaTransaccion`.
- Cancelar una OC audita lo recibido (OrdenCompraService.cs L506-510).
- Las anulaciones conservan quién, cuándo y por qué, y **no borran** nada.
- `CreatedBy` y `UpdatedBy` se ponen solos (AppDbContext.cs L3976-3997).

**Circuito de estados de la OC:** solo avanza, sin volver a Borrador (OrdenCompraTransiciones.cs L5-21). Saltar pasos cambia una regla (ver 6).

**Número de la OC:** prefijo configurable (PrefijosNumeracion), año y secuencia de 4 dígitos, único entre las no eliminadas (OrdenCompraService.cs L527-553; AppDbContext.cs L769-771).

**Un cheque físico respalda un solo pago o anticipo vigente** (Anticipos.cs L34-59; índices AppDbContext.cs L1332-1335 y L1363-1366).

---

### 5. Dependencias con otros módulos (vistas desde el proceso)

- **Inventario (stock y producto):**
  - La recepción llama a `MovimientoStockService.RegistrarEntradasAsync` (MovimientoStockService.cs L475-555): `StockActual +=` y Kardex de entrada.
  - Los productos inactivos no se ofrecen en la OC (OrdenCompraController.cs L538). El alta en el servidor **no** los rechaza: solo se rechazan los eliminados, por `CargarProductosActivosOThrowAsync`, que mira `IsDeleted`.
  - «Reponer», desde el tablero y las alertas, abre la OC con el producto precargado.
  - La asociación proveedor-producto restringe la OC.
  - **No verificado:** la recepción no da de alta unidades serializadas (`ProductoUnidad`) de productos con `RequiereNumeroSerie`. No se revisó si la venta de esas unidades queda trabada.
- **Cuentas por pagar ↔ Compras:** la OC es **informativa** en el comprobante (FK opcional, ComprobanteProveedor.cs). No hay conciliación entre lo recibido, la OC y lo facturado. Una OC puede tener varias facturas sin tope ni aviso.
- **Caja:** ninguna (D-03; TesoreriaUiContractTests L112 `LaTesoreria_EstaSeparadaDeLaCajaDeVentas`).
  - Un pago «en efectivo» con un origen de tipo Efectivo **no** registra egreso en la Caja de ventas. Caja no tiene un concepto de pago a proveedor; solo GastoOperativo o ExtraccionEfectivo (ConceptoMovimientoCaja.cs).
  - Si el efectivo sale del cajón, el usuario lo carga dos veces y nada los vincula.
- **Cheques emitidos:** la entidad existe y no tiene pantalla. Los pagos y anticipos con medio Cheque solo pueden referenciar cheques cargados antes del retiro; si no hay ninguno, el número va en Referencia (`Pagar_tw` L123-143). Los cheques vigentes heredados bloquean bajas y cambios de proveedor.
- **Dólar y moneda:** todo en pesos. La recepción toma el bloqueo de precios de moneda. Una factura en dólares de un proveedor no se puede registrar como tal.
- **Devoluciones y RMA:** `RMA.ProveedorId`. El reclamo nuevo exige proveedor activo. La baja del proveedor **no** mira los RMA abiertos (ver D-10). La NC que el proveedor emite por el reclamo se carga a mano en CxP; no hay vínculo.
- **Planillas:** exportar e importar proveedores. La importación, según su componente, crea o cambia datos; no se verificó si aplica las mismas reglas del servicio (verificador del CUIT, desactivación).
- **Calidad de datos:** CUIT provisional (DEC-07) fuera de la unicidad; aviso en la ficha.
- **Configuración:** el prefijo del número de OC (`TipoPrefijoNumeracion.OrdenCompra`).
- **Seguridad:** auditoría (`SeguridadAuditoriaService`) y roles.
- **Tablero:** `DashboardService.cs` L829 usa las OC.
- **Ventas:** no tienen relación directa con proveedores.

---

### 6. Riesgos de simplificación

#### 6.1 Fusiones o reducciones peligrosas
1. **Pagar, aplicar NC y aplicar anticipo en una sola operación.**
   - Hoy son tres operaciones del servicio, cada una con su transacción, su clave y su auditoría.
   - Una pantalla única que dispare las tres en serie puede quedar a medias: si la segunda falla, la primera ya está confirmada. Un reintento con claves nuevas duplica lo primero.
   - Se puede **mostrar** todo junto (los servicios de lectura ya existen, 1.8). **Ejecutarlo junto** necesita un servicio atómico nuevo, con autorización.
2. **Recibir y crear la factura automáticamente.** Rompe D-03: los importes del comprobante los informa el proveedor y el libro no se alimenta de stock ni de la OC. Lo que sí se puede: **precargar como sugerencia** total, neto e IVA de la OC (o de lo recibido) en el formulario, siempre editables.
3. **Saltar estados de la OC** («Ya llegó», de Borrador o Enviada directo a recibir).
   - Cambia `OrdenCompraTransiciones` y la regla de que solo se recibe desde Confirmada o En tránsito (Service L568-572). **Requiere autorización.**
   - La alternativa sin cambiar reglas es encadenar en la interfaz Enviada → Confirmada → recepción. Cada paso es irreversible y tiene su propia confirmación. Si falla la recepción, la OC queda Confirmada: hay que decirlo.
4. **Marcar Recibida desde el listado o con un botón «Cerrar».** Nunca por CambiarEstado. Siempre por Recepcionar con RowVersion; si no, se da por recibida sin stock (L488-494).
5. **Pago «a cuenta»** (escribir un monto mayor que lo imputado). Prohibido por L213-214; para eso existe el anticipo. Unificar las pantallas de pago y anticipo es posible si cada envío sigue yendo a su operación.
6. **Recepción masiva o desde el listado.** Tiene que mandar RowVersion por OC y cantidades enteras por línea. El controlador descarta la recepción entera si alguna cantidad no es entera (L486-494).
7. **Edición en línea** del proveedor o de la OC (por ejemplo, desde una tabla): tiene que llevar RowVersion. Sin él, el servicio rechaza (ProveedorService.cs L146-147; OrdenCompraService.cs L224-225).
8. **Una «ficha de proveedor» que junte las cuatro pestañas** (resumen, OC, cuenta y tesorería). Hay que conservar el control de permisos por bloque **del lado del servidor** (DEF-008, D7 y D11; ProveedorController.cs L137-163). No se puede cargar el saldo, el costo ni los cheques para después ocultarlos con CSS.
9. **Quitar los pasos «Elegí proveedor → Continuar».** Es seguro cuando el proveedor llega por la ruta: los formularios ya lo resuelven (CuentaPorPagarController.cs L369-420).
10. **Dar de alta un proveedor desde la OC.** Es seguro si llama a `CreateAjax` (verificador del CUIT, unicidad) y el usuario tiene `proveedores.create`.
11. **Cambiar el formato o la normalización del número de comprobante** (por ejemplo, una máscara A-0001-00001234). Cambia la clave de unicidad y puede chocar con datos existentes. Requiere autorización y migración de datos.
12. **Reemplazar el `<details>` de anulación** por un diálogo: tiene que conservar el motivo **obligatorio del lado del servidor** y la protección contra doble envío (UiContractTests L77).

#### 6.2 Confirmaciones
**Obligatorias por integridad:**
- Cancelar una OC: irreversible y deja auditoría.
- Eliminar una OC o un proveedor.
- Confirmar la recepción: mueve stock y Kardex. El botón «Confirmar recepción» es la confirmación; conviene un resumen de lo que entra.
- Toda anulación de CxP, con motivo obligatorio (el servidor lo exige).
- Eliminar un origen de fondos (diálogo compartido, TesoreriaUiContractTests L60).
- El envío del pago: hoy el resumen del total es la confirmación (`Pagar_tw` L179-190). Para un pago grande, mostrar el total antes de enviar es razonable.

**Candidatas a aligerarse:**
- «Marcar como enviada» y «Marcar como confirmada»: también son irreversibles, pero el impacto es bajo (no mueven stock ni dinero) y siempre se puede cancelar. Se pueden reducir a un clic con un texto claro, o integrar en el alta (la casilla «Ya la mandé» existe) y en la recepción.
- «Marcar en tránsito»: casi no aporta, porque la recepción parcial ya la pone En tránsito.

#### 6.3 Qué se puede mover libremente
- Ubicación de pantallas, pestañas, orden de los campos, textos y fusión **visual**: por ejemplo, ficha de OC con factura y pago en paneles.
- Precargas que no cambian reglas:
  - origen único o el último usado;
  - total de la OC como sugerencia;
  - proveedor desde la ruta;
  - aviso de NC o anticipos a favor;
  - vínculo directo a cada NC sin aplicar desde la cuenta corriente;
  - búsqueda de comprobantes por proveedor: hoy solo busca por número (CuentaPorPagarService.cs L511-513). Ampliarla es una consulta, no una regla.
- Pasar `Activo` a una acción «Desactivar o reactivar» aparte: es la misma `EditAjax`.

---

### 7. Defectos e inconsistencias (no corregidos)

No encontré defectos **CRÍTICOS** ni **ALTOS** en las reglas de dinero de CxP: candado, idempotencia, invariantes y anulaciones están bien. Los hallazgos son de Compras, de consistencia y de permisos.

> Nota del coordinador: la exploración en el navegador encontró después que, con Atrás y reenviar, el mismo pago se registra dos veces, porque la clave de idempotencia se genera de nuevo al abrir el formulario. El diagnóstico lo registra como P-40, CRÍTICO.

**D-1 · MEDIO — El número de la OC se asigna al abrir el formulario: una colisión deja el formulario trabado.** `GenerarNumeroOrdenAsync` corre en el GET (OrdenCompraController.cs L130-131) y el número viaja oculto (`Create_tw.cshtml` L111). Si dos usuarios abren «Nueva orden» a la vez, el segundo recibe «Ya existe una orden con el número…» (OrdenCompraService.cs L76-79). El controlador devuelve el mismo modelo con el mismo número (OrdenCompraController.cs L209-214), así que todo reintento vuelve a fallar hasta recargar, y al recargar se pierden las líneas cargadas. Lo mismo pasa con un doble envío: el primero se guarda y el segundo muestra error, y el usuario puede creer que no se guardó y repetir la orden. El número oculto también se puede manipular (solo se controla que sea único). **No se ejecutó para comprobarlo.**

**D-2 · MEDIO — Eliminar una OC no mira los comprobantes vinculados.** `DeleteAsync` controla cheques, recepciones y movimientos, pero no `ComprobantesProveedor.OrdenCompraId` (OrdenCompraService.cs L319-354). La FK es Restrict, pero la baja es lógica y no la dispara. CxP acepta vincular facturas a OC en Borrador: el formulario solo excluye las Canceladas (CuentaPorPagarService.cs L830-834) y el servicio no mira el estado (L111-117). Se puede vincular una factura a una OC en Borrador y después eliminarla: el comprobante queda apuntando a una OC eliminada. El enlace del detalle (`Detalle_tw` L87) lleva a «Orden de compra no encontrada», y el número queda libre para que lo reutilice una OC nueva (índice filtrado, AppDbContext.cs L769-771). Es el mismo problema que H9-M6 resolvió para el Kardex (Service L329-337), sin resolver para los comprobantes.

**D-3 · BAJO — Eliminar una OC: la interfaz dice «solo Borrador» y el servidor acepta más.** D6 (OrdenCompraUiHelper.cs L127-128) frente a OrdenCompraController.cs L307-340 y Service L324-345: por URL se elimina una OC Enviada, Confirmada o Cancelada sin recepción. Agrava D-2.

**D-4 · MEDIO (dinero) — La detección de facturas duplicadas depende del texto exacto del número.** Solo se recorta y pasa a mayúsculas (CuentaPorPagarService.cs L70). «A-0001-00001234», «A 0001 00001234» y «A-1-1234» son números distintos (L119-123; índice L1304-1306). La misma factura cargada con otro formato pasa como nueva y se puede pagar dos veces. Corregirlo cambia la clave de unicidad (ver 6.1, punto 11).

**D-5 · MEDIO (permisos) — El costo se ve fuera de la decisión D7.** Ver 3.4, punto 4: OrdenCompraController.cs L542-551 serializa `PrecioCompra` de todo el catálogo activo para `ordenescompra.create`, y la ficha de la OC muestra precios con solo `view`. Contradice ProveedorController.cs L344-346 y Details_tw L20. Necesita decisión: o el costo de compra es visible para quien compra, y conviene decirlo en D7, o hay que filtrarlo.

**D-6 · MEDIO — Los cheques emitidos no tienen pantalla, pero siguen gobernando reglas.** No hay controlador desde c4409b1e. Un cheque heredado en Emitido, Entregado o Depositado:
- impide eliminar al proveedor para siempre (ProveedorService.cs L242-253);
- impide cambiar el proveedor de la OC (OrdenCompraService.cs L213-215);
- impide eliminar la OC (L342-345);
- y no hay forma de pasarlo a Cobrado o Anulado.

Los permisos `cheques.*` siguen sembrados (RolesPermisosSeeder.cs L212-220) sin uso, salvo `cheques.view` en la ficha. Un pago con medio Cheque y sin `ChequeId` se acepta (L199-200 solo frena lo contrario), así que la regla R-21 (un cheque, un pago) no se controla para esos pagos: dos pagos pueden citar el mismo número de cheque en Referencia.

**D-7 · BAJO — Año del número de la OC en UTC.** `DateTime.UtcNow.Year` (OrdenCompraService.cs L529), no el día comercial. Entre las 21:00 y las 24:00 del 31/12 (UTC-3), las OC salen con el año siguiente. La fecha de hoy es 2026-12-31.

**D-8 · BAJO — Secuencia de la OC con orden alfabético.** `OrderByDescending(o => o.Numero)` sobre texto (L533-538). Pasada la OC 9999 del año, «…-9999» queda alfabéticamente por encima de «…-10000» y se repetiría el 10000. Además, eliminar la última OC libera su número (`!o.IsDeleted`). Es poco probable por volumen.

**D-9 · BAJO — «Nueva orden» se ofrece para un proveedor inactivo.** `_ProveedorContexto.cshtml` L9-13 y L42-48. El rechazo llega recién al guardar (OrdenCompraService.cs L89), después de cargar todo. La lista de proveedores del formulario lo muestra «(inactivo)» porque viene fijo (OrdenCompraController.cs L531-536).

**D-10 · BAJO — Baja de proveedor sin evento de auditoría y sin mirar los RMA abiertos.** `DeleteAsync` solo deja log (ProveedorService.cs L289); no usa `SeguridadAuditoriaService`. Tampoco el alta, la edición, el cambio de CUIT ni la desactivación: solo `UpdatedBy` y `UpdatedAt` guardan el último cambio. No controla `RMAs` pendientes del proveedor (DevolucionService.cs L1327-1340 tiene la consulta).

**D-11 · BAJO — Fechas futuras admitidas en CxP.** La emisión del comprobante, la fecha del pago y la del anticipo solo exigen año ≥ 2000 (CuentaPorPagarService.cs L77, L195; Anticipos.cs L96). La OC sí limita la emisión a hoy + 1 (OrdenCompraViewModel.cs L62). Un pago con fecha futura no aparece en el resumen de Tesorería del mes.

**D-12 · BAJO — CambiarEstado sin RowVersion.** Desde la ficha (`desdeIndex=false`), una pestaña vieja puede cancelar una OC que mientras tanto se recibió en parte. La transición sigue siendo válida (L477-516), pero el aviso que vio el usuario («lo que falta recibir ya no se recibe») estaba calculado con datos viejos. Queda auditado.

**D-13 · BAJO (no verificado en ejecución) — Una línea de otra OC en la edición.** `UpdateAsync` trata como nueva una línea cuyo `Id` no es de esta OC y la agrega con ese `Id` (L284-302). EF Core la rastrea como Modified, porque la clave generada ya viene puesta, e intentaría moverla y poner `CantidadRecibida = 0`. Solo pasa con un POST armado por alguien con `ordenescompra.update`. El RowVersion de la línea, nulo, debería hacer fallar el UPDATE por concurrencia.

**D-14 · BAJO — Sugerencia de reposición como regla en el controlador.** `StockMinimo*3 - StockActual` (OrdenCompraController.cs L154) es una heurística sin fuente ni configuración, en el controlador. No es una regla protegida: se puede mover.

**D-15 · BAJO — Editar un origen con movimientos cambia la historia.** El código, el nombre y el tipo de un origen con pagos se pueden editar (TesoreriaService.cs L118-123): el resumen y los pagos anteriores muestran el nombre nuevo.

**Inconsistencias de presentación**, para el rediseño; no son defectos de regla:
- «Saldo pendiente» del listado de CxP (bruto, sin NC ni anticipos, L516-518), «Le debés» de la ficha (neto, L770) y la Antigüedad (bruta) dan tres cifras distintas de «deuda».
- La lista de proveedores de CxP incluye los inactivos sin marcarlos (L822-824).
- El aviso «Registro administrativo: no genera movimientos de Caja» (`Pagar_tw` L36) es correcto, pero un usuario de 60 años entenderá que pagó «en efectivo» y la Caja no lo muestra.
- El comprobante no admite percepciones ni impuestos internos: el total es siempre neto + IVA. Es una limitación fiscal; cambiarla requiere autorización.

---

### 8. Lo que no pude verificar
- Nada se ejecutó: los defectos D-1, D-2, D-3 y D-13 salen de la lectura del código.
- Las reglas de la importación por planilla de proveedores (otro agente).
- El efecto en ventas de recibir productos serializados sin unidades.
- La matriz de permisos de una base **existente**: el sembrador solo agrega.
- El comportamiento real del JS (`cuenta-por-pagar-imputacion.js`, `ordencompra-form.js`) más allá de los contratos leídos.
- Si `RecepcionarAsync` corre con productos inactivos: `CargarProductosActivosOThrowAsync` solo mira `IsDeleted`, así que se recibiría.

## Parte 3. Superficies indirectas y referencias entre módulos (agente de descubrimiento indirecto)

### Hallazgos que cambian el mapa
- Cheques emitidos: servicio (`IChequeService`, Program.cs:275), permisos «cheques» sembrados (RolesPermisosSeeder.cs:212-220) y ViewModels, sin controlador ni vista. Rastros: ficha «Cheques vigentes» solo si hay (Details_tw:13,17-18,103-109); selector «Cheque emitido» en Pagar_tw:123-141 / Anticipar_tw:117-135 solo si hay; si no, «el número va en Referencia». TesoreriaUiContractTests:95-106 fija que los pagos no emiten cheques propios (ausencia deliberada).
- Caja: sin concepto de pago a proveedor; Pagar_tw:36 «Registro administrativo: no genera movimientos de Caja».
- Reclamos al proveedor (RMA): solo en Devolución (DevolucionController:410, 742-776 CrearRMA; Detalles.cshtml:569-616 diálogo; :458-474 sección). `RMAs` (:735) no lista nada. La ficha del proveedor no muestra reclamos.
- `Services/Moneda/ProveedoresDolar.cs`: falso positivo (proveedores de cotización).
- Dashboard calcula OC pendientes (DashboardViewModel:72-74,132; DashboardService:198,254-259,806-836) y ninguna vista lo muestra.

### Entrantes
- Menú lateral (_Layout:108-166) y NavegacionModulos.cs:126-133.
- Dashboard «Reponer» → /OrdenCompra/Create?productoId= (Index.cshtml:556-560, ordenescompra.create).
- AlertaStock «Generar orden de compra» (_AlertaStockListadoPartial:195).
- Catálogo, menú de fila «Generar orden de compra» (_ProductoFila:22-23,210; _Productos:178-181; inventario-productos.js:275).
- MovimientoStock «Compra OC-…» → OC/Details, «Proveedor: …» → Proveedor/Details (_MovimientoStockListadoPartial:140-152). Kardex solo rótulo «OC».
- Devolución «Ir a Proveedores» si no hay proveedores activos (Detalles:610-612).
- Calidad de datos → /Proveedor/Details/{id} (CalidadDatosUi:150).
- Planillas vuelven a /Proveedor (PlanillasUi:58-70,219-224).
- Recorridos de ayuda de Tablero e Inventario entran a /OrdenCompra/Create (anclas compras-proveedor, compras-agregar, compras-guardar).
- Prefijos de numeración (OC). Scripts QA csp-roles, p05, p02, install recorren las rutas.
- Sin enlaces desde Caja, Reportes, Home, Seguridad, ML, ConfiguracionPago, Moneda, Documentos. Sin notificaciones de OC/CxP. Sin buscador global.

### Salientes
- Ficha → «Editar» producto: /Catalogo?searchTerm=…&editarProducto={id} (proveedor-module.js:235), solo con productos.view + productos.edit + cotizaciones.view (Details_tw:23).
- Index → CalidadDatosAviso (:76) y PlanillasMenu (:80, oculto con ErrorCarga). Ficha → CalidadDatosAviso registro (:59). tel:/mailto: (:133,137).
- Drawer: localidad → /api/localidades/buscar (localidad-buscador.js), _ProvinciaOpciones.
- Ayuda: los cuatro _Ayuda* abren Views/Ayuda/_DialogoGuias.
- Internos: _ProveedorContexto (22,44,51,75,82,89,96,117-128) con Nueva orden, Pagar, Crear comprobante, Anticipar, Antigüedad y pestañas Resumen / Órdenes / Cuenta corriente; «Editar proveedor» solo en Details (:57). Details → EstadoCuenta (:74). OC Details/fila → CxP/Crear?ordenCompraId (:69,113; fila:125). CxP Detalle → OC (:87). Anticipar/Pagar → Tesoreria (:66/:80). Antigüedad → EstadoCuenta (:75). Tesorería reutiliza _CxpAlertas y cuenta-por-pagar-errores.js. OC Index con proveedor usa _ProveedorContexto (SinBarraModulo).
- La ficha no lista órdenes ni reclamos (solo la pestaña «Órdenes» del contexto).

### Funcionalidades en otros controladores
- Planillas: Bajar, Descargar, Subir, Lote, Errores, Aplicar, Descartar, Deshacer, DescargarAlta, LoteAlta, ErroresAlta, AplicarAlta, DescartarAlta, DeshacerAlta. Permisos proveedores.export/importar/create/update/delete (PlanillasUi). Vistas Lote, LoteAlta, LotePlanilla, _DeshacerPlanilla, _PlanillaPasos, _PlanillasAnteriores, _PlanillaFilas.
- Calidad de datos: 8 reglas PRV-* (CatalogoReglasCalidad:82-99), plantilla de corrección (PlantillasCorreccion:561-699), RestriccionesOperativas.ExigirProveedorActivoAsync.
- Relación producto–proveedor: solo en el drawer del proveedor (picker); la usa el formulario de OC (OrdenCompraController:553-564); el formulario de producto no tiene selector de proveedor (_ProductoFormulario:172 solo texto). ProductoService:704-708 impide eliminar producto con OC abiertas.
- Reportes: IVA de compras (ReporteService:414-423), Valoración de stock, Márgenes (precio de compra). Ningún reporte lista proveedores.
- Ayuda: AyudaProveedores.cs (~33 recorridos, 10 guías), Guias/Proveedores (8) y Guias/Compras (2); menciones cruzadas en Inicio, Inventario, Clientes, Ventas, Configuración, Reportes. Contratos: data-ayuda-ancla proveedores-*/compras-*/tesoreria-*, #filtro-buscar, [data-proveedor-acciones], #proveedor-contexto-mas, #btn-recibir, #btn-recibir-todo, #btn-confirmar, #oc-eliminar-resumen, [data-cxp-resumen-listado], #cxp-filtros, #rma-proveedor.
- Importación de maestros por CLI (sin UI).

### Endpoints
- Propios: POST /Proveedor/CreateAjax, POST EditAjax, GET GetEditData/{id}, GET GetProductos/{id} (costo nulo sin productos.update); ?parcial=true en Proveedor y OrdenCompra (erp-listado.js). OC, CxP y Tesorería: solo formularios POST con redirección.
- Ajenos: /api/localidades/buscar, Planillas, CalidadDatos.

### Posible código muerto (E)
- Datos de OC pendientes del Dashboard, sin vista.
- ChequeService/ViewModels/permisos «cheques» sin pantalla (dominio vivo: CxP los lee).
- GET que solo redirigen: Proveedor/Create :166, Edit :209, Delete :295; OrdenCompra/Recepcionar GET :444.
- Comentario residual a proveedor-modal-base.js (modal-form-base.js:5).
- Sin vistas, parciales ni JS huérfanos en las cuatro carpetas.

### Pruebas que fijan contratos
- e2e: cuentas-por-pagar-flujo.spec.js (4). e2e-js: cxp-envios (26), ordencompra-doble-envio (7), ordencompra-recepcion-enteros (3), ordencompra-ui2 (6), compras-avisos-error, compras-caja-envio-involuntario, planillas-menu (3), glob03b-handlers, glob03b-cotizacion-ml:125-158, escape-atributos:27-131, encabezado-titulo-ayuda:38, scroll-affordance-fade:55, devolucion-envios:27-172; e2e-ayuda capturas y recorridos. e2e-smoke no incluye el módulo.
- scripts/qa/csp-roles/escenarios/proveedor-cliente.js:14-71 fija selectores del drawer.
- Unit: ProveedorModuloContractTests, ProveedorViewModelValidationTests, OrdenCompraUiContractTests, OrdenCompraControllerMensajesTests, CuentaPorPagarUiContractTests, TesoreriaUiContractTests, NavegacionModulosTests:44-47, AccesibilidadEstructuraContractTests:84, ProductoEditarModalAccesibilidadContractTests:55,68, ProductoGetJsonPermisoContractTests:32, AccionesMutantesTodosLosControllersContractTests, AyudaCatalogoTests:227-230.
- Integration: CuentaPorPagarHttpTests, CuentaPorPagarPermisosSeedTests, OrdenCompraBacklogHttpTests, OrdenCompraRecepcionEnterosHttpTests, ComprasStockCamposValidacionHttpTests, ProveedorDetailsIndicadoresPermisoHttpTests, ProveedorIndexErrorCargaHttpTests, ProveedorBajaConSaldoCxpTests, ListadosEstadoActividadHttpTests:136,159,269.

### Clasificación A–E
- A propio: vistas de las cuatro carpetas + _ProveedorContexto; 11 JS; proveedor-module.css, ordencompra-module.css, .proveedor-contexto de modulo-tabs.css; AyudaProveedores y guías; CuentaPorPagarUiHelper, OrdenCompraAccionesUi.
- B compartido: modal-form-base.js (también Cliente), erp-listado.js/css, Planillas, CalidadDatos, localidad-buscador, _ProvinciaOpciones, _DialogoGuias, barra de módulo, shared-ui.js, csp-actions.js, input-rules.js.
- C dependencia: Catálogo/Producto (picker, editarProducto, Generar OC), Alertas de stock, Reponer del tablero, MovimientoStock/Kardex, Prefijos, Seguridad (permisos).
- D fuera de alcance: RMA en Devolución, Reportes IVA/Valoración/Márgenes, Caja, ProveedoresDolar, DiagnosticoController, CLI de maestros.
- E posible obsoleto: OC pendientes del Dashboard; ChequeService sin pantalla; GET que solo redirigen; comentario residual.

## Parte 4. Arquitectura frontend y Modern Web Guidance (agentes 6 y 8)

Fecha: 2026-12-31. Worktree leído: `la raíz del repositorio` (origin/main 2fddc6c3), solo lectura.
Alcance: las cuatro pestañas del módulo (Proveedores, Órdenes de compra, Cuentas por pagar, Tesorería), con
`Views/Proveedor/*`, `Views/OrdenCompra/*`, `Views/CuentaPorPagar/*`, `Views/Tesoreria/*`, `Views/Shared/_ProveedorContexto.cshtml`,
sus scripts y hojas propias y las piezas compartidas que usan.

Fuentes de Modern Web Guidance: `npx -y modern-web-guidance@latest retrieve` de las 16 guías pedidas
(responsive-table, sortable-table, dialog, declarative-dialog-popover-control, menu, viewport-aware-dropdowns, forms,
required-field-feedback, accessible-error-announcement, tabs, accordion, content-first-noise-reduction, navigation-drawer,
accessibility, respect-os-text-scale, form-factor-adaptation). Los estados Baseline citados salen textualmente de esas guías.

Lo que **no** se verificó (por la consigna: sin correr la app, sin `npm`, sin navegador): estilos calculados, contraste
medido, comportamiento real de lectores de pantalla, tamaño real de los objetivos táctiles en cada ancho, peso de la página
con un catálogo grande y el orden de foco en vivo. Todo lo que dice «verificar» queda para el agente de Playwright.

---

### 1. Inventario de componentes visuales

Leyenda de decisión: **C** conservar · **Ce** centralizar (llevar a una pieza compartida o usar la que existe) ·
**R** reemplazar (otra técnica) · **E** eliminar.

| # | Componente | Dónde (archivo:línea) | Variantes encontradas | Relación con el catálogo | Decisión |
|---|---|---|---|---|---|
| 1 | Encabezado de pantalla | Listados: barra de `_Layout` + `h1.sr-only` (`Proveedor/Index_tw`, `Tesoreria/Index_tw:27`). Ficha de proveedor: `_ProveedorContexto` (h1 visible, chip, acción principal, «Más», pestañas). Formularios y detalles de CxP/Tesorería/OC: `header.erp-seccion` + miga + `.erp-encabezado` | 3 formas; OC usa clases propias (`.oc-ficha__ruta`, `.oc-ficha__cabecera`) | `.erp-encabezado` canónico (erp-legible) | **C** (`.erp-encabezado`); OC pasa a la forma común |
| 2 | Miga de pan | `_ProveedorContexto:21`, `OrdenCompra/Details_tw:45` (`.oc-ficha__ruta`), `OrdenCompra/Create_tw`, 9 vistas de CxP y `Tesoreria/Form_tw` | marcado copiado a mano en 21 vistas del ERP (13 del módulo): `nav[aria-label="Ruta de navegación"].flex.flex-wrap.items-center.gap-2.text-slate-400` + chevrons; OC con clase propia a 14 px | no hay parcial de miga en el catálogo | **Ce**: parcial `_Miga` + clase `erp-miga` (escritor: coordinador) |
| 3 | Pestañas del proveedor | `_ProveedorContexto:114` `nav.modulo-tabs[data-modulo-tabs]` con `a.modulo-tab[aria-current="page"]` | una | `modulo-tabs.css/.js` canónico | **C** (es navegación entre páginas, correcto según la guía *tabs*) |
| 4 | Barra de herramientas del listado | `Proveedor/Index_tw:56`, `OrdenCompra/Index_tw:50`, `CuentaPorPagar/Index_tw:100` | Proveedores: búsqueda en vivo + Calidad de datos + Importar/Exportar + «Nuevo proveedor», el orden vive dentro de los resultados. OC: búsqueda en vivo + «Más filtros» con contador. CxP: búsqueda clásica (sin `data-listado`, sin script) + «Más filtros» sin contador | patrón Venta/Index (STANDARD §16) | **Ce**: las tres con el mismo patrón (búsqueda en vivo, «Más filtros» con contador) |
| 5 | Filtros rápidos | `_ProveedoresResultados:93` (con contador), `_OrdenesResultados:56` (con contador; 3 ramas `<a>` repetidas, `:63/:70/:77`, solo para sumar `data-ayuda-ancla`), `CuentaPorPagar/Index_tw:178` (sin contador), `Tesoreria/Index_tw:36` (período) | `aria-label` distinto: «Estado de los proveedores» vs «Filtros rápidos» (genérico, repetido) | `.erp-filtros-rapidos` canónico | **C** + unificar (contador en CxP si el servidor lo da; una sola rama con el ancla condicional) |
| 6 | Búsqueda en vivo | `erp-listado.js` (región `#proveedores-resultados`, `#ordenes-resultados`) | CxP no la usa | canónico | **C**; el anuncio de resultados debe salir de la región reemplazada (ver §4) |
| 7 | «Ordenar» | `_ProveedoresResultados:105` `select#filtro-orden[data-proveedor-orden]` → `proveedor-index.js:10-28` envía el formulario en cada `change` | solo Proveedores; Antigüedad (`Antiguedad_tw`) usa selector + botón «Ver» **porque** «cambiar de página al mover la selección sorprende (sobre todo con el teclado)» (su propio comentario) | — | **R**: encabezados ordenables (`<button>` en `th` + `aria-sort`) o selector que actualiza la región por `erp-listado` sin recargar; nunca envío por `change` |
| 8 | Tablas | ~22 `table.erp-tabla[data-erp-cards]`: listados (3), `Proveedor/Details_tw:224` (productos, por fetch), `OrdenCompra/Create_tw:228`, `OrdenCompra/Details_tw:178`, `CuentaPorPagar/Detalle_tw:117/151/186`, `EstadoCuenta_tw:57/104/163`, `Anticipo_tw:92`, `Pago_tw:77`, `Antiguedad_tw:59` (con `tfoot`), `_CxpImputacion:15`, `Tesoreria/Index_tw:67/122` | 4 envoltorios de región: `.erp-listado__region`, `.overflow-x-auto[role=region][tabindex=0]`, `.oc-ficha__tabla`, `.proveedor-ficha__tabla`; todos con `aria-label` propio (no `aria-labelledby` al título visible, sin `<caption>`) | `.erp-tabla`, `data-erp-cards` canónicos | **C** + **Ce** del envoltorio (una clase de región) |
| 9 | Tabla → tarjeta en el teléfono | `erp-table-cards.js` (media query 639.98 px) + `erp-table-cards.css:22` | una | canónico | **C** (restituye roles ARIA de tabla al cambiar el `display`, como pide *responsive-table*) |
| 10 | Paginador | `_ProveedoresResultados:230`, `_OrdenesResultados:152`, `CuentaPorPagar/Index_tw:321` | 8 vistas del ERP lo escriben a mano; `no-underline` solo en Proveedores; parámetros distintos (`pageNumber` / `Pagina`) | no hay parcial compartido | **Ce** (parcial `_Paginas` con el nombre del parámetro como dato) |
| 11 | Acción por fila + «Más» | `_ProveedoresResultados:192/196`, `_OrdenCompraFila:88/92`, `CuentaPorPagar/Index_tw:294/298`; encabezado: `_ProveedorContexto:69/72`, `OrdenCompra/Details_tw:87/90` | con y sin `role="group"`+`aria-label`; Proveedores usa `p.erp-menu__titulo` sin asociar; `<hr />` sin `aria-hidden` (`_ProveedoresResultados:209`, `_OrdenCompraFila:134`, `Details_tw:124`) | `.erp-menu[popover]` + `TheBury.anclarPopover` canónicos | **C** + normalizar nombre del grupo y separadores |
| 12 | «Más filtros» | `OrdenCompra/Index_tw:75/80`, `CuentaPorPagar/Index_tw:116/121` | `.erp-menu.erp-listado__filtros[popover=auto][role=group]` con campos dentro del `<form>`; contador solo en OC | patrón de listado | **C** con ajustes (ver §4: descarte ligero y aviso de filtros sin aplicar) |
| 13 | Drawers de alta y edición de proveedor | `_ProveedorModales:13/55` `div.fixed.inset-0.z-50.hidden[role=dialog][aria-modal=true]` + fondo `bg-black/60 backdrop-blur-sm` + panel `bg-slate-900 … animate-slide-in-right`; lógica `modal-form-base.js` (`capaModal`, `formularioModal`, `createProveedorModal`) | dos instancias en la misma página (Index), una en la ficha | `modal-form-base.js` canónico pero declarado «base de los paneles que **no** son `<dialog>`»; `.erp-dialogo` canónico para `<dialog>` | **R**: `<dialog class="erp-dialogo erp-dialogo--lateral">` + `showModal()`; se conserva la API de `formularioModal` (errores, cambios sin guardar, ocupado) y se retira lo que el `<dialog>` da solo |
| 14 | Capa «Cargando datos…» | `_ProveedorModales` `#edit-loading-overlay.prov-loading[role=status][hidden]` + `animate-spin` | una | — | **R**: `aria-busy="true"` en el formulario + texto visible; sin región viva para «Cargando» |
| 15 | Formulario del proveedor | `_ProveedorFormFields` (ids con prefijo `{p}-`) | campos con `required aria-required="true"`, `autocomplete="off"` en todos, un `p[data-field-error][role=alert]` por campo (10 por formulario) | `.erp-campo` canónico | **C** estructura; **R** el manejo de errores (§4) |
| 16 | Plegables `<details>` | `_ProveedorFormFields:44/78/158` (`data-prov-plegable`, resumen vivo en el `summary`), `Tesoreria/Form_tw:71` (`details.erp-seccion`), `OrdenCompra/Create_tw:260` (`.oc-alta__descuento`), `Tesoreria/Index_tw:41` («Otro período»), `_CxpAnular:7` (Tailwind `border-rose-500/30 bg-slate-900`) | 5 formas de dibujar un `<details>` | `.erp-seccion` / `.erp-plegables` canónicos | **C** el elemento; **Ce** el aspecto (`.erp-plegables`; variante de peligro con tokens) |
| 17 | Buscador con lista (autocompletar) | `proveedor-product-picker.js` (lista movida a `<body>`, estilos por JS: `:89-100`), `ordencompra-form.js:303-357` (combobox con HTML en cadenas y clases Tailwind de tema claro) | 2 implementaciones propias del módulo + la de Mercado Libre | `.erp-sugerencias` (+ `localidad-buscador.js`) canónico: popover manual dentro del `dialog` | **Ce** sobre `erp-sugerencias` |
| 18 | Chips de productos elegidos | `.picker-chip` (proveedor-module.css) | una | local | **C** |
| 19 | Listas de casillas con filtro | `fieldset` + `[data-prov-check-search]` + `[data-prov-check-only]` + `.prov-check-list` | una | local | **C** (filtro con `<label>` visible, hoy solo `aria-label`) |
| 20 | Tabla de imputación | `_CxpImputacion` + `cuenta-por-pagar-imputacion.js` (Pagar, AplicarAnticipo, ImputarNotaCredito) | una | local compartido | **C** |
| 21 | Barra de acción fija | `OrdenCompra/Create_tw:278`, `OrdenCompra/Details_tw:310` (recepción), `CuentaPorPagar/Pagar_tw:179`, `Crear_tw:139`, `Anticipar_tw:161`, `AplicarAnticipo_tw:66`, `ImputarNotaCredito_tw:65`, `Tesoreria/Form_tw:100` | totales vivos con `role=status` que cambian con cada tecla (`Pagar_tw:180`, `Crear_tw:140`, Aplicar/Imputar) | `.erp-barra-accion` canónico | **C** + anunciar con demora y reservar `scroll-padding` |
| 22 | Avisos y errores | TempData `.alert-erp.toast-msg` (Proveedor Index/Details), `#toast-success`/`#toast-error` (OC), `_CxpAlertas` (`#cxp-error[role=alert][tabindex=-1][autofocus]`, `:23/:37`), `#banner-errores` (`OrdenCompra/Create_tw:81`, foco por JS), `#ordencompra-feedback` (`Create_tw:189`, se oculta solo a los 3,2–4,5 s), `#recepcionar-feedback` (`Details_tw:318`, `role=alert` **y** `aria-live=polite`), `.prov-summary` (drawers), resumen creado por `cuenta-por-pagar-errores.js`, `.picker-auto-note` (región creada al vuelo) | 4 resúmenes de errores distintos | el catálogo ya registra la duplicación (fila «Resumen de errores con enlace a cada campo») | **Ce**: un parcial + un script de resumen de errores (promover `cuenta-por-pagar-errores.js`) y una región de anuncios por página |
| 23 | Cierre automático de avisos | `proveedor-module.js:64` (4000 ms), `ordencompra-index.js:10` (4000), `ordencompra-details.js:11` (4500); CxP y Tesorería no lo llaman (el éxito queda) | 3 llamados con tiempos distintos + 15 módulos más | `autoDismissToasts` canónico | **Ce** (un solo punto de arranque) y revisar el tiempo (WCAG 2.2.1) |
| 24 | Confirmaciones | declarativas `data-confirm*` (borrar proveedor, cambiar estado y cancelar desde la fila de OC, eliminar origen de fondos); imperativas en `ordencompra-details.js:42-70` (mismo `CambiarEstado` desde la ficha) y `:264` (recepción); descarte de cambios en `modal-form-base.js:52`; `_CxpAnular` = `<details>` con motivo obligatorio, sin diálogo; `OrdenCompra/Delete_tw` = página de confirmación | dos caminos para la misma acción («Cambiar estado» de la orden) | `TheBury.confirmAction` + `data-confirm*` canónicos | **Ce**: el cambio de estado de la ficha con `data-confirm*` como la fila; la recepción conserva su confirmación propia (arma el texto con lo tecleado) |
| 25 | Impresión de la orden | `OrdenCompra/Details_tw:118` `#btn-imprimir-orden` + `ordencompra-module.css:599-663` (`@media print`) | una | local | **C** |
| 26 | Ayuda «¿Cómo funciona?» y recorridos | `_AyudaProveedores`, `_AyudaOrdenCompra`, `_AyudaCuentasPorPagar`, `_AyudaTesoreria` (`_DialogoGuias`, `<dialog>` nativo); 84 valores distintos de `data-ayuda-ancla` en el módulo | — | canónico | **C** (las anclas son contrato) |
| 27 | Estado vacío | `.erp-vacio` con ícono (`proveedores-vacio__icono`, `[data-cxp-vacio]`) | — | canónico | **C** |
| 28 | Resumen de cifras | `dl.erp-datos` + `.erp-total` (ficha del proveedor, CxP Index, EstadoCuenta, Anticipo, Pago, Antigüedad, Tesorería); `p.erp-total` con `span`/`strong` (Aplicar/Imputar) | 2 formas | canónico | **C** (una sola forma, `dl`) |
| 29 | Estado como pastilla | `badge-erp-*` en listados; `chip-erp(-success)` en `_ProveedorContexto` para el mismo «Activo/Inactivo» | 2 | `badge-erp` canónico | **Ce** (`badge-erp`) |
| 30 | Modo recepción de la orden | `[data-oc-ficha][data-recibiendo]` + `ordencompra-module.css:198` (`display:none !important`) | una | local | **C** el mecanismo; **R** el `!important` por `hidden`/especificidad |
| 31 | Fila clicable | solo Proveedores (`proveedor-index.js:32-39`, `tr[data-row-href]`); `CuentaPorPagar/Index_tw:5` dice «Toda la fila abre el comprobante» pero no hay `data-row-href` ni script; OC no | inconsistente | — | decidir una regla para los 3 listados; corregir el comentario de CxP |
| 32 | Datos embebidos JSON | `_ProveedorModales:102` (`productos-picker-data`), `OrdenCompra/Create_tw:294-296` | — | — | **C** (seguros: `System.Text.Json` con el codificador por defecto escapa `<`); riesgo de peso con catálogos grandes |

---

### 2. Duplicación, deuda y código muerto (con evidencia)

Búsquedas hechas con `grep -rn` sobre `Views`, `Areas`, `ViewComponents`, `wwwroot`, `Helpers`, `Controllers`,
`ViewModels`, `TheBuryProyect.Tests` y `e2e*`.

#### 2.1 Código muerto o roto

| Hallazgo | Evidencia | Acción |
|---|---|---|
| `animate-slide-in-right` no existe | usada en `_ProveedorModales.cshtml:16,58`; `grep -c slide-in-right wwwroot/css/tailwind.css` = 0 y no aparece en ningún otro CSS (`cliente-module.css:2081` y `credito-module.css:2527` definen otras clases). El drawer no anima. | **E** (o, si se quiere animar, `@starting-style` con `prefers-reduced-motion`) |
| `window.__productosDisponibles` | `ordencompra-form.js:48`; no se define en `Views`, `wwwroot/js` ni `e2e*` | **E** |
| Respaldos PascalCase en `mapProducto`, `mapProveedor`, `mapDetalle` (`producto?.Id`, `?.Nombre`…) | `ordencompra-form.js:73-120`; la vista serializa con `JsonNamingPolicy.CamelCase` (`OrdenCompra/Create_tw.cshtml:8`) | probable **E** (verificar el origen de `ViewBag.ProductosJson`) |
| Comentario desactualizado | `CuentaPorPagar/Index_tw.cshtml:5` «Toda la fila abre el comprobante»: la vista no carga scripts ni tiene `data-row-href` | corregir comentario o implementar (decisión de flujo) |
| Clases CSS del módulo sin uso | barrido de cada clase de `proveedor-module.css` y `ordencompra-module.css` contra las carpetas citadas: **ninguna huérfana** (con la salvedad de que `grep -w` trata el guion como separador) | — |
| `ordencompra-index.js` (12 líneas, solo `autoDismissToasts(4000)`) | lo carga `OrdenCompra/Index_tw:145` y lo usa `e2e-js/compras-avisos-error.spec.js:54` | no es muerto: fusionarlo con un arranque común exige ajustar esa prueba |
| `proveedor-detalles.js` (19 líneas) y `proveedor-index.js:41-51` | envoltorios finos de `TheBury.ProveedorModule` | bajo valor; opcional unir en un arranque por `data-*` |

#### 2.2 Duplicación

| Qué | Dónde | Propuesta |
|---|---|---|
| Resumen de errores (4 implementaciones) | `#banner-errores` (Razor + `ordencompra-form.js:767` lo enfoca); `_CxpAlertas` + `cuenta-por-pagar-errores.js` (genérico: usa `validity`, enlaces a cada campo, abre `details`); `.prov-summary` en `modal-form-base.js:253-280`; `.prod-form__resumen` en Catálogo | promover `cuenta-por-pagar-errores.js` a pieza compartida (`erp-errores.js` + parcial), ya anticipado en el catálogo |
| Buscador con lista (3 + ML) | `proveedor-product-picker.js`, `ordencompra-form.js` (combobox), `localidad-buscador.js` (`erp-sugerencias`, canónico), `mercadolibre-producto-picker.js` | una API de lista sobre `erp-sugerencias` (popover manual en la capa superior) |
| Confirmación del cambio de estado de la orden | `_OrdenCompraFila` con `data-confirm*` (csp-actions.js) vs `OrdenCompra/Details_tw:75/100/127` con `data-oc-estado/-accion/-aviso` y `ordencompra-details.js:42-70` | `data-confirm*` en la ficha también |
| Miga de pan | 21 vistas a mano (13 del módulo) | parcial `_Miga` |
| Paginador | 8 vistas a mano (3 del módulo) | parcial `_Paginas` |
| Envoltorio de tabla con desplazamiento | 4 clases distintas | una |
| Arranque de `autoDismissToasts` | 18 llamadas en scripts de pantalla, con 4000/4500/5000 ms | un solo arranque en el layout (o un `data-*` en el aviso) |
| Formateadores | `ordencompra-form.js` (`num`, `money`, `unidadesTexto`, `numForPost`), `proveedor-module.js:22` (`formatCantidad`), `cuenta-por-pagar-*.js` (`centavos`, `pesos`) sobre `TheBury.formatCurrency` | `TheBury.formatCurrency` ya es la autoridad para importes; sumar `TheBury.formatCantidad` y `TheBury.centavos` si otro módulo los necesita |

#### 2.3 Deuda de estilos

- **`!important`**: `proveedor-module.css` 0; `ordencompra-module.css` 11, de los cuales 2 fuera de impresión
  (`:198` `.oc-ficha:not([data-recibiendo]) [data-oc-recibo]{display:none!important}` y `:494`
  `.ordencompra-feedback[hidden]{display:none!important}`, que se resuelve con `.ordencompra-feedback:not([hidden]){display:flex}`).
  Los 9 de `@media print` (`:609-639`) son razonables para pisar el tema oscuro.
- **Colores de Tailwind fijos en las vistas** (saltan la paleta `--pal-*`): `text-slate-400` ×12 (las migas),
  `text-rose-300` ×7 (vencidos, anular), `text-emerald-400` ×1 (`OrdenCompra/Details_tw`), `bg-slate-900` ×3,
  `border-rose-500/30`, `bg-black/60 backdrop-blur-sm` (fondo del drawer).
- **Clases y estilos en JavaScript**: `ordencompra-form.js:315-346` arma las opciones con `hover:bg-slate-100
  dark:hover:bg-slate-700`, `text-slate-900 dark:text-white`, `text-sm`, `text-xs`, `text-[14px]`, `text-amber-300 bg-amber-500/10`
  (clases de tema claro en un ERP oscuro; `text-xs` = 12 px); `cuenta-por-pagar-imputacion.js:65,77` y
  `cuenta-por-pagar-errores.js:59,69,72` agregan utilidades Tailwind; `proveedor-product-picker.js:90-100` fija por
  `element.style` fondo, borde, sombra, `z-index: 9999` y `min-width: 280px`; `modal-form-base.js:292,301` bloquea el
  desplazamiento del `body` con `style.overflow`.
- **CSP**: ninguna vista del módulo tiene `on*=`, `style=`, `<style>` ni `<script>` en línea (salvo las islas
  `type="application/json"`). La política (`Security/Csp.cs:58-61`) admite `style-src-attr 'unsafe-inline'`; los cambios
  por CSSOM (`element.style.x`) no los gobierna esa directiva, así que lo anterior **no rompe la CSP**: es deuda de diseño.
- **Tamaños de letra** (tokens en `theme-ml.css:47-57`):
  - texto operativo bajo 16 px: celdas de tabla y botones `btn-erp-sm` a 15 px (`--erp-fs-tabla`, `erp-legible.css:38`);
    filtros rápidos a 15 px (`erp-legible.css:509`); ayudas, miga del drawer, chips, datos del buscador, código de
    producto, totales de la barra de recepción y texto de la barra del alta de OC a 14 px (`--erp-fs-apoyo`:
    `proveedor-module.css:158,205,249,327,442,571,614,680,696,726`, `ordencompra-module.css:11,21,27,253,267,434,488`);
    pestañas `.modulo-tab` a 14 px y `.modulo-subtab` a 13 px (`modulo-tabs.css:86,99`, compartido).
  - etiquetas bajo 13 px: opciones del buscador de OC con `text-xs` (12 px, generado en `ordencompra-form.js:328,330,341`);
    `.erp-menu__titulo` a 12 px fuera de `.erp-legible` (`shared-components.css:979`; dentro, 13 px).
- **Objetivos táctiles bajo 44 px**: `--erp-control` = 40 px en `btn-erp-sm` (todas las acciones de fila: «Ver», «Más»,
  «Pagar», «Editar», «Completar», «Quitar»), filtros rápidos, `.erp-menu__item` (`shared-components.css:992`),
  `.modulo-tab` (40) y `.modulo-subtab` (36), `.picker-chip-remove` (40). Cumplen WCAG 2.5.8 (24 px) pero no los 44 px
  que la guía *form-factor-adaptation* pide con puntero grueso.

---

### 3. Contratos que no pueden romperse

**Rutas y pedidos por `fetch`**: `POST /Proveedor/CreateAjax`, `POST /Proveedor/EditAjax`, `GET /Proveedor/GetEditData/{id}`
(con `X-Requested-With`), `GET /Proveedor/GetProductos/{id}`, la misma dirección del listado con `&parcial=true`
(responde solo `#proveedores-resultados` / `#ordenes-resultados`), `/Catalogo?searchTerm=&editarProducto=` (enlace armado en
`proveedor-module.js:235`), `/Proveedor/Details/{id}` (enlace del aviso de OC), `/api/localidades/buscar`.

**Parámetros de consulta**: Proveedores `searchTerm`, `estado`, `orderBy`, `orderDirection`, `pageNumber`
(`ProveedorIndexErrorCargaHttpTests:88-96`); OC `Vista`, `ProveedorId`, `Estado`, `OrderBy`, `OrderDirection`,
`SearchTerm`, `FechaDesde`, `FechaHasta`, `SoloVencidas`, filtros de marca y producto; CxP `Busqueda`, `SoloVencidos`,
`SoloPorPagar`, `Pagina` y los de «Más filtros»; Tesorería `desde`, `hasta`; `#recibir` en la ficha de OC.

**Nombres de campo (model binding)**: `Detalles[i].{Id,ProductoId,ProductoNombre,ProductoCodigo,Cantidad,PrecioUnitario,Subtotal}`,
`Subtotal`, `Descuento`, `Iva`, `Total` (ocultos, con coma decimal: `numForPost`), `detalles[i].CantidadARecepcionar`,
`DetalleId`, `ProductoId`, `rowVersion`, `nuevoEstado`, `desdeIndex`; `Imputaciones[i].{ComprobanteId,Monto}` e
`imputaciones[i].*`, `ClaveIdempotencia`/`claveIdempotencia`, `Monto`, `Medio`, `ChequeId`, `OrigenFondosId`, `Fecha`,
`Referencia`, `Observaciones`, `motivo`, `comprobanteId`, `anticipoId`; Proveedor `Id`, `RowVersion`, `Cuit`,
`RazonSocial`, …, `ProductosSeleccionados`, `CategoriasSeleccionadas`, `MarcasSeleccionadas`, `Activo` (+ el `false` que
agrega `prepararEnvio`); Tesorería `Nombre`, `Tipo`, `Codigo`, `Orden`, `Descripcion`, `Activo` (+ oculto `false`).

**Ids usados por scripts y pruebas**: `#form-filtros`, `#filtro-buscar`, `#filtro-orden`, `#proveedores-resultados`,
`#proveedores-tbody`, `#modal-crear-proveedor`, `#modal-editar-proveedor`, `#form-crear-proveedor`, `#form-editar-proveedor`,
`#proveedor-validation-summary`, `#proveedor-error-list`, `#edit-validation-summary`, `#edit-error-list`,
`#edit-loading-overlay`, `#productos-picker-data`, `#prov-productos`, `#productos-tbody`, `#productos-badge`,
`#proveedor-contexto-mas`, `{p}-Cuit-hint` y los `{p}-Campo`; OC `#form-orden`, `#ProveedorId`, `#inp-buscar-producto`,
`#dropdown-productos`, `#oc-lista-productos`, `#oc-opcion-{id}`, `#inp-cantidad`, `#inp-precio`, `#btn-agregar`,
`#inp-descuento`, `#tabla-productos`, `#empty-state`, `#lbl-productos`, `#lbl-subtotal`, `#lbl-descuento`, `#lbl-iva`,
`#lbl-total`, `#hdn-*`, `#ordencompra-feedback`, `#ordencompra-proveedor-info`, `#ordencompra-resultados-estado`,
`#banner-errores`, `#ordenes-resultados`, `#ordenes-conteo`, `#oc-filtros`, `#oc-mas-acciones`, `#btn-recibir`,
`#btn-cambiar-estado`, `#form-cambiar-estado`, `#form-marcar-en-transito`, `#form-cancelar-orden`, `#form-recepcionar`,
`#recepcion-panel`, `#lbl-ingresar`, `#lbl-pendientes`, `#lbl-productos-seleccionados`, `#recepcionar-feedback(-text|-icon)`,
`#btn-cerrar-recepcion`, `#btn-recibir-todo`, `#btn-confirmar`, `#btn-imprimir-orden`; CxP `#cxp-error`, `#cxp-filtros`,
`#Monto`, `#ChequeId`, `#OrigenFondosId`, `{Prefijo}_{i}__Monto`; globales `#confirmModal*`.

**Atributos `data-*`**: `data-listado`; `data-proveedor-modal-action|modal|id`, `data-proveedor-delete-form|name`,
`data-proveedor-orden`, `data-proveedor-row-id`, `data-row-href`, `data-proveedor-error-carga`,
`data-proveedor-details|id`, `data-proveedor-contexto`, `data-proveedor-acciones`, `data-puede-editar-productos`,
`data-puede-ver-costo`, `data-productos-badge-text`, `data-prov-plegable|resumen|count|check-search|check-only|check-group|check-empty|indicador`,
`data-form-name`, `data-picker-id`, `data-field-error`, `data-error-servidor`; `data-oc-ficha|recibo|abrir-recepcion|estado|accion|aviso`,
`data-recibiendo`, `data-pendiente`, `data-total-pendiente`, `data-initial`, `data-feedback-title|message|link|close|icon`,
`data-variant`, `data-remove`, `data-dismiss-target`, `data-exige-montos`, `data-rule`, `data-fecha` (`hoy`, `futura`:
`fecha-defaults.js:3,6`); todos los `data-cxp-*` (errores, imputacion, comprobante, monto-pago, pagar-saldo, imputar, saldo,
limite, origen, total, diferencia, resumen, submit, cheque, cheque-nota, vacio, aviso, resumen-errores, neto, iva,
total-comprobante, total-comprobante-texto, resumen-listado, fila); `data-confirm`, `-title`, `-label`, `-message`, `-tone`,
`-cancel-label`; `data-prevent-double-submit`, `data-submitting`; `data-erp-cards`, `data-card`, `data-col`;
`data-modulo-tabs`, `data-modulo-tab`; `data-planillas-*`; `data-localidad*`; los **84** `data-ayuda-ancla` del módulo
(prefijos `compras-*`, `proveedores-*`, `tesoreria-*`).

**Eventos y globales**: `listado:resultados` (lo escucha `planillas-menu.js`), `cxp:validar`, `catalogo:toast`, `toggle`
de los popovers; `TheBury.ProveedorModule`, `ProveedorCrearModal`, `ProveedorEditarModal`, `ProveedorProductPicker`,
`TheBury.capaModal|formularioModal|createProveedorModal`, `contenedor._picker.preload|reset`.

**Pruebas que fijan el marcado**: `ProveedorModuloContractTests`, `OrdenCompraUiContractTests`,
`CuentaPorPagarUiContractTests`, `TesoreriaUiContractTests`, `ProveedorIndexErrorCargaHttpTests`,
`LandmarksNombreUnicoContractTests`, `ListadosEstadoActividadHttpTests`, `PlanillasHttpTests`; `e2e-js/`
`compras-avisos-error`, `compras-caja-envio-involuntario`, `cxp-envios`, `ordencompra-doble-envio`,
`ordencompra-recepcion-enteros`, `ordencompra-ui2`, `escape-atributos`, `scroll-affordance-fade`,
`encabezado-titulo-ayuda`; `e2e/cuentas-por-pagar-flujo.spec.js`; `e2e-ayuda/capturas.spec.js`;
`AyudaRotulosTests` y `AyudaCatalogoTests` (rótulos y anclas citados por las guías).

---

### 4. Evaluación Modern Web Guidance por componente

| Componente | Guía | Cumple | No cumple | Alternativa nativa / técnica | Baseline (según la guía) | Recomendación |
|---|---|---|---|---|---|---|
| Drawers del proveedor (#13) | *dialog*, *navigation-drawer*, *declarative-dialog-popover-control* | foco vuelve al disparador, fondo inerte, Esc, aviso de cambios sin guardar, `aria-labelledby`, foco al primer campo | `div[role=dialog][aria-modal]` con trampa de Tab propia (`modal-form-base.js:106-128`), `inert` a mano, Esc propio (`:353`), bloqueo del `body` con `overflow:hidden` (`:292`), `display` por `.hidden`; título `h2` | `<dialog>` + `showModal()` (o `command="show-modal"`), `cancel` para el aviso de cambios sin guardar, `::backdrop`, `dialog:modal{overscroll-behavior:contain}`, ancho `min(48rem, 100dvw)` y alto `100dvh`/`100svh`, `h1` dentro del diálogo | `<dialog>` ampliamente disponible; `inert` ampliamente (2023-04-11); `overscroll-behavior` limitado (sin Safari: mejora progresiva); `closedby` limitado (sin Safari) | **R**. Conservar `formularioModal` como API (errores, foto del formulario, ocupado) y retirar `capaModal` para estos drawers. La lista del buscador de productos debe ir **dentro** del `<dialog>` como popover manual (hoy se muda a `<body>`, que quedaría inerte bajo un modal). Cliente usa la misma base: migrar juntos o dejar `capaModal` para Cliente |
| Capa «Cargando» (#14) | *accessibility* (regiones vivas) | texto visible | `role=status` para «Cargando…», spinner sin `prefers-reduced-motion` | `aria-busy="true"` en el formulario, botón de guardar bloqueado (ya está), anunciar solo el resultado | — | **R** |
| Errores del formulario del proveedor (#15) | *required-field-feedback*, *accessible-error-announcement*, *forms* | resumen con lista, foco al primer campo inválido, `aria-invalid`, `aria-describedby` del error al mostrarlo, el error se borra al corregir, abre el plegable que contiene el campo | 10 `p[role=alert]` por formulario que se muestran juntos más el resumen `role=alert` más el foco → anuncios superpuestos; `required aria-required="true"` redundante; `novalidate` sin estilos `:user-invalid`; el aviso del CUIT cambia sin anunciarse | `:user-invalid` para la marca visual, `aria-invalid="false"` hasta el primer error, mensajes por campo **sin** `role=alert` (solo `aria-describedby`), una región `polite` por página con ~500 ms de demora, el resumen recibe el foco solo si no hay campo | `:user-invalid` ampliamente disponible (2023-11-02) | **R** del manejo de errores, sin cambiar textos ni reglas |
| Resumen de errores CxP/Tesorería (#22) | *accessible-error-announcement* | enlace a cada campo, abre `details`, usa la validación del navegador, no decide reglas | `role=alert` **y** foco en el mismo resumen (`cuenta-por-pagar-errores.js:60,94`) → doble anuncio; `aria-invalid` sin mensaje junto al campo; `_CxpAlertas` usa `role=alert` + `autofocus` | resumen con `tabindex=-1` y foco, **sin** `role=alert` (o región viva sin foco, no las dos) | — | **Ce** + ajustar; es la mejor base del ERP para la pieza común |
| Resumen de errores del alta de OC | ídem | enlaces a campos desde `ModelState` | `role=alert` + `focus()` (`Create_tw:81`, `ordencompra-form.js:767`); el botón de cierre lo borra del DOM | ídem | — | **Ce** |
| Avisos que se ocultan solos | *content-first-noise-reduction*, *accessibility* | el error queda; el éxito se va | advertencias del alta de OC desaparecen a los 4,5 s (`ordencompra-form.js:421-423`, p. ej. «Producto eliminado»); éxitos a los 4 s para una persona que lee despacio | aviso persistente con botón «Cerrar» o tiempo largo; nunca ocultar advertencias solas | — | **R** (WCAG 2.2.1) |
| `#recepcionar-feedback` | *accessible-error-announcement* | aviso junto a la acción | `role=alert` y `aria-live=polite` a la vez (`Details_tw:318`); el «info» se oculta a los 3,2 s | una sola semántica: errores a la región `polite` común, ajustes como texto persistente | — | **R** |
| Cantidad a recibir | *forms* | `setCustomValidity`, marca al salir del campo, foco al primero inválido | el valor se recorta **mientras se escribe** (`ordencompra-details.js:184-191`: un «12» con máximo 5 pasa a «5» al teclear el «2») y el aviso llega recién al salir | validar en `change`/`blur`, no reescribir lo tecleado; mostrar el máximo como ayuda | — | **R** |
| Listados: búsqueda en vivo (#6) | *forms*, *accessibility* | `type=search`, funciona sin JS, `AbortController`, `history.replaceState`, `aria-busy` | el `p[role=status]` del conteo está **dentro** de la región que se reemplaza (`_ProveedoresResultados:116`, `_OrdenesResultados:84`): un nodo vivo recién insertado no se anuncia de forma fiable; el formulario usa `role="search"` | `<search>` envolviendo el formulario; región de estado persistente fuera de la región reemplazada que `erp-listado.js` actualiza tras `listado:resultados` | `<search>`: soportado en los tres motores desde 2023 (verificar tabla) | **Ce** en `erp-listado.js` (compartido) |
| «Ordenar» (#7) | *forms* («no enviar al cambiar un select»), *sortable-table* | etiqueta visible | envío en cada `change` → recarga completa, se pierde el foco; con teclado en Windows las flechas sobre el select cerrado disparan `change` | encabezados ordenables: `<button type=button>` dentro de `th scope=col`, `aria-sort` solo en la columna activa, una región de estado; o select + botón | invoker commands nuevo Baseline 2025-12-12 (con respaldo por `click`) | **R** |
| Tablas (#8, #9) | *responsive-table*, *accessibility* | `th scope=col`, región con `tabindex=0`, tarjeta con `::before`, roles ARIA restituidos, `tfoot` con `th scope=row` (Antigüedad) | sin `<caption>` ni `aria-labelledby` al título de la sección (nombres duplicados: «Tabla de egresos por origen»); el cambio a tarjeta es por ancho de ventana, no del contenedor | `aria-labelledby` al `h2` de la sección; `@container` para tablas dentro de columnas o drawers (el ERP ya usa contenedores en Caja y Catálogo) | container queries ampliamente disponibles | **C** + ajustes; el cambio a `@container` es de `erp-table-cards` (compartido) |
| Menús «Más» (#11) | *viewport-aware-dropdowns*, *menu*, *declarative-dialog-popover-control* | `popover=auto` + `popovertarget` (Esc, clic afuera, foco de vuelta los da el navegador), sin `role=menu` falso, se cierra al elegir, se reubica en la ventana | nombre del grupo inconsistente (fila sin `role=group`/`aria-labelledby`); `<hr>` sin `aria-hidden`; el popover no está inmediatamente después del botón en todos los casos | `aria-labelledby` al `.erp-menu__titulo`; `<hr aria-hidden="true">`; opcional `position-area` bajo `@supports` como mejora | Popover nuevo Baseline 2025-01-27; `position-area` nuevo 2026-01-13, pero *anchor positioning* figura «limitado» (sin Firefox) en la otra guía | **C** con `TheBury.anclarPopover`; no pasar a `commandfor` (no aporta sobre `popovertarget` y la guía pide no mezclarlos) |
| «Más filtros» (#12) | *content-first-noise-reduction*, *forms* | campos con etiqueta, botón «Aplicar filtros», contador (OC) | cierre ligero: un clic afuera cierra el panel con cambios sin aplicar y sin aviso; sin contador en CxP | mantener `popover=auto` pero mostrar «Hay filtros sin aplicar» o aplicar al cerrar; alternativa: `<details>` en línea, que no se cierra solo | Popover nuevo Baseline | **C** + ajuste (decisión de flujo para A-UX) |
| Plegables (#16) | *accordion* | `<details>` contiguos, sin flechas, resumen junto a la etiqueta, sin `name` exclusivo | 5 estilos; `_CxpAnular` con colores fijos; resumen del plegable cortado con `ellipsis` a 60 % del ancho (`proveedor-module.css:472-476`) | `.erp-plegables`; marcador con `::before`; `::details-content` para animar | `::details-content` nuevo Baseline 2025-09-16; `interpolate-size` limitado | **Ce** del aspecto; no truncar el resumen (envolver) |
| Buscadores con lista (#17) | *forms*, *accessibility*, (patrón combobox) | `role=combobox`, `aria-expanded`, `aria-controls`, `aria-activedescendant`, Enter no envía, Esc cierra solo la lista, Tab cierra, aviso de corte («Mostrando 25 de N»), conteo en región `sr-only` (OC) | lista mudada a `<body>` con estilos por JS (picker); HTML por cadenas con clases de tema claro y 12 px (OC); Esc borra lo escrito aunque la lista esté cerrada (`proveedor-product-picker.js:340-346`); al quitar una fila de OC el foco cae al `body` (el botón desaparece) | `popover="manual"` dentro del `dialog` (capa superior, como `erp-sugerencias`); `<template>` o `createElement` en lugar de cadenas; foco a la fila siguiente o al buscador tras quitar | Popover nuevo Baseline | **Ce** sobre `erp-sugerencias` |
| Barras fijas (#21) | *content-first-noise-reduction*, *form-factor-adaptation* | una sola fila de acciones, abajo, `position: sticky` | totales con `role=status` que se anuncian con cada tecla; no hay `scroll-padding-bottom` en `#main-content` para estas pantallas (solo en `.erp-dialogo` y con el ticket flotante, `layout.css:495`): un campo con foco puede quedar tapado (WCAG 2.4.11); sin `env(safe-area-inset-bottom)` | `#main-content:has(.erp-barra-accion){scroll-padding-bottom: <alto de la barra>}`; anuncio con demora (500 ms) o solo al salir del campo | — | **C** + ajustes en `erp-legible.css` (coordinador) |
| Pestañas del proveedor (#3) | *tabs* | `nav` + enlaces + `aria-current="page"` (no es un `tablist`, correcto para páginas) | 14 px; color `#fff`/`white` fijo en hover (`modulo-tabs.css:113-114`) | — | — | **C** |
| Filtros rápidos (#5) | *tabs*, *accessibility* | enlaces con `aria-current`, contador | el elegido se distingue solo por color (fondo y color de borde, `erp-legible.css:522-526`); `aria-label` «Filtros rápidos» repetido entre pantallas | indicador no cromático (borde más grueso o subrayado en `::after`, marca ✓) | — | **C** + ajuste compartido |
| Confirmaciones (#24) | *dialog*, *content-first-noise-reduction* | `<dialog>` nativo compartido, foco inicial en «Cancelar», diálogo solo para acciones con consecuencias, `data-prevent-double-submit` | dos caminos para la misma acción | `data-confirm*` | — | **Ce** |
| Anular (`_CxpAnular`) | *content-first-noise-reduction* | paso explícito (`<details>` + motivo obligatorio + botón rojo) | sin diálogo; colores fijos | — | — | **C** (es suficiente: pide motivo); tokens en lugar de Tailwind |
| Campos de importe | *forms* | `inputmode=decimal`, etiqueta, `min/max/step` | `type=number` en importes de CxP sin `data-rule="monto"` (`_CxpImputacion`, `Anticipar_tw:86`, `Crear_tw` neto/IVA): separador decimal según el idioma del navegador y la rueda del mouse puede cambiar el valor (verificar en Chromium) | `type=text inputmode=decimal` + `data-rule="monto"` (como el precio de OC), validación en el servidor | — | **R** (decisión técnica con A-UX) |
| Autocompletado | *forms* | `autocomplete="off"` en datos de terceros (no es del usuario: 1.3.5 no obliga) | — | `autocomplete="organization"`, `email`, `tel`, `street-address`, `postal-code` solo si se quiere que el navegador sugiera | — | opcional |
| Texto a 200 % y reflujo | *respect-os-text-scale*, *form-factor-adaptation* | tokens en `rem`, `min-height` en controles, `line-height` sin unidad | `white-space: nowrap` en etiquetas y botones (`proveedores-orden > label`, `whitespace-nowrap` en acciones de `_ProveedorContexto` y barras), `min-width: 15rem/14rem`, `max-width: 60%` + `ellipsis` en resúmenes; puntos de corte en px | quitar `nowrap` de frases; `@container`/`em` para cortes | `meta text-scale` limitado (Chrome/Edge 146) | **R** puntual; probar 200 % y 320 px (agente Playwright) |
| Objetivos táctiles | *form-factor-adaptation*, *accessibility* | ≥ 24 px en todo | 40 px en acciones de fila, filtros y menú con puntero grueso | `@media (pointer: coarse)` → `min-block-size: 2.75rem` en `btn-erp-sm`, `.erp-menu__item`, filtros rápidos | — | **R** en lo compartido |
| Foco visible | *accessibility* | `:focus-visible` con `outline` 2 px y desplazamiento en enlaces, pestañas, menú, chips, regiones | `.input-erp.prov-invalid` usa `box-shadow` como anillo (se pierde en `forced-colors`) | `outline` para el anillo de error también | — | ajuste |
| Imprimir OC (#25) | — (sin guía de impresión entre las 16) | hoja A4, oculta menú, alertas y popovers, fondo blanco | 9 `!important` | — | — | **C** |

#### 4.1 Recomendaciones descartadas y por qué

- **`focusgroup`** para menús y filtros (navegación con flechas): limitado (Chrome/Edge 150). Los menús «Más» son
  grupos de botones que se recorren con Tab, como pide la guía cuando no hay `focusgroup`.
- **Posicionamiento por anclaje de CSS como único mecanismo**: las guías no coinciden (`position-area` nuevo Baseline
  2026-01-13; *anchor positioning* «limitado», sin Firefox). Se conserva `TheBury.anclarPopover` (JS); a lo sumo,
  `position-area` dentro de `@supports (position-area: block-end)` como mejora.
- **Polyfills** (`invokers-polyfill`, `@oddbird/css-anchor-positioning`): serían dependencias nuevas y, desde CDN,
  chocan con la CSP (`script-src 'self' 'nonce-…'`). Descartados.
- **`commandfor`/`command`** en lugar de `popovertarget`: nuevo Baseline 2025-12-12 (navegadores de diciembre de 2025);
  para un usuario con equipo no actualizado no gana nada frente a `popovertarget`, que ya funciona. Solo para el
  `<dialog>` del proveedor, `command="show-modal"` con respaldo por `click`, o directamente `showModal()` desde
  `proveedor-module.js` (lo más simple).
- **`closedby="any"`** (cerrar el drawer con clic afuera): sin Safari y, para un formulario largo, un clic involuntario
  afuera no debe cerrar; se mantiene Esc + botón, con el aviso de cambios sin guardar en `cancel`.
- **`hidden="until-found"`** para buscar dentro de plegables: sin Safari. Los plegables siguen con `<details>`.
- **`<meta name="text-scale" content="scale">`**: limitado (Chrome/Edge 146) y cambia cómo crece toda la interfaz;
  agregarlo exige antes la prueba a 200 %. Postergado.
- **Consultas `scroll-state` y ocultar barras al desplazar**: limitado; además, para este usuario la barra fija es
  una ayuda, no ruido.
- **`moveBefore()` y transiciones de vista por elemento** para ordenar tablas sin reconstruir: limitado. El orden
  sigue siendo del servidor.
- **`interpolate-size` para animar `<details>`**: limitado. `::details-content` (nuevo Baseline) basta, y solo con
  `prefers-reduced-motion: no-preference`.
- **`text-wrap: pretty`**: limitado; `balance` (ampliamente disponible desde 2024-05-13) para títulos sí.
- **Deslizar con `scroll-snap` para cerrar el drawer** (*navigation-drawer*): pensado para menús de navegación; en un
  formulario con datos un gesto involuntario es un riesgo. Descartado.

---

### 5. Resumen de guías para los demás agentes

1. Diálogos y drawers nuevos o rediseñados: `<dialog>` + `showModal()`; nada de `role="dialog"`, `aria-modal`, trampa de Tab, `inert` ni Esc a mano.
2. El aviso «hay cambios sin guardar» va en el evento `cancel` del `<dialog>` (Esc) y en el botón «Cerrar», no en `closedby`.
3. No bloquear el desplazamiento con `body.style.overflow`; usar `dialog:modal { overscroll-behavior: contain }` y `::backdrop` (mejora progresiva: sin Safari).
4. Dentro de un `<dialog>` modal, toda lista emergente (buscadores) vive dentro del diálogo como `popover="manual"`, nunca mudada a `<body>`.
5. Drawer lateral: `<dialog class="erp-dialogo …">` con ancho `min(48rem, 100dvw)` y alto `100dvh`; título del diálogo en `h1`.
6. Menús «Más»: `.erp-menu[popover="auto"]` + `popovertarget` + `TheBury.anclarPopover`; sin `role="menu"`/`menuitem`/`aria-haspopup`.
7. Cada menú «Más» nombra su grupo (`aria-labelledby` al título o `role="group"` + `aria-label`); separadores `<hr aria-hidden="true">`.
8. No mezclar `popovertarget` y `commandfor` en un mismo botón; no agregar polyfills ni dependencias (CSP y política del repo).
9. Envolver los formularios de búsqueda y filtros en `<search>` (ajustando `LandmarksNombreUnicoContractTests`).
10. Nunca enviar ni recargar al cambiar un `<select>` («Ordenar»): botón explícito, o actualización por `erp-listado` sin recargar y sin mover el foco.
11. Ordenar por columna: `<button type="button">` dentro de `th scope="col"`, `aria-sort` solo en la columna activa, valores crudos en `data-value`.
12. El anuncio de resultados de una búsqueda en vivo va en una región `role="status"` que **no** se reemplaza; se actualiza después de `listado:resultados`.
13. Una sola región viva `polite` por página para anuncios del script, con ~500 ms de demora; no convertir cada mensaje de error en región viva.
14. Errores por campo: texto junto al campo, enlazado con `aria-describedby` solo mientras se muestra, `aria-invalid="true"` solo con error; sin `role="alert"` por campo.
15. Resumen de errores: recibe el foco (`tabindex="-1"`) **o** es región viva, nunca las dos cosas; enlaza cada campo y abre el `<details>` que lo contiene.
16. Marca visual de inválido con `:user-invalid` (ampliamente disponible); el anillo de error con `outline`, no con `box-shadow`.
17. Validar al salir del campo o al enviar, no por tecla; no reescribir lo que la persona teclea (ni recortar al máximo mientras escribe).
18. No repetir `aria-required="true"` donde hay `required`; explicar el asterisco una sola vez y ocultarlo al lector (`aria-hidden`).
19. Importes: `type="text"` + `inputmode="decimal"` + `data-rule="monto"`; `type="number"` solo para cantidades enteras.
20. Advertencias y errores no se ocultan solos; los avisos de éxito, con botón de cierre o tiempo largo (WCAG 2.2.1).
21. «Cargando»: `aria-busy="true"` en lo que se actualiza y texto visible; no anunciarlo con `role="status"`; giros solo con `prefers-reduced-motion: no-preference`.
22. Totales vivos en barras fijas: anunciar con demora o al salir del campo, no con cada tecla.
23. Barras fijas: `scroll-padding-bottom` en el contenedor que se desplaza igual o mayor que el alto de la barra (WCAG 2.4.11) y `env(safe-area-inset-bottom)`.
24. Tablas: región con `tabindex="0"` y `aria-labelledby` al título visible de la sección; `th scope`; tarjetas en el teléfono con `data-erp-cards`.
25. Para piezas dentro de columnas, drawers o tarjetas, cortes con `@container` (ya usado en Caja y Catálogo); `@media` solo para puntero y preferencias.
26. Objetivos táctiles: 44 px con `@media (pointer: coarse)` en acciones de fila, filtros rápidos, ítems de menú y pestañas (hoy 40 px).
27. Letra: 16 px en texto operativo, celdas y botones de fila; 13 px como piso de etiquetas; nada de `text-xs`/`text-sm` en HTML generado por JS.
28. Lo seleccionado (filtros rápidos, pestañas) se distingue también sin color: borde más grueso, subrayado en `::after` o marca.
29. Colores siempre con tokens (`--erp-*`, `--pal-*`); ninguna utilidad Tailwind de color fija (`text-slate-400`, `text-rose-300`, `bg-slate-900`) en vistas ni en JS.
30. Sin `white-space: nowrap` en frases ni `text-overflow: ellipsis` en resúmenes y títulos; probar a 200 % de texto y a 320 px.
31. Nada de `on*=`, `style=`, `<style>` ni `<script>` en línea (CSP); los estilos por `element.style` solo para posición calculada, nunca para colores o tamaños.
32. HTML generado por JS con `createElement`/`<template>`, no con cadenas y clases sueltas; escapar con `TheBury.escapeHtml` si no queda otra.
33. Al quitar el elemento que tiene el foco (fila, chip), mover el foco al siguiente o al buscador.
34. Confirmaciones: `data-confirm*` declarativo con `TheBury.confirmAction`; diálogo bloqueante solo para acciones con consecuencias; foco inicial en la opción segura.
35. Secundario en `<details>` (contiguos, sin `name` exclusivo, sin encabezados dentro del `summary`); animar con `::details-content` solo si no hay movimiento reducido.
36. No usar `hidden="until-found"`, `focusgroup`, `closedby`, `scroll-state`, `interpolate-size` ni `meta text-scale` como requisito: limitados.
37. Conservar ids, nombres de campo, `data-*`, rutas de `fetch` y los 84 `data-ayuda-ancla` (§3); si un rótulo cambia, actualizar la guía de ayuda en la misma PR.

---

### 6. Riesgos e impacto en otros módulos

| Pieza que se tocaría | Quién más la usa (evidencia) | Riesgo | Mitigación |
|---|---|---|---|
| `modal-form-base.js` (`capaModal`, `formularioModal`) | `cliente-modal.js`, `cliente-details.js`, `cliente-garante.js`, `Views/Cliente/Details_tw.cshtml` | pasar los drawers del proveedor a `<dialog>` cambia la base que usa Cliente (validación jQuery, garante, inertes) | agregar el modo `<dialog>` a `formularioModal` sin quitar `capaModal`; migrar Cliente aparte o en la misma tanda con su QA |
| `proveedor-product-picker.js` dentro de un `<dialog>` | solo Proveedores (Index y ficha) | la lista hoy se muda a `<body>`: bajo un `<dialog>` modal quedaría inerte e invisible; `excluir: '.picker-dropdown'` deja de tener sentido | reescribir la lista como `popover="manual"` dentro del diálogo (patrón `erp-sugerencias`) antes de migrar; pruebas `escape-atributos.spec.js` |
| `erp-listado.js` / `erp-listado.css` | 12 vistas (Ventas, Clientes, Cotizaciones, Devoluciones, Calidad de datos, entre otras) | mover la región de estado afuera cambia el marcado de todos los listados | hacerlo con un atributo opcional (`data-listado-estado="#id"`) y migrar listado por listado |
| `<search>` en lugar de `form[role=search]` | Proveedores, OC, CxP (y el resto de listados si se generaliza) | `LandmarksNombreUnicoContractTests` cuenta landmarks por `role`; la ayuda cita estos formularios por ancla | ajustar la prueba; conservar `data-ayuda-ancla` en el elemento visible |
| `erp-legible.css` (44 px táctiles, 16 px en tablas y botones chicos, indicador no cromático, `scroll-padding`) | Ventas, Configuración, Inventario, Clientes y todo lo rediseñado | cambio de densidad visible en todo el ERP | escritor único: coordinador; QA en la matriz de §15 de las pantallas de referencia |
| `modulo-tabs.css` (14 px, `#fff`) | todos los módulos con pestañas | ídem | ídem |
| `shared-components.css` (`.erp-menu`) | 32 vistas con `.erp-menu` | nombre de grupo y `hr` son cambios de marcado en las vistas, no del CSS | tocar solo las vistas del módulo |
| `_CxpAlertas` | 13 vistas (CxP y Tesorería) | cambiar `role`/`autofocus` toca el anuncio de errores del servidor y `e2e/cuentas-por-pagar-flujo.spec.js` (`#cxp-error`) | conservar `#cxp-error` |
| `cuenta-por-pagar-errores.js` promovido | CxP, Tesorería; candidato para OC y Proveedor | `CuentaPorPagarUiContractTests` y `cxp-envios.spec.js` fijan `data-cxp-resumen-errores` y `form[data-cxp-errores]` | promover con alias (aceptar `data-cxp-errores` y el atributo nuevo) |
| `_ProveedorContexto` | `Proveedor/Details_tw`, `OrdenCompra/Index_tw` (modo proveedor), `CuentaPorPagar/EstadoCuenta_tw` y dos guías de ayuda (`Views/Ayuda/Guias/Proveedores/_CargarUnProveedor`, `_AnticiposYNotasDeCredito`) | rótulos citados por las guías (`AyudaRotulosTests`) | cambiar textos solo con la guía en la misma PR |
| Confirmación de estado de la OC con `data-confirm*` | `ordencompra-details.js`, `ordencompra-doble-envio.spec.js` (`#btn-cambiar-estado`, `#form-cancelar-orden`, `#confirmModal*`) | la prueba ejercita el camino imperativo | conservar ids y el texto; actualizar la prueba |
| `autoDismissToasts` centralizado | 18 llamadas en 15 módulos; `compras-avisos-error.spec.js` carga `ordencompra-index.js` | cambia cuándo desaparecen los avisos en todo el ERP | primero cambiar el tiempo en un solo lugar; luego retirar llamadas |
| Totales que el navegador calcula y envía | `ordencompra-form.js:610-631` llena `Subtotal`, `Descuento`, `Iva`, `Total` ocultos; `cuenta-por-pagar-comprobante.js` llena `ImporteTotal`; `cuenta-por-pagar-imputacion.js` llena `Monto` | regla del repo: el servidor es la autoridad de los cálculos; los comentarios dicen que el servidor recalcula o controla, pero **no se verificó** en el código del servidor para OC | que el agente de backend confirme el recálculo en `OrdenCompraService` antes de tocar estos scripts |
| Islas JSON con el catálogo completo | `Proveedor/Index_tw` y `Details_tw` (picker), `OrdenCompra/Create_tw` | con miles de productos la página pesa y el filtrado es en memoria (no medido) | evaluar búsqueda por servidor como `localidad-buscador.js` (fuera de lo visual) |
| `animate-slide-in-right` retirado | solo `_ProveedorModales` | ninguno (no hacía nada) | — |
