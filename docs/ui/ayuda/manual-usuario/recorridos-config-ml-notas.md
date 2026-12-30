# Recorridos de Mercado Libre y de Configuración: notas de la tanda `task/rec-config`

Decisión del 2026-12-30: cada función del manual tiene su recorrido. Esta tanda cubre las secciones «10. Mercado Libre» y
«12. Configuración» de `cobertura.md`. Fuentes: `Helpers/Ayuda/Modulos/AyudaMercadoLibre.cs`, `Helpers/Ayuda/Modulos/AyudaConfiguracion.cs`
y las vistas de cada pantalla. En las vistas solo se agregaron atributos `data-ayuda-ancla`; no se cambió JavaScript.

- **Recorridos nuevos:** 74 (29 de Mercado Libre y 45 de Configuración).
- **Recorridos cambiados:** 2. Sus pasos no cambiaron.
  - `mercadolibre-sincronizar` ahora declara `PermisosTarea` `mercadolibre.sync`.
  - `configuracion-contrato-credito` ahora declara `PermisosTarea` `configuracion.update`.
- **Sin cambios:** `mercadolibre-orden-a-venta`, `mercadolibre-simular-aumento` y `configuracion-mora`. En `mercadolibre-orden-a-venta`
  y en `configuracion-contrato-credito` la lista de vistas pasó a un arreglo compartido, con los mismos valores.
- **Uno u otro:** no hizo falta `new PermisoAyuda(modulo, accion, otraAccion)`. `VolverASimulacion` acepta `realmode` o `config`, y la
  pantalla de inicio ya pide `config`.
- **JavaScript:** el motor (`erp-recorrido.js`) ya cancela el Esc de los `<dialog>` durante un recorrido. Por eso no se agregó ninguna guarda
  en `configuracion-pagos.js` ni en los demás scripts del módulo.
- **Dólar (`ConfiguracionMoneda`):** es la sección 11 y no se tocó.
- **Calidad de datos:** la fila está en la sección 12, pero su guía y su pantalla son de Clientes (`AyudaClientes.cs`, `Views/CalidadDatos`).
  Quedan fuera de esta tanda y la fila sigue igual.

Decisiones de diseño:

- **Conexión de Mercado Libre.** Todo lo que se toca en la pantalla «Conexión» envía un formulario. Por eso los cuatro recorridos empiezan en
  el panel y su primer paso es tocar la pestaña «Conexión».
  - El ancla `mercadolibre-pestana-conexion` está en las dos pestañas de la derecha, que se arman en el mismo `foreach`
    (`Views/MercadoLibre1/_MercadoLibre1Layout.cshtml:86`).
  - El motor resalta la primera visible, «Conexión», que se muestra siempre.
- **Ventas a crédito sin confirmar.** `VencimientoCreditosController.Index(CancellationToken)` (`Controllers/VencimientoCreditosController.cs:36`)
  no se puede abrir sin id según `CadaRecorrido_EmpiezaEnUnaPantallaQueSeAbreSinId`. Por eso el recorrido empieza en «Crédito personal» y
  toca la sub-pestaña «Ventas a crédito sin confirmar», que ya tiene el ancla `modulo-vistas` (`Views/Shared/_ModuloSubTabsNav.cshtml:5`, solo
  lectura).
- **Recalcular los puntajes** (`Mantenimiento/ScoringGlobal`): los dos botones, «Ver qué cambiaría» y «Aplicar», envían un formulario. Queda
  como recorrido de pantalla, con dos pasos «Mirar».
- **Plantillas de contrato** (`Views/PlantillaContratoCredito/Index.cshtml`): los formularios tienen `class="contents"` y no se pueden
  resaltar. Las anclas van en los botones «Desactivar» / «Activar» y «Aplicar al impreso».
- **Envíos y armados, ventas sin confirmar y prefijos.** Sus vistas (`Views/ServiciosVenta/`, `Views/VencimientoCreditos/` y
  `Views/PrefijosNumeracion/`) no son de esta tanda. Los recorridos usan solo atributos que ya existían: `[data-servicio]`,
  `[data-vencimiento-*]`, `[data-cfg-prefijo]`, `[data-cfg-barra]` y `#vto-dias-unidad`.

Abreviaturas de los pasos:

| Letra | Significa |
|---|---|
| **T** | Tocar |
| **C** | Completar |
| **M** | Mirar |
| (N) | Navega a otra vista de la misma pantalla o a otra pantalla |
| ? | Opcional: depende del permiso o del estado |

## Recorridos

Los resultados son del runner a 1366 px. Se corrió en la instancia sintética `:5365` (base `TheBury_recconfig_Preview`, commit `4a6e1e4b`,
2026-12-30), con el usuario `administrador`.

| Resultado | Qué quiere decir |
|---|---|
| **completo** | El recorrido se hizo de punta a punta. |
| **sin datos en el paso N** | El recorrido llega al paso N, que necesita un dato que la base sintética no tiene. Ahí avisa «No encuentro…» y termina. |
| **no probado: permiso** | El usuario `administrador` de la base sintética no tiene el permiso, y ninguna guía le ofrece el recorrido. No se cambió ningún permiso. |

### Mercado Libre

