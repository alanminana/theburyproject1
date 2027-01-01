# Proveedores: diagnóstico

> Diagnóstico de la reevaluación integral (METODOLOGIA.MD §1.4) del menú Proveedores, con sus cuatro pestañas: Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería. Estado al 2026-12-31, **antes del rediseño**. Las líneas citadas son del commit 2fddc6c3. El alcance y lo que se vio en pantalla están en [cobertura.md](cobertura.md); el inventario, en [descubrimiento.md](descubrimiento.md); la propuesta, en [plan.md](plan.md). Las capturas de evidencia no se versionan.
>
> Marcas de evidencia: **[MED]** medido en el navegador · **[CAP]** visto en una captura · **[COD]** leído en el código · **[INF]** inferido, a confirmar antes de implementar. Todo hallazgo ALTO lo verificó el coordinador en el código o en la captura; uno de los agentes informó un problema de foco que la verificación refutó (se dice en §6).

## 1. Resumen ejecutivo (§27.1)

**Estado general.**
- El módulo funciona y sus reglas de dinero son sólidas:
  - un candado por proveedor;
  - una clave de idempotencia por operación;
  - el saldo como invariante;
  - auditoría en la misma transacción;
  - el servidor recalcula los totales de la orden.
- En la QA no hubo errores HTTP ni violaciones de axe, y ninguna pantalla desborda.
- Hay un problema CRÍTICO, de dinero: P-40, más abajo.

**El problema es de estructura.** La persona trabaja con cuatro libros que no se hablan: Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería. Una compra completa recorre de 6 a 9 pantallas en cuatro pestañas, y en el camino:
- **lee dos cifras distintas con el mismo «Le debés»**, y el pago no le avisa lo que tiene a favor, así que puede pagar de más (P-01, P-02);
- **elige el proveedor hasta tres veces en un desplegable de 155 nombres**: en esta QA se cargó así una factura al proveedor equivocado (P-20);
- **vuelve a tipear la factura**, aunque la orden ya tiene el total y el IVA (P-24);
- **pierde lo que estaba haciendo:** la orden en armado, los filtros y el pago sin una cuenta creada (P-05, P-07, P-08);
- **ve números que cambian solos:** la cantidad recibida, el precio de un producto repetido y el total con punto de miles (P-15, P-16, P-17).

**Además hay un defecto de dinero, el único CRÍTICO:** con Atrás y reenviar, el mismo pago se registra dos veces (P-40, verificado en la base). Se corrige en la primera tanda, antes de rediseñar el pago.

**Las cifras:**

| Severidad | Problemas |
|---|---|
| CRÍTICO | 1 |
| ALTO | 17 |
| MEDIO | 28 |
| BAJO | 4 |
| Decisión tuya, en R11 | 4 |
| **Total** | **54** |

Los 54 están agrupados en 11 causas raíz. Las 79 interfaces tienen su decisión en [plan.md](plan.md) §6:

| Decisión | Interfaces |
|---|---|
| Mejorar | 27 |
| Conservar | 17 |
| Reorganizar | 9 |
| Fusionar | 9 |
| Reconstruir | 8 |
| Reemplazar | 4 |
| Eliminar, con tu aprobación | 3 |
| Reubicar | 2 |

**La propuesta, en una frase.** La **ficha del proveedor** es el lugar de trabajo, la **orden de compra** es el hilo que lleva a la mercadería, la factura y el pago, y «¿cuánto le debo?» tiene **una sola cifra**. Son 15 oportunidades de simplificación (§4), en ocho tandas y una purga ([plan.md](plan.md) §9).

**Impacto estimado** ([plan.md](plan.md) §1; se mide en cada previsualización):
- de 4 a 3 pestañas;
- de 25 a 18 pantallas completas, si aprobás A-1;
- ningún desplegable de proveedor sin búsqueda;
- usar un adelanto y pagar la diferencia, de 10 clics medidos, más 3 estimados para volver al pago, a 5;
- pagar sin una cuenta creada, de 11 clics y 9 pantallas a 5 clics y 2 pantallas;
- el ciclo completo, de unos 18 clics a 15 y de 10 a 5 campos. Los 18 de hoy son una cifra compuesta, con partes derivadas o estimadas.

**Lo que necesito de vos:** las decisiones A-1 a A-5 antes de empezar, y las del bloque B cuando lleguen sus tandas ([plan.md](plan.md) §2). Lo que ya decidiste se respeta y está listado en plan.md §2.1. Donde propongo otra cosa, cito tu decisión anterior:
- A-1: retirar las pantallas que se fusionan, entre ellas la pestaña Tesorería;
- A-2: recibir una orden Enviada, que vuelve sobre el principio de D3;
- A-3: quién hace cada parte del ciclo, que vuelve sobre R-08;
- A-4: el costo de compra en las órdenes, con una excepción acotada a tu regla del 20/12;
- A-5: actualizar las pruebas que fijan la interfaz de hoy.

## 2. Alcance y método

- **Alcance:** 79 interfaces propias de las cuatro pestañas y 10 superficies de otros módulos que entran o salen de ellas ([cobertura.md](cobertura.md) §1).
- **Método:** ocho agentes en tandas, en solo lectura sobre el producto:
  - inventario técnico;
  - procesos y permisos;
  - superficies indirectas;
  - frontend y Modern Web Guidance;
  - dos exploraciones en el navegador (Proveedores con Órdenes de compra, y Cuentas por pagar con Tesorería y las entradas desde otros módulos);
  - accesibilidad y legibilidad;
  - reingeniería de procesos.

  Al final, una revisión independiente cruzó el resultado con el historial del módulo y las decisiones ya tomadas (§10).
- **Independencia:** ningún agente leyó auditorías ni propuestas anteriores del módulo antes de entregar su informe. El historial se usó recién en la revisión final, para detectar omisiones y para no volver a preguntar lo ya decidido.
- **Entorno:** instancia descartable con datos ficticios en todos los estados, siete roles del sembrador, 974 capturas en diez anchos y 2 impresiones en PDF, más zoom de 150 y 200 % ([cobertura.md](cobertura.md) §2).
- **Usuario de referencia:** unos 60 años, lee mal la letra chica y tiene poca familiaridad con la tecnología. Usa el ERP todos los días para dar de alta proveedores, armar órdenes, recibir mercadería, registrar facturas y pagar. La severidad combina el impacto para esa persona con la frecuencia de la tarea.

## 3. Problemas por causa raíz

Severidad según METODOLOGIA §12.5:
- **CRÍTICO:** impide operar o produce errores graves.
- **ALTO:** dificulta una tarea frecuente o confunde con dinero.
- **MEDIO:** genera fricción.
- **BAJO:** visual o de consistencia.

Hay un problema CRÍTICO, P-40: un pago escrito una vez se puede registrar dos veces. Todas las tareas se pueden completar, y las demás reglas de dinero del servidor se sostienen. Los ALTOS se concentran en tres lugares:
- dónde se ve la deuda;
- cómo se arma y se recibe una orden;
- qué pasa cuando el usuario vuelve atrás o se distrae.

### R1. Dos «deudas» con el mismo nombre, y el saldo a favor invisible al pagar

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-01 | **ALTO** | **«Le debés» muestra dos números para el mismo proveedor.** La ficha da el saldo neto: facturas y ND, menos NC, pagos y anticipos. «Registrar pago» da la suma bruta de los comprobantes con saldo, con la misma frase. El listado («Saldo pendiente») y la Antigüedad («Deuda total») también son brutos. Hay cinco nombres para dos conceptos | PRV-13; CXP-01, 13, 20, 21 | [MED][CAP] Proveedor 3: ficha $ 200.400; pago, listado y antigüedad $ 239.600; la cuenta corriente explica la diferencia (NC $ 19.200 y anticipo $ 20.000 sin aplicar). Igual con los proveedores 155, 159 y 4. [COD] bruto en `CuentaPorPagarService.cs:516-518`, neto en `:770` |
| P-02 | **ALTO** | **«Registrar pago» no menciona las notas de crédito ni los anticipos sin aplicar.** Quien paga desde ahí paga de más sin enterarse. Usar el saldo a favor antes de pagar lleva 4 clics y 674 px de desplazamiento si es una NC, y 10 clics, 6 pantallas y salir del pago si es un anticipo. Las consultas para avisarlo ya existen y ninguna pantalla las usa | CXP-13, 18, 19, 20 | [MED] recorridos 8 y 9 del informe de Cuentas por pagar. [CAP] `registrar-pago/06-…`, `10-…`, `11-…`. [COD] `ObtenerNotasCreditoConSaldoAsync` (`CuentaPorPagarService.cs:621`) y `ObtenerAnticiposConSaldoAsync` (`CuentaPorPagarService.Anticipos.cs:337`), sin llamadores en las vistas |
| P-03 | MEDIO | **Los totales generales son brutos y no dicen lo vencido.** «Saldo pendiente $ 591.780» no resta los $ 28.720 de NC sin aplicar ni los anticipos, y ninguna pantalla muestra esos totales. Lo vencido solo aparece en Antigüedad | CXP-01, 21 | [MED] contra SQL. [CAP] `listado/vp-01-inicio__d1920.png` |
| P-04 | MEDIO | **El Gerente lee «No es lo que le debés»** y no tiene dónde ver lo que se debe, porque no tiene permiso de Cuentas por pagar | PRV-13 | [CAP] `roles-gerente/proveedor-3`. [COD] `Details_tw.cshtml:77-85` |

### R2. Se pierde lo que el usuario estaba haciendo

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-05 | **ALTO** | **Una orden a medio armar se descarta sin aviso.** Pasa con «Cancelar», con «Elegir otro proveedor» y con el enlace «Asociarlos desde el proveedor». Ese enlace muestra el ícono de pestaña nueva pero abre en la misma, y lleva a la ficha, no a donde se asocia. No hay aviso de cambios sin guardar. Asociar un producto que faltaba lleva 12 clics y 5 pantallas, y hay que volver a cargar la orden entera | OC-10, 11, 13 | [MED] 0 filas después de cada salida. [COD] `wwwroot/js/ordencompra-form.js:344-347` |
| P-06 | **ALTO** | **«Generar orden de compra» de un producto sin proveedor asociado termina en un callejón sin salida.** Se ofrece para cualquier producto del Catálogo. La orden llega sin ningún proveedor elegible y el aviso manda a otro módulo. Con una base cargada por planilla, es el caso habitual | OC-11; Catálogo | [CAP] `indirectas-catalogo/2-nueva-oc__d1366.png`. [MED] producto 4: 0 proveedores |
| P-07 | **ALTO** | **Después de cada acción se pierde el lugar.** Las acciones de fila del listado de órdenes vuelven a «Todas», sin búsqueda ni filtros. Eliminar un proveedor también pierde la búsqueda. La miga vuelve a la vista por defecto. «Cancelar» y la miga de las pantallas abiertas desde la ficha llevan al listado general, no a la ficha. Tesorería pierde el período al guardar. Atrás conserva la búsqueda, pero no la posición | OC-01, 07; PRV-01, 07; CXP-06, 11, 15; TES-05, 06 | [MED][CAP] `oc-estados/11-listado-tras-accion__d1366.png`. [COD] `OrdenCompraController.cs:386`, `ProveedorController.cs:330` |
| P-08 | MEDIO | **Pagar con un origen de fondos que todavía no existe** obliga a salir del pago, crearlo en Tesorería y volver: 11 clics, 9 pantallas y lo escrito perdido. «Ir a Tesorería» lleva al resumen de egresos y no al alta del origen | CXP-12, 13; TES-05 | [MED] recorrido 20 de Cuentas por pagar |
| P-09 | MEDIO | **Completar lo que pide Calidad de datos** lleva 5 clics y 2 pantallas hasta poder escribir. «Completar» abre la ficha, no la edición, y la dirección está plegada | PRV-09, 19 | [MED] `f-calidad-recorrido.json` |
| P-10 | BAJO | **El proveedor recién creado no se ve:** el listado vuelve ordenado por nombre y el aviso dura unos 5 s. Si lo intenta otra vez, lo frena «Ya existe un proveedor con este CUIT» | PRV-01, 08 | [CAP] `prov-alta/11-exito__d1366.png` |

### R3. Lo importante queda tapado o lejos

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-11 | **ALTO** | **La barra de acción fija tapa el campo con foco y los avisos** (WCAG 2.4.11, AA):<br>• en la nueva orden a 1366, el buscador de productos, que es el campo principal, está debajo del pliegue y tapado por la barra;<br>• en la recepción a 390, el panel fijo de 235 px tapa el primer «Recibo ahora»;<br>• en «Registrar pago», el aviso de importe ambiguo queda bajo la barra y el botón parece no hacer nada;<br>• en «Nuevo comprobante», el vencimiento queda bajo la barra;<br>• con zoom de 200 %, la barra ocupa la mitad de la pantalla en la recepción.<br>Es una causa global: `#main-content` no reserva espacio para la barra | OC-10, 12, 18; CXP-07, 13; TES-05 | [MED] buscador en y=751-795 bajo la barra (y=680-752); aviso en y=675 con la barra desde y=668. [CAP] `a5/oc-nueva/foco-tapado__d1366.png`, `a3a/oc-estados/27-modo-recepcion__m390.png`. [COD] `scroll-padding-bottom` solo en `layout.css:495` y en Caja |
| P-12 | MEDIO | **El orden de lectura no sigue a la tarea.**<br>• La nueva orden pone fechas, «Ya se la mandé» y Observaciones antes de los productos, y el panel Total muestra «Descuento» dos veces.<br>• En la ficha del proveedor, «Qué le compramos» empieza en y=1006 a 1366.<br>• El detalle de un comprobante muestra tres tarjetas vacías antes de «Anular».<br>• En la cuenta corriente, los anticipos están al final | OC-10; PRV-13, 14; CXP-08, 20 | [CAP] `a5/oc-nueva/foco-tapado__d1366.png`, `anular-comprobante/03-abierto__d1366.png`. [MED] barrido |
| P-13 | MEDIO | **En el teléfono los listados empiezan muy abajo.**<br>• Proveedores: primera tarjeta en y=711 y 8 pantallas de largo.<br>• Cuentas por pagar: y=921 y 9,7 pantallas.<br>• Órdenes: y=595.<br>• La ficha del proveedor: y=1.453.<br>A 1366, Cuentas por pagar muestra dos filas sin desplazar | PRV-01, 13; OC-01; CXP-01 | [MED] segundo barrido, altura medida sobre `#main-content` |
| P-14 | MEDIO | **El drawer del proveedor**, con todo abierto, mide 2,8 pantallas, y los productos elegidos van uno por renglón y se salen de la vista | PRV-08 a 11 | [MED] 1.732 px sobre 612 visibles |

