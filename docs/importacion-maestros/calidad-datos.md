# Calidad de datos: reglas, controles y planillas de corrección

Este módulo es permanente. Detecta lo que falta o está mal en clientes, proveedores, productos, categorías y marcas, venga de la importación o de un alta manual. Lo muestra, lo filtra, lo exporta y permite corregirlo con una planilla, dejando la traza de cada cambio.

## Pantalla y permisos

**Dónde está:**
- La pantalla principal es Configuración › Datos y documentos › «Calidad de datos» (`/CalidadDatos`). Tiene una pestaña por entidad, contadores y filtros por regla, gravedad, estado, activo y búsqueda. Cada registro tiene un enlace a su edición.
- Los listados de Clientes, Proveedores y Catálogo muestran un aviso cuando hay datos para completar. El aviso lleva a esos registros filtrados (`calidad=<regla>`).

**Permisos** (módulo `calidaddatos`, sembrado solo en SuperAdmin y Administrador; a otros roles se les asigna en Seguridad):

| Permiso | Qué habilita |
|---|---|
| `calidaddatos.view` | Ver la pantalla y los avisos |
| `calidaddatos.revalidate` | «Revisar todos»: vuelve a evaluar todas las reglas sobre toda la entidad. También «Actualizar la lista» de localidades |
| `calidaddatos.export` | Descargar la lista en CSV |
| `calidaddatos.correct` | Descargar la planilla de corrección, subirla, ver la vista previa, aplicarla o descartarla. También «Corregir localidades con la lista oficial» |

**Permisos que se suman a esos:**
- Cada pestaña, y su descarga, exige ver ese maestro: `clientes.view`, `proveedores.view`, `productos.view`, `categorias.view` o `marcas.view`. La lista muestra nombres, documentos y CUIT. Sin la pestaña pedida se muestra la primera que el usuario puede ver; si no puede ver ninguna, la pantalla da 403.
- Para corregir con planilla hace falta además el permiso de edición del maestro: `clientes.edit`, `proveedores.update`, `productos.update`, `categorias.update` o `marcas.update`.
- Para cambiar el costo o el precio de un producto hace falta `precios.apply`. Se controla también al aplicar.
- Una vista previa solo la ve, la aplica o la descarta quien la subió.

## Reglas

El catálogo está en código (`Services/CalidadDatos/CatalogoReglasCalidad.cs`). Los códigos son estables. La evaluación (`EvaluadorCalidad`) reutiliza los validadores del ERP: tipos de documento, CUIL/CUIT, teléfono, código postal y posible duplicado de persona. Las reglas «de origen» leen el registro de origen de lo importado.

**Gravedades:**
- **Bloqueante:** impide una operación.
- **Pendiente:** falta un dato.
- **Advertencia:** el dato parece incorrecto.
- **Informativa:** solo para revisar.

Los teléfonos del cliente (principal y alternativo) se revisan cada uno por separado, con el código de área en su propio campo
(desde el 2026-12-28). Un teléfono con el área y el número vacíos solo da `CLI-TEL-FALTANTE` si es el principal. `CLI-TEL-INVALIDO`
se retiró: lo reemplazan las reglas por campo, y las que quedaban abiertas se resuelven en la próxima revisión.

