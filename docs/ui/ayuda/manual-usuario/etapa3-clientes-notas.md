# Etapa 3 «Clientes»: guías, recorridos y problemas de uso

Etapa 3, tanda 2, en `task/manual-clientes` (desde c75b150b). Los artículos describen las pantallas tal como están hoy en esta rama,
escritos leyendo las vistas, los controllers, el JS y los servicios. Sin capturas: «Captura: pendiente» en todas las guías.

Al aplicar el rediseño de Clientes, correr `/manual-usuario actualizar clientes`.

## Lo que hay

- Módulo de ayuda `clientes` (`Helpers/Ayuda/Modulos/AyudaClientes.cs`), registrado en `Helpers/Ayuda/CatalogoAyuda.cs` (después de
  Ventas): 18 guías y 3 recorridos de tarea.
- Diálogo «¿Cómo funciona Clientes?» (`Views/Cliente/_AyudaClientes.cshtml`, id `ayuda-clientes`), con la lista «¿Qué querés hacer?» en
  cinco grupos: Clientes, Créditos, Cobranza y mora, Documentación y Calidad de datos. Está en 21 vistas: `Cliente/Index_tw`, `Details_tw`,
  `Edit_tw`, `Create_tw`, `Delete_tw`; `Credito/Index_tw`, `Details_tw`, `PagarCuota_tw`, `AdelantarCuota_tw`, `CuotasVencidas_tw`;
  `Mora/Index`, `ClientesMora`, `Alertas`, `Logs`, `FichaCliente` (no en `ConfiguracionExpandida`); `DocumentoCliente/Index_tw`,
  `Details_tw`, `Upload_tw`; `CalidadDatos/Index`, `Corregir`, `Correccion`. No está en `Credito/ConfigurarVenta*` ni en las vistas del
  contrato (las trabaja otra tarea).
- Anclas nuevas (`data-ayuda-ancla`, solo el atributo): `clientes-credito-detalle` (`Views/Credito/_PanelClientePartial.cshtml:147`,
  «Ver detalle del crédito»), `clientes-pagar-cuota` (`Views/Credito/Details_tw.cshtml:165`, «Pagar cuota»), `clientes-pago-vista-previa`
  (`Views/Credito/PagarCuota_tw.cshtml:241`, «Vista previa del pago»), `clientes-pago-datos` (`Views/Credito/PagarCuota_tw.cshtml:180`, agregada en la QA) y `clientes-promesa-guardar` (`Views/Mora/FichaCliente.cshtml:632`,
  «Guardar promesa»). Los demás pasos usan ids y `data-*` que ya existían.
- `AyudaCatalogoTests`: una línea `InlineData` más en `ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio` para el diálogo
  nuevo. Si otra tanda agrega la suya en el mismo lugar, el conflicto es de una línea.

**Corrección del pedido.** Calidad de datos no está en el grupo del menú «Clientes» (`Helpers/NavegacionModulos.cs`): está en
Configuración › Datos y documentos › «Calidad de datos» (`Helpers/NavegacionConfiguracion.cs:68`). Al listado de clientes llega por el
botón «N por completar» (`Views/Cliente/_ClientesResultados.cshtml:106`, ViewComponent `CalidadDatosAviso`). Como pidió el coordinador,
la guía está en el módulo `clientes` y su diálogo, y en `cobertura.md` sigue en la sección 12. El artículo dice dónde está en el menú.

## Guías

Todas en `Views/Ayuda/Guias/Clientes/`. Captura: pendiente en todas.

