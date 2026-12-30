# Etapa 3 «Ventas»: guías, recorridos y problemas encontrados

Notas del ejecutor para el coordinador. Cubre la sección «3. Ventas» de `cobertura.md` (Ventas, Cotizaciones y Devoluciones; 22
tareas). Líneas comprobadas en `task/manual-ventas` (desde 12c6bb62). Sin capturas nuevas: **Captura: pendiente** en todas las guías
nuevas y en los tres recorridos; hacer-una-venta conserva la suya (`ventas/hacer-una-venta/asistente`), que ya no muestra todo lo que
describe la guía.

## Catálogo

- Nuevo `Helpers/Ayuda/Modulos/AyudaVentas.cs` (`AyudaVentas.Modulo`, `Guias`, `Recorridos`), como `AyudaCaja`.
- `CatalogoAyuda.cs`: el módulo `ventas`, el recorrido `venta-asistente` y las tres guías de Ventas se mudaron a `AyudaVentas` sin
  cambiar claves ni posición (el módulo y las guías siguen después de «Primeros pasos»). Se quitaron los campos privados que quedaron sin
  uso (`VentasCrear`, `VentasEditar`, `VentasBorradores`, `VentasConfirmar`, `VentasFacturar`, `CotizacionesVer`, `VentaConfirmacion`,
  `VentaDetails`); `VentasVer`, `VentaCreate` y `VentaEdit` siguen porque los usa tres-monedas.

## Guías (todas del módulo `ventas`; parciales en `Views/Ayuda/Guias/Ventas/`)

| Clave | Título | Parcial | Permisos (cualquiera) | Pantallas | Recorrido |
|---|---|---|---|---|---|
| hacer-una-venta (modificada) | Hacer una venta | `_HacerUnaVenta` | `ventas.create`, `ventas.update`, `ventas.editdraft` | Venta/Create, Edit, Index | `venta-asistente` |
| completar-una-venta (nueva) | Completar una venta guardada | `_CompletarUnaVenta` | `ventas.update`, `ventas.editdraft` | Venta/Index, Details, Edit | `venta-completar` |
| confirmar-cobrar-facturar (modificada) | Confirmar, cobrar y facturar | `_ConfirmarCobrarFacturar` | `ventas.confirm`, `ventas.create`, `ventas.invoice` | Venta/Edit, Confirmacion, Details | — |
| facturar-una-venta | Facturar una venta cobrada o reimprimir la factura | `_FacturarUnaVenta` | `ventas.invoice`, `ventas.view` | Venta/Details, Facturar | — |
| buscar-ventas | Buscar una venta | `_BuscarVentas` | `ventas.view` | Venta/Index | — |
| autorizar-una-venta | Autorizar o rechazar una venta | `_AutorizarUnaVenta` | `ventas.authorize`, `ventas.reject` | Venta/Index, Details | — |
| vender-a-credito | Vender con crédito personal | `_VenderACredito` | `creditos.configure`, `ventas.confirm` | Venta/Create, Edit, Credito/ConfigurarVenta | — |
| seguir-un-envio | Seguir el envío de una venta | `_SeguirUnEnvio` | `ventas.update` | Venta/Index, Details | — |
| recibir-dolares-de-una-venta | Registrar los dólares billete de una venta | `_RecibirDolaresDeUnaVenta` | `caja.dolares` | CajaDolares/Recibir | — |
| anular-o-cancelar-una-venta | Anular la factura o cancelar una venta | `_AnularOCancelarUnaVenta` | `ventas.invoice`, `ventas.cancel` | Venta/Index, Details | — |
| guardar-una-cotizacion | Guardar una cotización | `_GuardarUnaCotizacion` | `cotizaciones.create` | Cotizacion/Index, Listado | `cotizacion-guardar` |
| buscar-cotizaciones | Buscar una cotización guardada | `_BuscarCotizaciones` | `cotizaciones.view` | Cotizacion/Listado | — |
| cotizacion-a-venta (modificada) | De cotización a venta | `_CotizacionAVenta` | `ventas.view`, `cotizaciones.view` | Venta/Create, Details, Cotizacion/Detalles | — |
| imprimir-una-cotizacion | Imprimir o numerar una cotización | `_ImprimirUnaCotizacion` | `cotizaciones.view` | Cotizacion/Detalles | — |
| cancelar-una-cotizacion | Cancelar una cotización | `_CancelarUnaCotizacion` | `cotizaciones.cancel` | Cotizacion/Detalles | — |
| devolver-productos | Devolver productos de una venta | `_DevolverProductos` | `devoluciones.create` | Venta/Index, Details, Devolucion/Index | — |
| aprobar-completar-devolucion | Aprobar y completar una devolución | `_AprobarCompletarDevolucion` | `devoluciones.approve`, `devoluciones.complete` | Devolucion/Index, Detalles | — |
| rechazar-cancelar-devolucion | Rechazar o cancelar una devolución | `_RechazarCancelarDevolucion` | `devoluciones.reject` | Devolucion/Detalles | — |
| buscar-devoluciones | Buscar devoluciones y garantías | `_BuscarDevoluciones` | `devoluciones.view` | Devolucion/Index | — |
| notas-de-credito | Notas de crédito de un cliente | `_NotasDeCredito` | `notascredito.view` | Devolucion/NotasCredito, Detalles | — |

