# Configuración: plan de rediseño

> Plan de la reevaluación integral (METODOLOGIA.MD §1.4 y §27), aprobado por el propietario el 2026-12-31. El mismo día
> aclaró: «tenés permisos para continuar siempre». Por eso las decisiones D1 a D10 se tomaron con la opción recomendada,
> sin consulta, y el plan se implementa tanda por tanda. La aprobación vale como autorización **solo** para los ítems
> funcionales del Bloque B (§7). Base: `origin/main` 2fddc6c3. El diagnóstico está en [diagnostico.md](diagnostico.md),
> la cobertura en [cobertura.md](cobertura.md) y lo validado en [validacion.md](validacion.md).

## 0. Estado de ejecución al 2026-12-31

| Tanda | Estado | Commits | Qué quedó |
|---|---|---|---|
| Paso 1 · evidencia | Hecho | — | A3 y A5 midieron en el navegador; las cifras están en el diagnóstico y la matriz del inicio en la cobertura |
| T1 · textos y piezas compartidas | Hecha | 42629981 y 5a405ec8 | Mensajes con el camino real y sin excepción técnica. Confirmación común a 44 px y con contraste de 7:1 (rojo oscuro, texto oscuro sobre el acento). Manejador `cancel` y anunciador único en `configuracion-general.js` |
| T2 · Inicio y entrada | Hecha | 7bc2b6cc (ajuste posterior: fa9348d2) | Página de inicio con lo que falta configurar, entrada para cualquier permiso de sección, Datos de la empresa como sección y Documentos sin «Más». El ajuste pone los grupos de Inicio de a pares, el dólar como nota y suma las guías de Inicio y de Datos de la empresa |
| T3 · pantallas sueltas al marco | Hecha | 9f40f5bd y 3678307f (integración); aabbf3ff (ajustes) | Conversiones, precios en dólares por producto y las tres pantallas de la plantilla del contrato dentro del marco, con guía y recorridos adaptados |
| T4 · Medios, Envíos y Dólar | Pendiente | — | — |
| T5 · Crédito personal, Puntajes, Mora y Numeración | Pendiente | — | — |
| Bloque B | Pendiente | — | — |

**Precisiones de T2** (lo implementado, donde difiere del texto del plan):
- **Inicio** aparece solo si el usuario ve secciones de **dos grupos o más**.
  - Con un solo grupo, la entrada del menú lleva directo a la primera sección de ese grupo.
  - Sin ninguna sección, «Acceso denegado».
- **El dólar en uso** se muestra como una nota con su insignia junto a «Dólar de hoy», dentro del grupo Dólar. No es un bloque aparte como en el wireframe de §6.
- **Faltantes:** recargo general, plantilla del contrato activa, recargo por atraso vigente y valor del dólar. Los envíos con precio 0 y los datos por revisar de Calidad de datos aparecen como cantidad junto a su sección.
- **Datos de la empresa** es sección propia y pide `documentos.managetemplates`, como su pantalla.

**Precisiones de T3:**
- El detalle y la recuperación de una conversión quedan bajo la pestaña «Precios en dólares», donde está su lista.
- El editor de la plantilla del contrato pasa de 4 pestañas a 4 secciones a la vista.
- El aviso de D4 («Este texto no se imprime») queda solo en el listado, porque los editores no reciben ese estado.

## 1. Resumen ejecutivo (§27.1)

**Qué es hoy.** 35 pantallas con dirección propia, 16 ventanas, 8 menús y 35 plegables, en 4 grupos y 15 secciones. Se entra solo desde el menú de tu nombre, siempre a Medios de pago y solo con el permiso general.

**Qué funciona bien y se conserva:** el núcleo técnico de unas 30 vistas (kit `erp-legible`, sin estilos ni scripts en línea, `<dialog>` nativos, navegación con `aria-current`); Medios de pago tal como se aprobó; las 4 vistas del Dólar y sus controles de operaciones riesgosas; Calidad de datos.