### R4. Números y fechas que cambian sin avisar

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-15 | **ALTO** | **En la recepción, la cantidad se corrige sola mientras se escribe.** 15 sobre 10 pendientes queda en 10 y −2 queda en 0, sin aviso. Si llegaron unidades de más, la persona no se entera de la diferencia con lo que tiene en la mano. Al borrar el campo aparece «0» y lo escrito queda pegado («01»). El aviso «Se ajustó una cantidad…» existe, pero nunca se muestra | OC-18 | [MED][CAP] `oc-estados/22-recibir-de-mas__d1366.png`. [COD] `updateSummary()` reescribe el valor en cada `input` (`ordencompra-details.js:184-190`, `:231`); al salir del campo ya no hay nada que avisar (`:220`) |
| P-16 | **ALTO** | **Agregar dos veces el mismo producto suma las cantidades y pisa el precio:** 2 × $ 1.000 y después 3 × $ 800 queda en 5 × $ 800. El aviso no dice que cambió el precio | OC-10, 12 | [CAP] `oc-alta/06-producto-repetido__d1366.png`. [COD] `ordencompra-form.js:508-516` |
| P-17 | **ALTO** | **El punto de miles muestra un total falso.** «18.150» muestra «Total del pago $ 18,15» y «121.000» de neto muestra un total de $ 146,41. El envío se frena bien y el servidor nunca guarda mal, pero en el pago el aviso queda bajo la barra (P-11). Los importes de Cuentas por pagar son `type=number` | CXP-07, 13, 16, 18, 19 | [MED][CAP] `casos-limite/04-pagar-aviso-ambiguo-tras-clic__d1366.png`. [COD] `type=number` en `_CxpImputacion`, `Anticipar_tw.cshtml:86` y neto/IVA de `Crear_tw` |
| P-18 | MEDIO | **La fecha de emisión de la orden no admite días pasados**, aunque el servidor los acepta: una orden pedida ayer se tiene que cargar con fecha de hoy. El mensaje es el del navegador | OC-10 | [CAP] `oc-alta/07-fechas-mal__d1366.png`. [COD] `data-fecha="hoy"` pone `min` = hoy (`fecha-defaults.js:61-62`; `Create_tw.cshtml:158`) y el servidor acepta desde 2000 (`OrdenCompraViewModel.cs:62`) |
| P-19 | MEDIO | **Valores que el servidor acepta sin avisar:**<br>• un descuento mayor que el subtotal deja el total en $ 0;<br>• en Cuentas por pagar se aceptan fechas futuras: un pago fechado en 2027 ya baja el saldo de hoy y no aparece en Tesorería de este mes | OC-10; CXP-07, 13, 16; TES-01 | [MED]. [COD] `CuentaPorPagarService.cs:77, 195`; `Anticipos.cs:96` |
| P-54 | MEDIO | **Los importes de Cuentas por pagar no pasan de $ 20.000.000 en el navegador**, aunque el servidor acepta hasta 9.999.999.999.999. La regla compartida de montos pone ese tope a todo campo cuyo nombre diga «importe» o «monto», y el campo vuelve al valor anterior sin aviso. Una factura con un neto mayor no se puede escribir. El aviso ya lo decidiste para todo el ERP (Clientes B-19) y todavía no está hecho | CXP-07, 13, 16, 18, 19 | [COD] `wwwroot/js/input-rules.js:26, 32, 176, 306, 619`; `CuentaPorPagarService.cs:37`. [INF] no se probó en el navegador |

### R5. Elegir entre muchos sin poder buscar

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-20 | **ALTO** | **El proveedor se elige en un desplegable nativo de 155 opciones, sin búsqueda.** Pasa en Nuevo comprobante, Registrar pago, Registrar anticipo, «Más filtros» y Antigüedad, y con 139 activos en la nueva orden. Los inactivos no se marcan y hay nombres casi iguales («… Demo 1» y «… Demo 106»). Durante esta QA, un script cargó así una factura al proveedor equivocado; solo lo delató el título | CXP-02, 06, 11, 15, 21; OC-10 | [CAP] `nuevo-comprobante/01-elegir-proveedor__d1366.png`. [COD] lista con inactivos sin marca (`CuentaPorPagarService.cs:822-824`) |
| P-21 | MEDIO | **Las búsquedas no encuentran lo natural.**<br>• Comprobantes solo por número, como texto literal: «Gómez» da 0 resultados.<br>• Proveedores no por persona de contacto.<br>• El reclamo al proveedor se elige entre 140, sin sugerir el del producto | CXP-01; PRV-02; Devoluciones | [MED] `listado/16-buscar-nombre-proveedor__d1366.png`. [COD] `CuentaPorPagarService.cs:511-513` |

### R6. Tareas que faltan o están escondidas

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-22 | **ALTO** | **No hay listado de pagos ni de anticipos, y los pagos no tienen número.** A un pago se llega por su fecha en «Pagos imputados» de una factura. Tres pagos del mismo día se llaman todos «Pago del 31/12/2026». «¿Le pagué a X?» no tiene dónde mirarse | CXP-01, 14, 17, 20 | [CAP] `anular-pago/01-detalle-pago__d1366.png` |
| P-23 | **ALTO** | **Las líneas de la orden no se pueden corregir:** solo tienen «Quitar». Cambiar 5 por 3 lleva 5 clics, 2 campos y 215 px, y después de «Quitar» el foco se pierde | OC-10, 12 | [MED] `04-oc-alta.json`. [CAP] `oc-estados/80-editar-borrador__d1366.png` |
| P-24 | MEDIO | **«Registrar factura» desde la orden no trae sus importes:** neto e IVA llegan vacíos aunque la orden tiene total e IVA, y no se muestra el total para comparar | OC-15; CXP-07 | [CAP] `oc-estados/50-registrar-factura__d1366.png`. [COD] `CuentaPorPagarController.cs:97-109` |
| P-25 | MEDIO | **Acciones frecuentes en lugares secundarios.**<br>• «Registrar anticipo» solo está en el «Más» del encabezado del proveedor.<br>• «Nuevo comprobante» también está en el «Más».<br>• En la cuenta corriente, la acción principal es «Nueva orden» y no pagar.<br>• Con el Contador, el «Más» esconde una sola opción | PRV-15, 16; CXP-20 | [CAP] `cuenta-corriente/vp-01-inicio__m390.png`. [COD] `_ProveedorContexto.cshtml:42-96` |
| P-26 | MEDIO | **Desactivar y reactivar no son acciones:** son una casilla al final del formulario de edición, tanto en proveedores como en orígenes de fondos. Cuatro clics, y el estado «inactivo» casi no cambia lo que la ficha ofrece | PRV-09, 13; TES-06 | [MED] recorridos de desactivar |
| P-27 | MEDIO | **No hay impresión ni exportación** de la cuenta corriente, la orden de pago ni la antigüedad. La impresión del navegador saca una sola página cortada y con botones. La OC impresa no lleva CUIT ni dirección | CXP-14, 20, 21; OC-19 | [CAP] `impresion/cuenta-corriente-155.pdf` |
| P-28 | MEDIO | **Tesorería da solo totales por origen**, sin enlace a los pagos que los forman. Un mes sin egresos muestra todos los orígenes en $ 0 en lugar del estado vacío, y los inactivos aparecen sin marca | TES-01, 03, 07 | [CAP] `tesoreria/20-este-mes__d1366.png` |

### R7. Lo que se ofrece y lo que se dice no coincide con lo que pasa

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-29 | **ALTO** | **Después de una recepción parcial, la orden dice «En tránsito» y «Fecha de recepción: Todavía no se recibió»**, aunque entró mercadería al stock. La impresión dice lo mismo | OC-15, 19 | [CAP] `oc-estados/26-tras-parcial__d1366.png`. [COD] `OrdenCompraService.cs:651-654`; `Details_tw.cshtml:263-270` |
| P-30 | **ALTO** | **A un proveedor inactivo se le ofrece «Nueva orden» como acción principal**, y el servidor la rechaza recién al guardar, con la orden ya cargada. El mensaje dice «reactivalo desde su ficha», y en la ficha no hay ningún botón para eso | PRV-15; OC-11 | [CAP] `prov-buscar/32-oc-a-inactivo-guardar__d1366.png`. [COD] `_ProveedorContexto.cshtml:9-13, 42-48`; `OrdenCompraService.cs:89` |
| P-31 | **ALTO** | **El aviso de cambios sin guardar ofrece «Cancelar» y «Confirmar» sin decir qué hace cada uno**, y el pie del drawer tiene otro «Cancelar» con el sentido contrario | PRV-12 | [CAP] `prov-alta/05-esc-con-cambios__d1366.png` |
| P-32 | MEDIO | **Acciones que se ofrecen y se rechazan, o que confunden.**<br>• «Eliminar proveedor» aparece para todos y se rechaza después de confirmar.<br>• Un borrador ofrece «Cancelar orden» y «Eliminar» juntos en «Más», sin explicar la diferencia. Que eliminar tenga su propia página lo decidiste el 25/12 (D4 A) y no se vuelve a plantear.<br>• **D6 A no se cumple en el código.** El historial dice que «Cancelar orden» quedó a la vista, pero está dentro de «Más», en la ficha y en la fila | PRV-06, 07; OC-08, 20 | [CAP] `prov-buscar/43-eliminar-con-ordenes__d1366.png`, `oc-estados/70-mas-borrador`. [COD] `OrdenCompra/Details_tw.cshtml:90-134`, `_OrdenCompraFila.cshtml:92-146` |
| P-33 | MEDIO | **Estados con nombres cruzados en Cuentas por pagar.**<br>• «Sin pagar» se resume como «pendiente» y «Pagados» como «pagado» o «Pagado o aplicada».<br>• Los filtros mezclan notas de crédito.<br>• Los atajos no muestran cantidades, aunque los de órdenes sí.<br>• La columna Proveedor se parte en tres renglones | CXP-01 a 03 | [CAP] `listado/19-sin-pagar-incluye-nc__d1366.png` |
| P-34 | MEDIO | **Palabras técnicas y voces mezcladas.**<br>• Términos que la persona no usa: «Debe/Haber», «Neto», «Contra-registro», «NC/ND», el «Código» del origen.<br>• La pantalla 403 dice «403 — Acceso Denegado» y «Volver al Dashboard».<br>• Los mensajes del navegador hablan de tú y los del ERP, de vos.<br>• Con dos pestañas abiertas, los mensajes no dicen que otro ya hizo el cambio.<br>• «Proveedor eliminado exitosamente» no nombra al proveedor.<br>• El mismo módulo tiene tres títulos: «Gestión de Proveedores» en la barra superior, «Detalle - …» en la ficha y «Cuenta corriente de …» | varias | [CAP]. [COD] `Areas/Identity/Pages/Account/AccessDenied.cshtml:17` |

### R8. Letra, controles y zoom (causa global)

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-35 | MEDIO | **Desvíos de la escala de letra aprobada.** Todo el módulo usa `erp-legible`, y en general cumple la escala vigente del ERP, que aprobaste el 28/12 en el plan de Clientes (su decisión A-1, no la de este plan): 13 px en pastillas y encabezados de tabla, 14 en etiquetas y ayudas, 15 en celdas, 16 en texto, campos y botones, 22 en el título y 28 en el importe principal. **Se sale de la escala en:**<br>• el chip «Activo» de la ficha, de 12 px;<br>• algunas celdas de 14 px;<br>• botones de fila de 15 px;<br>• pestañas del módulo de 14 px;<br>• las opciones del buscador de productos de la orden, de 14 y 13 px, armadas por el JavaScript;<br>• la confirmación compartida (P-36).<br>La escala no se vuelve a plantear: el 75 % del texto mide menos de 16 px por diseño | todas | [MED] 1.176 de 1.561 textos bajo 16 px a 1366, en 33 superficies; 1 bajo 13. [COD] tokens `--erp-fs-*` en `theme-ml.css:51-57`; `text-xs` y `text-sm` en `ordencompra-form.js:341` |
| P-36 | **ALTO** | **La confirmación compartida es lo menos legible del módulo:** texto de 14 px, botones de 36 px, cierre de 33 px, «Eliminar» con 4,79:1 de contraste y el anillo de foco fino del navegador. Es el último paso antes de una acción que no se deshace | PRV-07; OC-09, 17; TES-04 | [MED][CAP] `a5/confirm-eliminar/foco-inicial__d1366.png` |
| P-37 | **ALTO** | **Con zoom de 200 % las tablas no se reacomodan:** Cuentas por pagar, Antigüedad y la recepción quedan con desplazamiento horizontal propio, y «Pagar» y «Más» fuera de la pantalla. El cambio a tarjetas depende del ancho de la ventana, no del espacio | CXP-01, 21; OC-18 | [MED] 623 de 880 px visibles en Cuentas por pagar. [CAP] `a5/cxp-index/zoom__z200.png` |
| P-38 | BAJO | **Controles en pantalla táctil.** Botones de fila, filtros y menús miden 40 px y las pestañas 41: cumplen la escala aprobada, que pide 40 px en general y 44 en la acción principal y con puntero grueso. Con puntero grueso, en cambio, el módulo no los agranda: la única regla global agranda casillas y radios (`erp-responsive-system.css:61-66`). Por debajo de 40 px quedan los botones de la confirmación compartida, de 36 px (P-36) | todas | [MED] 356 de 558 objetivos bajo 44 px, casi todos de 40 a 41. [COD]. [INF] no se emuló una pantalla táctil |
| P-39 | MEDIO | **Teclado y foco.**<br>• El menú «Más» queda abierto al salir con Tab y tapa la fila siguiente.<br>• Los errores por campo se marcan solo con borde rojo, sin texto al lado.<br>• Hay casillas y radios con el anillo fino del navegador.<br>• El filtro rápido elegido se distingue solo por color.<br>• A 320 px se cortan la barra de Proveedores y las pestañas de la ficha.<br>• Los ejemplos «Ej.: …» parecen datos cargados | varias | [MED][CAP] informe de accesibilidad, H-08 a H-15 |