| Clave | Título | Parcial | Permisos | Recorrido |
|---|---|---|---|---|
| clientes-alta | Dar de alta un cliente | `_AltaCliente.cshtml` | `clientes.create` | — (propuesto) |
| clientes-buscar-ficha | Buscar un cliente y leer su ficha | `_BuscarYFicha.cshtml` | `clientes.view` | — |
| clientes-modificar | Modificar los datos de un cliente | `_ModificarCliente.cshtml` | `clientes.update` | — (propuesto) |
| clientes-revisar-credito | Revisar el crédito de un cliente | `_RevisarCredito.cshtml` | `clientes.update`, `managecreditlimits`, `consultbcra` | — |
| clientes-referencias | Cargar las referencias de un cliente | `_Referencias.cshtml` | `clientes.update` | — |
| clientes-datos-contrato | Completar los datos del cliente para el contrato | `_DatosContrato.cshtml` | `clientes.update` | — (propuesto) |
| clientes-marcados | Actuar sobre varios clientes marcados | `_ClientesMarcados.cshtml` | `clientes.export`, `update`, `delete` | — |
| clientes-planillas | Importar o exportar clientes con una planilla | `_Planillas.cshtml` | `clientes.importar`, `export` | — |
| clientes-baja | Dar de baja un cliente | `_BajaCliente.cshtml` | `clientes.delete` | — |
| clientes-creditos-consultar | Consultar la cartera de créditos | `_ConsultarCreditos.cshtml` | `creditos.view` | — |
| clientes-pagar-cuota | Pagar o adelantar cuotas | `_PagarCuota.cshtml` | `cobranzas.payinstallment` | `clientes-pagar-cuota` |
| clientes-punitorio | Aplicar o anular un punitorio | `_Punitorio.cshtml` | `cobranzas.applyfine`, `revertfine` | — |
| clientes-aprobar-cancelar-credito | Aprobar, rechazar o cancelar un crédito | `_AprobarCancelarCredito.cshtml` | `creditos.approve` | — |
| clientes-mora-seguir | Seguir la cobranza y la mora | `_SeguirMora.cshtml` | `mora.view` | — |
| clientes-mora-gestionar | Gestionar a un cliente en mora | `_GestionarMora.cshtml` | `mora.manage` | `clientes-mora-promesa` |
| clientes-documentos-buscar | Buscar y revisar documentos de clientes | `_BuscarDocumentos.cshtml` | `clientes.viewdocs` | — |
| clientes-documentos-subir | Subir, verificar o rechazar un documento | `_SubirDocumento.cshtml` | `clientes.uploaddocs`, `verifydocs`, `rejectdocs`, `deletedocs` | `clientes-documentos-subir` |
| clientes-calidad-datos | Revisar y corregir la calidad de los datos | `_CalidadDatos.cshtml` | `calidaddatos.view` | — |

Las guías de dinero (pagos, punitorio, mora, acuerdos) describen la pantalla y no recomiendan importes ni decisiones. La de aprobar
describe lo que pasa (queda aprobado), no lo que promete la ventana (U-10). Los mensajes de error citados son los del servidor:
«Ya existe un cliente con ese tipo y número de documento.», el de concurrencia de `Services/ClienteService.cs:376`, «Debe existir una caja
abierta para registrar el pago.» y los de `wwwroot/js/credito-pagar-cuota.js`.

## Recorridos de tarea

Los tres empiezan en el listado de su pestaña (las demás pantallas necesitan el id del crédito, el cliente o el documento) y terminan
señalando el botón de guardar sin tocarlo. Ningún paso «Tocar» cae en un botón que envía.

**`clientes-pagar-cuota` — Pagar una cuota.** Empieza en `Credito/Index` (`creditos.view`). Vistas: `Credito/Index_tw`,
`_PanelClientePartial`, `Details_tw`, `PagarCuota_tw`.

1. Completar `[data-credito-user-toggle]`: abrí la tarjeta del cliente (si no está a la vista, cerrá el recorrido y buscalo: «Buscar» es un
   formulario GET y el recorrido bloquea los envíos).
2. Tocar `[data-credito-credit-toggle]`: el crédito, que despliega sus cuotas. Agregado en la QA de la tanda: el enlace del paso 3 está en
   un `<template>` que se copia al abrir el crédito, así que sin este paso el recorrido no lo encontraba.
3. Tocar `clientes-credito-detalle`: «Ver detalle del crédito».
4. Tocar `clientes-pagar-cuota` (pantalla `Credito/Details`): «Pagar cuota».
5. Completar `clientes-pago-datos` (pantalla `Credito/PagarCuota`, la sección de los datos del pago): monto, con la mención de «Pagar
   total», y medio de pago en un solo paso, para no pasar de siete.
