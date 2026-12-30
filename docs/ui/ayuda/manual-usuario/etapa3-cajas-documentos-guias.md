# Etapa 3 «Cajas» y «Documentos»: ficha de las guías y pasos de los recorridos

> Ficha de trabajo (2026-12-29), escrita sobre `task/manual-cajas` (8470adee). Si esta ficha y el código difieren, vale el código.
> Los artículos están en `Views/Ayuda/Guias/Caja/` y `Views/Ayuda/Guias/Documentos/`. Problemas de uso encontrados al escribirlos:
> `etapa3-cajas-documentos-notas.md`. Nada de esto está cargado en `Helpers/Ayuda/**`: lo carga el coordinador.

## Criterios comunes

- **Una guía por fila de `cobertura.md`.** Son 8 filas de Cajas y 3 de Documentos, y quedaron 11 guías. No se juntó ninguna fila.
- **Permisos.** Todo lo de cajas exige además `caja.view`: lo pide la clase `CajaController` (L24) y la clase `CajaDolaresController`.
  Lo de documentos, `documentos.view`, que pide `DocumentoController` en cada acción de consulta (L40-102) y el componente
  `DocumentosOperacionViewComponent` para dibujarse. En cada guía figura solo el permiso que habilita la tarea. Si hay más de uno,
  alcanza con cualquiera.
- **Quién opera una caja.** SuperAdmin y Administrador operan cualquier caja (`CajaController.EsSupervisorCaja`). El resto, solo las
  cajas en las que figura en «Usuarios habilitados» (`_EditModal_tw.cshtml:113-146`). Los artículos lo dicen con esas palabras: «estar
  habilitado en la caja» y «administrador».
- **Botones de solo ícono.** «Editar» y «Eliminar» de la lista de cajas tienen solo `aria-label` (U-15). Los artículos los nombran con
  ese texto y agregan el ícono entre paréntesis: «el lápiz», «el tacho».
- **Mensajes en «Si algo no sale».** Van entre «» sin `<strong>`, así la prueba de rótulos no los toma. Las partes variables (importe,
  código, número) se escriben `…`.
- **Importes.** Ningún artículo usa importes. Los botones de importe fijo del fondo inicial (`Abrir_tw.cshtml:111-116`) se describen
  como «botones con importes redondos», sin citar sus importes.
- **Ejemplos.** Solo «CAJA-01» (el placeholder de la pantalla) y «la dirección del cliente». Ninguno va en `<strong>` con «».
- **Comprobación de rótulos.** Cada `<strong>«…»</strong>` de los 11 parciales se buscó en el código de las pantallas con el mismo
  criterio que `AyudaRotulosTests` (vistas fuera de `Views/Ayuda`, scripts, helpers, modelos, ViewModels, controllers y servicios). No
  falta ninguno. No se corrieron build ni pruebas.
- **Irreversibles.** Cerrar la caja, eliminar una caja, recibir, anular o descartar dólares, registrar una firma, regenerar y cancelar un
  documento se avisan con `lp-aviso`.

## Guías

### 1. `caja-abrir`: Abrir la caja

- **Parcial:** `Guias/Caja/_AbrirCaja`. **Recorrido:** `caja-abrir`.
- **Resumen:** Empezar el turno con el efectivo contado, para poder vender y cobrar.
- **Palabras clave:** abrir caja, turno, apertura, fondo inicial, efectivo, empezar el dia, caja cerrada, no deja vender, dolares billete.
- **Permisos:** `caja.open`.
- **Pantallas:** Caja/Abrir, Caja/Index.
- **Fuentes:** `Views/Caja/Abrir_tw.cshtml`, `wwwroot/js/caja-abrir.js`, `Views/Caja/Index_tw.cshtml` (L369-379, «Abrir» y
  «Sin acceso»), `Views/Venta/_CajaRequeridaAviso.cshtml:30`, `Controllers/CajaController.cs` (Abrir L282-420,
  CargarEstadoVacioAbrirAsync L1108-1116, SetCajasActivasSelectListAsync L1125-1146), `Services/CajaService.cs` (L264-283: una
  apertura activa por caja y una por persona por día comercial).
- **Sin «»:** los botones de importe fijo (son importes); el aviso de éxito «Caja abierta exitosamente con $…» y los títulos de la
  pantalla vacía («No hay cajas disponibles», «Todavía no configuraste ninguna caja») van entre «» sin `<strong>`. «Abrir una caja» (la
  caja vacía de Index, solo para administradores) no se menciona: la entrada de todos es «Abrir» en «Tus cajas».
- **Permisos de una parte:** el fondo en dólares billete pide `caja.dolares` (`Abrir_tw.cshtml:117`).
- **Sin confirmar:** nada.

### 2. `caja-registrar-movimiento`: Registrar un ingreso o un egreso de la caja

