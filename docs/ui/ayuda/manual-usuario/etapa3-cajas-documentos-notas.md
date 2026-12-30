# Etapa 3 «Cajas» y «Documentos»: problemas de uso encontrados al escribir las guías

Informados, no corregidos. Completan los de `usabilidad.md`. Cuando uno amplía o corrige un U-nn, lo dice. Los artículos describen la
pantalla tal como está hoy. Líneas comprobadas en `task/manual-cajas` (8470adee).

## Cajas

1. **Se ven botones que el servidor rechaza.** La lista de cajas decide con `EsAdminCaja` (SuperAdmin, Administrador o `caja.update`,
   `Controllers/CajaController.cs:99`, `:1027-1030`).
   - «Nueva caja» (`Views/Caja/Index_tw.cshtml:59-64`) se ve sin `caja.create`, que piden `CreatePartial` y `Create` (`CajaController.cs:110-128`).
   - «Eliminar» y «Eliminar permanentemente» (`Index_tw.cshtml:386-397`, `:424-435`, celular `:491-503`) se ven sin `caja.delete`
     (`CajaController.cs:255`).
   - Quien tiene `caja.update` sin ser administrador ve «Abrir» en todas las cajas y las tarjetas de todos los turnos abiertos
     (`Index_tw.cshtml:20-22`, `:369`, `:478`). Abrir y operar exigen estar en el padrón (`CajaController.cs:1036-1038`, `:1136-1141`): la
     respuesta es «La caja indicada no está disponible para abrir.» (L301) o «No estás habilitado para operar esta caja…».
   - El comentario de L100 dice lo contrario: «La UI no ofrece acciones que el [PermisoRequerido] del controller va a rechazar.».
2. **«Efectivo esperado actual» no es efectivo.** En la pantalla del movimiento (`Views/Caja/RegistrarMovimiento_tw.cshtml:103`) sale de
   `CalcularSaldoActualAsync` (`CajaController.cs:456`; `Services/CajaService.cs:791-803`, `:2154-2165`): fondo más todos los ingresos
   menos todos los egresos, de cualquier medio de pago.
   - La lista de cajas y el turno usan solo el efectivo físico (`CajaService.cs:2169-2196`; comentario de `Index_tw.cshtml:27`).
   - «Nuevo esperado» suma cualquier ingreso, también «Venta tarjeta» o «Venta cheque», que no son efectivo
     (`wwwroot/js/caja-registrar-movimiento.js:138-150`).
   - La misma persona puede ver tres importes distintos para «lo que hay en la caja». La guía no nombra ese recuadro.
3. **Un mismo importe con tres nombres.** «Efectivo esperado» (`Index_tw.cshtml:114`, `:191`), «Caja esperada»
   (`_ConciliacionCards.cshtml:9`, `_ConteoDenominaciones.cshtml:61`) y «Caja física esperada» (`Cerrar_tw.cshtml:120`,
   `_ConciliacionConciliacionTab.cshtml:12`, `:27`). La guía usa el nombre de cada pantalla.
4. **Los ingresos manuales en pesos son solo conceptos de venta y de crédito.**
   - Son «Venta efectivo», «Venta tarjeta», «Venta cheque», «Cobro cuota», «Cancelación crédito» y «Anticipo crédito»
     (`Helpers/ConceptosMovimientoCajaManual.cs:13-21`; `caja-registrar-movimiento.js:3-8`). El egreso tiene «Ajuste caja» y «Otro»
     (L23-31); el ingreso, no.
   - La ayuda del tipo dice «Usalo para ventas cobradas, recuperos o movimientos que incrementen la disponibilidad.»
     (`caja-registrar-movimiento.js:101`). Pero las ventas y las cuotas ya entran solas a la caja (`Services/IngresoVentaCaja.cs`,
     `ICajaService.RegistrarMovimientoCuotaAsync`).
   - Hay riesgo de cargarlas dos veces, y un ingreso de cambio o de ajuste no tiene concepto propio. La guía avisa del duplicado y no
     lista los conceptos.
5. **Un movimiento manual no se puede anular.** No hay acción para hacerlo en `CajaController` ni botón en el turno. La única salida es
   registrar el movimiento contrario, y para un ingreso no hay concepto de ajuste (punto 4).
6. **Conceptos de dólares.**
   - «Concepto» muestra los dos grupos sea cual sea el tipo elegido (`Views/CajaDolares/RegistrarMovimiento_tw.cshtml:41-53`). La
     restricción está en un texto de ayuda (L53) y el error llega recién al guardar: «El concepto no corresponde a un movimiento manual
     de dólares.».
   - «Depósito» en dólares es un ingreso (`Services/Moneda/CajaDolares.cs:250`). «Depósito efectivo» en pesos es un egreso
     (`ConceptosMovimientoCajaManual.cs:27`). La misma palabra tiene sentidos opuestos.
7. **El aviso de turno vencido pide una justificación que no siempre hace falta.** Dice «cerrarla con arqueo y justificación»
   (`Index_tw.cshtml:98`, `DetallesApertura_tw.cshtml:63`, `CajaService.cs:29-30`). La justificación se exige solo si hay diferencia
   (`CajaService.cs:1695`).