6. Mirar `clientes-pago-vista-previa`.
7. Mirar `[data-pago-confirmar]`: «Confirmar pago», con la caja abierta; termina acá.

**`clientes-mora-promesa` — Registrar una promesa de pago.** Empieza en `Mora/ClientesMora` (`cobranzas.viewarrears` + `mora.view`).
Vistas: `Mora/ClientesMora`, `FichaCliente`.

1. Tocar `[data-mora-accion="ver-ficha"]`: «Ver ficha».
2. Completar `[data-mora-gestion="promesa"]` (pantalla `Mora/FichaCliente`): abrí «Registrar promesa» y elegí la alerta si hay varias.
3. Completar `#pr-fecha`.
4. Completar `#pr-monto` (viene el total de la deuda).
5. Completar `#pr-obs` (obligatorias).
6. Mirar `clientes-promesa-guardar`: «Guardar promesa»; termina acá.

**`clientes-documentos-subir` — Subir un documento.** Empieza en `DocumentoCliente/Index` (`clientes.viewdocs`). Vista:
`DocumentoCliente/Index_tw`.

1. Tocar `[data-documento-open-upload]`: «Subir documento» (abre el `<dialog id="modal-upload-documento">` con `showModal()`).
2. Completar `#modal-upload-clienteId`.
3. Completar `#modal-upload-tipoDocumento`.
4. Completar `#modal-dropZone` (PDF, JPG o PNG, hasta 5 MB).
5. Completar `#modal-upload-fecha-vencimiento`.
6. Mirar `#btn-submit-upload-modal`: «Subir documento» (queda pendiente de verificación); termina acá.

### Por qué las demás tareas no tienen recorrido

- **Alta y modificación (propuestos, no hechos).** El panel del cliente no es un `<dialog>`: es `#modal-cliente`, un `div` con
  `role="dialog"` que maneja `wwwroot/js/modal-form-base.js` (compartido con Proveedores). Durante un recorrido, su Tab contenido saca el
  foco del globo de Driver.js y lo lleva al panel (`modal-form-base.js:105-127`: si el foco está afuera, va al primer campo), y Esc cierra el
  panel sin mirar `html[data-erp-recorrido]` (`:351-352`). Seguridad lo resuelve en su propio JS (`wwwroot/js/seguridad-module.js:117`,
  `:191`). Arreglarlo es tocar JS compartido: queda para el coordinador. Además, el fondo queda `inert` y el globo se dibuja en `body`
  (fuera de la capa), así que no se puede asegurar desde el código que el globo quede usable encima del panel.
- **Datos para el contrato (propuesto).** Empieza en una venta concreta (`Credito/ConfigurarVenta` o `ContratoVentaCredito/Preparar`),
  vistas de Ventas que trabaja otra tarea; va dentro del recorrido de «Vender a crédito personal».
- **Planillas y Calidad de datos.** Cambiaba de «Propuesto» a «No requiere: afecta a muchos registros a la vez»: el recorrido terminaría en
  «Aplicar», que cambia todos los registros de la planilla, y los pasos anteriores (bajar, completar fuera del ERP, subir) no se pueden
  acompañar en pantalla.
- **Buscar y leer la ficha, Seguir la mora.** Antes figuraban como recorridos de pantalla propuestos; ahora «No requiere: solo
  consulta», como la cartera y los documentos. Si se quiere uno de pantalla, la ficha tiene pestañas con id estable (`#tab-resumen`,
  `#tab-credito`, `#tab-documentacion`, `#tab-datos`).
- Las demás, como estaban: uno o dos pasos evidentes (revisar el crédito, referencias, punitorio, aprobar o rechazar), muchos registros
  (marcados) o irreversibles (baja, cancelar crédito, cancelar acuerdo, eliminar documento).

## Filas reescritas de `cobertura.md`

Sección 4, cabecera (reemplaza el párrafo después de «Pestañas»):