- **Parcial:** `Guias/Caja/_RegistrarMovimiento`. **Recorrido:** `caja-registrar-movimiento`.
- **Resumen:** Anotar plata que entra o sale de la caja fuera de una venta: un gasto, una extracción, un depósito.
- **Palabras clave:** movimiento, ingreso, egreso, gasto, extraccion, deposito, retiro, ajuste, concepto, caja chica, sacar plata.
- **Permisos:** `caja.movements`.
- **Pantallas:** Caja/RegistrarMovimiento, Caja/Index, Caja/DetallesApertura.
- **Fuentes:** `Views/Caja/RegistrarMovimiento_tw.cshtml`, `wwwroot/js/caja-registrar-movimiento.js`,
  `Helpers/ConceptosMovimientoCajaManual.cs`, `Views/Caja/Index_tw.cshtml:202-208`, `Views/Caja/DetallesApertura_tw.cshtml:45-50`,
  `Controllers/CajaController.cs` (RegistrarMovimiento L425-525), `Services/CajaService.cs` (L700-720, egreso mayor al efectivo).
- **Sin «»:** el botón de envío se arma con datos (`Registrar @(esEgreso ? "egreso" : "ingreso")`, L91, y el script, L114): «Registrar
  ingreso» no está literal en el código y la prueba fallaría. El artículo lo cita entre «» sin `<strong>`. Si el coordinador prefiere
  citarlo con `<strong>`, hace falta una excepción en `AyudaRotulosTests` («Registrar egreso» pasa por coincidencia con
  `ViewModels/DevolucionViewModel.cs:27`). Los conceptos no se listan: cambian por tipo.
- **«Impacto en la caja» no se nombra.** Su primera línea dice «Efectivo esperado actual», pero suma todos los medios de pago (nota 2).
- **Permisos de una parte:** un egreso mayor al efectivo de la caja lo registra solo un supervisor de caja (SuperAdmin o
  Administrador; `CajaController.cs:508`, `ExigirSaldoSuficiente`).
- **Sin confirmar:** que no exista una forma de anular un movimiento manual. No hay acción en `CajaController` ni en la vista; el
  artículo dice «no se borra ni se edita» y propone explicarlo en el cierre. No propone el movimiento contrario: para un ingreso no
  hay concepto de ajuste (nota 4).

### 3. `caja-seguir-turno`: Seguir el turno de caja

- **Parcial:** `Guias/Caja/_SeguirTurno`. **Recorrido:** `caja-seguir-turno` (de pantalla, no de tarea: ver «Dudas»).
- **Resumen:** Ver lo vendido, lo cobrado, los movimientos y el efectivo que debería haber en la caja.
- **Palabras clave:** turno, ver turno, caja esperada, efectivo esperado, conciliacion, movimientos, ventas del turno, auditoria,
  imprimir turno, contar billetes.
- **Permisos:** `caja.view`.
- **Pantallas:** Caja/DetallesApertura, Caja/Index.
- **Fuentes:** `Views/Caja/DetallesApertura_tw.cshtml`, `Views/Caja/_ConciliacionCards.cshtml`, `Views/Caja/_ConciliacionTabs.cshtml`,
  `_ConciliacionResumenTab.cshtml`, `_ConciliacionVentasTab.cshtml`, `_ConciliacionMovimientosTab.cshtml`,
  `_ConciliacionConciliacionTab.cshtml` (L213-219, conteo que no se guarda), `_ConciliacionAuditoriaTab.cshtml`,
  `wwwroot/js/caja-conciliacion.js` (L38-39, «Imprimir»; L43-74, pestañas), `wwwroot/css/caja-module.css:724-737` (al imprimir se ven
  todas las pestañas).
- **Sin «»:** los nombres de las tarjetas van como título (`<h4>`) de `lp-tarjetas`, sin «». El chip «Turno abierto» no se cita.
- **Permisos de una parte:** «Nuevo movimiento» pide `caja.movements` y estar habilitado, y no aparece con el turno vencido
  (L45); «Cerrar caja» pide `caja.close` (L51).
- **Sin confirmar:** nada.

### 4. `caja-cerrar`: Cerrar la caja con el arqueo

- **Parcial:** `Guias/Caja/_CerrarCaja`. **Recorrido:** ninguno por la regla de lo irreversible. Queda una tabla de respaldo (ver
  «Recorridos» y «Dudas»).
- **Resumen:** Contar el efectivo, justificar la diferencia y terminar el turno. No se puede deshacer.
- **Palabras clave:** cerrar caja, cierre, arqueo, contar, diferencia, faltante, sobrante, justificacion, fin del dia, billetes,
  denominacion, dolares contados.
