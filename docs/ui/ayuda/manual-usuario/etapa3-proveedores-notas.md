# Etapa 3 «Proveedores y compras»: guías, recorridos y problemas encontrados

Notas del ejecutor para el coordinador. Cubren la sección «8. Proveedores» de `cobertura.md`: Proveedores, Órdenes de compra, Cuentas
por pagar y Tesorería, 14 tareas. Las líneas se comprobaron en `task/manual-proveedores`, que sale de 6ba9dd10. No hay capturas nuevas:
las guías nuevas y los tres recorridos quedan con **Captura: pendiente**. cargar-un-proveedor conserva la suya
(`proveedores/cargar-un-proveedor/listado`).

## Catálogo

- Nuevo `Helpers/Ayuda/Modulos/AyudaProveedores.cs` (`AyudaProveedores.Modulo`, `Guias` y `Recorridos`), armado como `AyudaVentas`.
- `CatalogoAyuda.cs`:
  - El módulo `proveedores` y sus tres guías (cargar-un-proveedor, orden-de-compra y recibir-mercaderia) se mudaron a `AyudaProveedores`
    sin cambiar claves ni posición. El módulo sigue después de `moneda`.
  - `AyudaProveedores.Recorridos` se registra al final de `Recorridos`.
  - Se quitaron los campos privados que solo usaban esas guías: `ProveedoresVer`, `ProveedoresCrear`, `ProveedoresEditar`,
    `ComprasVer`, `ComprasCrear`, `ComprasEditar`, `ComprasRecibir`, `ProveedorIndex`, `ProveedorDetails`, `OrdenCompraIndex`,
    `OrdenCompraCreate`, `OrdenCompraEdit` y `OrdenCompraDetails`.
- La descripción del módulo suma las facturas, los pagos y Tesorería: «Cómo cargar un proveedor, hacerle una orden de compra, recibir la
  mercadería, registrar sus facturas, pagarle y saber de dónde salió la plata.»

## Guías

Todas son del módulo `proveedores`. Los parciales nuevos están en `Views/Ayuda/Guias/Proveedores/`.

| Clave | Título | Parcial | Permisos (cualquiera) | Pantallas | Recorrido |
|---|---|---|---|---|---|
| cargar-un-proveedor (sin cambios) | Cargar y consultar un proveedor | `Proveedores/_CargarUnProveedor` | `proveedores.view`, `create`, `update` | Proveedor/Index, Details | — |
| orden-de-compra (modificada) | Hacer una orden de compra y seguirla | `Compras/_OrdenDeCompra` | `ordenescompra.view`, `create`, `update` | OrdenCompra/Index, Create, Edit, Details; Proveedor/Details | `orden-de-compra` |
| recibir-mercaderia (modificada) | Recibir la mercadería de una orden | `Compras/_RecibirMercaderia` | `ordenescompra.receive` | OrdenCompra/Index, Details | `recibir-mercaderia` |
| proveedores-registrar-comprobante (nueva) | Registrar la factura o un comprobante del proveedor | `_RegistrarComprobante` | `cuentasporpagar.createinvoice` | CuentaPorPagar/Crear, Index; OrdenCompra/Details | — |
| proveedores-registrar-pago (nueva) | Pagarle a un proveedor | `_RegistrarPago` | `cuentasporpagar.pay` | CuentaPorPagar/Pagar, Index, Detalle, EstadoCuenta | `proveedores-registrar-pago` |
| proveedores-anticipos-notas-credito (nueva) | Anticipos y notas de crédito del proveedor | `_AnticiposYNotasDeCredito` | `cuentasporpagar.pay` | CuentaPorPagar/Anticipar, Anticipo, AplicarAnticipo, ImputarNotaCredito, EstadoCuenta | — |
| proveedores-anular (nueva) | Anular un comprobante, un pago o un anticipo | `_Anular` | `cuentasporpagar.cancel` | CuentaPorPagar/Detalle, Pago, Anticipo | — |
| proveedores-cuenta-corriente (nueva) | Ver lo que le debés a cada proveedor | `_CuentaCorriente` | `cuentasporpagar.view` | CuentaPorPagar/Index, EstadoCuenta, Antiguedad | — |
| proveedores-tesoreria (nueva) | De dónde salió la plata: Tesorería | `_Tesoreria` | `tesoreria.view` | Tesoreria/Index | — |
| proveedores-origenes-fondos (nueva) | Cargar o cambiar un origen de fondos | `_OrigenesDeFondos` | `tesoreria.configure` | Tesoreria/Index, Crear, Editar | — |