| Clave | Título | Guía | Empieza en | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `mercadolibre-panel` | Revisar el panel | panel-modo (principal) | `MercadoLibre/Dashboard` | M El modo · M La cuenta · M Lo que falta atender · M Los números · T Más detalle · M El detalle | — | completo |
| `mercadolibre-conectar` | Conectar la cuenta | conexion (principal) | `MercadoLibre/Dashboard` | T(N) Conexión · M? Falta configurar · M Conectar | `mercadolibre.connect` | completo |
| `mercadolibre-probar-conexion` | Probar la conexión | conexion | `MercadoLibre/Dashboard` | T(N) Conexión · M La cuenta · M Probar | `mercadolibre.connect` | sin datos en el paso 2: no hay cuenta conectada |
| `mercadolibre-importar-publicaciones` | Traer las publicaciones de la cuenta | conexion | `MercadoLibre/Dashboard` | T(N) Conexión · M La cuenta · M Importar | `mercadolibre.sync` | sin datos en el paso 2: no hay cuenta conectada |
| `mercadolibre-desconectar` | Desconectar la cuenta | conexion | `MercadoLibre/Dashboard` | T(N) Conexión · M La cuenta · M Desconectar | `mercadolibre.connect` | sin datos en el paso 2: no hay cuenta conectada |
| `mercadolibre-sincronizar` (cambiado) | Sincronizar el stock y el precio | publicaciones (principal) | `MercadoLibre/Listings` | T(N) Las vinculadas · C Qué mandar · C? Marcá las publicaciones · M Previsualizar | `mercadolibre.sync` | completo |
| `mercadolibre-vincular` | Vincular una publicación con su producto | publicaciones | `MercadoLibre/Listings` | T(N) Las sin vincular · C Elegí el producto | `mercadolibre.link` | sin datos en el paso 2: no hay publicaciones |
| `mercadolibre-crear-producto` | Crear el producto de una publicación | publicaciones | `MercadoLibre/Listings` | T(N) Las sin vincular · T Crear producto · C Los datos · M Crear y vincular | `mercadolibre.link` | sin datos en el paso 2: no hay publicaciones |
| `mercadolibre-desvincular` | Desvincular una publicación | publicaciones | `MercadoLibre/Listings` | T(N) Las vinculadas · M Desvincular | `mercadolibre.link` | sin datos en el paso 2: no hay publicaciones |
| `mercadolibre-pausar` | Pausar o reactivar una publicación | publicaciones | `MercadoLibre/Listings` | T Abrí la publicación · M Pausar o reactivar | `mercadolibre.sync` | sin datos en el paso 1: no hay publicaciones |
| `mercadolibre-editar-publicacion` | Cambiar el título, el precio o el stock | publicaciones | `MercadoLibre/Listings` | T Abrí la publicación · T Editar · C Los datos | `mercadolibre.sync` | sin datos en el paso 1: no hay publicaciones |
| `mercadolibre-finalizar` | Finalizar una publicación | publicaciones | `MercadoLibre/Listings` | T Abrí la publicación · M Finalizar | `mercadolibre.sync` | sin datos en el paso 1: no hay publicaciones |
| `mercadolibre-aplicar-fotos` | Cambiar las fotos de una publicación | publicaciones | `MercadoLibre/Listings` | T Abrí la publicación · T Fotos · C Las fotos | `mercadolibre.sync` | sin datos en el paso 1: no hay publicaciones |
| `mercadolibre-crear-borrador` | Crear un borrador | borradores (principal) | `MercadoLibre/Borradores` | C El producto · M Crear | `mercadolibre.sync` | completo |
| `mercadolibre-preparar-borrador` | Completar y validar un borrador | borradores | `MercadoLibre/Borradores` | T Abrí el borrador · C Los datos · M Guardar · M? Validar y simular | `mercadolibre.sync` | sin datos en el paso 1: no hay borradores |
| `mercadolibre-descartar-borrador` | Descartar un borrador | borradores | `MercadoLibre/Borradores` | T Abrí el borrador · M? Descartar | `mercadolibre.sync` | sin datos en el paso 1: no hay borradores |
| `mercadolibre-importar-ordenes` | Traer las órdenes recientes | ordenes | `MercadoLibre/Ordenes` | T(N) Las pendientes · M Importar | — | completo |
| `mercadolibre-orden-a-venta` (sin cambios) | De la orden a la venta | ordenes (principal) | `MercadoLibre/Ordenes` | T(N) Las pendientes · T Abrí la orden · M Los productos · M Venta y caja · M? Crear la venta | — | sin datos en el paso 2: no hay órdenes |
| `mercadolibre-orden-ignorar` | Ignorar una orden | ordenes | `MercadoLibre/Ordenes` | T(N) Las pendientes · T Abrí la orden · M? Ignorar | — | sin datos en el paso 2: no hay órdenes |
| `mercadolibre-orden-envio` | Actualizar el envío de una orden | ordenes | `MercadoLibre/Ordenes` | T Abrí la orden · M El envío | — | sin datos en el paso 1: no hay órdenes |
| `mercadolibre-orden-registrar-caja` | Registrar en caja lo acreditado | ordenes | `MercadoLibre/Ordenes` | T(N) Con venta · T Abrí la orden · C Lo acreditado | — | sin datos en el paso 2: no hay órdenes |
| `mercadolibre-orden-devolucion` | Resolver una devolución | ordenes | `MercadoLibre/Ordenes` | T(N) Devoluciones · T Abrí la orden · C Resolver | — | sin datos en el paso 2: no hay órdenes |
| `mercadolibre-responder-pregunta` | Responder una pregunta | atencion (principal) | `MercadoLibre/Preguntas` | T(N) Las pendientes · T Responder · C Tu respuesta · M Enviar | — | sin datos en el paso 2: no hay preguntas |
| `mercadolibre-responder-mensaje` | Responder un mensaje | atencion | `MercadoLibre/Mensajes` | T La conversación · C Tu respuesta | — | sin datos en el paso 1: no hay mensajes |
| `mercadolibre-simular-aumento` (sin cambios) | Simular un aumento de precios | aumentos (principal) | `MercadoLibre/Aumentos` | T Nuevo lote · C Nombre · C De dónde sale el precio · C Ajuste · C Qué publicaciones · M Simular | — | completo |
| `mercadolibre-aumento-aplicar` | Aplicar un lote de precios | aumentos | `MercadoLibre/Aumentos` | T Abrí el lote · M Aplicar | — | sin datos en el paso 1: no hay lotes |
| `mercadolibre-aumento-cancelar` | Cancelar un lote de precios | aumentos | `MercadoLibre/Aumentos` | T Abrí el lote · M Cancelar | — | sin datos en el paso 1: no hay lotes |
| `mercadolibre-aumento-revertir` | Revertir un lote aplicado | aumentos | `MercadoLibre/Aumentos` | T Abrí el lote · C Revertir | — | sin datos en el paso 1: no hay lotes |
| `mercadolibre-guardar-configuracion` | Configurar el canal | configuracion (principal) | `MercadoLibre/Configuracion` | C Cuenta · T Precios y stock · C Precios · T Automatización · C Lo que hace solo · M Guardar | — | completo |
| `mercadolibre-importar-catalogo` | Importar el catálogo de categorías | configuracion | `MercadoLibre/Configuracion` | C El archivo · M Importar | — | completo |
| `mercadolibre-activar-modo-real` | Pasar a modo real | configuracion | `MercadoLibre/Configuracion` | M El modo de ahora · T Revisar · M Lo que tiene que estar · M Qué cambia · C Confirmación · M Activar | `mercadolibre.realmode` | no probado: permiso (`mercadolibre.realmode`) |
| `mercadolibre-volver-simulacion` | Volver a simulación | configuracion | `MercadoLibre/Configuracion` | M El modo de ahora · C El motivo · M Volver | — | sin datos en el paso 2: el canal está en simulación: «El motivo» y «Volver a simulación» solo están en modo real |

