# Clientes: descubrimiento técnico y de procesos

> Estado al 2026-12-28, **antes del rediseño**. Lo escribieron los agentes 1 (técnico), 2 (procesos y permisos), 6 (frontend) y 8 (Modern Web Guidance) de la metodología, en solo lectura, sobre `main` 54e366f1. La exploración visual se hizo sobre 80040eb0, que solo agrega #468 (página de inicio de sesión) y no toca este módulo. Las citas `archivo:línea` son de 54e366f1 y relativas a la raíz del repositorio. Algunas partes nombran 37ec6c1c, ancestro directo de 54e366f1: entre los dos no cambia ningún archivo de este módulo. Lo visto en pantalla y lo que no se pudo validar está en [cobertura.md](cobertura.md); el diagnóstico, en [diagnostico.md](diagnostico.md); la propuesta, en [plan.md](plan.md).

**Alcance.** El módulo Clientes del menú (`Helpers/NavegacionModulos.cs:81-96`) tiene cuatro pestañas, cada una con su matriz:

| Pestaña | Interfaces | Dónde |
|---|---|---|
| Clientes | CLI-01 a CLI-35 | Partes 1, 2 y 5 |
| Créditos | CRE-01 a CRE-28 | Partes 3 y 6 |
| Cobranza y mora | MOR-01 a MOR-29 | Partes 4 y 6 |
| Documentación | DOC-01 a DOC-21 | Partes 4 y 6 |

Clasificación de cada interfaz: **A** propia, **B** compartida, **C** dependencia necesaria, **D** relacionada y fuera de alcance, **E** posible obsoleta o duplicada.

**Límites de la evidencia.** Cada parte dice qué no se leyó completo. Las afirmaciones sobre comportamiento salen de la lectura del código; las que se confirmaron o se refutaron en pantalla están marcadas en [cobertura.md](cobertura.md) y en [diagnostico.md](diagnostico.md).

## Parte 1. Clientes: inventario técnico (agente 1)

Repositorio del ERP, rama main, commit `37ec6c1c`. No se modificó nada. Todas las citas `archivo:línea` son relativas a esa raíz. No usé codebase-memory-mcp, según la consigna: todo salió de lectura directa, Grep y Glob.

### 0. Qué no se leyó completo

- **`wwwroot/css/cliente-module.css`** (3267 líneas): solo el esquema de comentarios de sección y dos conteos. No hay análisis de reglas duplicadas o sin uso.
- **`Views/DocumentoCliente/*`** (`Index_tw` 830, `Details_tw` 342, `Upload_tw` 258, `_DocumentoFila` 123, `_DocumentoPaginacion` 57): solo grep estructural (acciones, ids, `data-*`, scripts).
- **`wwwroot/js/documento-*.js`**: solo grep de `fetch`/`action`. `documento-module.js`, `documento-upload.js` y `documento-upload-modal.js` no se leyeron.
- **Scripts compartidos**: `modal-form-base.js` solo l.225-374; `csp-actions.js` solo grep; `cliente-cuil.js`, `telefono-cliente.js` y `localidad-buscador.js` solo cabecera (más la línea del fetch).
- **Controladores**: `PlanillasController.cs` l.471-958 sin leer (Precios/Lista/Stock); `CalidadDatosController.cs` y `MoraController.cs` solo firmas; `DocumentoClienteController.cs` l.1-29 sin leer (el atributo de clase l.18 salió por grep).
- **Vistas satélite**: `Views/Planillas/*`, `Views/CalidadDatos/*`, `PlanillasMenu/_Ayuda.cshtml`, los parciales `_PlanillaPasos` y `_PlanillasAnteriores`, y `Views/Mora/FichaCliente.cshtml` y `ClientesMora.cshtml` (solo grep).
- **Sección de cupos** de `Views/ConfiguracionPago/CreditoPersonal_tw.cshtml`: solo grep.
- **ViewModels y servicios** (`ClienteService`, `ClienteAptitudService`, etc.): no leídos.
- **Pruebas**: de las 7 clases `*UiContractTests` de Cliente solo las líneas `Assert`; el resto, por nombre o por grep. De los specs Playwright, selectores extraídos por regex.
- **`inventario-acciones-mutantes.json`**: ids y líneas de cada entrada, y una entrada completa (AsignarLimiteCredito).
- **Historial git** para rutas heredadas: no revisado.

### 1. Inventario de interfaces

#### Pantallas con URL

- **Listado** `/Cliente` → `Views/Cliente/Index_tw.cshtml` (título "Gestión de Clientes").
- **Ficha** `/Cliente/Details/{id}` → `Details_tw.cshtml` (título "Detalle de Cliente").
- **Alta en página** `/Cliente/Create` → `Create_tw.cshtml`.
- **Edición en página** `/Cliente/Edit/{id}` → `Edit_tw.cshtml`.
- **Baja** `/Cliente/Delete/{id}` → `Delete_tw.cshtml`.
- **Legajo documental** `/DocumentoCliente` → `Views/DocumentoCliente/Index_tw.cshtml`, con dos variantes: agrupado por cliente o por cliente (`DocumentoClienteController.cs:78`).
- **Detalle de documento** `/DocumentoCliente/Details/{id}` y **subida en página** `/DocumentoCliente/Upload`.
- **Configuración "Datos de cliente"** `/ConfiguracionCliente` → `Views/ConfiguracionCliente/Index_tw.cshtml`.

#### Componentes del listado (sin URL propia)

- **Feedback** `#clienteIndexFeedback` con Success/Error/Warning (`Index_tw.cshtml:186-217`).
- **Error de carga** `[data-cliente-error-carga]` con "Reintentar" (`:226-247`).
- **Barra de acciones** (`:255-274`):
  - aviso de Calidad de datos (VC, `:257`);
  - "Nuevo cliente" `data-cliente-modal-open="create"` (`:261`, solo con `clientes.create`);
  - menú "Importar / Exportar" (VC `PlanillasMenu`, `:267`);
  - "Límites por puntaje" `data-cliente-open-limites` (`:270`, sin condición de permiso en la vista).
- **Filtros auto-submit** `#cliente-filter-form` (`:301`): `#cliente-search-input`, `#cliente-filter-estado`, `#cliente-filter-riesgo`, `#cliente-filter-documento`, `#cliente-filter-pagesize`. Contador `#result-count` (`:286`).
- **Chips de filtros activos** y "Limpiar filtros" (`:431-477`).
- **Tabla de escritorio** `.cliente-table` / `tbody#clientes-body` (`:515`, `:588`), con orden por Cliente, Documento, Riesgo y Estado. Incluye los distintivos "Posible duplicado", "Área pendiente", "Requiere configuración" y aptitud.
- **Tarjetas móviles** `#clientes-cards` (`:859`).
- **Acciones de fila**: Ver (`:769`), Editar en drawer (`:782`) y menú `<details data-cliente-row-menu>` (`:796`) con "Ver créditos" y "Dar de baja cliente".
- **Barra de selección masiva** `#cliente-marcados-form` (`:1085-1144`) y anuncio `[data-cliente-marcados-anuncio]` (`:1147`):
  - Exportar a Excel / en CSV;
  - Desactivar / Reactivar;
  - Quitar marcas;
  - Dar de baja.
  - Confirmaciones declarativas `data-confirm` (`:1116`, `:1123`, `:1137`), resueltas por `wwwroot/js/csp-actions.js:71-116`.
  - La selección persiste en `sessionStorage` con la clave `theburyproject.clientes.marcados`.
- **Estado vacío** `#empty-state` (`:1156-1223`), tres variantes: inactivos ocultos, con filtro, sin clientes.
- **Paginación** `.cliente-pagination` (`:1231-1290`).
- **Contenedores**: `#limitesModalContainer` (`:1296`) y shell del drawer `_ClienteModal` (`:1298`).

#### Drawer de alta y edición

- **Shell** `Views/Cliente/_ClienteModal.cshtml`: `#modal-cliente`, `#modal-cliente-backdrop`, `#modal-cliente-panel`, `#modal-cliente-loading`, `#modal-cliente-content`.
- **Contenido** `_ClienteFormPartial.cshtml` + `_ClienteFormCampos.cshtml`.
- **Alta** = wizard (`data-cliente-wizard="create"`): botones `#cliente-wizard-cancel/prev/next/submit` y resumen lateral `#pv-*`.
- **Edición** = pestañas (`role=tablist`) con `#modal-cliente-cancel-bottom`.
- **Pasos**: `t-personal`, `t-conyuge` (condicional según estado civil), `t-contacto`, `t-laboral`, `t-credito`.
- **Variante por permiso**: sin `clientes.configurecredit`, la última pestaña se llama "Observaciones" y oculta los parámetros crediticios (`_ClienteFormCampos.cshtml:22`).
- **Errores**: `#cliente-modal-validation` / `#cliente-modal-error-list`. Descartar cambios usa el `#confirmModal` compartido.

#### Ficha del cliente

- **Encabezado**: "Volver a clientes" (`Details_tw.cshtml:270-281`), chip Activo/Inactivo, "Imprimir" `data-action="print"` (`:306`) y "Editar perfil", que abre la página completa `/Cliente/Edit` (`:309`).
- **Fuera de las solapas**: 4 KPIs (`:314-340`), banner de aptitud con "Recalcular aptitud" (`:342-388`) y aviso "Posible cliente duplicado" (`:390-414`).
- **Solapas** (`:423-447`): Resumen, Crédito, Documentación (solo con `clientes.viewdocs`) y Datos. "Historial" se fusionó en Crédito (comentario `:1309`).
- **Resumen** (`:449-770`):
  - alerta "Ventas pendientes de autorización";
  - card Crédito;
  - motivos de aptitud;
  - card Garante `#garante-panel-card` y modal `#garanteModal` (`:631-671`);
  - card BCRA `#bcra-panel` (`:676-720`);
  - card Documentación.
- **Crédito** (`:772-1024`):
  - "Asignar puntaje manual" (`:780`) y "Límites por puntaje" (`:782`);
  - cupo, desglose y alerta "Punitorio aplicado pendiente";
  - acordeones "Scoring de comportamiento" (`:864`, con "Recalcular puntaje" `:908`) e "Historial de puntaje" (`:921`);
  - "Últimos créditos del cliente" (`:970`).
- **Documentación** (`:1026-1113`): lista con Descargar, Verificar, Rechazar y Reemplazar; faltantes con subir; "Ver toda la documentación".
- **Datos** (`:1231-1307`): Datos personales, Contacto, card Referencias `#referencias-card` (`:1264`) y "Zona sensible" (`:1303`).
- **Modales**:
  - referencias `#referenciaModal`, `#referenciaVerifModal`, `#referenciaBajaModal` (`:1115-1229`, solo con `clientes.edit`);
  - `#nivelManualModal` (`:1315-1403`);
  - `#rejectDocModal` (`:1407`);
  - `#uploadDocModal` (`:1433-1501`);
  - `#limitesModalContainer` (`:1313`);
  - diálogo "Actualizar datos" (`:1505`).
- **Feedback**: solo Success/Error (`:249-265`). No renderiza `TempData["Warning"]`, que sí emite `CreateAjax`/`EditAjax` por posible duplicado.

#### Legajo documental

- **Filtros** `#filterForm`, `#clienteFilter`, `#tipoDocumentoFilter`, `#estadoDocumentoFilter`, `#btnLimpiar`.
- **Diálogos**: por cliente `modal-cliente-{ClienteId}` en la vista agrupada, `#modal-upload-documento` (`#form-upload-modal`) y `#modal-rechazar-documento`.
- **Detalle de documento**: `#doc-preview-modal` y `data-documento-vista-previa`.

#### Componentes compartidos fuera del módulo

- **Diálogo "Actualizar datos"**: `Views/Shared/_ActualizarDatosClienteModal.cshtml`.
- **Diálogo "Completar datos del cliente"**: `Views/Shared/_CompletarDatosClienteModal.cshtml`.
- **Buscador de localidad**: `wwwroot/js/localidad-buscador.js`, cargado globalmente en `Views/Shared/_Layout.cshtml:453`.

### 2. Matriz de cobertura

Clasificación: A propio, B compartido, C dependencia necesaria, D relacionado fuera de alcance, E posible obsoleto o duplicado.

Abreviaturas: CC = `Controllers/ClienteController.cs`; DC = `Controllers/DocumentoClienteController.cs`; VC = ViewComponent.

| Id | Pantalla/componente | Funcionalidad | URL + parámetros | Controlador.Acción (línea) | Archivo principal | Forma de acceso | Origen → destinos | Acciones | Permiso | Estados | Componentes compartidos | Clase |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CLI-01 | Listado | Consultar clientes | GET `/Cliente?SearchTerm&Estado&TipoDocumento&NivelRiesgoFiltro&PageSize&PageNumber&OrderBy&OrderDirection&returnUrl` | CC.Index:73 | `Views/Cliente/Index_tw.cshtml` | Menú lateral y pestaña "Clientes" | Menú, migas del legajo, Planillas, redirect de Devolución → ficha, drawer, baja, créditos | Buscar, filtrar, ordenar, paginar | `clientes.view` | Con datos, vacío (3), error de carga, feedback | `module-index.js`, `horizontal-scroll-affordance.js`, `csp-actions.js` | A |
| CLI-02 | Filtros y chips | Acotar resultados | (mismos parámetros) | CC.Index:73 | `Index_tw.cshtml:301-477`; `cliente-index.js` | En pantalla | — | Auto-submit, quitar chip, limpiar | `clientes.view` | Con y sin filtros; inactivos ocultos | — | A |
| CLI-03 | Tabla y tarjetas | Ver filas | — | — | `Index_tw.cshtml:515`, `:859` | En pantalla | → `/Cliente/Details/{id}` | Ver, Editar, marcar | `clientes.view`; `clientes.edit` | Posible duplicado, área pendiente, requiere configuración, aptitud | — | A |
| CLI-04 | Menú de fila | Acciones secundarias | — | — | `Index_tw.cshtml:796` | Botón de fila | → `Credito/Index?clienteId`; `/Cliente/Delete/{id}` | Ver créditos, Dar de baja | `creditos.view`; `clientes.delete` + rol | — | — | A |
| CLI-05 | Barra de marcados | Acciones masivas | POST `/Cliente/CambiarActividadMarcados` (ids, activo, returnUrl); POST `/Cliente/EliminarMarcados`; POST `/Planillas/ExportarMarcados?entidad=Cliente&formato=` | CC:549; CC:591; `PlanillasController`:112 | `Index_tw.cshtml:1085-1147` | Al marcar filas | → listado | Exportar, Desactivar, Reactivar, Quitar marcas, Dar de baja | `clientes.edit`; `clientes.delete` + rol; `clientes.view` + `clientes.export` | Confirmación; rechazados; máx. 500 ids | `csp-actions.js`, Planillas | A (+C) |
| CLI-06 | Drawer Nuevo cliente | Alta guiada | GET `/Cliente/ModalCreate`; POST `/Cliente/CreateAjax` | CC:398; CC:421 | `_ClienteFormPartial.cshtml`, `_ClienteFormCampos.cshtml`, `cliente-modal.js` | "Nuevo cliente" (`Index_tw:261`) y estado vacío | Listado → recarga | Siguiente, Anterior, Crear, Cancelar | GET: `clientes.view` (solo clase); POST: `clientes.create` | Cargando, validación por paso, errores, descarte, cónyuge condicional | `modal-form-base.js`, `cliente-cuil.js`, `telefono-cliente.js`, `localidad-buscador.js` | A |
| CLI-07 | Drawer Editar | Edición rápida | GET `/Cliente/ModalEdit/{id}`; POST `/Cliente/EditAjax` | CC:406; CC:448 | Ídem CLI-06 | "Editar" de fila o tarjeta (`Index_tw:782`) | Listado → recarga | Guardar, Cancelar | GET: `clientes.view` (solo clase); POST: `clientes.edit` | Ídem, sin wizard | Ídem | A |
| CLI-08 | Página Nuevo cliente | Alta en página | GET/POST `/Cliente/Create` | CC:277; CC:288 | `Create_tw.cshtml`, `cliente-form.js` | Acceso rápido del Dashboard (`Views/Dashboard/Index.cshtml:45`) | → ficha | Crear, Cancelar | `clientes.create` | Validación entre solapas | `cliente-cuil.js`, `telefono-cliente.js` | A / E (duplica CLI-06) |
| CLI-09 | Página Editar | Edición en página | GET/POST `/Cliente/Edit/{id}?returnUrl` | CC:326; CC:352 | `Edit_tw.cshtml`, `cliente-form.js` | "Editar perfil" de la ficha, Calidad de datos, contrato, ConfigurarVenta, aviso de actualización | → ficha o returnUrl | Guardar, Cancelar | `clientes.edit` | Alerta de calidad por registro | VC `CalidadDatosAviso` | A / E (duplica CLI-07) |
| CLI-10 | Página Dar de baja | Baja lógica | GET/POST `/Cliente/Delete/{id}` | CC:489; CC:517 | `Delete_tw.cshtml` | Menú de fila; "Zona sensible" (`Details_tw:1303`) | → listado | Confirmar con `#confirm-delete` | `clientes.delete` + rol SuperAdmin/Administrador | Bloqueada (`#baja-bloqueada`), error | — | A |
| CLI-11 | Ficha: encabezado, KPIs, aptitud | Ver al cliente | GET `/Cliente/Details/{id}?tab&returnUrl` | CC.Details:160 | `Details_tw.cshtml`, `cliente-details.js` | "Ver" del listado y enlaces externos | → Edit, Venta, Crédito, Documentos | Imprimir, Editar perfil, Recalcular aptitud (POST CC:867) | `clientes.view`; `clientes.edit` | Activo/Inactivo, posible duplicado, apto/no apto | `csp-actions.js` | A |
| CLI-12 | Solapa Resumen | Panorama | — | — | `Details_tw.cshtml:449-770` | Solapa por defecto; hash | → `Venta/Autorizar`, `Venta/Details` | — | `ventas.authorize` para "Ver autorización" | Con o sin ventas pendientes | — | A |
| CLI-13 | Garante (card y modal) | Asignar o quitar garante | GET `/Cliente/BuscarPosiblesGarantes?q&clienteId`; POST `/Cliente/AsignarGarante`; POST `/Cliente/RemoverGarante` | CC:1232; CC:1263; CC:1289 | `Details_tw.cshtml:559-671`, `cliente-garante.js` | Botones `data-garante-*` | Ficha → recarga | Buscar, confirmar, quitar | `clientes.view`; `clientes.edit` | Sin o con garante; error por `alert()` nativo al quitar | `modal-form-base.js` (capa) | A |
| CLI-14 | Card BCRA | Consultar situación | POST `/Cliente/ActualizarBcra` | CC:916 | `Details_tw.cshtml:676-720`, `cliente-details.js:148` | Botón `#bcra-btn` | — | Actualizar | `clientes.consultbcra` (y CUIL) | Consulta OK, Sin consultar, Sin CUIL, Usando última consulta válida, Error BCRA | — | A |
| CLI-15 | Solapa Crédito | Cupo, puntaje, historial | POST `/Cliente/RecalcularPuntaje` | CC:892 | `Details_tw.cshtml:772-1024` | Solapa; `#credito` | → `Credito/Index?clienteId`, `Credito/Details/{id}` | Recalcular puntaje, abrir acordeones | `clientes.edit` | Punitorio pendiente; con o sin créditos | — | A |
| CLI-16 | Modal Puntaje manual | Fijar o limpiar nivel | POST `/Cliente/AsignarNivelCreditoManual`; POST `/Cliente/LimpiarNivelCreditoManual` | CC:784; CC:825 | `Details_tw.cshtml:1315-1403` | `data-cliente-open-nivel-manual` (`:780`) | Ficha → ficha | Asignar (motivo obligatorio), limpiar | `clientes.managecreditlimits` | — | Capa modal | A |
| CLI-17 | Modal Límites por puntaje | Tabla de cupos global | GET `/Cliente/LimitesPorPuntajePartial`; POST `/Cliente/LimitesPorPuntajeGuardar` | CC:685; CC:706 | `_LimitesPorPuntajeModal_tw.cshtml`, `cliente-index.js:85`, `:132` | `Index_tw:270`; `Details_tw:782` | — | Guardar | Lectura `clientes.view`; guardar `clientes.managecreditlimits` | Solo lectura, errores, éxito | — | A / E (misma tabla editable en Configuración) |
| CLI-18 | Solapa Documentación | Revisar legajo | `/DocumentoCliente/Descargar/{id}`, `Verificar`, `Rechazar` | DC:505; DC:419; DC:448 | `Details_tw.cshtml:1026-1113` | Solapa; `#documentacion` | → `DocumentoCliente/Index?clienteId` | Descargar, Aprobar, Rechazar, Reemplazar, Subir faltante | `clientes.viewdocs`, `verifydocs`, `rejectdocs`, `uploaddocs` (+`deletedocs`) | Faltantes, pendientes | — | A |
| CLI-19 | Modales de documento en la ficha | Rechazar y subir | POST `/DocumentoCliente/Rechazar`; POST `/DocumentoCliente/Upload` (returnToDetails) | DC:448; DC:213 | `Details_tw.cshtml:1407`, `:1433-1501` | Botones de la solapa | Ficha → ficha | Confirmar rechazo, subir | `rejectdocs`; `uploaddocs` | Error de motivo | Capa modal | A / E (ver §5) |
| CLI-20 | Solapa Datos | Datos y baja | — | — | `Details_tw.cshtml:1231-1307` | Solapa; `#datos` | → `/Cliente/Delete/{id}` | Dar de baja | `clientes.delete` + rol | — | — | A |
| CLI-21 | Referencias (card y 3 modales) | Alta, edición, verificación, baja | GET `/ClienteReferencia/Lista?clienteId`; POST `Crear`, `Editar`, `Verificar`, `Baja` | `ClienteReferenciaController`:29, 41, 56, 71, 87 | `Views/ClienteReferencia/_ClienteReferenciasLista.cshtml`, `cliente-referencias.js` | Card en Datos; enlace `#referencias-card` | Venta/Cotización → ficha | Agregar, editar, verificar, dar de baja | `clientes.view`; `clientes.edit` | Vacío; resumen verificadas/mínimo | VC `ClienteReferencias` | A |
| CLI-22 | Diálogo "Actualizar datos" | Aviso periódico | Sin endpoint; enlace a `/Cliente/Edit/{id}` | (prepara CC:974) | `Views/Shared/_ActualizarDatosClienteModal.cshtml`, `cliente-actualizar-datos.js` | Automático en ficha, venta y cotizador | → Edit (sin returnUrl) | Más tarde, Editar | `clientes.edit` | Pospuesto en sessionStorage | — | B |
| CLI-23 | Diálogo "Completar datos del cliente" | Datos contractuales | GET `/ClienteDatosContractuales/Obtener?clienteId`; POST `Guardar` | `ClienteDatosContractualesController`:29, 41 | `Views/Shared/_CompletarDatosClienteModal.cshtml`, `cliente-datos-contractuales.js` | `[data-completar-datos-cliente]` en Venta, Cotización, Crédito | — | Guardar, Cancelar | `clientes.view`; `clientes.edit` | Errores | `telefono-cliente.js` | B |
| CLI-24 | Legajo documental | Listado de documentos | GET `/DocumentoCliente?ClienteId&…&returnToVentaId&returnUrl` | DC.Index:78 | `Views/DocumentoCliente/Index_tw.cshtml` | Pestaña "Documentación"; desde la ficha; desde Venta | → ficha, `Venta/Details` | Filtrar, subir, reemplazar, verificar, rechazar, eliminar | `clientes.viewdocs` y derivados | Agrupado o por cliente | `documento-module.js` | A |
| CLI-25 | Detalle de documento | Ver y revisar | GET `/DocumentoCliente/Details/{id}`; `VistaPrevia`; `Descargar`; POST `Verificar`, `Rechazar`, `Delete` | DC:392, 534, 505, 419, 448, 576 | `Views/DocumentoCliente/Details_tw.cshtml` | Fila del legajo | → ficha (`:292`) | Vista previa, descargar, reemplazar, verificar, rechazar, eliminar | `viewdocs`, `verifydocs`, `rejectdocs`, `deletedocs`, `uploaddocs` | — | `documentos-preview.js`, `documentos-module.css` | A |
| CLI-26 | Página Subir documento | Subida en página | GET/POST `/DocumentoCliente/Upload?clienteId&returnToVentaId&replaceId&returnUrl` | DC:149; DC:213 | `Views/DocumentoCliente/Upload_tw.cshtml` | Reemplazar desde el detalle; flujo de venta | → legajo, ficha o `Credito/ConfigurarVenta` | Subir | `uploaddocs` (+`deletedocs` con replaceId) | — | `documento-upload.js` | A / E (ver §5) |
| CLI-27 | Acciones documentales sin interfaz | Lote y JSON | POST `VerificarTodos`, `VerificarBatch`, `RechazarBatch`; GET `GetDocumentosByCliente`, `GetDocumentosPartial` | DC:482, 646, 713, 626, 787 | — | Ninguna vista ni JS | — | — | `verifydocs`, `rejectdocs`, `viewdocs` | — | — | E |
| CLI-28 | Asignar límite de crédito | Cupo directo | POST `/Cliente/AsignarLimiteCredito` (clienteId, limiteCredito, motivo, returnUrl) | CC:741 | — | Ninguna vista ni JS | — | — | `clientes.managecreditlimits` | — | — | E |
| CLI-29 | Importar / Exportar | Planillas de clientes | `/Planillas/Bajar`, `Subir`, `Lote`, `Aplicar`, `Descartar`, `Deshacer`, `*Alta` | `PlanillasController`:77-450 | `Views/Shared/Components/PlanillasMenu/Default.cshtml` | Botón del listado | → listado | Exportar Excel/CSV, importar, deshacer | `clientes.export`, `importar`, `edit`, `create`, `delete` (`Services/Planillas/PlanillasUi.cs:76-225`) | — | `planillas-menu.js`, `planilla-archivo.js` | C |
| CLI-30 | Aviso Calidad de datos | Pendientes por completar | → `CalidadDatos/Index?Entidad=Cliente` | `CalidadDatosController`:41 | `Views/Shared/Components/CalidadDatosAviso/Default.cshtml`, `Registro.cshtml` | Listado y página Editar | → `/Cliente/Edit/{id}?returnUrl` (`Helpers/CalidadDatosUi.cs:149`) | — | `calidaddatos.view` | — | — | C |
| CLI-31 | Buscador de localidad | Autocompletar | GET `api/localidades/buscar?q&provincia&take` | `LocalidadesApiController`:26 | `wwwroot/js/localidad-buscador.js` | Campo Localidad | — | Elegir sugerencia | Solo sesión | Fuera de lista oficial | — | B |
| CLI-32 | Configuración "Datos de cliente" | Plazo del aviso | GET/POST `/ConfiguracionCliente` | `ConfiguracionClienteController`:29, 42 | `Views/ConfiguracionCliente/Index_tw.cshtml` | Menú Configuración | — | Guardar | `configuracion.view`, `configuracion.update` | Solo lectura | Parciales de Configuración | D |
| CLI-33 | Cobranza y mora | Bandeja y ficha de mora | `/Mora/ClientesMora`; `/Mora/FichaCliente/{id}?returnUrl` | `MoraController`:83, 140 | `Views/Mora/FichaCliente.cshtml` | Pestaña "Cobranza y mora" | → `Cliente/Details` (`:92`) | Gestiones de mora | `mora.view`, `mora.manage` | — | — | D |
| CLI-34 | Créditos del cliente | Listado y detalle | `/Credito/Index?clienteId`; `/Credito/Details/{id}` | `CreditoController` | `Views/Credito/*` | Pestaña "Créditos"; enlaces | → ficha | — | `creditos.view` | — | — | D |
| CLI-35 | Buscadores de cliente | Elegir cliente en venta | `/api/ventas/BuscarClientes`; `/Cotizacion/BuscarClientes` | `VentaApiController`:59; `CotizacionController`:189 | `venta-create.js:786`; `cotizacion-simulador.js:87` | Venta, Cotización | — | — | (de Ventas) | — | — | D |

### 3. Endpoints AJAX/fetch por script

| Script:línea | Endpoint | Método |
|---|---|---|
| `wwwroot/js/cliente-index.js:132` | `/Cliente/LimitesPorPuntajePartial` | GET |
| `wwwroot/js/cliente-index.js:85` | `form.action` = `/Cliente/LimitesPorPuntajeGuardar` | POST (FormData) |
| `wwwroot/js/cliente-modal.js:169` (URLs en `:748`, `:751`) | `/Cliente/ModalCreate`, `/Cliente/ModalEdit/{id}` | GET |
| `wwwroot/js/modal-form-base.js:323` | `form.action` = `/Cliente/CreateAjax` o `/Cliente/EditAjax`; al guardar, `location.reload()` (`:336`) | POST (urlencoded) |
| `wwwroot/js/cliente-details.js:148` | `/Cliente/ActualizarBcra` | POST |
| `wwwroot/js/cliente-garante.js:119` | `/Cliente/BuscarPosiblesGarantes?q=&clienteId=` | GET |
| `wwwroot/js/cliente-garante.js:171` | `/Cliente/AsignarGarante` (recarga en `:183`) | POST JSON |
| `wwwroot/js/cliente-garante.js:59` | `/Cliente/RemoverGarante` (recarga en `:66`) | POST JSON |
| `wwwroot/js/cliente-referencias.js:76` | `/ClienteReferencia/Lista?clienteId=` | GET |
| `wwwroot/js/cliente-referencias.js:156`, `:157` | `/ClienteReferencia/Editar`, `/ClienteReferencia/Crear` | POST JSON |
| `wwwroot/js/cliente-referencias.js:178`, `:197` | `/ClienteReferencia/Verificar`, `/ClienteReferencia/Baja` | POST JSON |
| `wwwroot/js/cliente-datos-contractuales.js:59` | `/ClienteDatosContractuales/Obtener?clienteId=` | GET |
| `wwwroot/js/cliente-datos-contractuales.js:118` | `/ClienteDatosContractuales/Guardar` | POST (urlencoded) |
| `wwwroot/js/localidad-buscador.js:116` | `/api/localidades/buscar` | GET |
| `wwwroot/js/documento-cliente-preview.js:22` | `/DocumentoCliente/VistaPrevia` | GET |
| `wwwroot/js/venta-create.js:3201` | `/DocumentoCliente/Upload` | POST |
| `wwwroot/js/venta-create.js:786` | `/api/ventas/BuscarClientes` | GET |
| `wwwroot/js/cotizacion-simulador.js:87`, `wwwroot/js/cotizacion-conversion.js:18` | `/Cotizacion/BuscarClientes` | GET |

**Sin fetch, solo navegación o envío de formulario:**
- `cliente-actualizar-datos.js:41` arma el enlace `/Cliente/Edit/{id}`.
- `cliente-form.js:133` navega a la URL de cancelar con Escape.
- `documento-index.js:32` asigna `form.action` desde `data-documento-rechazar`.

**Cliente/Index no usa la búsqueda en vivo compartida.** `erp-listado.js` (con `?parcial=true`) lo cargan Proveedor (`Views/Proveedor/Index_tw.cshtml:108`), OrdenCompra (`:144`), Cotización (`Listado_tw.cshtml:82`), Devolución (`Index.cshtml:170`) y CalidadDatos (`Index.cshtml:107`). Clientes filtra con auto-submit propio en `cliente-index.js`.

### 4. Referencias entrantes y salientes

#### Entrantes

