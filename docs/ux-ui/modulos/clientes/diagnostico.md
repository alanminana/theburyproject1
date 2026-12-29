# Clientes: diagnóstico

> Diagnóstico de la reevaluación integral (METODOLOGIA.MD §1.4) del menú Clientes, con sus cuatro pestañas: Clientes, Créditos, Cobranza y mora, y Documentación. Estado al 2026-12-28, **antes del rediseño**. Las líneas citadas son del commit 80040eb0. El alcance y lo que se vio en pantalla están en [cobertura.md](cobertura.md); el inventario, en [descubrimiento.md](descubrimiento.md); la propuesta, en [plan.md](plan.md). Las capturas de evidencia no se versionan.
>
> Marcas de evidencia: **[MED]** medido en el navegador · **[CAP]** visto en una captura · **[COD]** leído en el código · **[INF]** inferido, a confirmar antes de implementar.

## 1. Resumen ejecutivo (§27.1)

**Qué encontré.**
- **Alcance.** 113 interfaces en las cuatro pestañas:
  - 69 son propias del módulo;
  - 11 compartidas con otros módulos, sobre todo con Ventas; 7 dependencias necesarias y 12 relacionadas fuera de alcance;
  - 14 obsoletas o sin uso: acciones del servidor sin interfaz, alias y lecturas JSON, un panel de cliente sin consumidor, los diálogos Aprobar y Rechazar (para un estado de crédito que nada produce), acciones retiradas que redirigen y una pantalla sin enlaces de entrada.
- **El problema central no es la estética: la deuda y el cobro viven en lugares distintos.**
  - La ficha de un cliente con mora muestra «Mora: 50 días» y no ofrece ningún botón para cobrar.
  - Cobrarle una cuota a quien está en el mostrador lleva **6 clics y 4 pantallas** [MED].
  - Si la caja está cerrada, el ERP lo avisa **recién al confirmar**, después de cargar todo. El Gerente puede abrir el cobro pero no la caja, así que nunca lo completa [CAP].
- **El segundo problema es la letra.**
  - A 1366, un tercio del texto mide menos de 13 px y el 85 % menos de 16 [MED].
  - Donde hay dinero es peor: en la cartera de créditos, el 79 % del texto está debajo de 13 px; en la configuración del crédito de una venta, el 61 %.
  - Ninguna pantalla de trabajo usa la escala legible del ERP.
- **El tercero es el orden.**
  - En la bandeja de mora, a 1366, no se ve ningún cliente sin desplazar.
  - En «Pagar cuota» hay 11 cajas de información antes del campo del importe.
  - La ficha del cliente repite la aptitud tres veces.
  - Hay seis maneras distintas de nombrar el riesgo.
- **El cuarto, los datos que no coinciden.**
  - Créditos y Cobranza muestran cifras de deuda distintas en el mismo momento (36 clientes y $ 105.958 frente a 27 clientes y $ 120.000), sin explicar por qué.
  - Créditos y Documentación muestran solo el nombre de pila del cliente, por un defecto de mapeo.

**Qué funciona bien (se conserva).**
- **Cobro seguro:**
  - la vista previa del cobro la calcula el servidor;
  - «Confirmar» solo se habilita con una vista previa válida;
  - los pagos usan `RowVersion`, transacciones e idempotencia.
- **Baja bloqueada:** explica por qué no se puede.
- **Cobranza y mora es la pestaña más prolija:** sin `style=""`, sin script propio y con tablas que pasan a tarjetas.
- **Diálogos:** los de Créditos y Documentación son `<dialog>` nativos. 12 de los 17 diálogos, drawers y menús probados se manejan bien con teclado.
- **Herramientas del listado:** «Marcar varios» con Exportar, el menú «Importar / Exportar» y el aviso de Calidad de datos funcionan.
- **Sin errores técnicos de fondo:**
  - sin desborde horizontal en ninguna de las 328 capturas medidas;
  - sin errores de consola;
  - axe con tres violaciones en total.
- **Contrato:** la página del contrato del crédito es clara y legible.

**Qué funciona mal (prioritario).**
1. **No se puede cobrar desde la ficha** del cliente ni desde la de mora, y la caja cerrada se descubre al final (**CRÍTICO**).
2. **Letra de 12 a 14 px y controles de 34 a 36 px** en toda la operación diaria, sobre todo en Créditos (**CRÍTICO** para este usuario).
3. **En el cobro, un importe mayor que el saldo** deja a la vista una vista previa vieja que dice «Pagada», con el aviso a 700 px del campo (**ALTO**, es dinero).
4. **«Quién debe» se calcula de dos maneras** que no se explican.
   - La bandeja de cobranza no muestra filas sin desplazar.
   - Su indicador «Con acuerdo» siempre da 0.
5. **Nombres de pila solos** en Créditos y Documentación. Con homónimos, se puede abrir el crédito de otra persona (**ALTO**).
6. **Cinco caminos para cobrar** y siete botones rojos «Pagar» en el detalle de un crédito.
7. **Permisos que la pantalla no respeta:**
   - el Vendedor llega a una ficha de mora que le responde «Acceso denegado»;
   - el sueldo se ve en los drawers con solo permiso de consulta;
   - «Límites por puntaje» se muestra, en solo lectura, a quien no puede cambiarlo, y está en dos lugares.