| Código | Entidad | Gravedad | Qué detecta | Qué impide |
|---|---|---|---|---|
| `CLI-DOM-PROVISIONAL` | Cliente | Bloqueante | Domicilio «SIN DOMICILIO» | Facturación, contrato, pagaré y envío |
| `CLI-IVA-PENDIENTE` | Cliente | Bloqueante | Condición frente al IVA pendiente de determinar | Facturación |
| `CLI-LOC-FALTANTE` | Cliente | Pendiente | Falta la localidad | — |
| `CLI-TEL-FALTANTE` | Cliente | Pendiente | Falta el teléfono | — |
| `CLI-TEL-AREA-PROVISIONAL` | Cliente | Pendiente | Código de área 000, o sin código de área y el número empieza con 000 (formato de antes de separar el área) | Mensajería |
| `CLI-TEL-AREA-FALTANTE` | Cliente | Pendiente | Hay número y falta el código de área | — |
| `CLI-TEL-NUMERO-FALTANTE` | Cliente | Pendiente | Hay código de área y falta el número | — |
| `CLI-PROV-DESCONOCIDA` | Cliente | Advertencia | Provincia que no es una de las 24 oficiales ni un nombre equivalente («CABA», «Capital Federal», «Bs As», «Tierra del Fuego») | — |
| `CLI-LOC-ESCRITURA` | Cliente | Informativa | La localidad está en la lista oficial, pero escrita distinto: mayúsculas, tildes o una abreviatura («GRAL», «PTE»). Solo con la lista descargada | — |
| `CLI-LOC-NO-OFICIAL` | Cliente | Advertencia | La localidad no figura así en la lista oficial: es un partido («Monte»), está en otra provincia, no aparece o coincide con más de una. Solo con la lista descargada para esa provincia | — |
| `CLI-CP-INVALIDO` | Cliente | Advertencia | Código postal con formato inválido | — |
| `CLI-TEL-AREA-CARACTERES` | Cliente | Advertencia | El código de área tiene algo que no es un número | — |
| `CLI-TEL-AREA-LONGITUD` | Cliente | Advertencia | El código de área no tiene entre 2 y 4 números | — |
| `CLI-TEL-CARACTERES` | Cliente | Advertencia | El teléfono tiene algo que no es número, espacio ni guion | — |
| `CLI-TEL-SEPARADORES` | Cliente | Informativa | El teléfono tiene espacios o guiones guardados | — |
| `CLI-TEL-LONGITUD` | Cliente | Advertencia | Sin espacios ni guiones, el teléfono no tiene entre 6 y 10 números (va sin el código de área) | — |
| `CLI-EMAIL-INVALIDO` | Cliente | Advertencia | Email con formato inválido | — |
| `CLI-DOC-INVALIDO` | Cliente | Advertencia | Número que no cumple el formato de su tipo de documento | — |
| `CLI-DOC-POSIBLE-DUPLICADO` | Cliente | Advertencia | Otro cliente con el mismo número de persona | — |
| `CLI-CUIL-INVALIDO` | Cliente | Advertencia | CUIL/CUIT con dígito verificador o prefijo inválido | — |
| `PRV-CUIT-PROVISIONAL` | Proveedor | Pendiente | CUIT provisional 00000000000 | Operaciones que exijan un CUIT fiscal (hoy no hay) |
| `PRV-DIR-FALTANTE` | Proveedor | Pendiente | Falta la dirección | — |
| `PRV-TEL-AREA-PROVISIONAL` | Proveedor | Pendiente | Teléfono con código de área 000 | Mensajería |
| `PRV-CUIT-INVALIDO` | Proveedor | Advertencia | CUIT con dígito verificador inválido | — |
| `PRV-RAZON-INVALIDA` | Proveedor | Advertencia | Razón social con 5 o más dígitos seguidos (parece un teléfono o documento) | — |
| `PRV-POSIBLE-DUPLICADO` | Proveedor | Advertencia | Otro proveedor con la misma razón social (sin tildes, mayúsculas ni espacios de más) cuando alguno de los dos tiene el CUIT provisional. Con CUIT reales distintos no se marca: pueden ser sucursales con CUIT propio | — (el proveedor se guarda igual: solo el mismo CUIT real se rechaza) |
| `PRV-TEL-INVALIDO` | Proveedor | Advertencia | Teléfono con formato inválido | — |
| `PRV-EMAIL-INVALIDO` | Proveedor | Advertencia | Email con formato inválido | — |
| `PRD-COSTO-PENDIENTE` | Producto | Pendiente | Sin costo: no entra en márgenes ni en rentabilidad (ver «Costo sin cargar» abajo) | — (no bloquea la venta, por decisión del propietario) |
| `PRD-PRECIO-FALTANTE` | Producto | Pendiente | Sin precio de venta | — |
| `PRD-SUBCAT-FALTANTE` | Producto | Pendiente | El subrubro de origen no existía (de origen) | — |
| `PRD-PRECIO-DESACTUALIZADO` | Producto | Advertencia | El precio importado no se actualizaba desde antes de 2025 (de origen) | — |
| `PRD-PRECIO-ANOMALO-ORIGEN` | Producto | Advertencia | Precio anómalo en el origen: contado mayor que lista, menor que el costo o irrisorio (de origen) | — |
| `PRD-CODBARRAS-INVALIDO` | Producto | Advertencia | Código de barras que no es un EAN/UPC válido | — |
| `PRD-CODBARRAS-DUPLICADO` | Producto | Advertencia | Otro producto con el mismo código de barras | — |
| `PRD-NOMBRE-REPETIDO` | Producto | Informativa | Otro producto con el mismo nombre | — |
| `CAT-NOMBRE-DUPLICADO` | Categoría | Advertencia | Otra categoría con el mismo padre y el mismo nombre | — |
| `CAT-PADRE-INACTIVO` | Categoría | Advertencia | Categoría activa con el padre inactivo | — |
| `MAR-NOMBRE-DUPLICADO` | Marca | Advertencia | Otra marca con el mismo padre y el mismo nombre | — |