Cambios en las guías que ya existían:

- **orden-de-compra**:
  - Suma el paso para elegir el proveedor y la «Entrega estimada».
  - El paso de los productos menciona «Descuento».
- **recibir-mercaderia**:
  - El primer paso nombra también el «Recibir mercadería» de la fila del listado, que abre la ficha con la recepción ya abierta
    (`#recibir`).
  - El final remite a la guía de comprobantes.

Por qué Tesorería tiene dos guías: `CuentaPorPagarHttpTests.Tesoreria_SoloVer_VeElResumenPeroNoConfiguraNada_YSinPermisoNoEntra`
comprueba que quien solo ve Tesorería no tenga «Nuevo origen de fondos» en el HTML. La guía con ese botón la ve solo quien tiene
`tesoreria.configure`.

## Ayudas viejas pasadas al catálogo

- **`Views/CuentaPorPagar/_AyudaCuentasPorPagar.cshtml`**: queda como `_DialogoGuias` y conserva el id `ayuda-cxp`.
  - Lleva seis guías en la lista «¿Qué querés hacer?», en tres grupos:
    - «Lo que le debés»: cuenta corriente y comprobante.
    - «Pagos»: pago, anticipos y notas de crédito, y Tesorería.
    - «Corregir un error»: anular.
  - Se sigue incluyendo en las 11 vistas de Cuentas por pagar; las inclusiones no cambiaron.
  - Contenido viejo que se mudó:
    - El circuito y las tres tarjetas pasaron a `proveedores-cuenta-corriente`.
    - El aviso «no mueve la caja…» quedó en cuenta corriente y en pago.
    - El «Ejemplo paso a paso» (Electro Norte, 1.210.000 → anticipo 200.000 → aplicar → pago 500.000) pasó a
      `proveedores-anticipos-notas-credito`.
- **`Views/Tesoreria/_AyudaTesoreria.cshtml`**: queda como `_DialogoGuias` y conserva el id `ayuda-tesoreria`.
  - Pestañas: «Lo que salió», «Orígenes de fondos» y «Pagarle a un proveedor».
  - Contenido viejo que se mudó a `proveedores-tesoreria`: las tarjetas, la tabla «Tesorería / Caja de ventas» y el ejemplo de tres pasos
    (500.000 / 80.000 / 580.000).
- **Los ejemplos con importes**:
  - Ninguna ayuda vieja tenía un simulador. Valoración de stock sí tenía uno; esta tarea no la toca.
  - Las dos ayudas tenían un ejemplo que `AyudaModulosEjemplosTests` comprueba contra el servicio real, y los números se conservan.
  - La prueba mira el servicio, no la vista, así que sigue valiendo. Solo se actualizó su comentario, que ahora nombra los parciales
    nuevos.
  - Los ejemplos pasaron de pasos con «Anterior» / «Siguiente» a una tabla estática (`lp-tabla`), porque el CSS de impresión ocultaba
    los pasos 2 a 4.
- **Texto viejo desactualizado**: la ayuda de Tesorería hablaba de «Egresos por origen de fondos», pero la pantalla dice «Cuánto salió
  de cada origen» (`Views/Tesoreria/Index_tw.cshtml`). La guía nueva usa el rótulo real.

## Diálogos