Pestañas: Clientes · Créditos · Cobranza y mora (Panel · Clientes en mora · Alertas · Registro de procesos) · Documentación (`NavegacionModulos.cs:81-96`). En la ayuda es el módulo «Clientes» (`Helpers/Ayuda/Modulos/AyudaClientes.cs`): 18 guías (17 de esta sección y la de Calidad de datos, sección 12) y 3 recorridos de tarea, que empiezan en el listado de su pestaña porque las demás pantallas necesitan saber de qué crédito, cliente o documento se trata. El diálogo «¿Cómo funciona Clientes?» (`Views/Cliente/_AyudaClientes.cshtml`, lista «¿Qué querés hacer?» en cinco grupos) está en las pantallas de las cuatro pestañas y en las de Calidad de datos, salvo `Mora/ConfiguracionExpandida` y la configuración del crédito de una venta.

### Clientes

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Dar de alta un cliente: «Nuevo cliente» → Personales · Cónyuge · Contacto · Laboral · Crédito, con «Anterior» / «Siguiente» → «Crear cliente» | panel de `Cliente/Index` | `clientes.create`; pestaña Crédito: `clientes.configurecredit` | clientes-alta | Propuesto (dar de alta un cliente): el panel de `modal-form-base.js` retiene Tab y se cierra con Esc durante el recorrido | P-cat | Recorrido (arreglo en `modal-form-base.js`, U-nuevo-3); U-13 |
| Buscar un cliente y leer su ficha: búsqueda en vivo, «Más filtros»; ficha con Resumen · Crédito · Documentación · Datos; «Imprimir» | `Cliente/Index`, `Cliente/Details/{id}` | `clientes.view` | clientes-buscar-ficha | No requiere: solo consulta | P-cat | — |
| Modificar los datos de un cliente: «Editar» o «Editar cliente» | `Cliente/Edit/{id}` | `clientes.update` | clientes-modificar | Propuesto (el del alta, sobre la edición): mismo motivo que el alta | P-cat | Recorrido (U-nuevo-3); U-13 |
| Revisar el crédito del cliente: «Recalcular aptitud», «Actualizar BCRA», «Asignar puntaje manual», «Asignar garante», «Límites por puntaje» | ficha › Crédito; `Cliente/Index` («Límites por puntaje») | `clientes.update`, `clientes.consultbcra`, `clientes.managecreditlimits` | clientes-revisar-credito | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cargar las referencias: «Agregar», «Registrar verificación», «Dar de baja» | ficha del cliente | `clientes.update` | clientes-referencias | No requiere: uno o dos pasos evidentes (la baja no se deshace) | P-cat | — |
| Completar los datos del contrato: «Completar datos del cliente» | ventana desde `Credito/ConfigurarVenta`; enlace desde `ContratoVentaCredito/Preparar` | `clientes.update` | clientes-datos-contrato | Propuesto (dentro de «Vender a crédito personal»): empieza en una venta concreta | P-cat | Recorrido |
| Actuar sobre clientes marcados: casillas → «Exportar», «Desactivar», «Reactivar», «Quitar marcas», «Dar de baja» | `Cliente/Index` | `clientes.export` / `update` / `delete` | clientes-marcados | No requiere: afecta a muchos registros a la vez | P-cat | — |
| Importar o exportar clientes con planilla: «Importar / Exportar» → «Subir planilla» → «Aplicar la planilla» o «Descartar la planilla» | menú `PlanillasMenu` de `Cliente/Index` | `clientes.importar` / `clientes.export` | clientes-planillas (y el «?» del menú) | No requiere: afecta a muchos registros a la vez | P-cat | — |
| Dar de baja un cliente: «Dar de baja cliente» → casilla «Confirmo…» → «Dar de baja al cliente» («No se puede deshacer») | `Cliente/Delete/{id}`; ficha › «Zona sensible» | `clientes.delete` | clientes-baja | No requiere: irreversible | P-cat | — (U-12, aparte) |

