# Recorridos por función: Clientes y Documentos

Tanda «un recorrido por cada función» (decisión del propietario del 2026-12-30), rama `task/rec-clientes` (desde ad8d064e). Cubre las
secciones «4. Clientes» y «6. Documentos» de `cobertura.md`, salvo la fila de planillas de Clientes, que es de otra tarea. Escrito
leyendo las vistas, el JS y los `[PermisoRequerido]` de `ClienteController`, `ClienteReferenciaController`, `CreditoController`,
`MoraController`, `DocumentoClienteController` y `DocumentoController`.

## Lo que cambió

- `Helpers/Ayuda/Modulos/AyudaClientes.cs`: 38 recorridos nuevos y los 5 que ya estaban, revisados. Los pasos que se repiten son campos
  (`BuscarCliente`, `AbrirFicha`, `HastaElCredito`, `AbrirFichaMora`, `AcuerdosDePago`, `VerDocumentos`, `MarcarCliente`, `MarcarOtros`,
  `BarraMarcados`). Cada guía del módulo, salvo Calidad de datos y Datos del contrato, tiene su `Recorrido` y, si tiene más tareas,
  `OtrosRecorridos`.
- `Helpers/Ayuda/Modulos/AyudaDocumentos.cs`: una lista `Recorridos` nueva, con 2 recorridos, que la guía `documentos-buscar-reimprimir`
  ofrece.
- **Pendiente para el coordinador (`CatalogoAyuda.cs`).** `CatalogoAyuda.Recorridos` no junta `AyudaDocumentos.Recorridos`, y este lote
  no podía tocar ese archivo. Por ahora los suma `AyudaClientes.Recorridos`, en su última línea (`.. AyudaDocumentos.Recorridos`, con un
  comentario). Al pasarlos a `CatalogoAyuda`, hay que sacar esa línea en el mismo commit. Si quedan en los dos lados, falla
  `Claves_SonUnicasYEnMinusculas` (claves repetidas).
- **`PermisosTarea` con «todos a la vez»** (el cambio del coordinador). Las listas tienen un permiso, salvo dos casos que piden dos a la
  vez: el pago de un acuerdo (`mora.manage` y `cobranzas.payinstallment`, `Views/Mora/FichaCliente.cshtml:469`) y reemplazar un documento
  (`clientes.uploaddocs` y `clientes.deletedocs`, `Views/DocumentoCliente/_DocumentoFila.cshtml:93`). **Uno u otro:
  `clientes.export` / `clientes.update` / `clientes.delete`** en `clientes-marcados-quitar`: la barra de marcados aparece con cualquiera
  de los tres (`Views/Cliente/Index_tw.cshtml:16`, `puedeMarcar`). Queda sin `PermisosTarea`, para que lo resuelva el coordinador.
- Anclas nuevas. Solo se agregó el atributo `data-ayuda-ancla`, en elementos que ya estaban. Ninguna cambia ids, `data-*`, clases ni textos:
  - Cliente: `clientes-filtros` (`Views/Cliente/Index_tw.cshtml:125`, «Más filtros»), `clientes-marcados-exportar` (`:208`, «Excel»),
    `clientes-herramientas` (`Views/Cliente/_ClientesResultados.cshtml:108`, los tres puntos), `clientes-ver` (`:288`, «Ver»),
    `clientes-mas` (`:300`, «Más» de la fila), `clientes-baja` (`:319`, «Dar de baja cliente»), `clientes-ficha-resumen`
    (`Views/Cliente/Details_tw.cshtml:321`), `clientes-aptitud` (`:351`), `clientes-recalcular-aptitud` (`:391`),
    `clientes-ficha-pestanas` (`:433`), `clientes-puntaje-guardar` (`:1409`), `clientes-baja-deuda` (`Views/Cliente/Delete_tw.cshtml:74`)
    y `clientes-baja-confirmar` (`:122`).
  - Créditos: `clientes-adelantar` (`Views/Credito/Details_tw.cshtml:161`), `clientes-credito-aprobar-confirmar` (`:605`),
    `clientes-credito-rechazar-confirmar` (`:632`) y `clientes-credito-cancelar-confirmar` (`:659`).
  - Mora: `clientes-mora-ejecutar` (`Views/Mora/Index.cshtml:54`), `clientes-contacto-guardar` (`Views/Mora/FichaCliente.cshtml:609`) y
    `clientes-acuerdo-crear` (`:702`).
  - Documentación: `clientes-documento-ver` (`Views/DocumentoCliente/_DocumentoFila.cshtml:50`), `clientes-documento-verificar` (`:73`),
    `clientes-documento-eliminar` (`:121`) y `clientes-documento-rechazar-confirmar` (`Views/DocumentoCliente/Index_tw.cshtml:817`).
  - Documentos: `documentos-vistas` (`Views/Documento/Index.cshtml:59`), `documentos-filtros` (`:73`), `documentos-ver` (`:174`) y
    `documentos-imprimir` (`:180`).