Cambios en las guías que ya existían:

- **hacer-una-venta**: reescrita. Suma el aviso de caja («Abrir caja», «Crear caja», «Ver cajas», «Ir a cerrar el turno»), las cuatro
  partes del formulario, las tres terminaciones y la ventana «Revisá antes de cobrar» («Volver» / «Confirmar y cobrar», «Facturar al
  cobrar», «Datos de la factura», «Cobrar y facturar»), con aviso de irreversible. «Completar una venta guardada» y el crédito pasaron a
  sus guías propias.
- **confirmar-cobrar-facturar**: suma «Confirmar y generar cuotas» y «Volver al detalle».
- **cotizacion-a-venta**: suma la ventana de conversión («Pasar la cotización a venta», «¿Con qué precios se vende?», «Los de la
  cotización (recomendado)», «Ya lo revisé y quiero seguir», «¿A qué cliente se le vende?»).

## Diálogos «¿Cómo funciona?»

- `Views/Venta/_AyudaVenta.cshtml` (reescrito, id `ayuda-venta`): 11 pestañas en tres grupos. «La venta»: hacer-una-venta,
  completar-una-venta, confirmar-cobrar-facturar, vender-a-credito, facturar-una-venta, cotizacion-a-venta. «Después de la venta»:
  buscar-ventas, autorizar-una-venta, seguir-un-envio. «Corregir una venta»: devolver-productos, anular-o-cancelar-una-venta. Incluido
  en `Venta/Create_tw` y `Edit_tw` (ya estaba), `Index_tw`, `Details_tw` y `Facturar_tw`.
- `Views/Cotizacion/_AyudaCotizacion.cshtml` (nuevo, id `ayuda-cotizacion`, «¿Cómo funcionan las cotizaciones?», 5 pestañas): en
  `Cotizacion/Index_tw`, `Listado_tw` y `Detalles_tw`.
- `Views/Devolucion/_AyudaDevolucion.cshtml` (nuevo, id `ayuda-devolucion`, «¿Cómo funcionan las devoluciones?», 5 pestañas): en
  `Devolucion/Index`, `Detalles` y `NotasCredito`.
- **Sin diálogo en `Venta/Confirmacion`** (como antes). El diálogo lleva en la página el texto de todas sus guías, y
  `VentaCircuitoPermisosHttpTests.Confirmacion_VentaEnDolaresDeCobroInmediato_NoOfreceConfirmarSinFacturar` exige que esa pantalla no
  diga «Confirmar sin facturar». La ayuda general del menú sigue disponible ahí.
- **recibir-dolares-de-una-venta fuera del diálogo de Ventas** y sin `Venta/Details` entre sus pantallas; el título no repite el botón.
  Motivo: el diálogo trae el texto de la guía y la ayuda general (`Views/Shared/_AyudaGeneral.cshtml`) lista los títulos de las guías del
  módulo, y `PermisosDolaresHttpTests.VentaPactadaEnDolares_YaCobrada_NoOfreceRecibirDolares_YRecibirMuestraLaRegla` exige que el detalle
  de una venta pactada en dólares no nombre «Recibir dólares billete». La guía queda en el centro de ayuda y en `CajaDolares/Recibir`.