**Qué funciona mal:**
1. No se ve qué falta configurar hasta que una venta lo rechaza, y diez mensajes mandan a lugares que no existen.
2. Ocho pantallas quedan fuera del marco, sin barra, sin ayuda y con letra de 12-13 px.
3. Crédito personal puede guardar a medias, y dos ventanas guardan la pantalla entera (U-R13).
4. Cambiar los recargos de las N cuotas de una tarjeta cuesta una ventana por cuota.
5. Datos de la empresa, Tipos y Variables están en un tercer nivel, dentro de «Más».
6. Faltan avisos en acciones riesgosas: «Aplicar» los puntajes sin mirar, eliminar el medio «Crédito personal» y cambiar las cuotas de un plan con dólares.
7. Textos que confunden: dos «días de gracia», tres nombres por operación del dólar y excepciones técnicas a la vista.

**Qué se propone, en una línea:** una página de inicio con lo que falta y una entrada para todos los permisos; las ocho pantallas sueltas dentro del marco; Datos de la empresa y Tipos a la vista; las cuotas de una tarjeta en una sola ventana; Crédito personal que guarda todo o nada; avisos con su consecuencia; y textos que nombran lugares reales.

**Criterio.** Se cambia solo lo que tiene un problema demostrado. Lo aprobado el 21/12 que funciona se conserva aunque un agente propusiera rehacerlo: las 4 vistas del Dólar, los plegables de Crédito personal, los nombres de las secciones, la lista al costado y los renglones de Medios con «Editar», y la restauración de lo desplegado.

## 2. Decisiones (opción recomendada, sin consulta)

| # | Decisión | Elegido | Por qué |
|---|---|---|---|
| D1 | Página de inicio | **Sí, corta.** Arriba, «Falta configurar», solo con chequeos que ya existen: recargo general, plantilla del contrato activa, recargo por atraso vigente, estado del dólar, envíos con precio 0 y pendientes de Calidad de datos. Abajo, las secciones con «›» | Ver los faltantes antes del rechazo; entrada común para cualquier permiso |
| D2 | Entrada | **Se queda en el menú de tu nombre** y lleva a Inicio. La ve quien pueda abrir al menos una sección. No se suma al menú lateral | El menú lateral de 8 entradas está aprobado (`NavegacionModulosTests`) y Configuración no es de uso diario |
| D3 | Dólar | **Se conservan las 4 vistas.** En Dólar de hoy, el aviso «Los precios usan otro dólar» con enlace a Precios en dólares. En el chip, «Cargar a mano», que abre la ventana en Dólar de hoy | Las 4 vistas están aprobadas; el problema real es llegar a lo diario |
| D4 | Plantilla del contrato | **Se conserva y entra al marco.** Es requisito siempre (`ContratoVentaCreditoService.cs:412-417`). Se llega desde Crédito personal y desde Documentos. «Este texto no se imprime» aparece solo en el estado `OtraPlantilla`. Las 4 pestañas del editor pasan a secciones a la vista | Retirarla dejaría a la instalación sin contrato |
| D5 | Datos del vendedor | **En la interfaz, avisar** en la plantilla: «Son los mismos datos que Datos de la empresa», con enlace. La fuente única va en B-8 | Invertir la copia cambia una regla |
| D6 | Prefijo de contrato y pagaré | En Numeración, **solo lectura con enlace a Tipos** cuando rigen los dos tipos. La condición sale de un método del servicio, no de la vista | Hoy se cambia y no tiene efecto |
| D7 | Recargos de una tarjeta | **Una ventana «Editar las cuotas de <tarjeta>»** con todas sus cuotas y un solo «Guardar». Se abre con «Editar cuotas» en el renglón. La ventana por cuota queda para «Más datos» y para quitar | De 3N+2 a N+3 clics, sin un segundo modelo de guardado. Se respeta «un diálogo por entidad» |
| D8 | Crédito personal | **Una sola regla en todo el módulo:** lo de la página se guarda con la barra, todo o nada; lo de una ventana se guarda en la ventana y solo eso. Con cambios sin guardar, antes de abrir una ventana se pide guardarlos o descartarlos | Arregla DF-4 y U-R13 conservando la pantalla aprobada |
| D9 | Escala tipográfica | **La vigente del ERP** (A-1 de Catálogo y Clientes). Suben los pisos: las pantallas sueltas al kit y `_ConfirmModal` a 44 px | Una sola escala en el ERP |
| D10 | Lo que es de Clientes | **Fuera de este plan:** el Registro de procesos de mora y «Recalcular puntajes» en Clientes › Más | Clientes sigue en pausa en otra conversación |

