# Configuración: descubrimiento

> Estado al 2026-12-31, **antes de los cambios**, sobre `main` 2fddc6c3. Es la Fase 1 de la reevaluación integral
> (METODOLOGIA.MD §1.4 y §9). Reúne el inventario técnico (A1), negocio y permisos (A2) y el recorrido en el navegador
> (A3 con Playwright a 1366 y 1920; A5 con Chrome DevTools a 390, 360, 768 y con zoom). Las líneas citadas son de ese
> commit. Lo que cambió después está en [plan.md](plan.md) («Estado de ejecución») y en [validacion.md](validacion.md).

**Límites de la evidencia**
- A1 y A2 trabajaron sobre el código. A3 y A5 recorrieron la instancia de pruebas, con base sintética y en solo lectura: la exploración bloqueó todo pedido que no fuera GET.
- En el navegador se usó el rol **Administrador**. En la semilla ese rol ve casi todo en solo lectura (`RolesPermisosSeeder.cs:559-579`): por eso las ventanas de edición no aparecieron y tres pantallas respondieron «Acceso denegado» (C-08, C-16 y C-19).
- La base no tenía un medio con tarjetas, conversiones del dólar ni correcciones de Calidad de datos.
- Las capturas de la exploración quedan fuera del repositorio.

## 1. Alcance funcional real (§9.1)

**Para qué existe.** Configuración guarda las reglas que después aplican Ventas, Caja, Crédito, el dólar y los documentos. Casi nada se usa a diario: se carga al instalar y se retoca cuando cambia una condición comercial.

**Cómo está armado.** 4 grupos y 15 secciones, definidos en `Helpers/NavegacionConfiguracion.cs`:

| Grupo | Secciones |
|---|---|
| Ventas y cobros | Medios de pago · Envíos y armados · Rentabilidad |
| Dólar | Dólar de hoy · Ajustes · Precios en dólares · Historial |
| Créditos y mora | Crédito personal · Ventas a crédito sin confirmar · Mora · Recálculo de puntajes |
| Datos y documentos | Datos de cliente · Prefijos · Documentos · Calidad de datos |

**Lo que pertenece al módulo aunque no tenga sección.** Por tarea de usuario, el módulo alcanza también:
- la vista previa, el detalle y la recuperación de una conversión de precios (`ConversionMoneda`);
- los precios en dólares por producto (`PreciosDolares`), que también se abren desde Inventario;
- la plantilla del contrato de crédito, su listado y su editor (`ConfiguracionContratoCredito` y `PlantillaContratoCredito`), a los que se llega desde Crédito personal;
- Datos de la empresa, Tipos de documento y Variables, escondidos en el «Más» de Documentos (`DocumentosConfig/_Secciones.cshtml:25-35`).

**Lo que no es un ajuste** (A2): Calidad de datos es una bandeja de pendientes y Recálculo de puntajes es una acción masiva.

**Entrada.** Solo desde el menú de tu nombre, siempre a Medios de pago, y solo con `configuracion.view` (`_Layout.cshtml:104, 330-343`). Quien tiene solo Documentos, Dólar, Mora o Calidad de datos no tiene entrada. Además, `cfgActive` no marca VencimientoCreditos, ConversionMoneda ni PreciosDolares.

**Condicionado por estado:**
- dólar: precios en pesos o en dólares, valor al día, valor por revisar y «No se pudo actualizar»;
- plantilla del contrato: Coincide, Difiere u OtraPlantilla (`PlantillaContratoCreditoService.cs:189-225`);
- medios: medio activo, quitado y recuperable;
- rechazos del servidor: la pantalla vuelve con lo escrito y la ventana correspondiente abierta (`data-dialogo-al-cargar`).

## 2. Usuarios y permisos