### R9. Integridad: defectos funcionales

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-40 | **CRÍTICO** | **Un pago se registra dos veces con Atrás y reenviar.** El formulario crea una clave de idempotencia nueva cada vez que se abre. Al volver atrás, el navegador restaura lo escrito y el segundo envío lleva otra clave. La idempotencia cubre el doble clic, que quedó bien, pero no este caso. El mismo patrón está en Anticipar, Aplicar anticipo y Aplicar NC. El pago no mueve Caja, pero deja mal el saldo del proveedor y suma un egreso falso en Tesorería. Es CRÍTICO porque registra un pago que no existió: se revierte anulándolo, pero solo si alguien lo nota | CXP-13, 16, 18, 19 | [MED] pagos 9 y 10 al proveedor 161, de $ 1.000, a 3 s de diferencia y con claves distintas. [COD] `CuentaPorPagarController.cs:152, 217, 259, 313` |
| P-41 | MEDIO | **Eliminar una orden no mira sus facturas vinculadas.** Cuentas por pagar acepta vincular una factura a una orden en Borrador, y el servidor deja eliminar por URL una orden Enviada o Confirmada sin recepción. La factura queda apuntando a una orden eliminada y su número queda libre | OC-20; CXP-07, 08 | [COD] `OrdenCompraService.cs:320-354`; `CuentaPorPagarService.cs:111-117, 830-834` |
| P-42 | MEDIO | **Una factura repetida pasa si el número se escribe distinto** («A-0001-00001234» y «A-1-1234»), y se puede pagar dos veces | CXP-07 | [COD] `CuentaPorPagarService.cs:70, 119-123` |
| P-43 | MEDIO | **El número de la orden se asigna al abrir el formulario:** si dos personas la abren a la vez, la segunda queda trabada hasta recargar y pierde lo cargado | OC-10 | [COD] `OrdenCompraController.cs:130-131, 209-214`. [INF] no se ejecutó |
| P-44 | MEDIO | **Un cheque emitido heredado no se puede anular, y bloquea para siempre.** Desde que se retiró la pantalla de cheques, ningún controlador usa el servicio de cheques, así que nada cambia su estado. Mientras un cheque siga vigente, el proveedor no se puede dar de baja y la orden no puede cambiar de proveedor. Con el cheque anulado, la baja procede. Que un pago con medio Cheque no lleve cheque asociado es lo que decidiste (D1 A), no un defecto | CXP-13, 16; PRV-07 | [COD] `ProveedorService.cs:242-253`; `OrdenCompraService.cs:213-215, 342-345`; `IChequeService` sin uso en `Controllers/` |
| P-45 | BAJO | **Defectos menores:**<br>• El año del número de la orden sale de la hora UTC: hoy, 31/12, después de las 21 h las órdenes salen con 2027.<br>• La secuencia se ordena como texto.<br>• La baja de un proveedor no deja auditoría ni mira los reclamos abiertos.<br>• El cambio de estado no controla versión.<br>• Editar un origen con movimientos cambia la historia.<br>• Un email con tilde se guarda en punycode.<br>• En la recepción, Esc no cierra.<br>• Al editar una orden, una línea con el id de otra orden se agrega como nueva (no se ejecutó).<br>• La sugerencia de reposición es una cuenta fija dentro del controlador | varias | [COD] `OrdenCompraService.cs:284-302, 529, 533-538`; `OrdenCompraController.cs:154`; `ProveedorService.cs:289`; `TesoreriaService.cs:118-123` |

### R10. Técnica frontend

| Id | Sev. | Problema | Evidencia |
|---|---|---|---|
| P-46 | MEDIO | **Los drawers del proveedor no son `<dialog>`.** Son un `div[role=dialog]` con trampa de Tab, `inert`, Esc y bloqueo del `body` hechos a mano. Además, la lista del buscador de productos se muda a `<body>` | [COD] `_ProveedorModales.cshtml:13, 55`; `modal-form-base.js:106-128, 292, 353` |
| P-47 | MEDIO | **Piezas duplicadas:**<br>• cuatro resúmenes de errores;<br>• tres buscadores con lista frente al canónico `erp-sugerencias`;<br>• dos maneras de confirmar el cambio de estado;<br>• la miga copiada a mano en 21 vistas y el paginador en 8 | informe de frontend, §2.2 |
| P-48 | MEDIO | **Anuncios y avisos:**<br>• hasta 10 `role=alert` por formulario más el resumen;<br>• `role=alert` y foco juntos dan doble anuncio;<br>• el conteo de la búsqueda en vivo está dentro de la región que se reemplaza;<br>• las advertencias de la orden se ocultan a los 4,5 s, aunque el ERP decidió que los errores y advertencias no se borran solos (Catálogo A-2): es un resto que ese arreglo no alcanzó;<br>• «Ordenar» recarga la página al cambiar el desplegable | [COD] `cuenta-por-pagar-errores.js:60, 94`; `_ProveedoresResultados.cshtml:116`; `ordencompra-form.js:421-423` |
| P-49 | BAJO | **Deuda de estilos y código muerto:**<br>• colores Tailwind fijos (`text-slate-400` ×12, `text-rose-300` ×7) y estilos puestos por JavaScript;<br>• `animate-slide-in-right` no existe en ningún CSS;<br>• `window.__productosDisponibles` no se define nunca;<br>• el comentario de fila clicable de Cuentas por pagar no está implementado.<br>La CSP está limpia: ninguna vista del módulo tiene `on*=`, `style=` ni scripts en línea | informe de frontend, §2.1 y §2.3 |

### R11. Permisos y reglas que son decisión del propietario

No son defectos: el rediseño no los cambia por su cuenta. Van a [plan.md](plan.md) §2 como decisiones, con recomendación.

| Id | Tema | Situación | Evidencia |
|---|---|---|---|
| P-50 | Quién hace el ciclo de compra | El Gerente compra y recibe, pero no ve la deuda ni registra la factura ni paga. El Repositor no recibe mercadería. El Contador solo consulta, aunque registrar comprobantes es su tarea típica. Para hacer todo el ciclo hace falta el rol Administrador o uno a medida. El Gerente en Cuentas por pagar quedó diferido el 23/11, con asignación manual (R-08). Además, editar un producto desde la ficha del proveedor pide `cotizaciones.view`, porque abre el modal del Catálogo (U-26 del manual) | `RolesPermisosSeeder.cs:223-234, 581-718`; `Proveedor/Details_tw.cshtml:22-23` |
| P-51 | Costo de compra | El formulario de la orden muestra el costo de todo el catálogo a quien puede crear órdenes, y la ficha de la orden, a quien solo la ve. La ficha del proveedor lo oculta sin `productos.update` (decisión D7). Las órdenes contradicen tu regla del 20/12, que el Catálogo cerró por otra vía (Catálogo A-3): el Gerente, sin permisos de productos, ve el costo de todo el catálogo al armar una orden | `OrdenCompraController.cs:542-551`; `ProveedorController.cs:344-346`; `RolesPermisosSeeder.cs:585-592` |
| P-52 | Percepciones e impuestos internos | El comprobante solo admite neto e IVA, y el total es la suma. Una factura con percepciones no se puede cargar con el total del papel. El 25/12 decidiste mantener Neto + IVA (D9 A) | `Crear_tw.cshtml`; regla del total en `CuentaPorPagarService.cs:101-102` |
| P-53 | Permiso de eliminar órdenes | Eliminar una orden usa el permiso «cancelar»; no existe uno de borrar | `OrdenCompraController.cs:307, 345` |

## 4. Simplificación estructural (§12 bis)

Cada oportunidad:
- conserva los POST, los nombres de campo y las reglas protegidas ([descubrimiento.md](descubrimiento.md), parte 2, §4);
- dice si necesita una lectura o un contrato nuevo ([plan.md](plan.md) §5.1);
- usa la clasificación de METODOLOGIA §12 bis 7 y la decisión de §27.3.

Las decisiones A-x y B-x son las de [plan.md](plan.md) §2. Los conteos de lo propuesto son estimados.

| S | Oportunidad | Interfaces | Decisión | Qué elimina | Riesgo | Tanda |
|---|---|---|---|---|---|---|
| S-01 | La ficha del proveedor como lugar de trabajo | PRV-13, 15, 16, 17 | RECONSTRUIR | Buscar dónde se paga; el viaje a Cuentas por pagar para ver lo vencido; la orden perdida con un proveedor inactivo | Medio | 6 |
| S-02 | Un solo «¿cuánto le debo?» | PRV-13; CXP-01, 13, 20, 21 | MEJORAR (contenido) | 3 de los 5 nombres de la deuda y la cifra contradictoria | Bajo | 2 |
| S-03 | «Registrar pago» que usa lo que está a favor | CXP-11 a 13, 15, 16, 18, 19; TES-05 | RECONSTRUIR; CXP-16 se FUSIONA | La pantalla de anticipo, el viaje a Tesorería y el riesgo de pagar de más | Alto | 3 |
| S-04 | Sin pasos «¿De qué proveedor…? → Continuar» | CXP-06, 11, 15 y los desplegables | ELIMINAR CON APROBACIÓN (A-1) | 3 pantallas y la elección entre 155 nombres | Bajo a medio | 3 |
| S-05 | La orden de compra como hilo de la compra | OC-15, 16, 18; CXP-07, 08, 13 | RECONSTRUIR | La doble carga de importes, 2 o 3 búsquedas por compra y la conciliación a ojo | Medio | 5 |
| S-06 | Estados de la orden más cortos | OC-07, 08, 15 a 18 | REORGANIZAR | 1 o 2 clics y un diálogo por orden, y la lectura «no llegó nada» | Medio | 4 |
| S-07 | Armar la orden sin perderla | OC-10 a 14 | RECONSTRUIR | La orden perdida, 2 cambios de contexto y quitar una fila para corregirla | Medio | 1 y 4 |
| S-08 | Recepción que no cambia los números sola | OC-18 | MEJORAR | Una diferencia de stock sin rastro | Bajo | 1 |
| S-09 | «Facturas y pagos», con Tesorería adentro | CXP-01 a 05, 21; TES-01 a 07; TRV-01 | REORGANIZAR; TES-01 se FUSIONA | Una pestaña, una pantalla de Antigüedad y buscar un pago a través de su factura | Medio a alto | 7 |
| S-10 | Un comprobante que sigue al papel | CXP-07 a 09, 18, 19 | RECONSTRUIR; CXP-18 y 19 se FUSIONAN | Una pantalla, el total falso y el vencimiento olvidado | Medio | 3 y 5 |
| S-11 | Volver al mismo lugar | OC-07, 15; PRV-07; CXP; TES; TRV-01 | MEJORAR | Una búsqueda repetida por cada acción en serie | Bajo a medio | 2 |
| S-12 | Una cuenta corriente que se lee y se imprime | CXP-14, 17, 20 | REORGANIZAR | La lista de adelantos repetida y 674 px para encontrar una nota de crédito | Medio | 7 |
| S-13 | Diálogos en lugar de páginas, y menús sin lo imposible | OC-20; TES-05, 06; PRV-06 a 09, 12 | REEMPLAZAR | 2 páginas y el rechazo después de confirmar | Medio | 2 y 6 |
| S-14 | Foco, barras, confirmación y zoom | todas | MEJORAR (global) | El foco tapado y las acciones fuera de la pantalla con zoom | Medio | 0 |
| S-15 | Un listado de proveedores para trabajar | PRV-01, 03, 06, 08, 20 | RECONSTRUIR | La columna sin uso, la recarga al ordenar y buscar al proveedor recién creado | Medio | 6 |

### S-01 · La ficha del proveedor como centro de trabajo

- **Pantalla actual:** PRV-13, PRV-15, PRV-16 y PRV-17; también las pestañas OC-02 y CXP-20.
- **Por qué existe y desde dónde se usa:** es la página del proveedor. Se llega desde el listado, la ficha de la OC y Calidad de datos.
- **Problema:**
  - la acción principal es siempre «Nueva orden», incluso en la cuenta corriente y con el proveedor inactivo;
  - «Registrar pago», «Nuevo comprobante» y «Registrar anticipo» están en «Más»;
  - el encabezado cambia según la pestaña, y hay tres ayudas;
  - lo pendiente (facturas que vencen, órdenes esperando, notas de crédito sin usar) no está a la vista;
  - «Qué le compramos» queda en y=1006 a 1366;
  - desactivar es una casilla al final de la edición.
- **Evidencia:**
  - P-25;
  - P-30, P-26, P-12;
  - descubrimiento, parte 1, §8.8 y §9;
  - P-30, P-34;
  - captura `administrador/proveedores/ficha-con-deuda-3__d1366.png`.
- **Propuesta:**
  - Encabezado igual en las tres pestañas:
    - nombre, estado, CUIT, teléfono (enlace `tel:`), correo y contacto;
    - tres cifras, cada una con su acción al lado: «Le debés», con su desglose y «Usar» si hay algo a favor; «Vencido», con «Pagar»; «Órdenes abiertas», con «Recibir» si alguna espera mercadería.
  - Una acción principal por pestaña:
    - Resumen y Órdenes: «Nueva orden»;
    - Cuenta corriente: «Registrar pago»;
    - proveedor inactivo: «Reactivar», y no se ofrece «Nueva orden» (P-30).
  - «Más»: Registrar pago · Cargar factura o nota · Adelantar dinero · Imprimir estado de cuenta · Editar datos · Desactivar o Reactivar. «Antigüedad de deuda» sale del menú, porque el vencido ya está en el encabezado.
  - Resumen:
    - «Pendiente con este proveedor»: hasta 5 líneas, cada una con su acción, y «Ver todo en Cuenta corriente»;
    - «Qué le compramos», con «Agregar productos», que abre la edición en esa sección;
    - «▸ Dirección y notas».
  - Desactivar y Reactivar son acciones propias, con **un POST nuevo que cambia solo el estado**, con `RowVersion`, el permiso `proveedores.update` y auditoría. No pueden usar `EditAjax`: guarda el formulario entero, y `UpdateAsync` borra y vuelve a crear los productos, marcas y categorías del proveedor (`ProveedorService.cs:186-193`). Un envío con solo el estado los borraría. El diálogo dice la consecuencia: «No se le pueden hacer órdenes nuevas. Lo pendiente (2 órdenes, $ X) se sigue recibiendo y pagando.»
  - Una sola ayuda «¿Cómo funciona?» para la ficha.
- **Qué elimina:**
  - la búsqueda de «¿dónde está pagar?» en cada visita;
  - el viaje a Cuentas por pagar para ver lo vencido;
  - la orden cargada que se pierde porque el proveedor estaba inactivo.
- **Pasos:**
  - «¿Cuánto le debo y qué venció?»: hoy son 2 clics y 3 pantallas, con dos números distintos (medido). Propuesto: 1 pantalla y un número (estimado).
  - Desactivar: de 4 a 3 clics (estimado).
- **Componentes:**
  - `_ProveedorContexto` reconstruido, como un solo parcial;
  - `.erp-datos`, `.erp-menu[popover]`, `data-confirm*` y `<details>`;
  - edición en `<dialog>` (descubrimiento, parte 4, §5.1-5.5).
- **Regla o contrato:** ninguna regla. POST nuevo: activar o desactivar, registrado en `inventario-acciones-mutantes.json`, con una prueba de que no cambia las asociaciones. Lectura nueva: el vencido y las órdenes abiertas del proveedor. Los bloques de dinero se cargan solo con `cuentasporpagar.view`, **del lado del servidor**, como hoy (descubrimiento, parte 2, §6.1.8).
- **Riesgo:** medio.
  - Cambian rótulos que citan las guías (`AyudaRotulosTests`), y dos guías usan `_ProveedorContexto` (descubrimiento, parte 4, §6).
  - El Gerente no ve dinero: su ficha queda con «Órdenes abiertas» y «Total en órdenes», salvo que apruebes A-3.
  - El POST nuevo se prueba con un proveedor que tiene productos, marcas y categorías asociados. «Reactivar» no se pudo validar en esta QA ([cobertura.md](cobertura.md) §3).