- Por la misma razón, buscar-ventas no nombra «Quitar filtros» (`VentaIndexFiltrosActivosHttpTests` comprueba que el listado sin filtros
  no lo muestra).
- **Riesgo general para el coordinador**: cualquier prueba que haga `DoesNotContain` sobre el HTML entero de una pantalla con diálogo o
  ayuda general puede chocar con el texto de una guía. Corrí las clases HTTP que piden pantallas de Ventas, Cotizaciones y Devoluciones
  con aserciones negativas (lista abajo); el CI completo puede encontrar otras.

## Anclas agregadas (`data-ayuda-ancla`, sin mover atributos existentes)

| Ancla | Archivo | Elemento |
|---|---|---|
| `cotizar-entrega` | `Views/Cotizacion/_CotizadorForm.cshtml` | bloque «Entrega» (`div.cotz-bloque`) |
| `cotizar-acciones` | `Views/Cotizacion/_CotizadorForm.cshtml` | botones de la barra (`div.erp-barra-accion__botones`) |
| `venta-por-confirmar` | `Views/Venta/_VentasResultados.cshtml` | el enlace «Por confirmar» de los filtros rápidos (en la QA reemplazó a `venta-filtros`, que señalaba toda la barra) |
| `venta-ver` | `Views/Venta/_VentaFila.cshtml` | «Ver» de la fila |
| `venta-completar` | `Views/Venta/Details_tw.cshtml` | enlace «Completar venta» (`asp-action="Edit"`) |
| `venta-pasos` | `Views/Venta/_VentaWizardForm.cshtml` | la lista `<ol>` de los pasos (no el `<nav>`: `VentaWizardNavegacionVisibleContractTests` fija ese tag literal) |
| `venta-botones` | `Views/Venta/_VentaWizardForm.cshtml` | `div.venta-resumen__botones` |

## Recorridos

| Clave | Guía | Empieza en | Permisos de la pantalla | Pasos |
|---|---|---|---|---|
| `venta-asistente` (era de pantalla, ahora de tarea) | hacer-una-venta | Venta/Create | `ventas.view` + `ventas.create` | 1 `cotizar-productos` Completar · 2 `cotizar-cliente` Completar · 3 `cotizar-entrega` Completar · 4 `comparar-pagos` Completar («Elegir») · 5 `#cotizacion-totales-bar` Mirar · 6 `cotizar-acciones` Mirar (final: «Cobrar ahora», «Completar después», «Guardar y continuar»; termina sin tocarlos) |
| `venta-completar` | completar-una-venta | Venta/Index | `ventas.view` | 1 `venta-por-confirmar` (el enlace «Por confirmar», agregado en la QA) Tocar, Navega («Por confirmar») · 2 `venta-ver` Tocar («Ver») · 3 `venta-completar` Tocar, Pantalla Details · 4 `venta-pasos` Completar, Pantalla Edit («Continuar») · 5 `venta-botones` Mirar, Pantalla Edit (final: «Confirmar y cobrar», «Guardar sin confirmar», «Guardar cambios»; termina sin tocarlos) |
| `cotizacion-guardar` | guardar-una-cotizacion | Cotizacion/Index | `cotizaciones.view` | 1 `cotizar-productos` Completar · 2 `cotizar-cliente` Completar («El cliente no está registrado») · 3 `comparar-pagos` Mirar · 4 `#cotizacion-condiciones` Completar («Más opciones») · 5 `cotizar-acciones` Mirar (final: «Guardar cotización», «Cobrar ahora»; termina sin tocarlos) |

- `venta-asistente` pasó a ser de tarea con la misma clave porque `ElRecorridoDeNuevaVenta_ExigePoderCrearVentas` exige un único
  recorrido en Venta/Create y todo recorrido tiene que tener su guía. Efecto visible: Nueva venta pierde «Recorrer esta pantalla» y gana
  «Mostrame cómo hacerlo» en la guía.
- `venta-asistente` y `cotizacion-guardar` usan las anclas del cotizador. Quien puede crear ventas pero no tiene los tres permisos de
  Cotizaciones (`view`, `create`, `convert`) ve el asistente por pasos en Nueva venta (`Views/Venta/Create_tw.cshtml:8-9`) y el recorrido
  no encuentra las anclas. A probar en la QA.