8. **La pantalla vacía de «Abrir caja» confunde a quien no tiene cajas asignadas.** El estado se calcula sobre su padrón
   (`CajaController.cs:1108-1116`).
   - Un cajero sin cajas ve «Todavía no configuraste ninguna caja» y «Creá una caja para poder abrir turnos y registrar operaciones.»
     (`Views/Caja/Abrir_tw.cshtml:47-48`), aunque haya cajas y él no pueda crearlas.
   - «No hay cajas disponibles» propone «Activá una caja existente o esperá al cierre de un turno.» (L52-53). No dice que puede faltar
     la asignación.
9. **«Reactivar» no reactiva.** Abre la edición (`title` «Reactivar / Editar», `Index_tw.cshtml:420-423`; celular `:520-523`). Hay que
   encender «Caja activa» y tocar «Guardar cambios». El nombre promete un paso que no hace.
10. **Consejo que el sistema no aplica.** «Las cajas con historial se archivan, no se eliminan.» (`_CreateModal_tw.cshtml:114`). Eliminar
    se permite con cualquier caja que no esté abierta (`CajaService.cs:184-190`), y no se puede recuperar desde la pantalla. Amplía U-14.
11. **La lista de cajas se comporta distinto en el celular.**
    - En la computadora, el lápiz de una caja con turno abierto está apagado (`Index_tw.cshtml:358-364`). En el celular está activo
      (`:485-490`).
    - En el celular no aparece «Sin acceso» (`:471-484` frente a `:376-378`).
    - Amplía U-15.
12. **Textos en «usted», con jerga o sin tildes.** Amplía U-09.
    - «Registre una nueva terminal de caja en el sistema.» (`_CreateModal_tw.cshtml:14`).
    - «terminal de caja» en el texto de ejemplo de «Descripción» (`_CreateModal_tw.cshtml:90`, `_EditModal_tw.cshtml:93`).
    - «No se pudo cargar el formulario. Intente nuevamente.» y «Error de conexión. Intente nuevamente.» (`caja-index.js:156`, `:232`).
    - «El formulario perdió su clave de seguridad. Complete el movimiento nuevamente.» (`CajaController.cs:479`).
    - «… Recargue el formulario …» (`CajaService.cs:611`, `:651`).
    - El script reemplaza los textos de ayuda por versiones sin tildes («justificacion», «depositos»), aunque la vista los tiene bien
      (`caja-registrar-movimiento.js:73`, `:100`; `RegistrarMovimiento_tw.cshtml:49`).
13. **El cierre irreversible se confirma con el diálogo genérico.** Título «Confirmar acción» y botón «Confirmar» (`wwwroot/js/caja-cerrar.js:313-318`;
    `wwwroot/js/shared-ui.js:225`, `:241`). El texto del mensaje sí dice que es irreversible. Es el mismo caso que U-39 en Seguridad.
14. **«Cheques recibidos» no tiene filtros ni búsqueda** (`Views/Caja/Cheques_tw.cshtml`). Con muchos cheques, buscar uno obliga a
    recorrer la lista.
15. **Escape cierra el panel de la caja desde cualquier lugar** (`caja-index.js:273-277`, escucha en `document`). Lo que se escribió en
    el panel se pierde sin aviso. Afecta a un recorrido futuro de alta o edición.

## Documentos

16. **«Imprimir» no hace siempre lo mismo.**
    - En el renglón de un documento cuenta una reimpresión (`Views/Shared/Components/DocumentosOperacion/Default.cshtml:134-141`,
      `Views/Documento/Index.cshtml:180`, `DocumentoController.Reimprimir`).
    - En el encabezado, «Imprimir {paquete}» abre el conjunto sin contar (`Default.cshtml:28-31`; `VerGrupo`, `DocumentoController.cs:100-111`,
      con `documentos.view`). Si el conjunto no tiene nombre, el mismo botón se llama «Ver juntos (N)».
    - «Ver» abre el mismo PDF, que se puede imprimir desde el navegador sin que cuente (`DocumentoController.cs:53-56`).
    - El contador de reimpresiones no refleja lo que se imprimió de verdad.
17. **Al cancelar, «Cancelar» y «Cancelar documento» están en la misma ventana.** La acción es «Cancelar documento» (`data-confirm-label`,
    `Default.cshtml:197`) y el botón para desistir es «Cancelar» (`Views/Shared/_ConfirmModal.cshtml:23-26`).
18. **Los campos de la firma no tienen rótulo visible.** El desplegable del rol tiene solo `aria-label` «Rol que firma» (`Default.cshtml:158`)
    y el nombre, solo el texto de ejemplo, que desaparece al escribir (L164).
19. **Mensajes en «usted».**
    - «Indique el motivo de la cancelación (mínimo 5 caracteres).», «Indique el motivo de la regeneración (mínimo 5 caracteres).» e
      «Indique el rol de quien firma.» (`Services/Documentos/DocumentoService.cs:982`, `:1013`, `:1210`).
    - «Indique al menos un documento.» (`DocumentoController.cs:95`, `:130`).
    - U-09 los señalaba en Ventas y Cajas; esto lo extiende a Documentos.
20. **A confirmar: la impresión del conjunto podría incluir el documento reemplazado.** `VerGrupo` imprime todo el grupo sin filtrar el
    estado (`DocumentoService.cs:931-932`), y el regenerado hereda el grupo del original (`DocumentoService.cs:1104`). El reemplazado
    saldría con la leyenda «DOCUMENTO REEMPLAZADO» (`Services/Documentos/DocumentoPdfService.cs:106-108`). No se probó en ejecución.