- **Dependencias:** S-02 (vocabulario) y S-14 (escala).
- **Recomendación:** RECONSTRUIR. Clasificación de PRV-13: CONSERVAR INDEPENDIENTE. Clasificación de PRV-16: CONVERTIR EN MENÚ DESPLEGABLE, que ya lo es; se reorganiza.

### S-02 · Un solo «¿cuánto le debo?»

- **Pantalla actual:**
  - PRV-13: «Le debés»;
  - CXP-01: «Saldo pendiente»;
  - CXP-13: «Le debés … en N comprobantes»;
  - CXP-20: «Saldo neto con el proveedor» y «Saldo de comprobantes»;
  - CXP-21: «Deuda total».
- **Por qué existe:** cada pantalla calcula su cifra con la consulta que tiene a mano (medido, «De dónde sale cada número»).
- **Problema:**
  - dos conceptos con cinco nombres;
  - el mismo rótulo «Le debés» da dos números: el neto en la ficha y el bruto en el pago;
  - los totales generales no restan lo que está a favor, y ninguna pantalla muestra ese total.
- **Evidencia:**
  - P-01, P-03 y la tabla de §4: el proveedor 3 da $ 200.400 y $ 239.600; el 159, $ 15.250 y $ 30.250;
  - P-01;
  - descubrimiento, parte 2, §7, inconsistencias de presentación.
- **Propuesta:** un vocabulario único en todo el módulo.
  - **Le debés** = el saldo neto: facturas y notas de débito, menos notas de crédito, pagos y adelantos. Es siempre la cifra grande. Si da negativo: «Tenés a favor $ X».
  - Debajo va el desglose: «Facturas sin pagar $ A − a favor tuyo $ B (notas de crédito $ … · adelantos $ …)». Si B es 0, la línea no aparece.
  - **Vencido** = la parte de «Facturas sin pagar» con el vencimiento pasado. Nunca se llama «Deuda total».
  - El encabezado de «Facturas y pagos» repite lo mismo para todos los proveedores: «Le debés · Vencido · Vence en 7 días · A favor sin usar».
  - «Por proveedor», que es la Antigüedad de hoy, muestra los tramos de «Facturas sin pagar», una columna «A favor sin usar» y la nota «Lo que está a favor no se descuenta de los tramos».
  - En la cuenta corriente, la nota de crédito lleva la misma aclaración que el anticipo: «ya restado en Le debés» (H-04).
- **Qué elimina:** 3 de los 5 rótulos, y la duda «¿cuál es el número verdadero?» antes de pagar.
- **Pasos:** no cambian. El beneficio es evitar el error de pagar el número más alto.
- **Componentes:** `.erp-datos` y `.erp-total`.
- **Regla o contrato:** ninguna regla; los cálculos no cambian (descubrimiento, parte 2, §1.12). Lecturas nuevas: el total general a favor, que hoy solo sale por SQL (medido), y el vencido por proveedor.
- **Riesgo:** bajo. Hay textos citados por guías y por las pruebas de contrato de Cuentas por pagar.
- **Recomendación:** MEJORAR, que acá es cambiar textos y agregar una lectura. Como es contenido, no lleva clasificación de pantalla. No cambia ninguna regla, así que no lo planteo como decisión. Igual se lo marco al propietario, porque fija qué cifra ve todos los días.

### S-03 · «Registrar pago» que usa lo que está a favor

- **Pantalla actual:** CXP-11, CXP-12, CXP-13, CXP-15, CXP-16, CXP-18, CXP-19 y TES-05.
- **Por qué existe y desde dónde se usa:**
  - pago y anticipo son dos operaciones del servicio, y cada una tiene su pantalla;
  - el origen de los fondos se administra en Tesorería;
  - hoy se llega a pagar por seis entradas (descubrimiento, parte 1, §8.3).
- **Problema:**
  - no avisa que hay notas de crédito o adelantos sin usar, y se paga de más;
  - el origen es obligatorio y no viene elegido;
  - si el origen no existe, hay que salir a Tesorería, y lo escrito se pierde;
  - «Registrar anticipo» solo está en el «Más» de la ficha;
  - la factura desde la que se entró no aparece primera: a 390 queda en y=1373.
- **Evidencia:**
  - P-02, recorridos 8 y 9: 4 clics y 674 px para la NC; 10 + 3 clics, 6 pantallas y 1 cambio de contexto para el anticipo;
  - P-08: 11 clics, 9 pantallas y 2 cambios de contexto para pagar sin un origen creado;
  - P-25; medido (390);
  - descubrimiento, parte 2, §1.8: `ObtenerNotasCreditoConSaldoAsync` y `ObtenerAnticiposConSaldoAsync` existen y ninguna pantalla las usa;
  - descubrimiento, parte 2, §6.1.1 y §6.1.5;
  - captura `administrador/cxp/pagar-3__d1366.png`.
- **Propuesta:**
  - **Lo a favor, arriba.** «Tenés $ 39.200 a favor. Usalo antes de pagar para no pagar de más.» Va una línea por cada NC y cada adelanto, con su botón «Usar en facturas».
    - El botón abre «Usar saldo a favor» (S-10), que es **una operación aparte, con su clave y su auditoría**. Al terminar vuelve a «Registrar pago» con los saldos nuevos.
    - Nada se ejecuta en serie (descubrimiento, parte 2, §6.1.1).
    - Si ya hay importes cargados, avisa: «Vas a salir del pago y se pierde lo marcado».
  - **La tabla de facturas:** la factura de origen va primera y marcada; después las vencidas; hay un botón «Marcar las vencidas».
  - **La cuenta de pago** («Sale de») viene elegida solo si hay una sola activa. Si hay varias, ninguna viene elegida: la última que usó esa persona va primera, con la marca «la usaste la última vez». Una cuenta equivocada deja el pago en otro total de Tesorería, y solo se corrige anulándolo.
  - **«+ Crear otra cuenta»** abre un `<dialog>` chico con nombre, tipo y código. El código sigue obligatorio y a la vista, como decidiste (D10 B): se sugiere a partir del nombre y se puede cambiar.
    - Guarda por el POST de Tesorería y deja la cuenta elegida sin recargar la página.
    - Pide `tesoreria.configure`. Sin ese permiso: «Pedile a quien administra la Tesorería que cargue la cuenta».
  - **Modo «Adelantar dinero (sin factura)»** en el mismo formulario: `( Pagar facturas | Adelantar dinero )`.
    - Cada modo envía a su acción de hoy (`Pagar` o `Anticipar`), con su propia `ClaveIdempotencia` (descubrimiento, parte 2, §6.1.5).
    - «Adelantar dinero» también está en el «Más» de la ficha y en «Facturas y pagos».
  - **El botón nombra el importe y el proveedor:** «Registrar pago de $ 81.000 a Abastecedora…». La barra fija ocupa una sola línea, con `scroll-padding-bottom` (P-11; descubrimiento, parte 4, §5.23).
  - **Después:** «Pago n.º 12 registrado», con «Imprimir orden de pago» y la vuelta a la cuenta corriente o a la orden, según de dónde vino.
- **Qué elimina:**
  - la pantalla «Registrar anticipo» como pantalla aparte (CXP-16);
  - el paso 1 (S-04);
  - el viaje a Tesorería;
  - el riesgo de pagar de más.
- **Pasos (estimados):**
  - usar un adelanto y pagar la diferencia: de 10 clics medidos más 3 estimados para volver al pago, 6 pantallas y 1 cambio de contexto, a 5 clics, 4 pantallas y ninguno;
  - pagar sin una cuenta creada: de 11 clics, 9 pantallas y 2 cambios, a 5 clics, 2 pantallas con un diálogo y ninguno;
  - con una sola cuenta activa, cada pago se ahorra una decisión.
- **Componentes:**
  - `_CxpImputacion`, que se conserva;
  - `.erp-barra-accion`;
  - `<dialog class="erp-dialogo">`;
  - `erp-sugerencias`, si se llega sin proveedor;
  - importes con `type="text" inputmode="decimal" data-rule="monto"` (descubrimiento, parte 4, §5.19).
- **Regla o contrato:** ninguna regla. Contratos y lecturas nuevos:
  - un `returnUrl` validado en AplicarAnticipo e ImputarNotaCredito;
  - una respuesta JSON de `Tesoreria/Guardar` para el diálogo, con la misma validación;
  - la lectura «última cuenta usada».
  La operación atómica «pagar usando lo que está a favor» es la decisión B-9.
- **Riesgo:** alto, porque es dinero.
  - El modo «Adelantar» necesita su propia clave, generada en el GET: la página lleva dos claves, y cada formulario tiene que conservar la suya al volver por un error (descubrimiento, parte 2, §4).
  - El defecto D-01 (pago duplicado con Atrás) se corrige antes (plan.md, B-1).
- **Dependencias:** S-04 y S-10 (la vista «Usar saldo a favor»).
- **Recomendación:**
  - CXP-13: RECONSTRUIR;
  - CXP-16: FUSIONAR CON OTRA PANTALLA (pasa a ser un modo de CXP-13);
  - TES-05, desde el pago: CONVERTIR EN MODAL.

### S-04 · Sin pasos «¿De qué proveedor…? → Continuar»

- **Pantalla actual:** CXP-06, CXP-11 y CXP-15. Además, los selects de proveedor de CXP-02, CXP-21, OC-04 y OC-10.
- **Por qué existe:** el formulario necesita el proveedor para cargar sus facturas o sus órdenes. Se llega así desde el listado de Cuentas por pagar sin filtro.
- **Problema:**
  - hay tres pantallas que solo sirven para elegir un proveedor;
  - se elige en un select nativo de 155 opciones, sin búsqueda, con los inactivos sin marcar y con nombres casi iguales;
  - durante la QA se cargó una factura al proveedor equivocado: «Demo 1» en lugar de «Demo 106».
- **Evidencia:**
  - P-20, el incidente real (`a3b/nuevo-comprobante/03-form-lleno__d1366.png`);
  - descubrimiento, parte 1, §8.9;
  - descubrimiento, parte 2, §6.1.9: quitar el paso es seguro;
  - P-20: 139 proveedores activos en la OC.
- **Propuesta:**
  - El proveedor es el primer campo del mismo formulario, con un buscador: el `erp-sugerencias` de localidades. Busca por nombre, por CUIT con o sin guiones y por contacto.
  - Cada opción muestra el nombre, el CUIT y «inactivo» cuando corresponde.
  - Al elegir, el formulario se completa con lo del proveedor: sus facturas en el pago y sus órdenes en el comprobante.
  - Después, la franja de arriba repite el nombre y el CUIT a 20 px, y el botón final lo nombra.
  - Si se llega desde la ficha, desde la OC o desde la fila de una factura, el proveedor ya viene y el campo no aparece, como hoy.
- **Qué elimina:** 3 pantallas, el clic «Continuar» y la decisión de recorrer 155 nombres.
- **Pasos:** registrar una factura desde Cuentas por pagar pasa de 4 clics, 4 pantallas y 2 decisiones a 4 clics, 2 pantallas y 1 decisión (estimado).
- **Componentes:** `erp-sugerencias` y `localidad-buscador.js` como base (descubrimiento, parte 4, §1.17 y §5.4). El pago sigue cargando su formulario por GET con `?proveedorId=`, porque la tabla de facturas depende del proveedor.
- **Regla o contrato:** ninguna regla. El GET sin proveedor muestra el formulario con el buscador en lugar del paso 1: es la misma ruta con otra vista. La búsqueda de proveedores ya existe en el listado.
- **Riesgo:** bajo-medio. Hay pruebas que fijan el paso 1: `cxp-envios` y `cuentas-por-pagar-flujo`.
- **Recomendación:** quitar los pasos 1. Clasificación: ELIMINAR (INTEGRAR EN PANTALLA PRINCIPAL), con la aprobación de A-1.

### S-05 · La orden de compra como hilo de la compra

- **Pantalla actual:** OC-15, OC-16 y OC-18; CXP-07, CXP-08 y CXP-13.
- **Por qué existe:** Compras y Cuentas por pagar se hicieron como libros separados. La OC es informativa en el comprobante: es una FK opcional (descubrimiento, parte 2, §5).
- **Problema:**
  - la OC no muestra su factura ni lo que se debe de ella;
  - la factura se vuelve a tipear, aunque la orden ya tiene el total y el IVA;
  - no hay «Pagar» desde la OC;
  - después de recibir, nada sugiere cargar la factura;
  - el detalle de la factura no lleva a la ficha del proveedor;
  - una OC puede tener varias facturas, sin tope ni aviso.
- **Evidencia:**
  - descubrimiento, parte 2, §0 y §1.5.6 y §5;
  - P-24; descubrimiento, parte 1, §9;
  - un dato de la base de QA: la factura A-0003-00009031, vinculada a la OC-2026-0903 de $ 9.000, es de **$ 36.300**, y ninguna pantalla lo señala (medido; capturas `administrador/cxp/cuenta-corriente-3__d1366.png` y `administrador/ordenes/ficha-confirmada-3__d1366.png`).
- **Propuesta:**
  - **El recorrido de la compra en la ficha de la OC**, debajo del título, como lista ordenada: «1 Pedida 30/12 (mandada 30/12) · 2 Mercadería: llegó 10 de 20 · 3 Factura A-0003-… $ 36.300 · 4 Pago: se deben $ 36.300».
    - El paso actual se marca con `aria-current="step"`.
    - Su acción es la principal de la pantalla: «Mandar al proveedor» → «Recibir mercadería» → «Cargar la factura» → «Pagar».
  - **Comparación en el paso 3:** si la factura no coincide con la orden o con lo recibido, aparece un aviso que no bloquea: «La factura suma $ 36.300 y la orden $ 9.000. Revisá si corresponde a esta orden.»
  - **«Cargar la factura»** abre el formulario del comprobante con la OC elegida.
    - A la derecha muestra «Total de la orden $ 9.000 · IVA incluido $ 1.561,98 · Lo recibido $ …» y el botón «Usar los importes de la orden», que completa neto e IVA, editables.
    - Debajo del total del formulario, la comparación en vivo.
    - Al guardar vuelve a la OC.
  - **«Pagar»** abre «Registrar pago» con esa factura marcada y, al terminar, vuelve a la OC.
  - **Al confirmar la recepción:** «Mercadería recibida. ¿Ya tenés la factura? (Cargar la factura)».
  - **Listado de órdenes:** suma el filtro rápido «Para facturar» (recibidas en todo o en parte, sin una factura vigente), y la fila de una orden Recibida ofrece «Cargar factura».
  - **El detalle de la factura** enlaza a la OC, como hoy, y además a la ficha del proveedor.