- **Permisos:** `caja.close`.
- **Pantallas:** Caja/Cerrar, Caja/DetallesApertura, Caja/Index.
- **Fuentes:** `Views/Caja/Cerrar_tw.cshtml`, `Views/Caja/_ConteoDenominaciones.cshtml`, `wwwroot/js/caja-cerrar.js` (diferencia en vivo,
  mensajes de error del cliente, segunda confirmación L299-318), `wwwroot/js/shared-ui.js:225,241` (título y botón de la confirmación),
  `Views/Shared/_ConfirmModal.cshtml:23-30`, `Controllers/CajaController.cs` (Cerrar L684-800; mensajes L699, L765-771),
  `Services/CajaService.cs` (CerrarCajaAsync, L1660-1800), `Services/Moneda/CajaDolares.cs:148-150` (cobro pendiente bloquea).
- **Sin «»:** los avisos de éxito y de diferencia van entre «» sin `<strong>`. En el celular la barra de abajo dice solo «El cierre es
  irreversible.»: el detalle se oculta (`caja-module.css:300`). El artículo no cita esa frase.
- **Permisos de una parte:** el arqueo en dólares no pide `caja.dolares` (comentario de `Data/Seeds/RolesPermisosSeeder.cs:306-308`).
- **Sin confirmar:** nada.

### 5. `caja-turno-vencido`: Cerrar un turno que quedó abierto del día anterior

- **Parcial:** `Guias/Caja/_TurnoVencido`. **Recorrido:** ninguno (dos pasos evidentes y termina en un cierre irreversible).
- **Resumen:** Qué hacer cuando la caja no se cerró ayer y hoy no deja vender ni cobrar.
- **Palabras clave:** turno vencido, vencida, dia anterior, caja abierta ayer, no deja vender, bloqueo, olvide cerrar, cerrar ayer.
- **Permisos:** `caja.close`.
- **Pantallas:** Caja/Index, Caja/DetallesApertura, Caja/Cerrar.
- **Fuentes:** `Views/Caja/Index_tw.cshtml:92-102` (aviso y «Ver turnos vencidos»), L170-215 (chip «Vencida», sin «Movimiento»),
  `Views/Caja/DetallesApertura_tw.cshtml:59-66`, `Services/CajaService.cs` (L29-30 mensaje, L502-513 EsAperturaVencida, L269-283 no
  impide abrir otra caja hoy), `Controllers/CajaController.cs:448-455` (el movimiento manda al detalle).
- **Sin «»:** el texto del aviso de Index no se cita entero; se describe.
- **Sin confirmar:** nada. El aviso dice «cerrarla con arqueo y justificación», pero la justificación se pide solo si hay diferencia
  (`CajaService.cs:1695`). El artículo dice lo que hace el código (nota 7).

### 6. `caja-dolares-billete`: Dólares billete en el turno

- **Parcial:** `Guias/Caja/_DolaresBillete`. **Recorrido:** ninguno (recibir, anular y descartar no se deshacen; cada tarea tiene uno o
  dos pasos).
- **Resumen:** Registrar movimientos en dólares, pasarlos a otra caja y resolver los cobros en dólares pendientes.
- **Palabras clave:** dolares, dolares billete, usd, movimiento en dolares, traslado, trasladar, recibir dolares, cobro en dolares,
  descartar, en transito, anular traslado.
- **Permisos:** `caja.dolares`, `caja.movements`.
- **Pantallas:** Caja/DetallesApertura, CajaDolares/RegistrarMovimiento, CajaDolares/Trasladar, CajaDolares/Recibir.
- **Fuentes:** `Views/Shared/Components/CajaDolares/Default.cshtml`, `ViewComponents/CajaDolaresViewComponent.cs`,
  `Views/CajaDolares/RegistrarMovimiento_tw.cshtml`, `Trasladar_tw.cshtml`, `Recibir_tw.cshtml`, `Controllers/CajaDolaresController.cs`,
  `Services/Moneda/CajaDolares.cs` (conceptos L247-258, tope de egreso y de traslado, anulación, reintegro).
- **Sin «»:** el botón «Recibir US$ …» se arma con el importe; se cita «Recibir». La vista de recepción con vuelto la explica
  `moneda-automatica-y-vuelto`: este artículo no la repite.
- **Permisos de una parte:** «Se cobró en pesos: descartar» pide solo `caja.movements` (en el turno aparece así a quien no tiene
  `caja.dolares`, `Default.cshtml:87-103`). Anular un traslado: quien lo envió o un supervisor (`Default.cshtml:38-39`).
- **Duda:** con `caja.movements` entre los permisos, la guía la ve todo cajero. Se dejó así porque un cobro pendiente le bloquea el
  cierre y el descarte es suyo. Si el coordinador prefiere, se separa «Cobros en dólares sin completar» en una guía propia.

### 7. `caja-administrar`: Crear, cambiar o dar de baja una caja

- **Parcial:** `Guias/Caja/_AdministrarCajas`. **Recorrido:** ninguno (eliminar es destructivo; crear y editar son uno o dos pasos en un
  panel).
- **Resumen:** Crear cajas, elegir quién las usa, archivarlas, reactivarlas o eliminarlas.
- **Palabras clave:** nueva caja, crear caja, editar caja, usuarios habilitados, asignar cajero, archivar, archivadas, reactivar,
  eliminar caja, codigo, sucursal.
