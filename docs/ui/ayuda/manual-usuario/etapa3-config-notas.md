# Etapa 3, tanda 2: Configuración e Ingreso y Mi perfil (notas del ejecutor)

Rama `task/manual-config`, desde 12c6bb62. Escritas leyendo el código (vistas, JS, controllers y `[PermisoRequerido]`), sin navegador.
Las secciones 12 y 14 de `cobertura.md` están reescritas abajo para que el coordinador las copie. Capturas: pendientes en todas.

## Guías nuevas

Módulo nuevo `configuracion` («Configuración», ícono `settings`, el del menú del usuario): `Helpers/Ayuda/Modulos/AyudaConfiguracion.cs`.
Parciales en `Views/Ayuda/Guias/Configuracion/`.

| Clave | Título | Parcial | Permisos (alcanza uno) | Recorrido |
|---|---|---|---|---|
| configuracion-medios-pago | Cargar los medios de pago, las tarjetas y las cuotas | `_MediosPago` | `configuracion.update` | — |
| configuracion-envios-armados | Fijar los precios de envíos y armados | `_EnviosArmados` | `configuracion.update` | — |
| configuracion-rentabilidad | Fijar los límites de margen | `_Rentabilidad` | `configuracion.update` | — |
| configuracion-credito-personal | Configurar el crédito personal | `_CreditoPersonal` | `configuracion.update`, `configuracion.managepunitorio` | — |
| configuracion-contrato-credito | Mantener las plantillas del contrato de crédito | `_ContratoCredito` | `configuracion.update` | configuracion-contrato-credito |
| configuracion-credito-sin-confirmar | Cancelar solas las ventas a crédito sin confirmar | `_CreditoSinConfirmar` | `configuracion.update` | — |
| configuracion-mora | Configurar la mora | `_Mora` | `mora.config` | configuracion-mora |
| configuracion-recalcular-puntajes | Recalcular los puntajes de los clientes | `_RecalcularPuntajes` | `configuracion.recalcularscoringglobal` | — |
| configuracion-datos-cliente | Avisar cuándo revisar los datos de un cliente | `_DatosCliente` | `configuracion.update` | — |
| configuracion-prefijos | Cambiar los prefijos de numeración | `_Prefijos` | `configuracion.update` | — |
| configuracion-documentos | Configurar los documentos | `_Documentos` | `documentos.managetemplates`, `managerules`, `managetypes` | — |

Ingreso y Mi perfil: módulo general «Para empezar» (sin permisos), `Helpers/Ayuda/Modulos/AyudaCuenta.cs` (solo `Guias`), parciales en
`Views/Ayuda/Guias/Inicio/`. Pantalla asociada: `Dashboard/Index`, como `primeros-pasos` (las páginas de Identity no son controllers y
`CadaPantalla_EsUnaAccionGetDeUnController` exige uno).

| Clave | Título | Parcial | Completa |
|---|---|---|---|
| cuenta-no-puedo-entrar | Si no podés entrar al sistema | `_NoPuedoEntrar` | la parcial del bloqueo: 5 intentos, 5 minutos, «Acceso bloqueado temporalmente», usuario inactivo, contraseña olvidada |
| cuenta-acceso-denegado | Si el sistema dice «Acceso denegado» | `_AccesoDenegado` | la parcial del 403: «Volver atrás», «Volver al Dashboard», pedir el permiso |
| cuenta-mi-perfil | Cambiar tu teléfono en Mi perfil | `_MiPerfil` | la que faltaba |

`_PrimerosPasos` no se tocó. Calidad de datos (`CalidadDatos`): **fuera de esta tanda** (rediseño de Clientes en pausa en otra conversación).
El Dólar no se tocó.

Criterio de permisos: las guías de una pantalla que se cambia piden el permiso de cambiarla (`configuracion.update`), como `caja-abrir`. Quien
solo tiene `configuracion.view` no ve guías en el diálogo: el botón de ayuda abre el panel general.

## Diálogo «¿Cómo funciona la configuración?»