| Permiso | Qué abre |
|---|---|
| `configuracion.view` | Medios, Envíos, Rentabilidad, Crédito personal, Sin confirmar, Datos de cliente, Prefijos, la plantilla del contrato y su listado |
| `configuracion.update` | Guardar en todas esas pantallas; crear y editar plantillas del contrato |
| `configuracion.managepunitorio` / `viewpunitorio` | Recargo por atraso |
| `moneda.view` (`updaterate`, `configure`, `activate`, `revalue`) | Las 4 vistas del Dólar y las conversiones |
| `precios.view` (`apply`) | Precios en dólares por producto |
| `mora.config` + `cobranzas.viewarrears` | Mora |
| `configuracion.recalcularscoringglobal` | Recálculo de puntajes |
| `documentos.managetemplates` / `managerules` / `managetypes` | Documentos, Datos de la empresa y Variables / Reglas y Paquetes / Tipos |
| `calidaddatos.view` (`export`, `correct`, `revalidate`) | Calidad de datos |

**Roles sembrados** (A2): el Administrador ve casi todo en solo lectura (sin `configuracion.update`) y cambia Mora, Documentos, Calidad de datos y la cotización. La pantalla lo avisa: «Solo lectura: tu rol no permite cambiar esta configuración».

## 3. Inventario de interfaces (matriz C-00 a C-34)

Son 35 pantallas con dirección propia. Clasificación (§9.5): **A** propio, **B** compartido, **C** dependencia necesaria, **D** relacionado fuera de alcance, **E** posible obsoleto.