### Configuración

| Clave | Título | Guía | Empieza en | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `configuracion-agregar-medio` | Agregar un medio de pago | medios-pago | `ConfiguracionPago/MediosPago` | T Agregar medio · C Qué medio · C Nombre · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-editar-medio` | Cambiar un medio de pago | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · T Editar medio · C Los datos · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-eliminar-medio` | Eliminar un medio de pago | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · T Editar medio · M Eliminar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-agregar-tarjeta` | Agregar una tarjeta | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · T Agregar tarjeta · C Nombre · C Observaciones · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-editar-tarjeta` | Cambiar una tarjeta | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · C La tarjeta · T Editar tarjeta · C Los datos · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-quitar-tarjeta` | Quitar una tarjeta | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · C La tarjeta · T Editar tarjeta · M Quitar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-agregar-cuotas` | Agregar cuotas | medios-pago (principal) | `ConfiguracionPago/MediosPago` | T(N) El medio · C La tarjeta · T Agregar cuotas · C Cuántas cuotas · C Qué se cobra · C? Porcentaje · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-editar-cuotas` | Cambiar unas cuotas | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · C La tarjeta · T Editar · C Qué se cobra · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-quitar-cuotas` | Quitar unas cuotas | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · C La tarjeta · T Editar · M Quitar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-volver-a-usar` | Volver a usar una tarjeta o unas cuotas | medios-pago | `ConfiguracionPago/MediosPago` | T(N) El medio · T Lo quitado · M Volver a usar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-envios` | Fijar los precios de envíos y armados | envios-armados (principal) | `ServiciosVenta/Index` | C Cada servicio · M «Guardar precios» | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-margenes` | Fijar los límites de margen | rentabilidad (principal) | `ConfiguracionRentabilidad/Index` | C Los límites · M Cómo queda · M «Guardar» | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-plan` | Agregar un plan de crédito | credito-personal (principal) | `ConfiguracionPago/CreditoPersonal` | T Agregar un plan · C Cuántas cuotas · C Recargo · C Desde cuándo · M Agregar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-recargo` | Cambiar el recargo general y los gastos | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Recargo general · C Los valores · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-limites` | Cambiar el límite de crédito por puntaje | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Límites · C Cada puntaje · M Guardar | `configuracion.update` + `clientes.managecreditlimits` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-perfil-agregar` | Agregar un perfil de cliente | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Perfiles · T Agregar un perfil · C Nombre · C Las condiciones · M Agregar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-perfil-cambiar` | Cambiar un perfil de cliente | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Perfiles · T Cambiar · C Los datos · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-referencias` | Pedir referencias del cliente | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Referencias · C Cuántas · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-colores` | Cambiar los colores de la cuota al simular | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Colores · C Los límites · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-atraso` | Cambiar el recargo por atraso | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Recargo por atraso · T Cambiar · C Los valores · C Motivo · M Guardar | `configuracion.viewpunitorio` + `configuracion.managepunitorio` | no probado: permiso (`configuracion.managepunitorio`) |
| `configuracion-credito-dolares` | Permitir créditos en dólares | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Dólares · T Permitir · C Confirmar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-dolares-plan` | Admitir dólares en un plan | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Dólares · T Admitir dólares · C Confirmar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-dolares-condiciones` | Cambiar el recargo y los gastos en dólares | credito-personal | `ConfiguracionPago/CreditoPersonal` | T Dólares · T Recargo y gastos · C Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-contrato-plantilla` | Cambiar la plantilla del contrato | contrato-credito | `ConfiguracionContratoCredito/Index` | C Quién vende · C Condiciones · C Textos · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-contrato-credito` (cambiado) | Crear una plantilla de contrato | contrato-credito (principal) | `PlantillaContratoCredito/Index` | T Nueva plantilla · C Nombre y vigencia · T Datos del vendedor · C Quién vende · T Texto del contrato · C El texto · M Crear | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-contrato-editar` | Cambiar una plantilla de contrato | contrato-credito | `PlantillaContratoCredito/Index` | T Editar · C Nombre y vigencia · T Texto del contrato · C El texto · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-contrato-activar` | Desactivar o activar una plantilla de contrato | contrato-credito | `PlantillaContratoCredito/Index` | C La plantilla · M Desactivar o activar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-contrato-aplicar` | Aplicar la plantilla al contrato impreso | contrato-credito | `PlantillaContratoCredito/Index` | C La plantilla en uso · M Aplicar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-credito-sin-confirmar` | Cancelar solas las ventas a crédito sin confirmar | credito-sin-confirmar (principal) | `ConfiguracionPago/CreditoPersonal` | T(N) La sección · M Encendido o apagado · C A los cuántos días · M Qué pasaría hoy · M Guardar | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-mora` (sin cambios) | Configurar la mora | mora (principal) | `Mora/ConfiguracionExpandida` | C Aviso antes del vencimiento · C Cuándo entra en mora · C Acuerdos de pago · C Revisión de cuotas · M Guardar | — | completo |
| `configuracion-recalcular-puntajes` | Recalcular los puntajes | recalcular-puntajes (principal) | `Mantenimiento/ScoringGlobal` | M Mirar sin guardar · M Guardar los nuevos | — | no probado: permiso (`configuracion.recalcularscoringglobal`) |
| `configuracion-datos-cliente` | Avisar cuándo revisar los datos de un cliente | datos-cliente (principal) | `ConfiguracionCliente/Index` | C El aviso · C Cada cuánto · M Cómo queda · M «Guardar» | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-prefijos` | Cambiar los prefijos de numeración | prefijos (principal) | `PrefijosNumeracion/Index` | C Las letras · M «Guardar prefijos» | `configuracion.update` | no probado: permiso (`configuracion.update`) |
| `configuracion-doc-plantilla-nueva` | Crear una plantilla de documento | documentos | `DocumentosConfig/Plantillas` | T Nueva plantilla · C Los datos · C El texto · M Así queda · M Guardar | — | completo |
| `configuracion-doc-plantilla-editar` | Cambiar el texto de un documento | documentos | `DocumentosConfig/Plantillas` | T Editar · C El texto · M Así queda · M Guardar | — | sin datos en el paso 1: no hay plantillas de documento |
| `configuracion-doc-plantilla-version` | Volver a un texto anterior | documentos | `DocumentosConfig/Plantillas` | T Editar · T Versiones · M Volver | — | sin datos en el paso 1: no hay plantillas de documento |
| `configuracion-doc-plantilla-activar` | Desactivar o activar una plantilla de documento | documentos | `DocumentosConfig/Plantillas` | T Más · M Desactivar o activar | — | sin datos en el paso 1: no hay plantillas de documento |
| `configuracion-doc-regla-nueva` | Crear una regla de documento | documentos (principal) | `DocumentosConfig/Reglas` | T Nueva regla · C Cuándo y qué · C Solo si · C Nombre · M Guardar | — | completo |
| `configuracion-doc-regla-editar` | Cambiar una regla de documento | documentos | `DocumentosConfig/Reglas` | T Editar · C Cuándo y qué · C Solo si · M Guardar | — | sin datos en el paso 1: no hay reglas |
| `configuracion-doc-regla-activar` | Desactivar o activar una regla de documento | documentos | `DocumentosConfig/Reglas` | T Más · M Desactivar o activar | — | sin datos en el paso 1: no hay reglas |
| `configuracion-doc-regla-eliminar` | Eliminar una regla de documento | documentos | `DocumentosConfig/Reglas` | T Más · M Eliminar | — | sin datos en el paso 1: no hay reglas |
| `configuracion-doc-paquete-nuevo` | Crear un paquete de documentos | documentos | `DocumentosConfig/Paquetes` | T Nuevo paquete · C Nombre · C Los documentos · M Guardar | — | completo |
| `configuracion-doc-paquete-editar` | Cambiar un paquete de documentos | documentos | `DocumentosConfig/Paquetes` | T Editar · C Los documentos · M Guardar | — | sin datos en el paso 1: no hay paquetes |
| `configuracion-doc-tipo-nuevo` | Crear un tipo de documento | documentos | `DocumentosConfig/Tipos` | T Nuevo tipo · C Los datos · M Guardar | — | completo |
| `configuracion-doc-tipo-editar` | Cambiar un tipo de documento | documentos | `DocumentosConfig/Tipos` | T Editar · C Los datos · M Guardar | — | sin datos en el paso 1: no hay tipos de documento |
| `configuracion-doc-empresa` | Cargar los datos de la empresa | documentos | `DocumentosConfig/Empresa` | C Quién vende · C Pagarés y contratos · M «Guardar datos» | — | completo |
| `configuracion-doc-variables` | Buscar un dato para los documentos | documentos | `DocumentosConfig/Variables` | C Buscar · M Los datos | — | completo |

## Filas de `cobertura.md` reescritas

Las filas de abajo reemplazan a las de las secciones 10 y 12. Las filas que juntaban funciones con botones distintos se separaron: una fila
por función.

Columna «Verificado»:

- **Sí — runner 1366:** valor nuevo, que hay que sumar a la leyenda (el ejecutor de Inventario propone el mismo valor). Quiere decir que
  se cumplieron tres condiciones:
  - **Recorrido:** el runner `e2e-ayuda/recorridos.spec.js` lo hizo de punta a punta a 1366 px en la instancia sintética `:5365`, sin
    escribir, elegir, guardar ni confirmar nada.
  - **Nombres:** los que cita el artículo los verifica `AyudaRotulosTests`.
  - **Artículo:** su texto completo no se comparó paso por paso con la pantalla.
- **Parcial — sin datos:** el runner llega hasta el paso que necesita el dato que falta.
- **P-cat — no probado: permiso:** el usuario sintético no tiene el permiso. Quedan verificados solo las anclas, los permisos y los nombres
  (`AyudaCatalogoTests` y `AyudaRotulosTests`).

### 10. Mercado Libre

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el panel y el modo: «Modo: Simulación» / «Modo: Real»; «Diagnóstico avanzado» | `MercadoLibre/Dashboard` | `mercadolibre.view` | mercadolibre-panel-modo | `mercadolibre-panel` (de tarea, 6 pasos: abre «Diagnóstico avanzado») | Sí — runner 1366 | El artículo no nombra «Diagnóstico avanzado» |
| Conectar la cuenta: «Conectar Mercado Libre» | Conexión (`MercadoLibre/Index`) | `mercadolibre.connect` | mercadolibre-conexion | `mercadolibre-conectar` (empieza en el panel y toca «Conexión»; termina en «Conectar Mercado Libre», sin tocarlo) | Sí — runner 1366 | — (U-29, aparte) |
| Probar la conexión: «Probar conexión» | Conexión | `mercadolibre.connect` | mercadolibre-conexion | `mercadolibre-probar-conexion` (hasta «Probar conexión», sin tocarlo) | Parcial — sin datos: no hay cuenta conectada | QA con una cuenta conectada (U-29, aparte) |
| Traer las publicaciones de la cuenta: «Importar publicaciones» | Conexión | `mercadolibre.sync` | mercadolibre-conexion | `mercadolibre-importar-publicaciones` (hasta «Importar publicaciones», sin tocarlo) | Parcial — sin datos: no hay cuenta conectada | QA con una cuenta conectada |
| Desconectar la cuenta: «Desconectar» | Conexión | `mercadolibre.connect` | mercadolibre-conexion | `mercadolibre-desconectar` (hasta «Desconectar», sin confirmar) | Parcial — sin datos: no hay cuenta conectada | QA con una cuenta conectada |
| Sincronizar el stock y el precio: «Previsualizar sync» → «Simular sync» o «Aplicar sync» | Publicaciones | `mercadolibre.sync` | mercadolibre-publicaciones | `mercadolibre-sincronizar` (hasta «Previsualizar sync», sin tocarlo) | Sí — QA-t4; runner 1366 | — (U-23, aparte) |
| Vincular una publicación con su producto: «Sin vincular» → el producto → «Vincular» | Publicaciones | `mercadolibre.link` | mercadolibre-publicaciones | `mercadolibre-vincular` (hasta «Vincular», sin tocarlo) | Parcial — sin datos: no hay publicaciones | QA con publicaciones |
| Crear el producto de una publicación: «Crear producto» → «Crear producto y vincular» | Publicaciones, `ListingCrearProducto` | `mercadolibre.link` | mercadolibre-publicaciones | `mercadolibre-crear-producto` (hasta «Crear producto y vincular», sin tocarlo) | Parcial — sin datos: no hay publicaciones | QA con publicaciones |
| Desvincular una publicación: «Desvincular producto» | Publicaciones | `mercadolibre.link` | mercadolibre-publicaciones | `mercadolibre-desvincular` (hasta «Desvincular producto», sin confirmar) | Parcial — sin datos: no hay publicaciones | QA con publicaciones |
| Pausar o reactivar una publicación: «Pausar publicación» / «Reactivar publicación» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | `mercadolibre-pausar` (los señala sin tocarlos) | Parcial — sin datos: no hay publicaciones | QA con publicaciones |
| Cambiar el título, el precio o el stock: pestaña «Editar» → «Guardar cambios» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | `mercadolibre-editar-publicacion` (hasta «Guardar cambios», sin tocarlo) | Parcial — sin datos: no hay publicaciones | QA con publicaciones (U-23, aparte) |
| Finalizar una publicación: «Finalizar (irreversible)» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | `mercadolibre-finalizar` (lo señala sin tocarlo) | Parcial — sin datos: no hay publicaciones | QA con publicaciones |
| Cambiar las fotos de una publicación: pestaña «Fotos» → «Aplicar fotos» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | `mercadolibre-aplicar-fotos` (hasta «Aplicar fotos», sin tocarlo) | Parcial — sin datos: no hay publicaciones | QA con publicaciones (U-23, aparte) |
| Crear un borrador: el producto → «Crear borrador» | Borradores | `mercadolibre.sync` | mercadolibre-borradores | `mercadolibre-crear-borrador` (hasta «Crear borrador», sin tocarlo) | Sí — runner 1366 | — |
| Completar y validar un borrador: «Guardar borrador», «Validar», «Simular publicación» | `Borrador` | `mercadolibre.sync` | mercadolibre-borradores | `mercadolibre-preparar-borrador` (los señala sin tocarlos) | Parcial — sin datos: no hay borradores | QA con un borrador |
| Descartar un borrador: «Descartar» | `Borrador` | `mercadolibre.sync` | mercadolibre-borradores | `mercadolibre-descartar-borrador` (hasta «Descartar», sin confirmar) | Parcial — sin datos: no hay borradores | QA con un borrador |
| Traer las órdenes recientes: «Importar recientes» | Órdenes | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-importar-ordenes` (hasta «Importar recientes», sin tocarlo) | Sí — runner 1366 | — (U-29, aparte) |
| Crear la venta de una orden: «Crear venta» (descuenta stock) | `Orden` | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-a-venta` (termina en «Crear venta», sin tocarlo) | Parcial — QA-t4 y runner 1366: hasta «Pendientes»; la base de prueba no tiene órdenes | QA del recorrido con una orden pendiente |
| Ignorar una orden: «Ignorar» | `Orden` | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-ignorar` (hasta «Ignorar», sin confirmar) | Parcial — sin datos: no hay órdenes | QA con una orden pendiente |
| Actualizar el envío de una orden: «Actualizar envío» | `Orden` | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-envio` (hasta «Actualizar envío», sin tocarlo) | Parcial — sin datos: no hay órdenes | QA con una orden |
| Registrar en caja lo acreditado: «Neto real acreditado» → «Registrar en caja» | `Orden` | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-registrar-caja` (hasta «Registrar en caja», sin tocarlo) | Parcial — sin datos: no hay órdenes | QA con una orden con venta |
| Resolver una devolución: «Decisión de devolución» → «Resolver» | `Orden` | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-devolucion` (hasta «Resolver», sin tocarlo) | Parcial — sin datos: no hay órdenes | QA con una devolución |
| Responder una pregunta: «Responder» → «Responder en ML» o «Simular respuesta» | Atención (`Preguntas`, `Pregunta`) | `mercadolibre.orders` | mercadolibre-atencion | `mercadolibre-responder-pregunta` (hasta el envío, sin tocarlo) | Parcial — sin datos: no hay preguntas | QA con una pregunta pendiente |
| Responder un mensaje: «Ver conversación en la orden» → «Responder en ML» o «Simular respuesta» | Atención (`Mensajes`, `Orden`) | `mercadolibre.orders` | mercadolibre-atencion | `mercadolibre-responder-mensaje` (hasta el envío, sin tocarlo) | Parcial — sin datos: no hay mensajes | QA con un mensaje |
| Simular un aumento de precios: «Nuevo lote» → «Simular lote» | Aumentos | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-simular-aumento` (termina en «Simular lote», sin tocarlo) | Sí — QA-t4; runner 1366 | — |
| Aplicar un lote: «Aplicar» | `Aumento` | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-aumento-aplicar` (hasta «Aplicar», sin tocarlo) | Parcial — sin datos: no hay lotes | QA con un lote simulado |
| Cancelar un lote: «Cancelar» | `Aumento` | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-aumento-cancelar` (hasta «Cancelar», sin confirmar) | Parcial — sin datos: no hay lotes | QA con un lote simulado |
| Revertir un lote aplicado: «Motivo del rollback» → «Revertir» | `Aumento` | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-aumento-revertir` (hasta «Revertir», sin tocarlo) | Parcial — sin datos: no hay lotes | QA con un lote aplicado |
| Configurar el canal: «Cuenta», «Precios y stock», «Automatización» → «Guardar configuración» | Configuración | `mercadolibre.config` | mercadolibre-configuracion | `mercadolibre-guardar-configuracion` (hasta «Guardar configuración», sin tocarlo) | Sí — runner 1366 | — (U-23, aparte) |
| Importar el catálogo de categorías: «Importar catálogo» | Configuración | `mercadolibre.config` | mercadolibre-configuracion | `mercadolibre-importar-catalogo` (hasta «Importar catálogo», sin tocarlo) | Sí — runner 1366 | — |
| Pasar a modo real: «Revisar y pasar a modo real» → «Activar modo real» | Configuración, `ModoReal` | `mercadolibre.realmode` | mercadolibre-configuracion | `mercadolibre-activar-modo-real` (hasta «Activar modo real», sin tocarlo) | P-cat — no probado: permiso `mercadolibre.realmode` | Runner con un usuario con `mercadolibre.realmode` |
| Volver a simulación: el motivo → «Volver a simulación» | Configuración (solo en modo real) | `mercadolibre.realmode` o `config` | mercadolibre-configuracion | `mercadolibre-volver-simulacion` (hasta «Volver a simulación», sin confirmar) | Parcial — sin datos: el canal está en simulación | QA en modo real |

### 12. Configuración

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Agregar un medio de pago: «Agregar medio» → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-agregar-medio` (hasta «Guardar», sin tocarlo) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar un medio de pago: «Editar medio» → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-editar-medio` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Eliminar un medio de pago: «Editar medio» → «Eliminar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago (aviso «Eliminar») | `configuracion-eliminar-medio` (hasta «Eliminar», sin confirmar) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Agregar una tarjeta: «Agregar tarjeta» → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-agregar-tarjeta` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar una tarjeta: «Editar tarjeta» → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-editar-tarjeta` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` y una tarjeta |
| Quitar una tarjeta: «Editar tarjeta» → «Quitar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-quitar-tarjeta` (hasta «Quitar», sin confirmar) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` y una tarjeta |
| Agregar cuotas: «Agregar cuotas» («Cantidad de cuotas», «¿Qué se cobra?», «Porcentaje») → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-agregar-cuotas` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar unas cuotas: «Editar» → «Guardar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-editar-cuotas` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Quitar unas cuotas: «Editar» → «Quitar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-quitar-cuotas` (hasta «Quitar», sin confirmar) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Volver a usar una tarjeta o unas cuotas: «Quitado» → «Volver a usar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago | `configuracion-volver-a-usar` (hasta «Volver a usar», sin tocarlo) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` y algo quitado |
| Fijar los precios de envíos y armados: «Precio al cliente», «Costo», «Se ofrece» → «Guardar precios» | `ServiciosVenta` | `configuracion.update` | configuracion-envios-armados | `configuracion-envios` (hasta «Guardar precios») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` (U-30, aparte) |
| Fijar los márgenes de rentabilidad: «Margen bajo: menos de», «Margen alto: desde» → «Guardar» | `ConfiguracionRentabilidad` | `configuracion.update` | configuracion-rentabilidad | `configuracion-margenes` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Agregar un plan de crédito: «Agregar un plan» → «Agregar el plan» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-plan` (hasta «Agregar el plan»; acompaña dentro del `<dialog>`) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar el recargo general y los gastos: «Recargo general y gastos» → «Guardar cambios» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-recargo` (hasta «Guardar cambios») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar el límite de crédito por puntaje: «Límite de crédito por puntaje» → «Guardar cambios» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` + `clientes.managecreditlimits` | configuracion-credito-personal | `configuracion-credito-limites` (hasta «Guardar cambios») | P-cat — no probado: permiso `configuracion.update` | Runner con los dos permisos |
| Agregar un perfil de cliente: «Perfiles de clientes» → «Agregar un perfil» → «Agregar el perfil» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-perfil-agregar` (hasta «Agregar el perfil») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar un perfil de cliente: «Perfiles de clientes» → «Cambiar» → «Guardar el perfil» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-perfil-cambiar` (hasta «Guardar el perfil») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` y un perfil (la base no tiene) |
| Pedir referencias del cliente: «Referencias del cliente» → «Guardar cambios» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-referencias` (hasta «Guardar cambios») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar los colores de la cuota al simular: «Colores de la cuota al simular» → «Guardar cambios» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-colores` (hasta «Guardar cambios») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar el recargo por atraso: «Recargo por atraso» → «Cambiar» → «Guardar el recargo» | `ConfiguracionPago/CreditoPersonal` | `configuracion.viewpunitorio` + `managepunitorio` | configuracion-credito-personal | `configuracion-credito-atraso` (hasta «Guardar el recargo») | P-cat — no probado: permiso `configuracion.managepunitorio` | Runner con `configuracion.managepunitorio` |
| Permitir créditos en dólares: «Créditos en dólares» → «Permitir» / «Dejar de otorgar» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-dolares` (hasta confirmar, sin tocarlo) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Admitir dólares en un plan: «Admitir dólares» / «Dejar solo en pesos» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-dolares-plan` (hasta confirmar, sin tocarlo) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar el recargo y los gastos en dólares: «Cambiar recargo y gastos» → «Guardar» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update` | configuracion-credito-personal | `configuracion-credito-dolares-condiciones` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar la plantilla del contrato: «Plantilla del contrato» → «Guardar plantilla» | `ConfiguracionContratoCredito` | `configuracion.update` | configuracion-contrato-credito | `configuracion-contrato-plantilla` (hasta «Guardar plantilla») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Crear una plantilla de contrato: «Todas las plantillas» → «Nueva plantilla» (General, Vendedor, Contrato, Pagaré) → «Crear plantilla» | `PlantillaContratoCredito/Index`, `Create` | `configuracion.update` | configuracion-contrato-credito | `configuracion-contrato-credito` (de tarea, 7 pasos; termina antes de «Crear plantilla») | Sí — QA-t4 | — |
| Cambiar una plantilla de contrato: «Editar» → «Guardar cambios» | `PlantillaContratoCredito/Index`, `Edit` | `configuracion.update` | configuracion-contrato-credito | `configuracion-contrato-editar` (hasta «Guardar cambios») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Desactivar o activar una plantilla de contrato: «Desactivar» / «Activar» | `PlantillaContratoCredito/Index` | `configuracion.update` | configuracion-contrato-credito | `configuracion-contrato-activar` (sin confirmar) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Aplicar la plantilla al contrato impreso: «Aplicar al impreso» | `PlantillaContratoCredito/Index` | `configuracion.update` | configuracion-contrato-credito | `configuracion-contrato-aplicar` (sin confirmar) | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` y una plantilla que el impreso no use |
| Configurar el vencimiento de las ventas a crédito sin confirmar: «Cancelar a los» → «Guardar»; «Qué pasaría hoy» | `VencimientoCreditos` | `configuracion.update` | configuracion-credito-sin-confirmar (hacer-una-venta sigue diciendo dónde se fija) | `configuracion-credito-sin-confirmar` (empieza en «Crédito personal» y toca la sub-pestaña; hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Configurar la mora: «Plazos» y «Revisión de cuotas» → «Guardar cambios» | `Mora/ConfiguracionExpandida` | `mora.config` + `cobranzas.viewarrears` | configuracion-mora | `configuracion-mora` (de tarea, 5 pasos; termina antes de «Guardar cambios») | Sí — QA-t4; runner 1366 | — (U-30, aparte) |
| Recalcular los puntajes: «Ver qué cambiaría» → «Aplicar» | `Mantenimiento/ScoringGlobal` | `configuracion.recalcularscoringglobal` | configuracion-recalcular-puntajes | `configuracion-recalcular-puntajes` (de pantalla: los dos botones envían un formulario) | P-cat — no probado: permiso `configuracion.recalcularscoringglobal` | Runner con ese permiso |
| Fijar cada cuánto se avisa revisar los datos del cliente: «Avisar cada», «Guardar» | `ConfiguracionCliente` | `configuracion.update` | configuracion-datos-cliente | `configuracion-datos-cliente` (hasta «Guardar») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update` |
| Cambiar los prefijos de numeración: «Volver al original», «Guardar prefijos» | `PrefijosNumeracion` | `configuracion.update` | configuracion-prefijos | `configuracion-prefijos` (hasta «Guardar prefijos») | P-cat — no probado: permiso `configuracion.update` | Runner con `configuracion.update`. Confirmar qué pasa con el contador al cambiar un prefijo: el artículo dice solo lo de la pantalla («Los ya emitidos no cambian») |
| Crear una plantilla de documento: «Nueva plantilla» → «Guardar plantilla» | `DocumentosConfig/Plantillas`, `PlantillaEdit` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-plantilla-nueva` (hasta «Guardar plantilla») | Sí — runner 1366 | — |
| Cambiar el texto de un documento: «Editar» → «Guardar plantilla» | `DocumentosConfig/PlantillaEdit` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-plantilla-editar` (hasta «Guardar plantilla») | Parcial — sin datos: no hay plantillas | QA con una plantilla |
| Volver a un texto anterior: «Versiones anteriores» → «Volver a este texto» | `DocumentosConfig/PlantillaEdit` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-plantilla-version` (sin confirmar) | Parcial — sin datos: no hay plantillas | QA con una plantilla con versiones |
| Desactivar o activar una plantilla de documento: «Más» › «Desactivar» / «Activar» | `DocumentosConfig/Plantillas` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-plantilla-activar` (sin confirmar) | Parcial — sin datos: no hay plantillas | QA con una plantilla |
| Crear una regla de documento: «Nueva regla» → «Guardar regla» | `DocumentosConfig/Reglas`, `ReglaEdit` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-regla-nueva` (hasta «Guardar regla»; el ancla está en el botón común de `_Encabezado.cshtml`) | Sí — runner 1366 | — |
| Cambiar una regla de documento: «Editar» → «Guardar regla» | `DocumentosConfig/ReglaEdit` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-regla-editar` (hasta «Guardar regla») | Parcial — sin datos: no hay reglas | QA con una regla |
| Desactivar o activar una regla: «Más» › «Desactivar» / «Activar» | `DocumentosConfig/Reglas` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-regla-activar` (sin confirmar) | Parcial — sin datos: no hay reglas | QA con una regla |
| Eliminar una regla: «Más» › «Eliminar» | `DocumentosConfig/Reglas` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-regla-eliminar` (sin confirmar) | Parcial — sin datos: no hay reglas | QA con una regla |
| Crear un paquete de documentos: «Nuevo paquete» → «Guardar paquete» | `DocumentosConfig/Paquetes`, `PaqueteEdit` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-paquete-nuevo` (hasta «Guardar paquete») | Sí — runner 1366 | — |
| Cambiar un paquete de documentos: «Editar» → «Guardar paquete» | `DocumentosConfig/PaqueteEdit` | `documentos.managerules` | configuracion-documentos | `configuracion-doc-paquete-editar` (hasta «Guardar paquete») | Parcial — sin datos: no hay paquetes | QA con un paquete |
| Crear un tipo de documento: «Más» › «Tipos de documento» → «Nuevo tipo» → «Guardar tipo» | `DocumentosConfig/Tipos`, `TipoEdit` | `documentos.managetypes` | configuracion-documentos | `configuracion-doc-tipo-nuevo` (hasta «Guardar tipo») | Sí — runner 1366 | — |
| Cambiar un tipo de documento: «Editar» → «Guardar tipo» | `DocumentosConfig/TipoEdit` | `documentos.managetypes` | configuracion-documentos | `configuracion-doc-tipo-editar` (hasta «Guardar tipo») | Parcial — sin datos: no hay tipos | QA con un tipo |
| Cargar los datos de la empresa: «Más» › «Datos de la empresa» → «Guardar datos» | `DocumentosConfig/Empresa` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-empresa` (hasta «Guardar datos») | Sí — runner 1366 | — |
| Buscar un dato para los documentos: «Más» › «Variables» | `DocumentosConfig/Variables` | `documentos.managetemplates` | configuracion-documentos | `configuracion-doc-variables` (de tarea, 2 pasos: buscar y mirar) | Sí — runner 1366 | — |
| Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades | `CalidadDatos` (también el botón «N por completar» de `Cliente/Index`) | `calidaddatos.view` / `export` / `correct` / `revalidate` | clientes-calidad-datos (módulo Clientes) | No requiere: afecta a muchos registros a la vez (sin cambios: la guía y la pantalla son de Clientes) | P-cat | — |