| Diálogo | Id | Guías (pestaña o lista) | Incluido en |
|---|---|---|---|
| `Proveedor/_AyudaProveedores` | `ayuda-proveedores` | El proveedor · Órdenes de compra · Lo que le debés · Pagarle | Proveedor/Index_tw, Details_tw |
| `OrdenCompra/_AyudaOrdenCompra` | `ayuda-orden-compra` | La orden · Recibir mercadería · La factura | OrdenCompra/Create_tw (también Edit), Details_tw, Index_tw |
| `CuentaPorPagar/_AyudaCuentasPorPagar` | `ayuda-cxp` | lista de 6 en 3 grupos (arriba) | las 11 vistas de CuentaPorPagar |
| `Tesoreria/_AyudaTesoreria` | `ayuda-tesoreria` | Lo que salió · Orígenes de fondos · Pagarle a un proveedor | Tesoreria/Index_tw, Form_tw |

Cada diálogo muestra solo las guías que el usuario puede ver.

**Planillas.** La guía común `planillas-importar-exportar` es de otra tarea. Cuando exista, hay que sumarla a `_AyudaProveedores`,
porque `Proveedor/Index_tw.cshtml:80` tiene el `PlanillasMenu`. Con eso, el diálogo pasa a 5 guías y muestra la lista: conviene ponerle
grupos.

## Anclas agregadas

Son atributos `data-ayuda-ancla` puestos después del nombre de la etiqueta, sin separar atributos que ya estaban juntos.

| Vista | Línea | Ancla | Elemento |
|---|---|---|---|
| `Views/OrdenCompra/Index_tw.cshtml` | 50 | `compras-buscar` | formulario de búsqueda |
| `Views/OrdenCompra/Index_tw.cshtml` | 124 | `compras-nueva` | enlace «Nueva orden» |
| `Views/OrdenCompra/_OrdenCompraFila.cshtml` | 69 | `compras-recibir` | «Recibir mercadería» de la fila (rama propia `case AccionOrdenCompra.Recibir`) |
| `Views/OrdenCompra/Create_tw.cshtml` | 122 | `compras-proveedor` | sección «Proveedor y fechas» |
| `Views/OrdenCompra/Create_tw.cshtml` | 169 | `compras-enviada` | campo «Ya se la mandé al proveedor» (solo en el alta) |
| `Views/OrdenCompra/Create_tw.cshtml` | 200 | `compras-agregar` | bloque para agregar un producto |
| `Views/OrdenCompra/Create_tw.cshtml` | 251 | `compras-total` | sección del total y el descuento |
| `Views/OrdenCompra/Create_tw.cshtml` | 278 | `compras-guardar` | barra con «Guardar orden» |
| `Views/OrdenCompra/Details_tw.cshtml` | 177 | `compras-recibo-ahora` | tabla de productos (columna «Recibo ahora» en recepción) |
| `Views/OrdenCompra/Details_tw.cshtml` | 311 | `compras-recepcion-resumen` | resumen de la recepción |
| `Views/CuentaPorPagar/Index_tw.cshtml` | 100 | `proveedores-cuentas-buscar` | formulario de búsqueda |
| `Views/CuentaPorPagar/Index_tw.cshtml` | 271 | `proveedores-pagar` | «Pagar» de la fila (dentro de `@if (pagable)`) |
| `Views/CuentaPorPagar/Pagar_tw.cshtml` | 96 | `proveedores-pago-facturas` | tabla «Qué facturas pagás» |
| `Views/CuentaPorPagar/Pagar_tw.cshtml` | 110 | `proveedores-pago-medio` | `fieldset` «Medio» |
| `Views/CuentaPorPagar/Pagar_tw.cshtml` | 145 | `proveedores-pago-origen` | campo «Origen de los fondos» |
| `Views/CuentaPorPagar/Pagar_tw.cshtml` | 157 | `proveedores-pago-fecha` | «Fecha del pago» y «Referencia (opcional)» |
| `Views/CuentaPorPagar/Pagar_tw.cshtml` | 179 | `proveedores-pago-registrar` | barra con «Total del pago» y «Registrar pago» |

Además se usan tres ids que ya existían en `Details_tw`: `#btn-recibir`, `#btn-recibir-todo` y `#btn-confirmar`.

## Recorridos de tarea

**`orden-de-compra`**: Hacer una orden de compra.

- Empieza en `OrdenCompra/Index`, con `ordenescompra.view`.
- Vistas: `OrdenCompra/Index_tw` y `Create_tw`.