`Views/ConfiguracionPago/_AyudaConfiguracion.cshtml`, junto a `_ConfiguracionPagoTabs.cshtml` (la navegación común de Configuración, que
dibuja `_EncabezadoConfiguracion`): por eso no va en `Views/Shared`. Once guías, lista «¿Qué querés hacer?» en tres grupos (Ventas y cobros,
Créditos y mora, Datos y documentos). Incluido con `<partial name="~/Views/ConfiguracionPago/_AyudaConfiguracion.cshtml" />` antes de
`@section Scripts` (o al final si no hay) en 22 vistas: `ConfiguracionPago/MediosPago_tw`, `CreditoPersonal_tw`, `ServiciosVenta/Index_tw`,
`ConfiguracionRentabilidad/Index_tw`, `ConfiguracionContratoCredito/Index_tw`, `PlantillaContratoCredito/Index` y `CreateEdit`,
`VencimientoCreditos/Index_tw`, `Mora/ConfiguracionExpandida`, `Mantenimiento/ScoringGlobal_tw`, `ConfiguracionCliente/Index_tw`,
`PrefijosNumeracion/Index_tw` y las diez de `DocumentosConfig` (Plantillas, PlantillaEdit, Reglas, ReglaEdit, Paquetes, PaqueteEdit, Tipos,
TipoEdit, Empresa, Variables). No está en `ConfiguracionMoneda` (tiene `_AyudaMoneda`) ni en `CalidadDatos`.

Para el coordinador: sumar a `AyudaCatalogoTests.ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio`
`[InlineData("Views/ConfiguracionPago/_AyudaConfiguracion.cshtml", "configuracion", "ConfiguracionPago", "MediosPago")]` (la prueba está
fuera de mi alcance de escritura).

## Recorridos

| Clave | Inicio | Permisos de la pantalla | Pasos |
|---|---|---|---|
| configuracion-mora | `Mora/ConfiguracionExpandida` | `cobranzas.viewarrears` + `mora.config` | 1 Completar `configuracion-mora-aviso` · 2 Completar `configuracion-mora-gracia` · 3 Completar `configuracion-mora-acuerdo` · 4 Completar `configuracion-mora-revision` (sección) · 5 Mirar `[data-cfg-barra]` («Guardar cambios», termina ahí) |
| configuracion-contrato-credito | `PlantillaContratoCredito/Index` | `configuracion.view` | 1 Tocar `configuracion-contrato-nueva` («Nueva plantilla», enlace a Create) · 2 Completar `#pl-panel-general` · 3 Tocar `#pl-tab-vendedor` (pestaña por JS, sin `Navega`) · 4 Completar `#pl-panel-vendedor` · 5 Tocar `#pl-tab-contrato` · 6 Completar `#pl-panel-contrato` · 7 Mirar `configuracion-contrato-guardar` («Crear plantilla», termina ahí). Pasos 2 a 7 con `Pantalla: PlantillaContratoCredito/Create` |

Anclas nuevas (`data-ayuda-ancla` justo después del nombre de la etiqueta, sin separar atributos): `Views/Mora/ConfiguracionExpandida.cshtml`
(tres `div.erp-campo` de «Plazos» y la sección «Revisión de cuotas»), `Views/PlantillaContratoCredito/Index.cshtml` («Nueva plantilla» del
encabezado) y `CreateEdit.cshtml` (`div.pl-form-actions`). Los ids `pl-tab-*` y `pl-panel-*` ya existían.

Sin recorrido:

- **Medios de pago y Crédito personal (Propuesto).** Las altas se hacen en ventanas `<dialog>` abiertas con `showModal()`
  (`Views/ConfiguracionPago/_MediosDialogos.cshtml`, `CreditoPersonal_tw.cshtml` `#m-cuota`; `wwwroot/js/shared-ui.js:417`). Driver.js
  dibuja el globo y la capa en `document.body`, y una ventana modal queda en la capa superior y deja inerte el resto: el globo quedaría detrás
  y sin poder tocarse. **Inferido del código, no comprobado en el navegador.** Si el motor llega a acompañar dentro de un `<dialog>`, los dos
  recorridos están listos para escribir (ids `nuevaCuotaCantidad`, `nuevaCuotaTasaMensual`; `medios-tarjeta-nombre`). En Medios de pago,
  además, «Agregar tarjeta» aparece solo con una tarjeta elegida en la lista, y elegirla recarga la página con `?medioId=`.
- **Documentos (Propuesto, «Nueva regla»).** No entró en el presupuesto. El botón «Nueva …» es común a las cuatro listas
  (`Views/DocumentosConfig/_Encabezado.cshtml`), así que un ancla ahí sirve para la de cada lista; el editor de reglas tiene ids propios
  (`doc-evento`, `doc-destino`).
- Eliminar un medio de pago: destructiva. Envíos y armados, márgenes, ventas a crédito sin confirmar, datos de cliente y prefijos: uno o dos
  pasos evidentes (un formulario corto con «Guardar»). Recálculo de puntajes: irreversible («Aplicar»). Las seis tareas de Ingreso y Mi
  perfil: uno o dos pasos evidentes o solo consulta (sin sesión, además, no hay ayuda).