**Costo del sistema anterior (DEC-02, aprobado el 2026-12-24).** El propietario aprobó tomar el último precio de compra del sistema
anterior (`PREC05`) tal cual como costo con IVA («Compra con IVA»), sin sumar ni restar IVA. El paquete lo trae en
`costo_compra_con_iva`; solo queda «Sin costo» el producto que no tiene ese dato. En la base de revisión se cargó con la planilla de
productos (lote 6: 1863 productos, sin errores).

**Costo sin cargar (DEC-02: un costo desconocido nunca se trata como cero).** El costo 0 significa «Sin costo», la convención que el ERP ya usaba en reportes, catálogo, valoración y kardex. Además:
- El modal de edición del producto deja vacíos la ganancia y el margen («Sin costo») en vez de mostrar el precio entero como ganancia. Al cargar el costo después, el precio de venta no cambia: se calcula la ganancia.
- En las alertas de stock (Productos críticos y Estadísticas), el «Valor en riesgo» dice cuántos productos sin costo quedan fuera, y cada fila muestra «Sin costo».
- Listas de precios y «Fijar precio», historial de precios, ficha del proveedor y precios en dólares muestran «Sin costo», y el margen calculado sin costo se ve «—». El Excel del historial de precios dice «Sin costo registrado» y deja el margen vacío; el de valoración deja vacío el «Costo de ficha».
- Un lote de precios muestra «—» en el margen. Un «% sobre el costo» de un producto sin costo da cero: la simulación y el rechazo al aplicar dicen que falta el costo, en vez de «corregí el porcentaje».
- Fuera de esta tanda: la publicación de Mercado Libre (`MercadoLibre1/Listing`) sigue estimando la ganancia con el costo en 0. No tiene que ver con la importación; queda pendiente.

**Cómo se mantienen al día las inconsistencias:**
- Se detectan al guardar por cualquier camino: formularios, «Completar datos», lotes de precios, la planilla de corrección o «Importar planilla» («Importar / Exportar» de cada listado).
- «Revisar todos» las vuelve a evaluar a pedido. No hay un proceso periódico.
- Al corregir el dato, la inconsistencia queda Resuelta. Si aparece un problema nuevo, se abre otra.
- Una regla «de origen» se resuelve cuando se corrige el campo. Por ejemplo, `PRD-PRECIO-DESACTUALIZADO` se resuelve con un precio nuevo cargado en el ERP.

**Lo que este módulo no hace:**
- No cambia el estado comercial: inactivo no es una inconsistencia, y corregir nunca reactiva.
- No hay «marcar como resuelta» a mano.

## Controles en el servidor

Evalúan el registro mismo, no la tabla de inconsistencias. Valen igual por la pantalla, por la API o por cualquier otro camino. Las operaciones ya existentes siguen: cobros de cuotas, pagos, consultas, reimpresiones y devoluciones.