| # | Ancla | Acción | Pantalla |
|---|---|---|---|
| 1 | `compras-nueva` | Tocar («Nueva orden») | Index |
| 2 | `compras-proveedor` | Completar | Create |
| 3 | `compras-enviada` | Completar | Create |
| 4 | `compras-agregar` | Completar | Create |
| 5 | `compras-total` | Completar | Create |
| 6 | `compras-guardar` | Mirar: termina antes de «Guardar orden» | Create |

**`recibir-mercaderia`**: Recibir la mercadería de una orden.

- Empieza en `OrdenCompra/Index`, con `ordenescompra.view`.
- Vistas: `Index_tw`, `_OrdenCompraFila` y `Details_tw`.

| # | Ancla | Acción | Pantalla |
|---|---|---|---|
| 1 | `compras-buscar` | Completar | Index |
| 2 | `compras-recibir` | Tocar («Recibir mercadería»: abre la ficha con `#recibir` y la recepción abierta) | Index |
| 3 | `#btn-recibir` | Tocar, opcional (si se llega a la ficha sin `#recibir`; con la recepción abierta el botón está oculto y el paso se salta) | Details |
| 4 | `compras-recibo-ahora` | Completar | Details |
| 5 | `#btn-recibir-todo` | Completar | Details |
| 6 | `compras-recepcion-resumen` | Mirar | Details |
| 7 | `#btn-confirmar` | Mirar: termina antes de «Confirmar recepción» | Details |

**`proveedores-registrar-pago`**: Registrar un pago a un proveedor.

- Empieza en `CuentaPorPagar/Index`, con `cuentasporpagar.view`.
- Vistas: `CuentaPorPagar/Index_tw` y `Pagar_tw`.

| # | Ancla | Acción | Pantalla |
|---|---|---|---|
| 1 | `proveedores-cuentas-buscar` | Completar | Index |
| 2 | `proveedores-pagar` | Tocar («Pagar»: abre Pagar con el proveedor y la factura elegidos y su saldo puesto) | Index |
| 3 | `proveedores-pago-facturas` | Completar | Pagar |
| 4 | `proveedores-pago-medio` | Completar | Pagar |
| 5 | `proveedores-pago-origen` | Completar | Pagar |
| 6 | `proveedores-pago-fecha` | Completar | Pagar |
| 7 | `proveedores-pago-registrar` | Mirar: termina antes de «Registrar pago» | Pagar |

En los tres recorridos, ningún `Tocar` apunta a un `type="submit"` (lo comprueba `AyudaRotulosTests`) y la pantalla de inicio no
necesita un id de ruta.

### Por qué las demás tareas no tienen recorrido

- **Cargar un proveedor (Propuesto).**
  - El panel «Nuevo proveedor» (`#modal-crear-proveedor`, `Views/Proveedor/_ProveedorModales.cshtml:13`) usa
    `wwwroot/js/modal-form-base.js`.
  - Ese archivo retiene el Tab dentro del panel (`:106`), lo cierra con Esc sin mirar `html[data-erp-recorrido]` (`:351`) y vuelve inerte
    el fondo.
  - Es el mismo bloqueo que el alta de Clientes (U-nuevo-3 de `etapa3-clientes-notas.md`). El arreglo va en ese JS compartido, que esta
    tarea no puede tocar.
- **Registrar un comprobante (Propuesto).**
  - Sin proveedor elegido, «Nuevo comprobante» muestra primero un formulario GET con «Continuar»
    (`Views/CuentaPorPagar/Crear_tw.cshtml:54`).
  - El motor bloquea el envío de formularios durante el recorrido.
  - Desde la orden («Registrar factura») sí llega con el proveedor elegido, pero esa pantalla pide un id de ruta.
- **Registrar y aplicar un anticipo (Propuesto).**
  - «Registrar anticipo» tiene el mismo «Continuar» (`Views/CuentaPorPagar/Anticipar_tw.cshtml:54`).
  - Aplicar arranca en `Anticipo/{id}` o `Detalle/{id}`, pantallas con id.