- Esc durante un recorrido. Algunas ventanas propias se cerraban con Esc mientras el recorrido estaba abierto. Ahora miran si está
  abierto (`if (document.documentElement.hasAttribute('data-erp-recorrido')) …`):
  - `wwwroot/js/cliente-garante.js`: el garante;
  - `cliente-referencias.js`: agregar, verificar y dar de baja referencias;
  - `cliente-details.js`: subir y rechazar un documento, y el puntaje manual;
  - `cliente-index.js`: los límites por puntaje;
  - `credito-index.js`: el pago de varias cuotas.

  Las de `<dialog>` (Créditos y Documentación) ya las cuida `erp-recorrido.js`.

## Recorridos

Cada paso se marca así: (T) tocar, (C) completar, (M) mirar. «Inicio» es la pantalla donde empieza el recorrido. `PermisosPantalla` son
los `[PermisoRequerido]` de esa pantalla. Runner: `npx playwright test -c playwright.ayuda.config.js --project=recorridos-1366`, contra
la instancia propia :5362 (base `TheBury_recclientes_Preview` con `AyudaCapturasE2ESeedRunner` y `MoraVisualE2ESeedRunner`), commit
66e00d2b. «Sin datos» quiere decir que el runner terminó en «No encuentro…» porque la base no tiene el dato. La columna dice qué falta,
contado en la base.