- **Menú y pestañas**: `Helpers/NavegacionModulos.cs:81-96` y `Views/Shared/_Layout.cshtml:116`. El módulo "clientes" agrupa los controladores Cliente, ClienteReferencia, Credito, Mora y DocumentoCliente.
- **Dashboard**: acceso rápido "Nuevo Cliente" a la página `/Cliente/Create` (`Views/Dashboard/Index.cshtml:45`); actividad de clientes filtrada por `clientes.view` (`:19`).
- **Hacia la ficha** (`Cliente/Details`):
  - `Views/Credito/Details_tw.cshtml:143`, `:467`, `:543`
  - `Views/DocumentoCliente/Details_tw.cshtml:292` y `Views/DocumentoCliente/Index_tw.cshtml:26`
  - `Views/Mora/FichaCliente.cshtml:92` (con returnUrl)
  - `Views/Reporte/Morosidad_tw.cshtml:148`
  - `Views/VencimientoCreditos/Index_tw.cshtml:150`
  - `Views/Mantenimiento/ScoringGlobal_tw.cshtml:35`
  - `Views/MovimientoStock/_MovimientoStockListadoPartial.cshtml:163`
  - `Views/Venta/_VentaAutorizarRazones.cshtml:17` (con `#referencias-card`)
  - `Controllers/CotizacionApiController.cs:103` (con `#referencias-card`)
  - `Services/ValidacionVentaService.cs:356`, `:371`, `:407`, `:438`, `:501`, `:701`
- **Hacia la página de edición** (`Cliente/Edit`):
  - `Views/Cliente/Details_tw.cshtml:309`
  - `Helpers/CalidadDatosUi.cs:149`
  - `Views/ContratoVentaCredito/Preparar.cshtml:100`
  - `Views/Credito/ConfigurarVenta_tw.cshtml:52`
  - `wwwroot/js/cliente-actualizar-datos.js:41`
- **Hacia el listado**: migas en `Views/DocumentoCliente/Details_tw.cshtml:69` y `Upload_tw.cshtml:33`; redirect cuando el cliente no existe en `Controllers/DevolucionController.cs:796`; retorno de Planillas.
- **Venta, Cotización y Crédito** abren solo los dos diálogos compartidos:
  - "Actualizar datos": `Views/Venta/Create_tw.cshtml:46`, `Views/Venta/Edit_tw.cshtml:21`, `venta-create.js:901`, `cotizacion-simulador.js:882`.
  - "Completar datos": `Views/Venta/Create_tw.cshtml:47`, `Views/Venta/Edit_tw.cshtml:22`, `Views/Cotizacion/Index_tw.cshtml:18`, `Views/Credito/ConfigurarVenta_tw.cshtml:510`.
- **No existe alta de cliente desde Venta ni Cotizador**: `data-cliente-modal-open` solo aparece en `Views/Cliente/Index_tw.cshtml`.
- **Venta hacia el legajo**: `Controllers/VentaController.cs:864` (con `returnToVentaId`) y `venta-create.js:3155`.
- **Ayuda**: no hay guía de Clientes. `Views/Ayuda/Guias` contiene catalogo, Compras, Inventario, Moneda, Proveedores y Ventas. `Helpers/Ayuda/CatalogoAyuda.cs:129` solo menciona el paso "Cliente" del cotizador. `e2e-ayuda/` no referencia Cliente.

#### Salientes

- **Crédito**: `Views/Cliente/Index_tw.cshtml:813`, `:1049`; `Views/Cliente/Details_tw.cshtml:975`, `:1005`.
- **Venta**: `Views/Cliente/Details_tw.cshtml:473` (Autorizar), `:477` (Details).
- **Documentos**: `Views/Cliente/Details_tw.cshtml:763`, `:1109` (legajo), `:1057-1067` (Descargar, Verificar, Rechazar), `:1444` (Upload).
- **Planillas**: `Views/Cliente/Index_tw.cshtml:1102`, `:1107` (exportar marcados) y el menú VC (`:267`).
- **Calidad de datos**: VC en `Views/Cliente/Index_tw.cshtml:257` y `Views/Cliente/Edit_tw.cshtml:43`.
- **Sin enlaces a Mora, Devolución/Notas de crédito ni Configuración**: ninguna vista de `Views/Cliente/` enlaza a Mora, Devolución, Caja, Cotización, ConfiguracionCliente ni ConfiguracionPago (grep sin resultados).

### 5. Duplicados y posible código muerto

1. **Alta en página vs drawer.** La página `Create_tw` solo se alcanza desde el Dashboard (`Views/Dashboard/Index.cshtml:45`); el listado usa el drawer. La página la fijan `e2e/cliente-form-validacion.spec.js`, `e2e/cliente-referencias-credito.spec.js`, `e2e/cliente-wizard-nuevo.spec.js:423-424`, `e2e-js/localidad-buscador.spec.js`, `ClienteWizardUiContractTests.cs:26-35` y `AccesibilidadEstructuraContractTests.cs:54`.
2. **Edición en página vs drawer.** El drawer de edición solo se abre desde filas del listado (`Index_tw.cshtml:782`). La página `Edit_tw` tiene 5 entradas (§4), incluida "Editar perfil" de la propia ficha. Además el riesgo se muestra distinto: el drawer usa el enum crudo `NivelRiesgo.ToString()` (`_ClienteFormPartial.cshtml:21-26`) y la página usa `ClienteHelper.ClasificarRiesgo` (`Edit_tw.cshtml:8-12`).
3. **`Delete_tw` está en uso** (menú de fila y "Zona sensible"); no es código muerto. Su texto "Hoy el sistema no ofrece reactivarlo" (`Delete_tw.cshtml:45`) convive con el botón masivo "Reactivar" (`Index_tw.cshtml:1123`), que aplica a inactivos y no a dados de baja.
4. **`AsignarLimiteCredito` no tiene interfaz** (`ClienteController.cs:741`). Lo consumen solo pruebas y scripts: `ClienteCamposValidacionHttpTests.cs:404-444`, `e2e-tx/financiero/financiero.spec.js:161`, `e2e-tx/financiero/financiero-concurrencia.spec.js:109` y `scripts/qa/csp-roles/escenarios/zz-escritura-d05.js:158`.
5. **Cinco acciones documentales sin vista ni JS**: `VerificarTodos`, `VerificarBatch`, `RechazarBatch`, `GetDocumentosByCliente`, `GetDocumentosPartial`. El grep en `Views/`, `wwwroot/js/`, `e2e*/` y `scripts/` solo encontró consumidores de prueba: `PermisosDocumentalesHttpTests.cs:26-222`, `DocumentosPorRolHttpTests.cs:49`, `BacklogResidualTests.cs:40-101` y `scripts/qa/p07/p07_recorridos.py:424`.
6. **Límites por puntaje se editan en dos lugares.** El modal de Clientes (`ClienteController.cs:685`, `:706`) y la grilla de `Views/ConfiguracionPago/CreditoPersonal_tw.cshtml:247-282` (`ConfiguracionPagoController.cs:443-453`, `:687-699`) guardan con el mismo servicio `GuardarLimitesPorPuntajeAsync` y el mismo permiso `clientes.managecreditlimits`.
7. **Tres interfaces para subir un documento:**
   - `#uploadDocModal` en la ficha (`Details_tw.cshtml:1433`);
   - `#modal-upload-documento` en el legajo (`documento-upload-modal.js`);
   - la página `Upload_tw` (`documento-upload.js`).
   - Además hay un POST directo desde `venta-create.js:3201`.
8. **Tres interfaces para rechazar un documento:**
   - `#rejectDocModal` en la ficha (`Details_tw.cshtml:1407`);
   - `#modal-rechazar-documento` en el legajo;
   - el formulario del detalle (`Views/DocumentoCliente/Details_tw.cshtml:252`).
9. **Solapa "Referencias" vacía en el formulario.** El tab y panel `t-refs` están ocultos, con el texto "SIN CAMPOS EN EL MODELO ACTUAL" (`_ClienteFormCampos.cshtml:128`, `:387-394`). Su existencia está fijada por `ClienteWizardUiContractTests.cs:141-164` y `e2e/cliente-wizard-nuevo.spec.js`.
10. **JS repetido entre `cliente-form.js` y `cliente-modal.js`.** `toggleSection`, `activateTab`, `updatePreview`, `validarMontos`, `marcarSolapa` e `iniciarValidacionEntreSolapas` son casi idénticas (`cliente-form.js:7-76`, `:142-186`; `cliente-modal.js:29-134`). `toggleSection` busca `#section-{name}` y `#chevron-{name}`, que no existen en `_ClienteFormCampos.cshtml`.
11. **`cliente-index.js` se carga también en la ficha** (`Details_tw.cshtml:1507`) solo para el modal de límites; el código de filtros y marcados queda inerte allí. Su `showFeedback` (`:38-49`) y el loader (`:130`) usan clases Tailwind distintas de las `.alert` que renderiza el servidor.
12. **El parámetro `tab` de la ficha no lo usa la vista.** El controlador lo acepta (`ClienteController.cs:160`, `:1034`), pero solo el JS lee `?tab=` (`cliente-details.js:332`). El grep no encontró ningún enlace que genere `Cliente/Details?tab=`.
13. **El enlace `#referencias-card` no abre la solapa Datos.** `activarTabDesdeHash` (`cliente-details.js:321-337`) solo reconoce resumen, credito, documentacion, datos e historial. El card está en el panel Datos, oculto por defecto. Usan ese hash `Views/Venta/_VentaAutorizarRazones.cshtml:17`, `Controllers/CotizacionApiController.cs:103` y `Services/ValidacionVentaService.cs:501`.
14. **Los GET del drawer no exigen permiso de alta o edición.** `ModalCreate` y `ModalEdit` (`ClienteController.cs:398`, `:406`) solo tienen el `clientes.view` de la clase; los POST sí exigen `create`/`edit`.
15. **Permiso con dos nombres.** El seeder define `update` (`Data/Seeds/RolesPermisosSeeder.cs:92-109`) y los controladores piden `edit`; lo resuelve `Helpers/PermissionAliasHelper.cs:11`. `Views/ContratoVentaCredito/Preparar.cshtml:23` usa `"update"`.
16. **Detalles menores:**
    - `puedeVerDocumentos` se declara y no se usa (`Index_tw.cshtml:12`).
    - Los tipos de documento están hardcodeados en `cliente-details.js:5-14` y `Details_tw.cshtml:1459-1464`.
    - El chip BCRA dice "Usando última consulta válida" en la vista y "Usando ultima consulta valida" en `cliente-details.js:202`.
    - `cliente-referencias.js` implementa su propio focus trap; los demás modales de la ficha usan la capa compartida.
    - `cliente-garante.js:70`, `:74` usa `alert()` nativo.
    - El prefijo `modal-cliente-{ClienteId}` del legajo se parece al `#modal-cliente` del drawer.
17. **No hay vistas ni scripts huérfanos por nombre.** `Views/Cliente/` solo tiene los 10 archivos listados, y cada `wwwroot/js/cliente-*.js` lo carga al menos una vista.

### 6. Pruebas que fijan contratos

#### Playwright

| Archivo | Qué fija |
|---|---|
| `e2e/cliente-wizard-nuevo.spec.js` (519) | `[data-cliente-modal-open="create"/|"edit"]`, `#modal-cliente`, `#cliente-modal-form`, `#cliente-wizard-prev/next/submit`, `#modal-cliente-cancel-bottom`, `[data-cliente-tab="t-*"]`, `#t-refs`, `#form-tabs`, `data-step-state`, `[data-wizard-progress]`, `[data-wizard-compact*]`, `#pv-avatar/name/doc/contact/contact-phone/contact-email`, `#f-civil`, ids de campos, `#cliente-modal-error-list`, `#confirmModal*`, `#erp-columna > header` inerte (`:346`, `:399`), ruta `**/Cliente/CreateAjax` (`:332`); también visita las páginas Create y Edit (`:404-429`) |
| `e2e/cliente-details-tabs.spec.js` (154) | Nombres de solapas (Resumen, Crédito, Documentación, Datos; sin Historial), `#panel-*`, hashes `#credito`, `#historial`, `#no-existe`, textos "Zona sensible", "Últimos créditos del cliente", "Datos personales" |
| `e2e/cliente-form-validacion.spec.js` (90) | Páginas Create y Edit, `#clienteForm`, `#form-tabs`, botón "Crear cliente", mensaje "El número de documento es requerido" |
| `e2e/cliente-referencias-credito.spec.js` (415) | `/Cliente/Details/{id}#referencias-card`, `#tab-datos`, `#panel-datos`, `[data-ref-agregar/|verificar/|baja]`, `#refNombre`, `#refTelefono`, `#refRelacion`, `#refGuardar`, `#refError`, `#refVerifEstado`, `#refVerifObs`, `#refVerifGuardar`, `#refBajaConfirmar`, `[data-referencia-id]`, `[data-referencia-estado="2"]`, `#referencias-resumen`; etiquetas del alta en página |
| `e2e/cliente-aptitud-punitorio.spec.js` (353) | Textos "Punitorio aplicado pendiente", "Capital en mora", "Estado de aptitud", "No apto"; botón "Recalcular aptitud"; `[data-cliente-tab="credito"]`, `#panel-credito` |
| `e2e-smoke/smoke-readonly.spec.js:63-64` | Título "Gestión de Clientes", encabezado "Listado de clientes", solapa "Resumen" |
| `e2e-js/glob03b-cliente.spec.js` (338) | `#modal-cliente-close`, `#cliente-modal-validation`, `#cliente-modal-error-list`, `data-cliente-wizard`, `[data-garante-remover]`, rutas `/Cliente/ModalCreate`, `/Cliente/ModalEdit/5`, `/Cliente/RemoverGarante`; el regex también captó `/Cliente/Guardar` (contexto sin verificar) |
| `e2e-js/com-xss-render.spec.js:170-235` | `#garanteModal`, `#garanteBuscador`, `#garanteResultados`, `[data-garante-candidato]`, `#garanteSelNombre`, `#garanteSelInfo`, `#garanteConfirmar`, `/Cliente/BuscarPosiblesGarantes` |
| `e2e-js/documento-cliente-modales.spec.js` (380) | `#rejectDocModal` y sus botones, `#rejectDocMotivo(Error)`, `data-cliente-reject-form`, `#modal-upload-clienteId`, `#modal-upload-tipoDocumento`, `#modal-archivoInput`, `#btn-submit-upload-modal`, `data-documento-*`; en `:270` lee el Razor de la ficha y fija que `#rejectDocModal` esté antes de `#uploadDocModal` |
| `e2e-js/documento-cliente-preview.spec.js` (135) | `#doc-preview-modal`, `data-documento-vista-previa`, rutas VistaPrevia y Descargar |
| `e2e-js/telefono-cliente.spec.js` (184) | `#CodigoArea`, `#Telefono`, `data-val-codigoarea`, `data-val-telefonocliente`, `data-area-pendiente` |
| `e2e-js/localidad-buscador.spec.js` (250) | `data-localidad`, `data-localidad-provincia`, roles combobox/listbox, texto "No está en la lista oficial. Podés dejarla así." |
| `scripts/qa/csp-roles/escenarios/proveedor-cliente.js:123-127` | `[data-cliente-open-limites]`, `/Cliente/LimitesPorPuntajePartial`, `#limitesModal #formLimites`, cierre con Escape |

No encontré ningún spec Playwright que fije filtros, tabla, menú de fila ni barra de marcados del listado: el grep de `cliente-filter-form`, `data-cliente-row-menu`, `clientes-body`, `clientes-cards`, `result-count` y `empty-state` en `e2e*/` y `scripts/` no dio resultados. `e2e-js/validacion-cliente.spec.js` trata de validación del lado del navegador en general, no del módulo.

#### TheBuryProyect.Tests

**Leen el fuente Razor, JS o CSS:**
- `Unit/ClienteWizardUiContractTests.cs` (378): lee `_ClienteFormPartial`, `_ClienteFormCampos`, `Create_tw`, `Edit_tw`, `Details_tw` y `cliente-modal.js`. Fija cadenas exactas, por ejemplo `var isWizard = !isEdit;`, `id="cliente-wizard-prev" class="btn btn-ghost hidden"`, `data-cliente-tab="t-refs" hidden>`, el arreglo `wizardStepIds`, y nombres de funciones (`initWizard`, `goTo`, `isConyugeApplicable`, `stepAfter`, `updateClientSummary`, `updatePreview`).
- `Unit/ClienteDetailsTabsUiContractTests.cs` (331): exactamente 4 solapas y 4 paneles; cadenas completas de `id`/`class`/`role`/`aria` de `tab-resumen` y `panel-*`; KPIs y `apt-card` antes de las solapas; contenido obligatorio de cada panel; ids de los modales globales; `aria-label` de los botones de documentos. En el JS: `initClienteTabs`, `history.replaceState` y ausencia de `pushState`. En el CSS: `.shell.cliente-details .tab-btn` y `.tabs-scroll`.
- `Unit/ClienteDetailsBcraUiContractTests.cs` (107): las 5 etiquetas del chip, `#bcra-chip`, `#bcra-chip-icon`, `#bcra-chip-label`, `#bcra-aviso`, y los campos JSON de `ActualizarBcra`.
- `Unit/ClienteDetailsMoraPunitorioUiContractTests.cs` (79): `<dt>Capital en mora</dt>` y el bloque de punitorio con `alert alert-warn` y `kv-row`.
- `Unit/ClienteDetailsResumenEjecutivoUiContractTests.cs` (98): `class="shell cliente-details"`, `Take(5)`, "Ver todos (@totalCreditos)", chip "Faltante", `>Dar de baja cliente</a>`.
- `Unit/ClienteReferenciaUiContractTests.cs` (102) y `Unit/ReferenciasCreditoUiContractTests.cs` (119): referencias dentro del panel Datos, `id="{modal}" class="overlay hidden" role="dialog" aria-modal="true"`, `#referencias-resumen`, `#referencias-card`, `data-referencia-estado`, `function actualizarResumen()`.
- `Unit/AccesibilidadEstructuraContractTests.cs:47`, `:54`; `Unit/LandmarksNombreUnicoContractTests.cs:69`, `:90` (`cliente-list-title`); `Unit/ListadosDolaresUiContractTests.cs:49-50` (`data-monto-adeudado-usd` en `Edit_tw` y `Delete_tw`); `Unit/OperacionUiAccesibilidadContractTests.cs:113`.

**Fijan el HTML renderizado o los contratos HTTP:**
- `Integration/ClientesMarcadosHttpTests.cs:231-246`: `data-cliente-marca`, `data-cliente-marcados-accion="desactivar|baja"`, `formaction="/Planillas/ExportarMarcados?entidad=Cliente&amp;formato=Csv"`, `cliente-marcados-form`, según permisos.
- `Integration/DocumentosPorRolHttpTests.cs:128`: `id="tab-documentacion"`, `id="panel-documentacion"`, `id="uploadDocModal"`, `id="rejectDocModal"`.
- `Integration/ConfiguracionCreditoLimitesPermisoHttpTests.cs:172` (LimitesPorPuntajeGuardar) y `Integration/ClienteCamposValidacionHttpTests.cs:404-444`.
- Por nombre, sin leer: `ClienteAjaxErroresPorCampoHttpTests`, `ClienteConfiguracionCreditoPermisoTests`, `ClienteEditValoresHistoricosCreditoHttpTests`, `ClienteReferenciaPermisoHttpTests`, `ReferenciasCreditoHttpTests`, `PermisosDocumentalesHttpTests`, `DocumentoClienteRevisionHttpTests`, `DocumentoClienteVistaPreviaHttpTests`, `DocumentoClienteReemplazoPermisosHttpTests`, `ActualizacionDatosClienteTests`, `ClienteDetailsTest`, `MoraClientesFichaHttpTests`, `Unit/ClientesEliminarSoloAdminTests`, `Unit/DocumentoClienteIndexAgrupadoTests`, `Unit/MoraClientesFichaUiContractTests`.
- `Unit/AccionesMutantesTodosLosControllersContractTests.cs:46` declara `PlanillasController.ExportarMarcados` como excepción ("POST de lectura").

#### `scripts/qa/seguridad/inventario-acciones-mutantes.json`

| Controlador | Entradas (línea del `id`) |
|---|---|
| Cliente (16) | ActualizarBcra 1194, AsignarGarante 1215, AsignarLimiteCredito 1236, AsignarNivelCreditoManual 1272, CambiarActividadMarcados 1308, Create 1344, CreateAjax 1370, Delete 1391, Edit 1417, EditAjax 1448, EliminarMarcados 1469, LimitesPorPuntajeGuardar 1500, LimpiarNivelCreditoManual 1521, RecalcularAptitud 1552, RecalcularPuntaje 1578, RemoverGarante 1604 |
| ClienteDatosContractuales | Guardar 1625 |
| ClienteReferencia | Baja 1645, Crear 1676, Editar 1702, Verificar 1733 |
| ConfiguracionCliente | Index 1764 |
| DocumentoCliente | Delete 4079, Rechazar 4105, RechazarBatch 4136, Upload 4157, Verificar 4188, VerificarBatch 4219, VerificarTodos 4240 |
| Planillas (clientes) | Aplicar 6812, AplicarAlta 6835, Descartar 6933, DescartarAlta 6956, Deshacer 7054, DeshacerAlta 7077, ExportarMarcados 7150, Subir 7183 |
| CalidadDatos | ActualizarLocalidades 532, Aplicar 553, Corregir 579, CorregirLocalidades 610, Descartar 631, Revisar 657 |

La entrada de AsignarLimiteCredito registra los permisos `clientes.managecreditlimits` y `clientes.view` (`:1241-1244`).

### 7. Dónde termina la responsabilidad del módulo

- **Navegación vs permisos.** El módulo de navegación "clientes" agrupa Cliente, ClienteReferencia, Credito, Mora y DocumentoCliente (`Helpers/NavegacionModulos.cs:81-96`). Solo Cliente, ClienteReferencia, ClienteDatosContractuales y DocumentoCliente usan permisos `clientes.*`. Crédito usa `creditos.*`; Mora usa `mora.*` y `cobranzas.viewarrears` (`MoraController.cs:16`, `:41`).
- **Ventas.**
  - Clientes solo muestra ventas pendientes de autorización y enlaza a `Venta/Autorizar` y `Venta/Details` (`Details_tw.cshtml:473`, `:477`).
  - Ventas tiene buscadores propios (`VentaApiController.cs:59`, `CotizacionController.cs:189`) y no crea clientes.
  - Lo que Ventas toma de Clientes: los dos diálogos compartidos, la subida de documentos y los enlaces a la ficha generados en `Services/ValidacionVentaService.cs`.
- **Crédito.**
  - Clientes es dueño de puntaje manual, límites por puntaje, garante, referencias, scoring y aptitud (lectura y recálculo).
  - El listado y el detalle de créditos son de `CreditoController`; Clientes solo enlaza.
  - Los límites por puntaje también se editan desde Configuración (§5.6).
- **Mora.** `Mora/FichaCliente` es una ficha separada con su propio CSS (`wwwroot/css/mora-clientes.css`) y enlaza a la ficha de Clientes (`Views/Mora/FichaCliente.cshtml:92`). La ficha de Clientes muestra importes de mora y punitorio, pero no enlaza a Mora.
- **Documentos.** El legajo (`DocumentoCliente`, permisos `clientes.*docs`) está dentro del módulo. Las plantillas y contratos (`Documento`, `DocumentosConfig`) son otro módulo; el detalle de documento reutiliza `documentos-module.css` y `documentos-preview.js` (`Views/DocumentoCliente/Details_tw.cshtml:44`, `:339`).
- **Configuración.** `ConfiguracionCliente` (permisos `configuracion.*`) pertenece a Configuración (`Views/Shared/_Layout.cshtml:351`). Su único efecto en Clientes es el aviso "Actualizar datos". La ficha no enlaza a esa pantalla. La carpeta `Views/ConfiguracionCliente/` aloja además parciales comunes de Configuración.
- **Planillas.** `PlanillasController` es genérico, con `[Authorize]` y sin permiso de clase; los permisos por entidad se calculan en `Services/Planillas/PlanillasUi.cs:76-225`. `ExportarMarcados` (`:112`) solo admite la entidad Cliente.
- **Calidad de datos.** `CalidadDatosController` (permisos `calidaddatos.*`) es externo. Clientes muestra el aviso; Calidad de datos devuelve al usuario a la página `/Cliente/Edit/{id}?returnUrl`, no al drawer.

---

## Parte 2. Clientes: procesos de negocio y permisos (agente 2)

Lectura directa (Grep/Glob/Read) sobre el repositorio, main `37ec6c1c`, sin modificar nada. Todo es hecho verificado en código salvo lo marcado **(inferencia)**.

No revisé: columnas de la planilla de clientes dentro de `PlanillaService`, vistas de Calidad de datos, `NavegacionModulos`, `RolMetadataDefaults`, tests/E2E, ni si hay un interceptor genérico de auditoría en EF.

### 1. Qué hace el usuario

#### 1.1 Alta
- **Tres caminos:**
  - **Drawer con asistente** desde el listado: botón en `Views/Cliente/Index_tw.cshtml:259-265`, carga `/Cliente/ModalCreate` (`wwwroot/js/cliente-modal.js:748`) y guarda por `CreateAjax` (`Controllers/ClienteController.cs:418-443`). Al guardar recarga el listado; no abre la ficha.
  - **Página completa** `Cliente/Create` (mismo controlador, l.276-323). El único enlace que encontré es el acceso rápido del Dashboard (`Views/Dashboard/Index.cshtml:45`). Al guardar redirige a la ficha (l.306).
  - **Planilla** (ver 1.12).
- **No hay alta desde Venta ni Cotizador.** El buscador de venta muestra "No encontramos ese cliente." sin opción de crear (`wwwroot/js/venta-create.js:786-790`). `_ClienteModal` solo se incluye en el listado (`Index_tw.cshtml:1298`).
- **Pasos del asistente** (`cliente-modal.js`): Personales, Cónyuge, Contacto, Laboral, Crédito/Observaciones.
  - Salta Cónyuge si el estado civil es Soltero/a, Divorciado/a o Viudo/a.
  - Por paso solo valida `data-val-required`, código de área y teléfono.
- **Obligatorios** (`ViewModels/ClienteViewModel.cs`): tipo y número de documento, apellido, nombre, domicilio (l.180) y condición IVA (l.236). El teléfono es opcional (l.164-166; `wwwroot/js/telefono-cliente.js:4-6`).
- **Validaciones de servidor** (`Services/ClienteService.cs:60-206`):
  - Tipo y número repetidos bloquean el guardado.
  - Mismo CUIL bloquea.
  - Mismo número de persona solo marca "posible duplicado".
- **Lo que el sistema ya pone solo:**
  - Condición IVA por defecto de la empresa (`ClienteController.cs:282, 402`; `ClienteService.cs:488-495`).
  - `Activo = true` (`ClienteViewModel.cs:231`).
  - `NivelRiesgo = AprobadoCondicional` (`ClienteViewModel.cs:224`; `ClienteController.cs:266-267`).
  - `PuntajeCliente = 0` y reinicio de BCRA/scoring (`ClienteService.cs:192, 247`).
- **Lo que podría precargar:**
  - El centro del CUIL sale del documento (`Helpers/CuilHelper.cs:26-40`).
  - `CuilesDePersona` ya calcula el verificador válido de cada prefijo (l.93-104); hoy el usuario tipea prefijo y verificador **(inferencia: es precargable)**.
  - Elegir una localidad oficial completa la provincia (`wwwroot/js/localidad-buscador.js:1-2`).

#### 1.2 Edición
- **Drawer** (pestañas libres): `Index_tw.cshtml:783, 1017`, luego `/Cliente/ModalEdit/{id}` (`cliente-modal.js:751`) y `EditAjax` (`ClienteController.cs:445-471`).
- **Página `Edit`** (`ClienteController.cs:325-391`), con cinco entradas externas:
  - Ficha, "Editar perfil" (`Views/Cliente/Details_tw.cshtml:307-310`).
  - Calidad de datos (`Helpers/CalidadDatosUi.cs:149`, con `returnUrl`).
  - Aviso periódico de actualización (`wwwroot/js/cliente-actualizar-datos.js:41`; en Venta abre pestaña nueva, l.42-45).
  - `Views/Credito/ConfigurarVenta_tw.cshtml:52`.
  - `Views/ContratoVentaCredito/Preparar.cshtml:100`.
- Drawer y página comparten `Views/Cliente/_ClienteFormCampos.cshtml`.
- Los parámetros de crédito solo se muestran y guardan con `clientes.configurecredit` (l.413-454; `ClienteService.cs:338-352`).
- El checkbox "Cliente activo" va en la última pestaña (l.455-466) y se persiste con el resto (`ClienteService.cs:355`).

#### 1.3 Ficha
- `Details` solo exige `clientes.view` (`ClienteController.cs:160-180`). Pestañas: Resumen, Crédito, Documentación (solo con `viewdocs`) y Datos.
- Al abrirla consulta BCRA (l.1051) y evalúa la aptitud sin guardar (l.1061).
- El aviso de actualizar datos solo aparece a quien puede editar (l.974-994).

#### 1.4 Búsqueda
- Texto con autosubmit; filtros por estado, riesgo, tipo de documento y tamaño de página (hasta 100).
- Busca por nombre, apellido, documento, email, teléfonos y CUIL (`ClienteService.cs:594-670`).

#### 1.5 Marcar varios y acciones masivas
- Las marcas viven en `sessionStorage` (`wwwroot/js/cliente-index.js`).
- Barra de acciones en `Index_tw.cshtml:1083-1149`: exportar Excel/CSV, desactivar, reactivar, quitar marcas, dar de baja.
- Tope de 500 para desactivar, reactivar y dar de baja (`Helpers/IdsMarcados.cs:10`; `ClienteController.cs:552, 595`; `cliente-index.js:200`).
- Exportar marcados admite hasta 5.000 (`Controllers/PlanillasController.cs:122`; `Services/Planillas/PlanillaService.cs:35`).

#### 1.6 Desactivar, reactivar, dar de baja
- **Desactivar/reactivar**: masivo (`ClienteController.cs:546-586`) o con el checkbox del formulario. No hay ninguna regla (`ClienteService.cs:470-486`).
- **Dar de baja** (`IsDeleted`):
  - Página de confirmación con checkbox (`Views/Cliente/Delete_tw.cshtml:117`).
  - Se bloquea si hay créditos no cerrados o cuotas impagas (`ClienteService.cs:498-526`).
  - Es irreversible desde la interfaz ("Hoy el sistema no ofrece reactivarlo", `Delete_tw.cshtml:45`).

#### 1.7 Documentos
- **Cuatro lugares de carga:**
  - Modal de la ficha (`Details_tw.cshtml:1433-1501`).
  - Modal de `Views/DocumentoCliente/Index_tw.cshtml:629`.
  - Página `Upload_tw`.
  - Wizard de venta (`venta-create.js:3155-3209`).
- **Requisitos:** tipo y archivo obligatorios; vencimiento y observaciones opcionales; 5 MB.
- **Requeridos para crédito:** DNI, recibo de sueldo y servicio, verificados (`Helpers/DropdownConstants.cs:26-31`; `Services/DocumentoClienteService.cs:249-251`). Es configurable (`Services/ClienteAptitudService.cs:509-518`).
- Un garante válido cubre el recibo de sueldo (`ClienteAptitudService.cs:459-462`).
- Al subir desde una fila faltante el tipo ya viene elegido (`wwwroot/js/cliente-details.js:83-89`).

#### 1.8 Garante
- Busca con 2 o más caracteres y asigna con observación de hasta 500.
- Reglas en `Services/GaranteService.cs:29-69`:
  - No puede ser el mismo cliente.
  - Debe estar activo y tener compras.
  - Puntaje efectivo de 4 o más.
  - Máximo 3 garantías activas.
- Reemplazar da de baja al anterior (l.97-105). Quitar lleva motivo opcional (`ClienteController.cs:1294`).
- La búsqueda ya devuelve puntaje, actividad, compras y garantías de cada candidato (l.307-325).