### Resumen por módulo

Las filas 10 y 12 reemplazan a las actuales. La fila Total la recalcula el coordinador con las demás tandas.

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 10. Mercado Libre | 32 | 32 | 0 | 0 | 0 | 32 | 0 | 0 | 8 | 25 |
| 12. Configuración | 48 | 48 | 0 | 0 | 1 | 46 | 0 | 1 | 8 | 39 |

**Cómo se contó:**

- «Verificadas («Sí»)» cuenta las filas cuyo «Verificado» empieza con «Sí».
- «Con pendiente» no cuenta «—» ni «— (U-nn, aparte)».
- La fila de calidad de datos queda en «No requiere recorrido», como estaba. Se revisa con la tanda de Clientes.

## Problemas de usabilidad nuevos

Ninguno en las pantallas.

## Para el coordinador

- **Guía del panel de Mercado Libre.** `Views/Ayuda/Guias/MercadoLibre/_PanelYModo.cshtml` no nombra «Diagnóstico avanzado»
  (`Views/MercadoLibre1/Dashboard.cshtml:189`), y el recorrido `mercadolibre-panel` lo abre.
- **Ventas a crédito sin confirmar.** `Controllers/VencimientoCreditosController.cs:36` declara `Index(CancellationToken cancellationToken)`
  sin valor por defecto. `CadaRecorrido_EmpiezaEnUnaPantallaQueSeAbreSinId` no lo acepta como pantalla de inicio, aunque ASP.NET lo llena
  solo.
  - **Arreglo posible**, fuera de esta tanda: `CancellationToken cancellationToken = default`, o que la prueba ignore `CancellationToken`.
  - **Mientras tanto,** el recorrido empieza en «Crédito personal».