**Se respeta:** sin tabla única de medios; en Medios, la lista al costado, los renglones, «Editar» y lo desplegado que sigue así al volver (`configuracion-pagos.js:176-237`); mismo ancho y mismo inicio entre solapas; secciones que se distinguen del fondo; la barra de guardado como recuadro completo; campos con error sin borde rojo; Calidad de datos tal cual; A-6 de Clientes.

## 3. Navegación (cambios mínimos)

```
Menú de tu nombre › Configuración  →  Inicio  (nuevo, /Configuracion)
Grupos y secciones: los mismos de hoy, más:
  Datos y documentos ... + «Datos de la empresa» como sección propia (hoy en «Más» de Documentos)
  Documentos ........... Plantillas · Reglas · Paquetes · Tipos (a la vista; sin «Más» de navegación)
                         «Datos que se completan solos» pasa a ayuda del editor (la URL se conserva)
  Plantilla del contrato y conversiones/precios por producto: dentro del marco, con barra y «Volver»
```

- Se conservan todas las URL, los `?tab=`, las anclas (`#s2`, `#s3`, `#s4`, `#s7`, `#s8`), los `returnUrl` y los `data-ayuda-ancla`.
- Precios en dólares conserva su «Volver a Inventario» (`PreciosDolaresController.cs:26-29`).
- Calidad de datos conserva sus entradas desde Clientes e Inventario.

## 4. Textos (solo donde hay confusión demostrada)

| Hoy | Pasa a |
|---|---|
| Rutas inexistentes (R1) | El camino real: «Configuración › Créditos y mora › Crédito personal», etc. |
| «Días de gracia» en Mora y en Recargo por atraso | «Días para entrar en mora» y «Días sin recargo» |
| Tres nombres por operación del dólar | El nombre del botón en todo el recorrido: «Pasar los precios a dólares», «Volver a precios en pesos» |
| «Punitorios» y «snapshot» en la plantilla del contrato | «Recargo por atraso» y «copia guardada en el contrato» |
| Excepción técnica en un aviso | «No se pudo guardar. Probá de nuevo; si sigue, avisá a quien administra el sistema.» El detalle queda en el registro |
| Mensajes de `ConfiguracionPagoService` sin acentos | Con acentos y sin nombres internos |
| «Global y perfiles» (`Credito/ConfigurarVenta_tw.cshtml:58-66`) | «Configurar crédito personal» |

## 5. Simplificación estructural y matriz de decisiones (§27.3)