| Id | Interfaz | URL y parámetros | Controlador.Acción | Vista principal | Permiso para ver | Cl. |
|---|---|---|---|---|---|---|
| C-00 | Entrada: «Configuración» en el menú de tu nombre | lleva a `/ConfiguracionPago/MediosPago` | — | `Views/Shared/_Layout.cshtml:330-343` | `configuracion.view` | B |
| C-01 | Medios de pago: lista al costado, renglones y «Editar» | `/ConfiguracionPago/MediosPago?medioId=` | ConfiguracionPago.MediosPago; POST de tarjetas, planes y medios | `Views/ConfiguracionPago/MediosPago_tw.cshtml`, `_MediosPlanes`, `_MediosDialogos`, `_MediosQuitados` | `configuracion.view` | A |
| C-02 | Envíos y armados | `/ServiciosVenta` | ServiciosVenta.Index, Guardar | `Views/ServiciosVenta/Index_tw.cshtml` | `configuracion.view` | A |
| C-03 | Rentabilidad | `/ConfiguracionRentabilidad` | ConfiguracionRentabilidad.Index (GET y POST) | `Views/ConfiguracionRentabilidad/Index_tw.cshtml` | `configuracion.view` | A |
| C-04 | Dólar de hoy | `/ConfiguracionMoneda?tab=hoy` | ConfiguracionMoneda.Index; Actualizar, CargarManual, FinalizarManual, ConfirmarRechazada | `Views/ConfiguracionMoneda/Index_tw.cshtml`, `_DolarHoy`, `_CargaManual` | `moneda.view` | A |
| C-05 | Ajustes del dólar | `?tab=ajustes` | GuardarConfiguracion, GuardarVueltoDolares | `_DolarAjustes` | `moneda.view` | A |
| C-06 | Precios en dólares (sección) | `?tab=precios` | Index | `_DolarPrecios` | `moneda.view` | A |
| C-07 | Historial del dólar | `?tab=historial` | Index | `_DolarHistorial`, `_CapacidadAuditoria` | `moneda.view` | A |
| C-08 | Vista previa de una conversión (activar, volver a pesos, revaluar) | `/ConversionMoneda/VistaPrevia?tipo=` | ConversionMoneda.VistaPrevia; Activar, Revertir, AplicarCotizacion | `Views/ConversionMoneda/VistaPrevia_tw.cshtml` | `moneda.view` y el de la operación | A |
| C-09 | Detalle de una conversión | `/ConversionMoneda/Detalle/{id}?pagina=` | Detalle | `Detalle_tw.cshtml` | `moneda.view` | A |
| C-10 | Recuperación de una conversión | `/ConversionMoneda/Recuperar/{id}` | Recuperar (GET y POST) | `Recuperar_tw.cshtml` | `moneda.activate` | A |
| C-11 | Precios en dólares por producto | `/PreciosDolares?busqueda&pagina&volverA` | PreciosDolares.Index | `Views/PreciosDolares/Index_tw.cshtml` | `precios.view` | B |
| C-12 | Precio en dólares de un producto | `/PreciosDolares/Producto/{id}?volverA` | Producto; GuardarProducto, GuardarPrecioLista, GuardarServicio | `Producto_tw.cshtml` | `precios.view` | B |
| C-13 | Crédito personal: 8 secciones del formulario y «Créditos en dólares» | `/ConfiguracionPago/CreditoPersonal?returnUrl` | CreditoPersonal (GET y POST único); CrearVersionPunitorio; CreditosDolares* | `CreditoPersonal_tw.cshtml`, `_CreditoAtraso*`, `_CreditoDolares`, `_CreditosDolares` | `configuracion.view` | A |
| C-14 | Plantilla del contrato (la activa) | `/ConfiguracionContratoCredito?returnUrl` | ConfiguracionContratoCredito.Index (GET y POST) | `Views/ConfiguracionContratoCredito/Index_tw.cshtml` | `configuracion.view` | A |
| C-15 | Listado de plantillas del contrato | `/PlantillaContratoCredito` | Index; ToggleActiva, AplicarAlImpreso | `Views/PlantillaContratoCredito/Index.cshtml` | `configuracion.view` | A |
| C-16 | Crear y editar plantilla del contrato (4 pestañas) | `/PlantillaContratoCredito/Create`, `/Edit/{id}` | Create, Edit | `CreateEdit.cshtml` | `configuracion.update` | A |
| C-17 | Ventas a crédito sin confirmar | `/VencimientoCreditos` | VencimientoCreditos.Index (GET y POST) | `Views/VencimientoCreditos/Index_tw.cshtml` | `configuracion.view` | A |
| C-18 | Mora (configuración) | `/Mora/ConfiguracionExpandida?returnUrl` | Mora.ConfiguracionExpandida, GuardarConfiguracionExpandida | `Views/Mora/ConfiguracionExpandida.cshtml` | `mora.config` + `cobranzas.viewarrears` | A |
| C-19 | Recálculo de puntajes | `/Mantenimiento/ScoringGlobal` | ScoringGlobal; RecalcularScoringGlobal | `Views/Mantenimiento/ScoringGlobal_tw.cshtml` | `configuracion.recalcularscoringglobal` | A |
| C-20 | Datos de cliente | `/ConfiguracionCliente` | Index (GET y POST) | `Views/ConfiguracionCliente/Index_tw.cshtml` | `configuracion.view` | A |
| C-21 | Prefijos | `/PrefijosNumeracion` | Index, Guardar | `Views/PrefijosNumeracion/Index_tw.cshtml` | `configuracion.view` | A |
| C-22 | Plantillas de documentos | `/DocumentosConfig/Plantillas?tipoId` | Plantillas; PlantillaActivar, PlantillaRestaurar, vistas previas | `Views/DocumentosConfig/Plantillas.cshtml` | `documentos.managetemplates` | A |
| C-23 | Editar plantilla de documento | `/DocumentosConfig/PlantillaEdit/{id}?tipoId` | PlantillaEdit (GET y POST), PlantillaPreview | `PlantillaEdit.cshtml`, `_PlantillaDatos`, `_VistaPrevia` | `managetemplates` | A |
| C-24 | Reglas | `/DocumentosConfig/Reglas` | Reglas; ReglaActivar, ReglaEliminar | `Reglas.cshtml` | `documentos.managerules` | A |
| C-25 | Editar regla | `/DocumentosConfig/ReglaEdit/{id}?evento` | ReglaEdit | `ReglaEdit.cshtml` | `managerules` | A |
| C-26 | Paquetes | `/DocumentosConfig/Paquetes` | Paquetes | `Paquetes.cshtml` | `managerules` | A |
| C-27 | Editar paquete | `/DocumentosConfig/PaqueteEdit/{id}` | PaqueteEdit | `PaqueteEdit.cshtml` | `managerules` | A |
| C-28 | Tipos de documento | `/DocumentosConfig/Tipos` | Tipos | `Tipos.cshtml` | `documentos.managetypes` | A |
| C-29 | Editar tipo | `/DocumentosConfig/TipoEdit/{id}` | TipoEdit | `TipoEdit.cshtml` | `managetypes` | A |
| C-30 | Datos de la empresa | `/DocumentosConfig/Empresa` | Empresa (GET y POST) | `Empresa.cshtml` | `managetemplates` | A |
| C-31 | Variables (datos que se completan solos) | `/DocumentosConfig/Variables` | Variables | `Variables.cshtml` | `managetemplates` | A |
| C-32 | Calidad de datos | `/CalidadDatos?Entidad&volverA` | CalidadDatos.Index; Exportar, Revisar | `Views/CalidadDatos/Index.cshtml`, `_CalidadResultados` | `calidaddatos.view` | A |
| C-33 | Corregir con una planilla | `/CalidadDatos/Corregir` | Corregir (GET y POST) | `Corregir.cshtml` | `calidaddatos.correct` | A |
| C-34 | Corrección cargada: revisar, aplicar o descartar | `/CalidadDatos/Correccion/{id}` | Correccion; Aplicar, Descartar | `Correccion.cshtml` | `calidaddatos.correct` | A |
| E | `ConfiguracionMoraController.GetConfiguracion`, `IsActive("ConfiguracionMora")` y `MoraController.GuardarConfiguracion` POST | — | — | — | Sin consumidor | E |

