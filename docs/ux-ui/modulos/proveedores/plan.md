# Proveedores: plan de rediseño

> Propuesta de la reevaluación integral (METODOLOGIA.MD §1.4) del menú Proveedores, presentada al propietario el 2026-12-31. **Espera su aprobación: no se implementa nada antes.** Se apoya en el [diagnóstico](diagnostico.md): los ids P-xx son sus problemas y los S-xx, sus oportunidades de simplificación. Los ids PRV, OC, CXP, TES y TRV son las interfaces del [descubrimiento](descubrimiento.md), y lo que se vio en pantalla está en la [cobertura](cobertura.md). Los conteos de lo propuesto son **estimados**, sin maqueta navegable: se miden en la previsualización de cada tanda.

## 1. Objetivo

Que la persona que compra resuelva lo de todos los días sin cambiar de lugar ni de número:
- **saber cuánto le debe a un proveedor**, con una sola cifra;
- **pagar sin pagar de más**, usando primero lo que está a favor;
- armar una orden sin perderla;
- recibir la mercadería sin que los números cambien solos;
- cargar la factura con los importes de la orden a la vista.

**Principios:**
1. **Ningún cálculo cambia.** No cambian los importes, saldos, stock, IVA, la numeración ni los permisos. Lo que cambia una regla va como decisión tuya (§2): las del bloque A antes de empezar, las del bloque B en tandas propias.
   - El rediseño sí agrega lecturas, dos POST nuevos (asociar un producto al proveedor, y activarlo o desactivarlo) y algunos contratos: la vuelta al lugar, la respuesta del alta de una cuenta de pago y las redirecciones de lo que se retira.
   - Todo eso está en §5.1, cada uno con su tanda y su prueba.
2. **Se respeta lo que ya decidiste** (§2.1). Donde propongo otra cosa, lo digo, con la decisión anterior y el motivo.
3. **Se reutiliza lo que ya aceptaste en Ventas, Inventario y Clientes:**
   - la escala vigente de `erp-legible` y el listado «como Inventario»;
   - `.erp-dialogo` y `.erp-menu[popover]`;
   - `erp-listado.js`, `erp-tabla-columnas.js`, `data-erp-cards` y `.erp-filtros-rapidos`;
   - `.erp-campo`, `.erp-datos`, `.erp-encabezado` y `.erp-barra-accion`;
   - `erp-sugerencias`;
   - la confirmación compartida (`data-confirm*`), `PlanillasMenu` y `CalidadDatosAviso`.
4. **Primero la acción en la pantalla donde está la persona.** Después un menú, una sección desplegable o un diálogo. Una pantalla nueva solo como último recurso: la única es «Pagos hechos», que reemplaza a Tesorería.
5. **Cada función que se mueve dice dónde queda.** Nada se retira sin tu aprobación, y la dirección vieja redirige.
6. **La orden de compra es el hilo de la compra:** pedida, mercadería, factura y pago, en una sola pantalla. **La ficha del proveedor es el lugar de trabajo**, con lo que se debe y lo pendiente a la vista.

**Resultado estimado.** Lo de hoy se midió en el navegador, salvo donde se aclara; lo propuesto es estimado.

| Medida | Hoy | Propuesto |
|---|---|---|
| Pestañas del módulo | 4 | 3, con A-1 |
| Pantallas completas distintas | 25 | 18, con A-1 |
| Nombres para la deuda | 5 | 2, más «A favor» |
| Pantallas solo para elegir el proveedor | 3 | 0, con A-1 |
| Desplegables nativos de proveedor sin búsqueda | 7 | 0 |
| Usar un adelanto y pagar la diferencia | 10 clics y 6 pantallas medidos, más 3 clics estimados para volver a pagar | 5 clics y 4 pantallas |
| Pagar con una cuenta de pago todavía no creada | 11 clics, 9 pantallas y lo escrito perdido | 5 clics, 2 pantallas y un diálogo |
| Orden con un producto no asociado | 12 clics, 5 pantallas y la orden perdida | 7 clics y 3 pantallas, sin perder nada |
| Ciclo completo de una compra | unos 18 clics y 10 campos: compuesto, con 8 de sus partes derivadas o estimadas | 15 clics y 5 campos |

## 2. Decisiones del propietario (cada una con mi recomendación)

Cada decisión dice la situación, el problema, lo que recomiendo y la consecuencia. Lo que no aparece acá no cambia ninguna regla y lo decido yo, con lo que figura en el diagnóstico (§4) y en este plan.

### 2.1 Lo que ya decidiste y se respeta

**No se vuelve a preguntar.** Las decisiones D1 a D11 y la Q-42 son del 25/12 (`docs/cierre-final/decisiones-cierre-integral.md`, Q-41 y Q-42); las demás llevan su fecha.