| Id | Pantalla | Decisión | Pasos hoy → propuesto (est.) | Qué cambia |
|---|---|---|---|---|
| C-00 | Entrada e Inicio | CONSERVAR INDEPENDIENTE (Inicio nuevo) | 2 → 2 | D1, D2 |
| C-01 | Medios de pago | MEJORAR | N cuotas: 3N+2 → N+3 | D7; confirmación propia al eliminar «Crédito personal» |
| C-02 | Envíos y armados | CONSERVAR | = | `scope`, `caption`, anunciador; el US$ sigue en Precios por producto |
| C-03 | Rentabilidad | CONSERVAR | = | Mensaje de error sin excepción |
| C-04 a C-07 | Dólar (4 vistas) | CONSERVAR | A mano: 5 → 3 por el chip | D3; nombres únicos; manejador `cancel` en las ventanas |
| C-08 a C-12 | Conversiones y precios por producto | MEJORAR (al marco) | = | Encabezado, kit, alertas y paginador canónicos |
| C-13 | Crédito personal | MEJORAR (guardado) | = | D8; `h2` por sección; el error abre su sección; aviso de DF-6 |
| C-14 a C-16 | Plantilla del contrato | MEJORAR (al marco) | = | D4, D5; aviso solo en `OtraPlantilla` |
| C-17 | Ventas a crédito sin confirmar | CONSERVAR | = | — |
| C-18 | Mora | CONSERVAR | = | «Días para entrar en mora»; error sin excepción |
| C-19 | Recálculo de puntajes | MEJORAR | = | «Aplicar» se habilita después de «Ver qué cambiaría» y la confirmación dice la cantidad |
| C-20 | Datos de cliente | CONSERVAR | = | — |
| C-21 | Prefijos | MEJORAR | = | D6 |
| C-22 a C-29 | Documentos | MEJORAR | Tipos: 6 → 5 | Tipos a la vista; filtro por tipo con `erp-filtros-rapidos` |
| C-30 | Datos de la empresa | REUBICAR (sección propia) | 7 → 4 | Misma vista y mismo POST |
| C-31 | Variables | RESERVAR AVANZADA (ayuda del editor) | — | Enlace desde el editor (`PlantillaEdit.cshtml:103`) |
| C-32 a C-34 | Calidad de datos | CONSERVAR | 4 → 3 | Contador en Inicio |
| E | `ConfiguracionMora/GetConfiguracion`, `Mora/GuardarConfiguracion` POST, `IsActive("ConfiguracionMora")` | ELIMINAR CON APROBACIÓN | — | B-5 |

Los pasos de esta tabla son los estimados que se aprobaron. La comparación con lo medido está en §9.

**Propuestas de A4 que no se adoptaron**, por respetar lo aprobado o por riesgo: Dólar en 2 solapas; «Otros ajustes»; renombrar secciones; Sin confirmar como renglón; Recálculo fuera de la barra; edición en el renglón de Medios; Crédito personal con «Cambiar» por sección; Registro de procesos en Mora.

## 6. Wireframes (§27.5)

**Inicio** (1366; a 390, una columna)
```
Configuración
┌ Falta configurar (2) ───────────────────────────────────────────────────┐
│ ⚠ El recargo general del crédito personal no está cargado.  [Configurar] │   ← solo con permiso de esa sección
│ ⚠ No hay plantilla del contrato activa.                      [Configurar] │
└──────────────────────────────────────────────────────────────────────────┘
Dólar de hoy: $ 1.000,00 (ejemplo) · al día                                ›   ← implementado como nota en el grupo Dólar (§0)
Ventas y cobros      Medios de pago › · Envíos y armados (1 sin precio) › · Rentabilidad ›
Dólar                Dólar de hoy › · Ajustes › · Precios en dólares › · Historial ›
Créditos y mora      Crédito personal › · Ventas sin confirmar › · Mora › · Puntajes ›
Datos y documentos   Datos de la empresa › · Documentos › · Prefijos › · Datos de cliente › · Calidad de datos (12) ›
```
Cada renglón y cada faltante aparece solo si el usuario puede abrir esa sección. «Configurar» aparece solo con permiso de escritura; sin él, el faltante dice «Pedíselo a quien administra el sistema».

**Medios: ventana de cuotas de una tarjeta** (D7)
```
┌ Editar las cuotas de Visa ──────────────────────────────┐
│ Cuotas   ¿Qué se cobra?                      Porcentaje │
│   1      (•) Nada  ( ) Recargo  ( ) Descuento   [    ]  │
│   3      ( ) Nada  (•) Recargo  ( ) Descuento   [ 10 ] %│
│   6      ( ) Nada  (•) Recargo  ( ) Descuento   [ 18 ] %│
│                                  [Cancelar] [Guardar]   │
└─────────────────────────────────────────────────────────┘
```

**Crédito personal** (D8): la misma pantalla de hoy, con un `h2` por sección, «Guardar cambios» que guarda todo o nada, y este aviso al tocar «Agregar un plan» o «Agregar un perfil» con cambios pendientes: «Tenés cambios sin guardar en la página. [Guardar cambios] [Descartar]».

## 7. Plan de implementación (§28)

**Paso 0 (hecho el 2026-12-31).** El propietario habilitó en la configuración global las herramientas de navegador de Playwright y Chrome DevTools. Los agentes de navegador lanzados en modo plan seguían pidiendo permiso, así que se relanzaron en el Paso 1.