## 4. Ventanas, menús y plegables (sin dirección propia)

**16 ventanas `<dialog>`:**

| Pantalla | Ventanas |
|---|---|
| C-01 Medios | `medios-dialogo-plan` (una cuota o plan), `medios-dialogo-tarjeta`, `medios-dialogo-medio` (`_MediosDialogos.cshtml:5, 77, 109`) |
| C-04 Dólar de hoy | `dolar-manual` («Cargar el dólar a mano»), `dolar-revisar` (valor por revisar) |
| C-05 Ajustes | `dolar-automatica`, `dolar-vuelto` |
| C-06 Precios en dólares | `dolar-aplicacion` |
| C-13 Crédito personal | `m-cuota` (agregar plan), `m-perfil` (agregar perfil), `m-perfil-{id}` (editar perfil), `m-punitorio` (recargo por atraso), `m-usd-global`, `m-usd-plan-{id}`, `m-usd-condiciones-{id}` |
| C-22 y C-23 Documentos | `doc-preview-modal` (vista previa) |

Se suma la confirmación común `_ConfirmModal` (compartida, B).

**8 menús `popover`:** «Más filtros», «Importar / Exportar» y «Más» de Calidad de datos; «Insertar dato» y «Formato» del editor de plantillas; el «Más» de cada fila en Plantillas y en Reglas; y el «Más» de las secciones de Documentos. El panel «Columnas» (`_TablaColumnasPanel`) es compartido y aparece en Historial del dólar, Crédito personal y Plantillas.

**35 plegables `<details>`:** 11 en Crédito personal (7 en la vista y 4 en sus parciales de atraso y dólares), 7 en el editor de plantillas, 3 en Medios (planes, ventana y medios quitados), 3 en Variables y 2 en Editar regla. Los otros 9 están de a uno: Envíos, Ajustes, Historial, auditoría del dólar, vista previa de conversión, Reglas, Datos de la empresa, Editar paquete y Editar tipo. En el navegador, Crédito personal mostró 9 de sus 11 plegables con el rol usado.