#### 1.9 Referencias
- Alta, edición, verificación y baja desde la ficha (`Services/ClienteReferenciaService.cs`).
- Nombre, teléfono y tipo son obligatorios; el teléfono lleva 7 a 14 dígitos (l.205-224).
- El teléfono no puede coincidir con los del cliente, su laboral o su cónyuge (l.231-240), ni repetirse dentro del mismo tipo (l.242-248).
- Cambiar teléfono o tipo devuelve la referencia a Pendiente (l.82-92).

#### 1.10 Datos contractuales
- Modal "Completar datos del cliente" (`Views/Shared/_CompletarDatosClienteModal.cshtml`), incluido en Venta Create/Edit, Cotización Index y ConfigurarVenta.
- Siete campos obligatorios: nombre, apellido, tipo y número de documento, domicilio, localidad, teléfono (`Services/ClienteDatosContractualesService.cs:15-24`).
- El servidor devuelve cuáles faltan (l.57-64).
- Un documento ya cargado no se cambia desde ahí (l.89-97).

#### 1.11 Crédito
- **Límites por puntaje**: modal con puntajes 0 a 5. Deben ser enteros, no negativos, exactamente 0..5 y no decrecientes (`Services/CreditoDisponibleService.cs:292-321`).
- **Puntaje manual**: 0 a 5 con motivo obligatorio; quitarlo también exige motivo (`ClienteController.cs:781-859`).
- **Recalcular aptitud y recalcular scoring**: `ClienteController.cs:864-911`.
- **Actualizar BCRA**: l.913-964.

#### 1.12 Importar y exportar
- Menú en el listado (`ViewComponents/PlanillasMenuViewComponent.cs`).
- Exportar lo filtrado: hasta 50.000 en lista de consulta, 5.000 en planilla (`PlanillasController.cs:77-103, 161-199`).
- Importar: subir, vista previa, aplicar todo o nada una sola vez, deshacer (l.202-359). Las filas con error se descargan para corregir (l.245-268).

### 2. Permisos

Los controladores piden `clientes.edit` y el seeder siembra `clientes.update`; son equivalentes por alias. SuperAdmin pasa siempre. Roles según `Data/Seeds/RolesPermisosSeeder.cs:553-717`.

| Permiso | Dónde se exige | Roles |
|---|---|---|
| `clientes.view` | Clase de `ClienteController.cs:20-22`; `ClienteReferenciaController` (clase); `ClienteDatosContractualesController.cs:27-36` | SuperAdmin, Administrador, Gerente, Vendedor, Cajero, Contador |
| `clientes.create` | `ClienteController.cs:276, 287, 420`; botón `Index_tw.cshtml:259-265`; Dashboard l.45 | SuperAdmin, Administrador, Gerente, Vendedor |
| `clientes.edit` | Edit/EditAjax; `CambiarActividadMarcados` (l.546); `RecalcularAptitud` (l.864); `RecalcularPuntaje` (l.889); garante (l.1260, 1286); referencias (`ClienteReferenciaController.cs:38-94`); `ClienteDatosContractualesController.cs:38-55` | Los mismos cuatro |
| `clientes.delete` | `ClienteController.cs:488-538, 588-645`, más rol fijo (`Helpers/PermissionHelper.cs:23-26`) | SuperAdmin, Administrador (Gerente excluido, seeder l.604) |
| `clientes.viewdocs` | Clase de `Controllers/DocumentoClienteController.cs:18` | SuperAdmin, Administrador, Gerente, Vendedor |
| `clientes.uploaddocs` | `DocumentoClienteController.cs:148, 213` | Los mismos cuatro |
| `clientes.verifydocs` | l.416-442, 478-502, 643 | Por equivalencia con `update`, salvo Vendedor en instalación nueva (seeder l.741-753): SuperAdmin, Administrador, Gerente |
| `clientes.rejectdocs` | l.444-476, 710 | Ídem |
| `clientes.deletedocs` | l.572-604; reemplazar exige subir y eliminar (l.40-41) | Ídem |
| `clientes.export` | `Services/Planillas/PlanillasUi.cs:80-85`; `PlanillasController.cs:77, 112, 161` | SuperAdmin, Administrador, Gerente |
| `clientes.importar` | `PlanillasUi`; `PlanillasController.cs:206-222` | SuperAdmin, Administrador (Gerente excluido, l.606) |
| `clientes.managecreditlimits` | `ClienteController.cs:703, 738, 781, 822` | SuperAdmin, Administrador, Gerente |
| `clientes.configurecredit` | `ClienteController.cs:187`; `_ClienteFormCampos.cshtml:413-454` | Ídem |
| `clientes.consultbcra` | `ClienteController.cs:913`; `Details_tw.cshtml:710` | Ídem |
| `creditos.view` | Solo los enlaces de la ficha (`Details_tw.cshtml:973-975, 1003-1005`) | Todos los que ven clientes |
| `ventas.view` | Buscador de clientes de venta (`Controllers/VentaApiController.cs:17-18, 59`) | No pide `clientes.view` |
| `cotizaciones.view` | `Controllers/CotizacionController.cs:12, 189`; aptitud en `CotizacionApiController.cs:73` | No pide `clientes.view` |
| `cobranzas.viewarrears` + `mora.view` | `Controllers/MoraController.cs:16, 139-140` (ficha de mora) | Cajero y Contador tienen ambos |
| `calidaddatos.view` | Aviso del listado (`ViewComponents/CalidadDatosAvisoViewComponent.cs:34`); `CalidadDatosController.cs:20` | SuperAdmin, Administrador (no está en los módulos de Gerente, l.584-593) |
| `configuracion.recalcularscoringglobal` | `Controllers/MantenimientoController.cs:16` | Solo SuperAdmin (l.571) |

Ninguna acción de las pantallas de Clientes exige `documentos.*`.

#### Asimetrías
1. **`ModalCreate` y `ModalEdit` no tienen permiso propio** (`ClienteController.cs:397-416`). Con solo `clientes.view`, `/Cliente/ModalEdit/{id}` devuelve el formulario con sueldo, datos del cónyuge y observaciones, que la ficha no muestra. El botón sí está condicionado (`Index_tw.cshtml:783`), así que hace falta escribir la URL.
2. **"Límites por puntaje" visible sin permiso**: botón sin condición (`Index_tw.cshtml:270-273`, `Details_tw.cshtml:782`) y GET solo con `view` (`ClienteController.cs:684-698`); abre en solo lectura.
3. **Datos crediticios con el permiso más débil**: la ficha muestra a Cajero y Contador cupo, aptitud, BCRA, scoring, historial de puntaje y tabla de créditos; `creditos.view` solo condiciona los enlaces.
4. **Formulario de puntaje manual en el DOM de todos** (`Details_tw.cshtml:1315-1403`); el servidor sí lo protege.
5. **`consultbcra` solo gobierna el refresco forzado**: abrir la ficha ya consulta BCRA (l.1051) y "Recalcular aptitud" también, con `clientes.edit`.
6. **`BuscarPosiblesGarantes`** devuelve puntaje, compras y garantías de otros clientes con `clientes.view` (l.1230-1254).
7. **La baja exige permiso y además rol fijo**: un rol propio con `clientes.delete` recibe Forbid.
8. **Vendedor sube pero no verifica, rechaza ni reemplaza.** La aptitud exige documentos verificados, así que una venta a crédito depende de Gerente o Administrador. El comentario del seeder en l.637-638 dice lo contrario y está desactualizado.
9. **Aviso de datos por completar**: en el listado solo lo ven SuperAdmin y Administrador; en la edición lo ve cualquiera que edite (l.26-32 del ViewComponent).

### 3. Estados y transiciones

| Estado | Qué lo cambia | Restricciones | Qué ve el usuario |
|---|---|---|---|
| Activo / Inactivo | Checkbox del formulario (`ClienteService.cs:355`); acción masiva (l.470-486) | Ninguna para desactivar | El listado oculta inactivos por defecto. Un inactivo no aparece en los buscadores de venta y cotización (`soloActivos: true`), no inicia venta, cotización ni crédito (`Services/CalidadDatos/RestriccionesOperativas.cs:16-29`) y no puede ser garante. Cobros y consultas siguen |
| Baja lógica | `DeleteAsync` (`ClienteService.cs:415-466`) | Sin créditos abiertos ni cuotas impagas; rol Administrador o SuperAdmin | Desaparece de todo; no hay reactivación |
| Aptitud (NoEvaluado, Apto, RequiereAutorizacion, NoApto) | Se persiste con "Recalcular aptitud" y tras tocar límite o puntaje manual (`ClienteController.cs:763, 810, 849, 874`) | Reglas en `ClienteAptitudService.cs:199-325` | El listado lee el valor persistido y solo muestra NoApto o RequiereAutorizacion (`Index_tw.cshtml:64-67`). La ficha lo calcula en vivo |
| `NivelRiesgo` (1 a 5) | Solo `UpdateAsync` con `configurecredit` (`ClienteService.cs:347-351`), desde un campo oculto | Sin control visible | Columna y filtro "Riesgo" del listado; lateral de edición |
| `PuntajeCliente` (0 a 5) | Scoring automático: "Recalcular scoring" (`clientes.edit`) o recálculo global | Fórmula en 4.9 | "Scoring de comportamiento" en la ficha; fija el límite |
| Puntaje manual (0 a 5) | Asignar o limpiar, con motivo | `managecreditlimits` | Fuente "manual" en la ficha |
| Documento | Pendiente a Verificado o Rechazado; Verificado a Rechazado; Rechazado a Verificado (`DocumentoClienteService.cs:55-56`). Verificado a Vencido por tarea automática (l.655-678) | Un vencido solo se reemplaza | Chips y acciones por permiso |
| Referencia | Pendiente, Verificada, No localizada, Rechazada | `RowVersion` obligatorio | Chips en la ficha |
| Posible duplicado | Se calcula al vuelo (`ClienteService.cs:111-164`) y como regla de Calidad de datos | No bloquea | Insignia en listado y alerta en ficha (`Details_tw.cshtml:390-400`). No encontré acción para descartarlo ni fusionar |
| Datos por completar | Reglas `CLI-*` (`Services/CalidadDatos/CatalogoReglasCalidad.cs:34-80`) | Bloqueantes: domicilio "SIN DOMICILIO" e IVA pendiente (no se factura, `RestriccionesOperativas.cs:69-88`) | Aviso en listado y edición |
| Situación BCRA | Consulta al abrir la ficha, forzada o en "Recalcular aptitud" | Caché 7 días, espera de 1 h tras error, tope de 6 s | Panel BCRA |

Aclaraciones:
- El aviso periódico se guía por `FechaUltimaActualizacionDatos`, que se actualiza al crear, editar o completar datos contractuales (`ClienteDatosContractualesService.cs:164-165`).
- El recálculo global de scoring excluye a los inactivos.
- Ante un error de BCRA se conserva el último éxito (`Services/SituacionCrediticiaBcraService.cs:258-267`).

### 4. Reglas de negocio que un rediseño no debe tocar

1. **Tipos de documento** (`Helpers/TiposDocumentoIdentidad.cs:76-87`):
   - DNI 7 u 8 dígitos; LE y LC 1 a 8.
   - CI hasta 20 alfanuméricos; pasaporte y extranjero 3 a 20.
   - CUIT y CUIL 11 con verificador; CDI 11.
   - Se guarda normalizado y sin ceros adelante (l.108-142).
2. **CUIL** según el tipo:
   - Por partes para DNI, LE y LC.
   - El mismo número para CUIT, CUIL y CDI.
   - Libre de 11 dígitos para el resto (`ClienteViewModel.cs:49-114, 334-405`).
   - Prefijo y verificador vacíos se guardan como 0 y ese valor no cuenta como CUIL cargado (`CuilHelper.cs:69-77`).
   - Sin CUIL no hay consulta BCRA y la aptitud se bloquea.
   - Dos guardados con el mismo CUIL se serializan.
3. **Teléfonos**: área y número en campos separados; "000" es área pendiente (`Helpers/ValoresProvisionales.cs:17-30`). El formato (área 2 a 4, número 6 a 10) solo se controla en el navegador y sobre lo que se cambia, para no frenar datos históricos (`ClienteViewModel.cs:157-166`; `telefono-cliente.js:42-45`).
4. **Localidades**: el buscador sugiere de la lista oficial, pero se puede dejar otra (`localidad-buscador.js:1-2`). La provincia sale de la lista oficial. Las desviaciones las marca Calidad de datos.
5. **Cónyuge**: todo opcional (`ClienteViewModel.cs:135-155`); su teléfono interviene en la validación de referencias.
6. **Garantes**: las reglas de 1.8, con puntaje efectivo (manual si existe).
7. **Límite de crédito** (`CreditoDisponibleService.cs:133-191`), en este orden:
   - Puntaje manual, que toma el límite de ese puntaje.
   - Configuración propia del cliente: preset, override absoluto o excepción con vigencia.
   - Puntaje automático, donde solo ahí pueden subirlo `LimiteCredito` o `MontoMaximoPersonalizado`.

   Disponible es límite menos saldo vigente; los créditos en dólares se valúan a la cotización del día (l.44-67). El snapshot de la venta usa la misma función (l.128-132).
8. **Límites por puntaje**: las validaciones de 1.11.
9. **Scoring** (`Models/Entities/ConfiguracionScoringCliente.cs`): base 0; antigüedad de 12 meses o más suma 1; actividad en 6 meses suma 1; pago en término suma 2 y con atraso resta 2; sueldo apagado por defecto. Se acota a 0..5.
10. **Aptitud** (`ClienteAptitudService.cs:199-325`):
    - Documentación incompleta, falta de cupo o mora crítica dan NoApto.
    - Mora menor, punitorio pendiente, BCRA 2 o referencias insuficientes dan RequiereAutorizacion.
    - BCRA 3 o más da NoApto, salvo cliente antiguo buen pagador (l.189-197).
    - Mínimo de referencias: 0 a 10, por defecto 1 (`Models/Entities/ConfiguracionCredito.cs:203-213`).
11. **Tope de 500** en acciones masivas, en servidor y en JS.
12. **Concurrencia**:
    - `RowVersion` obligatorio al tocar la configuración de crédito (`ClienteService.cs:261-262`) y en referencias.
    - La baja corre en transacción con bloqueos (`Services/ClienteConcurrencia.cs`).
    - Orden de bloqueo: Crédito, Cliente, Venta.
13. **Idempotencia**: no hay claves de idempotencia en el módulo. Lo que protege es la unicidad de documento y CUIL, la planilla que se aplica una sola vez y las masivas que avisan "No cambió nada" (`ClienteController.cs:569`).
14. **Auditoría**:
    - Eventos explícitos solo en desactivar/reactivar y baja masiva (`ClienteController.cs:577, 642`), revisión de documentos (`DocumentoClienteService.cs:76`) y exportaciones (`PlanillasController.cs:101, 145, 195`).
    - El puntaje manual deja historial.
    - Alta, edición, baja individual, garante, referencias y límites dejan log y usuario, sin evento.
15. **Documentos**: firma real del archivo (`Helpers/DocumentoValidationHelper.cs:156-172`); reemplazar da de baja el anterior y borra su archivo; rechazar exige motivo de hasta 500.

### 5. Riesgos de simplificación

- **Fusionar páginas con el drawer:**
  - La página `Edit` recibe cinco entradas externas con `returnUrl`; desde Venta se abre en pestaña nueva para no perder el carrito.
  - El drawer solo existe en el listado, no maneja `returnUrl` y al guardar recarga la lista.
  - La página `Create` es el destino del Dashboard y termina en la ficha.
  - El drawer no tiene permiso propio en sus GET; las páginas sí.
- **Formulario compartido**: los campos ocultos de edición (`Views/Cliente/_ClienteFormPartial.cshtml:59-70`; `Views/Cliente/Edit_tw.cshtml:52`) deben seguir viajando. Sin `RowVersion` falla el guardado con configuración de crédito; `NivelRiesgo` se pisa con lo que llegue.
- **Ocultar campos:**
  - Teléfono, localidad, domicilio y documento los exige el contrato de crédito.
  - Condición IVA y domicilio real los exige la facturación.
  - Domicilio, localidad, provincia y código postal precargan el envío en venta (`VentaApiController.cs:92-96`).
  - Sueldo es un factor de scoring activable.
  - Los teléfonos laboral y del cónyuge validan referencias.
  - El CUIL habilita BCRA.
  - "Cliente activo" es el único interruptor individual del estado activo/inactivo.
- **Mover acciones de la ficha:**
  - Venta enlaza a `Details#referencias-card` (`Views/Venta/_VentaAutorizarRazones.cshtml:17`).
  - `Details` acepta `tab` (`ClienteController.cs:160`).
  - La carga de documentos vuelve con `returnToDetails` (`Details_tw.cshtml:1447-1448`).
  - `cliente-details.js` depende de ids fijos (l.52-62, 129-139).
  - "Dar de baja" solo está en la pestaña Datos (`Details_tw.cshtml:1298-1305`).
- **Ventas:**
  - Los buscadores solo devuelven activos.
  - La venta sube documentos por `DocumentoCliente/Upload` en JSON.
  - Con `ReturnToVentaId` el upload redirige a ConfigurarVenta (`DocumentoClienteController.cs:294-321`).
- **Crédito y Mora:**
  - La aptitud que ve la ficha es la misma que usan venta y cotizador (`Services/ValidacionVentaService.cs:150, 920`).
  - La ficha de mora enlaza a la ficha del cliente (`Views/Mora/FichaCliente.cshtml:92`); la inversa no existe.
- **Marcados**: clave de `sessionStorage`, estado activo/inactivo por id y tope de 500 están acoplados entre JS y servidor; exportar tiene otro tope.

### 6. Defectos funcionales existentes

1. **"Riesgo" es un dato sin mantenimiento.** Todo cliente nuevo nace en AprobadoCondicional, que el listado muestra como riesgo medio 60%. Ningún formulario tiene control para cambiarlo.
   - `ViewBag.NivelesRiesgo` se carga y ninguna vista lo usa (`ClienteController.cs:1141`).
   - `ActualizarPuntajeRiesgoAsync` no tiene llamadores (`ClienteService.cs:672`).
   - El listado ofrece columna y filtro sobre ese dato.
   - **(Inferencia)** Los valores distintos provienen de datos anteriores.
2. **`ModalEdit` y `ModalCreate` sin permiso de acción** (asimetría 1).
3. **Tres conceptos con nombres que chocan**: "Riesgo %" del listado (`NivelRiesgo` × 20), "Puntaje N/5" de la ficha (nivel de crédito efectivo) y "Scoring de comportamiento" (`PuntajeCliente`), más la aptitud.
4. **El drawer de edición rotula mal**: muestra el enum crudo de `NivelRiesgo` como "Aptitud" y `PuntajeRiesgo` como "Score" (`_ClienteFormPartial.cshtml:21-26, 45, 110-112`). La página ya lo corrigió (`Edit_tw.cshtml:8-15`).
5. **Texto que contradice la validación**: "Teléfono y domicilio (solapa Contacto) son obligatorios" (`Views/Cliente/Create_tw.cshtml:74`), pero el teléfono es opcional. El contrato de crédito sí lo exige, así que el pedido aparece recién en la venta.
6. **Referencias**: el modal dice "Dato informativo; no afecta el crédito." (`Details_tw.cshtml:1124`), contra la tarjeta (l.1274) y la regla de aptitud (`ClienteAptitudService.cs:310-318`).
7. **La ficha no muestra lo que el formulario pide**: laboral e ingresos, código postal, observaciones, documento, teléfono y sueldo del cónyuge, crédito personalizado. El aviso periódico pide revisar "ocupación e ingresos" (`cliente-actualizar-datos.js:38-39`), que solo se ven entrando a editar.
8. **Aptitud distinta en listado y ficha**: el listado usa lo persistido y la ficha calcula en vivo. Un cliente no evaluado no lleva insignia aunque la ficha lo muestre No apto. **(Inferencia)** El alcance depende de los datos.
9. **`AsignarLimiteCredito` no tiene interfaz** (`ClienteController.cs:738-779`). Escribe `Cliente.LimiteCredito` sin historial (`ClienteAptitudService.cs:1085-1108`) y ese campo solo cuenta si el cliente no tiene configuración ni puntaje manual.
10. **Endpoints sin llamador en vistas ni JS** (búsqueda literal): `VerificarTodos`, `VerificarBatch`, `RechazarBatch`, `GetDocumentosByCliente`, `GetDocumentosPartial`.
11. **Restos en el modelo y el formulario:**
    - Filtros `ConCreditosActivos` y `PuntajeMinimo` sin control (`ViewModels/ClienteFilterViewModel.cs:22-23`).
    - Panel "Referencias" muerto (`_ClienteFormCampos.cshtml:387-394`).
    - Cónyuge "Requerido si el cliente está casado o en pareja" (l.249) sin validación.
12. **Baja**:
    - El formulario envía `RowVersion` y el servidor lo ignora (`ClienteController.cs:517`).
    - "Desactivar/Reactivar" y "Dar de baja" usan vocabulario cercano para dos cosas distintas, una de ellas irreversible.
13. **Desactivar no valida nada**: se puede desactivar un cliente con créditos activos o deuda. No sé si es intencional.
14. **Formatos de archivo**: el servidor acepta `.doc` y `.docx` (`DocumentoValidationHelper.cs:7-10`), pero los tres formularios solo ofrecen PDF, JPG y PNG (`Details_tw.cshtml:1470-1474`; `Index_tw.cshtml:729` y `Upload_tw.cshtml:160` de DocumentoCliente).
15. **Enum crudo**: el filtro de estados de documentos usa los nombres del enum (`DocumentoClienteController.cs:610-622`).
16. **Textos sin tilde en la ficha**: "quedara" (l.1416), "Describi" (l.1422), "vacio" (l.1486), "anos" (l.1245), "Conyuge" (l.1247).
17. **Mensajes de aviso (latente)**: la ficha solo dibuja `Success` y `Error` (`Details_tw.cshtml:249-265`) y `_Layout.cshtml` no dibuja `TempData`. Hoy ningún flujo con interfaz llega a la ficha con `Warning` o `Info`.

---

## Parte 3. Créditos: inventario, procesos, permisos y reglas (agentes 1 y 2)

**Base analizada.** El HEAD real es `54e366f1`, no `37ec6c1c`: este es ancestro directo, un merge atrás. `git diff --stat 37ec6c1c HEAD` no toca ningún archivo de Créditos, así que el análisis vale para ambos. No modifiqué nada; solo queda sin trackear `docs/ux-ui/METODOLOGIA.MD`, que ya estaba así. No escribí archivo de plan: el informe es este mensaje.

**Prefijos de ruta** (todas absolutas):
- `V/` = `Views/Credito/`
- `C/` = `Controllers/`
- `S/` = `Services/`
- `J/` = `wwwroot/js/`
- `K/` = `wwwroot/css/`
- `T/` = `TheBuryProyect.Tests/`
- `CC` = `C/CreditoController.cs`

### 1. Inventario de interfaces

**Pantallas con URL propia (7 vivas, 1 huérfana, 5 acciones retiradas)**
- `/Credito` — "Gestión de Créditos" (`V/Index_tw.cshtml`). Es la única que muestra la barra de pestañas del módulo (`Helpers/NavegacionModulos.cs:85`).
- `/Credito/Details/{id}` — `V/Details_tw.cshtml`.
- `/Credito/PagarCuota/{cuotaId}` — `V/PagarCuota_tw.cshtml`; formulario y resultado comparten URL (PRG).
- `/Credito/AdelantarCuota/{creditoId}` — `V/AdelantarCuota_tw.cshtml`.
- `/Credito/ConfigurarVenta/{id}?ventaId=` — `V/ConfigurarVenta_tw.cshtml`.
- `/Credito/ReciboDolares/{pagoCuotaId}` y `/Credito/DocumentoPruebaDolares/{id}` — solo laboratorio de dólares.
- `/Credito/CuotasVencidas` — `V/CuotasVencidas_tw.cshtml`, sin ningún enlace entrante.
- `Simular`, `Create` (GET/POST) y `Edit` (GET/POST) están retiradas: redirigen a Index con `TempData["Info"]` (CC:205-210, 1510-1538).

**Parciales**
- `_PanelClientePartial`: acordeón por cliente con pago múltiple, renderizado inline para cada cliente (`V/Index_tw.cshtml:299`).
- `_PunitorioCuotaDetallePartial`: panel perezoso por cuota.
- `_ConfigurarVentaEmbebida`: fragmento inyectado en el asistente de Venta.
- `_ConfigurarVentaModalidad` y `_ConfigurarVentaPactoUsd`.
- `_PagoCuotaDolares{Contexto,Campos,Billete,Preview,Resultado}`.
- `_CreditoModuleStyles`.

**Modales y diálogos**
- Tres `<dialog class="cred-dlg">` en Details: `#modal-aprobar` (583), `#modal-rechazar` (608), `#modal-cancelar` (635).
- `#cliente-datos-contractuales-modal`, compartido (`Views/Shared/_CompletarDatosClienteModal.cshtml:33`).
- Modal de PDF emitido, creado por script cuando el navegador bloquea la pestaña nueva (`J/documentos-abrir.js:15-57`).
- Confirmación `TheBury.confirmAction` al cancelar la configuración (`J/configurar-venta-credito.js:940-950`).

**Pestañas y colapsables**
- Pestañas internas "Cartera" / "En mora" en Index (`data-credito-tab`, 205 y 211).
- Colapsable por cliente (`data-credito-user-toggle`) y por crédito (`data-credito-credit-toggle`); las cuotas salen de un `<template>`.
- "Más acciones" (`<details>`) en el componente de documentos.
- No queda ningún drawer vivo: el encabezado tipo drawer del panel se oculta por script (`V/Index_tw.cshtml:447-507`).

**Estados vacíos y de error**
- "Sin resultados" (Index:311), "Sin moras activas" (409), "Sin cuotas generadas aún" (Details:378), "Sin cuotas vencidas" (CuotasVencidas:115), "Este crédito todavía no tiene cuotas registradas." (Panel:227).
- Avisos de conflicto por cuota modificada: `data-pago-conflicto` (PagarCuota:91) y `data-adelanto-conflicto` (Adelantar:79).
- Reintento del panel de punitorios (`data-punitorio-retry`), `#plan-error` y `#plan-simulando` en el configurador.

**Variantes**
- **Moneda:** saldos y cuotas en US$ aparte de los pesos. En créditos en dólares el checkbox de pago múltiple queda deshabilitado (Panel:189), aparecen los cinco parciales de dólares, CFTEA dice "No aplica" y hay nota con enlace de laboratorio (Details:138).
- **Estado del crédito:** Aprobar/Rechazar solo en `Solicitado` (Details:150); Pagar/Adelantar solo en `Activo` o `Generado` (23-24); nota de cancelación en `Cancelado` (178-187); "Zona sensible" oculta en estados finales (26).
- **Permiso:** el pie de pago múltiple solo aparece con `cobranzas.payinstallment` (Panel:235); los formularios de punitorio, con `applyfine` / `revertfine`.

### 2. Matriz de cobertura

Clase: A propio, B compartido, C dependencia necesaria, D relacionado fuera de alcance, E posible obsoleto o duplicado.