- **Importar o exportar proveedores (Propuesto, el común).** Es de otra tarea.
- **No requieren recorrido:**
  - Buscar un proveedor, consultar la cuenta corriente y la antigüedad: solo consulta.
  - Modificar, desactivar o eliminar un proveedor; seguir una orden; Tesorería: uno o dos pasos evidentes.
  - Cancelar o eliminar una orden, y anular un comprobante, un pago o un anticipo: irreversibles.

## Filas reescritas de `cobertura.md` (sección 8)

Encabezado de la sección, reescrito:

> Pestañas: Proveedores · Órdenes de compra · Cuentas por pagar · Tesorería (`NavegacionModulos.cs:126-133`). Diálogos «¿Cómo funcionan
> los proveedores?» (`Proveedor/_AyudaProveedores`), «¿Cómo funciona una orden de compra?» (`OrdenCompra/_AyudaOrdenCompra`), «¿Cómo
> funcionan las cuentas por pagar?» (`CuentaPorPagar/_AyudaCuentasPorPagar`) y «¿Cómo funciona Tesorería?» (`Tesoreria/_AyudaTesoreria`),
> todos con guías del catálogo. Anclas `compras-*` en Órdenes de compra y `proveedores-*` en Cuentas por pagar.

### Proveedores y Órdenes de compra

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar un proveedor: «Nuevo proveedor» → «Guardar proveedor» | `Proveedor/Index` (ventana) | `proveedores.create` | cargar-un-proveedor | Propuesto (cargar un proveedor): el panel de `modal-form-base.js` retiene Tab y se cierra con Esc durante el recorrido | P-cat | Recorrido (arreglo en `modal-form-base.js`, U-nuevo-3) |
| Buscar un proveedor y leer su ficha: «Buscar», Activos / Inactivos / Todos, «Ver»; ficha con Resumen · Órdenes de compra · Cuenta corriente | `Proveedor/Index`, `Proveedor/Details/{id}` | `proveedores.view` | cargar-un-proveedor; la cuenta corriente: proveedores-cuenta-corriente | No requiere: solo consulta | P-cat | U-26 |
| Modificar, desactivar o eliminar un proveedor: «Más» › «Editar proveedor», «Proveedor activo», «Eliminar proveedor» (solo sin órdenes, cheques ni saldo) | `Proveedor/Index`, ficha | `proveedores.update` / `proveedores.delete` | cargar-un-proveedor | No requiere: uno o dos pasos evidentes (eliminar no se deshace) | P-cat | — |
| Importar o exportar proveedores con planilla: «Importar / Exportar» | menú `PlanillasMenu` de `Proveedor/Index` | `proveedores.importar` / `proveedores.export` | — («?» del menú) | Propuesto (importar una planilla, el común) | No | Artículo común; sumarlo a `_AyudaProveedores` |
| Hacer una orden de compra: «Nueva orden» → «Elegir otro proveedor», «Agregar producto», «Descuento», «Ya se la mandé al proveedor» → «Guardar orden» | `OrdenCompra/Create` (también desde una alerta, el Inicio o la fila del producto) | `ordenescompra.create` | orden-de-compra | `orden-de-compra` (`OrdenCompra/Index` → «Nueva orden» → alta; termina antes de «Guardar orden») | P-cat | QA del recorrido |
| Seguir una orden y avanzar su estado: Todas / Por enviar / Esperando mercadería / Recibidas / Canceladas; «Marcar como enviada», «Marcar como confirmada», «Marcar en tránsito»; «Editar» (Borrador o Enviada) | `OrdenCompra/Index`, `Details/{id}`, `Edit` | `ordenescompra.view` / `update` | orden-de-compra | No requiere: uno o dos pasos evidentes | P-cat | — |
| Recibir la mercadería: «Recibir mercadería» (fila del listado o ficha) → lo que llegó o «Recibir todo lo que falta» → «Confirmar recepción» (no se anula); «Cerrar sin recibir» | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.receive` (orden Confirmada o En tránsito) | recibir-mercaderia | `recibir-mercaderia` (`OrdenCompra/Index` → «Recibir mercadería» de la fila → ficha con la recepción abierta; termina antes de «Confirmar recepción») | P-cat | QA del recorrido con una orden Confirmada o En tránsito |
| Cancelar o eliminar una orden: «Más» › «Cancelar orden», «Eliminar» (solo en Borrador) | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.cancel`; eliminar: sin comprobar | orden-de-compra | No requiere: irreversible | P-cat | — |