## 5. Recorridos directos e indirectos (§9.4)

**Mapa actual:**
```
Menú de tu nombre › Configuración ─────────→ Medios de pago (siempre)
Barra de 4 grupos ── Ventas y cobros ── Medios de pago · Envíos y armados · Rentabilidad
                 ├── Dólar ──────────── Dólar de hoy · Ajustes · Precios en dólares · Historial
                 │                       └─ Precios en dólares → vista previa / detalle / recuperación (fuera del marco)
                 │                       └─ «Precios por producto» → /PreciosDolares (fuera del marco)
                 ├── Créditos y mora ── Crédito personal · Sin confirmar · Mora · Recálculo de puntajes
                 │                       └─ «Plantilla del contrato» → C-14 → listado C-15 → editor C-16 (fuera del marco)
                 └── Datos y documentos ─ Datos de cliente · Prefijos · Documentos · Calidad de datos
                                          └─ Documentos: Plantillas · Reglas · Paquetes · «Más» (Tipos · Datos de la empresa · Variables)
```

**Entradas indirectas:**
- **Encabezado:** el chip del dólar abre un resumen con «Ver el dólar de hoy» (→ C-04).
- **Dashboard:** la tarjeta «Moneda y cotizaciones» lleva a C-04.
- **Inventario:** el formulario de producto y la nota de cotización llevan a Precios en dólares (C-11, C-12), que conserva «Volver a Inventario» (`PreciosDolaresController.cs:26-29`). El aviso de Calidad de datos lleva a C-32.
- **Clientes:** el aviso de Calidad de datos lleva a C-32.
- **Crédito:** «Global y perfiles» (`Credito/ConfigurarVenta_tw.cshtml:58-66`) lleva a Crédito personal.
- **Mensajes de rechazo** de Venta, Crédito, Caja y Contrato: nombran lugares que no existen y no traen enlace (R1 del diagnóstico).

Los clics medidos de cada tarea están en [diagnostico.md](diagnostico.md) §3.

## 6. Clasificación del alcance (§9.5)

| Clase | Elementos |
|---|---|
| A, propio | C-01 a C-10, C-13 a C-34 |
| B, compartido | C-00 (layout); C-11 y C-12 (con Inventario); `_ConfirmModal`; `_ModuloTabs`; panel «Columnas»; chip del dólar; tarjeta del Dashboard; guías `AyudaConfiguracion` y `AyudaMoneda` |
| C, dependencia | `ConfiguracionPagoService`, `ContratoVentaCreditoService`, `IConfiguracionPunitorioService`, `IDolarCotizacionService`, `CalidadDatosService`, `DocumentoConfiguracionService`, `RolesPermisosSeeder` |
| D, relacionado fuera de alcance | Seguridad y Usuarios, Mi perfil, Configuración de Mercado Libre, Listas de precios, Orígenes de fondos, Cajas, Categorías y Marcas; Mora operativa (Index, Logs, Alertas) y «Recalcular puntajes» de Clientes (D10) |
| E, posible obsoleto | `ConfiguracionMora/GetConfiguracion`, `IsActive("ConfiguracionMora")`, `Mora/GuardarConfiguracion` POST |

## 7. Inventario de componentes visuales (§9.6)

Hay **tres familias visuales** (A1): el kit `erp-legible` del marco, la hoja `pl-*` de la plantilla del contrato y las pantallas de moneda con utilidades de Tailwind sueltas. Las 8 pantallas fuera del kit no tienen barra ni ayuda.