- **Runner: el clic en el centro.** Pasa lo mismo que con la falla 1 del runner, que ya informó el ejecutor de Inventario
  (`recorridos-inventario-moneda-notas.md`, «Runner»).
  - **Qué hace el runner:** lee el texto de relleno «Popover description is here» y toca el centro de lo señalado.
  - **Dónde pegó en esta tanda:** con la barra `#tabs` de Mercado Libre, el clic caía en «Aumentos». Se arregló con el ancla en la
    pestaña.
  - **Dónde queda:** dos pasos siguen señalando una lista, y no se pudieron probar por permiso.
    - `ElegirMedio` y `ElegirMedioConTarjetas` (`Helpers/Ayuda/Modulos/AyudaConfiguracion.cs:77-80`) señalan la lista de medios. Los usan
      9 recorridos.
    - `configuracion-credito-sin-confirmar` (`AyudaConfiguracion.cs:391`) señala las sub-pestañas `modulo-vistas`.
  - **Para las personas** funciona: el globo dice qué tocar («Tarjeta de crédito», «Ventas a crédito sin confirmar»).
  - **Para el runner** hace falta su arreglo. Si no, toca el medio o la sub-pestaña que quede en el centro.

## Lo que no se pudo verificar

- **Recorridos que no se le ofrecen al administrador sintético:** 33. Las anclas, los permisos y los nombres de todos ellos los verifican
  `AyudaCatalogoTests` y `AyudaRotulosTests`. Para el runner hace falta un usuario con esos permisos, o darlos un rato a `administrador`
  como en QA-t4. Esta tanda no cambió ningún permiso.

  | Permiso que falta | Recorridos |
  |---|---|
  | `configuracion.update` | los 10 de medios de pago, `configuracion-envios`, `configuracion-margenes`, los 10 de crédito personal salvo el recargo por atraso, los 5 de contrato (también `configuracion-contrato-credito`, que ya pasó la QA-t4), `configuracion-credito-sin-confirmar`, `configuracion-datos-cliente` y `configuracion-prefijos` |
  | `configuracion.managepunitorio` | `configuracion-credito-atraso` |
  | `configuracion.recalcularscoringglobal` | `configuracion-recalcular-puntajes` |
  | `mercadolibre.realmode` | `mercadolibre-activar-modo-real` |