| Clave | Título | Guía | Inicio | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `clientes-alta` (modificado) | Dar de alta un cliente | clientes-alta | `Cliente/Index` | Nuevo cliente (T) → Los pasos (M) → Los datos personales (C) → Seguir (M) | `clientes.create` (nuevo) | completo |
| `clientes-buscar-ficha` | Buscar un cliente y leer su ficha | clientes-buscar-ficha | `Cliente/Index` | Buscá al cliente (C) → Más filtros (M) → Abrí la ficha (T) → Lo principal (M) → Las pestañas (C) → Imprimir (M) | — | completo |
| `clientes-modificar` (modificado) | Modificar los datos de un cliente | clientes-modificar | `Cliente/Index` | Buscá al cliente (C, nuevo) → Editar (T) → Las pestañas (C) → Guardar (M) | `clientes.update` (nuevo) | completo |
| `clientes-recalcular-aptitud` | Recalcular la aptitud | clientes-revisar-credito | `Cliente/Index` | Buscá al cliente (C) → Abrí la ficha (T) → El aviso de aptitud (M) → Recalcular (M) | `clientes.update` | completo |
| `clientes-actualizar-bcra` | Actualizar la situación BCRA | clientes-revisar-credito | `Cliente/Index` | Buscá al cliente (C) → Abrí la ficha (T) → Situación BCRA (M) → Actualizar (M) | `clientes.consultbcra` | sin datos: el primer cliente no tiene CUIL. Con un cliente con CUIL llega al final (script propio) |
| `clientes-puntaje-manual` | Asignar un puntaje manual | clientes-revisar-credito | `Cliente/Index` | Buscá (C) → Abrí la ficha (T) → Crédito (T) → Asignar puntaje (T) → Puntaje (C) → Motivo (C) → Guardar (M) | `clientes.managecreditlimits` | completo |
| `clientes-asignar-garante` | Asignar un garante | clientes-revisar-credito | `Cliente/Index` | Buscá (C) → Abrí la ficha (T) → Asignar garante (T) → Buscá al garante (C) → Observación (C) → Confirmar (M) | `clientes.update` | completo |
| `clientes-limites-puntaje` | Cambiar los límites por puntaje | clientes-revisar-credito | `Cliente/Index` | Más herramientas (T) → Límites por puntaje (T) → Los límites (C) → Guardar (M) | `clientes.managecreditlimits` | completo |
| `clientes-referencia-agregar` | Agregar una referencia | clientes-referencias | `Cliente/Index` | Buscá (C) → Abrí la ficha (T) → Datos (T) → Agregar referencia (T) → Tipo (C) → Nombre y teléfono (C) → Guardar (M) | `clientes.update` | completo |
| `clientes-referencia-verificar` | Registrar la verificación de una referencia | clientes-referencias | `Cliente/Index` | Buscá (C) → Abrí la ficha (T) → Datos (T) → Registrar verificación (T) → Resultado (C) → Observaciones (C) → Guardar (M) | `clientes.update` | sin datos: 0 referencias |
| `clientes-referencia-baja` | Dar de baja una referencia | clientes-referencias | `Cliente/Index` | Buscá (C) → Abrí la ficha (T) → Datos (T) → Dar de baja (T) → Confirmar (M) | `clientes.update` | sin datos: 0 referencias |
| `clientes-marcados-exportar` | Exportar los clientes marcados | clientes-marcados | `Cliente/Index` | Marcá al cliente (T) → Marcá los demás (C) → Los marcados (M) → Exportar (M) | `clientes.export` | completo |
| `clientes-marcados-desactivar` | Desactivar los clientes marcados | clientes-marcados | `Cliente/Index` | Marcá al cliente (T) → Marcá los demás (C) → Los marcados (M) → Desactivar (M) | `clientes.update` | completo |
| `clientes-marcados-reactivar` | Reactivar los clientes marcados | clientes-marcados | `Cliente/Index` | Mostrar los inactivos (M) → Marcá al cliente (T) → Reactivar (M) | `clientes.update` | completo |
| `clientes-marcados-quitar` | Quitar las marcas | clientes-marcados | `Cliente/Index` | Marcá al cliente (T) → Quitar marcas (M) | — (uno u otro, ver arriba) | completo |
| `clientes-marcados-baja` | Dar de baja los clientes marcados | clientes-marcados | `Cliente/Index` | Marcá al cliente (T) → Marcá los demás (C) → Los marcados (M) → Dar de baja (M) | `clientes.delete` | completo |
| `clientes-baja` | Dar de baja un cliente | clientes-baja | `Cliente/Index` | Buscá (C) → Abrí sus opciones (T) → Dar de baja cliente (T) → Créditos y deuda (M) → Confirmá (C) → Dar de baja (M) | `clientes.delete` | completo |
| `clientes-creditos-consultar` | Consultar la cartera de créditos | clientes-creditos-consultar | `Credito/Index` | Buscar y filtrar (M) → En mora (T) → Las cuotas vencidas (M) → Cartera (T) → Un cliente (T) → Sus cuotas (T) → El detalle (M) | — | completo |
| `clientes-pagar-cuota` (modificado) | Pagar una cuota | clientes-pagar-cuota | `Credito/Index` | Abrí el cliente (T, antes C) → Abrí el crédito (T) → El detalle del crédito (T) → Pagá la cuota (T) → Los datos del pago (C) → La vista previa (M) → Confirmar (M) | `cobranzas.payinstallment` (nuevo) | completo |
| `clientes-adelantar-cuota` | Adelantar una cuota | clientes-pagar-cuota | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → El detalle (T) → Adelantar (T) → La cuota (M) → Medio de pago (C) → Registrar (M) | `cobranzas.payinstallment` | completo |
| `clientes-pagar-varias-cuotas` | Pagar varias cuotas juntas | clientes-pagar-cuota | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → Elegí las cuotas (C) → El resumen (M) → Medio de pago (C) → Registrar (M) | `cobranzas.payinstallment` | completo |
| `clientes-punitorio-aplicar` | Aplicar un punitorio | clientes-punitorio | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → El detalle (T) → Consultar (T) → Aplicar (C) | `cobranzas.applyfine` | completo |
| `clientes-punitorio-anular` | Anular un punitorio | clientes-punitorio | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → El detalle (T) → Consultar (T) → Anular (C) | `cobranzas.revertfine` | sin datos: ningún punitorio aplicado |
| `clientes-credito-aprobar` | Aprobar un crédito | clientes-aprobar-cancelar-credito | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → El detalle (T) → Las acciones del crédito (M) → Aprobar (T) → Confirmar (M) | `creditos.approve` | sin datos: 0 créditos Solicitado |
| `clientes-credito-rechazar` | Rechazar un crédito | clientes-aprobar-cancelar-credito | `Credito/Index` | … → Las acciones del crédito (M) → Rechazar (T) → Motivo (C) → Confirmar (M) | `creditos.approve` | sin datos: 0 créditos Solicitado |
| `clientes-credito-cancelar` | Cancelar un crédito | clientes-aprobar-cancelar-credito | `Credito/Index` | Abrí el cliente (T) → Abrí el crédito (T) → El detalle (T) → Cancelar crédito (T) → Motivo (C) → Confirmar (M) | `creditos.approve` | completo |
| `clientes-mora-seguir` | Seguir la mora | clientes-mora-seguir | `Mora/Index` | Los números (M) → Alertas activas (M) → Las vistas (T, «Clientes en mora») → Filtrar (M) → Los clientes (M) | — | sin-globo: error del runner (ver «Problemas de uso», 1). Con el script propio llega al final |
| `clientes-mora-ejecutar-proceso` | Ejecutar el proceso de mora | clientes-mora-seguir | `Mora/Logs` | Las ejecuciones (M) → El panel (T, «Panel») → Ejecutar ahora (M) | `mora.manage` | sin-globo: el mismo error del runner. Con el script propio llega al final |
| `clientes-mora-alerta-leida` | Marcar una alerta como leída | clientes-mora-seguir | `Mora/Alertas` | La alerta (C) → Marcar leída (M) | `mora.manage` | completo |
| `clientes-mora-alerta-resolver` | Resolver una alerta | clientes-mora-seguir | `Mora/Alertas` | La alerta (C) → Resolver (M) | `mora.manage` | completo |
| `clientes-mora-promesa` (modificado) | Registrar una promesa de pago | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Registrar promesa (T, antes C) → Fecha prometida (C) → Monto prometido (C) → Observaciones (C) → Guardar (M) | `mora.manage` (nuevo) | completo |
| `clientes-mora-contacto` | Registrar un contacto | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Registrar contacto (T) → Medio (C) → Resultado (C) → Observaciones (C) → Próximo contacto (C) → Guardar (M) | `mora.manage` | completo |
| `clientes-mora-acuerdo` | Crear un acuerdo de pago | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Crear acuerdo (T) → Crédito (C) → Entrega inicial (C) → Cuotas (C) → Observaciones (C) → Crear (M) | `mora.manage` | completo |
| `clientes-mora-acuerdo-activar` | Activar un acuerdo de pago | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Acuerdos de pago (M) → Activar (M) | `mora.manage` | sin datos: ningún acuerdo en borrador |
| `clientes-mora-acuerdo-incumplido` | Marcar un acuerdo incumplido | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Acuerdos de pago (M) → Incumplido (C) | `mora.manage` | sin datos en el primer cliente: el único acuerdo activo es de un cliente que no queda primero. Filtrando a ese cliente llega al final (script propio) |
| `clientes-mora-acuerdo-pago` | Registrar un pago del acuerdo | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Acuerdos de pago (M) → Registrar pago (C) | `mora.manage` y `cobranzas.payinstallment` | igual que el anterior: sin datos en el primero, completo filtrando |
| `clientes-mora-acuerdo-cancelar` | Cancelar un acuerdo de pago | clientes-mora-gestionar | `Mora/ClientesMora` | Abrí la ficha (T) → Acuerdos de pago (M) → Cancelar (C) | `mora.manage` | igual que el anterior: sin datos en el primero, completo filtrando |
| `clientes-documentos-buscar` | Buscar los documentos de un cliente | clientes-documentos-buscar | `DocumentoCliente/Index` | Filtrar (M) → Abrí sus documentos (T) → Ver y descargar (M) | — | sin datos: 0 documentos de clientes |
| `clientes-documentos-subir` (modificado) | Subir un documento | clientes-documentos-subir | `DocumentoCliente/Index` | sin cambios en los pasos (6) | `clientes.uploaddocs` (nuevo) | completo |
| `clientes-documentos-verificar` | Verificar un documento | clientes-documentos-subir | `DocumentoCliente/Index` | Buscá al cliente (M) → Abrí sus documentos (T) → Verificar (M) | `clientes.verifydocs` | sin datos: 0 documentos |
| `clientes-documentos-rechazar` | Rechazar un documento | clientes-documentos-subir | `DocumentoCliente/Index` | Buscá al cliente (M) → Abrí sus documentos (T) → Rechazar (T) → Motivo (C) → Confirmar (M) | `clientes.rejectdocs` | sin datos: 0 documentos |
| `clientes-documentos-reemplazar` | Reemplazar un documento | clientes-documentos-subir | `DocumentoCliente/Index` | Buscá al cliente (M) → Abrí sus documentos (T) → Reemplazar (T) → Archivo (C) → Subir (M) | `clientes.uploaddocs` y `clientes.deletedocs` | sin datos: 0 documentos |
| `clientes-documentos-eliminar` | Eliminar un documento | clientes-documentos-subir | `DocumentoCliente/Index` | Buscá al cliente (M) → Abrí sus documentos (T) → Eliminar (M) | `clientes.deletedocs` | sin datos: 0 documentos |
| `documentos-buscar` | Buscar un documento | documentos-buscar-reimprimir | `Documento/Index` | Las vistas (M) → Buscá (C) → Mirarlo (M) | — | sin datos: 0 documentos emitidos |
| `documentos-reimprimir` | Reimprimir un documento | documentos-buscar-reimprimir | `Documento/Index` | Buscá (C) → Imprimir (M) | `documentos.reprint` | sin datos: 0 documentos emitidos |