| Patrón | Dónde | Variantes | Problema | Decisión |
|---|---|---|---|---|
| Encabezado | `_EncabezadoConfiguracion` en el marco; propios en contrato y moneda | 5 | Títulos de 20, 22 y 28 px | Centralizar en `_EncabezadoConfiguracion` |
| Barra de grupos y secciones | `_ModuloTabs` desde `NavegacionConfiguracion` | 5 | Falta en las 8 pantallas sueltas; ocupa la primera pantalla con zoom | Conservar y extender |
| Barra de guardado | `_BarraGuardado` | 4 | El contrato guarda con botones propios | Conservar y extender |
| Secciones | `erp-seccion`, `<details>` | 5 | `pl-tab` en el editor del contrato | Reemplazar las pestañas por secciones |
| Tablas | `erp-tabla` | 5 | Sin `caption`; `scope="colgroup"` mal puesto en Envíos | Conservar con `caption` |
| Alertas | `alert-erp-*` | 7 | Tailwind crudo en moneda y contrato | Reemplazar por `alert-erp-*` |
| Paginadores | `erp-listado__paginas` | 3 | `text-slate-400` en moneda | Reemplazar por el canónico |
| Ventanas | `erp-dialogo` con `<dialog>` | 1 | Esc pierde lo escrito | Conservar, con manejador `cancel` |
| Menús | `erp-menu` con `popover` | 1 | — | Conservar |
| Confirmación | `_ConfirmModal` | 1 | Botones de unos 36 px; primario con poco contraste | Mejorar (compartido) |
| Ayuda | `lp-ayuda` | 2 guías | Sin anclas en Prefijos, Sin confirmar, Envíos, Variables y Calidad de datos | Completar con cada tanda |

**Deuda técnica** (A6/A8): JavaScript duplicado (Recálculo y Mora cargan `credito-personal-config.js`), antiforgery duplicado y 47 utilidades `text-xs` o `text-sm`. `modulo-tabs.js:42-63` no es código muerto (`modulo-tabs.css:220-232`).

## 8. Referencias, ayuda y pruebas que fijan contratos

- **Ayuda:** `AyudaConfiguracion` tiene 11 guías y 48 recorridos; `AyudaMoneda`, 6 guías y 12 recorridos. Hay 109 anclas en 36 archivos. Calidad de datos abre la ayuda de Clientes.
- **Navegación:** `NavegacionModulosTests` fija las 8 entradas del menú lateral; `NavegacionConfiguracionTests`, `LayoutUiContractTests.cs:429-438` y `DocumentosConfigCombinacionesPermisosHttpTests` fijan grupos, secciones y la entrada.
- **Dólar:** `MonedaCotizacionesHttpTests:64-90`, `NavegacionConfiguracionTests:86-96` y las guías de `AyudaMoneda` dependen de las 4 vistas.
- **Crédito personal:** `ConfiguracionPagoControllerTests.cs:175-464` (12 llamadas al POST único) y `e2e-tx/financiero/financiero.spec.js:120-123`.
- **Contrato:** `ContratoCreditoVisibilidadPorRolHttpTests` y el e2e-js `contratos-ui`; `DocumentosEmpresaEnlaceMoraHttpTests` fija el enlace de «Punitorios».
- **e2e-js:** `configuracion-ui4`, `contratos-ui`, `dolares-ui2`, `mora-confirmaciones` y `pestanas-teclado`.
- **Ayuda:** `AyudaCatalogoTests` y `AyudaRotulosTests` fallan si una guía cita algo que ya no está.

## 9. Dónde termina el módulo

- **Clientes:** la Mora operativa, su Registro de procesos y «Recalcular puntajes» en Clientes › Más son de Clientes (`NavegacionModulos.cs:82`). Acá queda solo la configuración de mora (`mora.config`).
- **Inventario:** Precios en dólares por producto y Calidad de datos se comparten; el módulo conserva sus entradas desde Inventario y su «Volver».
- **Ventas, Caja, Cotización y Crédito:** consumen lo configurado y muestran los rechazos; no se tocan sus pantallas, solo los textos de sus mensajes (R1).
- **Documentos del menú lateral:** son los documentos emitidos. Acá se configuran las plantillas, reglas, paquetes y tipos.
- **Dashboard y encabezado:** el chip y la tarjeta del dólar son accesos; no se rediseñan en este plan.