- **Recorridos que llegan hasta el dato que falta:** 30 de esta tanda, y además `mercadolibre-orden-a-venta`, que ya estaba. La base no
  tiene cuenta de Mercado Libre, publicaciones, borradores, órdenes, preguntas, mensajes, lotes, ni plantillas, reglas, paquetes y tipos de
  documento. El canal está en simulación. No se crearon datos por la interfaz.
- **Anchos y lector de pantalla:** solo se probó a 1366, sin 390 y sin lector de pantalla.
- **Pruebas e2e que abren estas pantallas,** sin correr: `e2e/cliente-referencias-credito.spec.js`, `e2e/configuracion-punitorio.spec.js`,
  `e2e-js/configuracion-ui4.spec.js`, `e2e-js/contratos-ui.spec.js`, `e2e-js/dolares-ui2.spec.js`, `e2e-js/glob03b-cotizacion-ml.spec.js`,
  `e2e-js/mercadolibre-modo-real.spec.js`, `e2e-js/mora-confirmaciones.spec.js` y `e2e-js/pestanas-teclado.spec.js`.

## Runner

- **Primera pasada,** con los 33 recorridos de Mercado Libre: los 4 de Conexión dieron `sin-globo`. El runner tocaba el centro de la barra
  `#tabs`, que es «Aumentos» (ver «Para el coordinador»). Se cambió el ancla a la pestaña «Conexión»: commit `4a6e1e4b`.