Los `PermisosPantalla` son estos: `clientes.view` en Cliente; `creditos.view` en Créditos; `cobranzas.viewarrears` y `mora.view` en Mora;
`clientes.viewdocs` en Documentación; `documentos.view` en Documentos.

Los recorridos que quitan, cancelan, anulan, aplican o dan de baja acompañan al usuario hasta el botón final y no lo tocan. Todos los
pasos «Tocar» abren algo y ninguno envía un formulario (`UnPasoTocar_NuncaCaeEnUnBotonQueEnvia`).

Total en el runner a 1366, en la última corrida sobre 66e00d2b: 45 recorridos, con este resultado:

- 26 completos;
- 17 sin datos;
- 2 «sin-globo» por el error del runner (punto 1 de «Problemas de uso»);
- 0 errores del recorrido.

Los 5 de marcados se corrieron cada uno en su sesión: la marca queda en `sessionStorage` y el siguiente la quitaría al tocar la misma
casilla. Además se usó un script propio (scratchpad). Hace lo mismo que el runner, pero lee la instrucción de los pasos «Tocar», y puede
escribir en el buscador o filtrar al cliente por la dirección. Con él quedaron completos 6 recorridos: `clientes-mora-seguir`,
`clientes-mora-ejecutar-proceso`, `clientes-mora-acuerdo-incumplido`, `-pago` y `-cancelar` (filtrando «Acosta») y
`clientes-actualizar-bcra` (buscando un cliente con CUIL).