### Créditos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar la cartera y las cuotas vencidas: «Buscar», filtros, «Cartera» / «En mora», «Ver cuotas», «Imprimir» del crédito | `Credito/Index`, `Credito/Details/{id}` (`Credito/CuotasVencidas` sin enlace) | `creditos.view` | clientes-creditos-consultar | No requiere: solo consulta | P-cat | — (U-nuevo-1, aparte) |
| Pagar o adelantar cuotas: «Pagar cuota», «Pagar cuota vencida», «Pagar» o «Adelantar» → monto o «Pagar total», medio de pago → vista previa → «Confirmar pago» o «Registrar adelanto»; varias cuotas: «Seleccionar» → «Registrar pago» | `Credito/PagarCuota`, `Credito/AdelantarCuota`, tarjeta del cliente en `Credito/Index` | `cobranzas.payinstallment` + caja abierta | clientes-pagar-cuota | `clientes-pagar-cuota` (`Credito/Index` → tarjeta → «Ver detalle del crédito» → «Pagar cuota»; termina antes de «Confirmar pago») | P-cat | QA del recorrido con un crédito con cuota cobrable (U-nuevo-2, aparte) |
| Aplicar o anular un punitorio: «Consultar» → «Confirmar aplicación» / «Anular aplicación» → «Confirmar anulación» | `Credito/Details/{id}` | `cobranzas.applyfine` / `cobranzas.revertfine` | clientes-punitorio | No requiere: uno o dos pasos evidentes (anular no se deshace) | P-cat | — (U-nuevo-4, aparte) |
| Aprobar o rechazar un crédito viejo (estado Solicitado): «Aprobar», «Rechazar» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | No requiere: uno o dos pasos evidentes | P-cat | — (U-10, aparte) |
| Cancelar un crédito: «Cancelar crédito» → «Motivo de cancelación» → «Confirmar cancelación» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | No requiere: irreversible | P-cat | — |

### Cobranza y mora

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Seguir la mora: Panel, Clientes en mora, Alertas y Registro de procesos; «Ejecutar proceso ahora», filtros, «Marcar leída», «Resolver» | `Mora/Index`, `ClientesMora`, `Alertas`, `Logs` | `cobranzas.viewarrears` + `mora.view`; acciones: `mora.manage` | clientes-mora-seguir | No requiere: solo consulta | P-cat | — |
| Gestionar a un cliente en mora: «Registrar contacto», «Registrar promesa», «Crear acuerdo» → «Activar» / «Marcar incumplido»; «Registrar pago» | `Mora/FichaCliente/{id}` | `mora.manage`; pago: `cobranzas.payinstallment` | clientes-mora-gestionar | `clientes-mora-promesa` (`Mora/ClientesMora` → «Ver ficha» → «Registrar promesa»; termina antes de «Guardar promesa») | P-cat | QA del recorrido con un cliente con alerta activa |
| Cancelar un acuerdo de pago: «Cancelar» | `Mora/FichaCliente/{id}` | `mora.manage` | clientes-mora-gestionar | No requiere: irreversible | P-cat | — |

### Documentación

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y revisar documentos de clientes: filtros, «Ver documentos», «Ver», «Descargar» | `DocumentoCliente/Index`, `Details` | `clientes.viewdocs` | clientes-documentos-buscar | No requiere: solo consulta | P-cat | — |
| Subir, verificar, rechazar o reemplazar un documento: «Subir documento», «Verificar», «Rechazar», «Reemplazar» | ventana de `DocumentoCliente/Index`, `Upload`, `Details`; ficha › Documentación | `clientes.uploaddocs` / `verifydocs` / `rejectdocs` | clientes-documentos-subir | `clientes-documentos-subir` (`DocumentoCliente/Index` → «Subir documento»; termina antes de subir) | P-cat | QA del globo dentro del `<dialog>` |
| Eliminar un documento: «Eliminar» | `DocumentoCliente/Details`, fila del documento | `clientes.deletedocs` | clientes-documentos-subir | No requiere: irreversible | P-cat | — |

Sección 12, fila de Calidad de datos:

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades | `CalidadDatos` (también el botón «N por completar» de `Cliente/Index`) | `calidaddatos.view` / `export` / `correct` / `revalidate` | clientes-calidad-datos (módulo Clientes) | No requiere: afecta a muchos registros a la vez | P-cat | — |

Resumen (`| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |`):

| 4. Clientes | 20 | 20 | 0 | 0 | 0 | 3 | 3 | 14 | 0 | 6 |
| 12. Configuración | 13 | 1 | 1 | 11 | 0 | 0 | 5 | 8 | 0 | 12 |