| Id | Pantalla / componente | Funcionalidad | URL + parámetros | Controlador.Acción (línea) | Archivo principal | Acceso | Origen → destinos | Acciones | Permiso exacto | Estados | Compartidos | Clase |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CRE-01 | Cartera de créditos | Listado agrupado por cliente con filtros | GET `/Credito?ClienteId&Cliente&Numero&Estado&FechaDesde&FechaHasta&MontoMinimo&MontoMaximo&SoloCuotasVencidas` | Credito.Index (CC:117) | `V/Index_tw.cshtml` | Menú Clientes › Créditos | Dashboard:49,165,462; Cliente/Index:813,1049; Cliente/Details:975 → CRE-02, CRE-03 | Aplicar, Limpiar, expandir | `creditos.view` (CC:22-23) | Vacío; banner mora; TempData Success/Error | `_ModuloTabs`, `module-index.js`, `credito-module.js`, `credito-index.js`, `credito-module.css` | A |
| CRE-02 | Pestaña "En mora" | Cuotas en mora por crédito | misma URL (pestaña en página) | — | `V/Index_tw.cshtml:211, 330-415` | Banner (113) o pestaña | → ancla `#credito-cliente-{id}` (368); "Ver crédito" (375) solo sin grupo de cliente | Registrar pago (salta al cliente) | `creditos.view` | "Sin moras activas"; chip crítico fijo en 10 días (393) | `data-tabs-teclado` | A |
| CRE-03 | Panel de cliente + pago múltiple | Elegir cuotas de varios créditos y cobrarlas | POST JSON `/Credito/PreviewPagoMultiple` `{clienteId,cuotaIds,medioPago}`; POST `/Credito/RegistrarPagoMultiple` `{clienteId,cuotaIds,rowVersionsPorCuota,medioPago,observaciones:null}` | PreviewPagoMultiple (CC:1904), RegistrarPagoMultiple (CC:1864) | `V/_PanelClientePartial.cshtml` | Dentro de CRE-01 | → recarga de página a los 900 ms; recibo por CRE-23 | Tildar, elegir medio, Registrar pago | `cobranzas.payinstallment` (CC:1866, 1906) | Sin cuotas; cuota no cobrable o en US$ deshabilitada; error por versión vieja (recarga a los 2,4 s) | `credito-index.js` | A |
| CRE-04 | Endpoint PanelCliente | Devuelve el panel como parcial | GET `/Credito/PanelCliente/{id}` | PanelCliente (CC:577) | `V/_PanelClientePartial.cshtml` | Ninguno | sin consumidor (comentario CC:124-126, confirmado por grep) | — | `creditos.view` | — | — | E |
| CRE-05 | Detalle de crédito | Indicadores, plan de cuotas, cliente, venta, contrato, documentos, garante, cupo | GET `/Credito/Details/{id}?returnUrl` | Details (CC:213) | `V/Details_tw.cshtml` | Enlaces externos (ver sección 4, tarea 2) | → CRE-06…12, CRE-18 Ver, Cliente/Details (467), CRE-21 | Imprimir, Pagar, Adelantar, Consultar punitorio | `creditos.view` | Mora; cancelado; sin cuotas; error de cupo | `credito-details.js`, `credito-pantallas.css`, CRE-22 | A |
| CRE-06 | Diálogo Aprobar | Aprobar solicitud | POST `/Credito/Aprobar` (id, returnUrl) | Aprobar (CC:595-620) | `V/Details_tw.cshtml:583` | `#btn-aprobar` (152) | → Details | Confirmar | `creditos.approve` (CC:601) | Solo `Solicitado` | `data-prevent-double-submit` (`shared-ui.js`) | E |
| CRE-07 | Diálogo Rechazar | Rechazar con motivo | POST `/Credito/Rechazar` (id, motivo) | Rechazar (CC:622-647) | `V/Details_tw.cshtml:608` | `#btn-rechazar` (153) | → Details | Motivo + confirmar | `creditos.approve` (CC:624) | Solo `Solicitado` | ídem | E |
| CRE-08 | Diálogo Cancelar crédito | Cancelar con motivo | POST `/Credito/Cancelar` (id, motivo, returnUrl) | Cancelar (CC:649-674) | `V/Details_tw.cshtml:635` | `#btn-cancelar`, "Zona sensible" (577) | → Details | Motivo + "Confirmar cancelación" | `creditos.approve` (CC:651) | Oculto en estados finales; rechaza con cuotas parciales | ídem | A |
| CRE-09 | Panel de punitorios por cuota | Ver calculado, aplicado e historial; aplicar y anular | GET `/Credito/{creditoId}/Cuotas/{cuotaId}/Punitorio`; POST `…/Punitorio/Aplicar`; POST `…/Punitorio/{id}/Anular` | DetallePunitorioCuota (CC:258), AplicarPunitorioCuota (CC:312), AnularPunitorioCuota (CC:396) | `V/_PunitorioCuotaDetallePartial.cshtml` | Botón "Consultar" por fila (Details:312) | → recarga solo el panel | Aplicar (motivo), Anular (motivo), Reintentar | GET `creditos.view`; `cobranzas.applyfine` (CC:314); `cobranzas.revertfine` (CC:398) | Cargando; 403/404/409/500; historial incompleto; bloqueado con motivo | `credito-details.js` | A |
| CRE-10 | Pagar cuota | Cobro individual, parcial o total, pesos o dólares | GET/POST `/Credito/PagarCuota/{cuotaId}?returnUrl`; POST `…/Preview` | PagarCuota GET (CC:1550), POST (CC:1624), PrevisualizarPagoCuota (CC:1586) | `V/PagarCuota_tw.cshtml` | Details (161, 234, 345); Dashboard:345; Venta/Details:274; CuotasVencidas:199 | → CRE-11; volver a returnUrl o Details | Importe, "Pagar total", medio, comprobante, observaciones, Confirmar | `cobranzas.payinstallment` (CC:1551, 1588, 1626) + `creditos.view` | Preview pendiente, válida o error; conflicto; no admite cobro; punitorio sin aplicar | `credito-pagar-cuota.js`, `moneda-cobro.js` | A |
| CRE-11 | Resultado del pago | Comprobante en pantalla y recibo | misma URL (dato en `TempData["PagoCuotaResultado"]`) | PagarCuota GET (CC:1550-1584) | `V/PagarCuota_tw.cshtml:52-81` | Tras confirmar | → "Listo, volver" (77); "Registrar otro pago" (81); CRE-20 | Ver o imprimir recibo | ídem; recibo exige `documentos.view` | Variante dólares; reintento idempotente | CRE-22 compacto | A |
| CRE-12 | Adelantar cuota | Cancelar la última cuota pendiente | GET/POST `/Credito/AdelantarCuota/{creditoId}?returnUrl`; POST `…/Preview` | AdelantarCuota GET (CC:1963), POST (CC:2071), PrevisualizarAdelanto (CC:2033) | `V/AdelantarCuota_tw.cshtml` | Details "Adelantar" (157) | → resultado en la misma pantalla; "Cancelar" (227) | Medio, comprobante, observaciones, "Registrar adelanto" | `cobranzas.payinstallment` (CC:1964, 2035, 2073) | Sin cuota adelantable → Warning + Details (CC:2017); conflicto | `credito-adelanto.js` | A |
| CRE-13 | Cuotas vencidas | Listado plano con totales | GET `/Credito/CuotasVencidas?returnUrl` | CuotasVencidas (CC:2204) | `V/CuotasVencidas_tw.cshtml` | Solo URL directa | → Details; PagarCuota (199) | Imprimir o guardar PDF (74), Cobrar | `creditos.view`; "Cobrar" exige `cobranzas.payinstallment` (26) | Vacío (115) | `credito-pantallas.css` | E |
| CRE-14 | Configurar crédito de venta (página) | Cuotas, anticipo, gastos, primera cuota, modalidad, primera cuota inmediata | GET/POST `/Credito/ConfigurarVenta/{id}?ventaId&returnUrl` | ConfigurarVenta GET (CC:682), POST (CC:1085) | `V/ConfigurarVenta_tw.cshtml` | Redirecciones de `C/VentaController.cs:458, 880, 1579, 1618`; `C/DocumentoClienteController.cs:319`; Venta/Details:206 | → CRE-18 Preparar; Cliente/Edit (52); ConfiguracionPago/CreditoPersonal (60) | Confirmar crédito, Generar contrato, Cancelar | `creditos.configure` (CC:683, 1087) + edición de la venta (`ventas.update`, o `ventas.editdraft` propio; CC:1055-1066) | Sin planes compatibles; restricción por producto; simulando; error; autorización pendiente | `configurar-venta-credito.js`, CRE-19 | B |
| CRE-15 | Configurador embebido | Lo mismo dentro del asistente de Venta | GET `/Credito/ConfigurarVenta?…&embedded=true`; POST `/Credito/ConfigurarVenta` | mismas acciones (JSON `ErrorConfigurarVenta`) | `V/_ConfigurarVentaEmbebida.cshtml` | `Views/Venta/_VentaWizardForm.cshtml:722` | `J/venta-credito-embebido.js:222, 425, 454`; `J/cotizacion-simulador.js:1691, 1712` | "Guardar las cuotas", generar contrato | ídem | Ya configurado; error | `Venta/Create_tw:35` y `Edit_tw:16` cargan `_CreditoModuleStyles` | B |
| CRE-16 | Simulación del plan | Plan autoritativo en JSON | GET `/Credito/SimularPlanVenta?totalVenta&anticipo&cuotas&gastosAdministrativos&fechaPrimeraCuota&ventaId&modalidad&anticipoBilleteUsd&anticipoMixto` | SimularPlanVenta (CC:1315) | `J/configurar-venta-credito.js:481` | AJAX | — | — | `creditos.view`; con `ventaId`, `creditos.configure` (CC:1337) | 400 con error, 403, 500, tiempo agotado | — | C |
| CRE-17 | Modalidad dólares / pacto USD | Otorgar en dólares, anticipo en billetes | campos del POST de CRE-14 | ConfigurarVenta POST | `V/_ConfigurarVentaModalidad.cshtml`, `V/_ConfigurarVentaPactoUsd.cshtml` | Dentro de CRE-14 y CRE-15 | — | Radios, aceptación | SuperAdmin o `creditos.otorgardolarizado` (CC:1828-1829) | Compuerta cerrada: no se dibuja | — | A |
| CRE-18 | Contrato del crédito | Preparar, generar, ver PDF | GET `/ContratoVentaCredito/Preparar?ventaId`; POST `…/Generar`; GET `…/Ver?ventaId` | Preparar (40), Generar (75), Ver (184) en `C/ContratoVentaCreditoController.cs` | `Views/ContratoVentaCredito/Preparar.cshtml` | Redirección tras configurar; Venta/Details; Details:524 | → Venta/Confirmar (152); Cliente/Edit (100) | Generar contrato, Ver/imprimir, Confirmar venta | clase `ventas.view`; Generar `creditos.configure` (74) + edición de venta; Confirmar `ventas.confirm` + `ventas.create` (16) | Faltan datos; sin permiso; generado | `contrato-venta-credito-preparar.js` | D |
| CRE-19 | Modal "Completar datos del cliente" | Datos contractuales mínimos | `/ClienteDatosContractuales/Obtener?clienteId`; POST `…/Guardar` | controlador ajeno | `Views/Shared/_CompletarDatosClienteModal.cshtml` | `data-completar-datos-cliente` (ConfigurarVenta:412) | — | Guardar datos | no verificado | Errores en `#cdc-errors` | `cliente-datos-contractuales.js` | B |
| CRE-20 | Comprobante informativo en dólares | Detalle del cobro en US$ y recepción de billetes | GET `/Credito/ReciboDolares/{pagoCuotaId}` | ReciboDolares (CC:1852) | `V/ReciboDolares_tw.cshtml` | CRE-11 (`_PagoCuotaDolaresResultado:30`); `C/CajaDolaresController.cs:356` | → CajaDolares/Declarar (84) | Recibir dólares billete | `cobranzas.view` (CC:1853); acción con `caja.movements` (10) | 404 si no existe | — | A |
| CRE-21 | Documento de prueba en dólares | Vista previa informativa | GET `/Credito/DocumentoPruebaDolares/{id}` | DocumentoPruebaDolares (CC:1836) | `V/DocumentoPruebaDolares_tw.cshtml` | Details:138 | — | — | `documentos.view` (CC:1837) | 404 fuera de laboratorio | — | A |
| CRE-22 | Componente "Documentos" | Recibo y contrato: ver, reimprimir, firmar, regenerar, cancelar | `Documento/Ver`, `Reimprimir`, `VerGrupo`, `GenerarPendientes`, `Firmar`, `Regenerar`, `Cancelar` | `ViewComponents/DocumentosOperacionViewComponent.cs:56` | `Views/Shared/Components/DocumentosOperacion/Default.cshtml` | Details:534; PagarCuota:71 | — | Ver, Imprimir, Más acciones | `documentos.view` (58), `reprint`, `sign`, `cancel`, `generate`, `regeneratesigned` (97-101) | Sin permiso no dibuja nada; "Restringido" | `documentos-firma.js` | B |
| CRE-23 | Apertura automática del recibo | Abre el PDF emitido | `Documento/VerVarios?ids=` | `Filters/DocumentosEmitidosFilter.cs:21` | `J/documentos-abrir.js` | Automático tras cobrar | pestaña nueva o modal | Abrir, Imprimir, Cerrar | del documento | Navegador bloquea la pestaña → modal | `_Layout.cshtml:485` | B |
| CRE-24 | Acciones retiradas | Redirigen con aviso | GET `/Credito/Simular`, `Create`, `Edit` | CC:205-210, 1510-1538 | — | Solo URL | → Index | — | `creditos.view` | El aviso "Info" no se muestra (ver sección 10) | — | E |
| CRE-25 | Impresión por navegador | `window.print()` | — | — | `J/csp-actions.js:46`; `K/credito-pantallas.css:164` | Details:149; CuotasVencidas:74 | — | Imprimir | — | — | global | B |
| CRE-26 | Recepción de dólares billete | Declarar y recibir | `CajaDolares/Declarar`, `Recibir` | `C/CajaDolaresController.cs` | `Views/CajaDolares/Recibir_tw.cshtml` | CRE-20 | vuelve a ReciboDolares (7) | — | `caja.*` | — | — | D |
| CRE-27 | Ventas a crédito sin confirmar | Plazo y simulación de vencimiento | `/VencimientoCreditos` | `C/VencimientoCreditosController.cs` | `Views/VencimientoCreditos/Index_tw.cshtml` | Configuración | → Details (138) | — | `configuracion.view` / `configuracion.update` | — | — | D |
| CRE-28 | Cobro de acuerdo de pago | Cobra cuotas cubiertas por acuerdo | POST `Mora/RegistrarPagoAcuerdo` | `C/MoraController.cs:430-438` | Mora/FichaCliente | Mora | — | — | `mora.manage` + `cobranzas.payinstallment` | — | — | D |

### 3. Endpoints AJAX por script

| Script | Llamadas |
|---|---|
| `J/credito-index.js` | POST `PreviewPagoMultiple` (espera 300 ms, `AbortController`, cabecera `RequestVerificationToken`); POST `RegistrarPagoMultiple` |
| `J/credito-details.js` | GET del panel de punitorios (HTML, bajo demanda, con caché); POST `…/Punitorio/Aplicar` y `…/Anular` con `FormData` |
| `J/credito-pagar-cuota.js` | POST `…/PagarCuota/{id}/Preview` con `FormData` (350 ms, al salir del campo y al cambiar medio); ante 409 relee la propia pantalla con `TheBury.CreditoModule.releerPantalla` |
| `J/credito-adelanto.js` | POST `…/AdelantarCuota/{id}/Preview` al cargar y al cambiar medio |
| `J/configurar-venta-credito.js` | GET `/Credito/SimularPlanVenta` (481; 400 ms, token contra respuestas viejas, tiempo límite); POST `data-contrato-generar-url` → `ContratoVentaCredito/Generar` (981), abre el PDF y recarga |
| `J/venta-credito-embebido.js` | POST `/Venta/CreateAjax` o `/Venta/EditAjax/{id}` (144-148); GET `/Credito/ConfigurarVenta?…` (222); POST `/Credito/ConfigurarVenta` (425); POST `/ContratoVentaCredito/Generar` (454) |
| `J/cotizacion-simulador.js` | GET y POST `/Credito/ConfigurarVenta` (1691, 1712) — consumidor fuera del módulo |
| `J/contrato-venta-credito-preparar.js` | POST `Generar` (46), abre `verUrl` |
| `J/cliente-datos-contractuales.js` | GET `/ClienteDatosContractuales/Obtener` (59); POST `…/Guardar` (118) |
| `J/documentos-abrir.js` | Intercepta `fetch` y `XMLHttpRequest`, lee `X-Documentos-Abrir`, abre `/Documento/VerVarios?ids=` |
| `J/credito-module.js` | Utilidades; `releerPantalla` hace GET de la misma página |
| `J/moneda-cobro.js` | Sin llamadas de red: cálculo de ayuda y bloqueo del envío (205-226) |

`J/credito-personal-config.js` no pertenece a estas vistas: lo cargan ConfiguracionPago/CreditoPersonal, Mantenimiento/ScoringGlobal y Mora/ConfiguracionExpandida.

### 4. Tareas del usuario (pasos que impone hoy)

**1. Consultar los créditos de un cliente**
- Pasos: Clientes › Créditos → escribir en "Cliente, documento o crédito" → Aplicar (formulario GET) → expandir la tarjeta del cliente → expandir cada crédito para ver sus cuotas.
- Atajo: Cliente/Details "Ver todos" lleva a `/Credito?clienteId=` (`Views/Cliente/Details_tw.cshtml:975`).
- Decisión oculta: sin elegir Estado, el listado excluye Solicitado, PendienteConfiguracion, Configurado y Rechazado (`S/CreditoService.cs:216-226`).
- No hay paginación: `PageNumber` y `PageSize` existen en `ViewModels/CreditoFilterViewModel.cs:37-41` pero no se usan.

**2. Ver detalle y cuotas**
- Desde "Cartera" no hay enlace a Details. El único de Index está en "En mora" y solo aparece si el crédito no tiene grupo de cliente (Index:375).
- Entradas reales: Cliente/Details:1005, Dashboard:356 y 433, Documento/Index:158, Devolucion/Detalles:173, DiferenciasCambio:145, VencimientoCreditos:138 y la conciliación de caja (`S/CajaConciliacionBuilder.cs:324, 329`).
- Los punitorios se consultan cuota por cuota, con un clic y carga perezosa.

**3. Cobrar una cuota en pesos**
- Individual: Details → "Pagar cuota" (primera cobrable) o "Pagar" en la fila → pantalla con importe precargado al total cobrable y medio "Efectivo" (CC:1550-1584) → vista previa automática → "Confirmar pago", habilitado solo con vista previa válida → resultado con recibo.
- Campos manuales: importe (solo si es parcial), medio, comprobante y observaciones (opcionales).
- El sistema ya conoce total, punitorio aplicado, fecha comercial, recargo del medio y la caja del usuario. Esta última no se muestra: si falta, se descubre al confirmar.
- Múltiple: Index → expandir cliente → expandir crédito → tildar cuotas → medio → "Registrar pago". Siempre cobra saldo completo, sin comprobante ni observaciones; la página se recarga a los 900 ms.

**4. Cobrar en dólares**
- Solo individual; el múltiple lo rechaza (`S/CreditoService.Dolares.cs:30-34`).
- La pantalla agrega la cotización y campos ocultos (`OperacionExternaId`, `TipoCambioAceptadoId`).
- Con cotización vencida pide motivo y exige SuperAdmin (`S/CreditoService.Dolares.cs:352-370`).
- "Dólares billete" aparece solo con medio Efectivo, caja en dólares disponible y `caja.movements`. Al elegirlo, el importe en pesos queda de solo lectura y lo calcula el script (`J/moneda-cobro.js:262-339`); el servidor recalcula.
- Después: "Ver comprobante informativo" → ReciboDolares → "Recibir dólares billete".

**5. Adelantar cuotas**
- Details → "Adelantar" → el servidor elige la última cuota pendiente, sin importe editable → medio, comprobante y observaciones → "Registrar adelanto".
- Es una cuota por operación: para adelantar varias hay que repetir.

**6. Ver vencidas**
- Tres lugares sin vínculo entre sí: banner y pestaña "En mora" de Index (o filtro "Solo con cuotas vencidas"), `/Credito/CuotasVencidas` (solo por URL) y el módulo Mora.
- Las vistas de Mora no tienen ningún enlace a Créditos (grep sin resultados en `Views/Mora`).

**7. Imprimir recibo**
- Se abre solo al cobrar: pestaña nueva, o modal si el navegador la bloquea.
- Reimpresión: resultado de PagarCuota (Ver; Imprimir exige `documentos.reprint`), sección Documentos de Details, o Documento/Index.
- En la tabla de cuotas la palabra "Comprobante" es texto con `title`, no enlace (Details:349).
- El botón "Imprimir" de Details imprime la página, no el recibo.

**8. Configurar el crédito de una venta**
- Se llega por redirección desde Venta, o por el fragmento embebido del asistente.
- Campos: cantidad de cuotas, anticipo, gastos, fecha de primera cuota; opcionalmente modalidad dólares con aceptación y "cobrar primera cuota" con medio.
- El porcentaje es de solo lectura (ConfigurarVenta:223) y el plan lo calcula el servidor.
- "Confirmar crédito" → redirección a ContratoVentaCredito/Preparar (CC:1085-1304) → "Generar contrato" → "Confirmar venta" (`ventas.confirm` + `ventas.create`).

**9. Cancelar**
- Details › "Zona sensible" → diálogo con motivo obligatorio. El motivo se valida también en servidor (CC:655-659), con tope de 980 caracteres.
- No existe cancelación desde el listado.

### 5. Permisos

**Qué acción exige cada permiso**

| Permiso | Dónde se exige |
|---|---|
| `creditos.view` | Todo `CreditoController` (CC:22-23): Index, Details, panel de punitorios, CuotasVencidas, PanelCliente, SimularPlanVenta sin venta |
| `creditos.approve` | Aprobar, Rechazar y Cancelar (CC:601, 624, 651) |
| `creditos.configure` | ConfigurarVenta GET/POST, SimularPlanVenta con `ventaId`, ContratoVentaCredito/Generar, DiferenciasCambio (61, 92) |
| `creditos.otorgardolarizado` | Otorgar en dólares (CC:1828-1829) |
| `cobranzas.payinstallment` | PagarCuota, Adelantar, pago múltiple y sus vistas previas; Mora/RegistrarPagoAcuerdo |
| `cobranzas.applyfine` / `revertfine` | Aplicar y anular punitorio |
| `cobranzas.view` | ReciboDolares |
| `cobranzas.viewarrears` + `mora.view` | Pestaña Mora (`NavegacionModulos.cs:68-69`) |
| `documentos.view` / `reprint` | Recibos, DocumentoPruebaDolares |
| `caja.movements` | Dólares billete |
| `ventas.update` o `ventas.editdraft` | Editar la venta del crédito (CC:1055-1066) |
| `ventas.confirm` + `ventas.create` | "Confirmar venta" en Preparar |

**Roles según `Data/Seeds/RolesPermisosSeeder.cs:553-640` y siguientes**
- **SuperAdmin:** todo.
- **Administrador:** todo salvo, entre otros, `creditos.otorgardolarizado`, `caja.dolares`, `ventas.pactardolares` y `configuracion.update`.
- **Gerente:** módulos completos `creditos`, `cobranzas`, `mora`, `ventas` y `clientes`, salvo `otorgardolarizado`, `mora.config`, `ventas.discount`, `clientes.delete`; más documentos. No recibe ningún permiso de caja.
- **Vendedor:** `creditos` {view, viewinstallments, configure}; sin cobranzas.
- **Cajero:** `creditos.view`; `cobranzas` {view, payinstallment, viewarrears, viewalerts}; `mora.view`; `caja` {view, open, close, movements, history}; `documentos` {view, reprint}.
- **Contador:** `creditos` {view, viewinstallments}; `cobranzas` {view, viewarrears, viewalerts}.

**Asimetrías**
- **Gerente puede abrir el cobro pero no cobrar.** Tiene `cobranzas.payinstallment`, pero el cobro exige una caja abierta por el mismo usuario (`S/CajaService.cs:420-438`) y el rol no tiene `caja.open`. El rechazo llega recién al confirmar.
- **Cancelar un crédito se rige por `creditos.approve`.** No hay permiso propio.
- **Datos sensibles con solo `creditos.view`** (Vendedor, Cajero, Contador): historial de punitorios con usuarios y número de movimiento de caja (CC:258-310), "Ingreso declarado" del cliente (Details:457-459), riesgo y cupo.
- **Enlace de laboratorio visible sin su permiso.** "Vista previa de prueba" se muestra a cualquiera con `creditos.view` (Details:138), pero el endpoint exige `documentos.view` y da 404 fuera de laboratorio (CC:1836-1846).
- **"Editar cliente" sin chequeo en la vista** (ConfigurarVenta:52): el Vendedor tiene `clientes.update`, otros roles con `creditos.configure` podrían no tenerlo.
- **Permisos sembrados sin uso hallado** (grep en Controllers, Views, Helpers, Services, ViewComponents y Filters): `creditos.create`, `simulate`, `viewinstallments`, `reschedule`, `delete` (este confirmado por comentario en CC:1542-1543) y `cobranzas.viewalerts`.

### 6. Estados y transiciones

**Crédito** (`Models/Enums/EstadoCredito.cs`)
- `PendienteConfiguracion`: nace al crear la venta a crédito (`S/VentaService.cs:966`; `S/CreditoService.cs:412`, llamado desde `S/DocumentacionService.cs:53`).
- → `Configurado` al guardar el plan (`S/CreditoService.cs:2645`; `S/VentaService.cs:1790`).
- → `Generado` al confirmar la venta, con las cuotas creadas (`S/VentaService.cs:1833`).
- → `Finalizado` cuando todas las cuotas están Pagadas o Canceladas (`S/CreditoService.cs:2357-2361`).
- → `Cancelado` por cancelación del crédito (`S/CreditoService.cs:581`) o de la venta (`S/VentaService.cs:6467`).
- **`Activo` casi no ocurre.** Solo se asigna desde `Aprobado` (`S/CreditoService.cs:2363-2366`; `S/CreditoService.Dolares.cs:763`). `Aprobado` solo sale de `Solicitado` (482), y `Solicitado` solo lo produce `CreateAsync` (374), que no tiene consumidor en producción. Un crédito nacido de una venta muestra "Generado" durante toda su vida de cobro.
- Lo que ve el usuario: el nombre crudo del enum (`@cr.Estado` en Details:128 y Panel:130), por ejemplo "PendienteConfiguracion". El desplegable de filtro usa `Enum.GetValues` (Index:158).
- "Sin confirmar" son los créditos `PendienteConfiguracion` o `Configurado` de ventas no confirmadas: ocultos en el listado por defecto y administrados en VencimientoCreditos. No leí el servicio que los vence.

**Cuota** (`S/EstadoCuotaResolver.cs:42-62`)
- `Pagada`: pagado ≥ total y sin punitorio aplicado pendiente.
- `Parcial`: pagado > 0 sin saldar. También una cuota Pagada que recibe un punitorio aplicado después vuelve a Parcial (24-29).
- `Vencida`: sin pagos y fecha comercial posterior al vencimiento; el día del vencimiento no cuenta (72-73). Se persiste por lote, solo desde Pendiente (`S/CreditoService.cs:2232-2262`).
- `Cancelada`: terminal.
- Una Parcial nunca se persiste como Vencida, pero el derivado `EstaVencida` sí la cuenta en mora (`ViewModels/CuotaViewModel.cs:86-89`).
- Lo que ve el usuario: chip "Vencida" solo si el estado es Pendiente y está vencida; si no, `Estado.ToString()` (Details:341; `CuotaViewModel.cs:75`).
- Punitorio: "calculado hoy" es informativo; solo el "aplicado pendiente" entra en el total cobrable. PagarCuota avisa con `data-punitorio-sin-aplicar` (144).

### 7. Reglas de dinero que un rediseño no debe tocar

**Cálculo y redondeo**
- El servidor es la autoridad: las vistas previas y la confirmación comparten reglas, y el navegador solo envía intención. Lo fijan `T/Unit/CreditoPagoCuotaIndividualContractTests.cs:55, 83`.
- Total cobrable = capital pendiente + punitorio aplicado pendiente, redondeado a 2 decimales con `MidpointRounding.AwayFromZero` (`S/CreditoService.cs:610-675`).
- El pago se distribuye primero a punitorio y luego a la cuota (1484-1492).
- El importe debe estar entre 0 y el total, con tolerancia; el adelanto exige el total exacto (1402-1476).
- El recargo o descuento del medio es un concepto separado: `round(base × % / 100, 2)` (125-136).
- No se aceptan cheques (`S/MediosPagoCredito.cs:26-27`).

**Caja**
- Hace falta una caja abierta del usuario, del día comercial vigente. Se valida solo al confirmar, con respuesta 409 (`S/CreditoService.cs:1016+`; múltiple 1704+; dólares `S/CreditoService.Dolares.cs:443, 507`).
- Se registra un movimiento de caja por cuota (1149, 1812).

**Concurrencia y transacciones**
- `Cuota.RowVersion` de 8 bytes viaja en base64: campo oculto `data-pago-rowversion`, `data-cuota-rowversion` por checkbox y `rowVersionsPorCuota` en el JSON.
- Transacción `Serializable` con bloqueo de la fila del crédito tomado primero (`S/CreditoConcurrencia.cs:17-40`).
- El pago múltiple es todo o nada.
- La cancelación usa el mismo bloqueo (`S/CreditoService.cs:545-547`).

**Idempotencia**
- Solo en dólares: `OperacionExternaId` obligatorio, y el reintento devuelve el cobro original (`S/CreditoService.Dolares.cs:402-432`).
- En pesos no hay clave (`ViewModels/PagoCuota/PagarCuotaViewModels.cs:42-46`): dependen de RowVersion, de la transacción y de las guardas del navegador.

**Dólares**
- `TipoCambioAceptadoId` debe seguir siendo la cotización vigente; si cambió, 409 (`S/CreditoService.Dolares.cs:462-468`).
- Billetes: pesos = `round(USD × Compra, 2)` (474).

**Punitorios**
- Aplicar y anular usan transacción `Serializable`, RowVersion de cuota y de aplicación (`S/PunitorioService.cs:366-420, 584-630`) y motivo obligatorio.
- Errores: 403, 400, y 409 con recarga del panel (CC:484-503).

**Otros**
- Auditoría: fila `PagoCuota` con composición, medio, origen y movimiento de caja; recálculo de saldo y puntaje del cliente; emisión del recibo dentro de la operación.
- Navegación: PRG con resultado en TempData; `returnUrl` saneado con `Url.GetSafeReturnUrl`.

**Validaciones que viven solo en el navegador** (el servidor revalida el resultado, no la interacción)
- Habilitar "Confirmar pago" o "Registrar adelanto" únicamente con vista previa vigente.
- La guarda de doble envío (`enviando`, `data-prevent-double-submit`).
- El equivalente y el vuelto de los dólares billete.
- El aviso de importe mayor al total.
- El bloqueo del panel tras el pago múltiple.
- El bloqueo de "Confirmar" sin aceptar el plan en dólares.

### 8. Duplicados y posible código muerto

**Formas de cobrar una cuota (cinco)**
1. Individual, CRE-10: admite parcial y dólares.
2. Múltiple, CRE-03: solo total, solo pesos, sin comprobante.
3. Adelanto, CRE-12.
4. Primera cuota al confirmar la venta (`CobrarPrimeraCuotaAlGenerarAsync`, 1615-1702), más el aviso en Venta/Details:274.
5. Acuerdo de pago en Mora, CRE-28. Una cuota cubierta por acuerdo se rechaza en Créditos con un mensaje que remite a Mora.

**Formas de ver vencidas (tres):** pestaña "En mora", CuotasVencidas y el módulo Mora.

**Sin consumidor o sin enlace**
- `Credito/CuotasVencidas`: sin enlace entrante en Views, Controllers, Helpers ni scripts. Solo la ejercitan tests (`T/Unit/CierreTandasUiContractTests.cs:29`, `ListadosDolaresUiContractTests.cs:150`) y un spec de returnUrl.
- `Credito/PanelCliente` (CC:577): sin consumidor.
- Restos de drawer en `J/credito-index.js`: línea 8 (`[data-credito-cliente-panel]` no existe en la vista), 806 (`data-credito-cliente-toggle`), 816 (cierre), `panelFetchController` nunca asignado, texto "Pago múltiple pendiente de backend".
- El panel conserva un botón "Cerrar" (Panel:34) que Index oculta por script.
- `ICreditoService.PagarCuotaAsync(PagarCuotaViewModel)` y `AdelantarCuotaAsync(PagarCuotaViewModel)`: sin llamadas desde Controllers ni Services; solo tests. La interfaz los rotula "legacy conservado" (`S/Interfaces/ICreditoService.cs:39-40, 62-67`).
- `CreateAsync` y `UpdateAsync` de crédito: sin consumidor en producción.
- Aprobar y Rechazar (CRE-06, CRE-07): solo operan sobre `Solicitado`, estado que hoy nada produce.

**Repeticiones**
- Opciones de medio de pago repetidas a mano en Panel:269-272, PagarCuota:209-212, Adelantar:168-171 y ConfigurarVenta:284-287, frente a la fuente única del servidor (`S/MediosPagoCredito.cs:13-20`).
- `K/credito-module.css` (3269 líneas) incluye bloques de drawer, timeline y stepper que no pude asociar con certeza a vistas vivas.

### 9. Pruebas que fijan contratos

**Playwright**

| Spec | Qué fija |
|---|---|
| `e2e/credito-adelanto-pago-multiple.spec.js` (654 líneas) | `[data-credito-cuota-selector]`, `[data-credito-user-toggle]`, `[data-credito-user-body]`, `[data-credito-credit-toggle]`, `[data-credito-cliente-id]`, `[data-credito-pago-resumen]`, `[data-credito-resumen-cuotas]`, `[data-credito-resumen-subtotal]`, `[data-credito-resumen-total]`, `[data-credito-registrar-pago-multiple]`, `[data-credito-pago-status]`, `[data-credito-adelanto-form]`, `[data-adelanto-resultado]`, `[data-adelanto-confirmar]`, `[data-adelanto-rowversion]`; enlace por rol y nombre "Adelantar"; sin desborde horizontal a 1366 px, en móvil y al 200 % |
| `e2e/credito-pago-cuota-individual.spec.js` (477) | `[data-credito-pago]`, `[data-credito-pago-form]`, `[data-pago-monto]`, `[data-pago-medio]`, `[data-pago-total]`, `[data-pago-confirmar]`, `[data-pago-resultado]`, `[data-pago-preview-status]`, `[data-pago-rowversion]`, `[data-preview-field="…"]`; título h1 "Registrar pago de cuota"; texto "Capital pendiente" |
| `e2e/credito-pago-cuota-returnurl.spec.js` (157) | `#pago-cuota-form-proxy` y la conservación de `returnUrl` |
| `e2e/credito-punitorio-detalle.spec.js` (453) | `[data-punitorio-toggle]`, `#punitorio-panel-{id}`, `[data-punitorio-operation="aplicar"]` y `"anular"`, `[data-punitorio-submit]`, `[data-punitorio-feedback]`, `[data-punitorio-operation-form]`; títulos "Aplicar punitorio", "Anular aplicación", "Aplicaciones", "Pagos"; textos "Punitorio calculado hoy", "Punitorio aplicado pendiente", "Total cobrable actual", "Historial incompleto"; botón "Reintentar" |
| `e2e-js/credito-t3.spec.js` (17 tests) | `[data-pago-conflicto*]`, `[data-pago-revisar]`, `[data-adelanto-conflicto*]`, `[data-adelanto-revisar]`, `[data-adelanto-medio]`, `[data-adelanto-cuota-numero]`, `[data-credito-dialog-close]`, `#modal-cancelar`, `#credito-cancelar-motivo`, `[data-preview-field="totalCaja"]`; incluye "las vistas conservan los data-* que ejercita este arnés" |
| `e2e-js/credito-embebido-inicializacion.spec.js` (16) | `#btn-confirmar-credito`, `#txt-cuotas`, `#txt-anticipo`, `#txt-fecha-primera-cuota`, `#plan-cuota-estimada`, `[data-credito-embebido-generar-contrato]`, `#contrato-link` |
| `e2e-js/credito-simulacion-errores.spec.js` (8) | `#plan-error`, `#plan-simulando`, `#plan-total`, `#txt-monto-financiado` |
| `e2e-js/credito-cuotas-enteras.spec.js` (5) | Etiqueta "Cantidad de cuotas", `#plan-cuotas-label` |
| `e2e-js/credito-detalle-cuota-angosto.spec.js` (4) | `#plan-cuotas-tabla`, `[data-plan-cuotas-moneda]` |
| `e2e-smoke/smoke-readonly.spec.js:47-49` | Título de `/Credito` y encabezado "Cartera de créditos" |
| `e2e-tx/financiero/financiero.spec.js` | Nombres de campo `Input.MontoIngresado`, `Input.MedioPago`, `Input.Comprobante`, `Acciones.Aplicar.Motivo`; redirección 302 al cobrar; el fragmento embebido |