- **Permisos:** `caja.create`, `caja.update`, `caja.delete`.
- **Pantallas:** Caja/Index.
- **Fuentes:** `Views/Caja/Index_tw.cshtml` (L59-64, L258-286, L355-436, L447-538, L549-551), `Views/Caja/_CreateModal_tw.cshtml`,
  `Views/Caja/_EditModal_tw.cshtml`, `wwwroot/js/caja-index.js`, `Controllers/CajaController.cs` (L110-270), `Services/CajaService.cs`
  (L92 código repetido, L142 desactivar abierta, L175-200 eliminar), `ViewModels/CajaViewModel.cs:38-40`.
- **Sin «»:** el título del panel («Nueva caja» se cita porque es el botón). «Cajero» y «Vendedor» son nombres de rol, sin «».
- **Permisos de una parte:** crear `caja.create`; editar, archivar y reactivar `caja.update`; eliminar `caja.delete`. Los botones se ven
  con `EsAdminCaja` (nota 1).
- **Sin confirmar:** si los cierres de una caja eliminada siguen en «Historial de cierres». La consulta no filtra la caja eliminada
  (`CajaService.cs:1860-1864`) y el filtro «Caja» ya no la lista. El artículo dice solo que sus cierres no se borran.

### 8. `caja-historial-cheques`: Consultar cierres anteriores y cheques recibidos

- **Parcial:** `Guias/Caja/_HistorialYCheques`. **Recorrido:** ninguno (solo consulta).
- **Resumen:** Buscar un cierre, ver su detalle e imprimirlo, y revisar los cheques recibidos.
- **Palabras clave:** historial, cierres anteriores, cierre de ayer, diferencias, sobrantes, faltantes, exactitud, cheques, cheques
  recibidos, vencimiento, imprimir cierre.
- **Permisos:** `caja.view`.
- **Pantallas:** Caja/Historial, Caja/DetallesCierre, Caja/Cheques.
- **Fuentes:** `Views/Caja/Historial_tw.cshtml`, `Views/Caja/DetallesCierre_tw.cshtml`, `Views/Caja/Cheques_tw.cshtml`,
  `Controllers/CajaController.cs` (Historial L986-1015, Cheques L600-620 y CargarChequesVisiblesAsync; visibilidad por padrón).
- **Sin «»:** «Top sobrantes» y «Top faltantes» se describen («los cierres con más sobrante y con más faltante»).
- **Sin confirmar:** nada. `caja.history` existe en el seeder (`RolesPermisosSeeder.cs:302`) pero ninguna acción lo exige: el historial
  pide `caja.view`. Por eso la guía lleva `caja.view`.

### 9. `documentos-buscar-reimprimir`: Buscar y reimprimir un documento

- **Parcial:** `Guias/Documentos/_BuscarReimprimir`. **Recorrido:** ninguno (solo consulta).
- **Resumen:** Encontrar un documento emitido, mirarlo y volver a imprimirlo.
- **Palabras clave:** documentos, buscar documento, reimprimir, copia, recibo, contrato, pagare, presupuesto, pendientes de firma,
  anulados, reemplazado.
- **Permisos:** `documentos.view`.
- **Pantallas:** Documento/Index.
- **Fuentes:** `Views/Documento/Index.cshtml`, `Helpers/DocumentoGeneradoUi.cs`, `Controllers/DocumentoController.cs` (Index, Ver L53-56,
  Reimprimir L113-133), `Services/Documentos/DocumentoService.cs` (ReimprimirAsync L958-975),
  `Services/Documentos/DocumentoConfiguracionCredito.cs:73-76` (tipos de fábrica: presupuesto, contrato, pagaré, recibo).
- **Sin «»:** «Configurar plantillas y reglas» no se menciona (es de Configuración, sección 12 de `cobertura.md`).
- **Permisos de una parte:** «Imprimir» pide `documentos.reprint`. Un documento con descuentos comerciales pide `ventas.discount`
  («Restringido»).
- **Sin confirmar:** nada.

### 10. `documentos-imprimir-firmar`: Imprimir y firmar los documentos de una operación

- **Parcial:** `Guias/Documentos/_ImprimirFirmar`. **Recorrido:** `documentos-imprimir-firmar`.
- **Resumen:** Imprimir los documentos de una venta o un crédito y anotar quién los firmó.
- **Palabras clave:** imprimir, firmar, firma, registrar firma, contrato, pagare, falta firmar, documentos de la venta, generar
  pendientes, presupuesto, firma dibujada.