## Filas reescritas para `cobertura.md`

### 12. Configuración

Texto de cabecera propuesto: «Menú del usuario › «Configuración»: Ventas y cobros · Dólar (sección 11) · Créditos y mora · Datos y documentos
(`Helpers/NavegacionConfiguracion.cs:39-69`). Sin «Editar» en el rol: «Solo lectura…». En la ayuda es el módulo «Configuración»
(`Helpers/Ayuda/Modulos/AyudaConfiguracion.cs`): 11 guías y 2 recorridos de tarea. El diálogo «¿Cómo funciona la configuración?»
(`Views/ConfiguracionPago/_AyudaConfiguracion.cshtml`, lista «¿Qué querés hacer?» en tres grupos) está en las 22 pantallas de la sección,
salvo el Dólar y Calidad de datos.»

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar los medios de pago y las tarjetas: «Agregar tarjeta» → «Agregar cuotas» («Cantidad de cuotas», «¿Qué se cobra?», «Porcentaje») → «Guardar»; «Editar», «Editar tarjeta», «Editar medio», «Quitar», «Volver a usar», «Agregar medio» | `ConfiguracionPago/MediosPago` | `configuracion.view` / `update` | configuracion-medios-pago | Propuesto (tarea: agregar una tarjeta y sus cuotas): las altas son ventanas `<dialog>` modales y hoy el recorrido no puede acompañar dentro de ellas; además «Agregar tarjeta» depende del medio elegido | P-cat | Recorrido, cuando el motor acompañe dentro de un `<dialog>` |
| Eliminar un medio de pago: «Editar medio» → «Eliminar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago (aviso «Eliminar») | No requiere: destructiva (si se vuelve a agregar, sus tarjetas y cuotas vuelven quitadas) | P-cat | — |
| Fijar los precios de envíos y armados: «Precio al cliente», «Costo», «Se ofrece» → «Guardar precios» | `ServiciosVenta` | `configuracion.update` | configuracion-envios-armados | No requiere: uno o dos pasos evidentes | P-cat | — (U-30, aparte) |
| Fijar los márgenes de rentabilidad: «Margen bajo: menos de», «Margen alto: desde» → «Guardar» | `ConfiguracionRentabilidad` | `configuracion.update` | configuracion-rentabilidad | No requiere: uno o dos pasos evidentes | P-cat | — |
| Configurar el crédito personal: «Agregar un plan», «Recargo general y gastos», «Límite de crédito por puntaje», «Perfiles de clientes», «Referencias del cliente», «Colores de la cuota al simular» → «Guardar cambios»; «Recargo por atraso» → «Cambiar» → «Guardar el recargo»; «Créditos en dólares» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update`; límites: además `clientes.managecreditlimits`; recargo por atraso: `configuracion.viewpunitorio` / `managepunitorio` | configuracion-credito-personal | Propuesto (tarea: agregar un plan): «Agregar un plan» abre una ventana `<dialog>` modal | P-cat | Recorrido, cuando el motor acompañe dentro de un `<dialog>` |
| Mantener las plantillas de contrato: «Plantilla del contrato» → «Guardar plantilla»; «Todas las plantillas» → «Nueva plantilla» (General, Vendedor, Contrato, Pagaré) → «Crear plantilla»; «Editar», «Desactivar» / «Activar», «Aplicar al impreso» | `ConfiguracionContratoCredito`, `PlantillaContratoCredito/Index`, `Create`, `Edit` | `configuracion.view` / `update` | configuracion-contrato-credito | `configuracion-contrato-credito` (de tarea, 7 pasos: empieza en la lista, «Nueva plantilla» y las pestañas; termina antes de «Crear plantilla»; sin «Aplicar al impreso») | P-cat | — (U-31, U-32, U-33 y los nuevos 1 y 2 de estas notas, aparte) |
| Configurar el vencimiento de las ventas a crédito sin confirmar: «Cancelar a los» → «Guardar»; «Qué pasaría hoy» | `VencimientoCreditos` | `configuracion.update` | configuracion-credito-sin-confirmar (hacer-una-venta sigue diciendo dónde se fija) | No requiere: uno o dos pasos evidentes | P-cat | — |
| Configurar la mora: «Plazos» y «Revisión de cuotas» → «Guardar cambios» | `Mora/ConfiguracionExpandida` | `mora.config` + `cobranzas.viewarrears` | configuracion-mora | `configuracion-mora` (de tarea, 5 pasos; termina antes de «Guardar cambios») | P-cat | — (U-30, aparte) |
| Recalcular los puntajes: «Ver qué cambiaría» → «Aplicar» | `Mantenimiento/ScoringGlobal` | `configuracion.recalcularscoringglobal` | configuracion-recalcular-puntajes | No requiere: irreversible | P-cat | — |
| Fijar cada cuánto se avisa revisar los datos del cliente: «Avisar cada», «Guardar» | `ConfiguracionCliente` | `configuracion.update` | configuracion-datos-cliente | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cambiar los prefijos de numeración: «Volver al original», «Guardar prefijos» | `PrefijosNumeracion` | `configuracion.update` | configuracion-prefijos | No requiere: uno o dos pasos evidentes | P-cat | Confirmar qué pasa con el contador al cambiar un prefijo: el artículo dice solo lo de la pantalla («Los ya emitidos no cambian») |
| Configurar los documentos: «Plantillas», «Reglas», «Paquetes»; en «Más», «Tipos de documento», «Datos de la empresa», «Variables» | `DocumentosConfig/*` | `documentos.managetemplates` / `managerules` / `managetypes` | configuracion-documentos | Propuesto (tarea: nueva regla, con el ancla en el botón común de `_Encabezado.cshtml`) | P-cat | Recorrido |
| Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades | `CalidadDatos` | `calidaddatos.view` / `export` / `correct` / `revalidate` | — | Propuesto (corregir con planilla, hasta aplicar) | No | Artículo: fuera de esta tanda (rediseño de Clientes en pausa) |

### 14. Ingreso y Mi perfil (Identity)

Texto de cabecera propuesto: «Guías del módulo general «Para empezar» (`Helpers/Ayuda/Modulos/AyudaCuenta.cs`): sin permisos. Sin sesión la
ayuda no se muestra: la del ingreso sirve para el centro de ayuda y el manual impreso. Asociadas al Inicio, como primeros-pasos.»

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Iniciar sesión: «Usuario», «Contraseña», «Mantener sesión iniciada» → «Iniciar sesión» | `Identity/Account/Login` | sin sesión | primeros-pasos; cuenta-no-puedo-entrar | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aceptar los términos en el primer ingreso: «Nombre completo» → «Aceptar y continuar» | `Identity/Account/Login` (términos) | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — (U-46, aparte: la guía no lo menciona por decisión del propietario) |
| Saber por qué no podés entrar: «Usuario o contraseña incorrectos.»; 5 intentos fallidos bloquean 5 minutos; usuario inactivo; «Acceso bloqueado temporalmente» → «Volver a iniciar sesión»; «¿Olvidaste tu contraseña o no tenés acceso? Contactá al administrador.» | `Login`, `Lockout` | sin sesión | cuenta-no-puedo-entrar | No requiere: solo consulta | P-cat | — (U-45, aparte) |
| Entender el acceso denegado: «403 — Acceso Denegado» → «Volver atrás», «Volver al Dashboard» | `AccessDenied` | con sesión | cuenta-acceso-denegado | No requiere: solo consulta | P-cat | — (nuevo 3 de estas notas, aparte) |
| Cambiar el teléfono en «Mi perfil»: «Teléfono» → «Guardar» | `Identity/Account/Manage` | con sesión | cuenta-mi-perfil | No requiere: uno o dos pasos evidentes | P-cat | — (U-45, aparte) |
| Cerrar sesión: tu nombre › «Cerrar sesión» | menú del usuario | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |

### Resumen por módulo (filas 12 y 14)

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 12. Configuración | 13 | 12 | 0 | 1 | 0 | 2 | 4 | 7 | 0 | 5 |
| 14. Ingreso y Mi perfil (Identity) | 6 | 6 | 0 | 0 | 0 | 0 | 0 | 6 | 0 | 0 |

Con pendiente en la 12: medios de pago, crédito personal y documentos (recorrido), prefijos (el contador) y Calidad de datos.

Catálogo: +14 guías (11 de Configuración y 3 de «Para empezar»), +2 recorridos de tarea, +1 diálogo, +1 módulo.

## Problemas de usabilidad nuevos (para `usabilidad.md`)

Líneas comprobadas en `task/manual-config` (12c6bb62 más estos cambios).

1. **El recargo por atraso tiene otro nombre en las plantillas de contrato.** Crédito personal lo llama «Recargo por atraso»
   (`Views/ConfiguracionPago/_CreditoAtraso.cshtml:32-33`). Las plantillas dicen «Configuración → Punitorios»
   (`Views/ConfiguracionContratoCredito/Index_tw.cshtml:210`, `Views/PlantillaContratoCredito/CreateEdit.cshtml:224`), «mora según
   Configuración → Punitorios» (`Views/PlantillaContratoCredito/Index.cshtml:111`) y «Según Punitorios vigentes» (`:225`). No existe una
   sección «Punitorios». La guía dice «el recargo por atraso de «Crédito personal»». Amplía U-33.
2. **Dos listas de variables distintas para el mismo contrato.** «Plantilla de contrato de venta» lista variables con la forma
   `{{Comprador.NombreCompleto}}` (`Views/ConfiguracionContratoCredito/Index_tw.cshtml:15` y siguientes). El editor de
   `PlantillaContratoCredito` inserta `{{COMPRADOR_NOMBRE}}` (`CreateEdit.cshtml:17`, `:243`, `:326`). No comprobé cuál acepta la generación
   del contrato. La guía no lista variables.
3. **«Volver al Dashboard».** El acceso denegado usa «Dashboard» (`Areas/Identity/Pages/Account/AccessDenied.cshtml:17`); el resto del ERP
   dice «Inicio». La guía explica que lleva al Inicio.
4. **Un usuario desactivado no sabe que lo está.** Ve «Usuario o contraseña incorrectos.» (`Services/ActiveUserSignInManager.cs:36`,
   `Areas/Identity/Pages/Account/Login.cshtml.cs:261`). Puede ser a propósito, para no revelar qué cuentas existen (como R-D4 con el bloqueo).
   La guía lo dice.
5. **Las plantillas de contrato no tienen la navegación de Configuración.** Ninguna de las tres pantallas usa `_EncabezadoConfiguracion`
   (ni sus pestañas); la lista tiene una miga «Inicio / Plantillas de contrato» (`Views/PlantillaContratoCredito/Index.cshtml:27-31`).
   Amplía U-31.

Correcciones a la matriz (no son de la pantalla): el motivo de «Eliminar un medio de pago» decía «irreversible»; la confirmación dice que,
si se vuelve a agregar, sus tarjetas y cuotas vuelven quitadas (`Views/ConfiguracionPago/_MediosDialogos.cshtml:155`). Ahora dice
«destructiva».

## Pruebas

- `dotnet build TheBuryProyect.csproj`: correcta, 0 errores (1 advertencia previa en `Views/OrdenCompra/Create_tw.cshtml`).
- Ayuda (`AyudaCatalogoTests`, `AyudaRotulosTests`, `AyudaManualHttpTests`, `AyudaModulosEjemplosTests`): 54/54.
- Vistas tocadas, 39 clases (Configuración de pago, crédito, punitorio, mora, contrato, documentos, prefijos, servicios, vencimiento,
  navegación, CSP, accesibilidad…): 642/643 en la primera corrida. Falló
  `ContratoCreditoVisibilidadPorRolHttpTests.PlantillaDeContrato_EsEditableExactamenteParaQuienPuedeGuardarla(Administrador)`: busca
  «Guardar plantilla» en la página del contrato para saber si el usuario puede guardar, y el diálogo traía la guía de Documentos, que nombraba
  el botón «Guardar plantilla» del editor de documentos. Se corrigió la guía (dice «guardá con el botón de la barra de abajo», con el motivo en
  su comentario), no la prueba. Después: esa clase + Ayuda + `DocumentosConfigPantallasHttpTests`, 121/121.
- Arquitectura y contratos (`Arquitectura|Contract|Convencion`): 992/992.
- `git diff --check`: sin errores.

## Lo que no pude comprobar

- Nada en el navegador: el diálogo en las 22 pantallas (a 390, 768, 1366 y 1920), cada artículo contra su pantalla, los dos recorridos de
  punta a punta (también con Esc) y la vista de impresión del manual.
- Que el recorrido no pueda acompañar dentro de un `<dialog>` modal: lo deduje del código del motor y de Driver.js.
- En `configuracion-contrato-credito`, que el paso 1 siga en `Create` (dos páginas, como `seguridad-editar-usuario`) y que las pestañas
  respondan al toque durante el recorrido.
- En `configuracion-mora`, que la sección «Revisión de cuotas» (paso 4) entre en el viewport de 390 junto con su globo.
- Qué pasa con el contador de numeración al cambiar un prefijo.
- Las guías de «Para empezar» en `Manage` y `AccessDenied` (páginas Razor, sin controller): el panel general no las asocia a esas pantallas;
  se ven en el centro, en el Inicio y en el manual.