- Los conteos por spec de `e2e-js` están en `e2e-js/expected-tests.json`.
- También tocan Créditos `e2e-js/pestanas-teclado.spec.js`, `dolares-ui2.spec.js` y `moneda-cobro-mixto.spec.js`.

**.NET que leen el Razor o los scripts**
- `T/Unit/CreditoDetailsUiContractTests.cs`: 22 tests sobre Details, el parcial de punitorios, `credito-details.js` y el CSS.
- `T/Unit/CreditoPagoCuotaIndividualContractTests.cs`.
- `T/Unit/CreditoPanelClienteMoraPunitorioUiContractTests.cs`: el panel nunca lee `MontoPunitorio`.
- `T/Unit/ConfigurarVentaUiContractTests.cs`: 36 tests, incluye `IndexView_…` y `PagarCuotaView_…`.
- `T/Unit/ConfigurarVentaDolaresUiContractTests.cs`.
- `T/Unit/CreditoPersonalCuotasTablaUiContractTests.cs`.
- `T/Unit/CreditoVisualDensidadUiContractTests.cs`.
- `T/Unit/ListadosDolaresUiContractTests.cs`.
- `T/Unit/AccesibilidadEstructuraContractTests.cs`: 38 (pestañas con `aria-selected`), 108 (tablas con desplazamiento alcanzables por teclado), 127 (enlace al cliente subrayado).
- `T/Unit/CierreTandasUiContractTests.cs:29`.
- `T/Unit/ContratoVentaCreditoGenerarButtonContractTests.cs`.
- `T/Unit/VentaCreditoRedesignVisual{,Cierre}UiContractTests.cs`.
- `T/Architecture/CreditosDolarizadosArquitecturaTests.cs`: inventario de archivos autorizados a leer columnas en dólares; una vista nueva que las lea debe registrarse.

**.NET de integración HTTP:** `T/Integration/CreditoAdelantoPagoMultipleHttpTests.cs`, `CreditoPagoCuotaIndividualHttpTests.cs`, `CreditoPunitorioDetalleHttpTests.cs`, `CreditoPunitorioOperacionHttpTests.cs` y `ContratoVentaCreditoGenerarPermisoHttpTests.cs`.

### 10. Defectos funcionales existentes (documentar, no corregir)

1. **Avisos perdidos.** Simular, Create y Edit redirigen a Index con `TempData["Info"]` (CC:208, 1513, 1521, 1528, 1536), pero Index solo pinta Success y Error (71-82) y `_Layout.cshtml` no muestra TempData. El usuario no ve nada.
2. **Texto del diálogo Aprobar falso.** Dice "Se generará el plan de cuotas y el crédito pasará a estado activo" (Details:589); el servicio solo pone `Aprobado` y no genera cuotas (`S/CreditoService.cs:465-503`).
3. **CuotasVencidas usa el punitorio legacy.** Las columnas "Monto" y "Mora" salen de `Cuota.MontoPunitorio` (12-13, 149, 193), campo congelado que el panel y el detalle tienen prohibido leer. Puede mostrar importes distintos a los de cobro.
4. **CuotasVencidas no vuelve a sí misma.** "Cobrar" propaga la `returnUrl` entrante (201), normalmente vacía, así que tras cobrar se cae en Details.
5. **Indicadores viejos tras operar un punitorio.** Solo se recarga el panel; los indicadores, la tabla de cuotas y los botones "Pagar" quedan sin actualizar hasta recargar (`J/credito-details.js`).
6. **Resultado del adelanto incompleto.** No tiene botón de volver ni componente de documentos, y el formulario sigue visible debajo (Adelantar:62). PagarCuota sí los tiene (71-81).
7. **Caja abierta sin aviso previo.** Ni el GET ni la vista previa la informan; el error aparece al confirmar. Ver también el caso Gerente en sección 5.
8. **Sin enlace Cartera → Detalle** (ver tarea 2).
9. **El listado oculta estados que el filtro ofrece**, sin indicarlo (`S/CreditoService.cs:216-226` frente a Index:158).
10. **Nombres técnicos de estado visibles** (Details:128, Panel:130, `CuotaViewModel.cs:75`).
11. **Medios de pago fijos en el HTML.** Un medio deshabilitado en configuración se sigue ofreciendo y falla al confirmar.
12. **Sin paginación.** Index renderiza el panel completo y las plantillas de cuotas de todos los clientes.
13. **Enlace de laboratorio visible sin permiso ni laboratorio** (Details:138).
14. **Cancelar pisa las observaciones** con "Cancelado: {motivo}" (`S/CreditoService.cs:537-604`). En ese método no vi reversión de cuotas ya Pagadas ni de caja.
15. **Umbral de mora "crítica" fijo en 10 días** (Index:393).
16. **ReciboDolares sin acción de imprimir.**
17. **Código muerto en `credito-index.js`** (ver sección 8).

### 11. Límites con otros módulos

- **Ventas.** El crédito nace, se configura y se genera desde la venta (`C/VentaController.cs:458, 587, 880, 1579, 1618`; `S/VentaService.cs:966, 1790, 1833`). `ContratoVentaCredito` pertenece al módulo Ventas (`NavegacionModulos.cs:72`), y cancelar la venta cancela el crédito (`S/VentaService.cs:6467`). Details no enlaza a Venta/Details, solo al PDF del contrato (524).
- **Caja.** Créditos no abre ni muestra la caja; solo consume `ObtenerAperturaActivaParaUsuarioAsync` y `RegistrarMovimientoCuotaAsync`. La conciliación de caja enlaza a Details. Los dólares billete pasan a CajaDolares.
- **Mora.** Tiene pestaña propia (`cobranzas.viewarrears` + `mora.view`), cobra acuerdos por su circuito y bloquea en Créditos las cuotas cubiertas por acuerdo. No hay enlaces en ninguna de las dos direcciones entre las vistas de Mora y Créditos. `CuotasVencidas` solo decora con `AplicarAlertasMoraAsync`.
- **Clientes.** Cliente/Details e Index enlazan a Créditos; Details enlaza a "Ver legajo del cliente" (467); el modal de datos contractuales es de Clientes.
- **Documentos.** Los recibos y contratos se emiten, ven y reimprimen por el componente compartido y `Documento/*`.
- **Configuración.** Planes y porcentajes en ConfiguracionPago/CreditoPersonal; plazos de ventas sin confirmar en VencimientoCreditos; plantillas de contrato en PlantillaContratoCredito y ConfiguracionContratoCredito.

### Qué no leí completo

- **Leído completo:** `CreditoController.cs`, las 19 vistas de `Views/Credito`, `credito-index.js`, `credito-details.js`, `credito-pagar-cuota.js`, `credito-adelanto.js`, `credito-module.js`, `ContratoVentaCreditoController.cs`, `VencimientoCreditosController.cs`, `Preparar.cshtml`, el componente DocumentosOperacion, `EstadoCuotaResolver.cs`, `CreditoConcurrencia.cs`, `MediosPagoCredito.cs`, `CreditoUiQueryService.cs`, los view models de pago y `documentos-abrir.js`.
- `K/credito-module.css`: solo índice de secciones, media queries y búsquedas puntuales. `K/credito-pantallas.css`: primeras 30 líneas y la regla de impresión.
- `S/CreditoService.cs`: completo en 96-345, 460-2380 y 505-560; 1-95, 346-459 y 2380-3007 solo por firmas.
- `S/CreditoService.Dolares.cs`: firmas y 395-470. `S/PunitorioService.cs`: solo firmas.
- `J/configurar-venta-credito.js`: 455-520, 935-1012 y grep. `J/venta-credito-embebido.js`: solo grep. `J/moneda-cobro.js`: 1-40, 200-232, 262-339. `J/cotizacion-simulador.js` y `J/credito-personal-config.js`: no leídos.
- Tests .NET: solo nombres de métodos. Specs Playwright: selectores y títulos por grep, no los cuerpos.
- No leídos: `CajaDolaresController`, `DiferenciasCambioController`, los controladores de plantillas y configuración de contrato y sus vistas, las vistas de Mora, `VencimientoCreditos/Index_tw.cshtml`, `CreditoViewModel.cs`, los view models de punitorio, las entidades `Cuota` y `Credito`, `ClienteDatosContractualesController` y el servicio que vence borradores de crédito.
- `_Layout.cshtml`: solo grep de parciales y TempData.
- Los alcances "sin consumidor" y "sin uso" salen de grep sobre Controllers, Services, Views, Helpers, ViewComponents, Filters y `wwwroot/js`. No cubren reflexión ni datos en base.

---

## Parte 4. Cobranza y mora, y Documentación: inventario, procesos, permisos y reglas (agentes 1 y 2)

Solo lectura; no modifiqué ni creé nada. Toda cita `X:n` se lee desde la raíz del repositorio.