- **Permisos:** `documentos.view`.
- **Pantallas:** Venta/Details, Credito/Details, Cotizacion/Detalles, Credito/PagarCuota.
- **Fuentes:** `Views/Shared/Components/DocumentosOperacion/Default.cshtml`, `ViewComponents/DocumentosOperacionViewComponent.cs`,
  `Views/Venta/Details_tw.cshtml:930-940`, `Views/Credito/Details_tw.cshtml:537`, `Views/Cotizacion/Detalles_tw.cshtml:446-455`,
  `Views/Credito/PagarCuota_tw.cshtml:72` (modo compacto), `wwwroot/js/documentos-firma.js`, `Controllers/DocumentoController.cs`
  (Firmar L164-168, GenerarPendientes L187-220, GenerarPresupuesto L225-250), `Services/Documentos/DocumentoService.cs` (FirmarAsync
  L1205-1250), `Services/VentaService.cs:3009-3018` (firma que bloquea).
- **Sin «»:** el botón del conjunto se arma con el nombre del paquete (`$"Imprimir {nombrePaquete}"`, L31): se cita «Imprimir» sin
  `<strong>`. El desplegable del rol no tiene rótulo visible (solo `aria-label` «Rol que firma», L158): se nombra «el desplegable».
- **Permisos de una parte:** firmar `documentos.sign`; «Imprimir» y «Reimprimir juntos» `documentos.reprint`; «Generar pendientes» y
  «Presupuesto» `documentos.generate`.
- **Sin confirmar:** nada.

### 11. `documentos-regenerar-cancelar`: Regenerar o cancelar un documento

- **Parcial:** `Guias/Documentos/_RegenerarCancelar`. **Recorrido:** ninguno (los dos son irreversibles).
- **Resumen:** Corregir un documento emitido con uno nuevo, o dejarlo sin efecto.
- **Palabras clave:** regenerar, cancelar documento, anular documento, corregir documento, reemplazado, error en el contrato, motivo,
  documento firmado.
- **Permisos:** `documentos.generate`, `documentos.cancel`.
- **Pantallas:** Venta/Details, Credito/Details, Cotizacion/Detalles.
- **Fuentes:** `Views/Shared/Components/DocumentosOperacion/Default.cshtml:87-90, 148-205`, `wwwroot/js/csp-actions.js`,
  `Views/Shared/_ConfirmModal.cshtml`, `Controllers/DocumentoController.cs` (Cancelar L170-174, Regenerar L176-182),
  `Services/Documentos/DocumentoService.cs` (CancelarAsync L979-1008, RegenerarAsync L1010-1130, CrearDocumento L782-813),
  `Services/Documentos/DocumentoPdfService.cs:106-108` (leyendas «DOCUMENTO ANULADO» y «DOCUMENTO REEMPLAZADO»).
- **Permisos de una parte:** con un documento «Firmado», regenerar y cancelar piden además `documentos.regeneratesigned`.
- **Corrección de `cobertura.md`:** la fila dice «`documentos.regeneratesigned` (sin comprobar en la vista)». La vista sí lo comprueba
  (`Default.cshtml:87-90`, `puedeRegenerarEste` y `puedeCancelarEste`) y el servicio lo vuelve a exigir (`DocumentoService.cs:992-998`,
  `:1025-1031`).
- **Sin «»:** el mensaje «El documento está firmado: regenerarlo requiere el permiso «Regenerar firmados».» no se cita: la vista no ofrece
  el botón sin el permiso.
- **Sin confirmar:** nada.

## Recorridos

Reglas que siguen todos:

- Ninguno envía un formulario. El último paso señala el botón de guardar con «Mirar».
- Los «Tocar» abren algo: una pestaña (`type="button"`) o un `<summary>`. Ninguno cae en un `type="submit"`.
- Anclas nuevas con `data-ayuda-ancla`. Los `id` que genera `asp-for` (`CajaId`, `MontoInicial`, `MontoInicialUsd`,
  `ObservacionesApertura`, `Monto`, `Referencia`, `Descripcion`, `EfectivoContado`, `DolaresContados`) no son literales en el código.
- Los textos de los pasos solo usan entre «» nombres que están literales en el código.

### `caja-abrir`