- `venta-completar`: el paso 1 apunta a toda la barra de filtros, así que el usuario puede tocar otro filtro; el texto pide «Por
  confirmar». Los pasos 2 y 3 dependen de que haya una venta por confirmar y de que su detalle muestre «Completar venta» (no se muestra
  si la acción principal es «Autorizar»).

Tareas sin recorrido y por qué:

- **Propuesto**: vender-a-credito (el armado del crédito sigue después de guardar la venta: la ventana «Venta con crédito personal»
  aparece al tocar «Seguir con el crédito», que guarda, y `Credito/ConfigurarVenta` necesita el id de la venta); devolver-productos
  («Devolver productos» está en el menú «Más» solo de las filas que se pueden devolver; un recorrido apuntaría a la primera fila, que
  puede no tenerlo, y la ventana la arma `venta-devolucion-modal.js`).
- **No requiere, irreversible**: cobrar en el momento, confirmar-cobrar-facturar, recibir dólares, anular o cancelar una venta, cancelar
  una cotización, aprobar y completar, rechazar o cancelar una devolución.
- **No requiere, uno o dos pasos evidentes**: facturar después, autorizar o rechazar, seguir el envío, abrir la caja desde Ventas, pasar
  una cotización a venta, imprimir una cotización.
- **No requiere, solo consulta**: buscar ventas (la matriz proponía un recorrido; las reglas dejan sin recorrido las pantallas de
  consulta), buscar cotizaciones, buscar devoluciones, notas de crédito.

## Filas reescritas de `cobertura.md` (sección 3)

### Ventas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Hacer una venta: «Productos», «Cliente», «Entrega», «Formas de pago» → «Cobrar ahora» o «Completar después» («Guardar y continuar» si no cobrás) | `Venta/Create` (cotizador) | `ventas.create`; «Cobrar ahora»: `ventas.confirm` + `cotizaciones.create` y `convert`; descuentos: `ventas.discount` | hacer-una-venta | `venta-asistente` (de tarea) | P-cat | E-1; sin los permisos de Cotizaciones se ve el asistente por pasos y el recorrido no aplica |
| Cobrar en el momento: ventana «Revisá antes de cobrar» → «Confirmar y cobrar» | `Venta/Create` | `ventas.confirm` + turno | hacer-una-venta | No requiere: irreversible (`venta-asistente` termina antes de «Cobrar ahora») | P-cat | — |
| Completar una venta guardada: filtro «Por confirmar» → «Completar venta» → Productos y cliente, Forma de pago, Entrega, Revisar y confirmar → «Guardar sin confirmar», «Guardar venta», «Guardar cambios» o «Confirmar y cobrar» | `Venta/Edit/{id}` | `ventas.update` o `ventas.editdraft` | completar-una-venta | `venta-completar` (desde `Venta/Index`) | P-cat | U-05 |
| Confirmar, cobrar y facturar: «Confirmar sin facturar», «Confirmar, cobrar y facturar», «Confirmar y cobrar» o «Confirmar y generar cuotas»; en Completar venta, la casilla «Facturar ahora» | `Venta/Confirmacion/{id}`; paso 4 de `Venta/Edit` | `ventas.confirm` + turno; facturar: `ventas.invoice` | confirmar-cobrar-facturar | No requiere: irreversible | P-cat | E-2; U-05, U-09; `Venta/Confirmacion` sin diálogo propio |
| Facturar después o reimprimir: «Facturar» → «Emitir factura»; «Imprimir factura»; «Imprimir este detalle» | `Venta/Facturar/{id}`, `Venta/Details/{id}` | `ventas.invoice` | facturar-una-venta | No requiere: uno o dos pasos evidentes | P-cat | — |
| Buscar y filtrar ventas: «Buscar», «Más filtros», Todas / Por autorizar / Por confirmar / Por entregar, «Entregas cerradas»; en la fila, «Ver» y «Más» | `Venta/Index` | `ventas.view` | buscar-ventas | No requiere: solo consulta | P-cat | — |
| Autorizar o rechazar una venta: «Autorizar», «Rechazar» | `Venta/Details/{id}` (`?accion=autorizar` o `rechazar`) | `ventas.authorize` / `ventas.reject` | autorizar-una-venta | No requiere: uno o dos pasos evidentes («Rechazar» es definitivo) | P-cat | — |
| Vender a crédito personal: «Crédito personal» → «Seguir con el crédito» → «Vencimiento de la primera cuota» → «Generar contrato» → «Confirmar venta»; o en Completar venta «Elegir las cuotas» → «Guardar las cuotas» → «Generar contrato de venta» | ventana «Venta con crédito personal», paso Forma de pago de `Venta/Edit`, `Credito/ConfigurarVenta` | `creditos.configure`; confirmar: `ventas.confirm` | vender-a-credito | Propuesto (sigue después de guardar la venta) | P-cat | Recorrido; U-11 |
| Seguir el envío: «Cambiar estado del envío» (Pendiente → Preparando → Despachado → En camino → Entregado; «Entrega fallida», Reprogramado, Cancelado); filtro «Por entregar», «Entregas cerradas» | `Venta/Details/{id}?accion=envio` | `ventas.update` + turno | seguir-un-envio | No requiere: uno o dos pasos evidentes | P-cat | — |
| Recibir dólares billete de una venta en efectivo en pesos ya cobrada: «Recibir dólares billete», «Completar cobro en dólares», «Se cobró en pesos: descartar» | `Venta/Details/{id}` → `CajaDolares/Recibir` | `caja.movements` + `caja.dolares` | recibir-dolares-de-una-venta | No requiere: irreversible (mueve la caja) | P-cat | Fuera del diálogo de `Venta/Details` (pruebas) |
| Corregir una venta facturada: «Anular factura» → «Cancelar venta» («Es definitivo»); el stock vuelve | `Venta/Details/{id}` (`?accion=anular-factura` o `cancelar`) | anular: `ventas.invoice`; cancelar: `ventas.cancel` + turno | anular-o-cancelar-una-venta | No requiere: irreversible | P-cat | — |
| Abrir la caja desde Ventas cuando no hay turno: «Abrir caja», «Crear caja» | aviso de `Venta/Index` → `Caja/Abrir` | `caja.open` / `caja.create` | hacer-una-venta | No requiere: uno o dos pasos evidentes (la tarea vive en Cajas) | P-cat | Enlazar «Abrir una caja» |

### Cotizaciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Guardar una cotización para un cliente: el mismo formulario que Nueva venta → «Guardar cotización» (o «Cobrar ahora») | `Cotizacion/Index` | `cotizaciones.create` | guardar-una-cotizacion | `cotizacion-guardar` (de tarea) | P-cat | U-07 |
| Buscar cotizaciones guardadas: «Buscar», «Más filtros», Todas / Vigentes / Por vencer / Vencidas / Pasadas a venta / Canceladas | `Cotizacion/Listado` | `cotizaciones.view` | buscar-cotizaciones | No requiere: solo consulta | P-cat | — |
| Pasar una cotización a venta: «Pasar a venta» → «Ver la venta» | `Cotizacion/Detalles/{id}` | `cotizaciones.convert` | cotizacion-a-venta | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir, descargar o numerar el presupuesto: «Más acciones» › «Imprimir», «Descargar PDF», «Emitir presupuesto numerado» | `Cotizacion/Detalles/{id}` | `cotizaciones.view`; numerar: `documentos.generate` | imprimir-una-cotizacion | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cancelar una cotización: «Cancelar cotización» | `Cotizacion/Detalles/{id}` | `cotizaciones.cancel` | cancelar-una-cotizacion | No requiere: irreversible | P-cat | — |

### Devoluciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Devolver productos de una venta: en la venta, «Más» › «Devolver productos» → qué devuelve, cómo se resuelve («Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo producto», «Cambio por otro producto»), motivo → «Registrar devolución» | ventana desde `Venta/Index` o `Venta/Details` | `devoluciones.create` + turno; venta Confirmada, Facturada o Entregada, de 30 días o menos | devolver-productos | Propuesto (la opción depende de la fila) | P-cat | Recorrido; U-06, U-08 |
| Aprobar y completar una devolución: «Aprobar» → «Completar» (mueve caja y stock); «Crear reclamo al proveedor»; «Vincular comprobante fiscal» | `Devolucion/Detalles/{id}` | `devoluciones.approve` / `complete`; `rmas.create`; `notascredito.linkfiscal` | aprobar-completar-devolucion | No requiere: irreversible («Completar») | P-cat | — |
| Rechazar o anular una devolución: «Rechazar devolución», «Cancelar por error de carga» | `Devolucion/Detalles/{id}` | `devoluciones.reject` (las dos) | rechazar-cancelar-devolucion | No requiere: irreversible | P-cat | U-08 |
| Buscar devoluciones y garantías: «Buscar», «Más filtros», filtros rápidos, Garantías, «Descargar planilla», «Nueva devolución» | `Devolucion/Index` (`?tab=garantias`) | `devoluciones.view` | buscar-devoluciones | No requiere: solo consulta | P-cat | — |
| Consultar y usar las notas de crédito: «Con saldo», «Anteriores»; se usan como forma de pago | `Devolucion/NotasCredito` | `notascredito.view` | notas-de-credito | No requiere: solo consulta | P-cat | — |