### Cuentas por pagar y Tesorería

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Registrar la factura o un comprobante del proveedor: «Registrar factura» (desde la orden) o «Nuevo comprobante» → Factura / Nota de débito / Nota de crédito, «Neto», «IVA» → «Registrar comprobante» | `CuentaPorPagar/Crear` | `cuentasporpagar.createinvoice` | proveedores-registrar-comprobante | Propuesto (registrar un comprobante): sin proveedor elegido pide «Continuar», un formulario que el recorrido no puede enviar | P-cat | Recorrido (U-nuevo-P1) |
| Pagarle a un proveedor: «Pagar» (fila) o «Registrar pago» → «Pagar el saldo» o importe, medio, «Origen de los fondos», fecha → «Registrar pago»; sin orígenes, «Ir a Tesorería» | `CuentaPorPagar/Index`, `Pagar` | `cuentasporpagar.pay` | proveedores-registrar-pago | `proveedores-registrar-pago` (`CuentaPorPagar/Index` → «Pagar» de la fila → Pagar con la factura elegida; termina antes de «Registrar pago») | P-cat | QA del recorrido con una factura con saldo y un origen activo; U-25 |
| Registrar y aplicar anticipos y notas de crédito: «Registrar anticipo», «Aplicar a facturas» → «Completar» → «Aplicar» | `CuentaPorPagar/Anticipar`, `Anticipo/{id}`, `AplicarAnticipo`, `ImputarNotaCredito` | `cuentasporpagar.pay` | proveedores-anticipos-notas-credito (con el ejemplo de la ayuda vieja) | Propuesto (registrar y aplicar un anticipo): «Continuar» sin proveedor y aplicar arranca en una pantalla con id | P-cat | Recorrido (U-nuevo-P1); U-24 |
| Anular un comprobante, un pago o un anticipo: «Anular comprobante» (antes, anular las imputaciones), «Anular pago», «Anular anticipo», «Anular aplicación», con «Motivo de la anulación» → «Confirmar anulación» | `CuentaPorPagar/Detalle/{id}`, `Pago/{id}`, `Anticipo/{id}` | `cuentasporpagar.cancel` | proveedores-anular | No requiere: irreversible | P-cat | — |
| Consultar lo que se le debe a cada proveedor: Todos / Por pagar / Sin pagar / Pago parcial / Vencidos / Pagados, «Más filtros»; «Cuenta corriente», «Antigüedad de deuda» | `CuentaPorPagar/Index`, `EstadoCuenta`, `Antiguedad` | `cuentasporpagar.view` | proveedores-cuenta-corriente | No requiere: solo consulta | P-cat | — |
| Ver de dónde salió la plata y cargar los orígenes de fondos: «Este mes» / «Mes pasado» / «Otro período», «Nuevo origen de fondos», «Editar», «Eliminar» (solo sin movimientos) | `Tesoreria/*` | `tesoreria.view` / `tesoreria.configure` | proveedores-tesoreria (con la tabla y el ejemplo de la ayuda vieja); proveedores-origenes-fondos | No requiere: uno o dos pasos evidentes | P-cat | — |

### Fila del resumen

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 8. Proveedores | 14 | 13 | 0 | 1 | 0 | 3 | 4 | 7 | 0 | 8 |

La fila sin artículo es Importar / Exportar, que espera la guía común. Las 8 con pendiente son:

- cargar un proveedor;
- la ficha (U-26);
- planillas;
- los tres recorridos hechos, que esperan QA;
- comprobante;
- anticipos.

Hasta la QA del coordinador, «Verificado» queda en «P-cat» y no en «Sí».

## Correcciones a la matriz