- **Pasada final,** a 1366, sobre el commit `4a6e1e4b`, con los 46 recorridos que se le ofrecen al administrador: **15 completos, 31 sin
  datos y 0 errores.** El runner salió con código 0.
  - **Los 46:** 31 de Mercado Libre (todos menos `mercadolibre-activar-modo-real`), los 14 de documentos y `configuracion-mora`.
  - **De esta tanda** (nuevos y cambiados): 13 completos y 30 sin datos.
  - **Ya estaban:** `mercadolibre-simular-aumento` y `configuracion-mora` salieron completos, y `mercadolibre-orden-a-venta` sin datos.

## Pruebas

Se corrieron en el worktree `D:\git\theburyproject1-t-rec-config`.

- **Build:** `dotnet build TheBuryProyect.csproj`, 0 errores. Queda un aviso anterior, en `Views/OrdenCompra/Create_tw.cshtml` (CS8602), que
  esta tanda no tocó.
- **Ayuda:** `AyudaCatalogoTests`, `AyudaRotulosTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`, 70 de 70. Se corrieron
  después del último cambio.
  - **En la primera pasada** falló `CadaRecorrido_EmpiezaEnUnaPantallaQueSeAbreSinId` con `configuracion-credito-sin-confirmar`. Se cambió
    la pantalla de inicio (ver arriba).