## Filas reescritas para `cobertura.md`

### 4. Clientes

Encabezado de la sección: «… 18 guías (17 de esta sección y la de Calidad de datos, sección 12) y 43 recorridos de tarea, uno por
función, que empiezan en el listado de su pestaña …».

#### Clientes

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Dar de alta un cliente: «Nuevo cliente» → Personales · Cónyuge · Contacto · Laboral · Crédito, con «Anterior» / «Siguiente» → «Crear cliente» | panel de `Cliente/Index` | `clientes.create`; pestaña Crédito: `clientes.configurecredit` | clientes-alta | `clientes-alta` (de tarea, hasta «Siguiente») | Sí — runner 1366 | U-13 |
| Buscar un cliente y leer su ficha: búsqueda en vivo, «Más filtros»; ficha con Resumen · Crédito · Documentación · Datos; «Imprimir» | `Cliente/Index`, `Cliente/Details/{id}` | `clientes.view` | clientes-buscar-ficha | `clientes-buscar-ficha` (buscar → «Ver» → la ficha, hasta «Imprimir») | Sí — runner 1366 | — |
| Modificar los datos de un cliente: «Editar» o «Editar cliente» | panel de `Cliente/Index` («Editar» en la fila); `Cliente/Edit/{id}` | `clientes.update` | clientes-modificar | `clientes-modificar` (de tarea, buscar → «Editar», hasta «Guardar cambios») | Sí — runner 1366 | U-13 |
| Revisar el crédito del cliente: «Recalcular aptitud», «Actualizar BCRA», «Asignar puntaje manual», «Asignar garante», «Límites por puntaje» | ficha › Crédito; `Cliente/Index` («Límites por puntaje») | `clientes.update`, `clientes.consultbcra`, `clientes.managecreditlimits` | clientes-revisar-credito | `clientes-recalcular-aptitud`, `clientes-actualizar-bcra`, `clientes-puntaje-manual`, `clientes-asignar-garante`, `clientes-limites-puntaje` (cada uno hasta su botón final) | Parcial — runner 1366: 4 de 5; sin datos: `clientes-actualizar-bcra` (el primer cliente no tiene CUIL; con uno que tiene, completo) | — |
| Cargar las referencias: «Agregar», «Registrar verificación», «Dar de baja» | ficha del cliente | `clientes.update` | clientes-referencias | `clientes-referencia-agregar`, `clientes-referencia-verificar`, `clientes-referencia-baja` (la baja, hasta «Dar de baja») | Parcial — runner 1366: agregar; sin datos: verificar y dar de baja (la base no tiene referencias) | QA de verificar y dar de baja con una referencia cargada |
| Completar los datos del contrato: «Completar datos del cliente» | ventana desde `Credito/ConfigurarVenta`; enlace desde `ContratoVentaCredito/Preparar` | `clientes.update` | clientes-datos-contrato | Propuesto (dentro de «Vender a crédito personal»): empieza en una venta concreta, y el enlace de `Views/Venta/Details_tw.cshtml:209` no tiene ancla (es de Ventas) | P-cat | Recorrido |
| Actuar sobre clientes marcados: casillas → «Exportar», «Desactivar», «Reactivar», «Quitar marcas», «Dar de baja» | `Cliente/Index` | `clientes.export` / `update` / `delete` | clientes-marcados | `clientes-marcados-exportar`, `-desactivar`, `-reactivar`, `-quitar`, `-baja` (cada uno hasta su botón, sin tocarlo) | Sí — runner 1366 | — |
| Importar o exportar clientes con planilla: «Importar / Exportar» → «Importar planilla…» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla» | menú `PlanillasMenu` de `Cliente/Index` | `clientes.importar` / `clientes.export` | planillas-importar-exportar (y el «?» del menú) | Fuera de esta tanda (planillas) | P-cat | — |
| Dar de baja un cliente: «Dar de baja cliente» → casilla «Confirmo…» → «Dar de baja al cliente» («No se puede deshacer») | `Cliente/Delete/{id}`; ficha › «Zona sensible» | `clientes.delete` | clientes-baja | `clientes-baja` (buscar → «Más» → «Dar de baja cliente» → casilla; termina antes de «Dar de baja al cliente») | Sí — runner 1366 | — (U-12, aparte) |