- «Marcar como en tránsito» no existe: el botón dice «Marcar en tránsito» (`Helpers/OrdenCompraUiHelper.cs:157`). Ya está corregido en
  la fila de arriba.
- El pago tiene un acceso más directo que «Registrar pago»: el «Pagar» de cada fila de Cuentas por pagar
  (`Views/CuentaPorPagar/Index_tw.cshtml:271`). Llega con el proveedor y la factura elegidos y su saldo puesto.
- La sección decía «Sin anclas de ayuda» y «Cuenta por pagar y Tesorería conservan sus ayudas viejas»: las dos cosas cambiaron con esta
  tarea.

## Problemas de uso nuevos (para `usabilidad.md`)

| Id provisorio | Pantalla | Problema | Dónde | Efecto en la ayuda |
|---|---|---|---|---|
| U-nuevo-P1 | Cuentas por pagar | «Nuevo comprobante», «Registrar pago» y «Registrar anticipo» sin proveedor elegido muestran un paso aparte con «Continuar» que recarga la pantalla antes del formulario. | `Views/CuentaPorPagar/Crear_tw.cshtml:54`; `Pagar_tw.cshtml:58`; `Anticipar_tw.cshtml:54` | Las guías lo explican. Bloquea los recorridos de comprobante y anticipo; el de pago lo evita empezando por el «Pagar» de la fila. |
| (ya registrado como U-nuevo-3) | Proveedores | El panel «Nuevo proveedor» o «Editar proveedor» retiene Tab y se cierra con Esc durante un recorrido. | `wwwroot/js/modal-form-base.js:106`, `:351` | Bloquea el recorrido de cargar un proveedor, igual que en Clientes. |

Resuelto con esta tarea: el texto desactualizado de la ayuda vieja de Tesorería («Egresos por origen de fondos»).

## Lo que no se pudo verificar (lo hace la QA del coordinador)

- Los tres recorridos no se probaron en el navegador:
  - Que «Recibir mercadería» de la fila abra la ficha con la recepción ya abierta, y que el paso opcional `#btn-recibir` se salte.
  - Que `#btn-recibir-todo` y `compras-recibo-ahora` sean visibles en recepción.
  - Que el recorrido de pago siga en Pagar después del «Pagar» de la fila.
- Los recorridos 2 y 3 necesitan datos:
  - Una orden Confirmada o En tránsito. Sin ella, la fila no tiene «Recibir mercadería» y el paso 2 no aparece.
  - Una factura con saldo y un origen de fondos activo. Sin el origen, Pagar muestra «No hay orígenes de fondos activos.» y no tiene
    los campos de los pasos 5 a 7.
- No se revisó cómo se ven los diálogos nuevos:
  - La lista agrupada de Cuentas por pagar.
  - Las tablas de los ejemplos en 390 y 1366, y en la impresión.
- Specs del navegador que abren estas pantallas: `e2e/cuentas-por-pagar-flujo.spec.js`, `e2e-js/compras-avisos-error.spec.js`,
  `e2e-js/compras-caja-envio-involuntario.spec.js`, `e2e-js/cxp-envios.spec.js`, `e2e-js/glob03b-handlers.spec.js`,
  `e2e-js/ordencompra-doble-envio.spec.js`, `e2e-js/ordencompra-recepcion-enteros.spec.js` y `e2e-js/ordencompra-ui2.spec.js`.
  - `e2e/cuentas-por-pagar-flujo.spec.js` usa `getByText` sin acotar en las pantallas reales, en estas líneas:
    - :96, :108, :189, :219, :251, :311 y :337: mensajes de éxito.
    - :126, :199 y :220: «Pendiente», «Pago parcial» y «Aplicada».
    - Importes en :127, :200, :228 y :254.
  - Las guías no citan esos mensajes ni los estados exactos. La única coincidencia es «Pago parcial» de `_CuentaCorriente`, y no
    debería chocar: el diálogo se incluye al final de cada vista (`Detalle_tw.cshtml:250`), cerrado, y `.first()` toma la etiqueta de
    la pantalla, que está antes. No se corrió.
  - Los de `e2e-js` montan HTML propio (`setContent` o `route.fulfill`), no las vistas.