- **Pantalla:** Caja/Abrir. **Permisos de pantalla:** `caja.view` + `caja.open`.
- **Vistas:** `Views/Caja/Abrir_tw.cshtml`.
- **Introducción:** Te muestro cómo abrir la caja. No se abre nada hasta que toques «Abrir caja».
- **Sin cajas libres** la pantalla muestra la caja vacía y no el formulario (L41-70): ninguna ancla existe y el recorrido no tiene pasos
  visibles (ver «Dudas»).

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `Abrir_tw.cshtml:85`, `div` de «Caja a abrir» | `[data-ayuda-ancla="caja-abrir-caja"]` | Completar | — | no | La caja | Elegí la caja. Solo aparecen las libres en las que estás habilitado. |
| 2 | `Abrir_tw.cshtml:95`, `#caja-ultimo-cierre` | `#caja-ultimo-cierre` (ya existe) | Mirar | — | sí: aparece después de elegir la caja | El último cierre | Acá ves lo que se contó la última vez que se cerró esta caja. |
| 3 | `Abrir_tw.cshtml:101`, `div` de «Fondo inicial» | `[data-ayuda-ancla="caja-abrir-fondo"]` | Completar | — | no | Fondo inicial | Contá el efectivo de la caja y escribilo. El ERP propone lo del último cierre; los botones de abajo ponen un importe redondo. |
| 4 | `Abrir_tw.cshtml:119`, `div` del fondo en dólares | `[data-ayuda-ancla="caja-abrir-dolares"]` | Completar | — | sí: solo con `caja.dolares` | Dólares billete | Si la caja empieza con dólares billete, escribí cuántos hay. |
| 5 | `Abrir_tw.cshtml:131`, `div` de «Observaciones del turno» | `[data-ayuda-ancla="caja-abrir-observaciones"]` | Completar | — | no | Observaciones | Si querés, anotá una novedad del día. |
| 6 | `Abrir_tw.cshtml:137`, `div` de los botones (con el envío en L140) | `[data-ayuda-ancla="caja-abrir-acciones"]` | Mirar | — | no | Abrir | Cuando esté todo, tocá «Abrir caja». El recorrido termina acá. |

### `caja-registrar-movimiento`

- **Pantalla:** Caja/RegistrarMovimiento. **Permisos de pantalla:** `caja.view` + `caja.movements`.
- **Vistas:** `Views/Caja/RegistrarMovimiento_tw.cshtml`.
- **Introducción:** Te muestro cómo anotar un ingreso o un egreso de la caja. No se registra nada hasta que toques el botón de abajo.
- **Por qué empieza en la pantalla del movimiento:** las dos entradas («Movimiento» de la tarjeta y «Nuevo movimiento» del turno) están en
  pantallas distintas y la tarjeta se repite por caja. Si el coordinador quiere un paso de entrada, va en el turno
  (`DetallesApertura_tw.cshtml:47`, enlace sin `type="submit"`).

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `RegistrarMovimiento_tw.cshtml:40`, `#tipo-toggle` | `#tipo-toggle` (ya existe) | Completar | — | no | Tipo de movimiento | Tocá «Ingreso» si entra plata o «Egreso» si sale. |
| 2 | `RegistrarMovimiento_tw.cshtml:56`, `#select-concepto` | `#select-concepto` (ya existe) | Completar | — | no | Concepto | Elegí qué es. La lista cambia según el tipo. |
| 3 | `RegistrarMovimiento_tw.cshtml:59`, `div` de «Monto» | `[data-ayuda-ancla="caja-movimiento-monto"]` | Completar | — | no | Monto | Escribí cuánto es. |
| 4 | `RegistrarMovimiento_tw.cshtml:77`, `div` de «Referencia» | `[data-ayuda-ancla="caja-movimiento-referencia"]` | Completar | — | no | Comprobante | Si hay un comprobante, anotá su número. Es opcional. |
| 5 | `RegistrarMovimiento_tw.cshtml:82`, `div` de «Descripción» | `[data-ayuda-ancla="caja-movimiento-descripcion"]` | Completar | — | no | Descripción | Contá qué fue y por qué. Es obligatoria y sirve para entender el cierre. |
| 6 | `RegistrarMovimiento_tw.cshtml:90`, `#submit-btn` | `#submit-btn` (ya existe) | Mirar | — | no | Registrar | Cuando esté todo, tocá este botón. Un movimiento registrado no se borra. El recorrido termina acá. |

No se señala «Impacto en la caja» hasta resolver la nota 2.

### `caja-seguir-turno`

- **Pantalla:** Caja/DetallesApertura. **Permisos de pantalla:** `caja.view`.
- **Vistas:** `Views/Caja/DetallesApertura_tw.cshtml`, `Views/Caja/_ConciliacionCards.cshtml`, `Views/Caja/_ConciliacionTabs.cshtml`,
  `Views/Caja/_ConciliacionConciliacionTab.cshtml`, `Views/Shared/Components/CajaDolares/Default.cshtml`.