| Situación | Qué se rechaza | Dónde |
|---|---|---|
| Cliente inactivo | Venta, cotización y crédito **nuevos**. También pasar una venta existente a ese cliente al editarla, y convertir en venta la cotización de un cliente que quedó inactivo | `RestriccionesOperativas.ExigirClienteActivoAsync`, en `VentaService` (alta y edición), `CotizacionService` y `CotizacionConversionService` |
| Producto inactivo | Venta y cotización nuevas con ese producto. También agregarlo a una venta existente al editarla (lo que la venta ya tenía se conserva) | `RestriccionesOperativas.ExigirProductosActivosAsync` |
| Proveedor inactivo (pedido del propietario, 2026-12-24) | Orden de compra y reclamo al proveedor **nuevos**, y pasar una orden existente a ese proveedor. La orden que ya era suya se sigue editando, y comprobantes y pagos siguen, para registrar la factura de una compra vieja y pagar lo pendiente | `RestriccionesOperativas.ExigirProveedorActivoAsync`, en `OrdenCompraService` (alta y cambio de proveedor) y `DevolucionService.CrearRMAAsync` |
| Domicilio «SIN DOMICILIO» | Factura (comprobante fiscal), contrato y pagaré, envío | `ExigirDatosParaFacturarAsync` en la facturación de `VentaService`; `MotivoDomicilioProvisional` en `ContratoVentaCreditoService`; `[DomicilioReal]` en `VentaEnvioViewModel` |
| Condición frente al IVA pendiente | Factura | `ExigirDatosParaFacturarAsync` |
| CUIT provisional del proveedor | Nada: no cuenta para la unicidad y se muestra «CUIT pendiente» | `ProveedorService`, `ValoresProvisionales` |

El mensaje dice qué dato completar. Confirmar, facturar o cobrar una venta ya iniciada no se bloquea porque el cliente o un producto hayan quedado inactivos después.

Los listados de clientes y de proveedores muestran por defecto solo los activos, con el filtro «Estado» (Activos, Inactivos, Todos). Si la búsqueda solo encuentra inactivos, el listado vacío lo dice y ofrece verlos (`EstadoActividadListado`). Calidad de datos sigue mostrando activos e inactivos.

## Lista oficial de localidades (Q-44)

Las provincias y localidades salen de la API Georef del Estado (`https://apis.datos.gob.ar/georef/api/`, datos del INDEC) y se guardan en la base: `ProvinciasOficiales` (las 24, sembradas con la migración: no hace falta Internet), `LocalidadesOficiales` (unas 4.000, se descargan) y `CatalogoGeograficoEstado`.

**Descarga:**
- Automática: la tarea de fondo revisa cada hora y descarga si nunca se bajó (con un intento por hora como mucho) o si la última es de hace más de 30 días. Después de un error espera 6 horas.
- A mano: «Actualizar la lista», en la solapa Clientes de Calidad de datos (`calidaddatos.revalidate`). Al lado se ve cuántas hay y de qué fecha, o el último error.
- Una respuesta incompleta (menos de 20 provincias o de 3.000 localidades, o filas sin datos) se rechaza y se conserva la lista anterior. Una lista igual no se reescribe.
- El navegador nunca habla con Georef: busca en el ERP (`GET /api/localidades/buscar`, con sesión).

**Sin Internet** las localidades no bajan. Las provincias igual están, el campo de localidad sigue siendo texto libre y las reglas `CLI-LOC-*` no opinan.

**Buscador.** Cliente (alta, edición y paneles), «Completar datos del cliente», envío de Nueva venta y del cotizador, y ciudad del proveedor sugieren la lista oficial mientras se escribe; al elegir se completa la provincia. Se puede dejar escrita otra.

**Corregir localidades con la lista oficial** (solapa Clientes; `calidaddatos.correct` y `clientes.edit`; con la lista descargada):
- Arma una vista previa con el mismo circuito que una planilla (`ImportacionLotes`, tipo Corrección, `SistemaOrigen = "localidades-oficiales"`): la aplica o la descarta solo quien la preparó, una sola vez.
- Propone solo lo seguro: la localidad escrita distinto que la oficial («SAN MIGUEL DEL MONTE» → «San Miguel del Monte»), la provincia escrita con otro nombre («CABA» → «Ciudad Autónoma de Buenos Aires») y la provincia que falta cuando la localidad está en una sola.
- Arriba muestra los cambios agrupados («Está escrito» → «Queda», con la cantidad de clientes) y cuántos quedan para revisar a mano, por motivo. Esos aparecen después de «Revisar todos» como «La localidad no figura así en la lista oficial».
- Al aplicar guarda solo la localidad y la provincia (`ClienteService.CorregirUbicacionAsync`): no cuenta como revisión de los datos del cliente, así que no reinicia su aviso de datos desactualizados. Un cliente modificado después de preparar la corrección queda como conflicto, sin cambios.