**Paso 1 · evidencia visual y cobertura** (antes de T1, sin escribir código):
- **A3, con Playwright:** capturas de las pantallas, ventanas y plegables a 1366 y 1920; alto de página; clics medidos de las tareas de A4.
- **A5, con Chrome DevTools:** las mismas pantallas a 390, 360 y 768; zoom de 150 y 200 %; letra y controles medidos; contraste; foco y orden de tabulación; Lighthouse.
- **El coordinador:** arma la matriz de cobertura, suma las mediciones a R1-R10 y escribe los documentos de esta carpeta. Publica una página con las capturas «antes», que después suma el «después».
- Si una medición contradice una decisión, se corrige el plan y se informa, sin frenar. Solo se frena si la contradicción toca una regla, un permiso o un dato.

**Entorno:**
- Worktree propio con la rama `task/ux-configuracion-2`, creado desde `origin/main`, con `npm ci`.
- Previsualización temporal con `scripts/previsualizacion-erp.ps1`, sobre un clon propio de la base de pruebas (`TheBury_config2_Preview`) en el puerto 5390.
- Todo lo temporal se retira al fusionar. Los worktrees de otras sesiones no se tocan.

**Paralelo:** un coordinador y hasta dos ejecutores, solo con archivos disjuntos (T3: moneda por un lado y contrato por el otro; T4: Medios por un lado y Dólar por el otro). Lo generado y lo compartido lo escribe solo el coordinador: `tailwind.css`, `inventario-acciones-mutantes.json`, `NavegacionConfiguracion`, `AyudaConfiguracion`, `AyudaMoneda`, `configuracion-general.{css,js}`, `_Layout`, `shared-ui.js`, STATUS, historial y REGISTRY.

**La ayuda va en cada tanda**, no al final: `/manual-usuario actualizar configuracion` adapta guías, recorridos, anclas y capturas. Si no, `AyudaRotulosTests` y `AyudaCatalogoTests` fallan en el CI.

**Integración en dos PR:** PR-1 con T1 a T3 y PR-2 con T4 y T5. Cada una lleva revisión del diff según `codex-review-protocolo` (obligatoria en la PR-2, porque toca dinero), CI completo y fusión normal. Después de fusionar, la instancia de pruebas pasa a `main`. El Bloque B va en una PR-3, con sus pruebas. La previsualización queda para que la mires cuando quieras; no se espera aceptación para fusionar.

### Tandas

**T1 · Textos y piezas compartidas** (riesgo bajo; validación estimada en 40 min)
- Mensajes de R1 y R7 con los textos de §4. Se ajusta `DocumentosEmpresaEnlaceMoraHttpTests`, que fija el enlace de «Punitorios».
- `_ConfirmModal` y `shared-ui.js:208-209` a 44 px, con QA de la confirmación en dos pantallas.
- Manejador `cancel` en las ventanas con cambios (`configuracion-general.js`): con lo escrito, pregunta antes de cerrar.
- Un anunciador `aria-live` único y foco al primer campo con error. Se quitan los `role=alert` sueltos.

**T2 · Inicio y entrada** (validación estimada en 1 h 30)
- `ConfiguracionController.Index` con `[Authorize]`; sin ninguna sección visible, `Forbid`. La visibilidad sale de `NavegacionConfiguracion` y sus permisos.
- Servicio de lectura `ConfiguracionResumenService`, que reutiliza `ConfiguracionPagoService` (`:745`, recargo general), `ContratoVentaCreditoService.ObtenerPlantillaActivaAsync` (accesible por interfaz, sin cambiar la lógica), `IConfiguracionPunitorioService.ObtenerVigenteAsync`, `IDolarCotizacionService.ObtenerEstadoAsync`, `CalidadDatosService` (`:40`) y los envíos con precio 0. Cada consulta corre solo si el usuario puede ver esa sección.
- Menú de usuario: el ítem lleva a Inicio, lo ve quien tiene cualquier permiso de sección, `cfgActive` completo; se ajusta `LayoutUiContractTests.cs:429-438`.
- `NavegacionConfiguracion`: «Inicio» primero, «Datos de la empresa» como sección, Documentos con 4 opciones a la vista; se ajustan `NavegacionConfiguracionTests` y `DocumentosConfigCombinacionesPermisosHttpTests`.
- Inventario de acciones: no suma POST.
- Lo implementado y sus precisiones: §0.