- **Introducción:** Te muestro dónde está cada cosa del turno. Este recorrido no cambia nada.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_ConciliacionCards.cshtml:7`, `[data-cc-cards]` | `[data-cc-cards]` (ya existe) | Mirar | — | no | Los números del turno | «Caja esperada» es el efectivo que debería haber ahora. Las demás tarjetas muestran lo vendido, lo cobrado y lo pendiente. |
| 2 | `Default.cshtml:11` (CajaDolares), `[data-caja-dolares]` | `[data-caja-dolares]` (ya existe) | Mirar | — | sí: sin permiso ni dólares no se dibuja | Dólares billete | Los dólares billete se llevan aparte. No se suman a los pesos. |
| 3 | `_ConciliacionTabs.cshtml:4`, `div` con `role="tablist"` | `[data-ayuda-ancla="caja-turno-pestanas"]` | Mirar | — | no | Las pestañas | Cada pestaña muestra una parte del turno: «Ventas», «Movimientos», «Conciliación» y «Auditoría». |
| 4 | `_ConciliacionTabs.cshtml:16`, botón de la pestaña «Conciliación» (`type="button"`) | `[data-ayuda-ancla="caja-turno-conciliacion"]` | Tocar | `[data-cc-panel="conciliacion"]` visible | no | Conciliación | Tocá «Conciliación» para ver cómo se llega a la caja esperada. |
| 5 | `_ConciliacionConciliacionTab.cshtml:213`, `section` de «Conteo físico de efectivo» | `[data-ayuda-ancla="caja-turno-conteo"]` | Mirar | — | no | Contar billetes | Cargá cuántos billetes hay de cada uno y ves el total. Es una calculadora: no guarda nada. |
| 6 | `DetallesApertura_tw.cshtml:41`, `div.head-actions` | `[data-ayuda-ancla="caja-turno-acciones"]` | Mirar | — | no | Imprimir y cerrar | «Imprimir» saca el turno en papel. Con el turno abierto, también están «Nuevo movimiento» y «Cerrar caja». |

### `caja-cerrar` (respaldo: no propuesto)

No se propone por la regla «lo irreversible, sin recorrido». `cobertura.md` sí lo proponía, «sin tocar el último «Cerrar caja»». Si el
coordinador decide mantenerlo (es la tarea diaria más larga, y la pantalla pide una segunda confirmación), esta es la tabla.

- **Pantalla:** Caja/Cerrar. **Permisos de pantalla:** `caja.view` + `caja.close`.
- **Vistas:** `Views/Caja/Cerrar_tw.cshtml`.
- **Introducción:** Te muestro cómo hacer el arqueo. No se cierra nada hasta que toques «Cerrar caja» y lo confirmes.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `Cerrar_tw.cshtml:121`, `#monto-esperado` | `#monto-esperado` (ya existe) | Mirar | — | no | Lo que debería haber | Es el efectivo que el ERP espera encontrar en la caja. |
| 2 | `Cerrar_tw.cshtml:159`, `div.cierre-moneda__fila` de «Efectivo real contado» | `[data-ayuda-ancla="caja-cerrar-contado"]` | Completar | — | no | Lo que contaste | Contá el efectivo y escribí el total. |
| 3 | `Cerrar_tw.cshtml:185`, `[data-cierre-conteo]` | `[data-cierre-conteo]` (ya existe) | Mirar | — | no | Contar billete por billete | Si preferís, abrí «Contar por denominación», cargá los billetes y tocá «Usar como efectivo contado». |
| 4 | `Cerrar_tw.cshtml:171`, `#result` | `#result` (ya existe) | Mirar | — | no | La diferencia | Acá ves si está «Exacto» o si hay «Sobrante» o «Faltante». Con diferencia, hay que justificarla. |
| 5 | `Cerrar_tw.cshtml:203` (`fieldset`, turno con dólares) y `:215` (`details`, sin dólares): el mismo atributo en los dos | `[data-ayuda-ancla="caja-cerrar-dolares"]` | Mirar | — | no (siempre se dibuja uno) | Dólares billete | Si el turno tuvo dólares, contalos acá. Si no tuvo y encontrás billetes, declaralos. |
| 6 | `Cerrar_tw.cshtml:223`, `div.caja-cerrar-notes-grid` | `[data-ayuda-ancla="caja-cerrar-notas"]` | Completar | — | no | Notas | Si querés, anotá el detalle de billetes y una novedad para quien abra después. |
| 7 | `Cerrar_tw.cshtml:235`, `div.cierre-acciones` | `[data-ayuda-ancla="caja-cerrar-acciones"]` | Mirar | — | no | Cerrar | Cuando esté todo, tocá «Cerrar caja» y confirmá. El cierre es irreversible. El recorrido termina acá. |

### `documentos-imprimir-firmar`

- **Pantalla:** Venta/Details. **Permisos de pantalla:** `ventas.view` (clase `VentaController`, L24; Details no agrega otro).
- **Vistas:** `Views/Venta/Details_tw.cshtml`, `Views/Shared/Components/DocumentosOperacion/Default.cshtml`.
- **Introducción:** Te muestro cómo imprimir los documentos de la venta y anotar la firma. No se registra nada hasta que toques
  «Registrar firma».