Diferencia con el Total actual: Artículo completo +21, Sin artículo −21, Recorrido de tarea hecho +3, propuesto −8, No requiere +5,
Con pendiente −15. Sobre la tabla de hoy: `| **Total** | **152** | **84** | **25** | **43** | **16** | **14** | **36** | **90** | **18** | **88** |`.
El párrafo de abajo del resumen puede sumar Clientes a los módulos con P-cat.

## Problemas de uso nuevos (para `usabilidad.md`)

Numerados provisoriamente; el coordinador les da el U-nn.

| Id | Módulo | Problema | Dónde | Qué hace la guía | Estado |
|---|---|---|---|---|---|
| U-nuevo-1 | Clientes › Créditos | «Cuotas vencidas» (`Credito/CuotasVencidas`) no tiene enlace desde ninguna pantalla ni menú: solo se llega escribiendo la dirección. | `Controllers/CreditoController.cs:2205`; sin `asp-action="CuotasVencidas"` en `Views`, `Helpers`, `ViewComponents` ni `wwwroot/js` | La guía usa la pestaña «En mora» de Créditos y no la nombra | Informado |
| U-nuevo-2 | Clientes › Créditos | El pago de varias cuotas cobra en el momento, sin vista previa ni confirmación, a diferencia del pago de una cuota («Vista previa del pago» → «Confirmar pago»). | `Views/Credito/_PanelClientePartial.cshtml:279-287`; `wwwroot/js/credito-index.js:830-838` (`submitPagoMultiple` directo) | Avisa que cobra sin pedir confirmación | Informado |
| U-nuevo-3 | Clientes (y Proveedores) | El panel de alta y edición (`modal-form-base.js`) no se lleva con los recorridos de ayuda: Tab devuelve el foco al panel aunque esté en el globo y Esc cierra el panel sin mirar `html[data-erp-recorrido]`. Seguridad lo resuelve en su JS. | `wwwroot/js/modal-form-base.js:105-127`, `:351-352`; comparar `wwwroot/js/seguridad-module.js:117`, `:191` | Bloquea los recorridos del alta y la modificación (propuestos) | Informado |
| U-nuevo-4 | Clientes › Créditos | «Confirmar aplicación» y «Confirmar anulación» del punitorio actúan sin otra pregunta; la anulación no se deshace. Fuera de estas pantallas, las acciones irreversibles del módulo piden confirmación. | `Views/Credito/_PunitorioCuotaDetallePartial.cshtml` (formularios `data-punitorio-operation-form`); `wwwroot/js/credito-details.js:356-362` | Avisa que actúan en el momento | Informado |

Correcciones a `cobertura.md` que no son problemas de uso: la fila del punitorio nombraba «Aplicar» y «Anular», y la pantalla dice
«Confirmar aplicación», «Anular aplicación» y «Confirmar anulación»; la del contrato daba `clientes.view` / `clientes.update`, y guardar la
ventana exige `clientes.update` (la guía pide ese); Calidad de datos está en Configuración, no en el grupo Clientes (arriba).

## Sin verificar (lo hace la QA del coordinador)

- Ningún texto se comparó con la pantalla renderizada: solo con el código (`AyudaRotulosTests` comprueba los rótulos «…»).
- `clientes-documentos-subir`: que el globo de Driver.js quede encima y usable dentro del `<dialog>` abierto con `showModal()` (por el código
  de Driver 1.14 se dibuja en una capa dentro del diálogo, y `erp-recorrido.js` evita que Esc lo cierre).
- `clientes-pagar-cuota`: hace falta un cliente con un crédito con cuota cobrable y el permiso de pagar; sin cuota cobrable no aparece
  «Pagar cuota» y el recorrido avisa y termina. Que el paso 1 (abrir la tarjeta) se entienda cuando hay muchos clientes.
- `clientes-mora-promesa`: hace falta `mora.manage` y un cliente con alerta activa; sin alerta, la ficha muestra «Para registrar un
  contacto o una promesa el cliente necesita una alerta de mora activa.» y el recorrido avisa y termina en el paso 2.
- El diálogo, la lista agrupada y el botón «¿Cómo funciona?» en las 21 vistas, a 390 y 1366.