- **Qué elimina:** la doble carga de importes, 2 o 3 búsquedas por compra y la conciliación a ojo.
- **Pasos (estimados):**
  - la factura de una OC: de 3 clics y 5 campos, a 4 clics y de 1 a 3 campos (el número y, solo si difieren, los importes);
  - pagar la factura de una OC: hoy no hay camino directo; propuesto, 2 clics;
  - el ciclo completo: de 18 a 15 clics y de 10 a 5 campos (§9).
- **Componentes:** una `<ol>` con `aria-current="step"` (HTML nativo, sin JS), `.erp-encabezado`, `.erp-datos` y `.erp-barra-accion`.
- **Regla o contrato:** ninguna regla. Los importes del comprobante siguen siendo los que informa el proveedor: la orden es solo una sugerencia editable, que se acepta con un botón (descubrimiento, parte 2, §6.1.2). Lecturas nuevas:
  - los comprobantes vigentes de la OC, con su saldo;
  - los importes de lo recibido, calculados en el servidor, que es la autoridad de los cálculos;
  - el filtro «Para facturar».
  Contrato nuevo: `returnUrl` en Crear y en Pagar.
- **Riesgo:** medio.
  - El Gerente no tiene permiso de Cuentas por pagar: para él, los pasos 3 y 4 se muestran como estado, sin acción y sin importes («Lo carga Administración»), y el saldo no se carga (descubrimiento, parte 2, §3.4.1).
  - Una OC puede tener varias facturas: el paso 3 las lista todas.
- **Dependencias:** S-03, S-06 y S-10.
- **Recomendación:** RECONSTRUIR OC-15. Clasificación: CONSERVAR INDEPENDIENTE.

### S-06 · Estados de la orden más cortos y con nombres que se entienden

- **Pantalla actual:** OC-07, OC-08, OC-15, OC-16, OC-17 y OC-18, y los estados del listado.
- **Por qué existe:** el circuito Borrador → Enviada → Confirmada → En tránsito → Recibida (descubrimiento, parte 2, §2.1).
- **Problema:**
  - para recibir hay que marcar antes Enviada y Confirmada: dos confirmaciones irreversibles;
  - después de una entrega parcial, la orden dice «En tránsito» y «Fecha de recepción: Todavía no se recibió»;
  - «Marcar en tránsito» casi no aporta;
  - en un borrador aparecen juntos «Cancelar» y «Eliminar», sin explicar la diferencia.
- **Evidencia:** descubrimiento, parte 2, §1.5.5 y §6.1.3 y §6.2 (acciones candidatas a aligerarse); P-29, P-32.
- **Propuesta:**
  - «Marcar como enviada» pasa a llamarse «Mandar al proveedor». «Recibir mercadería» se conserva.
  - **Con la decisión A-2 aprobada:** «Recibir mercadería» aparece desde que la orden está Enviada, sin «Marcar como confirmada» antes.
  - **Sin A-2:** queda como hoy, con «Marcar como confirmada» antes de recibir. No propongo que el botón encadene los dos pasos, porque dejaría registrado un «Confirmada» que no ocurrió (descubrimiento, parte 2, §6.1.3).
  - «Marcar como confirmada» queda en «Más», para quien quiera registrar que el proveedor confirmó.
  - Nombre visible del estado: una orden «En tránsito» con algo recibido se muestra como «Recibida en parte (10 de 20)». «Fecha de recepción» aparece solo cuando la orden está completa; antes dice «Recibido: 10 de 20 · faltan 10». Es solo un rótulo: el estado guardado no cambia.
  - «Marcar en tránsito» queda en «Más», como decidiste (Q-42). Sirve para registrar que la mercadería salió antes de que llegue, y es el avance que tiene quien no puede recibir.
  - En la ficha de la orden, «Cancelar la orden (queda en el historial)» es un botón secundario a la vista, con su diálogo, como pedía D6 A. En la fila del listado sigue en «Más», para no sumar un botón rojo en cada renglón. En un borrador, «Eliminar (no queda registro)» sigue en «Más» y abre su página (D4 A).
- **Qué elimina:** de 1 a 2 clics y un diálogo por orden, y la lectura equivocada «no llegó nada».
- **Pasos:** de Enviada a recibida completa hoy son 6 clics: 2 del estado, medidos, más 4 de recibir, derivados. Propuesto: 4 con A-2, o 6 sin A-2, como hoy (estimado).
- **Componentes:** `data-confirm*` también en la ficha (descubrimiento, parte 4, §2.2) y `badge-erp`.
- **Regla o contrato:** el atajo directo es la decisión A-2, porque cambia una regla. Lo demás son rótulos y menús.
- **Riesgo:** medio.
  - `ordencompra-doble-envio.spec.js` y `OrdenCompraUiContractTests` fijan el camino de la ficha (descubrimiento, parte 4, §6).
  - `CambiarEstado` no lleva RowVersion (P-45); se corrige en la tanda técnica (B-10).
- **Recomendación:** REORGANIZAR las acciones. El paso Confirmada: CONVERTIR EN ACCIÓN DIRECTA.

### S-07 · Armar la orden sin perderla

- **Pantalla actual:** OC-10, OC-11, OC-12, OC-13 y OC-14.
- **Por qué existe y desde dónde se usa:** es el alta de la orden. Se llega desde el listado, la ficha, «Reponer», Alertas y Catálogo (descubrimiento, parte 3).
- **Problema:**
  - al entrar no se ve dónde se cargan los productos: el buscador queda bajo el pliegue y tapado por la barra fija;
  - salir por «Cancelar», por «Elegir otro proveedor» o por el enlace del producto no asociado descarta todo sin avisar;
  - para corregir una cantidad hay que quitar la fila y volver a buscar el producto;
  - un producto que se agrega dos veces pisa el precio anterior;
  - el proveedor se elige en un select de 139;
  - un producto del Catálogo sin proveedor asociado llega a un callejón sin salida;
  - desde «Reponer» no se elige el proveedor aunque haya uno solo posible;
  - la fecha de emisión no admite una orden de ayer.
- **Evidencia:**
  - P-11, P-05, P-23, P-16, P-48, P-18, P-19;
  - P-06;
  - P-05, P-16, P-18, P-11, P-20;
  - P-11, P-23;
  - captura `administrador/ordenes/nueva__d1366.png`.
- **Propuesta:**
  - **Orden de la pantalla:**
    - una franja con Proveedor (buscador), Emisión y Entrega en una sola fila;
    - enseguida, **Productos** (buscador, cantidad, precio y «Agregar»), visibles al entrar a 1366;
    - a la derecha, el panel «Total»;
    - al pie, en `<details>`, «Observaciones» y «Descuento». El descuento aparece en el total solo si hay uno.
  - **«Ya se la mandé al proveedor»** pasa a ser una casilla junto a «Guardar orden», en la barra: es la última decisión antes de guardar.
  - **Las líneas se editan en la tabla:** cantidad y precio son campos de la fila, con los mismos `Detalles[i].*`. «Quitar» deja el foco en la fila siguiente o en el buscador (descubrimiento, parte 4, §5.33).
  - **Producto repetido:** no pisa el precio. Aviso: «Ya estaba con 2 a $ 1.000. Ahora son 5 a $ 1.000. Si el precio cambió, corregilo en la fila.» El foco va a esa fila.
  - **Producto no asociado:** en la misma lista dice «X no está entre los productos de {proveedor}».
    - Con `proveedores.update`, ofrece «Agregarlo a sus productos y seguir»: se confirma y se sigue en la orden.
    - Sin ese permiso: «Pedile a quien administra proveedores que lo asocie. Mientras tanto podés guardar la orden como borrador.»
  - **El buscador de proveedor, cuando llega un producto** (desde Reponer, Catálogo o Alertas):
    - primero muestra «Tienen este producto» y, si hay uno solo, ya viene elegido;
    - después muestra «Otros proveedores», los que no tienen productos asociados y que el servidor ya acepta (descubrimiento, parte 2, §1.4).
    Así se sale del callejón de P-06 sin cambiar la regla.
  - **Cambiar de proveedor no borra las líneas:** marca las que no son de ese proveedor (C-4).
  - **Salir con líneas cargadas** abre un diálogo: «Tenés 3 productos cargados. ¿Salir sin guardar?», con «Seguir con la orden» y «Salir sin guardar». También avisa al cerrar la pestaña (`beforeunload`). «Cancelar» vuelve a la pantalla de origen.
  - **Fechas y descuento:** la fecha de emisión tiene el mismo límite que el servidor (P-18). Un descuento mayor que el subtotal se avisa junto al campo (DF-5).
- **Qué elimina:** los 2 cambios de contexto para asociar un producto, la orden perdida, y 3 clics y 215 px de scroll para corregir una cantidad.
- **Pasos (estimados):**
  - con un producto no asociado: de 12 clics, 5 pantallas y 2 cambios de contexto, a 7 clics, 3 pantallas y ninguno;
  - corregir una cantidad: de 5 clics y 215 px, a 2 clics y 0 px.
- **Componentes:** `erp-sugerencias` para el proveedor y los productos (descubrimiento, parte 4, §1.17), `.erp-tabla` con campos, `.erp-barra-accion` con `scroll-padding-bottom`, `<details>` y la confirmación compartida.
- **Regla o contrato:** ninguna regla. El servidor recalcula los totales (verificado: el servidor recalcula los totales). Contratos y lecturas:
  - endpoint nuevo para asociar un producto al proveedor, con `proveedores.update` y la misma lógica del servicio, sin borrar las demás asociaciones;
  - los proveedores sugeridos por producto, que `ProveedoresJson` ya trae.
- **Riesgo:** medio. `ordencompra-form.js` es el script más grande del módulo. Lo fijan `ordencompra-ui2`, `ordencompra-doble-envio` y las anclas de las guías (`compras-proveedor`, `compras-agregar`, `compras-guardar`; descubrimiento, parte 3).
- **Recomendación:** RECONSTRUIR OC-10 y OC-12, que comparten el formulario. Clasificación: CONSERVAR INDEPENDIENTE.

### S-08 · Recepción que no cambia los números sola

- **Pantalla actual:** OC-18 y el «Recibir mercadería» de la fila (OC-07).
- **Por qué existe:** registra el ingreso de stock, parcial o total.
- **Problema:**
  - si se escribe 15 y faltan 10, quedan 10 sin aviso;
  - un -2 pasa a 0;
  - al borrar el campo aparece «0», y lo que se escribe después queda «01»;
  - a 390, la barra fija tapa el primer campo;
  - Esc no cierra el modo recepción.
- **Evidencia:** P-15, P-11, P-45; el coordinador encontró la causa: `updateSummary()` reescribe el valor en cada `input` (`ordencompra-details.js:184-190`).
- **Propuesta:**
  - El campo acepta lo que se escribe.
  - Al salir del campo, si supera lo que falta, aparece junto al campo: «Escribiste 15 y faltan 10. Si llegaron de más, recibí 10 y avisale al proveedor.» La confirmación no avanza hasta corregir.
  - Lo que falta se muestra como ayuda: «faltan 10».
  - A 390, la barra ocupa una línea: «Entran 10 · [Confirmar recepción]». El resto del resumen va en el diálogo de confirmación.
  - Esc cierra el modo, y pide confirmar si ya hay cantidades cargadas.
  - Después de confirmar, aparece el paso siguiente del hilo (S-05).
- **Qué elimina:** una diferencia de stock sin rastro.
- **Pasos:** los mismos (3 clics la recepción parcial), sin cambios silenciosos. Quien más gana es quien recibe con el teléfono en la puerta.
- **Componentes:** validación en `change` y `blur` (descubrimiento, parte 4, §5.17), `setCustomValidity` y `.erp-barra-accion`.
- **Regla o contrato:** ninguna. El servidor ya rechaza más de lo pedido (descubrimiento, parte 2, §4, «Stock al recibir»).
- **Riesgo:** bajo. Prueba afectada: `ordencompra-recepcion-enteros.spec.js`.
- **Recomendación:** MEJORAR. Clasificación: INTEGRAR EN PANTALLA PRINCIPAL, que ya lo es.

### S-09 · «Facturas y pagos»: una pestaña con tres preguntas, y Tesorería adentro

- **Pantalla actual:** CXP-01 a CXP-05, CXP-21, TES-01 a TES-07 y la barra de pestañas (TRV-01).
- **Por qué existe:** Cuentas por pagar nació como libro de comprobantes, y Tesorería como un clasificador de egresos (descubrimiento, parte 2, §0).
- **Problema:**
  - el listado solo muestra comprobantes: no hay listado de pagos;
  - a un pago se llega por su fecha dentro de una factura, y no tiene número;
  - la búsqueda es solo por número de comprobante;
  - los filtros rápidos no tienen conteos y mezclan notas de crédito con facturas;
  - a 1366 se ven dos filas;
  - la Antigüedad es otra pantalla;
  - Tesorería da solo totales por origen, sin el detalle que los forma, y vive en otra pestaña.
- **Evidencia:**
  - P-22, P-21, P-33, P-13, P-28;
  - descubrimiento, parte 1, §6 y §8.4 y §8.12;
  - P-33;
  - barrido `cxp/index`: primera fila en y=490 a 1366 y en y=921 a 390, con 9,7 pantallas de alto;
  - captura `administrador/cxp/index__d1366.png`.
- **Propuesta:** la pestaña «Cuentas por pagar» pasa a llamarse **«Facturas y pagos»**, con tres subpestañas (`.modulo-subtab`).
  1. **Facturas** (el listado de hoy, rehecho):
     - arriba, en una línea, «Le debés · Vencido · Vence en 7 días · A favor sin usar» (S-02); cada cifra filtra;
     - búsqueda en vivo por número **o por proveedor** (`erp-listado.js`);
     - filtros rápidos con conteo y un solo vocabulario: «Por pagar (n) · Vencidas (n) · Pagadas · Todas». En «Más filtros» van «Sin pagar» y «Pago parcial» por separado, como decidiste (Q-42), y «Notas de crédito sin usar» y «Anuladas», que son lecturas nuevas;
     - por defecto, «Por pagar», ordenado por vencimiento, lo más urgente arriba;
     - la fila es clicable; cada fila tiene «Pagar»; el proveedor es un enlace a su ficha;
     - en la barra, «Cargar factura o nota» y «Adelantar dinero» como secundarios, y «Registrar pago» como primario.
  2. **Pagos hechos** (nueva; absorbe el resumen de Tesorería):
     - período a la vista: «Este mes · Mes pasado · Desde / Hasta», sin plegar;
     - arriba, los totales por cuenta de pago del período, que es lo que hoy da Tesorería;
     - abajo, la lista de pagos y adelantos: «Pago n.º 12 · 31/12 · Abastecedora… · $ 81.000 · Transferencia · Banco …»;
     - se filtra por proveedor y por cuenta, y los anulados van marcados;
     - cada fila abre el pago, y cada total por cuenta filtra la lista;
     - «Más ▾ › Cuentas de donde sale el dinero» abre la lista de orígenes, con alta y edición en `<dialog>`, desactivar y eliminar (TES-03 a TES-06);
     - el código del origen sigue obligatorio y a la vista, como decidiste (D10 B); el diálogo lo sugiere a partir del nombre y se puede cambiar;
     - una línea fija: «Registro administrativo: no mueve la Caja de ventas.»
  3. **Por proveedor** (la Antigüedad de hoy): con el vocabulario de S-02 y un enlace a la cuenta corriente de cada proveedor.

  El módulo queda con tres pestañas: Proveedores · Órdenes de compra · Facturas y pagos. `/Tesoreria` redirige a «Pagos hechos» (A-1).