- **Todos los pasos son opcionales:** sin `documentos.view` el componente no se dibuja, y sin documentos la sección no aparece
  (`Details_tw.cshtml:930`).

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `Venta/Details_tw.cshtml:935`, `<summary>` de la sección «Documentos» | `[data-ayuda-ancla="documentos-venta-seccion"]` | Completar | — | sí | Documentos | Abrí esta parte si está cerrada. Si falta firmar algo, ya aparece abierta. |
| 2 | `DocumentosOperacion/Default.cshtml:23`, `div.doc-actions` del encabezado | `[data-ayuda-ancla="documentos-op-conjunto"]` | Mirar | — | sí | Imprimir todo junto | Con «Ver juntos» o el botón que empieza con «Imprimir», sale todo en un solo documento. |
| 3 | `Default.cshtml:95`, primer `div.doc-op-item` | `[data-ayuda-ancla="documentos-op-documento"]` (en cada renglón) | Mirar | — | sí | Cada documento | Muestra el tipo, el estado y el número. «Ver» lo abre; «Imprimir» lo abre y lo anota como reimpresión. |
| 4 | `Default.cshtml:151`, `<summary>` «Más acciones» | `[data-ayuda-ancla="documentos-op-firmar-abrir"]` **solo** en los documentos pendientes de firma con `documentos.sign` (atributo condicional) | Tocar | el formulario de firma visible | sí | Más acciones | Tocá «Más acciones» en el documento que falta firmar. |
| 5 | `Default.cshtml:154`, `form` de firma (rol y nombre) | `[data-ayuda-ancla="documentos-op-firma"]` | Completar | — | sí | Quién firma | Elegí el rol en el desplegable. Si no firmás vos, escribí el nombre de quien firma. |
| 6 | `Default.cshtml:165`, `[data-firma-pad]` | `[data-firma-pad]` (ya existe) | Completar | — | sí | Firma dibujada | Si querés, la persona firma en el recuadro con el dedo o el mouse. Es opcional. |
| 7 | `Default.cshtml:171`, botón «Registrar firma» | `[data-ayuda-ancla="documentos-op-registrar-firma"]` | Mirar | — | sí | Registrar | Cuando la persona haya firmado el papel, tocá «Registrar firma». La firma no se puede quitar. El recorrido termina acá. |

### Sin recorrido

| Guía | Motivo |
|---|---|
| `caja-cerrar` | Irreversible. Tabla de respaldo arriba. |
| `caja-turno-vencido` | Dos pasos evidentes y termina en un cierre irreversible. |
| `caja-dolares-billete` | Recibir, anular y descartar no se deshacen; cada tarea tiene uno o dos pasos. |
| `caja-administrar` | Eliminar es destructivo; crear y editar son uno o dos campos en un panel que se cierra con Escape (`caja-index.js:273-277`). |
| `caja-historial-cheques` | Solo consulta. |
| `documentos-buscar-reimprimir` | Solo consulta. |
| `documentos-regenerar-cancelar` | Irreversible. |

## Dudas para el coordinador

1. **Recorrido del cierre.** `cobertura.md` lo proponía; la regla de la etapa dice que lo irreversible va sin recorrido. Quedó sin
   recorrido y con la tabla de respaldo. Hace falta una decisión.
2. **«Registrar ingreso» / «Registrar egreso».** El rótulo se arma con datos. El artículo lo cita sin `<strong>`. ¿Excepción en
   `AyudaRotulosTests` o se deja así?
3. **`caja-seguir-turno` es de pantalla, no de tarea.** Sus textos citan nombres entre «» que existen, así que pasa igual la prueba de
   rótulos de los recorridos de tarea. Si el catálogo distingue recorridos de pantalla, va como tal.
4. **`caja-abrir` sin cajas libres.** El formulario no se dibuja y ninguna ancla existe. ¿El motor avisa algo o el centro no debería
   ofrecer el recorrido en ese estado?
5. **Ancla condicional de `documentos-imprimir-firmar` (paso 4).** Si el atributo va en todos los «Más acciones», el primero visible
   puede ser de un documento sin firma pendiente y los pasos 5 a 7 se saltarían. Propuesta: agregarlo solo cuando
   `Model.PuedeFirmar && d.Estado == EstadoDocumentoGenerado.PendienteFirma`.
6. **`caja-dolares-billete` para todo cajero** (por `caja.movements`). Ver la ficha 6.
7. **«Nueva caja» sin `caja.create`.** El botón se ve y el panel carga `CreatePartial`, que pide `caja.create` (`CajaController.cs:119`).
   No se comprobó qué ve la persona (no se corrió la aplicación): el script muestra «No se pudo cargar el formulario. Intente
   nuevamente.» si la respuesta no es correcta (`caja-index.js:156`), pero un rechazo por permiso puede devolver otra página. Por eso
   el artículo lo dice en general: «puede pasar que veas un botón y que el ERP no te deje terminar».
8. **Impresión del conjunto tras regenerar.** `VerGrupo` imprime todos los documentos del grupo (`DocumentoController.cs:103-111`,
   `DocumentoService.cs:931-932`, sin filtro de estado) y el regenerado hereda el grupo del original (`DocumentoService.cs:1104`). Si
   es así, «Imprimir …» del conjunto incluiría el documento reemplazado, con la leyenda «DOCUMENTO REEMPLAZADO». No se comprobó en
   ejecución y el artículo no lo menciona.