**T3 · Pantallas sueltas al marco** (dos ejecutores; validación estimada en 1 h 30)
- C-08 a C-12, de moneda: `_EncabezadoConfiguracion`, barra, `alert-erp-*`, `erp-tabla` y `erp-listado__paginas`; se retiran las utilidades de tamaño fijo y se conserva «Volver a Inventario».
- C-14 a C-16, del contrato: marco, kit y `_BarraGuardado`; las 4 pestañas `pl-tab` pasan a secciones a la vista; aviso solo en `OtraPlantilla` (D4) y del vendedor compartido (D5); textos de §4; validación de cliente con el kit si el contrato lo permite, y si no, se conserva jQuery Validate.
- Se ajustan `ContratoCreditoVisibilidadPorRolHttpTests` y el e2e-js `contratos-ui`.
- Lo implementado y sus precisiones: §0.

**T4 · Medios, Envíos y Dólar** (dos ejecutores; validación estimada en 2 h)
- **Medios (D7):** POST nuevo `EditarCuotasTarjeta`. Por cada fila compara contra la base y actualiza solo las que cambiaron; arma el comando desde la fila guardada; compone el signo en el servidor; aplica `BloqueadaPorChequeAsync`; va todo en una transacción; usa la misma auditoría de `ActualizarPlanGlobalAsync`; ante un rechazo conserva lo escrito, como `MediosPagoRechazado`. También cubre los medios sin tarjeta.
- **Medios, además:** confirmación propia para eliminar el medio «Crédito personal»; se conserva `sessionStorage`; se regenera el inventario de acciones y se corre `AutorizacionMutantesSinEfectosHttpTests`.
- **Envíos:** `scope="rowgroup"`, `caption` y anunciador.
- **Dólar (D3):** aviso con enlace en Dólar de hoy; «Cargar a mano» en el chip, con `moneda.updaterate`, que abre la ventana en Dólar de hoy con `data-dialogo-al-cargar`; un nombre por operación; confirmación al cambiar la fuente.

**T5 · Crédito personal, Puntajes, Mora y Numeración** (coordinador; validación estimada en 2 h 30)
- **Crédito personal (D8):** transacción en el guardado de la barra, dentro del servicio; POST propio para «Agregar el plan» y «Agregar el perfil», con el control de medio eliminado y los permisos de hoy; aviso de cambios pendientes; `h2` por sección; el error abre su sección; aviso al cambiar las cuotas de un plan habilitado para dólares (DF-6); conservar lo escrito tras un rechazo en Créditos en dólares (`ConfiguracionPagoController.cs:1053-1073`).
- **Pruebas que hay que adaptar:** `ConfiguracionPagoControllerTests.cs:175-464` (12 llamadas), `ConfiguracionCreditoLimitesPermisoHttpTests`, `PerfilesPorRolQaHttpTests`, `ReferenciasCreditoHttpTests`, `ConfiguracionPagoMedioRecuperacionHttpTests`, `e2e-tx/financiero/financiero.spec.js:120-123` (no corre en el CI: se corre en local) y `scripts/qa/*` solo si usan `nuevaCuotaCantidad`. Se regenera el inventario de acciones.
- **Puntajes:** «Aplicar» se habilita después de mirar y la confirmación dice cuántos cambian. Recálculo deja de cargar `credito-personal-config.js` y usa `data-prevent-double-submit`.
- **Mora:** los textos de §4. Deja de cargar `credito-personal-config.js` y usa `:has()` para lo dependiente.
- **Numeración (D6):** método del servicio «rige la numeración de Tipos» y solo lectura con enlace.

### Bloque B · funcional (la aprobación lo autoriza; PR-3, cada uno con sus pruebas)