#### Créditos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar la cartera y las cuotas vencidas: «Buscar», filtros, «Cartera» / «En mora», «Ver cuotas», «Imprimir» del crédito | `Credito/Index`, `Credito/Details/{id}` (`Credito/CuotasVencidas` sin enlace) | `creditos.view` | clientes-creditos-consultar | `clientes-creditos-consultar` («En mora» → «Cartera» → cliente → crédito → «Ver detalle del crédito») | Sí — runner 1366 | — (U-nuevo-1, aparte) |
| Pagar o adelantar cuotas: «Pagar cuota», «Pagar cuota vencida», «Pagar» o «Adelantar» → monto o «Pagar total», medio de pago → vista previa → «Confirmar pago» o «Registrar adelanto»; varias cuotas: «Seleccionar» → «Registrar pago» | `Credito/PagarCuota`, `Credito/AdelantarCuota`, tarjeta del cliente en `Credito/Index` | `cobranzas.payinstallment` + caja abierta | clientes-pagar-cuota | `clientes-pagar-cuota`, `clientes-adelantar-cuota`, `clientes-pagar-varias-cuotas` (cada uno termina antes de confirmar) | Sí — runner 1366 | — (U-nuevo-2, aparte) |
| Aplicar o anular un punitorio: «Consultar» → «Confirmar aplicación» / «Anular aplicación» → «Confirmar anulación» | `Credito/Details/{id}` | `cobranzas.applyfine` / `cobranzas.revertfine` | clientes-punitorio | `clientes-punitorio-aplicar`, `clientes-punitorio-anular` (hasta el botón de confirmar) | Parcial — runner 1366: aplicar; sin datos: anular (ningún punitorio aplicado) | QA de anular con un punitorio aplicado (U-nuevo-4, aparte) |
| Aprobar o rechazar un crédito viejo (estado Solicitado): «Aprobar», «Rechazar» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | `clientes-credito-aprobar`, `clientes-credito-rechazar` (hasta el botón de la ventana) | Parcial — sin datos: la base no tiene créditos en estado Solicitado; el runner llega a «Las acciones del crédito» | QA con un crédito Solicitado (U-10, aparte) |
| Cancelar un crédito: «Cancelar crédito» → «Motivo de cancelación» → «Confirmar cancelación» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | `clientes-credito-cancelar` (termina antes de «Confirmar cancelación») | Sí — runner 1366 | — |