- **Qué elimina:**
  - una pestaña del módulo;
  - la Antigüedad como destino aparte, que queda como subvista;
  - 2 pantallas de formulario de Tesorería, que pasan a diálogo;
  - buscar un pago a través de su factura.
- **Pasos (estimados):**
  - pagar una factura buscándola: de 4 clics y 4 pantallas, a 2 clics y 3 pantallas;
  - «¿cuánto debo en total y cuánto venció?»: de 1 clic y 2 pantallas, a ninguno y 1 pantalla;
  - «¿le pagué a X?»: hoy no hay dónde mirarlo (cuenta corriente con 674 px de scroll, estimado sobre medido); propuesto, 1 clic y escribir el nombre.
- **Componentes:**
  - `erp-listado.js` y `.erp-filtros-rapidos` con conteo;
  - `.modulo-subtab`, `data-erp-cards` y `.erp-menu[popover]`;
  - `<dialog>`;
  - encabezados ordenables, con un `<button>` en el `th` y `aria-sort` (descubrimiento, parte 4, §5.11).
- **Regla o contrato:** ninguna regla. Los permisos se controlan por bloque en el servidor (descubrimiento, parte 2, §3.2):
  - Facturas y Por proveedor: `cuentasporpagar.view`;
  - «Pagos hechos»: `tesoreria.view`, como hoy Tesorería. La lista de pagos pide además `cuentasporpagar.view`, porque son datos de Cuentas por pagar;
  - la pestaña del módulo aparece con cualquiera de los dos permisos, así que un rol a medida no gana ni pierde acceso. Se prueba en `NavegacionModulos` con un rol de cada lado;
  - administrar cuentas: `tesoreria.configure`.
  Lecturas nuevas: el listado de pagos y adelantos con sus filtros, la búsqueda por proveedor y los conteos de los filtros. Navegación: `NavegacionModulos.cs:126-133`, con su prueba `NavegacionModulosTests:44-47`.
- **Riesgo:** medio-alto.
  - Es el cambio de navegación más visible.
  - Afecta guías y anclas `tesoreria-*` (descubrimiento, parte 4, §3).
  - Hay usuarios que ya conocen la pestaña Tesorería.
  - El estado vacío de Tesorería se corrige de paso (P-28).
- **Dependencias:** S-02 y A-1.
- **Recomendación:**
  - CXP-01: REORGANIZAR;
  - TES-01: FUSIONAR en «Pagos hechos»; la pestaña se ELIMINA CON APROBACIÓN (A-1);
  - CXP-21: REUBICAR;
  - TES-05 y TES-06: CONVERTIR EN MODAL.

### S-10 · Un comprobante que sigue al papel, y la nota de crédito que se usa enseguida

- **Pantalla actual:** CXP-07, CXP-08, CXP-09, CXP-18 y CXP-19.
- **Por qué existe:** es la carga de los comprobantes del proveedor y la imputación de los saldos a favor.
- **Problema:**
  - el vencimiento queda debajo de la barra fija y se olvida;
  - a una nota de crédito se le piden vencimiento y orden de compra;
  - con «121.000», el total en vivo muestra $ 146,41;
  - la misma factura cargada con otro formato de número pasa como nueva;
  - después de cargar una nota de crédito hay que buscar dónde está «Aplicar a facturas»;
  - el detalle tiene tres tarjetas vacías antes de «Anular»;
  - aplicar una nota de crédito y aplicar un adelanto son dos pantallas iguales.
- **Evidencia:**
  - P-17, P-11, P-12; medido;
  - P-11, P-39;
  - P-42, verificado por el coordinador; descubrimiento, parte 2, §6.1.11;
  - descubrimiento, parte 1, §2.3: CXP-18 y CXP-19 usan el mismo `_CxpImputacion`;
  - captura `administrador/cxp/nuevo-comprobante-3__d1366.png`.
- **Propuesta:**
  - **(a) El formulario:**
    - sigue el orden del papel: Tipo → Número → Fecha → Vence → Neto → IVA → Total (calculado, como hoy) → ▸ Observaciones;
    - el Tipo es un selector segmentado: Factura · Nota de crédito · Nota de débito;
    - «Vence» tiene botones «Contado», «A 30 días» y «A 60 días», que calculan la fecha desde la emisión;
    - con una nota de crédito se ocultan «Vence» y «Orden de compra»;
    - los importes usan `type="text" inputmode="decimal" data-rule="monto"`;
    - si un importe es ambiguo, el aviso va junto al campo («¿18.150 son dieciocho mil ciento cincuenta? Escribí 18150») y el total muestra «—» en lugar de una cifra falsa; la regla no cambia: «18.150» sigue rechazado por ambiguo en todo el ERP (FIN-S-017, 14/12);
    - al salir del número, si hay uno del mismo proveedor con los mismos dígitos, avisa: «Ya cargaste B-8-9031 el 12/12 por $ 9.000 (Ver)». Es solo un aviso; normalizar la clave es la decisión B-3;
    - la barra fija ocupa una línea, con `scroll-padding-bottom`, así «Vence» nunca queda tapado;
    - si viene de una OC, lleva el panel de la orden de S-05.
  - **(b) «Usar saldo a favor»**, una sola vista para CXP-18 y CXP-19:
    - el título dice qué se usa: «Usar la nota de crédito NC-… ($ 19.200)» o «Usar el adelanto del 10/12 ($ 20.000)»;
    - muestra las facturas del proveedor y sugiere repartir el saldo empezando por las más viejas; la sugerencia se puede cambiar, y cada fila conserva su «Completar»;
    - cada tipo envía a su acción de hoy, y al terminar vuelve a la pantalla de origen (`returnUrl`);
    - al registrar una nota de crédito, si el proveedor tiene facturas con saldo, el sistema lleva directo a esta vista.
  - **(c) El detalle del comprobante:**
    - acciones arriba: Pagar · Usar en facturas · Más (Anular, Ver orden, Ficha del proveedor);
    - las secciones vacías no se dibujan;
    - los pagos se nombran «Pago n.º 12 del 31/12» y son enlaces.
- **Qué elimina:**
  - una pantalla: las dos de aplicar quedan en una vista;
  - 3 clics y 2 pantallas en «registrar y aplicar una nota de crédito»;
  - el total falso;
  - el vencimiento olvidado.
- **Pasos (estimados):** registrar y aplicar una nota de crédito pasa de 8 clics y 6 pantallas a 5 clics y 4 pantallas. El vencimiento pasa de tipear una fecha a 1 clic.
- **Componentes:**
  - un grupo de `radio` con estilo segmentado (nativo);
  - `.erp-campo`;
  - el resumen de errores común (descubrimiento, parte 4, §2.2 propone promover `cuenta-por-pagar-errores.js`);
  - `_CxpImputacion`;
  - `_CxpAnular`, que se conserva (descubrimiento, parte 4, §1.24).
- **Regla o contrato:** ninguna regla. El total sigue sin escribirse (CuentaPorPagarUiContractTests L149 y L187). Contratos y lecturas:
  - cambia a dónde se redirige después de crear una nota de crédito;
  - se agrega `returnUrl`;
  - una vista sirve a dos acciones;
  - lectura nueva: comprobantes parecidos del mismo proveedor.
- **Riesgo:** medio. Afecta las pruebas de contrato de Cuentas por pagar y `cxp-envios.spec.js`, que tiene 26 casos.
- **Recomendación:**
  - CXP-07: RECONSTRUIR;
  - CXP-18 y CXP-19: FUSIONAR CON OTRA PANTALLA;
  - CXP-08 y CXP-09: REORGANIZAR.

### S-11 · Volver al mismo lugar

- **Pantalla actual:** OC-07, la miga de OC-15, PRV-07, las migas y los «Cancelar» de Cuentas por pagar, el guardado de Tesorería y TRV-01.
- **Problema:**
  - cambiar el estado de una orden desde la fila vuelve a «Todas», sin la búsqueda y sin el proveedor; si se estaba en la ficha, se sale de ella;
  - eliminar un proveedor pierde la búsqueda;
  - las migas vuelven a la vista por defecto;
  - «Cancelar» en Nueva orden, Nuevo comprobante, Registrar pago y Anticipo, abiertos desde la ficha, lleva a los listados generales;
  - Tesorería pierde el período;
  - la memoria de las pestañas no guarda lo que se filtró con la búsqueda en vivo.
- **Evidencia:** P-07 (`a3a/oc-estados/11-listado-tras-accion__d1366.png`); descubrimiento, parte 1, §4 y §6 y §9.
- **Propuesta:**
  - toda acción que vuelve a un listado regresa a la URL de origen, con la búsqueda, los filtros, la vista, la página y el proveedor; se usa un `returnUrl` local y validado;
  - «Cancelar» y «‹ Volver» llevan adonde estaba la persona (la ficha, la orden o la cuenta corriente) y nombran el destino: «‹ Volver a la orden OC-2026-0903»;
  - la miga sigue llevando al listado general, y el listado recuerda sus filtros: `modulo-tabs.js` también los guarda después de `listado:resultados`;
  - un filtro de proveedor en el listado general de órdenes **no** convierte la pantalla en la pestaña de la ficha (descubrimiento, parte 1, §8.1).
- **Qué elimina:** una búsqueda repetida por cada acción en serie, por ejemplo al confirmar o recibir varias órdenes seguidas.
- **Pasos:** confirmar 5 órdenes buscadas hoy cuesta 3 clics y una búsqueda por orden (medido). Propuesto: los mismos clics y una sola búsqueda (estimado).
- **Componentes:** `returnUrl` con `Url.IsLocalUrl`, y `modulo-tabs.js`, que es compartido y tiene al coordinador como único escritor.
- **Regla o contrato:** ninguna regla. Contrato nuevo: un parámetro de vuelta en los POST de estado, eliminar y guardar. `desdeIndex` pasa a llevar la URL de vuelta.
- **Riesgo:** bajo-medio. Hay que validar el `returnUrl` para no abrir una redirección a otro sitio. Prueba afectada: `compras-avisos-error.spec.js`.
- **Recomendación:** MEJORAR. Es transversal al módulo.

### S-12 · Una cuenta corriente que se lee y se imprime

- **Pantalla actual:** CXP-20, CXP-14 y CXP-17.
- **Problema:**
  - «Notas de crédito sin aplicar» es un número sin enlace;
  - los adelantos se ven dos veces;
  - «Movimientos» no tiene período ni páginas, y a 390 la pestaña mide 6,8 pantallas en la exploración de Cuentas por pagar, y 4,2 con el proveedor 3 en el barrido;
  - «Debe», «Haber» y «Saldo neto» son jerga;
  - la impresión del navegador sale cortada y con los botones;
  - no hay orden de pago para imprimir;
  - la acción principal es «Nueva orden».
- **Evidencia:** P-02, P-25, P-27; medido; descubrimiento, parte 1, §8.5-8.7; P-34; captura `administrador/cxp/cuenta-corriente-3__d1366.png`.
- **Propuesta:** la pestaña tiene este orden.
  1. Las cifras de S-02.
  2. «Facturas por pagar», con «Pagar» en cada fila y [Registrar pago] como principal.
  3. «A favor sin usar»: una línea por cada nota de crédito y cada adelanto, con «Usar en facturas». Reemplaza la cifra sin enlace y la tabla «Anticipos» del final.
  4. «Movimientos», con período (los últimos 3 meses por defecto, y «Ver todo») y páginas. Columnas: «Fecha · Concepto · Compras y cargos · Pagos y créditos · Saldo».
  5. «Imprimir estado de cuenta» en «Más», con una hoja de impresión (`@media print`, como la de la OC). Es la impresión del navegador de esta misma vista, sin documento nuevo. La exportación del estado de cuenta quedó diferida el 23/11 y no entra.

  El detalle del pago tiene «Imprimir orden de pago».
- **Qué elimina:** la lista de adelantos repetida y los 674 px que hoy cuesta encontrar una nota de crédito.
- **Pasos:** usar una nota de crédito desde la cuenta corriente pasa de 4 clics y 674 px a 3 clics y 0 px (estimado).
- **Componentes:** `.erp-tabla`, `data-erp-cards` y `@media print`, con el patrón de `ordencompra-module.css:599-663`.
- **Regla o contrato:** ninguna regla. Lectura nueva: movimientos con período y página. Hoy el libro se calcula entero (CuentaPorPagarService L659-775), así que el saldo anterior al período tiene que venir del servidor.
- **Riesgo:** medio. El saldo corrido con páginas se tiene que calcular en el servidor.
- **Recomendación:** REORGANIZAR.

### S-13 · Diálogos en lugar de páginas para confirmar, y menús que no ofrecen lo imposible

- **Pantalla actual:** OC-20, TES-05, TES-06, PRV-06 a PRV-09, PRV-12 y la confirmación compartida.
- **Problema:**
  - eliminar una orden pasa por una página (3 pantallas), cuando todo lo demás usa un diálogo; lo decidiste así el 25/12 (D4 A) y se conserva;
  - «Eliminar proveedor» se ofrece para proveedores con historia, y el servidor lo rechaza recién después de confirmar;
  - el diálogo de cambios sin guardar dice «Cancelar» y «Confirmar»;
  - los paneles son `div[role=dialog]`;
  - la confirmación compartida tiene botones de 36 px con texto de 14 px.
- **Evidencia:** P-32, P-31, P-34; P-36; descubrimiento, parte 4, §1.13 y §4.
- **Propuesta:**
  - eliminar una orden sigue en su página (D4 A), con la escala, los textos y la vuelta al lugar nuevos;
  - en la fila del proveedor, «Eliminar» aparece solo si no tiene órdenes ni comprobantes (el dato lo trae el listado); si los tiene, se ofrece «Desactivar»;
  - el diálogo de cambios sin guardar usa verbos: «Seguir editando» y «Salir sin guardar»;
  - el mensaje de éxito nombra al proveedor: «Se eliminó a «X»»;
  - los paneles pasan a `<dialog>`;
  - la confirmación compartida pasa a texto de 16 px, botones de 40 px (44 en la acción principal) y peligro a 7:1 (la toca el coordinador).