- **B-1, semilla de límites coherente para bases nuevas (DF-1).** Si requiere una migración que toque filas existentes, se para y se consulta.
- **B-2, recálculo global de puntajes** en transacción (DF-9).
- **B-3, prefijos repetidos entre tipos:** se rechazan (DF-10).
- **B-4, baja del medio «Crédito personal»:** se bloquea si hay planes activos (DF-5).
- **B-5, purga de los candidatos E.** Se regenera el inventario de acciones.
- **B-6, auditoría** de los cambios que hoy no quedan registrados (R10).
- **B-8, fuente única del vendedor.** Al crear, guardar o activar una plantilla del contrato se copia de Empresa a la plantilla y se quita la copia inversa. En la plantilla, los datos quedan en solo lectura con enlace.
- **B-9, rechazos con código y destino:** «Configurar…» con vuelta en venta, cotización, caja y contrato, con `Url.GetSafeReturnUrl` (`Helpers/UrlHelperExtensions.cs:8-9`) y solo con el permiso de destino.

**Reutilización:** `_ModuloTabs` y `NavegacionConfiguracion`; `_EncabezadoConfiguracion`, `_BarraGuardado` y `_RechazoConfiguracion`; `erp-dialogo` con `data-dialogo-al-cargar`; `erp-seccion`, `alert-erp-*` y `erp-tabla`; `erp-listado__paginas` y `erp-filtros-rapidos`; `data-confirm` y `_ConfirmModal`; `data-prevent-double-submit`; `Url.GetSafeReturnUrl`; `TextoUi.Cantidad`; `Helpers/DolarHoyUi`.

**Fuera de alcance, para una purga posterior:** mover parciales a `Shared` y renombrar `ConfigPagoTab`, `data-cfg-depende` y `data-doc-si`. Son unas 64 apariciones en 31 archivos, sin cambio visible.

## 8. Verificación (§29 y §30)

- **Por tanda:** `dotnet build` y las clases de prueba de lo tocado, filtradas. Son las nombradas en cada tanda, más:
  - `MediosPagoUiTests`, `ConfiguracionPagoGlobalAdminViewTests` y `ConfiguracionRechazoConservaLoEscritoHttpTests`;
  - `MonedaConfiguracionPantallaHttpTests`, `MonedaCotizacionesHttpTests` y `DolarHoyUiTests`;
  - `CreditoPersonalConfigUiContractTests` y `ConfiguracionPunitorioUiContractTests`;
  - `ConfiguracionMoraUiContractTests` y `MantenimientoControllerTests`;
  - `PrefijosNumeracionPantallaHttpTests`;
  - `DocumentosConfigPantallasHttpTests` y `DocumentosConfigUiTests`;
  - `AyudaCatalogoTests` y `AyudaRotulosTests`.
- **Antes de cada push:** el harness `e2e-js` completo, con `configuracion-ui4`, `contratos-ui`, `dolares-ui2`, `mora-confirmaciones` y `pestanas-teclado`. Además: contrastar los textos que buscan las specs de `e2e/` con los archivos cambiados, `git diff --check`, `npm run css:build` y `css:check`, y el control de secretos.
- **Integridad, por SQL sobre el clon:** guardar sin cambios no altera filas; en Medios, una cuota cambiada altera solo su fila; en Crédito personal, un error deja la base igual que antes.
- **QA visual de nivel 1**, solo de las pantallas cambiadas:
  - Chromium a 390, 768, 1366 y 1920, más zoom de 200 %;
  - letra, contraste, desbordes, foco, Esc y vuelta del foco;
  - axe con las etiquetas WCAG 2.2 y consola sin errores;
  - perfiles: SuperAdmin; Administrador, que solo ve (Inicio sin «Configurar»); Gerente, con Documentos y sin `configuracion.view`, para probar la entrada; Vendedor, sin acceso;
  - estados: Inicio con faltantes, sobre un clon sin recargo general ni plantilla activa; el dólar en sus estados; medio quitado y recuperable; `OtraPlantilla`.