#### Cobranza y mora

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Seguir la mora: Panel, Clientes en mora, Alertas y Registro de procesos; «Ejecutar proceso ahora», filtros, «Marcar leída», «Resolver» | `Mora/Index`, `ClientesMora`, `Alertas`, `Logs` | `cobranzas.viewarrears` + `mora.view`; acciones: `mora.manage` | clientes-mora-seguir | `clientes-mora-seguir`, `clientes-mora-ejecutar-proceso`, `clientes-mora-alerta-leida`, `clientes-mora-alerta-resolver` | Parcial — runner 1366: leída y resolver; seguir y ejecutar dan «sin-globo» por un error del runner (no del recorrido), completos con script propio | Corregir el runner (`e2e-ayuda/recorridos.spec.js:93`) y volver a correrlos |
| Gestionar a un cliente en mora: «Registrar contacto», «Registrar promesa», «Crear acuerdo» → «Activar» / «Marcar incumplido»; «Registrar pago» | `Mora/FichaCliente/{id}` | `mora.manage`; pago: además `cobranzas.payinstallment` | clientes-mora-gestionar | `clientes-mora-promesa`, `clientes-mora-contacto`, `clientes-mora-acuerdo`, `clientes-mora-acuerdo-activar`, `-incumplido`, `-pago` (cada uno hasta su botón) | Parcial — runner 1366: promesa, contacto y crear acuerdo; sin datos: activar (ningún acuerdo en borrador); incumplido y pago: sin datos en el primer cliente, completos filtrando al cliente con acuerdo | QA de activar con un acuerdo en borrador |
| Cancelar un acuerdo de pago: «Cancelar» | `Mora/FichaCliente/{id}` | `mora.manage` | clientes-mora-gestionar | `clientes-mora-acuerdo-cancelar` (termina antes de «Cancelar») | Parcial — sin datos en el primer cliente; completo filtrando al cliente con acuerdo | — |

#### Documentación

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y revisar documentos de clientes: filtros, «Ver documentos», «Ver», «Descargar» | `DocumentoCliente/Index`, `Details` | `clientes.viewdocs` | clientes-documentos-buscar | `clientes-documentos-buscar` (filtros → «Ver documentos» → «Ver») | Parcial — sin datos: la base no tiene documentos de clientes | QA con documentos cargados |
| Subir, verificar, rechazar o reemplazar un documento: «Subir documento», «Verificar», «Rechazar», «Reemplazar» | ventana de `DocumentoCliente/Index`, `Upload`, `Details`; ficha › Documentación | `clientes.uploaddocs` / `verifydocs` / `rejectdocs`; reemplazar: `uploaddocs` y `deletedocs` | clientes-documentos-subir | `clientes-documentos-subir`, `-verificar`, `-rechazar`, `-reemplazar` (cada uno hasta su botón) | Parcial — runner 1366: subir; sin datos: verificar, rechazar y reemplazar (0 documentos) | QA con documentos cargados |
| Eliminar un documento: «Eliminar» | `DocumentoCliente/Details`, fila del documento | `clientes.deletedocs` | clientes-documentos-subir | `clientes-documentos-eliminar` (termina antes de confirmar) | Parcial — sin datos: 0 documentos | QA con documentos cargados |

### 6. Documentos

Encabezado de la sección: «… 3 guías y 2 recorridos de tarea, los de `Documento/Index` …».

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y reimprimir un documento emitido: Todos / Pendientes de firma / Finalizados / Anulados, «Número o cliente», «Más filtros», «Ver», «Imprimir» | `Documento/Index` | `documentos.view` / `reprint` | documentos-buscar-reimprimir | `documentos-buscar` (vistas → filtros → «Ver»), `documentos-reimprimir` (hasta «Imprimir») | Parcial — sin datos: la base no tiene documentos emitidos; el runner llega al filtro; el diálogo, visto a 390 (QA-t3) | QA con documentos emitidos |
| Imprimir y firmar los documentos de una operación: «Generar pendientes», «Imprimir el paquete» o «Ver juntos», «Reimprimir», «Registrar firma» | componente `DocumentosOperacion` (venta, crédito, cotización) | `documentos.generate` / `reprint` / `sign` | documentos-imprimir-firmar | Propuesto (tarea): el componente compartido (`Views/Shared/Components/DocumentosOperacion/Default.cshtml`) no tiene anclas, y el recorrido empezaría en el listado de ventas o créditos | P-cat | Anclas en el componente (coordinador) y recorrido |
| Regenerar o cancelar un documento: «Regenerar», «Cancelar documento» | `DocumentosOperacion` | `documentos.generate` / `cancel`; uno firmado: además `documentos.regeneratesigned` (`Views/Shared/Components/DocumentosOperacion/Default.cshtml:87-90`, `ViewComponents/DocumentosOperacionViewComponent.cs:101`) | documentos-regenerar-cancelar | Propuesto (tarea, irreversible: hasta el botón): faltan las mismas anclas | P-cat | Anclas en el componente (coordinador) y recorrido |

Anclas que hacen falta en `DocumentosOperacion/Default.cshtml` (hoy solo tiene `[data-firma-pad]`):