| Decisión | Qué dice | Cómo queda en este plan |
|---|---|---|
| D1 A, y O-1 (18/12) | Sin alta de cheques emitidos; el selector de cheque, solo con medio Cheque; sin funcionalidad nueva de cheques | Igual. B-6 solo propone cerrar los cheques heredados que hoy bloquean |
| D2 B | El total de órdenes, sin las canceladas | Se conserva en la ficha del proveedor |
| D3 C | La orden se crea en Borrador o Enviada; el servidor rechaza Confirmada, porque «salteaba el circuito» | Igual al crear. A-2 propone recibir desde Enviada, que toca el mismo principio |
| D4 A | Eliminar una orden conserva su página | **Se conserva la página** (OC-20), con la escala y los textos nuevos. No pasa a diálogo |
| D5 A | Los estados solo avanzan | Igual. S-06 solo cambia rótulos y el lugar de las acciones |
| D6 A | «Cancelar orden» a la vista; «Eliminar» solo en Borrador, dentro de «Más» | **Hoy no se cumple:** «Cancelar orden» está dentro de «Más» en la ficha y en la fila. La ficha de la orden lo pone como botón secundario a la vista (tanda 4). En la fila sigue en «Más», para no sumar un botón rojo en cada renglón |
| D7 A, y tu regla del 20/12 | El costo de compra, solo con `productos.update`, como en el Catálogo (Catálogo A-3) | Se respeta en la ficha del proveedor. En las órdenes hoy no se cumple: es la decisión A-4 |
| D8 A | 25 órdenes por página | Igual |
| D9 A | El total del comprobante es Neto + IVA | Igual. Las percepciones quedan en B-8, sin cambio |
| D10 B | El código del origen de fondos sigue obligatorio, porque lo exige el servidor y lo usan los listados | Sigue obligatorio y a la vista. En el diálogo nuevo se sugiere a partir del nombre y se puede cambiar |
| D11 A | «Le debés» es el dato principal, con el saldo neto de la cuenta corriente, y solo con `cuentasporpagar.view` | **Se aplica en todo el módulo** (S-02). Hoy «Registrar pago», el listado y la Antigüedad muestran otra cifra con nombres parecidos: al proveedor 3 le «debés» $ 200.400 en la ficha y $ 239.600 en el pago (P-01). Debajo de «Le debés» va el desglose, «Facturas sin pagar $ 239.600 − a favor tuyo $ 39.200». Si el saldo da negativo, dice «Tenés a favor $ X». No es una decisión nueva |
| R-08 (23/11) | El Gerente en Cuentas por pagar queda diferido; hoy se asigna a mano desde Seguridad | A-3 lo vuelve a plantear, solo para ver |
| AC-03-1 | Un comprobante es único por proveedor, tipo y número | Igual. B-3 suma un aviso, y deja para después comparar por número en lugar del texto |
| Q-42 | «Marcar en tránsito» en «Más», salvo que el usuario no pueda recibir | Se conserva en «Más» |
| Q-42 | «Sin pagar» y «Pago parcial» por separado | Se conservan, dentro de «Más filtros» |
| Q-42 | El orden de Proveedores completa `orderBy` y `orderDirection`, que Exportar lee | Los encabezados que ordenan escriben esos mismos parámetros |
| Q-42 | Sin selector de orden en el listado de órdenes; el orden por URL sigue | Igual: no se agrega un orden por columna en ese listado |
| Q-42 | Antigüedad y Tesorería se aplican con «Ver», no al elegir | Ningún filtro nuevo se aplica al cambiar un desplegable |
| Q-23 y Q-26 | Cancelar una orden conserva lo recibido; las órdenes abiertas de un proveedor inactivo siguen | Los diálogos lo dicen con esas palabras |
| D-03 | Cuentas por pagar es un registro, con los importes que informa el proveedor; no mueve Caja; Tesorería va aparte | Igual. Los importes de la orden se ofrecen con un botón, nunca se completan solos |
| FIN-S-017 (14/12) | «1.500» y «1,500» se rechazan por ambiguos en todo campo de dinero del ERP | **Se mantiene.** Leer «18.150» como miles cambiaría Ventas, Caja e Inventario. Lo que se corrige es la pantalla: el aviso junto al campo y el total «—» (P-17) |
| Escala de letra (Clientes A-1, 28/12) | La vigente del ERP: 13, 14, 15 y 16 px, con controles de 40 y 44 px | Se corrigen solo los desvíos (P-35, P-38) |
| Avisos persistentes (Catálogo A-2) | Los errores y advertencias no se borran solos | **Hoy no se cumple** en la orden: el aviso se oculta a los 4,5 s. Se corrige en la tanda 1 |
| Listado «como Inventario» (Clientes, 29/12) | «Nuevo» junto a la búsqueda; herramientas en el encabezado de la última columna; Activos, Inactivos y Todos en «Más filtros» | Es el modelo del listado de proveedores (S-15, §8.1) |
| Barra de pestañas (#470) | A 40rem o menos, las pestañas van de a dos por renglón, sin ocultar ninguna | Los bocetos a 390 la respetan |
| Clientes B-19 (29/12) | Un importe que supera el tope del navegador se avisa junto al campo; lo hace el coordinador, porque la regla es compartida | Todavía no está hecho: entra en la tanda 0. El tope de Cuentas por pagar es B-12 |
| Clientes, tanda 0 (28/12) | Piezas compartidas: `erp-detalle`, una regla única de foco, el peligro a 7:1 y `min-block-size` en `input-erp` y `btn-erp-*` | #469 hizo una parte. Las cuatro que faltan entran en la tanda 0 de este plan, una sola vez para los dos módulos |
| Funciones diferidas (23/11) | Cheques propios, exportación del estado de cuenta y el Gerente en Cuentas por pagar (R-08) | No se suman en silencio. La impresión de la cuenta corriente es la del navegador, con una hoja de estilo, sin documento nuevo. Los cheques son B-6 y el Gerente A-3 |

**Lo que se vuelve a plantear, con su antecedente:**
- **A-2:** recibir desde Enviada, frente a D3 C;
- **A-3:** el Gerente y el Contador en Cuentas por pagar, frente a R-08;
- **A-4:** el costo en las órdenes, frente a D7 y a tu regla del 20/12;
- **B-3:** normalizar el número de comprobante, frente a AC-03-1;
- **B-6:** los cheques heredados, dentro de D1 A y O-1.

### 2.2 Bloque A: antes de implementar

**A-1. Retirar las pantallas que se fusionan, con redirección** (alcance y navegación)
- **Situación:** cuatro pantallas o pasos se absorben en otra:
  - los tres pasos «¿De qué proveedor…? → Continuar» (CXP-06, 11 y 15);
  - «Registrar anticipo» como pantalla aparte (CXP-16);
  - la pestaña Tesorería con sus formularios (TES-01, 05 y 06);
  - una de las dos vistas de aplicar saldo a favor (CXP-18 y 19 quedan en una).
- **Problema:** cada una agrega una pantalla o una decisión sin aportar nada propio. Tesorería da solo totales, en otra pestaña, y nadie encuentra los pagos que los forman (P-20, P-22 y P-28).
- **Recomendación:** retirarlas.
  - Los pasos de elegir proveedor pasan a un buscador dentro del formulario.
  - Crear y editar una cuenta de pago pasan a diálogo.
  - El anticipo pasa a ser un modo de «Registrar pago»: «Adelantar dinero».
  - Tesorería pasa a «Facturas y pagos › Pagos hechos», y la pestaña «Cuentas por pagar» se llama «Facturas y pagos».
  - **«Pagos hechos» exige `tesoreria.view`, como hoy**, y la pestaña aparece con cualquiera de los dos permisos. Así un rol a medida no gana ni pierde acceso.
  - Las direcciones viejas redirigen, y cada función queda en otro lugar.
  - No entran la página de eliminar orden (D4) ni «Marcar en tránsito» (Q-42).
- **Consecuencia:**
  - cambian `NavegacionModulos` y su prueba, las guías y anclas de ayuda (`tesoreria-*` y las de los pasos) y las pruebas que fijan esas rutas;
  - es el cambio más visible, porque Tesorería deja de ser una pestaña.
  - Si no lo aprobás, el rediseño sigue igual dentro de cada pantalla, y solo se pierden las simplificaciones de navegación (S-04 y S-09).

**A-2. Recibir una orden Enviada sin marcarla Confirmada** (regla; antecedente: D3 C)
- **Situación:**
  - la mercadería solo se recibe con la orden Confirmada o En tránsito;
  - antes de recibir hay que confirmar dos cambios de estado que no se deshacen;
  - el 25/12 decidiste que una orden no se crea ya Confirmada, porque eso «salteaba el circuito» (D3 C).
- **Problema:** en un comercio chico, que el proveedor «confirme» casi no aporta, y cada orden lleva 1 o 2 clics y un diálogo de más.
- **Recomendación:** permitir recibir desde Enviada, y que «Marcar como confirmada» quede en «Más» para quien quiera registrarlo.
  - Es distinto de D3: la orden pasa igual por «Enviada», y la recepción misma registra que llegó.
  - Si preferís conservar el circuito completo, no cambia nada y se mantiene el clic de más.
  - No recomiendo que el botón encadene los dos pasos, porque dejaría registrado un «Confirmada» que no ocurrió.
- **Consecuencia:** cambian las transiciones de la orden, la condición de la recepción y sus pruebas (`OrdenCompraRecepcionSqlServerTests`, `OrdenCompraServiceTests`).

**A-3. Quién hace cada parte del ciclo de compra** (permisos; antecedente: R-08)
- **Situación:** con los roles de fábrica:
  - el **Gerente** compra y recibe, pero no ve la deuda, no carga facturas y no paga. El 23/11 su acceso a Cuentas por pagar quedó diferido, con asignación manual (R-08);
  - el **Repositor** no recibe mercadería;
  - el **Contador** solo consulta, aunque cargar comprobantes es su tarea típica (P-50).
- **Recomendación:**
  - **Gerente:** ver Cuentas por pagar en solo lectura (`cuentasporpagar.view`). Así ve «Le debés» y los pasos de factura y pago de la orden. Pagar sigue siendo manual, como dice R-08.
  - **Contador:** cargar comprobantes (`cuentasporpagar.createinvoice`), sin pagar ni anular.
  - **Repositor:** si en el comercio recibe él, recibir con una vista sin precios de compra, controlada en el servidor. Si recibe el dueño o el encargado, sin cambios.
- **Consecuencia:**
  - cambian el sembrador de roles y su prueba (`CuentaPorPagarPermisosSeedTests`);
  - el sembrador solo agrega, así que en las bases que ya existen hay que asignarlo a mano o con una acción única;
  - la vista de recepción sin precios es trabajo nuevo.

**A-4. El costo de compra en las órdenes** (permisos; antecedentes: D7 A, tu regla del 20/12 y Catálogo A-3)
- **Situación:** tu regla dice que el costo de compra se ve solo con `productos.update`, y en el Catálogo se cerró la última vía que la salteaba (Catálogo A-3). En las órdenes no se cumple:
  - el formulario trae el costo de todo el catálogo a quien puede crear órdenes;
  - la ficha de la orden lo muestra a quien solo la ve;
  - el Gerente, que no tiene permisos de productos, ve el costo de todo el catálogo al armar una orden (P-51).
- **Problema:** para pedir, quien arma la orden necesita una referencia del precio de compra. Quien solo consulta órdenes, no.
- **Recomendación:** una **excepción acotada** a tu regla:
  - el costo se ve en las órdenes con `productos.update` **o** con permiso de crear órdenes;
  - quien solo ve órdenes deja de verlo, y la regla queda escrita junto a D7.
  - Si preferís la regla sin excepción, el formulario de la orden no muestra costos sin `productos.update` y el precio se escribe a mano.
- **Consecuencia:** cambian el formulario y la ficha de la orden, y las pruebas de permisos de esas pantallas. Se controla en el servidor, que no manda el costo a quien no puede verlo.

**A-5. Pruebas que fijan la interfaz de hoy**
- **Situación:** 12 clases de prueba leen las vistas del módulo, 9 especificaciones de navegador recorren sus rutas y hay 84 anclas de ayuda. Fijan rótulos, rutas, pasos y destinos después de guardar que el rediseño cambia (§9).
- **Recomendación:** autorizar que se actualicen en la tanda que las alcanza. Se conserva lo que protegen (permisos, rutas, `name`, ids, que el total no se escriba), con el motivo anotado.
  - Entran también los destinos nuevos después de guardar: el proveedor nuevo abre su ficha y la nota de crédito nueva abre «Usar saldo a favor».
- **Consecuencia:** sin esto no se pueden quitar los pasos de elegir proveedor ni hacer el hilo de la orden.

### 2.3 Bloque B: funcional, en tandas aparte

Todo lo de este bloque existe hoy en el código; el rediseño no lo introduce. Cada punto va en una tanda propia con sus pruebas, salvo los que digan otra cosa.

| # | Situación y problema | Recomendación | Consecuencia |
|---|---|---|---|
| B-1 | **Un pago se registra dos veces con Atrás y reenviar (P-40, CRÍTICO).** El formulario genera una clave de idempotencia nueva cada vez que se abre, y el navegador restaura los importes escritos. Pasa lo mismo en Anticipar, Aplicar anticipo y Aplicar nota de crédito | **Corregirlo en la tanda 1, antes de rediseñar el pago.** No es un cambio de regla: es que un pago escrito una vez se registre una vez.<br>• Lo primero es que el formulario no restaure los importes al volver.<br>• Además, un aviso al abrir el pago: «Hace 2 minutos registraste $ X a este proveedor. ¿Es otro pago?».<br>• El arreglo se confirma con una prueba que reproduzca Atrás y reenviar | Prueba nueva de navegador. Lectura nueva: el último pago reciente del proveedor |
| B-2 | **Eliminar una orden no mira sus facturas, y el servidor acepta más estados que la pantalla (P-41).** Una factura puede quedar apuntando a una orden eliminada | Que el servidor acepte lo mismo que la pantalla (solo Borrador) y rechace si hay facturas vigentes vinculadas. La página de eliminar se conserva (D4) | Regla más estricta. Cambian `DeleteAsync` y sus pruebas |
| B-3 | **Una factura repetida pasa si el número se escribe distinto (P-42):** «A-0001-00001234» y «A-1-1234». La unicidad por proveedor, tipo y número está decidida y probada (AC-03-1), pero compara el texto | **Ahora, un aviso** al salir del número: «Ya cargaste A-1-1234 el 12/12 por $ 9.000».<br>Después, si querés, comparar por punto de venta y número en lugar del texto, con un informe previo de los choques en los datos | El aviso es una lectura nueva y va en la tanda 5. Comparar por número es una migración con cambio de índice |
| B-4 | **Facturas y pagos con fecha futura (P-19).** Un pago fechado en 2027 ya baja el saldo de hoy y no aparece en Tesorería este mes | El mismo límite que la orden: hasta mañana | Cambian las validaciones del servicio y sus pruebas. Los datos que ya existen no se tocan |
| B-5 | **El número de la orden se asigna al abrir el formulario (P-43).** Con dos personas a la vez, la segunda queda trabada y pierde lo cargado | Asignarlo al guardar, con el mismo formato. Hasta entonces, la pantalla dice «El número se asigna al guardar» | Cambia el alta de la orden y sus pruebas |
| B-6 | **Un cheque emitido heredado no se puede anular, y bloquea para siempre (P-44).** Desde que se retiró la pantalla de cheques, ningún controlador permite anularlo. Mientras siga vigente, el proveedor no se puede dar de baja y la orden no puede cambiar de proveedor. Con el cheque anulado, la baja procede | **Dentro de lo que decidiste** (D1 A y O-1: sin alta de cheques emitidos y sin funcionalidad nueva):<br>• una acción única y auditada que cierre los cheques heredados vigentes, con su motivo;<br>• el selector de cheque del pago se conserva, como dice D1 A | Cambio chico, sin pantalla de cheques. Si algún día querés cheques propios, es la función diferida del 23/11 |
| B-7 | **Un pago en efectivo no sale de la Caja de ventas.** Si el dinero sale del cajón, se carga dos veces y nada vincula los dos registros | **Ahora, un aviso en el pago:** «Este pago no sale de la Caja de ventas. Si el dinero sale del cajón, registralo también en Caja». Integrar con Caja cambia D-03 y se evalúa aparte | El aviso es un texto y va en la tanda 3 |
| B-8 | **Una factura con percepciones no se puede cargar con el total del papel (P-52).** El 25/12 decidiste que el total es Neto + IVA (D9 A), porque sumar percepciones es funcionalidad nueva de impuestos | **Mantener D9 A** hasta que el contador defina el crédito fiscal (R-02). Entonces, un campo opcional «Percepciones y otros impuestos» | Sin cambio por ahora. Más adelante, una migración y una revisión del reporte de IVA de compras |
| B-9 | **Pagar usando lo que está a favor en un solo paso.** Aplicar una nota de crédito, aplicar un adelanto y pagar son tres operaciones | **No por ahora.** El rediseño muestra lo que está a favor y lo usa como operación propia, con vuelta al pago (S-03). La operación única se evalúa si en la aceptación no alcanza | Sería un servicio de dinero nuevo, con pruebas de concurrencia |
| B-10 | **Defectos menores (P-45):**<br>• el año del número de la orden sale de la hora UTC;<br>• la secuencia se ordena como texto;<br>• la baja de un proveedor no deja auditoría ni mira los reclamos;<br>• el cambio de estado no controla versión;<br>• editar una cuenta de pago con movimientos cambia la historia;<br>• una línea con el id de otra orden se agrega al editar;<br>• un correo con tilde se guarda en punycode | **Corregirlos en una tanda técnica:**<br>• la fecha comercial para el año;<br>• el orden numérico;<br>• la auditoría en la baja;<br>• la versión en el cambio de estado;<br>• el rechazo de la línea ajena;<br>• el aviso al editar una cuenta con movimientos | Correcciones técnicas, cada una con su prueba |
| B-11 | **Eliminar una orden usa el permiso de cancelar (P-53)** | Mantenerlo. Eliminar queda solo para borradores (B-2), y un permiso aparte no aporta | Nada cambia |
| B-12 | **El navegador no deja escribir importes de más de $ 20.000.000 en Cuentas por pagar (P-54), aunque el servidor los acepta.** El tope es el de toda la regla compartida de montos | Que los campos de Cuentas por pagar usen el tope del servidor, junto con el aviso de Clientes B-19 | Lo hace el coordinador en la tanda 0, con una prueba del límite |

## 3. Alcance

**Entra:**
- las cuatro pestañas del módulo y sus 79 interfaces ([cobertura.md](cobertura.md) §1);
- las entradas desde otros módulos que llegan a una pantalla del módulo:
  - «Generar orden de compra» del Catálogo;
  - «Reponer» del tablero;
  - las alertas de stock;
  - el aviso de Calidad de datos;
  - Movimientos de stock, solo el enlace a la orden;
- la guía de ayuda de cada pantalla que cambia, en la misma PR (`manual-usuario actualizar`).

**No entra:**
- el reclamo al proveedor dentro de Devoluciones;
- los reportes de compras;
- Caja;
- el menú lateral plegado;
- Movimientos de stock, más allá del enlace;
- la planilla de proveedores, que ya se aceptó en #453 y #459.

## 4. Mapa de navegación

### 4.1 Actual (✗ = falta el enlace)

Las marcas «✗» indican un enlace que falta. Está resumido de descubrimiento, parte 1, §3.

```
Menú lateral › Proveedores   (Proveedores · Órdenes de compra · Cuentas por pagar · Tesorería)

[Proveedores] Listado (búsqueda en vivo · Activos · Inactivos · Todos · Ordenar ▾ recarga)
  ├─ Nuevo proveedor (2.º renglón) ─▶ panel ─▶ recarga el listado      ✗ abrir la ficha del nuevo
  ├─ 19 por completar ─▶ Calidad de datos (en Configuración) ─▶ ficha  ✗ ir a la edición
  ├─ Importar / Exportar ▾
  ├─ fila ─▶ Ficha
  └─ Más ▾: Editar ─▶ panel · Eliminar ─▶ diálogo ─▶ rechazo si tiene órdenes ─▶ listado sin filtros

Ficha del proveedor   pestañas: Resumen · Órdenes de compra · Cuenta corriente
  encabezado distinto en cada pestaña (CUIT, chip y «Editar», solo en algunas)
  ├─ principal SIEMPRE «Nueva orden», también si está inactivo o en la cuenta corriente
  ├─ Más ▾: Nuevo comprobante · Registrar pago · Registrar anticipo · Antigüedad · Editar
  ├─ «Ver la cuenta corriente» · productos › «Editar» ─▶ Catálogo        ✗ volver
  └─ tres ayudas distintas, una por pestaña

[Órdenes de compra] Listado (Todas · Por enviar · Esperando mercadería · Recibidas · Canceladas · Más filtros)
  ├─ filtrar por proveedor ─▶ la pantalla se convierte en la pestaña de la ficha
  ├─ fila: Marcar como enviada | Marcar como confirmada | Recibir mercadería | Ver
  │     └─ al confirmar ─▶ «Todas», sin búsqueda ni proveedor
  ├─ Más ▾: Ver · Editar · Marcar en tránsito · Registrar factura · Cancelar · Eliminar ─▶ página
  └─ Nueva orden ─▶ formulario (productos bajo el pliegue)
        ├─ producto no asociado ─▶ «Asociarlos desde el proveedor» ─▶ ficha (misma pestaña): ORDEN PERDIDA
        └─ Cancelar / Elegir otro proveedor ─▶ ORDEN PERDIDA, sin aviso
Ficha de la OC ─▶ Recibir (modo recepción) · Registrar factura ─▶ CxP/Crear (importes vacíos)
  ├─ miga ─▶ listado general, aunque se haya llegado desde la ficha
  ✗ la factura, su saldo, Pagar

[Cuentas por pagar] Listado de comprobantes (búsqueda solo por número, sin vivo; filtros sin conteos)
  ├─ Registrar pago ─▶ ¿A qué proveedor? (155) ─▶ Continuar ─▶ Pagar   ✗ NC y anticipos a favor
  │     └─ sin orígenes ─▶ «Ir a Tesorería» ─▶ resumen                  ✗ volver al pago
  ├─ Nuevo comprobante ─▶ ¿De qué proveedor? (155) ─▶ Continuar ─▶ formulario
  ├─ Antigüedad de deuda ─▶ página ─▶ cuenta corriente
  ├─ fila ─▶ Pagar · Ver ─▶ Detalle (tres tarjetas vacías antes de «Anular»)
  │                              ✗ ficha del proveedor   pago ─▶ por su fecha
  ✗ Registrar anticipo   ✗ listado de pagos

[Tesorería] Resumen del mes por origen (solo totales) · Orígenes ─▶ Crear o Editar (página) ─▶ vuelve sin período
```

### 4.2 Propuesto

```
Menú lateral › Proveedores   (Proveedores · Órdenes de compra · Facturas y pagos)

[Proveedores] Listado
  búsqueda: nombre, CUIT, contacto o teléfono · Con deuda vencida · Con órdenes esperando · Más filtros (Activos · Inactivos · Todos)
  columnas: Proveedor · Le debés (y vencido) · Órdenes abiertas · Teléfono
  ├─ + Nuevo proveedor (junto a la búsqueda) ─▶ <dialog> ─▶ ficha del proveedor nuevo
  ├─ encabezado de la última columna: Calidad (n) ─▶ Calidad de datos · Importar / Exportar ▾
  ├─ fila ─▶ Ficha
  └─ Más ▾: Nueva orden · Registrar pago · Editar datos · Desactivar|Reactivar · Eliminar (solo sin historia)

Ficha del proveedor: el mismo encabezado en las 3 pestañas
  encabezado: CUIT · contacto · estado · Le debés (Usar) · Vencido (Pagar) · Órdenes abiertas (Recibir)
  principal: [Nueva orden] en Resumen y Órdenes · [Registrar pago] en Cuenta corriente · [Reactivar] si está inactivo
  Más ▾: Registrar pago · Cargar factura o nota · Adelantar dinero · Imprimir estado de cuenta · Editar datos · Desactivar
  ├─ Resumen: lo pendiente con su acción · Qué le compramos (+ Agregar productos) · ▸ Dirección y notas
  ├─ Órdenes de compra: el listado de OC filtrado
  └─ Cuenta corriente: facturas por pagar · a favor sin usar (Usar) · movimientos (período y páginas)

[Órdenes de compra] Listado
  Todas · Por mandar · Esperando mercadería · Para facturar · Recibidas · Canceladas · Más filtros
  ├─ fila: Mandar al proveedor | Recibir mercadería | Cargar factura | Ver ─▶ vuelve al mismo listado
  ├─ + Nueva orden ─▶ formulario: productos arriba, líneas editables, asociar en el lugar, aviso al salir
  └─ número ─▶ Ficha de la OC = hilo de la compra: 1 Pedida · 2 Mercadería · 3 Factura · 4 Pago
        ├─ Recibir mercadería ─▶ modo recepción ─▶ «¿Ya tenés la factura?» (Cargar la factura)
        ├─ Cargar la factura ─▶ comprobante con la OC y sus importes sugeridos ─▶ vuelve a la OC
        ├─ Pagar ─▶ Registrar pago con esa factura marcada ─▶ vuelve a la OC
        ├─ (Cancelar la orden) a la vista, con su diálogo (D6 A)
        └─ Más ▾: Editar · Marcar como confirmada · Marcar en tránsito (Q-42) · Imprimir · Eliminar ─▶ página (D4 A)

[Facturas y pagos]  subpestañas: Facturas · Pagos hechos · Por proveedor
  ├─ Facturas
  │     cifras: Le debés · Vencido · Vence en 7 días · A favor sin usar
  │     búsqueda en vivo por número o proveedor; orden por vencimiento
  │     Por pagar · Vencidas · Pagadas · Todas · Más filtros (Sin pagar · Pago parcial · Notas de crédito sin usar · Anuladas)
  │     ├─ fila (clicable): Pagar · Más ▾ (Ver · Cuenta corriente · Ficha del proveedor)
  │     ├─ Cargar factura o nota ─▶ formulario, con el proveedor en un buscador (sin paso aparte)
  │     └─ [Registrar pago] (modo «Adelantar dinero» en el mismo formulario)
  ├─ Pagos hechos (antes, la pestaña Tesorería)
  │     período a la vista · totales por cuenta de pago · lista de pagos y adelantos (pide tesoreria.view, como hoy)
  │     ├─ fila ─▶ Pago n.º … (Imprimir orden de pago · Anular con motivo)
  │     └─ Más ▾: Cuentas de donde sale el dinero ─▶ lista + <dialog> Nueva / Editar · Desactivar · Eliminar
  └─ Por proveedor (antes, Antigüedad): tramos de «Facturas sin pagar» + «A favor sin usar» ─▶ cuenta corriente

Detalle del comprobante: acciones arriba (Pagar | Usar en facturas) · Más: Anular (motivo) · Ver orden · Ficha del proveedor
Usar saldo a favor (antes, Aplicar anticipo y Aplicar NC): sugiere las facturas más viejas ─▶ vuelve a donde vino
Detalle del adelanto y de la nota de crédito: Anular (motivo) y, en cada uso, «Anular esta aplicación», como hoy (CXP-09, 10 y 17)

Se retiran, con aprobación (A-1); la dirección vieja redirige:
  • los 3 pasos «¿De qué proveedor…?» (Crear, Pagar y Anticipar sin proveedor) ─▶ buscador en el mismo formulario;
  • Registrar anticipo como pantalla aparte ─▶ modo «Adelantar dinero» de Registrar pago;
  • la pestaña Tesorería ─▶ Pagos hechos; Crear y Editar origen ─▶ diálogo;
  • una de las dos vistas de aplicar saldo a favor ─▶ «Usar saldo a favor».
Se conservan, porque lo decidiste: la página Eliminar orden (D4 A) y «Marcar en tránsito» (Q-42).
```

### 4.3 Qué cambia y por qué

| Cambio | Tipo | Por qué | Problemas |
|---|---|---|---|
| Ficha del proveedor con el mismo encabezado, sus cifras y una acción principal por pestaña | Reorganiza | Pagar está escondido y «Nueva orden» manda en todos lados, incluso con el proveedor inactivo | P-25, P-30, P-04 |
| Una sola definición de «Le debés», con su desglose | Reorganiza el contenido | Cinco nombres para dos conceptos, y una cifra contradictoria | P-01, P-03 |
| Lo que está a favor, visible y usable desde el pago | Agrega y mueve | Evita pagar de más; las lecturas ya existen | P-02 |
| Buscador de proveedor en el formulario, en lugar del paso 1 | Elimina 3 pantallas | Una pantalla para elegir entre 155 sin búsqueda; en la QA pasó el error de proveedor equivocado | P-20 |
| Ficha de la orden como hilo, con la factura y el pago | Fusiona la vista | La compra está partida en cuatro lugares sin vínculo | P-24, P-29 |
| «Facturas y pagos» con tres subvistas, y Tesorería adentro | Fusiona una pestaña y agrega «Pagos hechos» | No hay listado de pagos, y Tesorería da totales sin detalle | P-22, P-28 |
| El anticipo como modo del pago; aplicar una nota de crédito y aplicar un adelanto en una vista | Fusiona 2 pantallas | Formularios casi iguales, en lugares que no se encuentran | P-25 |
| Los formularios de Tesorería, en diálogo | Convierte 2 pantallas | Tienen pocos campos y hacen falta en medio de un pago. Eliminar una orden conserva su página (D4 A) | P-08 |
| «Cancelar la orden» a la vista en la ficha de la orden | Reubica | Cumple D6 A, que el código de hoy no cumple | P-32 |
| Desactivar y Reactivar como acciones, con un POST propio | Agrega | Hoy son una casilla dentro de «Editar», y guardar el formulario entero vuelve a crear las asociaciones | P-26, P-30 |
| La vuelta al lugar de origen en todas las acciones | Agrega | Cada acción obliga a buscar de nuevo | P-07 |

### 4.4 Cuenta de interfaces

Cuento como **pantalla completa** cada vista distinta que la persona carga entera, según la matriz del [descubrimiento](descubrimiento.md), parte 1, §2: CXP-08 y CXP-09 cuentan como una, y OC-10 y OC-12 como dos.

| Medida | Hoy | Propuesto |
|---|---|---|
| Pestañas del módulo | 4 | 3, con A-1 |
| Pantallas completas distintas | 25 (PRV 2, OC 6, CXP 14, TES 3) | 18, con A-1. Se van 7: los 3 pasos 1, el formulario de anticipo, una de las dos de aplicar y los 2 formularios de Tesorería. El resumen de Tesorería pasa a ser «Pagos hechos», y la página Eliminar orden se conserva (D4 A) |
| Pasos «elegí el proveedor → Continuar» | 3 | 0 |
| Selects nativos de proveedor sin búsqueda | 6 (Nuevo comprobante, Pagar, Anticipar, los 2 «Más filtros», Antigüedad) + la OC nueva | 0 |
| Rótulos para la deuda | 5 («Le debés», «Saldo pendiente», «Deuda total», «Saldo neto con el proveedor», «Saldo de comprobantes») | 2 («Le debés» y «Facturas sin pagar»), más «A favor» |
| Paneles `div[role=dialog]` propios | 2 | 0: pasan a `<dialog>` |
| Ayudas distintas dentro de la ficha del proveedor | 3 | 1 |

Las 79 interfaces del descubrimiento (pantallas y componentes) tienen su decisión en §6.

## 5. Oportunidades de simplificación

El detalle de cada una está en [diagnostico.md](diagnostico.md) §4: problema, evidencia, propuesta, componentes, contrato, riesgo y clasificación.

### 5.1 Lecturas nuevas y cambios de contrato que pide el rediseño

Ninguno cambia un cálculo ni una regla: las reglas que sí cambian son decisiones (§2). Hay **dos POST nuevos**, asociar un producto y activar o desactivar un proveedor. Cada uno se registra en `inventario-acciones-mutantes.json` y se prueba con `AutorizacionMutantesSinEfectosHttpTests`. Los demás son lecturas nuevas o contratos que cambian.

| Qué | Para qué | Tipo | S |
|---|---|---|---|
| Saldo neto, vencido y órdenes abiertas por proveedor (listado y ficha) | Ver la deuda sin entrar | Lectura nueva (agregado; medir) | S-01, S-15 |
| Total general a favor (notas de crédito y adelantos sin usar) | Cifra de «Facturas y pagos» | Lectura nueva | S-02 |
| Notas de crédito y adelantos con saldo del proveedor, en Pagar | El aviso «tenés a favor» | Lectura existente sin consumidor (descubrimiento, parte 2, §1.8) | S-03 |
| Última cuenta de pago usada por la persona | Ponerla primera, sin elegirla, cuando hay varias | Lectura nueva | S-03 |
| Respuesta JSON de `Tesoreria/Guardar` | Crear la cuenta desde el pago sin recargar | Contrato de respuesta, con la misma validación | S-03 |
| `returnUrl` local y validado: Pagar, Crear, AplicarAnticipo, ImputarNotaCredito, CambiarEstado, Delete y Guardar | Volver al origen | Parámetro nuevo | S-03, S-05, S-10, S-11 |
| Redirección de CXP-06, CXP-11 y CXP-15 al formulario con buscador | Quitar los pasos 1 | Cambio de vista, misma ruta | S-04 |
| Comprobantes vigentes de una OC, con su saldo | El hilo de la orden | Lectura nueva | S-05 |
| Importes de lo recibido, calculados en el servidor | La sugerencia al cargar la factura | Lectura nueva | S-05 |
| Filtro «Para facturar» en el listado de órdenes | La lista de trabajo | Lectura nueva | S-05 |
| Endpoint para asociar un producto a un proveedor (`proveedores.update`) | Asociar sin salir de la orden | POST nuevo | S-07 |
| Activar o desactivar un proveedor (`proveedores.update`, `RowVersion` y auditoría) | Desactivar y Reactivar sin tocar los productos, marcas y categorías asociados, que `EditAjax` vuelve a crear | POST nuevo | S-01 |
| Listado de pagos y adelantos, con período, proveedor y cuenta | «Pagos hechos» | Lectura nueva | S-09 |
| Búsqueda de comprobantes por proveedor; conteos de los filtros | Encontrar una factura | Consulta (descubrimiento, parte 2, §6.3) | S-09 |
| Filtros «Notas de crédito sin usar» y «Anuladas» | Encontrarlas sin mezclarlas con las facturas | Lectura nueva | S-09 |
| Pestañas del módulo (`NavegacionModulos`), con «Facturas y pagos» visible con cualquiera de los dos permisos, y redirección de `/Tesoreria` | Tres pestañas | Navegación (A-1) | S-09 |
| Comprobantes parecidos del mismo proveedor (por dígitos) | Avisar una factura duplicada | Lectura nueva | S-10 |
| Destino después de guardar: la nota de crédito nueva abre «Usar saldo a favor», y el proveedor nuevo abre su ficha | Usarla enseguida; encontrar al proveedor recién creado | Contrato de redirección; lo fijan `PlanillasHttpTests` y `cxp-envios` (A-5) | S-10, S-15 |
| Movimientos de la cuenta corriente con período y página, y saldo anterior | Una cuenta corriente legible | Lectura nueva | S-12 |
| «Tiene historia», por proveedor | Ocultar «Eliminar» cuando no se puede | Lectura nueva | S-13 |
| Búsqueda de proveedores por contacto y teléfono; orden por deuda | El listado | Consulta | S-15 |

## 6. Matriz de decisiones (§27.3) y cuestionamiento por pantalla (§13.6)

Cubre las 79 interfaces del descubrimiento. Las columnas responden las preguntas de §13.6:

- **¿Hace falta?** dice si es necesaria y si podría ser parte de otra pantalla.
- **Sobra** y **Falta**.
- **Primero ve** es lo primero que tiene que ver la persona.
- **Componente** es el componente reutilizable o la alternativa nativa.

La **decisión** sigue §27.3 y la **clasificación**, §12 bis 7. Un «—» significa que no aplica.

### 6.1 Proveedores (PRV)

| ID | Interfaz | ¿Hace falta? | Sobra | Falta | Primero ve | Componente | Decisión | Clasificación | S |
|---|---|---|---|---|---|---|---|---|---|
| PRV-01 | Listado | Sí; es la entrada del módulo | La columna «Qué le compramos» («Sin cargar»); el 2.º renglón de «Nuevo»; el select «Ordenar» que recarga | Deuda, vencido y órdenes abiertas; búsqueda por contacto; abrir la ficha del nuevo | El buscador y la primera fila | `erp-listado`, `erp-tabla-columnas` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-15 |
| PRV-02 | Búsqueda en vivo | Sí | — | El estado, fuera de la región que se reemplaza (descubrimiento, parte 4, §5.12) | El conteo «N proveedores…» | `erp-listado.js`, `<search>` | CONSERVAR | — | — |
| PRV-03 | Filtros rápidos, orden y páginas | Sí | El envío al cambiar el select | «Con deuda vencida», «Con órdenes esperando»; orden por deuda; el estado en «Más filtros» | El filtro activo, que no se distinga solo por color | `.erp-filtros-rapidos`, `th` con `<button>` y `aria-sort`, que escriben `orderBy` y `orderDirection` (Q-42) | MEJORAR | — | S-15, S-14 |
| PRV-04 | Error de carga | Sí | — | — | «No pudimos cargar…» y Reintentar | — | CONSERVAR | — | — |
| PRV-05 | Estados vacíos (4) | Sí | — | — | La salida | `.erp-vacio` | CONSERVAR | — | — |
| PRV-06 | «Más» de la fila | Sí | «Eliminar» en proveedores con historia | Nueva orden, Registrar pago, Desactivar | — | `.erp-menu[popover]` con nombre de grupo | REORGANIZAR | CONVERTIR EN MENÚ DESPLEGABLE (ya lo es) | S-13, S-15 |
| PRV-07 | Confirmar la eliminación | Sí, porque es destructiva | — | El nombre en el mensaje de éxito | Qué se elimina y cuándo no se puede | `data-confirm*`, con la confirmación compartida legible | MEJORAR | CONVERTIR EN MODAL (ya lo es) | S-13 |
| PRV-08 | Panel «Nuevo proveedor» | Sí; ya es un panel | 1732 px de alto con todo abierto; el contacto escondido en un plegable | Abrir la ficha al guardar | Razón social y CUIT | `<dialog>` lateral | REEMPLAZAR (la técnica) | CONVERTIR EN PANEL LATERAL (ya lo es) | S-13, S-15 |
| PRV-09 | Panel «Editar proveedor» | Sí | La casilla «Proveedor activo», al final, como única forma de desactivar | Abrirse en la sección pedida (la dirección desde Calidad de datos, los productos desde la ficha) | El campo que se quiere cambiar | `<dialog>` | REEMPLAZAR | CONVERTIR EN PANEL LATERAL (ya lo es) | S-01, S-13 |
| PRV-10 | Plegables del formulario | Sí | El resumen recortado con «…» | El contacto fuera del plegable; los chips en una línea | Lo esencial, sin abrir nada | `<details>` `.erp-plegables` | MEJORAR | CONVERTIR EN SECCIÓN DESPLEGABLE (ya lo es) | — |
| PRV-11 | Selector de productos | Sí | La lista mudada a `<body>`; que Esc borre lo escrito | — | El resultado buscado | `erp-sugerencias` (popover manual dentro del `<dialog>`, descubrimiento, parte 4, §5.4) | MEJORAR | — | S-13 |
| PRV-12 | Confirmación de descarte | Sí | «Cancelar» y «Confirmar», ambiguos | Verbos | Qué se pierde | Confirmación compartida | MEJORAR | CONVERTIR EN MODAL (ya lo es) | S-13 |
| PRV-13 | Ficha · Resumen | Sí; es el centro del proveedor | El contacto en una tarjeta aparte | Lo pendiente con su acción; Desactivar y Reactivar; el vencido | «Le debés», el vencido y las órdenes abiertas | `.erp-encabezado`, `.erp-datos` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-01 |
| PRV-14 | Tabla «Productos que le compramos» | Sí | — | «Agregar productos» directo; la vuelta desde Catálogo (`returnUrl`) | Nombre, stock y costo (con permiso) | `.erp-tabla` | MEJORAR | INTEGRAR EN PANTALLA PRINCIPAL (ya lo está) | S-01 |
| PRV-15 | Encabezado de contexto | Sí | Las variantes por pestaña | CUIT, estado y cifras en las tres pestañas | Nombre, estado y «Le debés» | Un parcial único | RECONSTRUIR | — | S-01 |
| PRV-16 | «Más» del encabezado | Sí | «Antigüedad de deuda» (pasa al encabezado y a la cuenta corriente) | Imprimir el estado de cuenta; Desactivar | — | `.erp-menu[popover]` | REORGANIZAR | CONVERTIR EN MENÚ DESPLEGABLE (ya lo es) | S-01 |
| PRV-17 | Pestañas de la ficha | Sí | — | Que a 390 empiece mostrando «Resumen» (P-13) | La pestaña activa | `nav` + `aria-current` | CONSERVAR | — | — |
| PRV-18 | Ayuda | Sí | Tres ayudas distintas en la misma ficha | Una sola | — | `_DialogoGuias` | FUSIONAR (las tres de la ficha) | — | S-01 |
| PRV-19 | Aviso de Calidad de datos | Sí | — | «Cargar la dirección» como botón que abre la edición en esa sección (P-09) | Qué falta | ViewComponent | MEJORAR | CONVERTIR EN ACCIÓN DIRECTA | — |
| PRV-20 | Menú «Importar / Exportar» | Sí (decisión de #459) | — | — | — | `PlanillasMenu` | CONSERVAR (en el encabezado de la última columna, como en Clientes) | CONVERTIR EN MENÚ DESPLEGABLE (ya lo es) | S-15 |
| PRV-21 | GET de compatibilidad | Sí, como red para direcciones viejas | — | — | — | — | CONSERVAR | — | — |
| PRV-22 | Endpoints JSON | Sí | — | Asociar un producto (endpoint nuevo) | — | — | CONSERVAR | — | S-07 |

### 6.2 Órdenes de compra (OC)

| ID | Interfaz | ¿Hace falta? | Sobra | Falta | Primero ve | Componente | Decisión | Clasificación | S |
|---|---|---|---|---|---|---|---|---|---|
| OC-01 | Listado general | Sí | — | «Para facturar»; «Cargar factura» en la fila de una orden Recibida (el orden sigue por URL, Q-42) | Las órdenes que esperan una acción | `erp-listado` | MEJORAR | CONSERVAR INDEPENDIENTE | S-05, S-11 |
| OC-02 | Listado en la ficha | Sí, como pestaña | Que un filtro de proveedor del general la active | — | Las órdenes del proveedor | El mismo parcial | MEJORAR | INTEGRAR EN PANTALLA PRINCIPAL (ya lo está) | S-11 |
| OC-03 | Búsqueda en vivo | Sí | — | El estado, fuera de la región | — | `erp-listado.js` | CONSERVAR | — | — |
| OC-04 | «Más filtros» | Sí | El select de 139 proveedores | Un buscador; un aviso de filtros sin aplicar | — | popover + `erp-sugerencias` | MEJORAR | CONVERTIR EN MENÚ DESPLEGABLE (ya lo es) | S-04 |
| OC-05 | Filtros rápidos y paginación | Sí | — | «Para facturar» | Los conteos (ya los tiene) | `.erp-filtros-rapidos` | MEJORAR | — | S-05 |
| OC-06 | Estados vacíos | Sí | — | — | — | `.erp-vacio` | CONSERVAR | — | — |
| OC-07 | Acción de la fila y su confirmación | Sí | La vuelta a «Todas» | La vuelta con los filtros; «Cargar factura» | La próxima acción | `data-confirm*` | MEJORAR | CONVERTIR EN ACCIÓN DIRECTA (ya lo es) | S-06, S-11 |
| OC-08 | «Más» de la fila | Sí | — | La diferencia entre Cancelar y Eliminar | — | `.erp-menu` | REORGANIZAR | — | S-06 |
| OC-09 | Confirmar la cancelación | Sí; es obligatoria (descubrimiento, parte 2, §6.2) | — | — | La consecuencia | Confirmación compartida | CONSERVAR | — | — |
| OC-10 | Nueva orden | Sí | Los productos bajo el pliegue; el select de proveedor; el descuento vacío a la vista | Líneas editables; asociar en el lugar; aviso al salir | El proveedor y el buscador de productos | `erp-sugerencias`, `.erp-barra-accion` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-07 |
| OC-11 | Nueva orden con proveedor o producto traído | Sí | «Elegir otro proveedor», que borra las líneas | El proveedor sugerido; «Otros proveedores» para un producto sin asociados; «Cancelar» que vuelve al origen | El producto traído | ídem | MEJORAR | — | S-07 |
| OC-12 | Editar orden | Sí | — | — | — | El mismo formulario | FUSIONAR (ya comparte la vista con OC-10) | — | S-07 |
| OC-13 | Buscador de productos y avisos | Sí | Letra de 12 a 14 px generada en JS; el precio que se pisa | Asociar en el lugar | El nombre del producto a 16 px | `erp-sugerencias`, `createElement` | MEJORAR | — | S-07 |
| OC-14 | Banner de errores | Sí | Los errores que llegan en tandas | Todos juntos | El primer error | Resumen de errores común | MEJORAR | — | S-07 |
| OC-15 | Ficha de la orden | Sí; es el hilo de la compra | «Fecha de recepción: Todavía no se recibió» cuando ya llegó algo | La factura, su saldo, Pagar; el recorrido | El paso actual y su acción | `<ol aria-current="step">` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-05 |
| OC-16 | «Más» de la ficha | Sí | «Registrar factura» (pasa al hilo); «Cancelar orden» (sale a la vista, D6 A) | — | — | `.erp-menu` | REORGANIZAR | — | S-05, S-06 |
| OC-17 | Confirmación del cambio de estado en la ficha | Sí | El camino imperativo, que duplica al de la fila | — | La consecuencia | `data-confirm*` | FUSIONAR con OC-07 | — | S-06 |
| OC-18 | Modo recepción | Sí | El recorte silencioso; la barra de 235 px a 390 | El aviso; que Esc cierre | «Llegaron ahora» en la primera línea | Validación en `change` | MEJORAR | INTEGRAR EN PANTALLA PRINCIPAL (ya lo está) | S-08 |
| OC-19 | Vista de impresión | Sí | — | CUIT y dirección del proveedor | — | `@media print` | MEJORAR | — | — |
| OC-20 | Eliminar orden (página) | Sí, como página: lo decidiste (D4 A) | — | La vuelta al lugar | Qué se elimina | La página de hoy, con la escala | MEJORAR | CONSERVAR INDEPENDIENTE | S-13 |
| OC-21 | GET de compatibilidad de Recepcionar | Sí, como red | — | — | — | — | CONSERVAR | — | — |
| OC-22 | Ayuda | Sí | — | — | — | `_DialogoGuias` | CONSERVAR | — | — |

### 6.3 Cuentas por pagar (CXP)

| ID | Interfaz | ¿Hace falta? | Sobra | Falta | Primero ve | Componente | Decisión | Clasificación | S |
|---|---|---|---|---|---|---|---|---|---|
| CXP-01 | Listado de comprobantes | Sí, como «Facturas» | Dos filas a la vista; el «Saldo pendiente» bruto como única cifra | Búsqueda en vivo por proveedor; conteos; orden por vencimiento; fila clicable | «Le debés · Vencido» | `erp-listado` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-09, S-02 |
| CXP-02 | «Más filtros» | Sí | El select de 155 | Un buscador; un contador | — | popover | MEJORAR | — | S-04, S-09 |
| CXP-03 | Filtros rápidos y paginación | Sí | Las notas de crédito mezcladas; tres nombres para el mismo estado | Conteos; en «Más filtros», «Notas de crédito sin usar» y «Anuladas», junto a «Sin pagar» y «Pago parcial» (Q-42) | — | `.erp-filtros-rapidos` | REORGANIZAR | — | S-09 |
| CXP-04 | Estados vacíos | Sí | — | — | — | — | CONSERVAR | — | — |
| CXP-05 | Fila y «Más» | Sí | — | El proveedor como enlace | «Pagar» | `.erp-menu` | MEJORAR | — | S-09 |
| CXP-06 | Paso 1 del comprobante | No | La pantalla | — | — | Buscador dentro de CXP-07 | ELIMINAR CON APROBACIÓN | INTEGRAR EN PANTALLA PRINCIPAL | S-04 |
| CXP-07 | Formulario del comprobante | Sí | El vencimiento bajo la barra; Vence y OC en una nota de crédito | Botones de plazo; aviso de duplicado; panel de la OC | El proveedor (nombre y CUIT) y el tipo | `.erp-campo`, radios segmentados | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-10, S-05 |
| CXP-08 | Detalle de factura o nota de débito | Sí | Las tarjetas vacías | La ficha del proveedor; las acciones arriba; «Pago n.º» | El saldo y el estado | `.erp-encabezado` | REORGANIZAR | — | S-10 |
| CXP-09 | Detalle de nota de crédito | Sí | ídem | ídem | Lo que queda sin usar | ídem | REORGANIZAR | — | S-10 |
| CXP-10 | Plegable de anulación | Sí; pide el motivo | — | — | La consecuencia | `<details>` (alcanza, según el análisis de frontend) | CONSERVAR | CONVERTIR EN SECCIÓN DESPLEGABLE (ya lo es) | — |
| CXP-11 | Paso 1 del pago | No | La pantalla | — | — | Buscador dentro de CXP-13 | ELIMINAR CON APROBACIÓN | INTEGRAR EN PANTALLA PRINCIPAL | S-04 |
| CXP-12 | Estados vacíos del pago | Sí | — | Crear la cuenta en el lugar | Por qué no se puede pagar | `<dialog>` | MEJORAR | — | S-03 |
| CXP-13 | Registrar pago | Sí | El origen sin elegir; la factura de origen que no aparece primera | Lo a favor con «Usar»; el modo adelanto; el importe en el botón | «Le debés» y lo a favor | `_CxpImputacion`, `.erp-barra-accion` | RECONSTRUIR | CONSERVAR INDEPENDIENTE | S-03 |
| CXP-14 | Detalle del pago | Sí | — | Número; imprimir la orden de pago; la ficha | Importe, proveedor y facturas | `@media print` | MEJORAR | — | S-12 |
| CXP-15 | Paso 1 del adelanto | No | La pantalla | La entrada desde «Facturas y pagos» | — | — | ELIMINAR CON APROBACIÓN | INTEGRAR EN PANTALLA PRINCIPAL | S-04, S-03 |
| CXP-16 | Formulario del adelanto | No, como pantalla aparte | — | — | — | Un modo de CXP-13 | FUSIONAR | FUSIONAR CON OTRA PANTALLA | S-03 |
| CXP-17 | Detalle del adelanto | Sí | — | «Usar en facturas» arriba | El saldo a favor | — | MEJORAR | — | S-10 |
| CXP-18 | Aplicar adelanto | Sí | Una vista duplicada | La vuelta al origen; la sugerencia por antigüedad | Cuánto queda a favor | `_CxpImputacion` | FUSIONAR con CXP-19 | FUSIONAR CON OTRA PANTALLA | S-10 |
| CXP-19 | Aplicar nota de crédito | Sí | ídem | ídem | ídem | ídem | FUSIONAR con CXP-18 | FUSIONAR CON OTRA PANTALLA | S-10 |
| CXP-20 | Cuenta corriente | Sí | Los adelantos dos veces; «Debe» y «Haber»; la principal «Nueva orden» | Lo a favor con «Usar»; período y páginas; imprimir | «Le debés» y las facturas por pagar | `.erp-tabla`, `@media print` | REORGANIZAR | INTEGRAR EN PANTALLA PRINCIPAL (es una pestaña) | S-12 |
| CXP-21 | Antigüedad de deuda | Sí, como subvista | «Deuda total» | Lo a favor sin usar, por proveedor | Lo vencido hace más de 60 días | Subpestaña | REUBICAR | FUSIONAR CON OTRA PANTALLA (subvista de «Facturas y pagos») | S-09 |
| CXP-22 | Alertas y resumen de errores | Sí | El doble anuncio | — | — | Resumen común | MEJORAR | — | S-14 |
| CXP-23 | Ayuda | Sí | — | Lo de Tesorería | — | `_DialogoGuias` | FUSIONAR con TES-08 | — | — |
| CXP-24 | 404 de registros inexistentes | Sí | — | — | — | — | CONSERVAR | — | — |

### 6.4 Tesorería (TES)

| ID | Interfaz | ¿Hace falta? | Sobra | Falta | Primero ve | Componente | Decisión | Clasificación | S |
|---|---|---|---|---|---|---|---|---|---|
| TES-01 | Resumen por período | Sí, como cabecera de «Pagos hechos» | Seis filas en $ 0 | El detalle que forma cada total | El total del período por cuenta | Subpestaña | FUSIONAR | FUSIONAR CON OTRA PANTALLA | S-09 |
| TES-02 | Plegable «Otro período» | Sí | El plegado | — | — | Campos de fecha a la vista | MEJORAR | — | S-09 |
| TES-03 | Catálogo de orígenes | Sí, como opción avanzada | — | Desactivar como acción propia | — | Lista en «Más ▾» | REUBICAR | RESERVAR PARA OPERACIONES AVANZADAS | S-09 |
| TES-04 | Confirmar la eliminación | Sí | — | — | — | Confirmación compartida | CONSERVAR | — | — |
| TES-05 | Nuevo origen | Sí | — | Crearlo desde el pago; el código sugerido a partir del nombre, obligatorio y a la vista (D10 B) | Nombre, tipo y código | `<dialog>` | REEMPLAZAR | CONVERTIR EN MODAL | S-03, S-09 |
| TES-06 | Editar origen | Sí | — | El aviso al editar una cuenta con movimientos (B-10) | — | `<dialog>` | REEMPLAZAR | CONVERTIR EN MODAL | S-09 |
| TES-07 | Estados vacíos | Sí | — | Mostrarlo cuando todo da $ 0 (P-28) | — | — | MEJORAR | — | S-09 |
| TES-08 | Ayuda | Sí | Una ayuda aparte | — | — | — | FUSIONAR con CXP-23 | — | — |

### 6.5 Transversales (TRV)

| ID | Interfaz | ¿Hace falta? | Sobra | Falta | Primero ve | Componente | Decisión | Clasificación | S |
|---|---|---|---|---|---|---|---|---|---|
| TRV-01 | Barra de pestañas del módulo | Sí | La cuarta pestaña | Recordar lo filtrado en vivo | Dónde estoy | `modulo-tabs` | REORGANIZAR | — | S-09, S-11 |
| TRV-02 | Ayuda general en OC-20 | Sí, mientras la página siga (D4 A) | — | — | — | `_AyudaGeneral` | CONSERVAR | — | — |
| TRV-03 | Páginas 403, 404 y 500 | Sí | «403 — Acceso Denegado», «Volver al Dashboard» | Español claro | — | Global | MEJORAR (fuera del módulo; coordinador) | — | — |

## 7. Recomendaciones por problema (§27.6)

Una recomendación por problema del diagnóstico, con la oportunidad (S) o la decisión que la resuelve y la tanda (§9).

| P | Sev. | Recomendación | Dónde | Tanda |
|---|---|---|---|---|
| P-01 | ALTO | Un solo «Le debés», el saldo neto, con su desglose | S-02, D11 A | 2 |
| P-02 | ALTO | «Tenés $ X a favor» arriba del pago, con «Usar en facturas», y vuelta al pago | S-03 | 3 |
| P-03 | MEDIO | Cifras «Le debés · Vencido · Vence en 7 días · A favor sin usar» en Facturas y pagos | S-02, S-09 | 2 y 7 |
| P-04 | MEDIO | Sin la frase «No es lo que le debés». Lo que ve el Gerente depende de A-3 | S-01, A-3 | 6 |
| P-05 | ALTO | Aviso al salir con productos cargados; asociar el producto sin salir; cambiar de proveedor sin borrar las líneas | S-07 | 1 (el aviso) y 4 |
| P-06 | ALTO | En el buscador de proveedor, «Tienen este producto» y después «Otros proveedores», que el servidor ya acepta | S-07 | 4 |
| P-07 | ALTO | Volver a la dirección de origen, con su búsqueda y sus filtros, y «‹ Volver a …» con el destino | S-11 | 2 |
| P-08 | MEDIO | Crear la cuenta de pago en un diálogo desde el pago, y que quede elegida | S-03 | 3 |
| P-09 | MEDIO | «Cargar la dirección» abre la edición en esa sección | PRV-19 | 6 |
| P-10 | BAJO | Al crear un proveedor se abre su ficha | S-15 | 2 |
| P-11 | ALTO | Reservar el alto de la barra fija al desplazar, y una barra de una línea a 390 | S-14 | 0 |
| P-12 | MEDIO | Productos primero en la orden, un solo «Descuento» y sin secciones vacías; lo pendiente primero en la ficha | S-07, S-10, S-01, S-12 | 4 a 7 |
| P-13 | MEDIO | En el teléfono, lo secundario del encabezado pasa a «Más» y la lista empieza arriba | S-15, S-09 | 6 y 7 |
| P-14 | MEDIO | El contacto fuera del plegable y los productos elegidos en una línea | PRV-08 a 11 | 6 |
| P-15 | ALTO | La cantidad no se corrige sola: se avisa al salir del campo y la confirmación espera | S-08 | 1 |
| P-16 | ALTO | Un producto repetido no pisa el precio; el aviso lo dice y el foco va a la fila | S-07 | 1 |
| P-17 | ALTO | Aviso junto al campo y total «—» si un importe es ambiguo; la regla FIN-S-017 se mantiene | S-10 | 1 |
| P-18 | MEDIO | La fecha de emisión con el mismo límite que el servidor | S-07 | 1 |
| P-19 | MEDIO | Aviso de un descuento mayor que el subtotal; las fechas futuras de pagos y facturas, en B-4 | S-07, B-4 | 1 y B |
| P-20 | ALTO | Buscador de proveedor (`erp-sugerencias`) en lugar de todos los desplegables | S-04 | 3, 4 y 7 |
| P-21 | MEDIO | Comprobantes buscados por número o proveedor; proveedores, también por contacto y teléfono | S-09, S-15 | 7 y 6 |
| P-22 | ALTO | «Pagos hechos» con la lista de pagos y adelantos, y «Pago n.º» en todo el módulo | S-09, S-10 | 5 y 7 |
| P-23 | ALTO | Líneas de la orden editables, y el foco en la fila siguiente después de «Quitar» | S-07 | 4 |
| P-24 | MEDIO | Los importes de la orden como sugerencia, con un botón, y la comparación a la vista | S-05 | 5 |
| P-25 | MEDIO | Una acción principal por pestaña; «Adelantar dinero» dentro del pago | S-01, S-03 | 6 y 3 |
| P-26 | MEDIO | Desactivar y Reactivar como acciones, con un POST propio que no toca las asociaciones y la consecuencia escrita | S-01 | 1 (Reactivar) y 6 |
| P-27 | MEDIO | Imprimir el estado de cuenta desde el navegador (la exportación sigue diferida) y la orden de pago; CUIT y dirección en la orden impresa | S-12 | 4 y 7 |
| P-28 | MEDIO | Cada total por cuenta lleva a sus pagos; estado vacío real; cuentas inactivas marcadas | S-09 | 7 |
| P-29 | ALTO | «Recibida en parte (10 de 20)», y la fecha de recepción solo cuando está completa | S-06 | 1 |
| P-30 | ALTO | Sin «Nueva orden» para un proveedor inactivo, y «Reactivar» como acción principal | S-01 | 1 |
| P-31 | ALTO | «Seguir editando» y «Salir sin guardar» | S-13 | 1 |
| P-32 | MEDIO | «Eliminar» solo para proveedores sin historia; «Cancelar la orden» a la vista en su ficha (D6 A); eliminar una orden conserva su página (D4 A) | S-13, S-06 | 2 y 4 |
| P-33 | MEDIO | Un solo vocabulario de estados y filtros con conteo; las notas de crédito aparte | S-09 | 2 y 7 |
| P-34 | MEDIO | «Compras y cargos» y «Pagos y créditos»; los mensajes nombran al proveedor; la página 403 en español claro | S-02, S-12 | 0 y 2 |
| P-35 | MEDIO | Llevar a la escala vigente lo que se sale de ella | S-14 | 0 y cada tanda |
| P-36 | ALTO | La confirmación compartida con 16 px, botones de 40 px y 44 en la acción principal, foco visible y el peligro a 7:1 | S-14 | 0 |
| P-37 | ALTO | Las tablas pasan a tarjetas según el espacio disponible, no según el ancho de la ventana | S-14 | 0 |
| P-38 | BAJO | Controles de 44 px con puntero grueso | S-14 | 0 |
| P-39 | MEDIO | El menú se cierra al salir con Tab; el error con texto junto al campo; el filtro elegido con una marca que no sea solo color | S-14 | 0 |
| P-40 | CRÍTICO | Un pago escrito una vez se registra una vez | B-1 | 1 |
| P-41 | MEDIO | Eliminar una orden solo en Borrador y sin facturas | B-2 | B |
| P-42 | MEDIO | Aviso de posible factura repetida | B-3 | 5 |
| P-43 | MEDIO | Número de la orden al guardar | B-5 | B |
| P-44 | MEDIO | Cerrar los cheques heredados con una acción única y auditada, sin pantalla de cheques | B-6 | B |
| P-45 | BAJO | Tanda técnica de defectos menores | B-10 | B |
| P-46 | MEDIO | Paneles del proveedor como `<dialog>` | S-13 | 6 |
| P-47 | MEDIO | Unificar en las piezas canónicas: un resumen de errores, un buscador con lista y una confirmación | — | 0 y purga |
| P-48 | MEDIO | Una sola región viva por página; el conteo fuera de la región que se reemplaza; avisos que no se ocultan solos (la guarda de 4,5 s de la orden va en la tanda 1, por Catálogo A-2); ordenar sin recargar | — | 0, 1, 6 y 7 |
| P-49 | BAJO | Retirar el código muerto y los colores fijos | — | Purga |
| P-50 | — | Decisión | A-3 | — |
| P-51 | — | Decisión | A-4 | — |
| P-52 | — | Decisión | B-8 | — |
| P-53 | — | Decisión | B-11 | — |
| P-54 | MEDIO | Los importes de Cuentas por pagar con el tope del servidor, y el aviso de Clientes B-19 | B-12 | 0 |

## 8. Propuesta visual: wireframes (§27.5)

Bocetos a 1366×768 y 390×844, con la escala vigente aprobada. Las cifras son las de la base de QA cuando se conocen (cobertura.md §4, capturas). «$ ···» marca un valor que no conozco.

### 8.1 Listado de proveedores

Hoy, a 1366:

- «Nuevo proveedor» está en un segundo renglón;
- la columna «Qué le compramos» dice «Sin cargar»;
- la primera fila está en y=381 y se ven 5 filas (`administrador/proveedores/index-activos__d1366.png`).

**1366**

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ( Proveedores )   Órdenes de compra   Facturas y pagos                                         │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ [Buscar: nombre, CUIT, contacto o teléfono ...........................]  [+ Nuevo proveedor]   │
│ ( Con deuda vencida ·· )( Con órdenes esperando ·· )                       (Más filtros ▾)     │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Proveedor ▲▼                    │ Le debés ▲▼  │ Órdenes abiertas│ Teléfono      │ (Calidad 19)│
│                                 │              │                 │               │ (Importar ▾)│
│ Abastecedora Demo Norte S.A.    │ $ 200.400,00 │ 1 esperando     │ 011 4000-0001 │ (Ver) Más ▾ │
│ CUIT 30-00000002-3              │ vencido $ ···│ mercadería      │               │             │
│ Contacto: ···                   │              │                 │               │             │
│ Comercial Álvarez Hermanos D…   │ Sin deuda    │ —               │ 0341 4114-1114│ (Ver) Más ▾ │
│ CUIT 30-31152926-5              │              │                 │               │             │
│ …   la primera fila queda más arriba que hoy (y=381): se mide en la previsualización           │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Mostrando 1-25 de 140                                  ‹ Anterior   Página 1 de 6   Siguiente › │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Más ▾ (fila): Nueva orden · Registrar pago · Editar datos · Desactivar · ─── · Eliminar (solo sin historia)
Sin permiso de Cuentas por pagar: no aparecen la columna «Le debés» ni el filtro «Con deuda vencida» (el servidor no los carga).
Toda la fila abre la ficha, como hoy; el nombre es el enlace y tiene foco visible.
Al guardar un proveedor nuevo se abre su ficha.
Más filtros ▾: Activos 140 · Inactivos 15 · Todos 155. El estado va acá, como en el listado de Clientes.
Los encabezados ▲▼ ordenan con los mismos orderBy y orderDirection de hoy, que Exportar lee (Q-42).
```

**390**

Hoy, la primera tarjeta está en y=711 y el listado mide 8 pantallas.

```
┌──────────────────────────────────────┐
│ ≡  Proveedores               (?) (o) │
│ ( Proveedores )  Órdenes de compra   │
│ Facturas y pagos                     │  las pestañas, de a dos por renglón (#470)
│ [Buscar: nombre, CUIT o contacto   ] │
│ [+ Nuevo proveedor]                  │
│ (Con deuda vencida) (Más filtros ▾)  │
│ (Calidad 19) (Importar/Exportar ▾)   │  franja de herramientas, como en Clientes
├──────────────────────────────────────┤  la primera tarjeta se mide en la previsualización
│ Abastecedora Demo Norte S.A.         │
│ CUIT 30-00000002-3                   │
│ Le debés $ 200.400 · vencido $ ···   │
│ 1 orden esperando mercadería         │
│ Tel. 011 4000-0001                   │
│ (Ver)                       (Más ▾)  │
├──────────────────────────────────────┤
│ Comercial Álvarez Hermanos Demo 114  │
│ …                                    │
└──────────────────────────────────────┘
```

### 8.2 Ficha del proveedor

Hoy, a 1366:

- la acción principal es «Nueva orden» en las tres pestañas, y «Registrar pago» está en «Más»;
- la tarjeta de cifras muestra «Total en órdenes»;
- «Qué le compramos» queda en y=1006 (`administrador/proveedores/ficha-con-deuda-3__d1366.png`).

**1366**

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Proveedores                                                                                  │
│ Abastecedora Demo Norte S.A.   • Activo                              [+ Nueva orden]  (Más ▾)  │
│ CUIT 30-00000002-3 · Tel. 011 4000-0001 · demo.norte@ejemplo.test · Contacto: ···              │
│ ┌──────────────────────────────┬──────────────────────────────┬──────────────────────────────┐ │
│ │ Le debés                     │ Vencido                      │ Órdenes abiertas             │ │
│ │ $ 200.400,00                 │ $ ···                        │ 1 esperando mercadería       │ │
│ │ Facturas sin pagar $ 239.600 │ en ·· facturas               │ OC-2026-0903 · llega 15/01   │ │
│ │ A favor tuyo $ 39.200 (Usar) │ (Pagar lo vencido)           │ (Recibir)                    │ │
│ └──────────────────────────────┴──────────────────────────────┴──────────────────────────────┘ │
│ ( Resumen )   Órdenes de compra (1)   Cuenta corriente                                         │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ ! Falta la dirección.   (Cargar la dirección)                                                  │
│ Pendiente con este proveedor                                                                   │
│   Factura A-0001-00000101 · vence 15/01 · saldo $ 81.000,00                         (Pagar)    │
│   Factura A-0001-00000102 · vence 20/01 · saldo $ 61.800,00                         (Pagar)    │
│   OC-2026-0903 · confirmada · faltan 6 unidades                                     (Recibir)  │
│   Nota de crédito NC-··· · $ 19.200,00 sin usar                                     (Usar)     │
│   (Ver todo en Cuenta corriente ›)                                                             │
│ Qué le compramos (··· productos)                                        (+ Agregar productos)  │
│   Calefactor a cuarzo · CFPREV-VTA-IGUAL · stock ·· · costo $ 1.500,00           (Editar ›)    │
│ ▸ Dirección y notas                                                                            │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Más ▾: Registrar pago · Cargar factura o nota · Adelantar dinero · Imprimir estado de cuenta · ─── · Editar datos · Desactivar
En la pestaña Cuenta corriente, la principal es [Registrar pago] y «Nueva orden» pasa a «Más».
Proveedor inactivo: chip «Inactivo», franja «No se le pueden hacer órdenes nuevas. Lo pendiente se sigue recibiendo y pagando.»,
  la principal es [Reactivar] y no se ofrece «Nueva orden».
Gerente sin Cuentas por pagar (si no se aprueba A-3): no se cargan «Le debés» ni «Vencido»; quedan «Órdenes abiertas» y «Total en órdenes $ 9.000».
```

**390**

Hoy, «Le debés» queda en y≈600 y la tabla de productos en y=1696 (exploración de Proveedores; el barrido mide otra cosa, la primera fila de la página, en y=1.453). A 390, la barra de pestañas empieza desplazada y «Resumen» queda fuera de la pantalla (P-13).

```
┌──────────────────────────────────────┐
│ ‹ Proveedores                        │
│ Abastecedora Demo Norte S.A.         │
│ • Activo · CUIT 30-00000002-3        │
│ Tel. 011 4000-0001 (llamar)          │
│ [+ Nueva orden]             (Más ▾)  │
│ Le debés              $ 200.400,00   │
│ A favor tuyo $ 39.200        (Usar)  │
│ Vencido $ ···               (Pagar)  │
│ 1 orden esperando         (Recibir)  │
│ ( Resumen ) Órdenes  Cuenta corr. ›  │  empieza mostrando «Resumen»
├──────────────────────────────────────┤
│ Pendiente con este proveedor         │
│ Factura A-0001-00000101              │
│ vence 15/01 · $ 81.000,00   (Pagar)  │
│ OC-2026-0903 · faltan 6   (Recibir)  │
│ …                                    │
└──────────────────────────────────────┘
```

### 8.3 La orden de compra con su recepción

Hoy, la ficha dice «Orden OC-2026-0903 · Confirmada», con «Recibir mercadería» y «Más», y «Fecha de recepción: Todavía no se recibió». La factura vinculada, de $ 36.300, no aparece (`administrador/ordenes/ficha-confirmada-3__d1366.png`).

**1366**

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a las órdenes de Abastecedora Demo Norte                                              │
│ Orden OC-2026-0903 · Abastecedora Demo… ›  [Recibir mercadería] (Cancelar la orden) (Más ▾)    │
│ 1 Pedida 30/12 ── 2 Mercadería: falta todo ── 3 Factura A-0003-00009031 ── 4 Pago              │
│   (mandada 30/12)   (0 de 6)  ◄ paso actual   $ 36.300,00 (Ver)              se deben $ 36.300 (Pagar) │
│ ! La factura suma $ 36.300,00 y la orden $ 9.000,00. Revisá si corresponde a esta orden.       │
├──────────────────────────────────────────────────────────────┬─────────────────────────────────┤
│ Productos                                                    │ Importes                        │
│ Producto              Pedidas Recibidas Faltan  Precio  Subtotal │ Subtotal        $ 9.000,00   │
│ Calefactor a cuarzo      6        0       6   $ 1.500  $ 9.000 │ IVA incluido    $ 1.561,98   │
│ CFPREV-VTA-IGUAL                                             │ Total           $ 9.000,00      │
│                                                              │ Emitida 30/12 · llega 15/01/27  │
│                                                              │ ▸ Observaciones                 │
└──────────────────────────────────────────────────────────────┴─────────────────────────────────┘
Más ▾: Editar (en Borrador o Enviada) · Marcar como confirmada · Marcar en tránsito (Q-42) · Imprimir
       · ─── · Eliminar (solo en Borrador; abre su página, D4 A)
«Cancelar la orden» va a la vista mientras la orden se puede cancelar, como pedía D6 A. Su diálogo dice
  que lo recibido queda en el stock (Q-23).
Principal según el paso:
  Borrador ─▶ [Mandar al proveedor] · Enviada o Confirmada ─▶ [Recibir mercadería]
  · Recibida sin factura ─▶ [Cargar la factura] · con saldo ─▶ [Pagar $ …] · pagada ─▶ sin principal
Gerente: los pasos 3 y 4 dicen «Lo carga Administración», sin importes ni acción. Con A-3, los ve sin poder pagar.

Modo recepción (en la misma pantalla, como hoy):
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ Recibir mercadería · OC-2026-0903                                                     (Cerrar) │
│ Producto              Pedidas   Ya recibidas   Faltan   Llegaron ahora                         │
│ Calefactor a cuarzo      6           0           6      [ 8 ]  (Todo lo que falta)             │
│   ! Escribiste 8 y faltan 6. Si llegaron de más, cargá 6 y avisale al proveedor.               │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Corregí la cantidad marcada para seguir          (Cerrar sin recibir)  [Confirmar recepción]   │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Después de confirmar: «Mercadería recibida: entraron 6 unidades al stock.» El paso 2 dice «Recibida 31/12»
y la principal pasa a [Cargar la factura] (o a [Pagar], si la factura ya está cargada).
```

**390**

Hoy, en modo recepción, la barra fija mide 235 px y tapa el primer campo (P-11).

```
┌──────────────────────────────────────┐
│ ‹ Órdenes de Abastecedora…           │
│ Orden OC-2026-0903                   │
│ Abastecedora Demo Norte S.A. ›       │
│ 1 Pedida 30/12 (mandada)      [ok]   │
│ 2 Mercadería: falta todo (0 de 6) ◄  │
│ 3 Factura A-0003-… $ 36.300   (Ver)  │
│ 4 Pago: se deben $ 36.300            │
│ [Recibir mercadería]        (Más ▾)  │
│ (Cancelar la orden)                  │
├──────────────────────────────────────┤
│ Calefactor a cuarzo                  │
│ Pedidas 6 · Recibidas 0 · Faltan 6   │
│ $ 1.500 · subtotal $ 9.000           │
│ Total $ 9.000,00                     │
└──────────────────────────────────────┘
Modo recepción:
┌──────────────────────────────────────┐
│ Calefactor a cuarzo · faltan 6       │
│ Llegaron ahora [ 6 ]  (Todo)         │
│ …                                    │
├──────────────────────────────────────┤
│ Entran 6       [Confirmar recepción] │  barra de una línea
└──────────────────────────────────────┘
```

### 8.4 Cargar la factura del proveedor

Hoy, a 1366:

- el título dice «Nuevo comprobante de …» y el tipo se elige con radios;
- «Vencimiento» queda debajo de la barra fija;
- Neto e IVA vienen vacíos aunque llegue la OC (`administrador/cxp/nuevo-comprobante-3__d1366.png`; captura `a3b/desde-oc/02`).

**1366**

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a la orden OC-2026-0903                                                               │
│ Cargar factura de Abastecedora Demo Norte S.A. · CUIT 30-00000002-3                            │
├──────────────────────────────────────────────────────────┬─────────────────────────────────────┤
│ Tipo    ( Factura )( Nota de crédito )( Nota de débito ) │ Orden OC-2026-0903       (cambiar ▾)│
│ Número  [ A-0003-00009031                     ]          │ Total de la orden     $ 9.000,00    │
│         Como figura en el papel                          │ IVA incluido          $ 1.561,98    │
│ Fecha   [ 31/12/2026 ]                                   │ Lo recibido (0 de 6)  $ 0,00        │
│ Vence   [ 30/01/2027 ]  (Contado)(A 30 días)(A 60 días)  │ (Usar los importes de la orden)     │
│ Neto    [ 7.438,02      ]                                │                                     │
│ IVA     [ 1.561,98      ]   Sin IVA, escribí 0           │ La factura suma $ 9.000,00:         │
│ ▸ Observaciones                                          │ igual que la orden.                 │
├──────────────────────────────────────────────────────────┴─────────────────────────────────────┤
│ Total de la factura  $ 9.000,00                          (Cancelar)  [Registrar la factura]     │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Al salir del número, si hay uno parecido del mismo proveedor: «Ya cargaste B-8-9031 el 12/12 por $ 9.000 (Ver)».
Si un importe es ambiguo («18.150»), el aviso va junto al campo y el total muestra «—».
Sin orden (entrando desde Facturas y pagos): el primer campo es «Proveedor [Buscar…]»; la columna derecha
  no aparece y «Orden de compra (opcional)» es un campo más.
Nota de crédito: no se piden «Vence» ni «Orden»; al registrarla, si hay facturas con saldo, se abre «Usar la nota de crédito».
Al guardar: vuelve a la orden, con el paso 3 completo; si no había orden, al detalle de la factura con (Pagar).
```

**390**

```
┌──────────────────────────────────────┐
│ ‹ Volver a la orden                  │
│ Cargar factura de                    │
│ Abastecedora Demo Norte S.A.         │
│ CUIT 30-00000002-3                   │
│ ▸ Importes de la orden ($ 9.000,00)  │  plegado; adentro, «Usar los importes»
│ (Factura)(N. de crédito)(N. de déb.) │
│ Número [                           ] │
│ Fecha  [ 31/12/2026 ]                │
│ Vence  [            ]                │
│ (Contado)(A 30 días)(A 60 días)      │
│ Neto   [            ]                │
│ IVA    [            ]                │
│ ▸ Observaciones                      │
├──────────────────────────────────────┤
│ $ 9.000,00    [Registrar la factura] │  barra de una línea
└──────────────────────────────────────┘
```

### 8.5 Registrar pago

Hoy, a 1366:

- dice «Le debés $ 239.600,00 en 4 comprobantes», mientras la ficha dice $ 200.400;
- no menciona la nota de crédito ni el adelanto;
- muestra «Origen de los fondos: Elegí un origen…»;
- la fecha queda debajo de la barra (`administrador/cxp/pagar-3__d1366.png`).

**1366**

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a la cuenta corriente                                                                 │
│ Pagar a Abastecedora Demo Norte S.A. · CUIT 30-00000002-3      ( Pagar facturas | Adelantar dinero ) │
│ Le debés $ 200.400,00  =  facturas sin pagar $ 239.600,00  −  a favor tuyo $ 39.200,00          │
│ ┌────────────────────────────────────────────────────────────────────────────────────────────┐ │
│ │ Tenés $ 39.200,00 a favor. Usalo antes de pagar para no pagar de más.                      │ │
│ │   Nota de crédito NC-··· · $ 19.200,00                             (Usar en facturas)      │ │
│ │   Adelanto del ··/12 · $ 20.000,00                                 (Usar en facturas)      │ │
│ └────────────────────────────────────────────────────────────────────────────────────────────┘ │
├───────────────────────────────────────────────────────────────┬────────────────────────────────┤
│ Qué facturas pagás                     (Marcar las vencidas)  │ Cómo pagás                     │
│ [x] A-0001-00000101 · vence 15/01 · $ 81.000  [ 81.000,00 ]   │ (Transferencia)(Efectivo)      │
│ [ ] A-0001-00000102 · vence 20/01 · $ 61.800  [           ]   │ (Cheque)(Otro)                 │
│ [ ] A-0003-00009031 · vence 27/01 · $ 36.300  [           ]   │ Sale de [ Elegí la cuenta ▾  ] │
│ [ ] ···             · vence ···   · $ ···     [           ]   │   (+ Crear otra cuenta)        │
│     [x] = pagar el saldo; el importe se puede cambiar         │ Fecha  [ 31/12/2026 ]          │
│                                                               │ Referencia [              ]    │
│                                                               │ ▸ Observaciones                │
├───────────────────────────────────────────────────────────────┴────────────────────────────────┤
│ Total del pago  $ 81.000,00                     (Cancelar)  [Registrar pago de $ 81.000,00]     │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
«Usar en facturas» abre «Usar saldo a favor» (su propia operación) y vuelve acá con los saldos nuevos.
«Sale de» viene elegida solo si hay una sola cuenta activa. Con varias, la última que usaste va primera y marcada, sin elegir.
  «+ Crear otra cuenta» abre un diálogo chico (nombre, tipo y código, que se sugiere y se puede cambiar) y deja la cuenta nueva elegida.
Con «Efectivo»: «Este pago no sale de la Caja de ventas.» (ver B-7).
Modo «Adelantar dinero»: en lugar de la tabla aparece «Importe [ ]», con la misma columna «Cómo pagás»; envía a Registrar anticipo, como hoy.
Después: «Pago n.º 12 registrado: $ 81.000,00 a Abastecedora Demo Norte S.A.» · (Imprimir orden de pago) · (Volver a la cuenta corriente).
```

**390**

Hoy, el formulario mide 3,4 pantallas; la factura elegida queda en y=1373, el origen en y=2310, y la barra ocupa unos 200 px (cobertura.md §4).

```
┌──────────────────────────────────────┐
│ ‹ Volver a la cuenta corriente       │
│ Pagar a Abastecedora Demo Norte S.A. │
│ CUIT 30-00000002-3                   │
│ (Pagar facturas | Adelantar dinero)  │
│ Le debés $ 200.400,00                │
│ Tenés $ 39.200 a favor:              │
│  Nota de crédito $ 19.200    (Usar)  │
│  Adelanto $ 20.000           (Usar)  │
├──────────────────────────────────────┤
│ [x] A-0001-00000101                  │  la factura de origen, primera
│     vence 15/01 · $ 81.000,00        │
│     Pago [ 81.000,00 ]               │
│ [ ] A-0001-00000102                  │
│     vence 20/01 · $ 61.800,00        │
│ …                                    │
├──────────────────────────────────────┤
│ Cómo pagás (Transf.)(Efectivo)(…)    │
│ Sale de [ Elegí la cuenta    ▾]      │
│ Fecha [ 31/12/2026 ]                 │
│ ▸ Referencia y observaciones         │
├──────────────────────────────────────┤
│ $ 81.000,00       [Registrar pago]   │  barra de una línea
└──────────────────────────────────────┘
```

### 8.6 Facturas y pagos, a 1366

Hoy, a 1366, la primera fila está en y=490 y se ven dos filas. La búsqueda es solo por número y los filtros no tienen conteos (`administrador/cxp/index__d1366.png`).

```
Facturas
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│  Proveedores   Órdenes de compra  ( Facturas y pagos )                                         │
│  ( Facturas )   Pagos hechos   Por proveedor                                                   │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Le debés $ ···  ·  Vencido $ ···  ·  Vence en 7 días $ ···  ·  A favor sin usar $ ···         │
│ [Buscar: número o proveedor ........] (Más filtros ▾) (Cargar factura o nota) [Registrar pago] │
│ ( Por pagar ·· )( Vencidas ·· )( Pagadas )( Todas )                                            │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Vence ▲        │ Comprobante              │ Proveedor ›                    │ Saldo        │         │
│ vencida (··)   │ Factura A-···            │ Industrias Pérez Demo 5        │ $ 30.250,00  │ (Pagar) Más ▾ │
│ 15/01          │ Factura A-0001-00000101  │ Abastecedora Demo Norte S.A.   │ $ 81.000,00  │ (Pagar) Más ▾ │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Fila › Más ▾: Ver el comprobante · Cuenta corriente · Ficha del proveedor.  Barra › Adelantar dinero, también desde «Más».
Más filtros ▾: Sin pagar · Pago parcial (por separado, Q-42) · Notas de crédito sin usar · Anuladas · Proveedor (buscador).

Pagos hechos (antes, Tesorería)
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│  Facturas  ( Pagos hechos )  Por proveedor                                                     │
│ Período ( Este mes )( Mes pasado )  Desde [ 01/12/2026 ]  Hasta [ 31/12/2026 ]  (Ver)          │
│ Salió en diciembre $ 315.950,00 · por cuenta: Banco $ ··· · Efectivo $ ··· · Mercado Pago $ ···│
│ Registro administrativo: no mueve la Caja de ventas.                                           │
│ [Buscar: proveedor o referencia ......]                           (Más ▾: Cuentas de pago)     │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Fecha │ Qué            │ Proveedor ›                   │ Cuenta        │ Importe      │        │
│ ··/12 │ Pago n.º 12    │ ···                           │ ···           │ $ 470,00     │ (Ver)  │
│ ··/12 │ Adelanto n.º 4 │ Industrias Pérez Demo 5       │ ···           │ $ 15.000,00  │ (Ver)  │
│ ··/12 │ Pago n.º ··    │ ··· (anulado)                 │ ···           │ $ ···        │ (Ver)  │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Cada total por cuenta filtra la lista. «Cuentas de pago» abre la lista de orígenes, con «Nueva» y «Editar» en <dialog>.
El total de diciembre ($ 315.950) es el que se verificó en Tesorería. «Pagos hechos» pide `tesoreria.view`, como hoy Tesorería.
```

### 8.7 Usar saldo a favor, a 1366

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a Registrar pago                                                                      │
│ Usar la nota de crédito NC-··· de Abastecedora Demo Norte S.A.        Disponible $ 19.200,00   │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Factura              │ Vence  │ Saldo        │ Usás                                            │
│ A-0001-00000101      │ 15/01  │ $ 81.000,00  │ [ 19.200,00 ] (Completar)   sugerido: la más vieja │
│ A-0001-00000102      │ 20/01  │ $ 61.800,00  │ [           ] (Completar)                       │
├────────────────────────────────────────────────────────────────────────────────────────────────┤
│ Usás $ 19.200,00 · queda sin usar $ 0,00                  (Cancelar)  [Usar $ 19.200,00]        │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
Es la misma vista para un adelanto («Usar el adelanto del …»). Cada tipo envía a su acción de hoy y vuelve a donde vino.
```

## 9. Plan de implementación por tandas

Cada tanda es una PR, con QA a 390 y 1366 de lo que cambia, más los anchos de la matriz de STANDARD §15 donde corresponda. Las pruebas que fijan la interfaz de hoy se actualizan en la tanda que las alcanza, conservando lo que protegen y anotando el motivo (A-5). Antes de cada fusión se levanta la previsualización en la instancia temporal de la tarea. Los documentos de esta carpeta viajan con la primera tanda, porque una PR solo de documentos no se abre.

| Tanda | Contenido | Depende de | Riesgo | Pruebas versionadas que cambian |
|---|---|---|---|---|
| **0. Compartido** (coordinador) | **Piezas de todo el ERP:**<br>• la barra fija con el alto reservado al desplazar y una sola línea a 390 (P-11);<br>• la confirmación compartida legible (P-36);<br>• las tablas que pasan a tarjetas por el espacio del contenedor (P-37);<br>• 44 px con puntero grueso (P-38);<br>• el menú «Más» que se cierra al salir con Tab y el filtro elegido con marca (P-39);<br>• el conteo de la búsqueda en vivo como región de estado (P-48);<br>• un resumen de errores común, que promueve el de Cuentas por pagar (P-47);<br>• la página 403 en español claro (P-34);<br>• lo que falta de la tanda 0 de Clientes (28/12): `erp-detalle`, la regla única de foco, el peligro a 7:1 y `min-block-size` en `input-erp` y `btn-erp-*`, una sola vez para los dos módulos;<br>• el aviso del tope de importes (Clientes B-19), con el tope del servidor en Cuentas por pagar (B-12, P-54).<br>Registro en el catálogo de componentes | A-5 | **Medio**: toca todo el ERP. QA de las pantallas de referencia de Ventas, Inventario, Clientes y Caja | Harness `e2e-js` entero; `confirm-modal-dialog.spec.js`; `AccesibilidadEstructuraContractTests`; `LandmarksNombreUnicoContractTests` (si se usa `<search>`); `ListadosEstadoActividadHttpTests`; `UI-COMPONENT-REGISTRY.md` |
| **1. Lo que hoy causa errores** | **Ningún cambio de regla:**<br>• B-1, un pago una vez, en los cuatro formularios de dinero, con el aviso de pago reciente (P-40);<br>• la recepción sin correcciones silenciosas y con Esc (P-15);<br>• el producto repetido sin pisar el precio (P-16);<br>• la fecha de emisión (P-18) y el aviso de descuento (P-19);<br>• el aviso al salir de la orden (P-05);<br>• el aviso de importe ambiguo y el total «—», con importes `inputmode="decimal"` (P-17);<br>• «Recibida en parte» (P-29);<br>• sin «Nueva orden» para un inactivo, con «Reactivar» por el POST nuevo que cambia solo el estado (P-30, P-26, S-01);<br>• las advertencias de la orden que no se borran solas (Catálogo A-2, P-48);<br>• los verbos del descarte (P-31) | 0 | **Medio**: toca formularios de dinero sin cambiar sus POST, y suma el POST de activar o desactivar | `cxp-envios.spec.js`, `cuentas-por-pagar-flujo.spec.js`, `compras-caja-envio-involuntario.spec.js`, `ordencompra-recepcion-enteros.spec.js`, `ordencompra-ui2.spec.js`, `compras-avisos-error.spec.js`, `OrdenCompraUiContractTests`, `CuentaPorPagarUiContractTests`, `ProveedorModuloContractTests`, `OrdenCompraRecepcionEnterosHttpTests`; `ProveedorServiceTests`; **nuevas**: Atrás y reenviar en Pagar, Anticipar, Aplicar anticipo y Aplicar nota de crédito, y desactivar y reactivar sin tocar las asociaciones. Por el POST nuevo: `inventario-acciones-mutantes.json` regenerado y `AutorizacionMutantesSinEfectosHttpTests` |
| **2. Una deuda, la vuelta al lugar y los menús** | **Textos, vuelta y menús:**<br>• S-02, un solo «Le debés», con sus lecturas (D11 A);<br>• S-11, la vuelta al lugar, con `returnUrl` local validado y la memoria de filtros de `modulo-tabs.js`;<br>• S-13: menús que no ofrecen lo imposible, la página de eliminar orden con la escala y la vuelta al lugar (D4 A) y mensajes con nombre;<br>• el vocabulario de estados (P-33) y los textos (P-34);<br>• la ficha del proveedor recién creado (P-10) | 1 | **Bajo a medio** | `PlanillasHttpTests` (el destino después de crear), `CuentaPorPagarUiContractTests`, `OrdenCompraUiContractTests`, `TesoreriaUiContractTests`, `ProveedorModuloContractTests`, `compras-avisos-error.spec.js`, `cuentas-por-pagar-flujo.spec.js`, `ordencompra-doble-envio.spec.js`, `AyudaRotulosTests`, `AyudaCatalogoTests`; **nuevas**: «Le debés» igual en las cinco pantallas, y el `returnUrl` que rechaza una dirección externa |
| **3. Pagar** | **El pago, sin cambiar ningún cálculo** (cambia la respuesta de `Tesoreria/Guardar`, para el diálogo):<br>• S-03: lo que está a favor arriba, la cuenta de pago elegida solo si hay una activa, crearla en un diálogo con el código a la vista (D10 B), el modo «Adelantar dinero» y el importe en el botón;<br>• S-04, el buscador de proveedor en el pago, el comprobante y el adelanto (A-1);<br>• S-10(b), una vista «Usar saldo a favor»;<br>• el aviso de efectivo (B-7) | 1, 2, A-1 | **Alto**: es dinero | `cxp-envios.spec.js` (26 casos), `cuentas-por-pagar-flujo.spec.js`, `compras-caja-envio-involuntario.spec.js`, `CuentaPorPagarUiContractTests`, `CuentaPorPagarHttpTests`, `TesoreriaUiContractTests`, `TesoreriaServiceTests`; se corren sin cambios `CuentaPorPagarServiceTests` y `CuentaPorPagarSqlServerTests`; **nuevas**: la vuelta al pago con los saldos nuevos, y las dos claves de la página de pago |
| **4. La orden de compra** | **Armar, mandar y recibir:**<br>• S-07: productos arriba, líneas editables, asociar un producto en el lugar con un endpoint nuevo, el buscador de proveedor con «Tienen este producto» y cambiar de proveedor sin borrar;<br>• S-06 (A-2): «Mandar al proveedor», recibir desde Enviada si lo aprobás, «Marcar en tránsito» en «Más» (Q-42), «Cancelar la orden» a la vista en la ficha (D6 A) y Eliminar con su página (D4 A);<br>• el costo de compra según A-4;<br>• la orden impresa con CUIT y dirección | 1, 2, A-2, A-4 | **Medio** | `ordencompra-ui2.spec.js`, `ordencompra-doble-envio.spec.js`, `ordencompra-recepcion-enteros.spec.js`, `compras-avisos-error.spec.js`, `glob03b-handlers.spec.js`, `OrdenCompraUiContractTests`, `OrdenCompraControllerMensajesTests`, `OrdenCompraBacklogHttpTests`, `OrdenCompraServiceTests` (con `.CambioDeProveedor` y `.ProveedorInactivo`), `ComprasStockCamposValidacionHttpTests`, `OrdenCompraRecepcionSqlServerTests` (con A-2), `ProductoGetJsonPermisoContractTests`. Por el endpoint nuevo: `inventario-acciones-mutantes.json` regenerado y `AutorizacionMutantesSinEfectosHttpTests` |
| **5. El hilo de la compra y el comprobante** | **La compra de punta a punta:**<br>• S-05: el recorrido en la ficha de la orden, la comparación entre factura y orden, «Cargar la factura» con los importes sugeridos, «Pagar» desde la orden y el filtro «Para facturar»;<br>• S-10(a), el comprobante en el orden del papel, con botones de plazo, la nota de crédito sin vencimiento y el aviso de factura repetida (B-3);<br>• S-10(c), el detalle con las acciones arriba y «Pago n.º» | 3, 4 | **Medio** | `CuentaPorPagarUiContractTests` (el total sigue sin escribirse), `cxp-envios.spec.js`, `cuentas-por-pagar-flujo.spec.js`, `CuentaPorPagarHttpTests`, `OrdenCompraUiContractTests`; **nuevas**: los comprobantes de una orden y el filtro «Para facturar» |
| **6. El proveedor** | **Ficha, listado y paneles:**<br>• S-01, la ficha como lugar de trabajo;<br>• S-15, el listado «como Inventario», con deuda y órdenes abiertas;<br>• los paneles a `<dialog>`, con `modal-form-base.js`, que comparte Clientes;<br>• Calidad de datos abre la edición (P-09);<br>• el panel más corto (P-14) | 2, A-3 | **Medio**: lecturas por fila y un panel compartido | `ProveedorModuloContractTests`, `ProveedorDetailsIndicadoresPermisoHttpTests`, `ProveedorIndexErrorCargaHttpTests`, `ProveedorServiceTests`, `ListadosEstadoActividadHttpTests`, `PlanillasHttpTests.Subir`, `AyudaRotulosTests`, `AyudaCatalogoTests`, `e2e-ayuda/capturas.spec.js`. Por el panel compartido con Clientes: `glob03b-cliente.spec.js`, `cliente-wizard-nuevo.spec.js`, `escape-atributos.spec.js` y `confirm-modal-dialog.spec.js` |
| **7. Facturas y pagos, y la cuenta corriente** | **La pestaña nueva:**<br>• S-09 (A-1): tres subpestañas; «Pagos hechos», con `tesoreria.view`, la lista de pagos y adelantos; las cuentas de pago en diálogo; la pestaña visible con cualquiera de los dos permisos, y `/Tesoreria` que redirige;<br>• S-12: la cuenta corriente con lo que está a favor, período y páginas, y la impresión del estado de cuenta desde el navegador y de la orden de pago;<br>• P-28 | 2, 3, A-1 | **Medio a alto**: es el cambio de navegación más visible | `NavegacionModulosTests`, `TesoreriaUiContractTests`, `TesoreriaServiceTests`, `CuentaPorPagarUiContractTests`, `cuentas-por-pagar-flujo.spec.js`, `cxp-envios.spec.js`, `RutasSinVistaRetiradasHttpTests`, `AyudaCatalogoTests`, `e2e-ayuda/capturas.spec.js`; **nuevas**: la lista de pagos con sus filtros, los permisos por bloque (`tesoreria.view`) y `NavegacionModulos` con un rol a medida de cada lado |
| **Purga** (`purga-segura`) | Código muerto (P-49), las piezas duplicadas que queden (P-47), los formularios y pasos retirados que ya solo redirigen | Las anteriores | **Bajo a medio** | `inventario-acciones-mutantes.json` regenerado con `BURY_INVENTARIO_OUT`, `AutorizacionMutantesSinEfectosHttpTests` |

**Orden:**
1. **La tanda 0 va primero:** la barra fija y la confirmación afectan todas las pantallas del módulo.
2. **La tanda 1 corrige lo que hoy produce errores**, sin esperar al rediseño: el pago duplicado, la recepción, el precio pisado y la orden perdida.
3. **Las tandas 3, 4 y 6 pueden hacerse en paralelo**, en worktrees propios, una vez fusionada la 2. Tocan archivos distintos: pago, orden y proveedor. Igual son tres PR, una por tanda.
4. **La 5 espera a la 3 y a la 4**, porque une la orden con la factura y el pago.
5. **La 7 va al final:** es el cambio más visible y depende de A-1.

**Tandas del bloque B:**
- B-1 viaja en la tanda 1, B-3 (el aviso) en la 5, B-7 en la 3 y B-12 en la 0.
- B-2, B-4, B-5 y B-10 forman una tanda técnica que puede ir en paralelo con la 2.
- B-6 puede ir con la tanda técnica, si la aprobás. B-8 queda como está (D9 A).
- B-9 no se hace por ahora.

### 9.1 Ejecución

- **Tandas 0 y 1** (2026-12-31, rama `task/ux-proveedores`): hechas en una sola PR, porque la 1 usa las piezas de la 0 y las dos se validaron juntas en la misma instancia. Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tandas 0 y 1».
- **P-11:** la barra reserva su alto medido y, con cancelar y la acción, los dos botones van en un renglón si entran (a 390 entran; a 360, Pagar y Anticipar siguen en dos). Con más botones (recepción, Confirmación de Ventas) se mantiene el reparto de a 9rem.
- **P-47, en parte:** el resumen común lo usan Cuentas por pagar, Tesorería y la orden de compra, que muestra solo el resumen del servidor. `.prov-summary` y `.prod-form__resumen` quedan para la purga. «Anular pago» todavía no lo usa: va con la tanda 5.
- **`erp-detalle`** (de la tanda 0 de Clientes) pasa a la tanda 5, donde se rehace el detalle del comprobante.
- **La QA de la tanda** encontró y corrigió, en las piezas compartidas, la página que se corría al seguir un enlace (`#main-content` sin `position: relative`), la tarjeta genérica con zoom en los listados y el foco bajo una barra que aparece junto con él.
- **Formato de la tabla de Clientes** (2026-12-31, pedido del propietario, misma rama): las 16 tablas del menú con el formato del listado de Clientes. Detalle: historial de STATUS, «Proveedores / Tablas con el formato de Clientes». Para la tanda 6, S-15 («el listado como Inventario») queda en el formato de Clientes, el pedido más nuevo del propietario: esa tanda suma la deuda y las órdenes abiertas sobre este listado.
- **Las medidas de §8** (clics y pasos) se repiten en las tandas que cambian esos recorridos (3 a 7); la 0 y la 1 no los cambian.
- **Tanda 2** (2027-01-01, rama `task/ux-proveedores-t2`): hecha con tres ejecutores en paralelo sobre piezas comunes del coordinador (`ObtenerDeudaAsync` y `_LeDebes`, `VueltaAlLugar` y `_VolverAlLugar`, `redirectUrl` en `modal-form-base.js`). Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tanda 2». Aceptada por el propietario el 2027-01-02.
- **Tanda técnica** (2027-01-01, rama `task/prov-tecnica`, otra sesión en paralelo con la tanda 2 y después sobre ella): B-2, B-4, B-5, B-6 y B-10, y el aviso de B-7 en Tesorería. Suma la pieza común de las tandas 3 a 5: el buscador de proveedor (`_BuscadorProveedor`, `proveedor-buscador.js` y `GET /api/proveedores/buscar`), sobre un motor de sugerencias que sale de `localidad-buscador.js` (`erp-sugerencias.js`). Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tanda técnica». Aceptada por el propietario el 2027-01-02.
- **Reparto de las tandas 3 a 7** entre las dos sesiones: una hace la 3 (pagar) y la 6 (la ficha y el listado del proveedor); la otra, la 4 (la orden) y la 5 (el hilo de la compra y el comprobante). La 7 y la purga, la que termine primero, avisando antes. Cada una en su PR; lo compartido lo resuelve, entrada por entrada, la que fusiona segunda.
- **Tanda 6** (2027-01-01, rama `task/ux-proveedores-t6`): hecha con tres ejecutores en paralelo (listado, ficha y paneles) sobre lecturas comunes del coordinador (`ObtenerDeudaPorProveedorAsync` y `ObtenerOrdenesAbiertasAsync`). Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tanda 6». Quedan: ordenar el listado por «Le debés», «Imprimir estado de cuenta» (tanda 7) y leer la deuda solo de la página (hoy, la de todos en cada carga). Aceptada por el propietario el 2027-01-02.
- **Quedan de la tanda 2 para la 3 y la 5:** la vuelta en Anular (comprobante, pago y anticipo) y la columna Proveedor del listado de Cuentas por pagar con nombres largos.
- **Tanda 3** (2027-01-01, rama `task/ux-proveedores-t3`, sobre la técnica): hecha con dos ejecutores en paralelo (el pago y la ventana de Tesorería) sobre piezas comunes del coordinador. La vuelta en Anular no entró: pasa a la 5, con el detalle. La columna Proveedor del listado pasa a la 7. Medidas de §8: usar un adelanto y pagar la diferencia, 4 clics y 4 pantallas con una sola cuenta (6 clics con varias); pagar con una cuenta que no existe, 4 clics, 2 pantallas y una ventana. Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tanda 3». Aceptada por el propietario el 2027-01-02.
- **Tandas 4 y 5** (2027-01-01, rama `task/ux-proveedores-t45`): hechas con tres ejecutores en paralelo (el formulario de la orden; la ficha, el listado y la recepción; el comprobante) e integradas en una PR, porque la 5 une la orden con la factura. A-2, A-4 y el aviso de B-3 aplicados. Detalle, medidas y validación: historial de STATUS, «Proveedores / Rediseño integral — tandas 4 y 5». De lo anotado más arriba para la 5: «Anular» (el comprobante, el pago, el anticipo y las aplicaciones) usa el resumen común y conserva la vuelta al lugar, hecho en esta rama después de la 3 porque comparte `_CxpAnular` y el controlador; `erp-detalle` no se promovió: el detalle del comprobante se rehízo en su hoja (`cuentaporpagar.css`), sin otro módulo que lo necesite. Aceptadas por el propietario el 2027-01-02.
- **Tanda 7** (2027-01-02, rama `task/ux-proveedores-t7`, sobre las tandas 4, 5 y 6): hecha con tres ejecutores en paralelo (Pagos hechos; Facturas y Por proveedor; la cuenta corriente y la orden de pago) sobre lo común del coordinador (la pestaña «Facturas y pagos», «Pago n.º» y «Adelanto n.º», y la cuenta corriente en archivos propios). Detalle y validación: historial de STATUS, «Proveedores / Rediseño integral — tanda 7». Decisiones al integrar: «Imprimir estado de cuenta» queda junto al período y no en el «Más» del encabezado; «Antigüedad de deuda» pasa a «Ver por antigüedad»; «adelanto» y «cuenta de pago» en todo lo que ve la persona; el recorrido de la deuda explica «Más filtros» sin abrirlo (Driver.js no sube el globo sobre un `popover`); y la ficha sigue leyendo la deuda dos veces (encabezado y cifras), porque juntarlas cambia el contrato de la tanda 6 por poco. Quedan para la aceptación del propietario: la lista larga de «Comprobantes con saldo» antes de los movimientos, el título «Pagar a …» en «Adelantar dinero» y el desglose repetido de «Saldos». Aceptada por el propietario el 2027-01-02.
- **Purga** (2027-01-02, rama `task/ux-proveedores-purga`, sobre la tanda 7): código muerto del formulario de la orden, una sola confirmación de los cambios de estado (la ficha pasa a `data-confirm-*`, como la fila), el CUIT y la dirección para imprimir en un helper y los rótulos de la fila desde `OrdenCompraAccionesUi`. Quedan, con su motivo, los `!important` y los `rose-*` (no son deuda), `.prov-summary` (compartido con Clientes, en pausa), los GET que redirigen y lo transversal. Detalle: historial de STATUS, «Proveedores / Rediseño integral — purga».

## 10. Pruebas y QA por tanda

- **Durante el desarrollo:** el build y las clases de prueba de lo tocado, filtradas por nombre. La suite completa la corre el CI.
- **Harness `e2e-js`:** entero antes del push cuando la tanda toca componentes, textos o atributos compartidos (tandas 0, 1, 2, 3 y 6).
- **QA visual:** solo las pantallas que cambió la tanda.
  - Siempre a 390 y 1366.
  - En las pantallas de trabajo, también a 768, 1920 y con zoom de 150 y 200 %: el formulario de la orden, la recepción, el pago y el comprobante.
  - En la tanda 0, además, las pantallas de referencia de otros módulos que usan la pieza compartida: Ventas, Inventario, Clientes y Caja.
  - Con los roles que las usan: Administrador, Gerente, Contador y Repositor.
- **Accesibilidad:**
  - axe sin violaciones;
  - teclado en cada diálogo, menú y buscador nuevo;
  - el foco nunca tapado por la barra fija, medido;
  - la letra grande del navegador en los listados;
  - colores forzados en los campos con error.
- **Dinero:** lo que registra pagos, anticipos o aplicaciones se ejecuta solo en la base descartable de la tarea. Se repiten Atrás y reenviar y el doble clic en cada formulario de dinero que cambie.
- **Medidas que se repiten en la previsualización:** los recorridos de §8 y de [diagnostico.md](diagnostico.md) §9. Se informa lo medido contra lo estimado.
- **Lo que hoy no se pudo validar** ([cobertura.md](cobertura.md) §3) se valida en la tanda que toca esa superficie, o se dice por qué no. En particular:
  - Reactivar, en la tanda 1;
  - los cheques elegibles en un pago, en la 3;
  - editar una orden Enviada, en la 4;
  - los roles a medida en «Facturas y pagos», en la 7.

## 11. Criterios de aceptación

1. **Una sola deuda:**
   - «Le debés» da el mismo número en el listado, la ficha, la cuenta corriente, el pago y «Por proveedor», con su desglose donde corresponde;
   - medido con los proveedores 3, 155, 159 y 4 de la base de prueba.
2. **Lo a favor:** «Registrar pago» de un proveedor con nota de crédito o adelanto sin usar lo muestra arriba con «Usar», y después de usarlo vuelve al pago con los saldos nuevos.
3. **Nada se pierde:**
   - salir de una orden con productos cargados pide confirmación;
   - asociar un producto no deja la orden;
   - después de cada acción de una fila se vuelve al mismo listado, con su búsqueda y sus filtros.
4. **Nada cambia solo:**
   - ni la cantidad recibida, ni el precio de un producto repetido, ni un importe con punto: cada caso se avisa junto al campo;
   - la fecha de emisión de la orden acepta días pasados;
   - los importes de la orden nunca se completan solos en la factura: se ofrecen con un botón (D-03);
   - ningún filtro se aplica al cambiar un desplegable (Q-42).
5. **Proveedor con buscador:** ningún desplegable nativo para elegir proveedor; el buscador encuentra por nombre, CUIT con o sin guiones y contacto, y marca los inactivos.
6. **Pagos a la vista:** «Pagos hechos» lista cada pago y adelanto con su número, y cada total por cuenta lleva a los pagos que lo forman.
7. **Un pago, una vez:** Atrás y reenviar no registra un segundo pago en ninguno de los cuatro formularios de dinero.
8. **Escala y foco:**
   - la escala vigente aprobada, medida a 1366 en cada pantalla rediseñada, sin textos bajo 13 px;
   - controles de 40 px o más, y de 44 en la acción principal y con puntero grueso;
   - la confirmación compartida con 16 px y botones de 40 o más;
   - la barra fija nunca tapa el campo con foco, ni con zoom de 200 %.
9. **Funciones y permisos:** ninguna función se pierde, y quién puede hacer cada cosa no cambia sin una decisión (A-3, A-4). Cada función que se mueve está en la matriz (§6) y en el mapa (§4). Siguen «Marcar en tránsito», la página de eliminar orden y los filtros «Sin pagar» y «Pago parcial».
10. **Sin cambios funcionales:** ningún cálculo ni regla cambia sin una decisión de §2. Los POST nuevos son los de §5.1, y desactivar un proveedor no cambia sus productos, marcas ni categorías.
11. **Responsive:** sin desborde horizontal a 320 px, ni con zoom de 200 %, ni con la letra del navegador en grande. Las tablas pasan a tarjetas cuando no entran.
12. **Ayuda:** las guías y recorridos de cada pantalla cambiada quedan al día en la misma PR, con `AyudaRotulosTests` y `AyudaCatalogoTests` en verde.
13. **Estado:** `UI-REFACTOR-STATUS.md` actualizado por cada tanda, y tu aceptación sobre la previsualización.
14. **Decisiones previas:** se cumple lo que lista §2.1, incluidas las dos que hoy no se cumplen: «Cancelar la orden» a la vista (D6 A) y los avisos que no se borran solos (Catálogo A-2).

## 12. Riesgos

- **Dinero (tandas 1, 3 y 5).**
  - **Mitigación:** ningún POST de dinero cambia. Cada operación conserva su clave de idempotencia, su transacción y su auditoría. B-1 se corrige antes de rediseñar el pago, porque el rediseño invita a ir y volver. En el modo «Adelantar dinero», la página lleva dos claves, una por formulario, y cada una se conserva al volver por un error.
  - **Pruebas:** Atrás y reenviar y el doble clic en cada formulario de dinero que cambie; `cxp-envios` y `cuentas-por-pagar-flujo` en cada tanda.
- **Permisos por bloque.** «Le debés», el vencido, los pasos de factura y pago de la orden, y «Pagos hechos» se cargan según el permiso **en el servidor**, nunca ocultos con CSS. El Gerente no ve dinero mientras no se decida A-3. «Pagos hechos» sigue pidiendo `tesoreria.view`, y la pestaña aparece con cualquiera de los dos permisos; se prueba con roles a medida, que esta QA no cubrió.
- **Piezas compartidas.** La tanda 0 toca todo el ERP. `modal-form-base.js` lo comparte Clientes, y `erp-listado.js` y `modulo-tabs.js` los usan varios módulos. Las escribe solo el coordinador, con QA de las pantallas de referencia.
- **Contratos de prueba y ayuda.** 12 clases de prueba leen las vistas del módulo, 9 especificaciones recorren sus rutas y hay 84 anclas de ayuda. Sin A-5 no se puede avanzar; con A-5, cada cambio queda anotado, y la guía se adapta en la misma PR. Cambian también dos destinos después de guardar: el proveedor nuevo abre su ficha, y la nota de crédito nueva abre «Usar saldo a favor» (`PlanillasHttpTests`, `cxp-envios`).
- **Rendimiento.** El saldo, el vencido y las órdenes abiertas por fila del listado, y la cuenta corriente con páginas, son consultas nuevas. Se miden con muchos proveedores antes de fusionar la tanda 6.
- **Sugerencias que reemplazan la revisión del papel.** «Usar los importes de la orden» es un botón, y la comparación queda a la vista: los importes siguen siendo los que informa el proveedor.
- **Recibir desde Enviada (A-2).** Cambia una transición de la orden. Si no lo aprobás, queda como hoy: no se encadenan pasos. El cambio de estado no controla versión, y se corrige en la tanda técnica (B-10).
- **Desactivar sin perder datos.** El formulario de edición guarda todo y vuelve a crear los productos, marcas y categorías del proveedor. Por eso Desactivar y Reactivar van por un POST propio, con su prueba, en la tanda 1. «Reactivar» no se pudo validar en esta QA.
- **La cuenta de pago equivocada.** La cuenta elegida decide en qué total de Tesorería queda el pago, y solo se corrige anulándolo. Por eso viene elegida solo si hay una sola activa.
- **El tope de importes.** Hasta la tanda 0, una factura de más de $ 20.000.000 no se puede escribir (B-12).
- **Lo que quedó diferido el 23/11.** La exportación del estado de cuenta, los cheques propios y el Gerente en Cuentas por pagar no se suman en silencio: la impresión es la del navegador, B-6 solo cierra cheques heredados y A-3 es una decisión tuya.
- **Cambio de hábito.** Tesorería deja de ser una pestaña, y cambian nombres y acciones principales. Las direcciones viejas redirigen, la guía se actualiza, y la previsualización de cada tanda tiene datos para que la recorras antes de aceptar.
- **Tamaño.** Son ocho tandas más la purga. La 3 y la 7 son las de más riesgo, y se pueden aceptar por partes.
- **Estimaciones.** Los conteos de lo propuesto son estimados. Se miden en cada previsualización, y se informa la diferencia.