**Corrección automática** (decisión del propietario del 2026-12-28, Q-44): la misma tarea de fondo, cada hora y con la lista en la base, aplica sola los cambios seguros, sin vista previa. Son los mismos que propone el botón. Así una importación, una planilla o un dato escrito a mano quedan con el nombre oficial en la hora siguiente, en el orden que sea.
- Antes compara solo las combinaciones distintas de localidad y provincia: si no hay nada seguro para corregir, no lee cada cliente ni guarda nada.
- Queda registrada como un lote más (`SistemaOrigen = "localidades-oficiales"`, usuario «Sistema»), con el evento `calidaddatos.correct` y los cambios de cada cliente. Calidad de datos muestra «Última corrección automática: N clientes, el …».
- Lo dudoso no se toca y sigue para revisar a mano con `CLI-LOC-NO-OFICIAL`. Un cliente que cambia mientras tanto queda para la vuelta siguiente.
- Igual que el botón, no reinicia el aviso de datos desactualizados.
- `Geografia:CorreccionAutomatica = false` la apaga (por defecto está encendida); el botón sigue disponible.
- Volver atrás exige el respaldo previo: `actualizar.sh` lo hace antes de instalar.

## Descargar la lista

«Descargar la lista» (`calidaddatos.export`) baja en CSV lo que muestra el filtro aplicado: una fila por registro, con lo que falta o hay que revisar y lo que impide. Es de solo lectura y sirve para repartir el trabajo o revisarlo fuera del ERP.

## Corregir con una planilla

Hay tres pasos, en `/CalidadDatos/Corregir?Entidad=<entidad>`:
1. **Descargar la planilla** de la pestaña y el filtro aplicados.
2. **Completar** solo las columnas que se pueden cambiar.
3. **Subirla.** El ERP muestra la vista previa con lo que va a cambiar, lo que se resuelve y lo que aparece. Recién al confirmar «Aplicar» se guarda.

### Formato del archivo

La planilla de corrección usa el formato común de las planillas del ERP (el mismo motor que «Subir planilla», las de precios y la de stock: `Services/Planillas`). Lo común y cada columna de esas planillas están en [docs/planillas/diccionario-columnas.md](../planillas/diccionario-columnas.md), generado desde el código; lo propio de la corrección es esto:

| Aspecto | Regla |
|---|---|
| Codificación | UTF-8. La planilla se descarga con BOM. Si llega en otra codificación, se lee como Windows-1252: Excel en español guarda así «CSV (delimitado por comas)». En ese caso, un valor que no cambió no cuenta como cambio aunque tenga un carácter que Windows-1252 no tiene |
| Separador | `;` |
| Límites | 2 MB y 5000 filas: para más, filtrá antes de descargar |
| Encabezado | Exactamente el de la planilla descargada, en el mismo orden. Si es de otra entidad, se avisa en qué pestaña subirla |
| Columnas `Id` y «Control (no modificar)» | Identifican el registro y los valores que se descargaron. El control es una firma: Data Protection sobre la entidad, el Id y una huella de las columnas editables. Si se toca, si se cambia el Id o si la fila es de otra entidad, la fila se rechaza. Si las columnas editables cambiaron en el ERP después de descargar, la fila queda «cambió después de descargar». Un cambio en otro dato no la invalida; por ejemplo, el stock |
| Largo de una celda | Hasta 2000 caracteres. Una fila con una celda más larga queda con error y no se procesa |
| Celda vacía | Sin cambio. Para borrar un dato opcional se usa su pantalla |
| Fórmulas | Al descargar, una celda que empieza con `=`, `+`, `-`, `@`, tabulación o retorno de carro, y que no es un número, lleva un apóstrofo adelante (CWE-1236). Al subir, se quita solo ese apóstrofo |
| Importes | Con coma decimal (`1500,50`). Un importe ambiguo como `1.500` se rechaza: no se adivina si son mil quinientos o uno y medio. Tampoco se acepta notación científica |
| CUIT | Con o sin guiones |

### Columnas que se pueden cambiar