- «Generar pendientes»;
- «Imprimir el paquete» / «Ver juntos»;
- «Reimprimir», en el conjunto y en la fila;
- el `<summary>` «Más acciones»;
- «Registrar firma»;
- «Regenerar»;
- «Cancelar documento».

### Resumen por módulo

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 4. Clientes | 20 | 20 | 0 | 0 | 0 | 18 | 1 | 1 | 8 | 11 |
| 6. Documentos | 3 | 3 | 0 | 0 | 0 | 1 | 2 | 0 | 0 | 3 |

En Clientes, «No requiere» es la fila de planillas, que queda fuera de esta tanda. «Verificadas» cuenta las filas con todos sus
recorridos completos en el runner.

## Problemas de uso nuevos

1. **El runner no lee la instrucción de los pasos «Tocar»** (`e2e-ayuda/recorridos.spec.js:93` y `:126`). Toma `texto` de
   `.driver-popover-description`. En un paso «Tocar» esa caja está oculta y dice «Popover description is here». La instrucción está en
   `.driver-popover-instruction-text`. Por eso el runner nunca encuentra el «X» de «Tocá «X»» y toca el centro del elemento señalado.
   Con un botón o un enlace no cambia nada. Con un contenedor, como las sub-pestañas `[data-ayuda-ancla="modulo-vistas"]`, toca un
   espacio vacío o la pestaña que esté en el medio. Así fallan `clientes-mora-seguir` y `clientes-mora-ejecutar-proceso`, y le puede pasar
   a cualquier módulo. Corrección propuesta: leer `.driver-popover-instruction-text` cuando exista. Es del coordinador.
2. **En los pasos «Tocar» sobre una lista solo se puede tocar la fila señalada.** La capa del recorrido tapa las demás, que es la primera
   visible. En `Cliente/Index` se resolvió con un paso «Buscá al cliente» antes (el buscador filtra mientras se escribe). En
   `Credito/Index`, `Mora/ClientesMora`, `Mora/Alertas` y `DocumentoCliente/Index` el filtro se aplica enviando el formulario, y eso se
   bloquea durante el recorrido. Ahí el texto dice que, si el cliente no está a la vista, se cierre el recorrido y se lo busque con los
   filtros. Para que el recorrido siga con otro cliente haría falta que el centro de ayuda pudiera empezar un recorrido con la búsqueda
   puesta.
3. **El runner arrastra las marcas de clientes** de un recorrido al siguiente, porque quedan en `sessionStorage`. Si corre dos
   recorridos de marcados seguidos, el segundo desmarca la casilla. Para que se puedan correr juntos, el runner tendría que limpiar
   también `sessionStorage` entre recorridos (hoy solo borra `erp-recorrido`).
4. «Más filtros» de `Documento/Index` (`Views/Documento/Index.cshtml:79`) solo existe en el celular: a más de 720 px está oculto y los
   filtros se ven siempre. El recorrido señala el formulario (`documentos-filtros`), no el botón.
5. `Views/ClienteReferencia/_ClienteReferenciasLista.cshtml` y `wwwroot/js/cliente-referencias.js:270` retienen Tab dentro de la ventana
   de referencias, también durante un recorrido. Con teclado no se llega a los botones del globo, salvo con Esc, que cierra el recorrido.
   No se cambió: la ficha de este lote solo permitía la guardia de Esc.

## Lo que no se comprobó

- El runner a 390: no lo pedía esta ficha.
- Los 17 «sin datos» con el dato presente. Faltan referencias, documentos de clientes, documentos emitidos, créditos Solicitado,
  punitorios aplicados y acuerdos en borrador, y no se crearon por la interfaz. Los que dependían solo de qué cliente queda primero
  (BCRA y tres de acuerdos) se comprobaron con el script propio.
- Specs que abren las pantallas tocadas, sin correr (las corre el CI):
  - `e2e/`: `cliente-aptitud-punitorio`, `cliente-details-tabs`, `cliente-form-validacion`, `cliente-referencias-credito`,
    `cliente-wizard-nuevo`, `credito-adelanto-pago-multiple`, `credito-pago-cuota-individual`, `credito-pago-cuota-returnurl`,
    `credito-punitorio-detalle`, `credito-visual-otros-motivos`, `pr75-mora-visual-evidence`, `ui-4e-layout-visual`;
  - `e2e-js/`: `credito-t3`, `documento-cliente-modales`, `documento-cliente-preview`, `glob03b-cliente`, `glob03b-handlers`,
    `mora-confirmaciones`.