- **Clases que leen o abren las pantallas tocadas:** 860 pruebas en 45 clases. Entre ellas están `MercadoLibreVistasContratoTests`,
  `MediosPagoUiTests`, `CreditoPersonalConfigUiContractTests`, `DocumentosConfigUiTests`, `ContratoCreditoVisibilidadPorRolHttpTests`,
  `VencimientoCreditosHttpTests` y `AccesibilidadEstructuraContractTests`.
  - **Falló una:** `AccesibilidadEstructuraContractTests.LaBarraDeMediosDePago_NoEsUnLandmarkComplementarioDentroDeMain`. Exige el texto
    exacto `<nav class="medios__lista" aria-label="Medios de pago"`.
  - **Arreglo:** el ancla pasó después del `aria-label`. Al repetirla salió bien, junto con `MediosPagoUiTests` y las de ayuda: 96 de 96.
  - **Después del cambio de la pestaña «Conexión»:** las de ayuda, todas las `MercadoLibre*` y `MediosPagoUiTests` dieron 836 correctas,
    0 con error y 9 omitidas. Las 9 son de `MercadoLibreModoSqlServerTests`, que necesitan SQL Server y corren en el CI.
- **Arquitectura, contratos y convenciones** (`Arquitectura|Contract|Convencion`): 992 de 992.
- **`git diff --check`:** sin avisos.