| Entidad | Columnas | Permiso del maestro |
|---|---|---|
| Cliente | Domicilio, Localidad, Provincia, Código postal, Código de área, Teléfono, Código de área alternativo, Teléfono alternativo, Email, Condición frente al IVA | `clientes.edit` |
| Proveedor | CUIT, Razón social, Teléfono, Email, Dirección, Ciudad, Provincia, Código postal, Contacto | `proveedores.update` |
| Producto | Compra con IVA, Precio de venta (los dos con `precios.apply`), Subcategoría (código), Código de barras | `productos.update` |
| Categoría | Nombre, Descripción | `categorias.update` |
| Marca | Nombre, Descripción | `marcas.update` |

Las demás columnas son de referencia: código, nombre y «Qué falta o hay que revisar». Un cambio en ellas se ignora.

«Compra con IVA» es el mismo dato que carga el formulario del producto: el costo real sin envío, percepciones ni otros costos. Al aplicar, el costo real (`PrecioCompra`) es esa compra más los gastos que ya tiene el producto, igual que en el formulario. Con el mismo tope: el costo real no puede pasar de 20.000.000.

**Lo que la planilla de corrección nunca hace:**
- tocar `Activo`, límites ni puntaje de crédito, saldos o permisos;
- crear registros;
- aceptar como corrección un valor provisional: `SIN DOMICILIO`, el CUIT 00000000000 o «pendiente de determinar».

**Teléfono del cliente:**
- el código de área se guarda tal cual: con el `000` y los ceros de adelante, sin pasarlo a número ni completarlo;
- el `000` sí se acepta en «Código de área» si estaba vacío o ya era `000` (todavía no se sabe); no reemplaza un área real;
- al número solo se le quitan los espacios y los guiones: se conserva el 15 y ningún dígito se agrega ni se quita;
- un número que empieza con `000` se rechaza: el `000` va en la columna del código de área;
- nunca se deduce el área de la localidad ni del número;
- un `0221` guardado y un `221` en la planilla (Excel quita el cero) no son un cambio;
- la misma regla puede estar en los dos teléfonos: la lista, el aviso del cliente, la lista descargada y la vista previa dicen
  «En el teléfono principal» o «En el teléfono alternativo», y la vista previa muestra como resuelto el que se corrige aunque el
  otro siga pendiente.

Esto vale solo para esta planilla de Calidad de datos, que se aplica fila por fila. «Importar planilla», en «Importar / Exportar» de cada listado (Q-43; antes «Subir planilla»), es otra: crea registros, cambia el «Estado», acepta los valores provisionales al crear y se aplica toda junta o nada ([docs/planillas/README.md](../planillas/README.md)). Lo que crea con un provisional, Calidad de datos lo marca al guardar, como cualquier otro alta.

### Vista previa, aplicación y errores

Cada valor se valida con las mismas reglas del formulario del maestro. La vista previa separa tres grupos:
- **Qué va a cambiar**, con el valor de antes y el de después, y las inconsistencias que se resuelven o aparecen.
- **Con errores**, con el motivo: firma alterada, registro que ya no existe, registro modificado después de descargar, fila repetida, el mismo CUIT en dos filas, valor inválido o sin permiso.
- **Sin cambios.**

**Aplicar:**
- Pide confirmación y se puede usar una sola vez. Un segundo intento muestra «Esta vista previa ya se aplicó o se descartó».
- Las filas con errores no se aplican: se corrigen en la planilla y se vuelve a subir.
- Cada fila se guarda con el servicio del maestro (`*Service.UpdateAsync`), el mismo de la pantalla de edición: valida, controla duplicados y deja la auditoría. Un cambio de costo o precio pasa por el historial de precios.
- Si otro usuario cambió el registro entre la vista previa y la aplicación, esa fila no se aplica («Se modificó mientras se aplicaba la planilla») y el resto sí. El resultado dice cuántas se corrigieron y cuántas no, con el motivo.

**Descartar:** cierra la vista previa sin cambiar nada.

**Traza:**
- Cada planilla queda en `ImportacionLotes` (tipo Corrección), con su detalle por fila en `ImportacionLoteItems`: acción, motivo, y valores de antes y después.
- Queda además un evento de auditoría de seguridad.
- La lista «Tus planillas anteriores» muestra el resultado de cada una.