**Base verificada.** El HEAD real es `54e366f1` (merge PR #467), no `37ec6c1c`. Este es ancestro directo y `git diff --stat 37ec6c1c HEAD` no toca ningún archivo de estas dos pestañas. El árbol está limpio salvo `docs/ux-ui/METODOLOGIA.MD`, sin seguimiento.

**Abreviaturas.** MC = `Controllers/MoraController.cs`; DC = `Controllers/DocumentoClienteController.cs`; MS = `Services/MoraService.cs`; DS = `Services/DocumentoClienteService.cs`; Seeder = `Data/Seeds/RolesPermisosSeeder.cs`; VM = `Views/Mora/`; VD = `Views/DocumentoCliente/`; T = `TheBuryProyect.Tests/`. «Base Mora» = `cobranzas.viewarrears` (clase, MC:16) + `mora.view` (acción). «Base Docs» = `clientes.viewdocs` (clase, DC:18).

---

### A. COBRANZA Y MORA

#### A1. Inventario de interfaces

- **Navegación.** Pestaña «Cobranza y mora» con cuatro sub-pestañas: Panel, Clientes en mora, Alertas, Registro de procesos (`Helpers/NavegacionModulos.cs:86-92`). Solo se muestra con los dos permisos base (`:68-69`).
- **Fuera de la barra.** La ficha usa migas (VM`FichaCliente.cshtml:50-52`). La configuración pertenece a la navegación de Configuración (`Helpers/NavegacionConfiguracion.cs:57`, `Views/Shared/_Layout.cshtml:116,352`).
- **Pantallas con URL (6).** Panel, Clientes en mora, Ficha de mora, Alertas, Registro de procesos, Configuración de mora.
- **Modales.** Ninguno propio. Solo el confirmador global (`Views/Shared/_ConfirmModal.cshtml` + `wwwroot/js/csp-actions.js:71-116`), activado con `data-confirm`.
- **Formularios en línea.** Los tres de gestión viven en `<details class="mc-gestion">` dentro de la ficha (VM`FichaCliente.cshtml:551,597,621`).
- **Acciones masivas.** Ninguna. La bandeja no tiene ni un POST, y un test lo fija.
- **JS propio.** No existe ningún `wwwroot/js/*mora*`. El único script es uno en línea en la ficha (VM`FichaCliente.cshtml:582-589`); el `CspNonceTagHelper` le agrega el nonce (`Security/Csp.cs:122-132`).
- **Títulos.** Los `h1` son `sr-only` y no coinciden con las pestañas: «Mora y cobranzas» (VM`Index.cshtml:23`) frente a «Panel»; «Historial de ejecuciones» (VM`Logs.cshtml:31`) frente a «Registro de procesos».
- **Variantes por estado o configuración.**
  - Montos en dólares: `monto-vencido-usd`, `capital-vencido-usd`, `data-punitorio-dolares="no-calculable"`.
  - Desglose gracia/mora en la ficha (VM`FichaCliente.cshtml:130-132`).
  - Bloque de acuerdo según su estado (`:437-518`).
  - Gestión sin permiso o sin alerta (`:537,544`).
  - Tope de 100 registros en Logs (VM`Logs.cshtml:67`).
  - KPI `proceso-estado` (VM`Index.cshtml:129`).
- **Estados vacío/error** (`data-mora-estado`):
  - Panel: `error`, `alertas-vacio`, `logs-vacio`.
  - Bandeja: `error`, `pagina-fuera-de-rango`, `sin-resultados`, `clientes-vacio`.
  - Alertas: `error`, `sin-resultados`, `alertas-vacio`.
  - Logs: `error`, `logs-vacio`.
  - Ficha: `sin-mora`, `creditos-vacio`, `alertas-vacio`, `contactos-vacio`, `promesas-vacio`, `acuerdos-vacio`, `gestion-sin-permiso`, `gestion-sin-alerta`.

#### A2. Matriz de cobertura

Clase: A propio, B compartido, C dependencia, D relacionado fuera de alcance, E posible obsoleto o duplicado.

| Id | Pantalla/componente | Funcionalidad | URL + parámetros | Controlador.Acción (línea) | Archivo principal | Acceso | Origen → destinos | Acciones | Permiso exacto | Estados | Compartidos | Clase |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| MOR-01 | Panel | Resumen del módulo | GET `/Mora[/Index]?returnUrl` | MC.Index :42 | VM`Index.cshtml` | Menú › Panel | Menú → Alertas (:199), Logs (:249), Configuración (:30) | Ejecutar proceso, ir a configuración | Base Mora | error :70; avisos TempData | `_ModuloTabs`, `mora-module.css`, `MoraUi` | A |
| MOR-02 | Panel › KPIs | 8 tarjetas `data-kpi` (:90-129) | — | MC.Index | ídem | En línea | Sin enlaces | Ninguna | Base Mora | Oculto si hay error | `card-erp-*` | A |
| MOR-03 | Panel › Alertas recientes | Top 10 (:142-200) | — | MC.Index | ídem | En línea | → Alertas | Ninguna por fila | Base Mora | `alertas-vacio` :155 | `data-erp-cards` | A |
| MOR-04 | Panel › Últimas ejecuciones | 5 logs (:206-249) | — | MC.Index | ídem | En línea | → Logs | Ninguna | Base Mora | `logs-vacio` :214 | `data-erp-cards` | A |
| MOR-05 | Ejecutar proceso | Corre `ProcesarMoraAsync` | POST `/Mora/EjecutarJob` | MC.EjecutarJob :585 | VM`Index.cshtml:37` | Botón del Panel | Panel → Panel | Sin confirmación | Base + `mora.manage` | Success/Error | — | A |
| MOR-06 | Clientes en mora | Bandeja paginada (20) | GET `/Mora/ClientesMora?prioridad&estadoGestion&diasMinAtraso&diasMaxAtraso&montoMinVencido&montoMaxVencido&conPromesaActiva&conAcuerdoActivo&sinContactoReciente&diasSinContacto&busqueda&ordenamiento&pagina&returnUrl` | MC.ClientesMora :83 | VM`ClientesMora.cshtml` | Sub-pestaña | → Ficha (:368) | «Ver ficha» | Base Mora | error :104; fuera de rango :286; sin resultados :297; vacío :306 | `mora-clientes.css`, `ClienteFormatting` | A |
| MOR-07 | Bandeja › KPIs y chips | 5 KPIs (:124-144); chips de prioridad (:155-164) | `?prioridad=n` | ídem | ídem | En línea | Mismo listado | El chip reinicia los demás filtros | Base Mora | `aria-current` | — | A |
| MOR-08 | Bandeja › filtros y paginación | 12 campos GET (:173-253); Anterior/Siguiente (:382) | ídem MOR-06 | ídem | ídem | En línea | Mismo listado | Aplicar, limpiar (:253) | Base Mora | — | — | A |
| MOR-09 | Ficha de mora | Deuda y gestión de un cliente | GET `/Mora/FichaCliente/{id}?returnUrl` | MC.FichaCliente :140 | VM`FichaCliente.cshtml` | Bandeja; aviso de venta (MOR-22) | → Bandeja (:78,85), `Cliente/Details`, Alertas filtradas (:256) | Ver A4 | Base Mora; «Ver cliente» exige `clientes.view` | `sin-mora` :169; id inexistente → bandeja con error | `mora-clientes.css` | A |
| MOR-10 | Ficha › Resumen | KPIs (:119-158) | — | ídem | ídem | En línea | — | Ninguna | Base Mora | Desglose gracia | — | A |
| MOR-11 | Ficha › Créditos y cuotas | Por crédito (:181) | — | ídem | ídem | En línea | Sin enlace al crédito | Ninguna | Base Mora | `creditos-vacio` :189 | `data-erp-cards` | A |
| MOR-12 | Ficha › Alertas, contactos, datos | :248, :291, :345 | — | ídem | ídem | En línea | → Alertas `?cliente=doc` | Ninguna; teléfono y email son texto plano (:352-358) | Base Mora | `alertas-vacio`, `contactos-vacio` | — | A |
| MOR-13 | Ficha › Promesas | Cumplida / incumplida (:363-397) | POST `/Mora/MarcarPromesaCumplida`, `/Mora/MarcarPromesaIncumplida` (alertaId, clienteId, observaciones) | MC :306, :325 | ídem | En línea | Ficha → Ficha | Cumplida con confirmación; incumplida sin confirmación | Base + `mora.manage` | `promesas-vacio` :370 | Confirmador | A |
| MOR-14 | Ficha › Acuerdos | Lista y cambio de estado (:409-518) | POST `/Mora/CambiarEstadoAcuerdo` (acuerdoId, clienteId, estado, motivo) | MC.CambiarEstadoAcuerdo :468 | ídem | En línea | Ficha → Ficha | Activar (:484), marcar incumplido (:496), cancelar (:508); motivo obligatorio en los dos últimos | Base + `mora.manage` | `acuerdos-vacio` :416; avisos :437-447 | Confirmador | A |
| MOR-15 | Ficha › Pago del acuerdo | Cobra el próximo pago (:454-474) | POST `/Mora/RegistrarPagoAcuerdo` (acuerdoId, clienteId, medioPago, comprobante, pasoEsperado) | MC.RegistrarPagoAcuerdo :436 | ídem | En línea | Ficha → Ficha | Medio (4 fijos), comprobante opcional, confirmación | Base + `mora.manage` + `cobranzas.payinstallment` (MC:438) | Solo si acuerdo Activo con pago pendiente | Circuito de caja (C) | A |
| MOR-16 | Ficha › Registrar contacto | `<details>` (:551-594) | POST `/Mora/RegistrarContacto` | MC :206 | ídem | En línea | Ficha → Ficha | Guardar | Base + `mora.manage` | Sin permiso / sin alerta | — | A |
| MOR-17 | Ficha › Registrar promesa | `<details>` (:597-614) | POST `/Mora/RegistrarPromesa` | MC :273 | ídem | En línea | Ficha → Ficha | Guardar | ídem | ídem | — | A |
| MOR-18 | Ficha › Crear acuerdo | `<details>` (:621-684) con tabla de deuda (:633) | POST `/Mora/CrearAcuerdo` | MC :392 | ídem | En línea | Ficha → Ficha (borrador) | Crear | ídem | ídem; punitorio sin aplicar :661 | — | A |
| MOR-19 | Alertas | Listado filtrable sin paginar | GET `/Mora/Alertas?tipo&prioridad&estado&cliente` | MC.Alertas :607 | VM`Alertas.cshtml` | Sub-pestaña; Panel; Ficha | Sin destino por fila | Marcar leída (:246), Resolver (:257) | Base Mora; acciones con `mora.manage` | error :125; sin resultados :154; vacío :163 | `mora-module.css` | A |
| MOR-20 | Alertas › acciones | Leída / resuelta | POST `/Mora/MarcarLeida/{id}`, `/Mora/Resolver/{id}` (rowVersion, returnUrl) | MC :662, :702 | ídem | En línea | Alertas → Alertas | Resolver con confirmación (:253) | Base + `mora.manage` | Mensaje de concurrencia | Confirmador | A |
| MOR-21 | Registro de procesos | Últimas 100 ejecuciones | GET `/Mora/Logs` | MC.Logs :756 | VM`Logs.cshtml` | Sub-pestaña; Panel | — | `<details>` de error (:105) | Base Mora | error :43; vacío :74; tope :67 | `mora-module.css` | A |
| MOR-22 | Aviso de mora en la venta | Enlace a la ficha | `/Mora/FichaCliente/{clienteId}` | `Services/ValidacionVentaService.cs:415` | — | Validación de venta | Venta → Ficha | — | Los de la ficha | — | — | D |
| MOR-23 | Configuración de mora | 8 campos | GET `/Mora/ConfiguracionExpandida`; POST `/Mora/GuardarConfiguracionExpandida` | MC :501, :547 | VM`ConfiguracionExpandida.cshtml` | Panel (:30); Configuración › Créditos y mora › Mora | → Crédito personal `#s7` | Guardar; rechazo conserva lo escrito | Base (clase) + `mora.config` | Rechazo; cambios sin guardar | Parciales de `Views/ConfiguracionCliente/`, `configuracion-general.js`, `credito-personal-config.js` | C |
| MOR-24 | GET sin pantalla | Redirigen con aviso | GET `/Mora/RegistrarContacto`, `/RegistrarPromesa`, `/CrearAcuerdo` | MC :169, :236, :347 | — | Solo URL directa | → Ficha («Esta gestión todavía no está disponible en pantalla») | — | Base + `mora.manage` | Warning | — | E |
| MOR-25 | Configuración legacy | Redirección y POST sin vista | GET `/Mora/Configuracion`; POST `/Mora/GuardarConfiguracion` | MC :493, :522 | — | Sin interfaz | → ConfiguracionExpandida | — | Base + `mora.config` | — | — | E |
| MOR-26 | Alias y GET de rechazo | Duplican acciones | POST `/Mora/ProcesarMora`, `/Mora/ResolverAlerta`; GET `/Mora/MarcarLeida`, `/Mora/Resolver` | MC :738, :746, :653, :693 | — | Sin interfaz | — | — | POST: Base + `mora.manage`; GET: solo clase | «Acción no disponible por GET» | — | E |
| MOR-27 | JSON de configuración | `GetConfiguracion` | GET `/ConfiguracionMora/GetConfiguracion` | `Controllers/ConfiguracionMoraController.cs:28` | — | Sin llamadores en vistas, JS ni e2e | — | — | `configuracion.managepunitorio` | — | — | E |
| MOR-28 | Procesos programados | Mora diaria; incumplimiento de acuerdos | — | `Services/MoraBackgroundService.cs`, `Services/AcuerdoIncumplimientoBackgroundService.cs` | — | Sin interfaz; resultado en Logs y KPI | — | — | — | — | `Program.cs:346-347` | C |
| MOR-29 | Confirmador global | Diálogo de confirmación | — | — | `Views/Shared/_ConfirmModal.cshtml`, `wwwroot/js/csp-actions.js` | `data-confirm*` | — | — | — | — | Todo el ERP | B |

#### A3. Endpoints AJAX/fetch

- **Ninguno en las cinco vistas de Mora.** Todo es GET de formulario o POST con redirección (PRG).
- La configuración carga `credito-personal-config.js`, que tiene dos `fetch` (`:117`, `:290`) atados a `data-url-recargo` y `data-url-atraso`. Esos atributos son de la pantalla de Crédito personal; no verifiqué que el formulario de mora no los dispare.

#### A4. Tareas del usuario

1. **Ver quién debe.** Menú → Panel → sub-pestaña «Clientes en mora».
   - Las tarjetas del Panel no enlazan a la bandeja.
   - La bandeja ofrece 12 filtros y 8 órdenes; el chip de prioridad borra los demás filtros.
   - La única acción por fila es «Ver ficha».
   - El modelo calcula Email, ProximoContacto y TotalContactos, pero la vista no los muestra.
2. **Contactar o registrar una gestión.** Bandeja → Ver ficha → abrir «Registrar contacto».
   - Campos manuales: alerta (:557), tipo de contacto (5 opciones, :564), resultado (6 opciones, :572), observaciones, próximo contacto.
   - El sistema ya conoce las alertas del cliente y sus teléfonos; estos se muestran como texto, sin `tel:` ni `mailto:`.
   - No se envían teléfono, email, duración ni promesa, aunque el ViewModel los admite.
3. **Promesa de pago.** Mismo lugar, «Registrar promesa».
   - Alerta, fecha (mínimo hoy, propone +7 días), monto (propone la deuda total), observaciones obligatorias.
   - Marcarla cumplida resuelve la alerta sin comprobar la deuda (MS:1436-1445).
4. **Armar y activar un acuerdo.** Ficha → «Crear acuerdo».
   - Campos: crédito, entrega inicial (0), cuotas (6, máximo 60), primera cuota (+30 días), observaciones obligatorias.
   - Queda en Borrador; después hay que buscarlo en «Acuerdos» y pulsar «Activar» con confirmación.
   - No hay vista previa del importe de la cuota ni del calendario.
   - No se muestran los límites que el servidor aplica (`MaximoCuotasAcuerdo`, `PorcentajeMinimoEntrega`).
   - Si la deuda cambió entre crear y activar, el servidor exige cancelar y crear otro (MS:2271).
5. **Registrar el pago del acuerdo.** Ficha → Acuerdos → formulario de pago.
   - Medio de pago (Efectivo, Transferencia, Tarjeta Débito, Tarjeta Crédito; fijos en la vista, :465), comprobante opcional, confirmación.
   - El importe no se escribe: es el próximo pago completo, sin parciales.
   - Se asienta en la caja abierta del usuario y no tiene anulación.
6. **Ver alertas.** Sub-pestaña «Alertas», con cuatro filtros.
   - Por fila: «Marcar leída» (sin confirmación) y «Resolver» (con confirmación).
   - No hay enlace de la alerta a la ficha; el camino inverso sí existe (:256).
7. **Revisar procesos automáticos.** Sub-pestaña «Registro de procesos»: 100 últimos, sin filtros. Ejecutar a mano solo se puede desde el Panel.
8. **Configurar mora.** Panel → «Configuración», o Configuración → Créditos y mora → Mora.
   - Ocho datos: días de aviso previo, días de gracia, gracia de incumplimiento de acuerdo, revisión diaria y su hora, actualizar cuotas y puntajes con sus dos dependientes.
   - Sale de la navegación de Clientes y no tiene «Volver».
- **Común a todos los formularios de la ficha:** si la validación falla, el servidor redirige con un aviso y lo escrito se pierde (MC:213, 280, 399).

#### A5. Permisos

Definidos en Seeder:88-197, asignados en :540-839. SuperAdmin pasa siempre (`Filters/PermisoRequeridoAttribute.cs:76`, `Helpers/PermissionHelper.cs:34`).

| Rol | Ve Mora | Gestiona (`mora.manage`) | Cobra acuerdo | Configura (`mora.config`) |
|---|---|---|---|---|
| SuperAdmin, Administrador | Sí | Sí | Sí | Sí |
| Gerente | Sí | Sí | Sí | No |
| Cajero | Sí, solo lectura | No | No | No |
| Contador | Sí, solo lectura | No | No | No |
| Vendedor, Repositor, Técnico | No | No | No | No |

Fijado por `T/Integration/PermisosMoraPreciosPorRolTests.cs:37-108`.

**Asimetrías:**
- El Cajero tiene `cobranzas.payinstallment` pero no `mora.manage`, así que no puede cobrar un acuerdo aunque sea quien cobra en caja (MC:433-438; vista :454).
- Con `mora.view` y sin `cobranzas.viewarrears`, el controlador devuelve 403; el menú exige ambos.
- Los GET `MarcarLeida` y `Resolver` solo tienen el permiso de clase.
- La configuración exige `mora.config` más `cobranzas.viewarrears`.
- El enlace a punitorios exige `configuracion.view` más `configuracion.viewpunitorio`.

#### A6. Estados y transiciones

- **Cuota.** En gracia o en mora según `DiasGracia` (`Services/MoraClasificacion.cs`). La ficha los separa.
- **Alerta, tipo.** CuotaVencida; MoraElevada (más de 90 días al crearse); ProximoVencimiento (prioridad Baja). No observé que nada genere ClienteRiesgo.
- **Alerta, prioridad.** Se fija al crearla por días o por monto (MS:2589) y no se recalcula (MS:260-283). Sube un nivel con promesa incumplida manual (MS:1462).
- **Alerta, leída.** Es derivada: `UpdatedAt > CreatedAt` (`Models/Entities/AlertaCobranza.cs:178`).
- **Alerta, resuelta.** Manual, por regularización automática (MS:424) o por promesa cumplida (MS:1445).
- **Estado de gestión.**
  - Pendiente → PromesaPago (MS:1302, 1366).
  - PromesaPago → Regularizado (MS:1445) o EnGestion (MS:1471 manual, MS:1533 automático).
  - `AcuerdoActivo` e `Incobrable` no se asignan en ningún lado; solo se leen (MS:917).
  - Un contacto simple deja la alerta en Pendiente.
- **Acuerdo.** Borrador → Activo o Cancelado; Activo → Incumplido, Cancelado o Cumplido (MS:2220). Cumplido es solo automático. Incumplido también lo aplica el proceso horario.
- **Proceso.** Exitoso o con errores; `UltimaEjecucion` solo avanza sin errores.

#### A7. Reglas que un rediseño no debe tocar

- **Corte de mora y gracia.** `MoraClasificacion.FechaLimiteMora`, `IRelojComercial`, y la selección de cuotas de `ProcesarMoraAsync` (MS:144-380).
- **Una alerta activa por crédito.** La actualización se hace con `ExecuteUpdateAsync` sin tocar `UpdatedAt`.
- **Deuda del acuerdo.** `CalcularDesgloseDeudaCobrableCreditoAsync` (capital más punitorio aplicado). Se prohíben la condonación y los créditos en dólares (MS:1646).
- **Activación.** Transacción Serializable, bloqueo del crédito, tolerancia ±0,01, congelado de cuotas cubiertas, calendario mensual (MS:2271).
- **Unicidad.** Índice `UX_AcuerdosPago_CreditoVigente`.
- **Pago.** Semáforo por acuerdo, `pasoEsperado`, `AcuerdoPagoImputacion.OperacionId`, rechazo de cheque, imputación por el circuito de caja (MS:1830).
- **Cobertura.** `Services/AcuerdoPagoCobertura.cs` impide cobrar por otro circuito las cuotas cubiertas.
- **Concurrencia.** `RowVersion` en alertas y en configuración; el POST de configuración aplica solo las claves enviadas (MS:738-793).
- **Programación.** Mora dentro de ±10 minutos de la hora configurada, una vez por día comercial. Incumplimiento cada hora, independiente del interruptor.
- **Auditoría.** Eventos de acuerdo y de promesa incumplida automática (MS:1543, 2341-2347).
- **Punitorios y recargos.** `Services/PunitorioService.cs` no lo leí; tratarlo como intocable.

#### A8. Duplicados y posible código muerto

- **GET `RegistrarContacto`, `RegistrarPromesa`, `CrearAcuerdo`** (MC:169, 236, 347): arman un modelo y lo descartan. Solo los usa `T/Integration/RutasSinVistaRetiradasHttpTests.cs:55-63`.
- **`GuardarConfiguracion`** (MC:522): sin vista; lo cubre `T/Unit/ConfiguracionMoraLegacyValidacionTests.cs`.
- **`ProcesarMora` y `ResolverAlerta`** (MC:738, 746): alias sin llamadores en vistas, JS ni e2e.
- **`ConfiguracionMora/GetConfiguracion`:** sin llamadores.
- **Parámetro `observaciones` de `Resolver`:** ninguna vista lo envía.
- **KPIs calculados y no mostrados:** CobrosHoy, MontoCobradoHoy, TasaRecuperoMes, MontoPromesasHoy, AlertasNoLeidas, ClientesPrioridad*.
- **Ficha de mora frente a ficha del cliente.** Son dos pantallas distintas. La de mora enlaza a la del cliente con `clientes.view`; ninguna vista de Cliente ni de Crédito enlaza a `Mora/*`.

#### A9. Pruebas que fijan contratos

**.NET que leen el Razor:**
- `T/Unit/MoraIndexUiContractTests.cs`
  - Exactamente 2 `<table data-erp-cards`.
  - Literales `asp-action="EjecutarJob" method="post"` y «Ejecutar proceso ahora».
  - Estados y `mora-module.css`.
- `T/Unit/MoraAlertasLogsUiContractTests.cs`
  - Los `name` de Alertas deben ser exactamente cliente, estado, prioridad, tipo (:88). Agregar otro campo, por ejemplo observaciones, lo rompe.
  - Alertas y Logs solo pueden enlazar con `<a asp-controller="Mora"…>` a Index, Alertas o Logs (:19, :100-115). Un enlace a la ficha lo rompe.
  - Logs no puede tener `method="post"` ni `EjecutarJob` (:155-161).
  - Una sola tabla por vista.
- `T/Unit/MoraClientesFichaUiContractTests.cs`
  - Los 12 `name` exactos de la bandeja (:87-92) y los 8 órdenes.
  - La bandeja no puede tener `method="post"` ni `AntiForgeryToken` (:124-130).
  - Ficha: los tres `data-mora-gestion`, tantos tokens como formularios POST (:146-148), sin «Próximamente» ni `aria-disabled="true"`.
  - `QuitarSufijoDocumento` presente.
- `T/Unit/ConfiguracionMoraUiContractTests.cs`
  - Exactamente 10 `<input asp-for>` (:54-57).
  - Orden de los dependientes.
  - Literal `data-cfg-form data-prevent-double-submit data-cfg-rechazado=`.

**.NET sobre HTML servido:**
- `T/Integration/MoraAlertasLogsHttpTests.cs`: `action="/Mora/MarcarLeida/{id}"`, `data-mora-accion=`.
- `T/Integration/MoraClientesFichaHttpTests.cs`: `data-kpi="capital-vencido"`, `/Mora/FichaCliente/{id}`.
- `T/Integration/FechaComercialVistasHttpTests.cs:122` y `T/Integration/FechasHoraComercialPantallasHttpTests.cs:33`.
- `T/Unit/NavegacionModulosTests.cs:61-87` y `T/Unit/NavegacionConfiguracionTests.cs`.
- De servicio, sin HTML: `MoraServiceTests` (175 casos), `MoraServiceFiltrosTests`, `AcuerdoPagoDeudaCongeladaTests`, `MoraConfigQaCfgTests`, entre otros.

**Playwright:**
- `e2e-js/mora-confirmaciones.spec.js`
  - Extrae los formularios reales de la ficha.
  - Exige un único formulario por marca: `data-mora-acuerdo-cancelar`, `-incumplir`, `-pago`, `-activar`.
  - Fija textos, títulos, rótulos y tono exactos de cada confirmación (:86-120).
  - Fija los `name` `motivo`, `medioPago` (con opción `Transferencia`), `comprobante`, `pasoEsperado`.
  - Solo resuelve las expresiones Razor listadas en :29-40; una nueva dentro de esos formularios lo hace fallar.
  - Exactamente 3 `textarea` con `input-erp` (:185-186).
  - Configuración: roles y nombres accesibles, `.erp-campo__error`, `[data-cfg-estado]`.
- `e2e/pr75-mora-visual-evidence.spec.js`: `[data-mora-chip="Critica"]` con `aria-current`, `#f-busqueda`, `#f-dias-min`, `#f-monto-min`, `[data-mora-filtros]`, `[data-mora-paginacion]`, `tr[data-cliente-id]`, `[data-mora-accion="ver-ficha"]`, `[data-mora-volver]`, `[data-mora-ficha-*]`. Usa `T/E2ESeeding/MoraVisualE2ESeeder.cs`.
- `e2e-smoke/mora-index.spec.js` y `e2e-smoke/mora-alertas-logs.spec.js`
  - `h1` por nombre.
  - `[data-mora-kpis]`, `[data-mora-alertas-listado]`, `[data-mora-historial]`.
  - Etiquetas Cliente, Prioridad, Tipo, Estado.
  - Botón «Aplicar filtros» y enlace «Limpiar filtros».
- `e2e-smoke/smoke-readonly.spec.js:70-75`.
- `e2e-tx/config/mora-config-concurrencia.spec.js` y `e2e-tx/financiero/financiero.spec.js:236-284`.

#### A10. Defectos funcionales existentes

1. `AcuerdoActivo` nunca se asigna. El KPI «con acuerdo», la etiqueta de fila y el filtro `conAcuerdoActivo` quedan vacíos (MS:917; VM`ClientesMora.cshtml:144`). `Incobrable` es opción de filtro sin forma de asignarlo.
2. Registrar un contacto no saca la alerta de Pendiente (MS:1264-1318).
3. El script de la ficha evalúa el resultado `'4'`, pero el `select` no tiene esa opción (VM`FichaCliente.cshtml:572-586`).
4. Las promesas con fecha pasada desaparecen de la ficha (MS:1401 filtra `>= hoy`). No se pueden marcar a mano y el Panel las sigue contando. `DiasParaCumplirPromesa` no es editable en pantalla.
5. Los chips cuentan alertas de próximo vencimiento que la bandeja excluye (MS:1002 frente a MS:857).
6. Prioridad y tipo de una alerta no se actualizan aunque crezcan los días o el monto.
7. El Panel imprime la prioridad cruda del enum («Critica», VM`Index.cshtml:186`) y el nombre sin `QuitarSufijoDocumento` (:180).
8. «Ejecutar proceso ahora» y «Marcar incumplida» (que escala la prioridad) no piden confirmación.
9. `hayFiltros` ignora `diasSinContacto` solo; «sin contacto reciente» no filtra si no se indica la cantidad de días (MS:2689).
10. La configuración publica 8 de unos 50 campos que el servicio acepta. `AlertasPreventivasActivas` no se consulta al generar alertas.
11. Alertas carga todo y filtra en memoria, sin paginar; Logs no tiene filtros.
12. La validación del acuerdo usa `DateTime.UtcNow` y el GET de promesa usa `RelojComercial.Sistema` (MC:255), no el reloj inyectado.
13. `e2e-smoke/mora-alertas-logs.spec.js:117-128` busca enlaces «Alertas» e «Historial» dentro de `.mora-actions`. Hoy ese bloque solo tiene «Configuración» y el formulario de ejecución (VM`Index.cshtml:27-49`). Lectura estática; no lo ejecuté.

#### A11. Límites

- **Clientes.** Solo el enlace «Ver cliente».
- **Créditos.** La ficha lista cuotas sin enlazar al crédito. El cobro normal de cuotas y los punitorios son de Créditos. `Views/Credito/CuotasVencidas_tw.cshtml` es otra pantalla de deuda vencida, fuera de este alcance.
- **Caja.** El pago del acuerdo entra por `ICreditoService.RegistrarPagoCuotaIndividualAsync` y requiere caja abierta.
- **Ventas.** Solo el enlace de entrada (MOR-22).
- **Configuración.** MOR-23 es de otro módulo de navegación.

---

### B. DOCUMENTACIÓN

#### B1. Inventario de interfaces

- **Navegación.** Pestaña «Documentación» con `clientes.viewdocs` (`Helpers/NavegacionModulos.cs:94-95`), sin sub-pestañas. La barra solo aparece en `DocumentoCliente/Index`; Detalle y Subir usan migas.
- **Pantallas con URL (3).** Listado (dos modos según haya `ClienteId`), Detalle, Subir/Reemplazar a pantalla completa.
- **Diálogos nativos `<dialog>` (4).**
  - Documentos del cliente: `#modal-cliente-{id}`, uno por cliente de la página (VD`Index_tw.cshtml:410`).
  - Subir/Reemplazar: `#modal-upload-documento` (`:607`).
  - Rechazar: `#modal-rechazar-documento` (`:791`).
  - Vista previa: `#doc-preview-modal` (VD`Details_tw.cshtml:305`).
- **Parciales.** `_DocumentoFila`, `_DocumentoPaginacion`, `_DocumentoClienteModuleStyles`.
- **Filtros.** `#filterForm` (`:85`): cliente (un `select` con todos los clientes), tipo, estado, solo pendientes, solo vencidos. No hay búsqueda por texto.
- **Acciones masivas.** Ninguna en pantalla.
- **Confirmaciones.** Solo Eliminar, con `data-confirm-message`. Es el mismo confirmador global que usa Mora con `data-confirm` (`wwwroot/js/csp-actions.js:9,114-116`).
- **Variantes.**
  - Llegada desde una venta (`returnToVentaId`): panel ámbar de documentación faltante y «Volver a la venta».
  - Reemplazo: cliente bloqueado, tipo precargado, aviso.
  - Vista previa según formato: PDF en `iframe`, imagen en `img`, sin vista previa para `.doc/.docx`, y navegador sin visor PDF.
- **Vacíos y errores.** «No se encontraron clientes con documentos», `.documento-empty-row`, avisos `.toast-msg` (se desvanecen a los 5 s), mensajes de estado del diálogo de vista previa.

#### B2. Matriz de cobertura

| Id | Pantalla/componente | Funcionalidad | URL + parámetros | Controlador.Acción (línea) | Archivo principal | Acceso | Origen → destinos | Acciones | Permiso exacto | Estados | Compartidos | Clase |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| DOC-01 | Listado agrupado por cliente | Un cliente por fila con contadores | GET `/DocumentoCliente?TipoDocumento&Estado&SoloPendientes&SoloVencidos&PageNumber` | DC.Index :78 | VD`Index_tw.cshtml:238-508` | Menú › Documentación | → diálogo del cliente; → Subir | Abrir cliente (:285, :370); Subir (:253, :394) | Base Docs; Subir con `uploaddocs` | Sin clientes | `_ModuloTabs`, `documentocliente-module.css` | A |
| DOC-02 | Listado plano de un cliente | Un documento por fila | GET `/DocumentoCliente?ClienteId=n` (+ `returnToVentaId`, `returnUrl`) | DC.Index :78 | VD`Index_tw.cshtml:509-603` | Ficha del cliente; «Ver todos»; venta | → Detalle; → cliente; → venta | Las de la fila; Subir (:530, :587) | Base Docs | `.documento-empty-row` | `data-oc-scroll` | A |
| DOC-03 | Filtros | Formulario GET | ídem | DC.Index | VD`Index_tw.cshtml:85-201` | En línea | Mismo listado | Buscar; Limpiar (`#btnLimpiar` :201) | Base Docs | — | `documento-module.js` | A |
| DOC-04 | Diálogo del cliente | Documentos de un cliente | — | — | VD`Index_tw.cshtml:410-501` | Clic en fila o botón | → Detalle; → «Ver todos» (:439) | Las de la fila; Cerrar | Base Docs | Pre-renderizado por cliente | `documento-index.js` | A |
| DOC-05 | Fila de documento | Acciones por documento | — | — | VD`_DocumentoFila.cshtml` | En DOC-02 y DOC-04 | → Detalle (:50), Descargar (:57) | Verificar (:66), Rechazar (:81), Reemplazar (:93), Eliminar (:105) | Ver B5 | Según estado | — | A |
| DOC-06 | Paginación | Páginas numeradas | `PageNumber` | — | VD`_DocumentoPaginacion.cshtml:30` | En línea | — | — | Base Docs | Sin ventana de páginas | — | A |
| DOC-07 | Diálogo Subir/Reemplazar | Alta o reemplazo | POST `/DocumentoCliente/Upload` (multipart) | DC.Upload :213 | VD`Index_tw.cshtml:607-773` | Botón Subir; Reemplazar de la fila | → Listado o Detalle | Enviar | `uploaddocs`; reemplazo además `deletedocs` | Aviso de validación (:646); aviso de reemplazo (:657) | `documento-upload-modal.js` | A |
| DOC-08 | Diálogo Rechazar | Motivo obligatorio | POST `/DocumentoCliente/Rechazar/{id}` (motivo, returnUrl) | DC.Rechazar :448 | VD`Index_tw.cshtml:791-815` | Botón de la fila | → Listado | Rechazar, Cancelar | `rejectdocs` | Solo se dibuja con permiso | `documento-index.js` | A |
| DOC-09 | Detalle | Datos, fechas, notas | GET `/DocumentoCliente/Details/{id}?returnUrl` | DC.Details :392 | VD`Details_tw.cshtml` | Fila | → Listado; → perfil del cliente | Ver B4 | Base Docs | «Este formato no tiene vista previa» | `documento-details.js` | A |
| DOC-10 | Vista previa | PDF o imagen en diálogo | GET `/DocumentoCliente/VistaPrevia/{id}` | DC.VistaPrevia :534 | VD`Details_tw.cshtml:111,305-323` | Botón «Ver documento» del Detalle | → Descargar; abrir en pestaña | Cerrar | Base Docs | 404, 415, sesión vencida, sin visor PDF | `documentos-preview.js`, `documentos-module.css` | B |
| DOC-11 | Detalle › acciones | Verificar, rechazar, eliminar, reemplazar | POST `/Verificar/{id}`, `/Rechazar/{id}`, `/Delete/{id}`; enlace a Subir | DC :419, :448, :576 | VD`Details_tw.cshtml:125,238,252-259,272` | Panel lateral | → Detalle o Listado | Rechazo con `textarea` en línea (`#motivoRechazo`) | `verifydocs`, `rejectdocs`, `deletedocs`, `uploaddocs`+`deletedocs` | — | Confirmador | A |
| DOC-12 | Subir/Reemplazar a pantalla completa | Mismo alta o reemplazo | GET `/DocumentoCliente/Upload?clienteId&replaceId&returnToVentaId&returnUrl&tipoDocumento` | DC.Upload :149 | VD`Upload_tw.cshtml` | «Reemplazar» del Detalle; enlace desde la venta | → Listado, Detalle o venta | Enviar | `uploaddocs`; con `replaceId` además `deletedocs` (si falta, 403) | Error junto al archivo; resumen | `documento-upload.js` | A; duplica DOC-07 |
| DOC-13 | Descargar | Archivo adjunto | GET `/DocumentoCliente/Descargar/{id}` | DC.Descargar :505 | — | Fila, Detalle, vista previa, ficha del cliente | — | — | Base Docs | 404 | — | A |
| DOC-14 | Panel de documentación faltante | Aviso al venir de una venta | `returnToVentaId` | DC.Index | VD`Index_tw.cshtml` | Flujo de venta a crédito | → venta | — | Base Docs | Solo con venta | `Services/DocumentacionService.cs` | D |
| DOC-15 | Pestaña Documentación de la ficha del cliente | Lista, verificar, rechazar, subir | POST a DC | DC :419, :448, :213 | `Views/Cliente/Details_tw.cshtml:1026-1113,1405-1501` | Ficha del cliente | → DOC-02 (:763, :1109) | Tercera interfaz de subir y de rechazar | Las de DC | — | `wwwroot/js/cliente-details.js:537,606` | D |
| DOC-16 | Diálogo de documentación en la venta | Carga rápida | POST `/DocumentoCliente/Upload` por `fetch` | DC.Upload :213 (rama JSON) | `Views/Venta/_VentaWizardForm.cshtml:667,1042,1057`; `wwwroot/js/venta-create.js:3134-3237` | Asistente de venta | → DOC-12 (:3155) | Solo cliente, tipo y archivo | `uploaddocs` | Mensaje en línea | — | D |
| DOC-17 | Verificar todos | Verifica los pendientes de un cliente | POST `/DocumentoCliente/VerificarTodos` | DC :482 | — | Sin interfaz | — | — | `verifydocs` | — | — | E |
| DOC-18 | Lotes JSON | Verificar o rechazar varios | POST `/VerificarBatch`, `/RechazarBatch` | DC :646, :713 | — | Sin interfaz | — | — | `verifydocs` / `rejectdocs` | — | — | E |
| DOC-19 | Lecturas JSON | Documentos de un cliente | GET `/GetDocumentosByCliente`, `/GetDocumentosPartial` | DC :626, :787 | — | Sin llamadores | — | — | Base Docs | — | — | E |
| DOC-20 | Vencimiento automático | Verificado → Vencido | — | `Services/DocumentoVencidoBackgroundService.cs` | — | Sin interfaz | — | — | — | — | `Program.cs:350` | C |
| DOC-21 | Bloqueo de archivos estáticos | `/uploads/documentos-clientes` no se sirve | — | `Program.cs:587-611` | — | — | — | — | — | 404 | — | C |

#### B3. Endpoints AJAX/fetch por script

- `wwwroot/js/documento-cliente-preview.js:22`: `fetch` GET a `/DocumentoCliente/VistaPrevia/{id}` solo para PDF; las imágenes van por `<img src>`.
- `wwwroot/js/venta-create.js:3201`: `fetch` POST a `/DocumentoCliente/Upload` con `ClienteId`, `TipoDocumento`, `Archivo`. Es el único consumidor de la rama JSON del controlador.
- `wwwroot/js/documentos-preview.js:47`: `fetch` genérico, compartido con el módulo Documentos.
- Sin `fetch`: `documento-module.js`, `documento-index.js`, `documento-upload-modal.js`, `documento-upload.js`, `documento-details.js`. Subir, verificar, rechazar y eliminar son envíos nativos.

#### B4. Tareas del usuario

- **Buscar documentos.**
  - El cliente se elige en un desplegable con todos los clientes; después tipo, estado y dos casillas.
  - No se puede buscar por nombre, DNI ni nombre de archivo.
- **Vista agrupada por cliente.**
  - 10 clientes por página; primero los que tienen vencidos o pendientes, luego por nombre.
  - Columnas: Cliente, Identificación, Docs, Pendientes, Verificados, Rechazados, Vencidos, Última carga, Estado, Acción.
  - Clic en la fila o en el botón abre el diálogo con los documentos de ese cliente y sus acciones, más «Ver todos» hacia el listado plano.
  - Los contadores reflejan solo los documentos que pasan el filtro.
- **Subir.**
  - Botón → diálogo: cliente (fijo si ya se está en un cliente), tipo, archivo, vencimiento opcional, observaciones opcionales.
  - El documento siempre nace Pendiente.
  - Hay cuatro entradas: diálogo, pantalla completa, modal de la ficha del cliente y diálogo de la venta.
- **Reemplazar.**
  - Desde la fila abre el diálogo con cliente y tipo ya puestos.
  - Desde el Detalle navega a la pantalla completa.
  - El anterior queda dado de baja y su archivo se borra.
- **Verificar.** Un clic, sin confirmación. El parámetro `observaciones` existe y ninguna vista lo envía.
- **Rechazar.** Motivo obligatorio, hasta 500 caracteres. Tres interfaces: diálogo desde la fila, `textarea` en línea en el Detalle y `#rejectDocModal` en la ficha del cliente.
- **Eliminar.** Fila o Detalle, con el confirmador global. Baja lógica más borrado del archivo.
- **Vista previa.** Solo en el Detalle: fila → «Ver detalle» → «Ver documento». En las filas no hay botón de vista previa.
- **Descargar.** Fila, Detalle (dos enlaces) y diálogo de vista previa.

#### B5. Permisos

Instalación nueva; el script `scripts/sql/def01-permisos-documentales.sql` no lo leí.

| Rol | Ver (`viewdocs`) | Subir (`uploaddocs`) | Verificar / rechazar / eliminar | Reemplazar |
|---|---|---|---|---|
| SuperAdmin, Administrador, Gerente | Sí | Sí | Sí | Sí |
| Vendedor | Sí | Sí | No | No |
| Cajero, Contador, Repositor, Técnico | No | No | No | No |

**Asimetrías:**
- `verifydocs`, `rejectdocs` y `deletedocs` no se asignan por nombre de rol (Seeder:823-825). Se heredan de `clientes.update` (:745-751), con Vendedor excluido (:753).
- Reemplazar exige `uploaddocs` y `deletedocs` juntos (DC:149; `T/Integration/DocumentoClienteReemplazoPermisosHttpTests.cs:41-121`).
- El diálogo de subir se dibuja aunque el usuario no tenga `uploaddocs` (VD`Index_tw.cshtml:606-607`, fuera de todo `@if`). El de rechazar sí está condicionado (:788).
- Detalle, Descargar, Vista previa y las dos lecturas JSON solo piden `viewdocs`, en cualquier estado.

#### B6. Estados y transiciones

- Pendiente (siempre al subir) → Verificado o Rechazado.
- Rechazado → Verificado.
- Verificado → Rechazado, o → Vencido por el proceso diario.
- Vencido: ni verificar ni rechazar; solo reemplazar o eliminar.
- Reglas: `PuedeVerificarse` = Pendiente o Rechazado; `PuedeRechazarse` = Pendiente o Verificado (DS:55-56).
- Enum en `Models/Enums/EstadoDocumento.cs:6-12`.
- El usuario ve una etiqueta por documento y, en la vista agrupada, un resumen por cliente: Con vencidos > Con rechazados > Pendiente > Completo > Sin estado.
- Para crédito cuentan como obligatorios DNI, Recibo de sueldo y Servicio (`Helpers/DropdownConstants.cs:26-31`), y deben estar Verificados.

#### B7. Reglas que un rediseño no debe tocar

- **Validación de archivo.** `Helpers/DocumentoValidationHelper.cs`: extensiones `.pdf .jpg .jpeg .png .doc .docx`, 5 MB, firma por bytes, `NormalizePath`. La usan también `TicketService` y `MercadoLibreController`.
- **Tipo de entrega.** Lo decide el servidor por extensión y firma, no por el MIME guardado. Descarga siempre adjunta, sin caché; `nosniff`.
- **Integridad de archivos.** Nombre único con GUID, borrado tras confirmar la transacción, reversión de carga fallida (`T/Integration/DocumentoClienteIntegridadArchivosTests.cs`).
- **Auditoría de revisión.** `AuditarRevision`, en el mismo guardado.
- **Otros.** Bloqueo estático de `/uploads/documentos-clientes`; anti doble envío en cada POST; contrato JSON de `Upload` que usa la venta.

#### B8. Duplicados y posible código muerto

- **Tres interfaces para subir** (más la de venta): DOC-07, DOC-12, DOC-15 y DOC-16. Los tipos de documento están escritos a mano en `Views/Cliente/Details_tw.cshtml:1459-1464` y en `venta-create.js` (`TIPO_DOC_CLIENTE`).
- **Tres interfaces para rechazar:** DOC-08, DOC-11 y DOC-15.
- **Acciones sin interfaz:**
  - `VerificarTodos`, `VerificarBatch`, `RechazarBatch`: sin llamadores en vistas, JS ni e2e. Solo las tocan pruebas (`T/Unit/ClienteWizardUiContractTests.cs:323`, `T/Unit/BacklogResidualTests.cs:38-41`, pruebas de servicio).
  - `GetDocumentosByCliente`, `GetDocumentosPartial`: solo `T/Integration/DocumentosPorRolHttpTests.cs:49`.
- **Restos.**
  - `GetDocumentosPartial` usa `DateTime.UtcNow` y clases de Bootstrap Icons.
  - `DocumentoClienteViewModel.EstadoIcono` devuelve clases `bi-*`.
  - `UploadModel` se llena y la vista no lo usa.
  - `DS.GetAllAsync` (DS:83) no tiene llamadores en controladores.

#### B9. Pruebas que fijan contratos

- **`e2e-js/documento-cliente-modales.spec.js`** (lee las vistas reales):
  - Las cuatro vistas no pueden contener `role="dialog"`, `aria-modal` ni `<script>`; todo `<form method="post">` debe llevar `data-prevent-double-submit` (:208-214).
  - Literales `<dialog id="modal-cliente-@grupo.ClienteId"` y `<dialog id="modal-upload-documento"`.
  - Ids del diálogo de subir: `#form-upload-modal`, `#modal-upload-replaceId`, `#modal-upload-reemplazar`, `#modal-upload-validation-text`, `#modal-upload-reemplazo-nombre`, `#modal-upload-clienteId`, `#modal-upload-tipoDocumento`, `#modal-dropZone`, `#modal-archivoInput`, `#modal-filePreview`, `#btn-submit-upload-modal`, `#btn-submit-upload-label`.
  - Atributos `data-documento-abrir-cliente`, `-open-upload`, `-cerrar`, `-replace*`, `-rechazar`.
  - Nombres accesibles: «Rechazar documento», «Motivo del rechazo», «Se va a rechazar:».
  - Mensajes: «El cliente es obligatorio», «5 MB», «Formato no permitido», «Subiendo...».
  - Clases `documento-responsive-table--flat|--modal|--cards` sin desborde entre 900 y 1279 px.
  - En `Upload_tw`: `#archivoInput`, `#archivoInput-error` antes de `#dropZone`, `TempData["Error"]` una sola vez.
  - Avisos `toast-msg` antes de `<form id="filterForm"` y de `<section class="card-erp-panel-padded">`.
  - De la ficha del cliente: `#rejectDocModal`, `#rejectDocMotivo`, `#rejectDocMotivoError`, `#rejectDocModalConfirmBtn`, `#rejectDocModalCancelBtn`, `#rejectDocModalClose`, `data-cliente-reject-form`.
- **`e2e-js/documento-cliente-preview.spec.js`:** botón `data-documento-vista-previa`, `<dialog id="doc-preview-modal">`, bloque `@if (vistaEsImagen)`, `@tituloVista`, enlaces «Descargar» y «Abrir en pestaña», y los cinco mensajes de error.
- **.NET sobre HTML:**
  - `T/Integration/DocumentoClienteVistaPreviaHttpTests.cs:192-236`: `data-documento-vista-previa="/DocumentoCliente/VistaPrevia/{id}"`; exactamente dos `href` de descarga; `id="modal-rechazar-documento"`; `data-documento-rechazar=`.
  - `T/Integration/DocumentoClienteReemplazoPermisosHttpTests.cs:106-121`: `data-documento-replace-id`.
  - `T/Integration/DocumentoClienteRevisionHttpTests.cs:59-80`.
  - `T/Unit/ClienteWizardUiContractTests.cs:305-325`: firma y permiso de cada acción.
  - `T/Unit/NavegacionModulosTests.cs:37`.
- **De servicio:** `DocumentoClienteServiceTests` (54 casos), `DocumentoClienteIndexAgrupadoTests`, `DocumentoValidationHelperTests`, `ArchivosCamposValidacionTests`, `UploadsDocumentosClientesEstaticoHttpTests`.

#### B10. Defectos funcionales existentes

1. El validador del navegador acepta `.doc/.docx` (`wwwroot/js/documento-module.js:49`) y el servidor también. El texto y el `accept` dicen solo PDF, JPG y PNG, y esos formatos no tienen vista previa.
2. «Limpiar» es un enlace con un manejador que además reinicia y envía el formulario sin cancelar la navegación (`documento-module.js:23`): dos acciones a la vez.
3. El filtro de estado muestra los nombres crudos del enum (DC:610).
4. Se pre-renderiza un diálogo completo por cada cliente de la página.
5. «Vencidos» no significa lo mismo en el filtro (por fecha o por estado) que en el contador agrupado (solo por estado). Solo los Verificados pasan a Vencido; un Pendiente o Rechazado con fecha pasada nunca cambia.
6. El vencimiento corre a las 02:00 UTC (`Services/DocumentoVencidoBackgroundService.cs:14,88`), no con el reloj comercial.
7. `VerificarTodosAsync` no limpia el motivo de rechazo; la verificación individual y la de lote sí.
8. Subir, reemplazar y eliminar no dejan auditoría; solo verificar y rechazar.
9. Verificar no pide confirmación.
10. Reemplazar se comporta distinto según el origen: diálogo desde la fila, página completa desde el Detalle.
11. En la ficha del cliente, el enlace titulado «Ver documento» descarga (`Views/Cliente/Details_tw.cshtml:1057`).
12. La paginación dibuja todos los números de página.
13. Las vistas usan `asp-action` y además `@Html.AntiForgeryToken()`. Con los tag helpers activos (`Views/_ViewImports.cshtml`) es probable que el token salga duplicado; no lo comprobé en HTML servido.

#### B11. Límites

- **Clientes.** DOC-15 es de la ficha del cliente; solo comparte las acciones del controlador.
- **Ventas y Créditos.** DOC-14 y DOC-16; `Services/DocumentacionService.cs` y `Services/ValidacionVentaService.cs:338,399` deciden si la venta a crédito avanza.
- **Documentos (plantillas y contratos).** Es otro módulo: `Views/Documento`, `DocumentosConfig`, `documentos-abrir.js`, `documentos-firma.js`, `documentos-config.js`. Solo comparte `documentos-preview.js` y `documentos-module.css` para la vista previa.
- **Caja.** Sin relación.

---

### C. Qué no pude leer completo o no verifiqué

- **No leídos:**
  - `Services/PunitorioService.cs` (1101 líneas).
  - `Services/ConfiguracionMoraService.cs`.
  - Entidades `AcuerdoPago*`, `HistorialContacto`, `LogMora`, `DocumentoCliente`, `ConfiguracionMora`.
  - Los dos ViewModel de configuración de mora.
  - `Helpers/AutoMapperProfile.cs`.
  - Los parciales de `Views/ConfiguracionCliente/`.
  - `scripts/sql/def01-permisos-documentales.sql`.
  - `Helpers/Ayuda/CatalogoAyuda.cs`: mi búsqueda de «mora» y «documentación» no devolvió coincidencias, contra las 11 que había anotado antes; queda sin resolver.
- **Leídos solo en parte:**
  - Los cuatro CSS (`mora-module.css`, `mora-clientes.css`, `documentocliente-module.css`, `documentos-module.css`): cabecera y media queries.
  - `configuracion-general.js` y `credito-personal-config.js`: solo busqué `fetch`.
  - `e2e/pr75-mora-visual-evidence.spec.js`, `e2e-tx/*`, `smoke-readonly.spec.js` y los tests HTTP: selectores y nombres de casos, no el cuerpo.
  - `MoraServiceTests.cs` y `DocumentoClienteServiceTests.cs`: solo conteo y nombres.
- **Sin ejecutar.** No corrí ninguna prueba ni levanté la aplicación. Los defectos A10.13 y B10.13 y el estado de `AcuerdoActivo` salen de lectura estática.
- **Inferencias no confirmadas.**
  - Que registrar un contacto o una promesa deje la alerta como «leída» (depende de quién actualiza `UpdatedAt`).
  - Si el desplegable de crédito del acuerdo ofrece créditos en dólares que el servidor luego rechaza.
- **Método.** Usé Grep, Glob y Read, como pedía el encargo, y no codebase-memory-mcp pese al aviso de sesión. No escribí archivo de plan: no tengo herramienta de escritura y el encargo es de solo lectura.

---

## Parte 5. Clientes: arquitectura frontend y estándares web (agentes 6 y 8)

Clientes es una isla de estilos propios a medio converger con el canon del ERP, y casi todo su texto operativo queda por debajo de 16 px. El análisis es lectura estática sobre `main 37ec6c1c`: nada se midió en navegador, así que los tamaños salen de las reglas CSS y los recortes visuales quedan a confirmar con Playwright.

Los cinco problemas técnicos de mayor peso:

1. **Modales:** nueve capas `div role="dialog"` con cinco estrategias de foco distintas; el modal de límites no gestiona el foco.
2. **Filtros:** recargan la página completa al tipear o cambiar un select, y duplican el motor `erp-listado.js`.
3. **Teclado y etiquetas:** los resultados del buscador de garante no se pueden operar por teclado y seis campos de límite no tienen etiqueta.
4. **Tipografía:** celdas a 13 px; etiquetas, ayudas, errores y encabezados de tabla a 12 px; campos a 14,4 px.
5. **CSS del módulo:** `cliente-module.css` (3.267 líneas) define clases genéricas globales y redefine utilidades de Tailwind.

Convención de citas: `Index_tw:796` es `Views/Cliente/Index_tw.cshtml` línea 796 (igual para las demás vistas del módulo). Los `.css` están en `wwwroot/css/` y los `.js` en `wwwroot/js/`. Cualquier otra ruta es relativa a ``.

### Parte A. Arquitectura frontend

#### A.1 Inventario de componentes

Conteo por familia en las ocho vistas (por expresión regular, aproximado):

| Familia | Local o legacy | Canónico |
|---|---|---|
| Botones | 75 `btn btn-*` | 10 `btn-erp-*` (todos en Index_tw) |
| Alertas | 23 `.alert alert-*` | 0 `alert-erp` |
| Tarjetas | 42 `.card` | 0 `card-erp` |
| Pastillas | 35 `.chip` | 36 `badge-erp` |

No hay ningún uso de `erp-legible`, `erp-listado`, `erp-tabla-columnas`, `data-erp-cards`, `.erp-menu` ni `.erp-dialogo` en `Views/Cliente`.

| Componente | Dónde | Variantes | Estado | Qué conviene |
|---|---|---|---|---|
| Encabezado de pantalla | Index_tw:220 (h1 solo para lector); Details_tw:283-294; Create_tw:26-31; Edit_tw:38; Delete_tw:34-39; _ClienteFormPartial:31-51; _LimitesPorPuntajeModal_tw:9-20 | 4 | Local (`.page-head`, `.page-title`, cliente-module.css:246) | Centralizar en `.erp-encabezado` (erp-legible.css:149) |
| Pestañas de módulo | Views\Shared\_Layout.cshtml:397; Helpers\NavegacionModulos.cs:81-95 | 1 | Canónico | Conservar |
| Barra de acciones | Index_tw:255-272; Details_tw:306-309, 780-782 | 2 familias de botón | `btn-erp-*` canónico con `.btn-sm` local (cliente-module.css:669); `btn btn-*` legacy (cliente-module.css:579) | Reemplazar `btn btn-*` por `btn-erp-*`; eliminar `.btn-xs` |
| Filtros | Index_tw:301-410; pastillas de filtros activos Index_tw:433-472 | 1 | `filter-panel-erp` canónico, `.cliente-filter-*` y motor locales (cliente-index.js:16-29) | Reemplazar el motor por `erp-listado.js`; pastillas a `.erp-listado__aplicados` |
| Tabla del listado | Index_tw:493-835 | 1 | Híbrido: `table-erp-wrapper` canónico, `.tbl` local (cliente-module.css:1225) | Centralizar en `.erp-listado__tabla` / `.erp-tabla` (erp-legible.css:461) |
| Tablas de la ficha | Details_tw:931-957, 980-1013 | 2 | Local | Centralizar; faltan `scope`, `caption` y región |
| Tarjetas móviles | Index_tw:853-1071 | 1, con el marcado de la tabla repetido | Local | Reemplazar por `<table data-erp-cards>`, verificando antes que soporte casilla de selección y menú |
| Paginador | Index_tw:1231-1290; cliente-module.css:2992-3060 | 2 (números y compacto hasta 640 px) | Local | Reemplazar por `.erp-listado__paginas` |
| Barra de selección | Index_tw:1085-1147; cliente-index.js:198-382; cliente-module.css:3105-3201 | 1 | Local registrado | Conservar la lógica; alinear el aspecto con `.erp-barra-accion` (erp-legible.css:545) |
| Menú de fila | Index_tw:796-835 (fila), 1032-1071 (tarjeta) | 2 | Local, sobre `<details>` | Reemplazar por `.erp-menu[popover]` (shared-components.css:962) |
| Drawer de alta y edición | _ClienteModal:3; _ClienteFormPartial:31-160; cliente-modal.js:772 | 1 | Motor `formularioModal` canónico; cáscara `.overlay` / `.drawer-*` local | Conservar el motor; llevar la cáscara a `<dialog>` |
| Modales | Details_tw:631, 1117, 1173, 1208, 1315, 1407, 1433; _LimitesPorPuntajeModal_tw:6 | 8 capas manuales, más 4 `<dialog>` nativos compartidos | Local; el REGISTRY §6 ya lo lista como duplicación | Reemplazar por `<dialog class="erp-dialogo erp-legible">`; eliminar `#referenciaBajaModal` y `#rejectDocModal` |
| Pestañas de la ficha | Details_tw:423-445; cliente-details.js:239-368 | 1 | Marcado correcto, lógica local | Centralizar en `data-tabs-teclado` (shared-ui.js:385-390) |
| Solapas y pasos del formulario | _ClienteFormCampos:83-149; cliente-modal.js:43-56; cliente-form.js:20-33 | 2 (solapas en edición, pasos en alta) | Local | Centralizar las solapas en `data-tabs-teclado` |
| Campos | _ClienteFormCampos:156-464; cliente-module.css:684-850 | 3 familias (`.field`, `cdc-*` en Views/Shared/_CompletarDatosClienteModal.cshtml:5-32, `inv-control` en Inventario) | Local | Centralizar en `.erp-campo` (erp-legible.css:350) |
| Anfitriones del formulario | Drawer con pasos (alta), drawer con solapas (edición), páginas Create_tw:33 y Edit_tw | 3 | Local | Centralizar la lógica común de cliente-modal.js y cliente-form.js |
| Alertas | `.alert` en Index_tw:191-210, Details_tw:254-258, 393-413, Delete_tw:41, 85, 92, 101; cliente-index.js:31-49; cliente-garante.js:70, 74 | 3 (clase local, clases Tailwind armadas en JS, `alert()` nativo) | Local | Reemplazar por `alert-erp*` (shared-components.css:788) y `catalogo:toast` (shared-ui.js:184) |
| Pastillas de estado | `.chip` (cliente-module.css:1087) junto a `badge-erp` | 2 | Local y canónico mezclados | Centralizar en `badge-erp` |
| Datos y métricas | `.kpi` Details_tw:314-340; `.minimetric` Index_tw:967-994, Details_tw:801, Delete_tw:79-81; `dl.kv` Details_tw:702-709, 823, Delete_tw:62-70 | 3 | Local | Centralizar en `.erp-datos` (erp-legible.css:274) |
| Estados vacíos | Index_tw:1156-1223; `.ph` en Details_tw:961, 1017 | 2 | Local | Reemplazar por `.erp-vacio` (erp-legible.css:671) |
| Secciones plegables | Details_tw:864-872, 921-928; cliente-details.js:38-50, 383-392 | 1 | Local (botón y JS) | Reemplazar por `<details>`, como Views\Catalogo\_ProductoFormulario.cshtml:296 |
| Ayudas | `.hint` (cliente-module.css:833); `.help-list` Create_tw:73-78; tarjeta "Recordá" _ClienteFormPartial:122-135; `title=` Index_tw:643, 659, 683, 702 | 4 | Local | Conservar `.hint` dentro de `.erp-campo`; eliminar `title=` como única vía al dato truncado |
| Subida de archivo | Details_tw:1433-1501; cliente-details.js:561-629 | 2 (ficha y DocumentoCliente) | Local duplicado | Centralizar en `DocumentoClienteModule.initDropzone` (documento-upload-modal.js:27) |
| Buscador de garante | Details_tw:649-650; cliente-garante.js:111-163 | 1 | Local | Reemplazar por el patrón de localidad-buscador.js:49-70, 151 |
| Impresión | Details_tw:306, que llama a `window.print()` en csp-actions.js:46 | Sin hoja de impresión | Falta | Agregar `@media print` al CSS del módulo (ERP-UI-STANDARD §8 bis) |

Sobre la fila de impresión: `cliente-module.css` no tiene `@media print` y `layout.css:803` solo oculta `.cot-enc`. Los paneles de pestañas inactivos llevan `hidden`, así que se imprimiría solo el activo.

#### A.2 Tipografía y contraste

Prácticamente todo el texto operativo está por debajo de 16 px. En el marcado hay 55 `text-xs` y 44 `text-sm` contra 5 `text-base`.

| Tamaño | Qué texto | Regla |
|---|---|---|
| 12 px | Etiquetas de campo, ayudas, errores de campo | cliente-module.css:684-690, 833-837, 839-850 |
| 12 px | Encabezados de tabla, pastillas, ítems del menú de fila | cliente-module.css:1339, 1087-1099, 1509 |
| 12 px | Paginador, contador de resultados, etiquetas de filtro | cliente-module.css:2992, 3026, 3050, 309, 911 |
| 12 px | Etiqueta y pie de KPI, migas, `.sec-sub`, celdas de tabla en móvil | cliente-module.css (la tabla, en :2662) |
| 12,8 a 13 px | `.btn-sm`, `.kv dt`, celdas de tabla, `text-xs` | cliente-module.css:669-674, 1229, 145-147; theme-ml.css:64 |
| 13,1 a 13,8 px | Pestañas, `.kv dd`, listas de ayuda | cliente-module.css:2071, 2811-2815 |
| 14 a 14,7 px | Campos (14,4), alertas, `text-sm`, nombre en la tabla | cliente-module.css:696-706, 141-143, 1394 |
| 15,2 px | Títulos de sección | `.sec-title` |
| 16 px o más | Título de vacío, valor de minimétrica, título de página | cliente-module.css:246 |

- **Bajo el piso de 13 px del estándar §6:** todo el grupo de 12 px, que incluye los errores de validación y los encabezados de tabla.
- **Celdas de tabla:** 13 px, cuando el estándar pide 15.
- **Campos:** 14,4 px en 768 px o más. En teléfono ya los sube a 16 px una regla global con `!important` (erp-responsive-system.css:58-63); corregir la base quitaría esa dependencia.
- **Mayúsculas sostenidas:** encabezados de tabla (cliente-module.css:1339-1343) y rótulos `text-xs uppercase` (Details_tw:818; _ClienteFormPartial:86, 100; Create_tw:60).
- **Tokens de escala:** de `--erp-fs-*` solo se usa `--erp-fs-min`.

El contraste por token es correcto; el riesgo es gris más tamaño chico. `.muted` y `.muted-2` apuntan a `--erp-fg-2` y `--erp-fg-3` (cliente-module.css:14-52), declarados en torno a 9:1 y 7,5:1 (theme-ml.css:40-43). `--erp-fg-4`, destino de `text-slate-600` (theme-ml.css:71-74), ronda 6,4:1 y queda bajo el 7:1 del estándar. Las relaciones salen del comentario del token; no las medí.

`muted-2` aparece 35 veces en la ficha y 12 en el listado, casi siempre a 12 o 13 px y sobre dato operativo:

- porcentaje de riesgo (Index_tw:738-748);
- segundo dato de contacto (Index_tw:701);
- saldo usado y límite asignado (Details_tw:797);
- puntaje manual frente al automático (Details_tw:809).

Además, el ícono de orden lleva `opacity: .7` (cliente-module.css:1327-1330).

#### A.3 Duplicación

**JavaScript**

- **Motor de listado:** cliente-index.js:16-29 envía el formulario entero; `erp-listado.js` ya hace búsqueda parcial con `AbortController`, `aria-busy` y foco conservado.
- **Capas modales, cinco estrategias:**
  - `formularioModal` (cliente-modal.js:772);
  - `capaModal` más Escape propio (cliente-garante.js:90, 106-108; cliente-details.js:20-36, 553-559);
  - trampa de foco a mano y sin `inert` (cliente-referencias.js:24-36, 266-276);
  - ninguna gestión (cliente-index.js:51-55, 130-146);
  - `<dialog>` nativo (cliente-actualizar-datos.js:59).
- **Pestañas:** cliente-details.js:239-368 reimplementa lo que da `data-tabs-teclado`; cliente-modal.js:43-56 y cliente-form.js:20-33 son una tercera y cuarta versión, sin teclado.
- **Copia literal entre cliente-modal.js y cliente-form.js:** `updatePreview` (58-72 y 35-55), `validarMontos` (74-89 y 57-76), `toggleSection`, `marcarSolapa` e `iniciarValidacionEntreSolapas`.
- **Formateadores:** `formatMoney` en cliente-details.js:417-424 y `numero()` en cliente-index.js:256-258, frente a `TheBury.formatCurrency` (shared-ui.js:11).
- **Confirmadores:**
  - `#referenciaBajaModal` (cliente-referencias.js:233-242) frente a `confirmAction` (shared-ui.js:300);
  - `#rejectDocModal` (cliente-details.js:482-542) frente a `confirmActionWithNote` (shared-ui.js:317);
  - `window.confirm` y `alert()` nativos en cliente-garante.js:52, 70, 74.
- **Zona de arrastre y validación de archivo:** cliente-details.js:561-629 frente a `DocumentoClienteModule`.
- **Cabecera CSRF armada a mano:** cliente-garante.js:58, 170 y cliente-referencias.js:14-19.
- **Escape a nivel documento:** cinco escuchas propias (cliente-index.js:173-186, cliente-garante.js:106-108, cliente-referencias.js:266-276, cliente-details.js:553-559, cliente-form.js:121-135), además de la base (modal-form-base.js:350-352). La de cliente-form.js navega fuera de una página completa.
- **Acoplamiento:** la ficha carga `cliente-index.js` solo para abrir el modal de límites (Details_tw:1504-1512).

**CSS**

- **Clases genéricas sin raíz de módulo:** `cliente-module.css` tiene 359 selectores de clase de primer nivel, la mayoría como `.card`, `.btn`, `.field`, `.label`, `.alert`, `.chip`, `.tbl`, `.tab`, `.overlay`, `.modal`, `.shell`, `.muted`. Contradice el estándar §12. Solo se carga en vistas de Clientes (_ClienteModuleStyles:2), así que el riesgo es que pisen a los componentes compartidos que se renderizan ahí.
- **Variables genéricas en `:root`:** `--bg`, `--card`, `--line`, `--text`, `--muted`, `--primary`, `--ok`, `--warn`, `--bad` (cliente-module.css:14-52).
- **Utilidades de Tailwind redefinidas fuera de capa:** `.text-slate-200` (:133), `.text-slate-400` (:137), `.text-sm` (:141), `.text-xs` (:145) y `.sr-only` (:113-122). Contradice el estándar §10.
- **Selector global:** `[hidden]{display:none !important}` (:109-111).
- **`!important`:** cinco, en :106, :110, :2015, :2734 y :2777.
- **`.btn` definida cuatro veces:** cliente-module.css:579, caja-module.css:438, credito-module.css:291 y mercadolibre1-module.css:60.
- **Modificador local sobre componente compartido:** `.btn-sm` sobre `btn-erp-*` (Index_tw:261, 270, 1101-1141).

#### A.4 Deuda

- **CSP:** en `Views/Cliente` no hay `<script>` en línea, manejadores `on*=` ni bloques `<style>`. Nada choca hoy.
- **`style=""`:** 181 atributos (Details_tw 119, Delete_tw 16, Create_tw 11, Edit_tw 11, _ClienteFormCampos 8, _ClienteFormPartial 8, _LimitesPorPuntajeModal_tw 7, Index_tw 1). Los permite `style-src-attr 'unsafe-inline'` (Security\Csp.cs); se romperían si esa excepción se cierra. También hay estilos en línea dentro de cadenas JS (cliente-garante.js:118, 123, 160).
- **`<style>` en línea con nonce** en dos parciales que consume el módulo: Views\Shared\_ActualizarDatosClienteModal.cshtml:3-13 y Views\Shared\_CompletarDatosClienteModal.cshtml:5-32.
- **Clase excluida:** `max-w-64` en Index_tw:680 no tiene efecto (tailwind-input.css:16). Es el único caso en el módulo.
- **`border-red-500` neutralizado** por la regla global (tailwind-input.css:62-64): el borde de error de montos no se pinta (cliente-modal.js:74-89; cliente-form.js:57-76), ni el del aviso armado en cliente-index.js:31-49.
- **`.btn-xs` sin regla base:** se usa en el paginador (Index_tw:1239) y solo aparece como selector en erp-responsive-system.css:76.
- **Clases Tailwind armadas en cadenas JS:** dependen de `@source "../js/**/*.js"` (tailwind-input.css:9). Están en cliente-index.js:31-49, 130 y cliente-details.js:561-604.
- **Marcado sin uso real:** solapa "Referencias" oculta y su panel con texto de relleno (_ClienteFormCampos:128, 387-394).

### Parte B. Modern Web Guidance

**Guías consultadas:** se obtuvieron las 16; ninguna falló.

- **Leídas completas:** `forms`, `required-field-feedback`, `accessible-error-announcement`, `autofill-address-form`, `dialog`, `platform-controls-dismiss-dialog`, `responsive-table`, `typography`, `respect-os-text-scale`, `content-first-noise-reduction`, `form-factor-adaptation`.
- **Leídas en parte:** `menu`, `tabs` y `accessibility` (secciones centrales y listas de qué hacer y qué evitar).

**Baseline:**

- **Ampliamente disponibles:** `<dialog>` con `showModal()`, `inert`, `:user-invalid`, `:has()`, `<details>` y las consultas de contenedor.
- **Popover:** todavía es "recién disponible" (enero de 2025), pero el proyecto ya lo adoptó como canon (`.erp-menu[popover]`, `PlanillasMenu` en esta misma pantalla).
- **No proponer como dependencia:** `closedby`, `command` / `commandfor`, `focusgroup`, posicionamiento por ancla en CSS, `hidden="until-found"` ni `<meta name="text-scale">`.

Todas las alternativas de la tabla son compatibles con la CSP: no requieren scripts ni estilos en línea.

| Hallazgo | Evidencia | Guía | Alternativa nativa |
|---|---|---|---|
| Nueve capas `div role="dialog"` (7 en la ficha, límites y drawer) con foco, Escape e `inert` reimplementados | Details_tw:631, 1117, 1173, 1208, 1315, 1407, 1433; _LimitesPorPuntajeModal_tw:6; _ClienteModal:3 | `dialog` | `<dialog>` con `showModal()`. Ya existen `.erp-dialogo` y su `::backdrop` (erp-legible.css:616, 631). Cierre por clic en el fondo con un escucha, no con `closedby` |
| El modal de límites no mueve el foco, no lo contiene ni lo devuelve | cliente-index.js:51-55, 130-146 | `dialog` | Igual que arriba; `autofocus` en el primer control |
| Nombre accesible del modal desligado del título visible | Details_tw:1433-1439; _ClienteModal:3 frente a _ClienteFormPartial:42 | `dialog` | `aria-labelledby` al `h2` |
| "Cargando formulario..." sin región de estado | _ClienteModal:7-12 | `accessible-error-announcement` | `role="status"` en un contenedor presente desde el inicio |
| Resultados de garante: `div` con solo `click`, sin foco ni roles; "Buscando" y "Sin resultados" no se anuncian | cliente-garante.js:118, 123, 131-160 | `accessibility` | `<button type="button">` por resultado y contenedor `role="status"`, o el combobox de localidad-buscador.js |
| Seis campos numéricos sin etiqueta | _LimitesPorPuntajeModal_tw:43, 49-55 | `forms` | `<label for>` sobre "Puntaje N" o `aria-labelledby` |
| Errores con `alert()` nativo y contenedores de error sin rol | cliente-garante.js:70, 74; Details_tw:662, 1453; _LimitesPorPuntajeModal_tw:25-26 | `accessible-error-announcement` | Mensaje en el propio modal con `role="alert"` |
| `role="alert"` junto con `aria-live="polite"` | Index_tw:188; Details_tw:251 | `accessible-error-announcement` | Uno solo: `role="status"` para éxito, `role="alert"` para error |
| Error sin asociar al campo; `aria-invalid` se quita en vez de pasar a `false` | _ClienteFormCampos:452; Details_tw:1407-1431; cliente-modal.js:74-89, 253-280 | `accessible-error-announcement` | `aria-describedby` al mensaje y `aria-invalid="true"` / `"false"` sincronizados |
| Obligatorios sin `required` ni `aria-required`; el `*` no está oculto ni explicado | _ClienteFormCampos (campos con `span.req`); Details_tw:1140, 1148 | `required-field-feedback` | `aria-required="true"` en el marcado (como Views/Catalogo/_ProductoFormulario.cshtml:60), `aria-hidden` en el `*` y una leyenda. `:user-invalid` donde ya hay `required` nativo (Details_tw:1141, 1149, 1353, 1366, 1395) |
| Filtros que se envían solos y recargan la página; no hay botón de envío | cliente-index.js:16-29; Index_tw:301-410 | `forms` | `form[data-listado]` con `erp-listado.js` y un botón de envío real |
| `autocomplete` inconsistente: `off` en CUIL, teléfono y localidad; sin declarar en apellido, nombre, nacimiento, email, código postal y domicilio | _ClienteFormCampos:183-193, 201-212, 273, 295-307, 316-331 | `autofill-address-form`, `forms` | Una sola política declarada. La guía apunta a quien carga sus propios datos; acá el operador carga los de un tercero, así que corresponde `off` uniforme |
| Faltan teclados numéricos | _ClienteFormCampos:292-296, 321 | `forms` | `inputmode="numeric"` en código de área y código postal |
| Menú de fila sobre `<details>`: posición absoluta dentro de un contenedor que recorta, sin anillo de foco, y Escape no devuelve el foco | cliente-module.css:1211-1218, 1486-1497, 1523-1527; cliente-index.js:57-63, 179-182 | `menu` | `button popovertarget` con `div.erp-menu popover="auto"`. Un solo menú por tabla, como Views\Catalogo\_Productos.cshtml:142 |
| Solapas del formulario: `tablist` sin nombre y paneles sin `aria-labelledby` en edición; `aria-label` sobre un `div` sin rol en alta; sin flechas ni `tabindex` rotativo | _ClienteFormCampos:83, 84-139, 156; cliente-modal.js:43-56; cliente-form.js:20-33 | `tabs` | `data-tabs-teclado` más `aria-label`; en alta, `role="group"` o lista de pasos con `aria-current="step"` |
| Tablas de la ficha sin `scope`, sin `caption` y con desplazamiento no alcanzable por teclado | Details_tw:931-941, 980-990 | `responsive-table` | `th scope="col"`, `<caption class="sr-only">` y contenedor `role="region" tabindex="0" aria-label` |
| Orden de columna sin `aria-sort` | Index_tw:547-579 | `responsive-table` | `aria-sort` en el `th` ordenado |
| Tabla y tarjetas como dos marcados paralelos | Index_tw:515-835 y 859-1071 | `responsive-table` | Una sola tabla con `data-erp-cards` |
| Columnas en px con `table-layout: fixed`, elipsis y `title=` como única vía al dato | cliente-module.css:1225-1275, 1403-1404; Index_tw:643, 659, 683, 702 | `respect-os-text-scale` | Anchos en `rem` o `ch`, y ajuste de línea en nombre y contacto |
| Quiebres por ancho de ventana; el formulario vive en un drawer más angosto que la ventana | cliente-module.css:2715, 2848 y resto; una sola `container-type` (:497) | `form-factor-adaptation` | Consultas de contenedor (`@container`, variantes `@md:` de Tailwind 4) |
| Objetivos táctiles chicos: paginador de 28 px visible entre 641 y 899 px, `.btn-sm` de 36 px, pastillas de filtro de unos 24 px (calculado) | cliente-module.css:3018-3029, 3053-3060, 669-674, 1069-1099 | `accessibility`, `form-factor-adaptation` | `@media (pointer: coarse)` con mínimo de 44 px, como ya hace `.cliente-marca` (:3138-3143) |
| Foco con `outline: none` y solo `box-shadow` | cliente-module.css:712-716, 1523-1527 | `accessibility` | `:focus-visible` con `outline` real, que sobrevive a colores forzados |
| Íconos decorativos sin `aria-hidden`: 15 de 96 en la ficha; 0 en Create_tw, Edit_tw, Delete_tw y límites (Index_tw: 47 de 47) | Details_tw:427-445, 254, 258 entre otros | `accessibility` | `aria-hidden="true"` |
| Títulos falsos y niveles desordenados | _ClienteFormCampos:157, 249, 288, 345, 399; Details_tw:502, 561; Create_tw:72 | `accessibility` | `h2` / `h3` reales, sin `aria-level` |
| `aria-label` sobre `div` sin rol; pastillas cuyo nombre accesible no contiene el texto visible | Index_tw:255-256, 433, 1253, 436-469 | `accessibility` | `role="group"` o lista; texto visible dentro del nombre |
| Archivo: `input` transparente cuyo `aria-label` pisa la etiqueta visible | Details_tw:1468-1470 | `forms` | `<label for>` visible; el arrastre como mejora |
| Plegables con botón y JS | Details_tw:864-872, 921-928 | `content-first-noise-reduction` | `<details>` / `<summary>` |
| Texto de relleno | _ClienteFormPartial:141; Create_tw:43; _ClienteFormCampos:387-394 | `content-first-noise-reduction` | Eliminar |
| Escala tipográfica bajo 16 px y mayúsculas sostenidas (detalle en A.2) | cliente-module.css:684-850, 1229, 1339 | `typography` | Tokens `--erp-fs-*` (theme-ml.css:51-57); `text-wrap: balance` en títulos |

El teléfono en dos campos y el CUIL en tres (_ClienteFormCampos:179-199, 292-313) van contra la preferencia de `forms` por un campo único. El del teléfono es una decisión de negocio documentada, así que no lo propongo como cambio.

### Qué no verifiqué

- **Navegador:** no hubo ejecución. Quedan a confirmar con Playwright el recorte del menú de fila, las alturas reales de botones y pastillas, el reflujo a 320 px, el zoom al 200 % y el contraste efectivo.
- **Archivos no abiertos:** `erp-tabla-columnas.*`, `erp-table-cards.*` (una sola línea), `palette.css`, `telefono-cliente.js`, `cliente-cuil.js`, las vistas de `Views/DocumentoCliente` y `Views/ClienteReferencia/_ClienteReferenciasLista.cshtml`.
- **Archivos leídos en parte:** `Details_tw` (faltan 504-625 y 1028-1110), `cliente-modal.js` (300-540), `cliente-module.css` (varios tramos intermedios), el cuerpo de `Edit_tw` y `shared-ui.js:385-445`. Por esto último no sé si `data-tabs-teclado` cubre la persistencia por hash que hoy hace cliente-details.js.
- **Efecto lateral:** el CLI de Modern Web Guidance dejó cinco archivos `mwg-guide-*.md` en la carpeta temporal del equipo. En el repo no modifiqué nada.

---

## Parte 6. Créditos, Mora y Documentación: arquitectura frontend y estándares web (agentes 6 y 8)

Solo Créditos repite el patrón de Clientes; Mora y Documentación tienen deudas distintas. Todo sale de lectura estática: nada está verificado en navegador y no modifiqué ningún archivo.

- **Créditos:** repite Clientes casi completo en CSS (misma familia de clases genéricas globales, 218 `style=""`, textos a 12 px). No lo repite en modales: los tres son `<dialog>` nativos. Suma problemas propios en impresión, resúmenes de importes y formateadores.
- **Cobranza y mora:** no repite Clientes. Usa componentes canónicos, tiene 0 `style=""` y no tiene JS propio (`wwwroot/js/mora-*.js` no existe). Su deuda es de escala tipográfica, piezas armadas a mano y una ficha con hero.
- **Documentación:** caso mixto. Diálogos nativos y `row-action` canónico, pero con motor propio de tabla a tarjetas, 13 `!important`, hero en dos pantallas y un `<dialog>` por cliente.

El repo está en `main` 54e366f1, no en 37ec6c1c (que es ancestro).

### 1. Créditos

#### 1.1 Inventario de componentes

- **Encabezado de pantalla (local, reemplazar por `.erp-encabezado`).** Enlace de volver + `.page-head` + `h1.page-title` con `style="font-size:1.4rem"`. Solo cuatro pantallas usan el contenedor `.cred-t3`; Recibo, Documento de prueba, ConfigurarVenta e Index no.
  - `Views/Credito/Details_tw.cshtml:117-127`
  - `Views/Credito/PagarCuota_tw.cshtml:24-33`
  - `Views/Credito/AdelantarCuota_tw.cshtml:22-31`
  - `Views/Credito/CuotasVencidas_tw.cshtml:61-70`
  - `Views/Credito/ReciboDolares_tw.cshtml:21-29`
- **Botones (legacy, reemplazar por `btn-erp-*`).** `btn btn-*` más variantes locales `btn-soft`, `btn-amber`, `btn-warn`, `btn-lg`, `btn-block`.
  - `Views/Credito/Index_tw.cshtml:113,136,142,315,367,375`
  - `Views/Credito/Details_tw.cshtml:149-161,591-656`
  - `Views/Credito/PagarCuota_tw.cshtml:270-279`
- **Alertas (local, tres variantes; reemplazar por `alert-erp-*`).** `.alert alert-ok/bad/warn/info`, `.mora-banner` y `.apt-card.is-no.cred-mora`.
  - `Views/Credito/Index_tw.cshtml:73,80,88-117`
  - `Views/Credito/Details_tw.cshtml:168-181,223-236`
- **Filtros (local, reemplazar por `filter-panel-erp` + `erp-listado.js`).** `form#filterForm.credito-filterbar` por GET con recarga completa y sin paginador. El buscador no es `type="search"`, el `<select>` de estado imprime el enum crudo y los importes solo tienen placeholder y `aria-label`.
  - `Views/Credito/Index_tw.cshtml:120-195` (detalle en 131, 162, 180-186)
- **Pestañas internas Cartera / En mora (local, conservar y completar).** El tablist usa `data-tabs-teclado` canónico, pero los paneles no tienen `role="tabpanel"` ni `aria-labelledby`, y los tabs no tienen `id`.
  - `Views/Credito/Index_tw.cshtml:202-216` (tablist), `219` y `325` (paneles)
- **Acordeón de cliente y de crédito (local, reemplazar por `<details>` / `.erp-plegables`).** `button.cli-head[aria-expanded]` con JS propio; el resumen de saldo y vencidas está en `aria-hidden="true"`. `button.credit-head` contiene `<div>`, que es HTML inválido.
  - `Views/Credito/Index_tw.cshtml:253-288`
  - `Views/Credito/_PanelClientePartial.cshtml:114-144`
- **Tablas (local, cuatro variantes; centralizar en `.erp-tabla`).**
  - `.tbl.cred-cuotas` es la mejor: `scope`, región con nombre y `tabindex`, tarjetas por container query. `Views/Credito/Details_tw.cshtml:263-358`
  - `.tbl.cred-vencidas` con `<tfoot>` y fondos en `style`. `Views/Credito/CuotasVencidas_tw.cshtml:122-222`
  - `.cuota-tbl` sin `scope` y con `th style="width:36px"`. `Views/Credito/_PanelClientePartial.cshtml:148-160`
  - `.punitorio-table` de 10 y 8 columnas. `Views/Credito/_PunitorioCuotaDetallePartial.cshtml:286-351,366-411`
- **Tablas del documento de prueba en dólares (defecto, reemplazar).** Usan `table-wrap` y `r`, que ningún CSS define; `.r` solo existe bajo `.cuota-tbl`. Las columnas numéricas no alinean a la derecha y no hay contenedor con scroll.
  - `Views/Credito/DocumentoPruebaDolares_tw.cshtml:74-85,96-112`
  - `wwwroot/css/credito-module.css:2253-2254`
- **Modales (local sobre base nativa, centralizar en `.erp-dialogo`).** Tres `<dialog class="cred-dlg">` con `aria-labelledby`, `aria-describedby`, `autofocus` y `data-prevent-double-submit`.
  - `Views/Credito/Details_tw.cshtml:583,608,635`
  - `wwwroot/css/credito-pantallas.css:131-140`
  - `wwwroot/js/credito-details.js:18-38`
- **Formularios de cobro (local, conservar la estructura y migrar a `.erp-campo`).**
  - El importe usa `type="text" inputmode="decimal"`, la mejor variante del módulo. `Views/Credito/PagarCuota_tw.cshtml:158-233`
  - El botón «Confirmar pago» vive fuera del `<form>` vía `form=`, nace `disabled` y no repite el importe. `Views/Credito/PagarCuota_tw.cshtml:270-278`, `Views/Credito/AdelantarCuota_tw.cshtml:218-222`
  - El `<select>` de medio de pago con cuatro opciones fijas está copiado en cuatro vistas de Créditos y una de Mora: `PagarCuota_tw.cshtml:208-213`, `AdelantarCuota_tw.cshtml:167-172`, `_PanelClientePartial.cshtml:268-273`, `ConfigurarVenta_tw.cshtml:282-288` (todas en `Views/Credito/`) y `Views/Mora/FichaCliente.cshtml:465-470`.
- **Resúmenes de importes (local, al menos seis variantes; centralizar en `.erp-datos` / `.erp-total` / `.erp-cuenta` / `.erp-moneda`).** `dl.kv`, `.cred-facts`, `.cred-preview .cred-total`, `.result-card`, `.kpi`, `.minimetric`, `.pay-resumen`, `.punitorio-summary`.
  - `wwwroot/css/credito-module.css:223-247,1434-1444`
  - `wwwroot/css/credito-pantallas.css:143-150`
- **Recibos e impresión (local, incompleto).**
  - `data-action="print"` canónico en `Views/Credito/Details_tw.cshtml:149` y `Views/Credito/CuotasVencidas_tw.cshtml:74`.
  - La única hoja de impresión es `wwwroot/css/credito-pantallas.css:163-171`. Oculta sidebar y acciones, pero no fuerza texto oscuro ni quita fondos, como sí hace `wwwroot/css/venta-detalle.css:326-331`. El texto claro quedaría sobre papel blanco.
  - `Views/Credito/ReciboDolares_tw.cshtml` no tiene botón de imprimir ni está bajo `.cred-t3`, así que esas reglas no lo alcanzan.
- **Panel de punitorios (local, conservar).** Botón con `aria-expanded`/`aria-controls` y panel con `aria-busy`, bien resuelto. Los formularios de aplicar y anular no tienen `data-prevent-double-submit`.
  - `Views/Credito/Details_tw.cshtml:310-320,363-370`
  - `Views/Credito/_PunitorioCuotaDetallePartial.cshtml:121-128,225-233`
- **`_ConfigurarVentaEmbebida` (local).** Mismo juego de clases y 31 `style=""`, incrustado en el asistente de venta.
  - `Views/Credito/_ConfigurarVentaEmbebida.cshtml:32-406`

#### 1.2 Tipografía y contraste

La utilidad `text-xs` rinde 13 px y `text-[11px]` también, por `wwwroot/css/theme-ml.css:63,84`. `credito-module.css` usa su propia escala, con 41 declaraciones a `--erp-fs-min` (12 px).

Todas las líneas de esta tabla son de `wwwroot/css/credito-module.css`, salvo las de `credito-pantallas.css` (misma carpeta).

| Elemento | Tamaño real | Estándar | Líneas |
|---|---|---|---|
| Etiquetas `.label`, ayudas `.hint`, errores `.err-text`, chips | 12 px | 14 / 13 | 398-404, 511-524, 535-545 |
| Encabezado de tabla | 12 px en mayúsculas | 13 | 676-692 |
| Celdas `.tbl` | 14 px | 15 | 676-692 |
| Celdas `.cuota-tbl` | 13,1 px | 15 | no releída; cifra del barrido de tamaños |
| Celdas en contenedor ≤ 66rem | 12,8 px | 15 | `credito-pantallas.css:71` |
| Campos `.field` | 14,4 px | 16 | 410-420 |
| Botones `.btn` / `.btn-sm` | 14 px y 42 px de alto / 12,8 px y 34 px | 16 y 40-44 | 291-389 |
| `dl.kv` (rótulo / valor) | 12,8 / 13,8 px | 14 / 16 | 1434-1444 |
| Total a cobrar | 24 px y 22,4 px | 28 | `credito-pantallas.css:147,149` |
| Valor KPI | 27,2 px | 28 | 234-241 |

Datos operativos atenuados:

- **Importes en dólares y equivalentes** van con `text-xs muted-2` (13 px, `--erp-fg-3`, unos 7,5:1).
  - `Views/Credito/Index_tw.cshtml:108,361,390`
  - `Views/Credito/Details_tw.cshtml:301,326,330,334`
  - `Views/Credito/CuotasVencidas_tw.cshtml:101,188`
- **Opacidad sobre datos:**
  - Días de atraso al 80 %, corregido solo bajo `.cred-t3`: `wwwroot/css/credito-module.css:2455-2462`.
  - Pie de pago múltiple vacío al 60 %: `wwwroot/css/credito-module.css:2316`.
  - Vista previa de importes al 75 % mientras no es válida: `wwwroot/css/credito-pantallas.css:152`.
  - Botón deshabilitado al 45 %: `wwwroot/css/credito-module.css:309-313`.
  - Filas pagadas con `opacity-60`: `wwwroot/js/credito-index.js:598`.
- **Mayúsculas sostenidas** en `.kpi-label`, encabezados de tabla, `.result-label`, `.mm-label`, `.pr .l` y `.cli-sum .l`.

#### 1.3 Duplicación

- **Con Clientes:** la cabecera de `wwwroot/css/credito-module.css` se declara alineada a Clientes y Caja. Es el mismo juego de clases mantenido en dos archivos.
- **Formateadores de moneda:** tres `Intl.NumberFormat` propios y el prefijo «US$» armado a mano, con espacio normal en unas líneas y de no separación en otra. La referencia que ya usa `TheBury.formatCurrency` / `formatUsd` es `wwwroot/js/moneda-cobro.js:7`.
  - `wwwroot/js/credito-index.js:20-24,58-60`
  - `wwwroot/js/credito-pagar-cuota.js:26-31,81-91`
  - `wwwroot/js/credito-adelanto.js:25-30,76-80`
- **Moneda en servidor:** conviven `C0`, `C2`, `"$ " + N2` y `US$ @x.ToString("N2")`, con ayudantes `Usd()` locales, en lugar de `Helpers/FormatoUsd`.
  - `Views/Credito/Details_tw.cshtml:39`
  - `Views/Credito/_PagoCuotaDolaresContexto.cshtml:10`
- **Pestañas con dos autoridades:** el JS alterna clases Tailwind y el CSS ya estiliza por `aria-selected`.
  - `wwwroot/js/credito-index.js:26-33`
  - `wwwroot/css/credito-module.css:1223-1226`
- **Código del panel lateral sin efecto:** `[data-credito-cliente-panel]` no existe en ninguna vista, así que `closeClientePanel`, el Escape y el botón «Cerrar» no hacen nada. Un script en línea esconde ese encabezado comparando textos.
  - `wwwroot/js/credito-index.js:8,393-429,860-864`
  - `Views/Credito/_PanelClientePartial.cshtml:34`
  - `Views/Credito/Index_tw.cshtml:424-515`
- **Cobro y adelanto casi gemelos:** ya comparten parte en `wwwroot/js/credito-module.js:52-96`; el formateador y `escribirCampo` siguen duplicados.

#### 1.4 Deuda y CSP

- **`style=""`:** 218 en 15 vistas. Las mayores son `ConfigurarVenta_tw` 46, `Details_tw` 33, `_ConfigurarVentaEmbebida` 31, `PagarCuota_tw` 17, `CuotasVencidas_tw` 15 y `DocumentoPruebaDolares_tw` 15.
- **`<script>` en línea:** dos ejecutables, en `Views/Credito/Index_tw.cshtml:424-515` y `Views/Credito/ConfigurarVenta_tw.cshtml:511-514`. Hay además dos bloques JSON, que no son deuda. No hay `<style>` ni `onclick=`.
- **Selectores globales sin raíz de módulo:** `.shell`, `.card`, `.btn*`, `.label`, `.field*`, `.chip*`, `.alert*`, `.tbl*`, `.tabs`, `.tab`, `.kpi`, `.muted`, `.num`, más variables genéricas en `:root` (`--bg`, `--card`, `--text`, `--primary`). La hoja también se carga en el alta y la edición de ventas.
  - `wwwroot/css/credito-module.css:7-23`
  - `Views/Venta/Create_tw.cshtml:35`
  - `Views/Venta/Edit_tw.cshtml:16`
- **Utilidad de Tailwind redefinida:** `.sr-only` en `wwwroot/css/credito-module.css:1105-1114`.
- **`!important`:** cinco, en `wwwroot/css/credito-module.css:53,1131,2497,2498,3122`. El de la línea 53 parchea el choque con `.hidden`.
- **CSS candidato a muerto:**
  - Sin consumidores en Credito, Venta, Shared ni Cliente: `.topbar`, `.segment`, `.stepper`, `.timeline`, `.defrow`.
  - Sin consumidores en `Views/Credito` (aparecen en otras carpetas, sin verificar que carguen esta hoja): `.overlay`, `.modal`, `.modal-card`, `.drawer-panel`, `.pips`, `.help-list`, `.m-card`, `.brand`, `.breadcrumb`, `.filters`, `.spinner`. El bloque `.overlay`/`.modal`/`.drawer-*` está en `wwwroot/css/credito-module.css:970-1011`.
- **Clases excluidas del compilado, sin efecto en pantalla:**
  - `decoration-slate-500` en `Views/Credito/Details_tw.cshtml:143`.
  - `accent-sky-500` en `Views/Credito/ConfigurarVenta_tw.cshtml:275` y `Views/Credito/_ConfigurarVentaEmbebida.cshtml:186`.
  - La lista de exclusión está en `wwwroot/css/tailwind-input.css:15-26`.
- **Selector global de scroll:** `#main-content:has(.cred-dlg[open]) { overflow: hidden }` en `wwwroot/css/credito-pantallas.css:133`.

#### 1.5 Modern Web Guidance

- **Diálogos (guía `dialog`).** Cumplen lo esencial: nativo, `showModal()`, nombre accesible y `autofocus`. Dos desvíos:
  - El bloqueo de scroll con `overflow: hidden` sobre el contenedor. La guía pide `overscroll-behavior: contain` en el diálogo y su `::backdrop`, como ya hace `wwwroot/css/documentocliente-module.css:522-545`.
  - El cierre por clic afuera compara `event.target`. La guía pide validar que se presione y se suelte fuera.
- **Pestañas (guía `tabs`).** Faltan `role="tabpanel"` y `aria-labelledby`. La guía descarta `aria-controls`, así que no hace falta agregarlo. El subrayado por borde es correcto.
- **Formularios (guía `forms`).**
  - Etiquetas solo por placeholder en filtros de importe: `Views/Credito/Index_tw.cshtml:180-186`.
  - Botón de envío deshabilitado para bloquear. La guía pide dejarlo activo y explicar; el propio manejador de envío ya contempla ese caso en `wwwroot/js/credito-pagar-cuota.js:223-230`.
  - Importe exacto en el botón de pago («Pay $100»).
  - Radios visibles para 2 a 5 opciones excluyentes, aplicable al medio de pago.
- **Errores (guías `accessible-error-announcement` y `required-field-feedback`).** El `.err-text` del importe no está enlazado por `aria-describedby`: `Views/Credito/PagarCuota_tw.cshtml:197-200`. La alternativa Baseline amplia es `:user-invalid` con `aria-invalid` sincronizado.
- **Accesibilidad (guía `accessibility`).**
  - Títulos falsos `div.sec-title`: `Views/Credito/ConfigurarVenta_tw.cshtml:121,186,357,376`.
  - `th` sin `scope`: `Views/Credito/_PanelClientePartial.cshtml:148-160`.
  - Foco de `.field` con `outline: none` y solo sombra, sin respaldo para colores forzados: `wwwroot/css/credito-module.css:426-430`.
- **Objetivos táctiles (guía `form-factor-adaptation`).** `.btn-sm` mide 34 px y la casilla de selección de cuotas 18 px (`wwwroot/css/credito-module.css:2273-2279`). La guía pide 44 px con puntero grueso.
- **Tablas (guía `responsive-table`).** `.cred-cuotas` ya sigue el patrón (container query, región con nombre, rótulos inyectados). Las otras tres variantes no.

### 2. Cobranza y mora

#### 2.1 Inventario de componentes

- **Encabezado.** `h1.sr-only` en Panel, Clientes en mora, Alertas y Registro es canónico. La ficha del cliente usa una tarjeta hero con migas, pastilla y `h1.text-3xl sm:text-4xl`, que el estándar §4 prohíbe; reemplazar por `.erp-encabezado`.
  - `Views/Mora/Index.cshtml:23`
  - `Views/Mora/FichaCliente.cshtml:43-100`
- **Mensajes flash (local, repetido en cinco vistas; reemplazar por `alert-erp-*`).** Armados con utilidades.
  - `Views/Mora/Index.cshtml:54-66`
  - `Views/Mora/ClientesMora.cshtml:88-100`
  - `Views/Mora/Alertas.cshtml:54-66`
  - `Views/Mora/Logs.cshtml:35-39`
  - `Views/Mora/FichaCliente.cshtml:104-116`
- **KPIs (canónico con duplicado local; centralizar).** `card-erp-metric*` con dos grillas casi idénticas, `.mora-kpi-grid` y `.mc-kpi-grid`, y dos tamaños de valor.
  - `wwwroot/css/mora-module.css:32-39`
  - `wwwroot/css/mora-clientes.css:41-49`
- **Filtros (canónico en estilo, sin motor de listado).** `filter-panel-erp` con GET y recarga completa. Las pastillas de prioridad `a.mc-chip[aria-current]` miden 44 px y conviene conservarlas.
  - `Views/Mora/Alertas.cshtml:69-121`
  - `Views/Mora/ClientesMora.cshtml:150-264`
- **Tablas (canónico `data-erp-cards`, conservar y completar).** Tienen `th scope="col"`, pero el contenedor no lleva `role="region"`, `aria-label` ni `tabindex="0"`.
  - `Views/Mora/Index.cshtml:163,221`
  - `Views/Mora/ClientesMora.cshtml:315`
  - `Views/Mora/Alertas.cshtml:172`
  - `Views/Mora/Logs.cshtml:82`
  - `Views/Mora/FichaCliente.cshtml:211`
- **Paginador (local).** `nav.mc-pagination` con anterior, siguiente y «Página X de Y» en `Views/Mora/ClientesMora.cshtml:380-403`. Alertas no pagina.
- **Formularios de gestión (nativo, conservar).** `<details class="mc-gestion">` con `input-erp` / `select-erp` en `Views/Mora/FichaCliente.cshtml:551-688`. Los formularios en línea usan etiqueta `sr-only` más placeholder (líneas 397, 464-474, 503-504, 517-518).
- **Títulos de sección (local, reemplazar por `.erp-seccion`).** Ícono + `h2.text-xl` con borde inferior, repetido a mano.
- **Confirmaciones (canónico, con copy fuera de norma).** Se usa `data-confirm`, pero las preguntas empiezan con «¿Marcar…?» o «¿Registrar…?», contra §8bis. La de Alertas no tiene título ni etiqueta.
  - `Views/Mora/FichaCliente.cshtml:386-387,454-456,484-486,496-498,508-512`
  - `Views/Mora/Alertas.cshtml:253`
- **Configuración.** `Views/Mora/ConfiguracionExpandida.cshtml` ya está en `erp-legible`. Sirve de referencia interna.

#### 2.2 Tipografía y contraste

No hay problema de color: `text-slate-400` y `text-slate-500` se reapuntan a unos 9:1 y 7,5:1 (`wwwroot/css/theme-ml.css:71-74`). El problema es el tamaño.

- **Etiquetas y encabezados de tabla:** `text-xs uppercase tracking-wide`, 13 px en mayúsculas sostenidas.
- **Celdas:** `text-sm`, 14 px contra 15 del estándar.
- **Campos y botones:** 14 px contra 16. Vienen del componente compartido, así que el ajuste excede el módulo.
  - `wwwroot/css/shared-components.css:141-151,724-732`
- **Importes del plan de acuerdo:** tabla `text-xs`, 13 px, en `Views/Mora/FichaCliente.cshtml:633-669`.
- **Notas operativas bajo los KPIs** (equivalentes en dólares, vencimientos): 13 px.
  - `Views/Mora/Index.cshtml:91-133`
  - `Views/Mora/FichaCliente.cshtml:127-160`
- **Valores KPI:** 24 px y 20 px, contra 28 del importe principal.
- **Una regla a 12 px** en `wwwroot/css/mora-clientes.css:146`.

#### 2.3 Duplicación

- **Grillas y barras de acciones repetidas** entre `wwwroot/css/mora-module.css` y `wwwroot/css/mora-clientes.css` (`.mora-actions` y `.mc-actions`).
- **Parche global a un componente canónico:** `textarea.input-erp { height: auto; … }` en `wwwroot/css/mora-clientes.css:182-187`. Corresponde a `shared-components.css`.
- **Montos en dólares armados a mano**, igual que en Créditos.
- **Opciones de enum escritas a mano** en `Views/Mora/FichaCliente.cshtml:565-579`.

#### 2.4 Deuda y CSP

- **`style=""`, `onclick=`, `<style>`, `!important`:** 0 de cada uno.
- **Script en línea con rama muerta:** `Views/Mora/FichaCliente.cshtml:582-589` evalúa `r.value === '4' || r.value === '6'`, pero el `<select>` de 572-579 no tiene opción 4.
- **Clases excluidas del compilado, sin efecto:**
  - `min-w-[13rem]` en `Views/Mora/ClientesMora.cshtml:319`.
  - `pr-2` en `Views/Mora/FichaCliente.cshtml:637-639`.
- **Formularios sin `data-prevent-double-submit`:** «Ejecutar proceso ahora» (tampoco tiene confirmación) y seis de la ficha: promesa incumplida, cambios de estado del acuerdo, contacto, promesa y acuerdo.
  - `Views/Mora/Index.cshtml:37-47`
  - `Views/Mora/FichaCliente.cshtml:393,496,508,553,599,629`

#### 2.5 Modern Web Guidance

- **Tablas (guías `responsive-table` y `form-factor-adaptation`).** Falta `tabindex="0"`, `role="region"` y nombre accesible en los cinco contenedores con scroll horizontal.
- **Formularios (guías `forms` y `accessibility`).** Placeholder como única etiqueta visible en los formularios en línea de la ficha. `type="number" step="0.01"` sin `inputmode` en `Views/Mora/FichaCliente.cshtml:612,678`, mientras Clientes en mora sí lo declara (`Views/Mora/ClientesMora.cshtml:211-229`).
- **Tipografía (guía `typography`).** Mayúsculas sostenidas como énfasis, y alto fijo en controles con texto (`height: 2.75rem` en `input-erp` y `btn-erp-*`). La guía pide `min-block-size` para soportar zoom y espaciado de texto.
- **Paginador (guía `accessibility`).** Sin `aria-current` en la página actual.
- **Plegables.** `<details>` nativo ya resuelto; la guía `accordion` no fue leída para este informe.

### 3. Documentación

#### 3.1 Inventario de componentes

- **Encabezado.** `h1.sr-only` en el listado. Subir y Detalle usan hero con migas, `h1.text-3xl sm:text-4xl`, pastillas de contexto y hasta cuatro botones; reemplazar por `.erp-encabezado`.
  - `Views/DocumentoCliente/Index_tw.cshtml:22-23`
  - `Views/DocumentoCliente/Upload_tw.cshtml:28-89`
  - `Views/DocumentoCliente/Details_tw.cshtml:64-134`
- **Filtros (local sobre contenedor canónico).** `filter-panel-erp` con `role="search"`, pero los selects usan utilidades crudas en lugar de `select-erp`. El filtro de cliente es un `<select>` con todos los clientes.
  - `Views/DocumentoCliente/Index_tw.cshtml:85-211` (cliente en 111-126)
- **Tablas (local, reemplazar el motor por `erp-table-cards`).**
  - Agrupada: `th` sin `scope`, fila entera clicable además del botón interno, contenedor sin región. `Views/DocumentoCliente/Index_tw.cshtml:265-381`
  - Plana: región correcta, `th` sin `scope`. `Views/DocumentoCliente/Index_tw.cshtml:553-597`
  - Motor propio de tarjetas: `wwwroot/css/documentocliente-module.css:273-316,677-760`
- **Acciones por fila (canónico `row-action`, conservar los botones).** Hasta seis íconos por fila sin menú «Más». Miden 36 px desde 640 px de ancho.
  - `Views/DocumentoCliente/_DocumentoFila.cshtml:50-119`
  - `wwwroot/css/documentocliente-module.css:921-927`
- **Pastillas de estado (local, reemplazar por `badge-erp-*`).** `Views/DocumentoCliente/_DocumentoFila.cshtml:13-19,42-45`.
- **Paginador (local).** Todos los números en bucle, con `aria-current="page"` y objetivos de 36 px, sin variante compacta. `Views/DocumentoCliente/_DocumentoPaginacion.cshtml:19-54`
- **Modales (local sobre base nativa, centralizar en `.erp-dialogo`).** Un `<dialog>` por cliente renderizado en servidor, cada uno con su tabla, más los de subir y rechazar.
  - `Views/DocumentoCliente/Index_tw.cshtml:406-507,607-786,791-823`
  - `wwwroot/css/documentocliente-module.css:522-559`
- **Subida de archivos (local, conservar la lógica compartida).** Zona de arrastre con `input[type=file]` invisible encima, e `initDropzone` compartido entre página y modal.
  - `Views/DocumentoCliente/Index_tw.cshtml:724-743`
  - `Views/DocumentoCliente/Upload_tw.cshtml:155-177`
  - `wwwroot/js/documento-module.js:54-97`
- **Vista previa (local compartido, conservar).** `dialog#doc-preview-modal` con `<img>` o `<iframe>`.
  - `Views/DocumentoCliente/Details_tw.cshtml:305-331`
  - `wwwroot/js/documentos-preview.js`
  - `wwwroot/js/documento-cliente-preview.js`
- **Ayuda permanente (eliminar o plegar según §15bis).** Panel «Buenas prácticas» en `Views/DocumentoCliente/Upload_tw.cshtml:200-216`.
- **Tarjetas del detalle (local, reemplazar por `.erp-seccion` + `.erp-datos`).** `Views/DocumentoCliente/Details_tw.cshtml:138-289`.
- **Confirmación de borrado (canónico, con copy y tono fuera de norma).** Texto «¿Está seguro de eliminar …? Esta acción no se puede deshacer.», sin título ni tono de peligro, y botón con estilo `btn-erp-ghost`.
  - `Views/DocumentoCliente/Details_tw.cshtml:276-283`
  - `Views/DocumentoCliente/_DocumentoFila.cshtml:111`

#### 3.2 Tipografía y contraste

- **Encabezados de tabla:** `text-[11px]`, que rinde 13 px, en mayúsculas.
- **Celdas:** `text-sm`, 14 px.
- **Entre 900 y 1100 px de ancho:** la hoja baja tabla y campos de filtro a 13 px. `wwwroot/css/documentocliente-module.css:593-597,604-606`
- **Rótulos de tarjeta:** 12 px en mayúsculas. `wwwroot/css/documentocliente-module.css:303-310,731-738`
- **Contadores en cero:** `text-xs text-slate-600`, 13 px a unos 6,4:1, por debajo del 7:1 del estándar. `Views/DocumentoCliente/Index_tw.cshtml:315,328,341,354`
- **Fechas y tamaños de archivo:** 14 y 13 px en gris. `Views/DocumentoCliente/_DocumentoFila.cshtml:34,38-39`
- **Restos de tema claro:** `text-amber-600/700` sobre fondo oscuro, con contraste a verificar, y pares contradictorios `text-slate-600 … text-slate-300`.
  - `Views/DocumentoCliente/Upload_tw.cshtml:60,64,68,221-222`
- **Truncado con elipsis** en nombre de cliente y de archivo: `wwwroot/css/documentocliente-module.css:211-223`.

#### 3.3 Duplicación

- **Motor de tabla a tarjetas propio** con `td::before` desde `data-label`, en dos bloques de media query, paralelo al `erp-table-cards` canónico. El comentario de `wwwroot/css/documentocliente-module.css:225-226` describe scroll con columna fija; la regla que sigue convierte a tarjetas.
- **Tres implementaciones distintas de «cerrar al hacer clic afuera»:**
  - `wwwroot/js/credito-details.js:33-36`
  - `wwwroot/js/documento-index.js:57-69`
  - `wwwroot/js/documentos-preview.js:72`
- **Tres estilos de diálogo locales** (`.cred-dlg`, `.documento-dialog`, `.doc-modal`) frente a `.erp-dialogo`, que ya usan unas 20 vistas.
- **Validación de archivo coherente** entre página y modal vía `errorDeArchivo`. Pero la expresión acepta `.doc` y `.docx` mientras el mensaje y el `accept` dicen PDF, JPG o PNG: `wwwroot/js/documento-module.js:49`.

#### 3.4 Deuda y CSP

- **`style=""`:** uno, una variable CSS en `Views/DocumentoCliente/Index_tw.cshtml:516`. Sin `<script>` ni `<style>` en línea, sin `onclick=`.
- **`!important`:** 13, en `wwwroot/css/documentocliente-module.css:148,656,661,665,716,719,751,863,949,969-972`. Los cuatro últimos son el bloque de movimiento reducido, que es aceptable.
- **Parches a utilidades de Tailwind dentro del módulo:**
  - `.space-y-6 > …` (576, 839), `.rounded-full` (904), `.inline-flex` (908).
  - `[class*="rounded-xl"]` (419), `[class*="md:col-span"]` (664).
  - Un selector de especificidad forzada, `td:is(td, :last-child)` (293).
- **Selectores por id** (`#modal-upload-documento`, `#dropZone`) y variables `--doc-*` en `:root` (`wwwroot/css/documentocliente-module.css:13-29`).
- **Estado de error de la zona de arrastre:** el JS agrega `border-red-500`, pero `wwwroot/css/tailwind-input.css:62-64` vuelve transparente todo borde rojo. La zona perdería su borde y quedaría solo un fondo al 5 %.
  - `wwwroot/js/documento-upload-modal.js:98`
  - `wwwroot/js/documento-upload.js:27`
- **Diez puntos de corte en px** (420, 640, 899, 900, 1100, 1279, 1280, 1439…) en lugar de container queries.

#### 3.5 Modern Web Guidance

- **Diálogos (guías `dialog` y `platform-controls-dismiss-dialog`).**
  - Nativos, con contención de scroll y cierre por presión y suelta afuera: correcto.
  - El manejador propio de Escape contradice la regla general, pero está justificado por un fallo de WebKit con `<select>` (`wwwroot/js/documento-index.js:46-55`). Conviene centralizarlo.
  - El diálogo por cliente usa `aria-label` teniendo título visible; la guía prefiere `aria-labelledby` (`Views/DocumentoCliente/Index_tw.cshtml:410-413`).
  - Los títulos son `h2`; la guía sugiere nivel 1 dentro del modal.
- **Errores (guías `accessible-error-announcement` y `required-field-feedback`).**
  - El modal de subida junta todos los errores en una sola caja y apunta el `aria-describedby` de cada campo a ese mismo texto. `wwwroot/js/documento-upload-modal.js:89-100`
  - Los campos no tienen `required`. La alternativa Baseline amplia es `required` + `:user-invalid` + mensaje por campo.
  - El rechazo ya usa `setCustomValidity`, alineado con la guía. `wwwroot/js/documento-index.js:38-40`
- **Tablas (guías `accessibility` y `responsive-table`).** `scope` en los `th`, región con nombre en la tabla agrupada y container queries en lugar de media queries.
- **Semántica (guía `accessibility`).** La fila clicable con `cursor: pointer` no es un control; el botón interno ya resuelve el acceso por teclado.
- **Objetivos táctiles (guía `form-factor-adaptation`).** Acciones de fila y paginador a 36 px; la guía pide 44 px con puntero grueso.
- **Menú de acciones (guía `menu`).** Seis acciones por fila es el caso de un menú «Más». El canónico del ERP es `.erp-menu[popover]`.

### 4. Guías consultadas y límites de Baseline

Guías leídas, desde los archivos en la carpeta temporal del equipo:

- `mwg-guide-40776-1798492978592.md`: `forms` completa; `required-field-feedback` y `accessible-error-announcement` en estrategia, HTML y CSS (sin el JS ni los fallbacks).
- `mwg-guide-37068-1798492993205.md`: `dialog` y `platform-controls-dismiss-dialog` completas.
- `mwg-guide-54780-1798492996008.md`: `responsive-table` completa; `menu` líneas 126-215; `tabs` líneas 569-718.
- `mwg-guide-47404-1798492999195.md`: `accessibility` secciones 1, 2, 3, 5, 7, 8 y 12; `typography` y `respect-os-text-scale` completas.
- `mwg-guide-61728-1798493001888.md`: `form-factor-adaptation` completa.

Las dos búsquedas no devolvieron guía dedicada:

- `search "print stylesheet"`: nada sobre impresión. El hallazgo de impresión se apoya en el estándar §8bis y en `venta-detalle.css`, no en MWG.
- `search "number input currency"`: nada sobre importes; solo `forms`, que respalda `inputmode`. El `type="number"` que desaconseja es para tarjetas, códigos postales y OTP, no para importes.

No ejecuté `retrieve` porque escribe archivos temporales.

Las guías proponen funciones que no cumplen «Baseline ampliamente disponible» y no conviene adoptar:

- `command` / `commandfor`: recién disponible desde 2025-12-12.
- `closedby`: sin Safari.
- `<meta name="text-scale">`: solo Chrome y Edge.
- `text-wrap: pretty`: disponibilidad limitada.
- `focusgroup` y posicionamiento por ancla: no leí su sección de compatibilidad; por conocimiento general no son Baseline.
- `popover`: recién disponible desde 2025-01-27, todavía no «ampliamente». El ERP ya lo usa como canónico en `.erp-menu[popover]`; es una decisión del proyecto.

Sí son ampliamente disponibles `<dialog>` con `showModal()`, `<details>`, `:user-invalid`, `inputmode` y `@media print`. Las container queries y `:has()` ya están en uso en el proyecto.

### 5. Qué no pude leer completo

- `wwwroot/css/credito-module.css`: no leí 747-875, 1136-1183, 1309-1414, 1446-1811, 1911-1975, 2027-2236, 2371-2442 ni 2501-3269 (incluye punitorios y el embebido). De esas zonas solo tengo el listado de selectores.
- `wwwroot/css/documentocliente-module.css`: leí 1-160, 196-226, 273-316, 418-470, 518-625, 655-760 y 838-977.
- `Views/Credito/_ConfigurarVentaEmbebida.cshtml`: solo estructura y `style=""`.
- `wwwroot/js/credito-index.js`: leí 1-75, 380-440, 540-720 y 760-870.
- `wwwroot/js/credito-details.js` desde la línea 141, `credito-adelanto.js` fuera de 20-60 y `credito-pagar-cuota.js` 111-195: sin leer.
- `wwwroot/js/configurar-venta-credito.js` y `credito-personal-config.js`: sin leer. `moneda-cobro.js`: solo por búsqueda.
- Referencia de Inventario: no abrí `Views/Catalogo/*`, `inventario-ui.css` ni `_ModuloTabsNav`. De `erp-legible.css`, `erp-listado.js` y `shared-components.css` leí solo los fragmentos citados.
- Sin navegador: contraste real, impresión en papel, el borde de la zona de arrastre en error y los objetivos táctiles efectivos quedan por confirmar con Playwright.