- **Qué elimina:** las 2 páginas de Tesorería y el rechazo después de confirmar.
- **Componentes:** `<dialog>` con `showModal()` (descubrimiento, parte 4, §5.1-5.5) y `data-confirm*`.
- **Regla o contrato:** ninguna regla. Lectura nueva: «tiene historia», por fila. La ruta de `OrdenCompra/Delete` no cambia.
- **Riesgo:** medio. Cliente comparte `modal-form-base.js` (descubrimiento, parte 4, §6), y la confirmación compartida se usa en todo el ERP.
- **Recomendación:** TES-05 y TES-06: CONVERTIR EN MODAL. OC-20: MEJORAR, con su página (D4 A). Paneles: REEMPLAZAR.

### S-14 · Foco, barras, confirmación y zoom: la base legible (transversal; la toca el coordinador)

- **Problema y evidencia:**
  - la barra fija tapa el campo que tiene el foco en 4 formularios a 1366 (P-11);
  - la confirmación compartida es lo menos legible del módulo (P-36);
  - con zoom, las tablas no se reacomodan (P-37);
  - quedan textos y controles fuera de la escala aprobada (P-35, P-38);
  - el filtro elegido se distingue solo por el color, y el menú «Más» queda abierto al salir con Tab (P-39).
- **La escala no se cambia.** Rige la vigente del ERP, aprobada el 28/12 en el plan de Clientes: 13, 14, 15 y 16 px según el papel del texto, título de 22, importe principal de 28, y controles de 40 px, o de 44 en la acción principal y con puntero grueso. El agente que midió la accesibilidad tomó como meta 16 px parejos; el diagnóstico releyó sus cifras contra la escala aprobada (§6).
- **Propuesta:**
  - llevar a la escala lo que se sale:
    - el chip de 12 px;
    - las celdas de 14;
    - los botones de fila de 15;
    - las pestañas de 14;
    - las opciones del buscador de la orden, armadas por el JavaScript;
  - reservar el alto de la barra fija al desplazar el foco (`scroll-padding-bottom` en `#main-content` cuando hay una `.erp-barra-accion`), y que la barra ocupe una línea a 390;
  - la confirmación compartida con 16 px, botones de 40 px y 44 en la acción principal, foco visible y el color de peligro a 7:1;
  - las tablas con `data-erp-cards` pasan a tarjetas según el espacio del contenedor (`@container`);
  - 44 px con puntero grueso en botones de fila, ítems de menú y filtros;
  - una marca que no dependa del color en el filtro y la pestaña elegidos.
- **Riesgo:** medio. Todo lo compartido (`erp-legible.css`, `modulo-tabs.css`, la barra, la confirmación, `erp-table-cards`) tiene un solo escritor y se valida con QA en las pantallas de referencia de otros módulos (descubrimiento, parte 4, §6).
- **Dependencia: la tanda 0 de Clientes.** La decidiste el 28/12 y quedó hecha en parte en #469. Faltan cuatro piezas, que son las mismas que pide este plan:
  - el «Detalle con acción principal» promovido a `erp-detalle`;
  - la regla única de foco;
  - el par de colores de peligro a 7:1;
  - `min-block-size` en `input-erp` y `btn-erp-*`.

  Se hacen una sola vez, en la tanda 0 de este plan, para los dos módulos.
- **Recomendación:** MEJORAR, con alcance global. Va primero en el orden de tandas (plan.md §9).

### S-15 · Un listado de proveedores para trabajar

- **Pantalla actual:** PRV-01, PRV-03, PRV-06, PRV-08 y PRV-20.
- **Problema:**
  - la columna «Qué le compramos» dice «Sin cargar» en casi todas las filas;
  - no se ve la deuda ni las órdenes abiertas;
  - «Nuevo proveedor» baja a un segundo renglón;
  - el orden se elige en un select que recarga la página;
  - la búsqueda no encuentra por contacto;
  - el proveedor recién creado no aparece;
  - a 390, la primera tarjeta está en y=711.
- **Evidencia:**
  - P-13;
  - P-13, P-10, P-21;
  - descubrimiento, parte 4, §1.7;
  - barrido `proveedores/index-activos`: primera fila en y=381 a 1366 y en y=711 a 390, con 8 pantallas de alto.
- **Propuesta:**
  - columnas: «Proveedor (nombre, CUIT y contacto) · Le debés (y vencido) · Órdenes abiertas · Teléfono · Acciones»;
  - «Le debés» y el vencido se cargan solo con `cuentasporpagar.view`, del lado del servidor;
  - filtros rápidos de trabajo a la vista: «Con deuda vencida · Con órdenes esperando». El estado (Activos, Inactivos y Todos) va en «Más filtros», como en el listado de Clientes «como Inventario» que aprobaste el 29/12;
  - se ordena desde el encabezado, por Nombre y por Le debés. Los encabezados escriben los mismos `orderBy` y `orderDirection` de hoy, que Exportar lee (Q-42);
  - la búsqueda también encuentra por contacto y por teléfono;
  - «Nuevo proveedor» va en la misma fila que la búsqueda. «Importar / Exportar» y el aviso de Calidad van en el encabezado de la última columna, como en Clientes;
  - «Más» de la fila: Nueva orden · Registrar pago · Editar datos · Desactivar · Eliminar (solo sin historia);
  - al crear un proveedor se abre su ficha: el JSON de `CreateAjax` ya devuelve el id (`ProveedorController.cs:194`);
  - a 390, las herramientas quedan como franja sobre las tarjetas, como en Clientes.
- **Qué elimina:** la columna sin uso, la recarga al cambiar el orden y la búsqueda del proveedor recién creado.
- **Pasos (estimados):**
  - «¿A quién le debo más?»: hoy el listado no lo muestra; propuesto, 1 clic (ordenar por «Le debés»);
  - la primera fila sube a 1366 (hoy está en y=381) y a 390 (hoy en y=711). Las posiciones del borrador (y≈325 y y≈300) se estimaron con otra escala; se miden en la previsualización. Como referencia, el listado de Clientes quedó con la primera fila en y=372 a 1366.
- **Componentes:** `erp-listado.js`, `erp-tabla-columnas.js` (columnas configurables, como en Catálogo), `data-erp-cards` y `.erp-filtros-rapidos`.
- **Regla o contrato:** ninguna regla. Lecturas nuevas:
  - saldo neto, vencido y órdenes abiertas por fila, como agregado en la consulta del listado (hay que medir su costo);
  - el orden por deuda;
  - la búsqueda por contacto.
- **Riesgo:** medio. El agregado puede ser lento con muchos proveedores. `ProveedorIndexErrorCargaHttpTests` fija los parámetros del listado.
- **Recomendación:** RECONSTRUIR PRV-01. Clasificación: CONSERVAR INDEPENDIENTE.

## 5. Cuestionamiento por pantalla (§13.6)

La tabla completa, con las preguntas de §13.6 por interfaz, está en [plan.md](plan.md) §6. Responde, para cada una de las 79:
- ¿hace falta, o podría ser parte de otra pantalla?
- ¿qué sobra y qué falta?
- ¿qué tiene que ver primero la persona?
- ¿qué componente o alternativa nativa sirve?
- ¿cuál es la decisión?

**Lo que surge del cuestionamiento:**
- **Seis interfaces no hacen falta como pantalla propia:**
  - los tres pasos de elegir proveedor;
  - el formulario de anticipo, que es un pago sin facturas;
  - una de las dos vistas de aplicar saldo a favor;
  - la pestaña Tesorería como destino aparte.

  Sus funciones quedan en otro lugar (A-1). La página de eliminar orden también podría ser un diálogo, pero decidiste conservarla (D4 A).
- **Lo que más falta no es una pantalla, sino un dato a la vista:**
  - lo que se debe y lo vencido, en el listado y en la ficha;
  - lo que está a favor, en el pago;
  - la factura y su saldo, en la orden;
  - los pagos, en una lista.
- **Lo que sobra son pasos y cifras:**
  - desplegables de 155 nombres;
  - la confirmación de estados que no aportan;
  - cinco nombres para la deuda;
  - acciones que se ofrecen y después se rechazan;
  - secciones vacías antes de la acción.
- **Lo primero que tiene que ver la persona** casi siempre es una cifra con su acción al lado:
  - «Le debés», con «Pagar»;
  - «Faltan 6», con «Recibir»;
  - «Tenés a favor», con «Usar».
- **El 22 % se conserva como está** (17 de 79). Por ejemplo:
  - la búsqueda en vivo;
  - los estados vacíos con salida;
  - las anulaciones con motivo;
  - «Recibir todo lo que falta»;
  - la confirmación de cancelar una orden;
  - las páginas de compatibilidad para direcciones viejas.

  La lista de lo que funciona bien está en [plan.md](plan.md) §6 y en [cobertura.md](cobertura.md).

## 6. Accesibilidad y legibilidad

**Cifras a 1366, en 33 superficies con todo abierto** [MED]:

| Medida | Resultado | Meta |
|---|---|---|
| Violaciones de axe-core 4.11.3 (WCAG 2.2 AA) | **0**, también a 390, con Contador y con Gerente | 0 |
| Contraste por debajo de 4,5:1 (3:1 en texto grande) | **0** | 0 |
| Contraste por debajo de 7:1 | 13 textos en 5 casos; el peor, «Eliminar» de la confirmación, con 4,79:1 | 7:1 donde sea viable |
| Bordes de campo por debajo de 3:1 | 0 | 0 |
| Texto por debajo de 16 px | 1.176 de 1.561 (75 %); a 390, 1.144 de 1.566 | Escala vigente aprobada: 13, 14, 15 y 16 según el papel del texto |
| Texto por debajo de 13 px | 1 (el estado «Activo» de la ficha, 12 px) | 0 |
| Título visible | 22 px; subtítulos de 18 | 22 y 18 (escala vigente) |
| Objetivos por debajo de 44 px | 356 de 558 (64 %), casi todos de 40 a 41 px | 40 px; 44 en la acción principal y con puntero grueso |
| Objetivos por debajo de 40 px | los botones de la confirmación compartida (36 px) y los objetivos chicos que salva la separación | 0 en controles operativos |
| Tabulaciones antes del contenido | 17 en todas las pantallas; el salto al contenido funciona | — |
| Desborde horizontal del documento | 0 de 360 a 1920 y con zoom de 150 y 200 %; sí, dentro de tablas a 200 % (P-37) | 0 |

**Hallazgos.** P-11, P-36 y P-37 son ALTOS, y P-15 también lo es para accesibilidad (WCAG 3.3.1). El resto está en P-35, P-38 y P-39.

**La escala aprobada se respeta.** El agente de accesibilidad midió contra 16 px parejo y 44 px en todo: así salieron sus cifras de 75 % y 64 %. El diagnóstico las releyó contra la escala que aprobaste el 28/12 en el plan de Clientes. Esa escala no se vuelve a plantear, y lo que se corrige es lo que queda fuera de ella (P-35, P-38).

**Causa global, tanda del coordinador.** Casi todos los hallazgos de esta sección vienen de piezas compartidas: la confirmación compartida, la barra fija y el cambio a tarjetas por ancho de ventana. Corregirlos solo en el módulo duplicaría estilos ([plan.md](plan.md) §9).

**Refutado por el coordinador.** El agente informó que el enlace principal de cada fila (nombre, número de orden y número de comprobante) no muestra foco (H-02). La verificación lo refutó. El contorno lima de 2 px está en el pseudoelemento que cubre toda la fila (`wwwroot/css/erp-listado.css:126-139`) y la captura con foco lo muestra (`a5/foco-comparado/fila-enlace-nombre__con-foco.png`). El agente había medido solo el contorno del enlace. Se conserva como observación: el foco cumple 2.4.7, pero es fino para este usuario.

**Lo que está bien:**
- axe sin violaciones y contraste AA en todo el módulo;
- iconos ocultos para el lector y regiones completas;
- los drawers atrapan el foco, se cierran con Esc y devuelven el foco al botón que los abrió;
- la confirmación empieza en la opción segura;
- los buscadores son combobox ARIA correctos;
- el 98 % del texto crece con la letra del navegador.

**No comprobado:** lector de pantalla real, contraste alto de Windows (`forced-colors`) y pantallas táctiles reales.

## 7. Arquitectura frontend

- **Componentes canónicos que el módulo ya usa bien:**
  - `erp-listado` (búsqueda en vivo con `AbortController` y `history.replaceState`);
  - `.erp-menu[popover]` con `TheBury.anclarPopover`;
  - `<dialog>` compartido de confirmación con `data-confirm*`;
  - `_DialogoGuias` de la ayuda;
  - `data-prevent-double-submit`.
- **Lo que hay que retirar o unificar:**
  - los drawers a mano (P-46);
  - los cuatro resúmenes de errores (la mejor base es `cuenta-por-pagar-errores.js`);
  - los tres buscadores con lista (sobre `erp-sugerencias`);
  - las dos confirmaciones de estado;
  - las migas y paginadores copiados;
  - el código muerto (P-49).
- **Compartido con otros módulos**, con un solo escritor, el coordinador:
  - `modal-form-base.js` lo usa Cliente;
  - `erp-listado` está en 12 vistas;
  - `erp-legible`, `modulo-tabs` y `.erp-menu` son de todo el ERP;
  - `_CxpAlertas` está en 13 vistas.
- **Contratos que no pueden romperse:** ids, nombres de campo, `data-*`, rutas de `fetch` y los 84 `data-ayuda-ancla`. Si cambia un rótulo, la guía de ayuda se adapta en la misma PR. El detalle está en [descubrimiento.md](descubrimiento.md), parte 4, §3.
- **CSP:** sin `on*=`, `style=` ni scripts en línea en el módulo. La deuda es de diseño (colores fijos, estilos por JS y dos `!important` fuera de impresión), no de seguridad.

## 8. Modern Web Guidance (§7.5)

**Disponible y consultada.** Se ejecutó con `npx modern-web-guidance` (versión de la skill 2026_12_03-43a3eefc). Las búsquedas devolvieron además `light-dismiss-a-dialog`, `toolbar`, `breadcrumbs` y `search-hidden-content`, que se descartaron por no aplicar o por quedar cubiertas por otras. Se recuperaron 16 guías sin fallas:
- diálogos y capas: `dialog`, `declarative-dialog-popover-control`, `navigation-drawer`, `menu`, `viewport-aware-dropdowns`;
- formularios: `forms`, `required-field-feedback`, `accessible-error-announcement`;
- tablas y navegación: `responsive-table`, `sortable-table`, `tabs`, `accordion`;
- lectura y adaptación: `content-first-noise-reduction`, `accessibility`, `respect-os-text-scale`, `form-factor-adaptation`.

No hay guía de impresión ni de importes.