Fila del resumen:

| 3. Ventas | 22 | 22 | 0 | 0 | 0 | 3 | 2 | 17 | 0 | 9 |

Texto de la cabecera de la sección (sugerido): «Diálogos «¿Cómo funciona?»: `Views/Venta/_AyudaVenta.cshtml` (Nueva venta, Completar
venta, listado, detalle y Facturar), `Views/Cotizacion/_AyudaCotizacion.cshtml` y `Views/Devolucion/_AyudaDevolucion.cshtml`. Anclas
`data-ayuda-ancla`: cotizador, listado de ventas, detalle y Completar venta.»

## Correcciones a la matriz

1. **Recibir dólares billete** no es para la venta pactada en dólares: es para una venta en efectivo **en pesos** ya cobrada (Confirmada,
   Facturada o Entregada) que el cliente pagó con billetes. La pactada en dólares los recibe al confirmarse
   (`Views/Venta/Details_tw.cshtml:34-39`; `CajaDolaresService.MotivoVentaPactadaUsd`).
2. La resolución se llama «Cambio por el mismo producto», no «Cambio por el mismo».
3. El estado de envío es «Entrega fallida», no «Fallido».
4. El crédito desde Nueva venta no pasa por «Configurar crédito» ni «Confirmar crédito»: el botón «Seguir con el crédito» abre la
   ventana «Venta con crédito personal». Esos dos nombres son de `Credito/ConfigurarVenta`, a la que se llega desde el detalle.

## Problemas de uso nuevos (informados, no corregidos)

1. **Nueva venta cambia de pantalla según permisos de otro módulo.** Quien puede crear ventas pero no tiene `cotizaciones.view`,
   `create` y `convert` ve el asistente por pasos en lugar del cotizador (`Views/Venta/Create_tw.cshtml:8-9`). Dos personas con el mismo
   rol de ventas pueden ver formularios distintos; la guía lo menciona en una nota.
2. **Texto técnico en Configurar crédito.** «(snapshot producto #…)» (`Views/Credito/ConfigurarVenta_tw.cshtml:152`). Amplía U-11, que
   ya registra «Guarda primero la configuración de cuotas…» (L452) y «Genera el contrato de venta antes de continuar.» (L469) sin voseo.
3. **El mismo pedido con dos nombres.** En Nueva venta el crédito se arma en una ventana («Seguir con el crédito», «Generar contrato»,
   «Confirmar venta»); en Completar venta, en el paso Forma de pago («Elegir las cuotas», «Guardar las cuotas», «Generar contrato de
   venta»), y en `Credito/ConfigurarVenta` con «Configurar crédito personal» y «Confirmar crédito». Tres caminos y tres juegos de
   nombres para la misma tarea; la guía los explica por separado.
4. **«Devolver» y «Devolver productos».** El detalle de la venta y el menú «Más» del listado nombran distinto la misma acción (amplía
   U-06).

## Lo que no se pudo verificar

- Nada se probó en navegador (la QA la hace el coordinador): los tres recorridos, que las anclas queden visibles y en orden, el paso
  `Navega` del filtro «Por confirmar», el cruce Index → Details → Edit de `venta-completar` y el aspecto de los tres diálogos en 390 y
  1366.
- Que `venta-asistente` y `cotizacion-guardar` se comporten bien cuando el usuario no puede cobrar (sin «Cobrar ahora» en la barra).
- La ventana «Venta con crédito personal» y la de devolución se leyeron en Razor y JS, sin abrirlas.
- Capturas: pendientes en todas las guías y recorridos nuevos.
- El harness `e2e-js` y la suite completa no se corrieron (las corre el coordinador o el CI).