- **Presupuesto de validación:** unas 8 h repartidas en las cinco tandas. Si se duplica, se para y se informa.
- **Antes y después:** una página por funcionalidad (§34).
- **Documentos:** `docs/ux-ui/modulos/configuracion/{descubrimiento,diagnostico,plan,cobertura,validacion}.md`, sin datos personales. STATUS e historial; el REGISTRY solo si cambia un componente compartido (`_ConfirmModal`).

## 9. Comparación de eficiencia (§27.4)

«Hoy» es lo medido por A3 desde el Dashboard (convención en [diagnostico.md](diagnostico.md) §2). «Propuesto» es la estimación aprobada; se mide en la QA de su tanda.

| Tarea | Hoy (medido) | Propuesto (estimado) | Tanda | Estado |
|---|---|---|---|---|
| Cambiar los recargos de N cuotas de una tarjeta | 4+3N (2 medidos y el resto contado: no había tarjetas) | N+3 desde Medios (N+5 desde el Dashboard) | T4 | Pendiente |
| Cargar el dólar a mano | 6 por la barra · 5 por el chip · 4 por la tarjeta del Dashboard | 3 por el chip (4 contando el campo) | T4 | Pendiente |
| Llegar a Datos de la empresa | 6 clics y 5 pantallas | 4 | T2 | Hecha; se mide en validacion.md |
| Llegar a Tipos de documento | no medido | 5 (hoy estimado 6) | T2 | Hecha; se mide en validacion.md |
| Llegar a Calidad de datos | no medido | 3 (hoy estimado 4) | T2 | Hecha; se mide en validacion.md |
| Entrar a Configuración | 2, siempre a Medios | 2, a Inicio o a la única área | T2 | Hecha |
| Cambiar el precio de un envío | 5 | = | — | — |
| Agregar un plan de crédito personal | 6-7 | = (cambia el guardado, no el camino) | T5 | Pendiente |
| Cambiar el recargo por atraso | 7 | = | — | — |
| Cambiar la configuración de mora | 6 | = | — | — |

**Diferencias entre lo estimado y lo medido.**
- En las cuotas de una tarjeta, el plan contó 3N+2 desde Medios; la medición, 4+3N desde el Dashboard. La diferencia es la entrada.
- En el dólar a mano, A4 estimó 5 (4 por el chip) y se midieron 6 y 5: la medición cuenta el clic en el campo. La tarjeta del Dashboard ya permite hacerlo en 4, un camino que el plan no consideró.
- En Datos de la empresa, A4 estimó 7 y se midieron 6.
- Ninguna diferencia toca una regla, un permiso o un dato: el plan no cambia (§7, Paso 1).

## 10. Revisión independiente (A7)

Veredicto «apto con correcciones». Sus cuatro bloqueantes están incorporados:
- **D4:** la plantilla vieja es requisito siempre (`ContratoVentaCreditoService.cs:412-417, 534-555, 160-173`); estados Coincide, Difiere y OtraPlantilla (`PlantillaContratoCreditoService.cs:189-225`); las dos sintaxis de variables son alias del mismo diccionario (`DocumentoCatalogo.cs:277-310`).
- **D5:** Empresa escribe solo en plantillas activas, y activar copia la plantilla sobre Empresa: va a B-8.
- **D8 por sección** perdía el control de medio eliminado (`ConfiguracionPagoController.cs:631`), el doble permiso de límites (`:443-453`) y la regla cruzada de cuotas sin recargo (`:588-598`). El POST único lo fijan 12 llamadas en `ConfiguracionPagoControllerTests` y `e2e-tx/financiero`.
- **D7:** cheque (`:96-106`), signo compuesto en JS (`configuracion-pagos.js:49-83`), medios sin tarjeta y sin `RowVersion`; `ActualizarPlanGlobalAsync` pisa todo y siempre audita.
- **D2 y D3:** `NavegacionModulosTests` fija 8 entradas; `Mora` pertenece a Clientes (`NavegacionModulos.cs:82`); `[PermisoRequerido]` admite un solo módulo; `MonedaCotizacionesHttpTests:64-90`, `NavegacionConfiguracionTests:86-96` y las guías de `AyudaMoneda` dependen de las 4 vistas.