| Hallazgo | Guía | Alternativa nativa y del ERP | Baseline según la guía |
|---|---|---|---|
| Drawers a mano (P-46) | `dialog`, `navigation-drawer` | `<dialog>` con `showModal()`; el aviso de cambios sin guardar en el evento `cancel`; `::backdrop`; título `h1`; la lista del buscador dentro del diálogo como `popover="manual"` | `<dialog>` e `inert` ampliamente disponibles |
| Barra fija que tapa el foco (P-11) | `content-first-noise-reduction`, `form-factor-adaptation` | `#main-content:has(.erp-barra-accion){scroll-padding-bottom: alto de la barra}` y `env(safe-area-inset-bottom)` | ampliamente disponible |
| Tablas que no se reacomodan con zoom (P-37) | `responsive-table` | `@container` en `erp-table-cards`, en lugar del ancho de la ventana; `aria-labelledby` al título de la sección | container queries ampliamente disponibles |
| Errores por campo y resúmenes (P-39, P-48) | `required-field-feedback`, `accessible-error-announcement`, `forms` | `:user-invalid` para la marca; mensaje junto al campo con `aria-describedby`; el resumen recibe el foco **o** es región viva, nunca las dos; una sola región `polite` por página | `:user-invalid` ampliamente disponible |
| Cantidad que se corrige al teclear (P-15) | `forms` | validar en `change`/`blur` con `setCustomValidity`, sin reescribir lo tecleado; mostrar el máximo como ayuda | — |
| Importes en `type=number` (P-17) | `forms` | `type=text inputmode=decimal` con `data-rule="monto"`, como el precio de la orden | — |
| Desplegable de 155 proveedores (P-20) | `forms`, `viewport-aware-dropdowns` | buscador con lista sobre `erp-sugerencias` (combobox ARIA y popover) | Popover nuevo Baseline |
| «Ordenar» recarga al cambiar (P-48) | `forms`, `sortable-table` | encabezados ordenables con `<button>` dentro de `th scope=col` y `aria-sort` solo en la columna activa, o desplegable con botón | — |
| Conteo de resultados que no se anuncia (P-48) | `accessibility` | región `role=status` fuera de la región que se reemplaza, actualizada por `erp-listado` | — |
| Menús «Más» (P-39) | `menu`, `declarative-dialog-popover-control` | conservar `popover=auto` con `popovertarget` y `TheBury.anclarPopover`; nombrar el grupo; `<hr aria-hidden="true">` | Popover nuevo Baseline |
| Filtro elegido solo por color (P-39) | `tabs`, `accessibility` | indicador no cromático (borde grueso o subrayado y marca) | — |
| Objetivos chicos (P-38) | `form-factor-adaptation` | `@media (pointer: coarse)` con `min-block-size: 2.75rem` en botones de fila, ítems de menú y filtros | ampliamente disponible |
| Búsqueda y filtros | `forms` | envolver en `<search>`, ajustando la prueba de nombres únicos de regiones | `<search>` en los tres motores |
| Avisos que se ocultan solos (P-48) | `content-first-noise-reduction` | advertencias persistentes; el éxito con «Cerrar» o un tiempo largo (WCAG 2.2.1) | — |

**Descartado, con motivo:**
- `focusgroup`: soporte limitado. Los menús se recorren con Tab, como pide la guía cuando no hay `focusgroup`.
- Anclaje por CSS como único mecanismo: las dos guías no coinciden sobre su soporte. Se conserva `TheBury.anclarPopover`.
- Polyfills: serían dependencias nuevas y chocan con la CSP.
- `commandfor` en lugar de `popovertarget`: no aporta sobre lo que ya funciona.
- `closedby="any"`: un clic afuera no debe cerrar un formulario largo.
- `hidden="until-found"`, `meta text-scale`, consultas `scroll-state`, `moveBefore()`, `interpolate-size` y `text-wrap: pretty`: soporte limitado.
- Cerrar el drawer deslizando: es riesgoso en un formulario con datos.

**Qué se aplica en el plan:** las alternativas de la tabla, en las tandas que tocan cada pieza ([plan.md](plan.md) §9).

## 9. Eficiencia (§27.4)

**Cómo se midió.** Lo de hoy se midió en el navegador a 1366, con el usuario Administrador ([cobertura.md](cobertura.md) §4). Lo propuesto es estimado sobre los bocetos ([plan.md](plan.md) §8). Cada celda dice, en orden: clics · pantallas · campos · decisiones · desplazamiento · cambios de contexto.

| Tarea | Hoy (medido, salvo donde se aclara) | Propuesto (estimado) | Ahorro | S |
|---|---|---|---|---|
| T-09 Pagar una factura entera, buscándola | 4 · 4 · 1 · 2 · 0 · 0 | 2 · 3 · 1 · 1 · 0 · 0 | −2 clics, −1 pantalla, −1 decisión | S-03, S-09 |
| T-09 Pagar tres facturas juntas (desde Cuentas por pagar) | 8 · 4 · 1 · 3 · 0 · 0 | 6 · 3 · 1 · 1 · 0 · 0 | −2 clics, −1 pantalla, −2 decisiones | S-03, S-04 |
| T-10 Usar un adelanto y pagar la diferencia | 10 medidos y 3 estimados para volver al pago · 6 · 0 · 2 · 1 (476 px) · 1 | 5 · 4 · 0 · 1 · 0 · 0 | −8 clics (5 sobre lo medido), −2 pantallas, −1 cambio de contexto; **no paga de más** | S-03 |
| T-10 Usar una nota de crédito antes de pagar (desde la cuenta corriente) | 4 · 3 · 0 · 2 · 1 (674 px) · 0 | 3 · 3 · 0 · 1 · 0 · 0 | −1 clic, −674 px | S-12 |
| T-11 Registrar una nota de crédito y aplicarla | 8 · 6 · 3 · 3 · 1 · 0 | 5 · 4 · 3 · 2 · 0 · 0 | −3 clics, −2 pantallas, −1 decisión | S-10 |
| T-08 La factura de una orden | 3 · 3 · 5 · 1 · 1 · 0 | 4 · 3 · 1 a 3 · 1 · 0 · 0 | −2 a −4 campos, sin desplazamiento (+1 clic en «Usar los importes») | S-05 |
| T-08 Una factura desde Cuentas por pagar, sin proveedor | 4 · 4 · 4 · 2 · 1 · 0 | 4 · 2 · 4 · 1 · 0 · 0 | −2 pantallas, −1 decisión riesgosa | S-04, S-10 |
| T-04 Una orden con un producto no asociado | 12 (8) · 5 · 8 · 2 · 2 (68 px) · 2 | 7 · 3 · 4 · 2 · 0 · 0 | −5 clics, −2 pantallas, −2 cambios de contexto; la orden no se pierde | S-07 |
| T-07 Corregir una cantidad en un borrador | 5 (2) · 3 · 2 · 1 · 1 (215 px) · 0 | 2 · 3 · 1 · 0 · 0 · 0 | −3 clics, −215 px | S-07 |
| T-05 y T-06 De Enviada a recibida completa | 6 (2 medidos y 4 derivados) · 4 y 2 diálogos · 0 · 0 · 0 · 0 | con A-2: 4 · 3 y 1 diálogo · 0 · 0 · 0 · 0; sin A-2, como hoy | con A-2: −2 clics, −1 diálogo | S-06 |
| T-12 ¿Cuánto le debo a X? | 2 · 3 · 1 · 0 · 0 · 0, y otro número en Cuentas por pagar | 0 · 1 · 1 · 0 · 0 · 0 | −2 clics, −2 pantallas; un solo número | S-02, S-15 |
| T-12 ¿Cuánto debo en total y cuánto está vencido? | 1 · 2 · 0 · 0 · 0 · 0 | 0 · 1 · 0 · 0 · 0 · 0 | −1 clic, −1 pantalla | S-02, S-09 |
| T-14 Pagar con una cuenta que todavía no existe | 11 · 9 · 4 · 4 · 1 · 2 | 5 · 2 y un diálogo · 2 · 2 · 0 · 0 | −6 clics, −7 pantallas, −2 cambios de contexto | S-03 |
| T-14 Crear una cuenta de pago | 4 · 4 · 2 · 2 · 0 · 0 | 3 · 1 y un diálogo · 2 · 1 · 0 · 0 | −1 clic, −3 pantallas | S-09 |
| T-13 ¿Le pagué a X? (encontrar un pago) | No hay un lugar: ficha › Cuenta corriente y desplazar; unos 3 clics y 674 px (estimado sobre lo medido) | 1 clic y escribir · 1 pantalla | Pasa a existir el lugar | S-09 |
| T-03 Desactivar un proveedor | 4 · 2 y el panel · 0 · 1 · 0 · 0 | 3 · 2 y un diálogo · 0 · 1 · 0 · 0 | −1 clic; la acción queda a la vista | S-01 |
| Confirmar 5 órdenes seguidas, con búsqueda | 15 clics y 5 búsquedas (3 clics y una búsqueda por orden) | 15 clics y 1 búsqueda | −4 búsquedas | S-11 |
| T-15 Ciclo completo: orden desde la ficha, mercadería, factura y pago | unos 18 · 9 · 10 · 4: compuesto, 5 medidos, 2 medidos, 4 derivados, 3 medidos y 4 estimados | 15 · 8 · 5 · 2 | −3 clics, −1 pantalla, −5 campos, −2 decisiones | S-05, S-06, S-03 |

Lo que no se mide en clics es lo que más importa para esta persona:
- **pagar de más:** hoy el sistema no lo impide; el propuesto lo avisa y lo resuelve en el pago;
- **la orden perdida:** hoy hay 3 salidas sin aviso; en el propuesto, ninguna;
- **el proveedor equivocado:** hoy es una lista de 155 nombres; en el propuesto, un buscador y la confirmación con el nombre;
- **las diferencias de stock sin rastro:** hoy la cantidad se recorta sin aviso; en el propuesto, se avisa.

## 10. Revisión independiente y decisiones previas que se respetan

**Cómo se hizo.** Al final, un agente que no había participado revisó los cuatro documentos en solo lectura. Los contrastó con:
- el código y las capturas;
- las decisiones Q-41 y Q-42 del 25/12;
- el historial del módulo;
- los criterios de D-03;
- la aceptación del 23/11;
- el manual de usabilidad;
- los planes aprobados de Clientes y de Catálogo.

Su veredicto fue **requiere ajuste**. El trabajo de fondo estaba bien, pero el plan proponía lo contrario de varias decisiones tuyas, sin decirlo. Verifiqué cada punto en su fuente antes de corregirlo.

**Lo que se corrigió:**
- **Decisiones que el plan contradecía y ahora se respetan** ([plan.md](plan.md) §2.1):
  - eliminar una orden conserva su página (D4 A);
  - «Marcar en tránsito» sigue en «Más» (Q-42);
  - el código del origen sigue obligatorio y a la vista (D10 B);
  - «Sin pagar» y «Pago parcial» siguen como filtros (Q-42);
  - «18.150» sigue rechazado (FIN-S-017). El borrador lo presentaba como una regla de Cuentas por pagar, y es de todo el ERP;
  - el listado sigue el modelo «como Inventario» de Clientes, y las pestañas van de a dos por renglón a 390 (#470).
- **Decisiones que se vuelven a plantear, ahora con su antecedente:**
  - recibir desde Enviada (D3 C);
  - el Gerente en Cuentas por pagar (R-08);
  - el costo en las órdenes (D7 A y tu regla del 20/12);
  - normalizar el número de comprobante (AC-03-1);
  - los cheques heredados (D1 A y O-1).
- **El costo.** El borrador recomendaba aceptar que las órdenes muestren el costo a todos. Ahora se presenta como una excepción acotada a tu regla, solo para quien arma órdenes (A-4).
- **«Le debés»** dejó de ser una pregunta: ya la decidiste (D11 A) y el plan la aplica.
- **Un cambio funcional que se había escapado.** Desactivar un proveedor por el formulario de edición borraría sus productos, marcas y categorías. Ahora es un POST propio (S-01).
- **Hallazgos mal escritos:**
  - P-04 decía que «Total en órdenes» sale dos veces con el Gerente, y el código muestra que no;
  - P-44 trataba como defecto un pago con medio Cheque sin cheque asociado, que es lo que decidiste.
- **Hallazgos que faltaban:**
  - el tope de $ 20.000.000 en los importes (P-54);
  - que D6 A no se cumple en el código (P-32);
  - que las advertencias de la orden se borran solas, contra Catálogo A-2 (P-48);
  - el permiso de cotizaciones para editar un producto desde la ficha (P-50);
  - el permiso de «Pagos hechos» para un rol a medida (S-09).
- **Cifras:**
  - P-40 pasa a CRÍTICO;
  - los 13 clics del adelanto eran 10 medidos y 3 estimados;
  - el ciclo de 18 clics es una cifra compuesta;
  - la cuenta corriente de 6,8 pantallas era de otro proveedor;
  - hay 974 capturas, no 970;
  - las posiciones del listado propuesto se habían estimado con otra escala.

**Qué dejó el rediseño del 25/12 (T9, lotes L1 a L7).** Como pide la metodología, se revisaron las pantallas que ya se habían modificado.
- **Lo que funcionó y se conserva:**
  - la escala `erp-legible` en todo el módulo;
  - el encabezado común del proveedor (L2);
  - la búsqueda en vivo, los filtros con conteos y los estados vacíos con salida (L3 y L4);
  - una sola definición de lo que se ofrece por estado de la orden (L4);
  - el pago con la tabla común, con un total que no se escribe dos veces (L6);
  - los errores juntos, con un enlace a cada campo (L6);
  - la ayuda propia del módulo (L7).
- **Lo que trajo problemas nuevos:**
  - la barra fija de la recepción y del pago (L5 y L6) es la que tapa el foco y los avisos (P-11);
  - el total en vivo del pago (L6) es el que muestra la cifra falsa con «18.150» (P-17);
  - «Registrar pago» sin cuentas de pago (L1) manda a Tesorería, y se pierde lo escrito (P-08);
  - «Cancelar orden» quedó dentro de «Más», al revés de lo que dice el historial (D6 A, P-32);
  - las advertencias de la orden siguen borrándose solas (P-48).
- **Lo que T9 dejó pendiente y sigue pendiente:**
  - tu aceptación;
  - la prueba con un lector de pantalla real;
  - el margen de `.erp-datos`, que queda como está.

**Lo que la revisión no pudo verificar:**
- Las opciones originales de D1 a D11, porque la carpeta de la propuesta de T9 ya no existe. Se tomaron el texto de Q-41, el historial y los comentarios del código.
- El tope de $ 20.000.000 y el riesgo de desactivar por el formulario: se leyeron en el código, sin ejecutarlos.

## 11. Límites

- No cambian reglas de importes, saldos, stock, IVA, permisos ni la numeración fiscal. Lo que lo requiera va como decisión del propietario en [plan.md](plan.md) §2. Las reglas protegidas están en [descubrimiento.md](descubrimiento.md), parte 2, §4.
- Quedan fuera de alcance:
  - el reclamo al proveedor dentro de Devoluciones;
  - los reportes de compras;
  - Caja;
  - el menú lateral plegado, que corta la marca y los títulos de grupo, observado de paso en una captura;
  - la violación de axe propia de Movimientos de stock, en Inventario.
- Lo que no se pudo validar está en [cobertura.md](cobertura.md) §3.