**Qué conservaría:**
- la vista previa del cobro y su confirmación;
- los diálogos nativos de Créditos y Documentación;
- la estructura de la ficha de mora y su encabezado de indicadores;
- «Marcar varios», el menú «Importar / Exportar» (#459) y el aviso de Calidad de datos (#441);
- la configuración de mora, que ya usa la escala legible;
- la página del contrato del crédito;
- los diálogos compartidos «Actualizar datos» y «Completar datos del cliente»;
- las reglas de teléfonos, localidades oficiales, tipos de documento y validación de archivos, sin cambios.

**Qué reconstruiría:**
- **Un panel lateral «Cobrar»** que se abre desde la ficha, el detalle del crédito y la bandeja de cobranza.
  - Muestra el estado de la caja al abrirlo, las cuotas del cliente con lo vencido primero, el medio y la vista previa del servidor.
  - El botón dice el importe: «Confirmar cobro de $ X».
  - Usa los endpoints del pago múltiple que ya existen.
  - Las cuotas cubiertas por un acuerdo se cobran con el formulario del acuerdo; los pagos parciales o en dólares siguen en «Pagar cuota».
  - Antes de ser el camino principal, el pago múltiple tiene que frenar como el individual cuando el historial de punitorio está incompleto (decisión B-9).
- **El listado de clientes, la cartera de créditos y el listado de documentos** como tablas planas legibles, sobre los componentes del ERP: búsqueda en vivo, filtros rápidos con contador y menú «Más».
- **La ficha del cliente,** con una sola franja que diga si puede sacar crédito y una acción principal según el estado: «Cobrar» si debe, «Nueva venta» si no.

**Qué fusionaría:**
- alta y edición en un solo formulario con secciones desplegables (hoy son 5 pasos en el alta y pestañas en la edición, en drawer y en página);
- las cuatro vistas de «quién debe» en dos, cada una con su nombre: la bandeja de cobranza (pasados los días de gracia) y el filtro «Con cuotas vencidas» de la cartera (todas, en vivo);
- la ficha de mora como solapa «Cobranza» de la ficha del cliente;
- los diálogos de subida del listado de documentos y de la ficha en uno, y los tres de rechazo en uno. La página de subida y el diálogo de la venta se conservan: los usan Ventas y «Reemplazar».

**Qué eliminaría (con tu aprobación):**
- la página `Credito/CuotasVencidas`, sin enlaces de entrada: redirige a la cartera con el filtro «Con cuotas vencidas», que conserva «Imprimir o guardar PDF»;
- los diálogos Aprobar y Rechazar crédito, para un estado que nada produce;
- el segundo botón «Límites por puntaje», el de la ficha: es una regla global y queda en un solo lugar (decisión A-6);
- la columna y el filtro «Riesgo», que valen lo mismo para todos;
- las acciones del servidor sin interfaz, en una purga aparte.

**Impacto esperado** (estimado; se mide en la previsualización):
- cobrar una cuota pasa de 6 clics y 4 pantallas a 3 clics y 2 pantallas;
- ver quién debe, de 0 filas visibles a filas desde arriba;
- registrar un contacto, de 4 campos a 2;
- el listado de clientes, de 3,5 a unas 7 filas por pantalla, con letra de 16 px.

## 2. Alcance y método

- **Inventario y entorno:**
  - inventario completo en [descubrimiento.md](descubrimiento.md);
  - entorno descartable y matriz de cobertura en [cobertura.md](cobertura.md): 547 capturas en seis anchos, 328 medidas, 189 superficies.
- **Agentes:**
  - **descubrimiento técnico, procesos y permisos, y frontend** de cada pestaña (agentes 1, 2, 6 y 8);
  - **exploración visual y mediciones por tarea** (agente 3, el coordinador);
  - **UX y reingeniería** (agente 4);
  - **accesibilidad y legibilidad** desde el usuario de 60 años (agente 5);
  - **revisión independiente** del borrador (agente 7).
- **Correcciones del coordinador.** Cuatro hallazgos de los agentes se rehicieron en el navegador o en el código antes de este documento:
  - las cifras de deuda;
  - la causa del nombre de pila;
  - la entrega del acuerdo;
  - la configuración del crédito de la venta.
- **Revisión independiente.** El agente 7 contrastó el borrador con el código y encontró 24 puntos: 7 altos, 11 medios y 6 bajos. El coordinador verificó los altos y los incorporó antes de presentar. Los más importantes:
  - el pago múltiple ya emite el recibo, pero no frena con el historial de punitorio incompleto;
  - las cuotas de un acuerdo no se cobran por el pago múltiple;
  - unificar la cifra de mora es un cambio funcional;
  - mover «Límites por puntaje» a Configuración se lo quitaría al Administrador y al Gerente;
  - el circuito de la venta a crédito usa Documentación por cliente y la página de subida.

## 3. Problemas por causa raíz

Severidad según METODOLOGIA §12.5:
- **CRÍTICO:** impide operar o produce errores graves.
- **ALTO:** dificulta una tarea frecuente o confunde con dinero.
- **MEDIO:** genera fricción.
- **BAJO:** visual o de consistencia.

### R1. El cobro no está donde está la deuda

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-01 | **CRÍTICO** | **La ficha del cliente con deuda no permite cobrar.** El chip «Mora: N días» no es un enlace y no hay «Cobrar» ni «Ver mora». Desde Clientes, cobrar es listado → ficha → solapa Crédito → «Ver» del crédito → Pagar cuota. La ficha de mora tampoco cobra y su crédito no es un enlace | CLI-11, 12, 15; CRE-05, 10; MOR-09, 11 | [MED] 6 clics, 4 pantallas, 1 campo. [COD] `Views/Cliente/Details_tw.cshtml` no enlaza a `PagarCuota` ni a Mora; `Views/Mora/FichaCliente.cshtml:92` solo enlaza a la ficha del cliente |
| P-02 | **CRÍTICO** | **La caja cerrada se descubre al final.** «Pagar cuota» deja cargar el importe y el medio, y al confirmar responde «Debe existir una caja abierta para registrar el pago». El Gerente tiene permiso de cobrar pero no de abrir caja, así que el botón le falla siempre. «Nueva venta», en cambio, revisa la caja al abrir la pantalla | CRE-03, 10; MOR-15 | [CAP] rechazo con Administrador y Gerente. [COD] `VentaController.cs:513-516` (`RedirigirSiCajaCerradaAsync`) frente a la validación solo en el POST del cobro |
| P-03 | ALTO | **La cartera no lleva al detalle del crédito.** El número no es un enlace; «Registrar pago» de «En mora» vuelve a la cartera | CRE-01 a 03 | [COD] `Views/Credito/Index_tw.cshtml:366-377`; `_PanelClientePartial.cshtml` sin enlace a `Details` |
| P-04 | ALTO | **Cinco caminos para cobrar**: detalle, fila de cuota, pago múltiple de la cartera, Cuotas vencidas y adelanto, más el cobro del acuerdo en Mora. El detalle de un crédito con mora muestra «Pagar cuota», «Pagar cuota vencida» y un «Pagar» rojo por cuota: 7 botones rojos de 34 px, uno debajo del otro | CRE-03, 05, 10, 12, 13; MOR-15 | [CAP] detalle con mora. [COD] `Views/Credito/Details_tw.cshtml:161, 234` |
| P-05 | ALTO | **Con un importe mayor que el saldo,** el único aviso es una línea de 12 px a unos 710 px del campo. El campo sigue como válido y la vista previa conserva el cálculo anterior: «Importe ingresado $ 1.000,00 · Pagada». «Confirmar pago» queda deshabilitado sin decir por qué | CRE-10 | [MED][CAP] agente 5. [COD] `wwwroot/js/credito-pagar-cuota.js:51-56` (`invalidarPreview` no limpia los importes); `Views/Credito/PagarCuota_tw.cshtml:236-238` |

### R2. El mismo concepto en varios lugares, con nombres o números distintos

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-06 | ALTO | **«Quién debe» se calcula de dos maneras**, sin decirlo. Medido en el mismo momento:<br>• Créditos, pestaña «En mora», y Cuotas vencidas: **36 clientes, 122 cuotas, $ 105.958**.<br>• Panel y bandeja de Mora: **27 clientes, $ 120.000**.<br>La diferencia de clientes viene de los 3 días de gracia, que Mora descuenta. El importe de Mora es la foto que guardó el proceso al armar las alertas, y se refresca cuando el proceso vuelve a correr. Un pago hecho después no se ve en Mora hasta entonces. Además, «Con acuerdo» siempre da 0: el estado de gestión `AcuerdoActivo` existe pero ningún código lo asigna | CRE-02, 13; MOR-01, 02, 06, 07 | [MED] las cuatro pantallas leídas en el mismo minuto. [COD] `MoraService.cs:174` (fecha límite con los días de gracia), `:262-277` (el importe de la alerta es una foto), `:870-917` (la bandeja suma las alertas sin resolver), `:917` y `:992` (`TieneAcuerdoActivo` lee el estado `AcuerdoActivo`, que ningún código asigna; los que sí se asignan son `PromesaPago`, `EnGestion` y `Regularizado`) |
| P-07 | ALTO | **Seis maneras de hablar del riesgo:**<br>• «Riesgo MEDIO 60 %» en el listado, igual para todos: nadie lo mantiene y todo cliente nace «Aprobado condicional»;<br>• «Puntaje 3/5» y «Scoring» en la ficha;<br>• «Riesgo 6 pts» en el detalle del crédito;<br>• la Aptitud (Apto, No apto, condicional);<br>• «Riesgo moderado · NO BLOQUEA» en la configuración del crédito de la venta.<br>El listado filtra por el «Riesgo» que no cambia | CLI-01, 02, 07, 11, 15; CRE-05, 14 | [CAP]. [COD] `ClienteController.cs:1141` carga niveles que ninguna vista usa; `ClienteService.cs:672` sin llamadores |
| P-08 | ALTO | **Créditos y Documentación muestran solo el nombre de pila.** El listado y Ventas muestran «Apellido, Nombre» y la ficha, «Nombre Apellido». Con nombres repetidos, se puede abrir el crédito o el documento de otra persona. **Causa:** `CreditoViewModel.ClienteNombre` y `DocumentoClienteViewModel.ClienteNombre` escriben sobre `Cliente.NombreCompleto`, y sus mapas no los configuran. AutoMapper los completa por convención desde `Cliente.Nombre` y pisa el «Apellido, Nombre - DNI» que acababa de armar el mapa anidado | CRE-01, 03, 05, 14; DOC-01, 04 | [CAP] cartera, detalle, configuración de la venta, Documentación. [COD] `ViewModels/CreditoViewModel.cs:153-157`, `ViewModels/DocumentoClienteViewModel.cs:20-24`, `Helpers/AutoMapperProfile.cs:222-226, 487-489`. La columna `NombreCompleto` está vacía en todos los clientes de la base. Se confirma con una prueba al corregirlo (B-16) |
| P-09 | MEDIO | **Cuatro nombres para ir a la ficha** («Ver cliente», «Ver legajo del cliente», «Ver perfil del cliente», «Volver al Cliente») y dos para volver. Además hay **dos fichas** del mismo cliente, la del cliente y la de mora, con indicadores distintos | CLI-09, 11; CRE-05; DOC-02, 09; MOR-09 | [CAP] |
| P-10 | MEDIO | **La ficha repite:** la aptitud tres veces (indicador, banner y «Motivos de no aptitud»), BCRA dos y la documentación dos. Lo laboral, los ingresos y el cónyuge, que el formulario pide, no aparecen | CLI-11, 12, 14, 18, 20 | [CAP] ficha completa. [COD] agente 2 |

### R3. Letra y controles chicos

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-11 | **CRÍTICO** | **Texto operativo por debajo de 13 px, sobre todo donde hay dinero.** Sin contar la barra superior, a 1366 queda bajo 13 px:<br>• el 36 % del texto de Clientes (diálogos de la ficha, del 67 al 88 %);<br>• el 56 % de Créditos (cartera 79 %, Cuotas vencidas 79 %, detalle y cobro 56 %, configuración del crédito de la venta 61 %);<br>• el 6 % de Mora y el 0 % de Documentación, que igual quedan casi todo bajo 16 px.<br>Etiquetas, ayudas y errores miden 12 px y los campos, entre 13,3 y 14,4 px | Todas | [MED] agentes 3 y 5. [COD] `cliente-module.css:684-690, 694-702, 839-850`; `credito-module.css:397-420, 1600-1605`; `--erp-fs-min: 0.75rem` (`theme-ml.css:47`) |
| P-12 | ALTO | **Controles bajo 40 px:**<br>• 34 px: «Cobrar» de Cuotas vencidas (123 filas), «Registrar pago» de «En mora» y «Pagar cuota vencida»;<br>• 36 px: `.btn-sm` de la ficha y acciones de Documentación;<br>• 28 px: el paginador;<br>• 18 px: las casillas.<br>En Documentación hay hasta 6 íconos sin texto por fila | Todas | [MED] agente 5; 45 de 185 controles del listado bajo 40 px |
| P-13 | MEDIO | **Contraste.** Una sola falla AA: el chip de días de «En mora», 4,07:1 a 12 px. Lo crítico para cobrar (no apto, en mora, días de atraso, vencida) queda entre 5,5 y 6,9:1, por debajo del 7:1 de la casa. El texto blanco sobre el botón de peligro da 4,78:1. Entre el 9 y el 27 % del texto está en mayúsculas sostenidas | CRE-01, 02, 05; CLI-11; DOC-01, 09 | [MED] axe `color-contrast` y `color-contrast-enhanced` (99 nodos bajo 7:1) |
| P-14 | MEDIO | **Causa técnica común:**<br>• **Clientes y Créditos no usan la escala `erp-legible`:** en `Views/Cliente` no hay ningún uso de `erp-legible`, `erp-listado`, `data-erp-cards`, `erp-menu` ni `erp-dialogo`;<br>• **Clientes:** 74 botones `btn btn-*` contra 10 canónicos y un `cliente-module.css` de 3.267 líneas con clases genéricas globales;<br>• **Créditos:** 218 `style=""`.<br>Cada ajuste de tamaño hay que hacerlo pantalla por pantalla | CLI-*, CRE-* | [COD] agentes 6 y 8 |

### R4. Lo importante queda debajo de lo accesorio

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-15 | ALTO | **La bandeja de mora no muestra filas sin desplazar:** a 1366, los 12 filtros abiertos llenan la pantalla. Alertas mide 10,9 pantallas de alto a 1366 y 27,4 a 390, sin paginar | MOR-06 a 08, 19 | [MED] |
| P-16 | ALTO | **El listado de clientes muestra pocas filas:** la primera en y≈442, 3,5 filas por pantalla, de 89 px cada una. A 390 el título se corta, la barra de pestañas queda recortada y la primera tarjeta aparece a casi una pantalla. Con la letra del navegador en grande, la tabla desborda | CLI-01 a 03 | [MED][CAP] |
| P-17 | ALTO | **En «Pagar cuota» hay 11 cajas antes del importe:** «Estado del cálculo: Calculado», «(automática)», «La fecha y los importes se recalculan en el servidor al confirmar», etc. A 390 y con zoom de 200 % el campo queda a 2,7 pantallas. «Confirmar pago» no dice el importe | CRE-10, 12 | [CAP][MED]. [COD] `PagarCuota_tw.cshtml:114, 243` |
| P-18 | MEDIO | **La cartera está agrupada por cliente, sin paginar:**<br>• el primer cliente aparece en y≈550;<br>• llegar a las cuotas exige dos despliegues;<br>• mide 7,2 pantallas a 1366 y la pestaña «En mora», 16,9 (31,4 a 390);<br>• Cuotas vencidas mide 46 pantallas a 390 | CRE-01 a 03, 13 | [MED] |
| P-19 | MEDIO | **Documentación está agrupada por cliente:** se elige el cliente en un desplegable de 247 opciones, sin búsqueda por texto, y hay 9 columnas de contadores. Mide 11,3 pantallas a 390 y 20,2 con zoom de 200 % | DOC-01, 03, 04 | [CAP][MED] |
| P-20 | MEDIO | **En la baja, el motivo del bloqueo queda abajo** y se contradice: «Créditos activos 1» junto a «Créditos totales 0» | CLI-10 | [CAP] |

### R5. Textos de programador, valores internos y explicaciones permanentes

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-21 | MEDIO | **Valores internos a la vista:**<br>• «AprobadoCondicional» en la edición;<br>• «PendienteConfiguracion» y los demás nombres del enum en el filtro de Créditos;<br>• «Critica» sin tilde;<br>• «Formato image/jpeg» en el detalle de un documento;<br>• estados del filtro de Documentación tal como están en el código;<br>• «6.00» con punto decimal en la configuración del crédito de la venta | CLI-07; CRE-01, 14; MOR-01; DOC-03, 09 | [CAP]. [COD] `DocumentoClienteController.cs:610-622` |
| P-22 | MEDIO | **Textos de desarrollo:**<br>• «Las acciones de pago existentes conservan su comportamiento»;<br>• «Éste es el resultado persistido de la operación»;<br>• «Previsualización calculada por el servidor» y «El backend valida los importes finales; esta pantalla solo previsualiza»;<br>• «Datos preservados… en campos ocultos»;<br>• «Supera el umbral de NoApto de 30 días» y «1 pendientes»;<br>• «Identificadores Pago #13 · Caja #2»;<br>• plurales con paréntesis («cuota(s) vencida(s)»);<br>• el registro de procesos en milisegundos | CLI-06, 07, 15; CRE-05, 10 a 12, 14; MOR-19, 21 | [COD] `Credito/Details_tw.cshtml:229`; `PagarCuota_tw.cshtml:47, 114, 243`; `AdelantarCuota_tw.cshtml:53, 201`. [CAP] |
| P-23 | MEDIO | **Explicaciones fijas en pantalla** que el STANDARD §15 bis lleva a «¿Cómo funciona?»: «Recordá» y «Los datos se guardan de forma segura» en el alta, «Buenas prácticas» en la subida y el párrafo largo de Referencias. Clientes no tiene guía en el centro de ayuda | CLI-06, 21; CRE-05; DOC-12 | [CAP] |
| P-24 | MEDIO | **Textos equivocados o contradictorios:**<br>• el alta en página dice que el teléfono es obligatorio y no lo es;<br>• el diálogo de referencias dice que «no afecta el crédito» y la regla de aptitud dice lo contrario;<br>• «Aprobar» describe algo que no pasa;<br>• Documentación dice «PDF, JPG o PNG» y el servidor acepta también .doc y .docx;<br>• palabras sin tilde en Puntaje manual («calculo automatico», «Describi por que»);<br>• mayúsculas de título («Volver al Cliente», «Subir Documento»);<br>• en la configuración del crédito de la venta, el rótulo «Ver detalle por cuota» va sobre el importe de la cuota | CLI-08, 16, 21; CRE-06, 14; DOC-07, 12 | [COD] `Create_tw.cshtml:74`; `Details_tw.cshtml:1124` frente a `ClienteAptitudService.cs:310-318`; `DocumentoValidationHelper.cs:7-10` |
| P-25 | MEDIO | **Avisos que se pierden:** la ficha solo dibuja `Success` y `Error`, y `/Credito/Create` vuelve a la cartera sin el aviso `Info` que deja | CLI-11; CRE-24 | [COD] `Details_tw.cshtml:249-265`. [CAP] |

### R6. Acciones escondidas, ambiguas o peligrosas

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-26 | ALTO | **El menú de la fila de clientes queda tapado:** se abre hacia arriba y el encabezado tapa «Ver créditos», el primer ítem. Al cerrarlo con Escape el foco se pierde. Es un `<details>` propio, no el `.erp-menu[popover]` del ERP | CLI-04 | [CAP]. [COD] `Views/Cliente/Index_tw.cshtml:796, 1032`; `cliente-index.js:57-63, 179-182` |
| P-27 | ALTO | **Acciones que cambian datos sin confirmar:**<br>• «Ejecutar proceso ahora» del Panel de Mora;<br>• activar, marcar leída y resolver alertas;<br>• «Marcar incumplida» en promesas;<br>• «Verificar» un documento.<br>En el detalle de un documento ya verificado, «Reemplazar» es el botón principal | MOR-05, 13, 19; DOC-11 | [CAP][COD] `Views/Mora/Index.cshtml:45` |
| P-28 | ALTO | **Permisos que la pantalla no respeta:**<br>• el aviso de mora de la venta lleva al Vendedor a una ficha de mora que le responde «Acceso denegado»;<br>• «Límites por puntaje» se muestra en solo lectura a quien no puede cambiarlo, y el enlace al laboratorio de Créditos se ve sin permiso;<br>• el Cajero no puede cobrar un acuerdo de pago;<br>• los drawers muestran el sueldo y los datos del cónyuge con solo `clientes.view` | MOR-22, 15; CLI-06, 07, 17; CRE-01 | [CAP] roles. [COD] `Views/Cliente/Index_tw.cshtml:272`; agente 2 |
| P-29 | MEDIO | **Vocabulario de la baja:** «Desactivar» (barra de marcados), «Dar de baja» (rojo) y «Zona sensible» conviven sin explicar la diferencia. La baja es irreversible, y desactivar no revisa si el cliente debe | CLI-05, 10, 20 | [CAP][COD] |
| P-30 | MEDIO | **La tarjeta de un acuerdo activo apila tres formularios** en la columna angosta: registrar el pago, marcar incumplido con su motivo y cancelar con su motivo. Están uno debajo del otro, con el mismo peso y sin separación | MOR-14, 15 | [CAP] ficha de mora con acuerdo activo |

### R7. Formularios que estorban o pierden lo escrito

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-31 | ALTO | **Los formularios de la ficha de mora (contacto, promesa y acuerdo) pierden lo escrito** cuando el servidor rechaza, porque redirigen | MOR-16 a 18 | [COD] `MoraController.cs:213, 280, 399`. **No validado en el navegador:** no se logró provocar el rechazo |
| P-32 | ALTO | **El acuerdo se crea a ciegas:** sin vista previa de las cuotas ni del calendario y sin mostrar los límites que aplica el servidor (máximo de cuotas, entrega mínima). Queda en borrador y hay que activarlo aparte. El servidor sí rechaza una entrega mayor que el total | MOR-18 | [CAP]. [COD] `MoraService.cs:1579-1600` |
| P-33 | MEDIO | **Registrar contacto pide elegir a mano** la alerta, el medio y el resultado. Son 4 campos en una columna angosta, y el teléfono no es un enlace para llamar | MOR-12, 16 | [MED] 3 clics, 4 campos, 2 pantallas |
| P-34 | MEDIO | **El mismo formulario con dos modelos:** el alta va en 5 pasos que parecen pestañas y la edición en pestañas, cada uno en drawer y en página (`Create_tw`, `Edit_tw`), con dos scripts duplicados. Tiene 15 campos y el CUIL va en tres cajas. En el paso del cónyuge, el tipo de documento queda en «Seleccionar…» con la ayuda «DNI: 7 u 8 números» a la vista | CLI-06 a 09 | [CAP][MED] 15 campos. [COD] `cliente-form.js`, `cliente-modal.js` |
| P-35 | MEDIO | **Errores del alta sin asociar:** aparecen junto al campo pero sin `aria-describedby` ni región viva, a 12 px, y ningún campo está marcado como obligatorio. En la ficha de mora, 5 campos se identifican solo con el texto de ejemplo | CLI-06, 07; MOR-12 | [MED] agente 5 |
| P-36 | MEDIO | **«Límites por puntaje»:**<br>• 6 campos sin etiqueta (axe crítico);<br>• el foco se queda detrás del velo: 25 de 25 tabulaciones caen en el fondo;<br>• al cerrar, el foco se pierde;<br>• la misma tabla se edita en Configuración › Crédito personal, donde además pide `configuracion.update`, que por defecto tiene solo el SuperAdmin | CLI-17 | [MED] axe y teclado. [COD] `cliente-index.js:51-55`; `ConfiguracionPago/CreditoPersonal_tw.cshtml:247-282` |
| P-37 | ALTO | **Compartido. Un importe mayor que 20.000.000 vuelve al valor anterior sin ningún aviso.** Se probó con la entrega del acuerdo: al escribir 999.999.999 el campo queda en el valor previo, en 20.000.000 o en 9.999.999, según cómo se escriba, y se envía eso. Afecta a todos los campos de importe del ERP | MOR-18 y todo el ERP | [MED] campo y pedido leídos antes de enviar. [COD] `wwwroot/js/input-rules.js:26, 176, 306` |

### R8. Faltan los caminos entre pestañas

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-38 | ALTO | **Alertas y el Panel de Mora no llevan a la ficha ni al crédito.** Una prueba lo impide hoy (`MoraAlertasLogsUiContractTests`: solo enlaces a Index, Alertas y Logs). El texto de cada alerta queda congelado con el nombre, el documento y el importe del día en que se creó | MOR-03, 19, 20 | [CAP] alerta con el importe viejo junto a la deuda actual |
| P-39 | MEDIO | **`#referencias-card` no abre la solapa Datos.** Lo usan la autorización de la venta, la cotización y la validación de la venta | CLI-21 | [COD] `Venta/_VentaAutorizarRazones:17`, `CotizacionApiController:103`, `ValidacionVentaService:501` |
| P-40 | MEDIO | **Cuotas vencidas no tiene enlace de entrada.** «Ver cuotas en mora», en la cartera, cambia de pestaña. La página usa el punitorio heredado | CRE-13 | [COD] `Index_tw.cshtml:113-115` |
| P-41 | MEDIO | **El resultado del adelanto no tiene «Volver al crédito»** ni documentos. «Ver documento» de la ficha descarga en lugar de mostrar | CRE-12; CLI-18 | [COD] |
| P-42 | BAJO | **El mismo flujo cambia de módulo en el menú lateral:** la configuración del crédito de la venta marca «Clientes» y el contrato marca «Ventas» | CRE-14, 18 | [CAP] |

### R9. Configuración del crédito de una venta (compartida con Ventas)

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-43 | MEDIO | **La pantalla donde se pactan las cuotas es la de letra más chica del módulo:** 61 % del texto bajo 13 px a 1366. El resumen ocupa una columna derecha de 3,3 pantallas, con «Confirmar crédito» al final | CRE-14 | [MED][CAP] |
| P-44 | MEDIO | **El importe destacado no coincide con ninguna cuota.** Con 12 cuotas de un total de $ 2.120, el resumen muestra $ 176,67, mientras el detalle muestra 11 cuotas de $ 176,66 y una de $ 176,74. Es una diferencia de redondeo en la vista, no en lo que se cobra | CRE-14 | [CAP]. **[INF]** a confirmar en el armado del resumen antes de tocarlo |
| P-45 | BAJO | **«Cantidad de cuotas» es un campo de texto libre,** aunque la ayuda dice que solo valen 3, 6 o 12 | CRE-14 | [CAP] |

### R10. Técnica frontend

| Id | Sev. | Problema | Pantallas | Evidencia |
|---|---|---|---|---|
| P-46 | ALTO | **Los resultados del buscador de garante no se operan con teclado** (WCAG 2.1.1, nivel A). «Buscando» y «Sin resultados» no se anuncian | CLI-13 | [MED][COD] `cliente-garante.js:118-160` |
| P-47 | MEDIO | **El foco se ve de tres maneras:** contorno lima, el anillo de 1 px del navegador, y solo borde y sombra en los campos. Con colores forzados, el campo de búsqueda de Mora no muestra ninguno | Todas | [MED]. [COD] `cliente-module.css:72-78, 712-716`; `credito-module.css:426-430`; `shared-components.css:742-746` |
| P-48 | BAJO | **Deuda técnica:**<br>• **diálogos:** nueve `div role="dialog"` con cinco maneras de manejar el foco, y tres familias de estilos (`.cred-dlg`, `.documento-dialog`, `div role="dialog"`) frente al canónico `.erp-dialogo`;<br>• **estilos en línea:** 181 `style=""` en Cliente y 218 en Crédito;<br>• **Documentación:** motor propio de tabla a tarjetas con 13 `!important` y un `<dialog>` armado por cada cliente de la página;<br>• **listado de clientes:** las tarjetas repiten el marcado de la tabla;<br>• **medios de pago:** escritos a mano en cinco vistas;<br>• **código muerto:** la solapa `t-refs`, el parámetro `tab` y `cliente-index.js` cargado en la ficha solo para Límites | CLI-*, CRE-*, DOC-* | [COD] agentes 1, 6 y 8 |

**Severidades:** 3 críticos, 18 altos, 24 medios y 3 bajos, en 48 problemas.

## 4. Simplificación estructural

Resumen. El detalle de cada oportunidad (pantalla actual, funcionalidad, motivo, pasos, componente, riesgo y dónde queda cada función) está en [plan.md](plan.md) §5.

| Id | Oportunidad | Clase (METODOLOGIA) | Problemas |
|---|---|---|---|
| S-01 | «Cobrar» desde la ficha, el detalle del crédito y la bandeja, en un panel lateral con la caja a la vista | CONVERTIR EN ACCIÓN DIRECTA + PANEL LATERAL | P-01, 02, 04 |
| S-02 | La bandeja de cobranza como lista de trabajo, con filtros rápidos; el Panel y Cuotas vencidas fusionados | FUSIONAR (con aprobación) | P-06, 15, 18 |
| S-03 | La ficha de mora como solapa «Cobranza» de la ficha del cliente | FUSIONAR (con aprobación) | P-01, 09, 28 |
| S-04 | Cartera de créditos como tabla plana con enlace al detalle | RECONSTRUIR | P-03, 08, 11, 18 |
| S-05 | Detalle del crédito con una acción principal | REORGANIZAR | P-04, 07, 22 |
| S-06 | «Pagar cuota» con el importe primero y el desglose plegado | MEJORAR | P-02, 05, 17 |
| S-07 | Listado de clientes legible, con filtros rápidos y menú «Más» | RECONSTRUIR | P-16, 26, 07 |
| S-08 | Registrar gestión de mora en un panel que no pierde lo escrito | PANEL LATERAL | P-31, 32, 33 |
| S-09 | Alta y edición en un solo formulario | FUSIONAR | P-34, 35 |
| S-10 | Ficha del cliente sin repeticiones y con acción principal | REORGANIZAR | P-01, 07, 10 |
| S-11 | Registro de procesos y «Ejecutar proceso» como opciones avanzadas | RESERVAR PARA AVANZADAS | P-22, 27 |
| S-12 | «Límites por puntaje» en un solo lugar, con su diálogo arreglado | ELIMINAR POR REDUNDANCIA (el duplicado, con aprobación) | P-28, 36 |
| S-13 | Documentación como listado plano con búsqueda | RECONSTRUIR | P-12, 19 |
| S-14 | Un diálogo de subida para el listado y la ficha, y uno de rechazo | FUSIONAR | P-24 |
| S-15 | Baja en un diálogo que dice primero si se puede | REEMPLAZAR | P-20, 29 |
| S-16 | Una sola forma de decir cada cosa (textos) | SIMPLIFICAR TEXTOS | P-09, 21, 22, 24 |
| S-17 | Guía «¿Cómo funciona?» de Clientes, después de aceptado el rediseño | INTEGRAR EN PANTALLA PRINCIPAL | P-23 |

## 5. Cuestionamiento por pantalla (§13.6)

Las 14 preguntas de §13.6, condensadas en lo que cambia la decisión.

| Pantalla | ¿Necesaria? | ¿Se resuelve o fusiona en otra? | Qué sobra | Qué falta | Mejor manera |
|---|---|---|---|---|---|
| Listado de clientes | Sí, es la entrada diaria | No; las tarjetas duplicadas sí se fusionan con la tabla | «Riesgo» igual para todos, la tabla global de límites | Quién tiene deuda vencida; el teléfono como enlace | El listado de Ventas ya aceptado |
| Ficha del cliente | Sí, es el centro del módulo | Absorbe la ficha de mora | Aptitud ×3, BCRA ×2, documentación ×2, cinco conceptos de riesgo | Cobrar, Nueva venta, lo laboral y los ingresos (con permiso) | Encabezado con una acción principal según el estado |
| Alta y edición | Sí | Drawer y páginas en un solo formulario | «Recordá», «Los datos se guardan de forma segura», cinco pasos para 15 campos | Qué es obligatorio; en qué parte quedó un error | El formulario único de Inventario |
| Baja | La acción sí; la página no | Un diálogo desde la ficha o la fila | La ficha entera repetida | El enlace a los créditos que la bloquean | Diálogo con el bloqueo primero |
| Cartera de créditos | Sí | Absorbe «En mora» como filtro | El banner rojo grande, dos despliegues | Enlace al detalle, paginación, nombre completo | Una fila por crédito |
| Detalle de crédito | Sí | No | Tres botones de pago, textos de desarrollo | Volver a la cartera con el filtro | Una acción principal y «Más» |
| Pagar cuota | Sí, para el pago parcial | El caso común va al panel «Cobrar» | 11 cajas antes del importe | La caja al abrir; el importe en el botón | Importe primero, desglose plegado |
| Adelantar cuota | Sí, poco frecuente | En «Más» del detalle | «Calculada por el servidor», «persistido» | Volver al crédito al terminar | El mismo orden que Pagar cuota |
| Cuotas vencidas | No | Sí, en el filtro «Con cuotas vencidas» de la cartera | — | — | Retirarla y redirigir a ese filtro, con su impresión |
| Configurar el crédito de la venta | Sí, dentro del flujo de Ventas | No | Texto técnico y el resumen de 3,3 pantallas | Elegir las cuotas entre las que valen | Escala legible y el resumen arriba (con Ventas) |
| Panel de mora | No como pantalla aparte | Sus indicadores, en los filtros de la bandeja | «Últimas ejecuciones» | Que los indicadores lleven a la lista | Fusionarlo con la bandeja |
| Bandeja de mora | Sí, es la lista de trabajo de la cobranza | Absorbe el Panel; Cuotas vencidas y En mora pasan al filtro de la cartera | 12 filtros abiertos | Cobrar y registrar contacto desde la fila | Búsqueda y filtros rápidos; el resto plegado |
| Ficha de mora | El contenido sí; la pantalla aparte no | Solapa «Cobranza» de la ficha | Los datos del cliente que repite la otra ficha | Cobrar; el crédito como enlace; llamar | Solapa + panel lateral de gestión |
| Alertas | Sí, como segunda pestaña | No | El texto congelado | Ir a la ficha | Paginada y con enlace |
| Registro de procesos | Para soporte, sí; para el mostrador, no | Configuración de mora | Duración en ms | — | Reservarla para avanzadas |
| Listado de documentos | Sí | Agrupado y plano en una sola tabla | 9 columnas de contadores, 6 íconos por fila | Buscar por nombre o documento | Un documento por fila, «Ver» y «Más» |
| Detalle de documento | Sí, para ver y decidir | No | «Formato image/jpeg» | Volver con el filtro | «Verificar» como principal si está pendiente |
| Página de subida | No para el uso diario | El diálogo único | «Buenas prácticas» | — | El diálogo |

## 6. Accesibilidad y legibilidad (agente 5)

Evaluado desde el usuario objetivo: unos 60 años, le cuesta leer letra chica, usa el ERP todo el día. Cumple, y se conserva:

- sin desborde horizontal a 320 px en 26 pantallas (WCAG 1.4.10);
- el espaciado de texto de WCAG 1.4.12 no corta nada en 33 superficies;
- entre el 92 y el 100 % del texto crece con la letra del navegador;
- las solapas de la ficha y de la cartera siguen el patrón completo de pestañas;
- 12 de los 17 diálogos, drawers y menús funcionan bien con teclado.

| Id | Sev. | Hallazgo | Criterio | En este documento |
|---|---|---|---|---|
| H1 | **CRÍTICO** (por perfil) | La escala de letra está por debajo de la del ERP en todo el módulo | STANDARD §6; METODOLOGIA §14.1 | P-11, P-14 |
| H2 | ALTO | Errores chicos, lejos del campo o sin anunciar (cobro, alta, ficha de mora, límites) | WCAG 3.3.1, 3.3.3, 1.3.1, 4.1.3, 3.3.2 | P-05, P-35, P-36 |
| H3 | MEDIO | «Límites por puntaje» no gestiona el foco (pantalla de uso poco frecuente) | WCAG 2.4.3, 2.4.11 | P-36 |
| H4 | ALTO | Los resultados del garante no se eligen con teclado | WCAG 2.1.1 (A), 4.1.2, 4.1.3 | P-46 |
| H5 | MEDIO | El menú de fila pierde el foco al cerrarse | WCAG 2.4.3 | P-26 |
| H6 | MEDIO | Tres indicadores de foco; ninguno en colores forzados en Mora | WCAG 2.4.7 (cumple), 2.4.13 | P-47 |
| H7 | MEDIO | Objetivos de 18 a 36 px | Casa: 40 y 44 px (WCAG 2.5.8 cumple) | P-12 |
| H8 | MEDIO | Contraste AA con una falla; lo crítico para cobrar, bajo 7:1 | WCAG 1.4.3; casa 7:1 | P-13 |
| H9 | MEDIO | Mayúsculas sostenidas como énfasis | METODOLOGIA §14 | P-13 |
| H10 | MEDIO | Datos recortados que solo se ven con el mouse (`title`); el listado no aguanta la letra grande | WCAG 1.4.4 (cumple en general) | P-16 |
| H11 | MEDIO | Con zoom de 200 %, el primer dato queda a 2 a 3,5 pantallas | Esfuerzo; no es falla WCAG | P-15 a P-18 |
| H12 | MEDIO | Lenguaje técnico, ambiguo o mal escrito | METODOLOGIA §14.5, §20 | P-21, P-22, P-24 |
| H13 | BAJO | Contenido dinámico sin anunciar (conteo de marcados, «Cargando formulario…») | WCAG 4.1.3 | P-46 |
| H14 | BAJO | La barra superior global tiene texto de 12 px | Global, del coordinador | — |
| H15 | BAJO | Títulos falsos (`div.sec-title`) y niveles desordenados | WCAG 1.3.1 | P-48 |

**No validado:**
- lector de pantalla real: los anuncios se dedujeron del DOM;
- zoom real del navegador, emulado con el tamaño de la ventana;
- contraste alto real de Windows;
- errores que devuelve el servidor en Create, Edit y el acuerdo.

## 7. Arquitectura frontend

- **Clientes:**
  - `cliente-module.css` tiene 3.267 líneas con clases genéricas globales (`.label`, `.field`, `.btn`);
  - hay 181 `style=""` y nueve `div role="dialog"` con foco propio;
  - las tarjetas del listado repiten el marcado de la tabla (`#clientes-cards`);
  - los scripts del alta y la edición duplican funciones enteras (`cliente-form.js`, `cliente-modal.js`).
- **Créditos:**
  - 218 `style=""`, seis variantes de resumen de importes y tres formateadores de moneda propios;
  - los diálogos ya son nativos (`.cred-dlg`), y la impresión no fuerza texto oscuro.
- **Cobranza y mora:** es la pestaña más sana. Usa componentes canónicos (`data-erp-cards`, `<details>`), sin `style=""` ni script propio. Su deuda es el tamaño de la letra y un encabezado de ficha fuera del estándar.
- **Documentación:**
  - tiene un motor propio de tabla a tarjetas, con 13 `!important`;
  - arma un `<dialog>` completo por cada cliente de la página;
  - el paginador muestra todos los números.
- **Entre pestañas:**
  - tres familias de diálogo frente al canónico `.erp-dialogo`;
  - el selector de medio de pago copiado a mano en cinco vistas, cuando el servidor tiene una fuente única;
  - el filtro compartido de importes revierte en silencio lo que supera el tope (P-37).

## 8. Modern Web Guidance (§7.5)

**Guías consultadas:** se recuperaron 16 sin fallas, entre ellas:
- formularios: `forms`, `required-field-feedback`, `accessible-error-announcement`, `autofill-address-form`;
- diálogos: `dialog`, `platform-controls-dismiss-dialog`;
- `responsive-table`, `menu` y `tabs`;
- `accessibility`;
- lectura: `typography`, `respect-os-text-scale`, `content-first-noise-reduction`;
- `form-factor-adaptation`.

No hay guía de impresión ni de importes.

| Hallazgo | Guía | Alternativa nativa y del ERP |
|---|---|---|
| Nueve `div role="dialog"` con foco, Escape e `inert` reimplementados; «Límites por puntaje» no mueve, no contiene ni devuelve el foco | `dialog` | `<dialog>` con `showModal()` y `.erp-dialogo`, como ya usan Créditos y Documentación |
| Resultados del garante como `div` con solo `click` | `accessibility` | `<button type="button">` por resultado y `role="status"`, o el combobox de `localidad-buscador.js` |
| Campos sin etiqueta (límites, filtros de la cartera, ficha de mora) | `forms` | `<label for>` visible |
| Errores sin asociar; `aria-invalid` que se quita en vez de pasar a `false`; `role="alert"` junto a `aria-live="polite"` | `accessible-error-announcement` | `aria-describedby` al mensaje, `aria-invalid` sincronizado, `role="alert"` solo para el resumen; el patrón de `.erp-campo` |
| Obligatorios sin `required` ni `aria-required` | `required-field-feedback` | `aria-required="true"` y `:user-invalid` donde ya hay `required` nativo |
| Botón de pago deshabilitado sin explicar; el importe no está en el botón | `forms` | Botón activo que explica al enviar, y «Confirmar pago de $ X» |
| Filtros que se envían solos y recargan la página | `forms` | `form[data-listado]` con `erp-listado.js` y un botón de envío real |
| Menú de fila sobre `<details>`, recortado y sin devolver el foco | `menu` | `.erp-menu[popover]` con `TheBury.anclarPopover`, un solo menú por tabla |
| Solapas del formulario sin nombre ni `tabpanel`; el alta usa `aria-label` sobre un `div` | `tabs` | `data-tabs-teclado`; en el alta, secciones en lugar de pasos |
| Tablas sin `scope`, sin `caption`, sin `aria-sort`, con desplazamiento no alcanzable por teclado; tabla y tarjetas en dos marcados | `responsive-table` | `th scope`, contenedor `role="region" tabindex="0"`, una sola tabla con `data-erp-cards` |
| Columnas en px con elipsis y `title` como única vía al dato | `respect-os-text-scale` | Anchos en `rem` o `ch` y ajuste de línea en nombre y contacto |
| Alto fijo en `input-erp` y `btn-erp-*` (`height: 2.75rem`) | `typography` | `min-block-size` (componente compartido, del coordinador) |
| Objetivos de 28 a 36 px | `form-factor-adaptation` | `--erp-control` (40 px) y 44 px con `@media (pointer: coarse)`, como ya hace `.cliente-marca` |
| Foco solo con sombra | `accessibility` | `:focus-visible` con `outline` real, que sobrevive a colores forzados |
| Faltan teclados numéricos en área, código postal y montos de Mora | `forms` | `inputmode="numeric"` o `"decimal"` |
| Explicaciones fijas y texto de relleno | `content-first-noise-reduction` | Quitar; las explicaciones van a «¿Cómo funciona?» |

**Baseline.**
- **Se pueden usar sin respaldo**, porque son ampliamente disponibles: `<dialog>`, `inert`, `:user-invalid`, `:has()`, `<details>`, `inputmode`, las consultas de contenedor y `@media print`.
- **`popover`** todavía es «recién disponible», pero el ERP ya lo adoptó como canónico.
- **No se proponen** `closedby`, `command`/`commandfor`, `focusgroup`, el posicionamiento por ancla en CSS, `hidden="until-found"` ni `<meta name="text-scale">`.
- **CSP:** todas las alternativas son compatibles con la CSP sin `unsafe-inline`.

## 9. Eficiencia (§27.4)

Clics en botones y enlaces; no cuentan el tipeo ni elegir dentro de un `<select>`. «Hoy» es **medido** en la instancia descartable a 1366 salvo que diga «estimado»; todo lo «propuesto» es **estimado** y se mide en la previsualización.

| Tarea | Clics hoy → propuesto | Pantallas | Campos manuales | Primera información útil |
|---|---|---|---|---|
| Cobrar una cuota a quien está en el mostrador | 6 → 3 | 4 → 2 | 1 → 1 | El importe, a varias pantallas → a la vista |
| Cobrar varias cuotas | 6, con dos despliegues → 2, más marcar las cuotas | 1 → 1 | 1 → 1 | Primer cliente en y≈550 → el panel sin desplazar |
| Enterarse de que la caja está cerrada | Al confirmar → al abrir el cobro | — | — | — |
| Ver quién debe | 2 → 1 | 2 → 1 | 0 | 0 filas visibles → filas desde arriba |
| Registrar un contacto de cobranza | 3 → 2 | 2 → 1 | 4 → 2 (la alerta viene elegida) | Columna angosta → panel a ancho completo |
| Ver el detalle de un crédito desde la cartera | Sin camino directo; unos 4 por la ficha (estimado) → 1 | 3 → 2 | 0 | — |
| Saber si un cliente puede sacar crédito | 1 → 1 | 1 → 1 | 0 | Aptitud ×3 y seis conceptos → una franja |
| Cargar un cliente nuevo | 6 de navegación y enviar → 2 | 1 → 1 | 15 → 15, lo esencial a la vista | Por paso → una vista |
| Encontrar un cliente | 1 y escribir → igual, en vivo | 1 → 1 | 1 | 3,5 filas por pantalla → unas 7 |
| Revisar los documentos pendientes | 2 a 3, eligiendo entre 247 clientes (estimado) → 1 | 1 y un diálogo → 1 | 0 | 2 pantallas a 1366 y 11,3 a 390 → 1 a 1366 |
| Subir y verificar un documento desde la ficha | 5 → 4 | 1 → 1 | 2 → 2 | — |
| Asignar un garante | 3 → 3 | 1 → 1 | 1 → 1 | Sin mensaje al terminar → con mensaje |
| Marcar clientes y exportar | 4 → 4 | 1 → 1 | 0 | — |
| Pagar una cuota con importe parcial | 4 pantallas → 3 (ficha › Cobrar › «Pagar otro importe») | 4 → 3 | 1 → 1 | El importe, a varias pantallas → a la vista |

## 10. Decisiones previas que se respetan

- El aviso de Calidad de datos como botón (#441) y el menú «Importar / Exportar» con su «?» (#459).
- Teléfonos con código de área y «000» ante la duda; localidades oficiales con provincia.
- Los campos con error no llevan borde rojo (`tailwind-input.css:61-64`). El diálogo compartido «Completar datos del cliente» hoy sí lo lleva: se alinea en la tanda que lo toque.
- La guía del centro de ayuda se escribe después de aceptado el rediseño.
- Ninguna regla de dinero cambia:
  - cálculo y redondeo de cuotas y punitorios;
  - caja abierta del usuario;
  - `RowVersion`, transacciones e idempotencia;
  - cobertura de acuerdos.

## 11. Límites

- **No validado en el navegador:**
  - crédito en dólares, porque el modo no está activo en esta base;
  - el configurador embebido en el asistente de Ventas;
  - la pérdida de lo escrito en la ficha de mora (P-31);
  - el lector de pantalla.
- **Inferido, a confirmar antes de implementar:** la diferencia de un centavo del resumen de la configuración (P-44).
- **Datos de prueba.** Las inconsistencias de la base sembrada no se cuentan como defectos: saldos que no cierran con las cuotas, «6 cuotas» con 7 listadas.
