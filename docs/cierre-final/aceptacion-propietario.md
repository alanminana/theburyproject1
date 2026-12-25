# Aceptación del propietario (C1 a C6)

Lista para que el propietario acepte el ERP antes de la puesta en producción. **Ninguna fila se probó con dispositivos, impresoras, cuentas reales ni lector de pantalla**: eso lo hace el propietario. Lo automatizable ya corre en CI o en la pila sintética (`scripts/qa/ui-stack/run-ui-stack.sh`).

Cómo registrar: en cada fila, «Resultado» = **OK**, **Falla** (con captura y pasos) o **No aplica**. Una fila sin resultado queda **pendiente**: no se acepta por similitud con otra.

## 0. Cómo hacer la aceptación, paso a paso

Guía única, de punta a punta. Las secciones C0 a C6 tienen el detalle de cada fila.

1. **Abrir la versión correcta.** La aceptación definitiva se hace sobre el commit de `main` que se va a instalar (G-1 de
   [instalacion-definitiva.md](../instalacion-definitiva.md)).
   - **Dónde:** desde el 2026-12-25 se hace en la **instancia de pruebas**, la única previsualización permanente: puerto 18787, base
     `TheBuryNgrok_Preview`, siempre en `main`. Su ficha está en «Los dos entornos» de
     [sincronizacion-entornos.md](../sincronizacion-entornos.md).
   - **Cómo entrar:** desde fuera del equipo, por la dirección de ngrok, con el usuario y la contraseña del túnel. Están en
     `bin\ngrok-cred.txt` de su worktree, que no se versiona, y los da el agente. En el equipo donde corre:
     `http://preview.localhost:18787`.
   - **Ponerla al día:** «Pasar la instancia de pruebas a `main`», en el mismo documento.
   - **Ver qué commit corre:** `-Accion Estado` con esos parámetros.

   La variable fija el
   criterio fiscal aprobado (V2 desde la instalación, sin retroactividad; fecha de [previsualizacion.md](previsualizacion.md)): sin ella el
   proceso corre con V1. El log debe decir `[FISCAL] … CriterioFiscal vigente en este proceso = V2.`
2. **Usuarios por rol** (solo en la previsualización, nunca en el servidor): `administrador` para recorrer todo; `vendedor`, `cajero`,
   `gerente` y `contador` para comprobar que cada rol ve y hace solo lo suyo (contraseñas en C0).
3. **Orden.** C0 → C1-a (flujos F-1 a F-7, prioridad 1) → C1-b por prioridad (1, después 2 y 3) → C3 (lector de pantalla) → C4 (impresión)
   → C2 (celulares y tabletas) → C6 (licencias). C5 (Mercado Libre real) no va acá: se hace en el servidor, solo si se autoriza.
4. **Cómo registrar.** En cada fila, «Resultado» = **OK**, **Falla** (con captura, pasos y usuario) o **No aplica**. Una fila sin resultado
   queda pendiente. Una Falla abre una tanda de corrección y se vuelve a probar sobre el commit nuevo; no se acepta por parecido con otra fila.
5. **Pendientes conocidos.** Las pantallas que [UI-REFACTOR-STATUS.md](../ui/UI-REFACTOR-STATUS.md) marca REQUIERE AJUSTE (Venta y su
   comprobante, Cotización, Crédito, Órdenes de compra, Cuentas por pagar, Caja y dólares, Configuración, Contratos, Reportes, Usuarios,
   Documentos e Identity) funcionan, pero tienen superficies sin validar visualmente. Al recorrerlas, anotar lo que moleste en el trabajo
   diario: decide si se corrige antes o después del piloto.
6. **Después de instalar, en el servidor y con usuarios reales:** C5 (si se autoriza), D-1 de [dispositivos-fisicos.md](dispositivos-fisicos.md)
   contra la dirección real con HTTPS, y la primera operación real, que es P1 a P9 de
   [fase-6-aceptacion.md](../dolarizacion/fase-6-aceptacion.md) (N-27). Ahí no se cargan registros inventados.

## C0. Acceso y dos etapas de aceptación

Dónde probar: la instancia de previsualización ([previsualizacion.md](previsualizacion.md)), con base sintética y usuarios de prueba. Nunca con la base real.

1. Abrir la instancia de pruebas (§0), por la dirección de ngrok o, en el equipo donde corre, en `http://preview.localhost:18787`.
2. Entrar con `administrador` / `Admin123!`. Para probar permisos por rol: `gerente` / `Gerente123!`, `vendedor` / `Vendedor123!`, `cajero` / `Cajero123!`, `contador` / `Contador123!`.
3. La previsualización ya trae datos de todos los módulos; la tabla «Aceptación preliminar en curso» de [previsualizacion.md](previsualizacion.md) dice qué hay y dónde.
4. Si la instancia no responde: `-Accion Estado` con los parámetros de la instancia de pruebas (§0) y, si está detenida, iniciarla como dice [sincronizacion-entornos.md](../sincronizacion-entornos.md), con el criterio fiscal V2.

| Etapa | Sobre qué versión | Qué se acepta | Cuándo |
|---|---|---|---|
| **Preliminar** | Candidato local `8386d5fb`, en la previsualización | C1 (flujos y recorrido), C3 (lector de pantalla) y C4 (impresión) | Ahora, mientras se publica y verifica la PR |
| **Definitiva** | El commit de `main` que incluya el candidato, con los workflows en verde | Lo mismo, más C2 (dispositivos físicos, en la previsualización) y C6 (licencias); C5 (Mercado Libre), sobre el servidor | Después de fusionar y antes de la puesta en producción; C5, después del despliegue |

**Cuándo se reutiliza la preliminar.** Con el commit fusionado (`<main>`), correr `git diff --quiet 8386d5fb <main>`. Si termina en 0 (mismo contenido), los resultados de la preliminar valen para la definitiva: se vuelve a Preparar la previsualización con `-Ref <main>` solo para confirmar que arranca. Si hay diferencias, `git diff --stat 8386d5fb <main>` dice qué cambió y se repiten las filas de los módulos tocados.

## C1. Recorrido funcional y visual

### C1-a. Flujos comerciales de punta a punta (prioridad 1)

Probar primero. Cada flujo atraviesa varios módulos y es como se trabaja todos los días.

| # | Flujo | Pasos | Resultado esperado | Resultado |
|---|---|---|---|---|
| F-1 | Venta de contado facturada y devuelta | Nueva venta con dos productos de distinta alícuota (heladera 21 %, notebook 10,5 %), efectivo, facturar al confirmar → comprobante → devolver un producto → aprobar la devolución | Total con descuento por efectivo solo sobre productos; comprobante con IVA por alícuota; la devolución aprobada genera la nota de crédito y devuelve el stock; caja coherente | |
| F-2 | Venta con tarjeta en cuotas | Nueva venta, tarjeta real configurada, 3 cuotas, confirmar y facturar | Se confirma; recargo del plan igual en formulario, detalle y comprobante. O-1 está **corregido** ([ficha](#ficha-del-defecto-o-1-corregido-en-la-última-tanda)): confirmarlo con las tarjetas reales | |
| F-3 | Venta con crédito personal | Nueva venta, crédito personal en 6 cuotas, confirmar → contrato y pagaré → cobrar la primera cuota por transferencia | Contrato y pagaré con los datos del cliente; recibo con capital, interés y recargo separados | |
| F-4 | Cotización convertida con número de serie | Cotizar la heladera, guardar, convertir y confirmar eligiendo una unidad | La unidad queda vendida al confirmar, no antes (A1) | |
| F-5 | Compra y pago a proveedor | Orden de compra → confirmar → recepción parcial → cuenta por pagar → pago | Stock y deuda coherentes; una cantidad no entera se rechaza (A3) | |
| F-6 | Turno de caja | Abrir turno, cobrar, registrar un egreso, cerrar con arqueo y diferencia | Diferencia informada; el cierre aparece en el historial (ya hay uno: `/Caja/DetallesCierre/1`) | |
| F-7 | Documentación y aptitud de crédito | Subir DNI y recibo de un cliente, verificar uno, rechazar otro, volver a cotizar a crédito | La aptitud del cliente cambia según los documentos verificados | |

### C1-b. Recorrido por módulo

Viewports: escritorio 1440×900 y 1366×768; tableta 1024×768; celular 390×844 (en el navegador del equipo, con la emulación de dispositivo). Es la fila «Aceptación» de la matriz única de `docs/ui/ERP-UI-STANDARD.md` §15. Ya automatizado en la pila sintética para estas pantallas (sin desborde, sin errores de consola, axe): `cierre-pantallas.js` y el rastreo global de `ronda.sh`. Lo que falta es el juicio del propietario: que la pantalla sirva para el trabajo diario.

Prioridad: **1** = se usa todos los días; **2** = semanal o de gestión; **3** = configuración o uso ocasional.

| Prioridad | Módulo | Recorrido | Resultado esperado | Resultado |
|---|---|---|---|---|
| 1 | Ventas | Crear venta de contado, con tarjeta y con crédito personal; confirmar, facturar y entregar | Totales, recargos y cuotas iguales en formulario, detalle y comprobante; una cantidad de cuotas no entera (9,5) se marca inválida con aviso y no se simula (A5) | |
| 1 | Cotizador | Simular, guardar, convertir en venta; con producto con número de serie (A1) | La conversión no bloquea la confirmación; la unidad queda vendida al confirmar | |
| 1 | Cajas | Abrir, mover, cerrar, arqueo | Diferencias informadas, sin importes truncados | |
| 1 | Créditos y cobranza | Cobrar una cuota, pago múltiple, punitorios | Recibo con el desglose correcto | |
| 1 | Clientes | Alta, edición, referencias, documentación (subir, verificar, rechazar) | Botones según el rol (A6) | |
| 1 | Dashboard | Abrir con ventas, clientes y alertas del día | Indicadores coherentes; «Hace…» correcto (B1) | |
| 2 | Devoluciones | Devolver un producto de una venta facturada | Stock, nota de crédito y caja coherentes | |
| 2 | Inventario | Productos, categorías, marcas, movimientos, alertas, unidades con número de serie | Stock y alertas coherentes | |
| 2 | Documentos | Emitir, reimprimir, firmar, cancelar, regenerar | Historial y estados correctos | |
| 2 | Proveedores y compras | Orden de compra, recepción parcial (A3), cuentas por pagar, tesorería | Una cantidad no entera se rechaza con aviso | |
| 2 | Reportes | Valoración de stock, reportes de ventas, Reporte de IVA | Totales coherentes con los módulos | |
| 2 | Tickets de soporte | Crear un ticket desde el botón flotante, adjuntar un archivo, cambiar su estado | El botón no tapa acciones de la pantalla (B3) | |
| 3 | Precios | Listas, cambios por lote con simulación | La simulación coincide con lo aplicado | |
| 3 | Seguridad y configuración | Usuarios, roles, permisos, configuración de pago, mora, documentos | Cambios guardados; acceso por rol | |
| 3 | Mercado Libre | Borrador con fotos; subir una imagen de más de 5 MB (B3) | Fotos visibles; la imagen de más no se sube y el aviso dice cuánto pesa y que el máximo es 5 MB | |

## C2. Dispositivos físicos

La emulación del navegador no reemplaza un dispositivo real. **Decisión del propietario (2026-12-15): se prueba antes de la puesta en producción**, sobre la previsualización. Cómo conectar cada dispositivo y los casos D-1 a D-10: [dispositivos-fisicos.md](dispositivos-fisicos.md).

| Dispositivo | Navegador | Qué verificar | Resultado |
|---|---|---|---|
| iPhone (iOS actual) | Safari | Login, menú por toque, crear venta, teclado numérico en importes, zoom sin desborde | |
| Android | Chrome | Lo mismo que iPhone | |
| iPad o tableta | Safari/Chrome | Pantallas anchas: Ventas, Cliente, Caja | |
| Mac | Safari | Recorrido C1 de escritorio | |
| iPhone y Mac | Safari | Campos de fecha y hora (`datetime-local`): bloquear un usuario hasta una hora y elegir fechas en Caja o Cobranzas. El WebKit de Playwright en Windows no los trata como selectores de fecha, así que no se pudieron validar ahí | |
| PC con pantalla táctil (si existe en el local) | Edge/Chrome | Toque en tablas y diálogos | |

Arrastrar y soltar (solo hay tres usos): subir documentos en `Cliente/Details` (`cliente-details.js`) y en Documentos (`documento-module.js`), y el simulador del Cotizador (`cotizacion-simulador.js`). En cada uno: arrastrar desde el escritorio, desde el explorador de archivos del celular (cuando el sistema lo permite) y con el botón alternativo de selección.

## C3. Accesibilidad

Automático (ya existe, corre en la pila sintética con Chromium, Firefox y WebKit): `scripts/qa/ui-stack/a11y-global.js` (teclado, trampas de foco, diálogos, errores, reflow al 200 % y 400 %, móviles, movimiento reducido, colores forzados) y el rastreo axe de `ronda.sh`. Antes de la aceptación definitiva, correr la ronda completa sobre el commit fusionado y adjuntar el informe; es una prueba pesada: no correrla mientras otra intervención compila o prueba.

Guion con lector de pantalla (NVDA en Windows, sobre la previsualización; VoiceOver en iPhone o Mac, conectados como indica [dispositivos-fisicos.md](dispositivos-fisicos.md)):

| Paso | Esperado | Resultado |
|---|---|---|
| Iniciar sesión | Etiquetas de usuario y contraseña leídas; error de credenciales anunciado | |
| Recorrer el menú | Cada módulo anunciado con su nombre; el submenú dice si está expandido | |
| Crear una venta | Campos con etiqueta; errores de validación anunciados al enviar | |
| Abrir y cerrar un diálogo (por ejemplo, cobrar cuota) | El foco entra al diálogo y vuelve al botón que lo abrió; Esc lo cierra | |
| Tablas (Clientes, Ventas) | Encabezados de columna leídos; acciones con nombre accesible | |
| Mensajes de éxito o error | Anunciados sin mover el foco | |

**Guion paso a paso con NVDA (QA-010).** NVDA 2024 o posterior, en Chrome o Edge, sobre la
previsualización con datos de prueba. Teclas: `Insert` es la tecla NVDA. `H` y `Shift+H` saltan entre
títulos; `D` entre regiones; `F` entre campos; `B` entre botones; `T` entre tablas; `Ctrl+Alt+flechas`
recorren las celdas; `Insert+F7` abre la lista de elementos; `Insert+Espacio` alterna entre los modos
de exploración y de foco; `Ctrl` calla la lectura. Anotar en «Resultado» lo que NVDA dijo cuando no
coincide con lo esperado.

| # | Pantalla | Qué hacer | Qué tiene que decir NVDA | Resultado |
|---|---|---|---|---|
| N1 | Iniciar sesión | `Tab` por los campos; enviar con una contraseña errónea | «Usuario, edición», «Contraseña, edición protegida»; al fallar lee el error sin que haya que buscarlo | |
| N2 | Cualquier pantalla | Primer `Tab` después de cargar | «Saltar al contenido principal, enlace»; con `Enter` el foco pasa al contenido | |
| N3 | Menú lateral | `D` hasta la navegación y `Tab` por los módulos; en el celular, el botón del menú | Cada módulo por su nombre y el activo, «página actual»; el botón del menú dice si está «contraído» o «expandido» | |
| N4 | Ventas › Nueva venta | `F` por los campos; «Cobrar ahora» sin productos | Cada campo con su etiqueta; el error se anuncia y el foco va al primer campo con error | |
| N5 | Clientes › Nuevo cliente (panel lateral) | Abrir, avanzar de paso con un campo obligatorio vacío, `Escape` | Al abrir: el título del panel; el error del campo; en el paso siguiente, «Paso 2 de N» y el botón del paso, «paso actual»; `Escape` con cambios pregunta si descartar; al cerrar, el foco vuelve a «Nuevo cliente» | |
| N6 | Crédito › cobrar una cuota | Abrir el diálogo de cobro y cerrarlo con `Escape` | «Diálogo» y su título; el importe y la moneda se leen juntos («$ 12.500,00»; en dólares, «US$ 100,00»); al cerrar, el foco vuelve al botón | |
| N7 | Clientes y Ventas (listados) | `T` hasta la tabla; `Ctrl+Alt+flechas` | Los encabezados de columna al cambiar de columna; cada acción de la fila con su nombre («Ver venta 1234», no «Ver» solo) | |
| N8 | Confirmación de una acción (por ejemplo, cancelar una orden) | Abrir la confirmación | El título nombra la acción y el texto, la consecuencia; el foco empieza en la opción segura | |
| N9 | Guardar algo que sale bien | Guardar un cambio | El aviso de éxito se lee una vez, sin mover el foco | |
| N10 | Ayuda (`¿Cómo funciona?` y `/Ayuda`) | Abrir la ayuda de la pantalla y recorrer una guía | El buscador con su etiqueta; cada paso del recorrido se lee al aparecer; `Escape` lo cierra y el foco vuelve | |
| N11 | Configuración › Dólar | Recorrer «Dólar de hoy» | La cotización que usa el sistema y su fuente; el aviso de un valor por revisar se lee al cargar la pantalla, sin mover el foco | |

Con VoiceOver (iPhone o Mac) alcanza con N1, N3, N4, N6 y N9.

## C4. Impresión

Automático: `scripts/qa/ui-stack/impresion-render.js` (A4 en pantalla de impresión, sin controles impresos, PDF válido). Falta comparar con papel real en la impresora del local, desde la previsualización.

| Documento | Cómo emitirlo | Verificar en papel | Resultado |
|---|---|---|---|
| Contrato de venta a crédito | Venta con crédito personal confirmada (flujo F-3) → Documentos | Márgenes, cláusulas completas, firmas en la misma hoja, sin cortes | |
| Pagaré | Igual que el contrato | Importe en números y letras, datos del deudor | |
| Recibo de cobro de cuota | Créditos → cobrar (ya hay uno en `/Credito/PagarCuota/6`) | Desglose de capital, interés, punitorio y recargo | |
| Comprobante de venta / factura | Venta facturada → comprobante (flujo F-1) | Datos fiscales, IVA según la condición del cliente, leyenda de comprobante interno | |
| Presupuesto (Cotizador) | Cotización → imprimir y descargar PDF | Igual en pantalla, PDF y papel | |
| Cierre de caja | `/Caja/DetallesCierre/1` → imprimir | Arqueo y diferencia legibles | |

Comparar el PDF descargado con la hoja impresa: mismo contenido y saltos de página.

## C5. Mercado Libre con cuenta real

**No se conecta una cuenta real sin autorización del propietario.** Se hace sobre el servidor, después del despliegue. Procedimiento: [mercadolibre-produccion.md](../mercadolibre-produccion.md). Lista mínima, una vez autorizado:

| Paso | Esperado | Resultado |
|---|---|---|
| Conectar la cuenta (OAuth) desde la instancia definitiva | Vuelve al ERP con la cuenta vinculada; el token queda cifrado | |
| Importar publicaciones | Fotos visibles con la CSP en Enforce (B2). La política admite solo `https://http2.mlstatic.com`: si alguna foto real viene de otro host se ve «Sin vista previa» y agregarlo (host exacto) es una decisión aparte | |
| Crear un borrador con fotos y publicarlo en modo de prueba o pausado | Publicación creada sin errores | |
| Pasar a modo real desde `Mercado Libre > Configuración > Modo de operación` (con la autorización del propietario, después de «Probar conexión») | La vista previa muestra la cuenta (nickname y user_id) y P1-P6 cumplidos; pide declaraciones, motivo, contraseña y «MODO REAL». El chip pasa a «Modo: Real», el cambio queda en el historial y en la auditoría, y activar no envía nada a Mercado Libre ([mercadolibre-produccion.md](../mercadolibre-produccion.md) §7) | |
| Recibir una notificación (webhook) de una venta o pregunta de prueba | Registrada una sola vez. La pregunta entra con su texto y solo con el modo simulación desactivado: con el modo simulación activo queda procesada sin incorporarse (CONS-1, [mercadolibre-produccion.md](../mercadolibre-produccion.md) §4) | |
| Mensaje del comprador en una compra de varios ítems (pack) | Entra con su texto y vinculado a una orden del pack. Responderlo desde el ERP: hoy se envía al id de la orden y Mercado Libre podría pedir el del pack ([mercadolibre-produccion.md](../mercadolibre-produccion.md) §4) | |
| Volver a simulación desde la misma tarjeta, con un motivo | El chip vuelve a «Modo: Simulación» sin pedir contraseña ni llamar a Mercado Libre; queda en el historial y en la auditoría | |
| Desconectar | El ERP deja de usar el token | |

Una devolución de Mercado Libre con una unidad que no se puede vender se descuenta a mano (decisión P14-A): procedimiento en [criterios-operativos.md](criterios-operativos.md).

## C6. Licencias de terceros

Procedimiento completo, condiciones y casillas anuales: [licencias.md](licencias.md). No se compra ninguna licencia ni se guarda ninguna clave en el repositorio.

| Biblioteca | Licencia | Condición | Acción del propietario | Estado |
|---|---|---|---|---|
| AutoMapper 16.3.0 | Community, con clave anual gratuita | Facturación anual bruta menor a USD 5 millones. Elegibilidad confirmada (máximo estimado USD 200.000) | Registrarse, obtener la clave y cargarla en el servidor en la ventana de despliegue (paso PR-11 de [preparacion-produccion.md](preparacion-produccion.md)) | Pendiente del propietario |
| QuestPDF 2026.2.4 | Community, fijada en el código | Facturación anual bruta menor a USD 1 millón. Elegibilidad confirmada (máximo estimado USD 200.000) | Ninguna; repetir la confirmación cada año | Cumple |

## Decisiones y defectos conocidos que quedan abiertos

Resueltos en los ajustes finales (2026-12-15):

- **Reemplazar un documento de cliente (A6, C-1).** Decisión del propietario: reemplazar da de baja el anterior, así que exige subir **y** eliminar documentos. Lo controla el servidor y el botón «Reemplazar» aparece solo con los dos permisos. Llega con el candidato de permisos documentales.
- **Pegar o arrastrar «1.500,50» en una cantidad (B7 R4).** Ahora vale 1500,50 en Chrome, Edge, Firefox y Safari. Un formato que no se entiende («1.50.0,5») deja el campo como estaba y lo avisa.

Resueltos en el cierre residual (2026-12-15):

- **Confirmar y cancelar a la vez la misma venta (A2).** Sin RCSI ya no aparece un error técnico. La confirmación toma la venta antes que el stock, y la operación que pierde recibe un aviso en español. Estado, stock y caja quedan de acuerdo.
- **Error al cargar el listado de Proveedores (B7 R9).** Se ve un error que no desaparece, con «Reintentar» y los mismos filtros, en lugar de «Todavía no cargaste proveedores».
- **Nueva venta: Crédito personal «disponible» que después se rechaza.** El Cotizador muestra «No apto» con el mismo motivo que da la venta («No hay límite de crédito configurado para el puntaje del cliente»). La consulta no modifica la situación BCRA del cliente.
- **Nueva venta: cada intento fallido guardaba otra cotización.** Un reintento sin cambios usa la misma cotización. Si algo cambió, la anterior queda cancelada con el motivo. En el crédito, pulsar «Generar» otra vez ya no crea una segunda venta pendiente de autorización (B7 R1).
- **Mensajes de Identity en inglés (B7 R5).** Usuarios, Seguridad y la auditoría los muestran en español. Si se confirma un email mientras otra persona edita al usuario, el aviso explica exactamente qué pasó.
- **Botón flotante de reporte (B3).** En pantallas de más de 1400 px se oculta mientras tapa un botón o el elemento con foco.
- **Registrar un movimiento en dólares a 390 px con error (B7 R10).** El aviso aparece junto a «Registrar» y toma el foco.
- **Fechas con la computadora en otra zona horaria (B7 R8).** «Hoy» y el fin de un bloqueo usan la hora argentina aunque el navegador esté en UTC o en otro país. Se validó en Chromium, Firefox y WebKit, también con la aplicación en UTC y con el ingreso justo al vencer un bloqueo.
- **Mercado Libre: la sesión del ERP vence mientras se autoriza (B7 R6).** Se probó con el simulador en los tres motores. El ERP vuelve a la pantalla de ingreso sin vincular nada ni mostrar secretos. Si después ingresa la misma persona, la cuenta se vincula a su usuario.

No se corrigieron en esos cierres. Ninguno pone en riesgo datos ni dinero. O-1 podía impedir vender con tarjeta en cuotas. Los decididos (R-D1 a R-D4, P9-A, P11-A) y O-1 **se corrigieron en la [última tanda](ultima-tanda.md)**; el resto necesita una ficha aparte.

Impacto: **alta**, puede impedir una operación habitual; **media**, confunde a quien opera o devuelve un error técnico, sin dañar datos; **baja**, texto, detalle visual o caso poco probable.

| Tema | Impacto | Qué pasa hoy | Propuesta |
|---|---|---|---|
| **O-1. Corregido en la última tanda.** Venta con tarjeta «con interés» sin tasa y con planes | Alta | Con la tarjeta sintética, la venta con tarjeta en cuotas no se podía confirmar ni desde Nueva venta ni desde Editar. Ver la ficha más abajo | **Corregido** en la [última tanda](ultima-tanda.md): con un plan elegido, el recargo sale del plan y la tasa no se exige. Verificado en el navegador con la tarjeta sintética en el cierre funcional del 2026-12-16 (ver abajo). Falta verificarlo con las tarjetas reales |
| **P9-A. Corregido en la última tanda.** Recargo en el detalle de la venta | Baja | En ventas con recargo que nacen de una cotización, el detalle mostraba el recargo nominal con centavos (medido el 2026-12-13 en V2: $516.037,13 contra $516.037,00 del comprobante, con el mismo total) y, si había envío o armado, lo repetía en dos renglones. No cambiaba lo cobrado | Decidido A (2026-12-15) y **corregido** en la [última tanda](ultima-tanda.md): el detalle muestra el mismo recargo que el comprobante, una sola vez. Se reprodujo antes de corregirlo |
| **P11-A. Corregido en la última tanda.** Cambio de proveedor de una orden de compra con factura o cheque | Media | Se podía cambiar el proveedor y la factura o el cheque del proveedor A quedaban sobre una orden del proveedor B | Decidido A (2026-12-15) y **corregido** en la [última tanda](ultima-tanda.md): el cambio se rechaza mientras haya un cheque o un comprobante del proveedor sin anular. Se partió del arreglo para cheques, se sumaron las facturas y las notas, y se adaptaron CAR-13 y CAR-17. Ya no hace falta la instrucción al personal |
| Límite de crédito por puntaje con la validación de cupo desactivada | Media, decidido | Con «Validar límite de crédito» desactivado, la aptitud no mira el cupo, pero la venta igual exige un límite configurado para el puntaje del cliente. El Cotizador ya lo muestra como «No apto» con ese motivo | **Decidido (2026-12-15) y corregido** en la [última tanda](ultima-tanda.md) (R-D1): con la validación desactivada, un puntaje con el cupo desactivado se opera sin límite, con los demás controles crediticios. Un cupo de $0 sigue cerrando el crédito (decisión 2026-11-22) |
| Vendedor sin permiso para cancelar cotizaciones | Baja, decidido | Si el vendedor cambia algo entre dos intentos de pasar a venta, la cotización anterior queda «Emitida» porque no puede cancelarla. Queda una por cada cambio; antes quedaba una por cada intento | **Decidido (2026-12-15) y corregido** en la [última tanda](ultima-tanda.md) (R-D2): no se le da `cotizaciones.cancel`; el sistema cancela la cotización anterior del mismo vendedor y del mismo cliente, con el motivo del reemplazo |
| Mercado Libre: vincular sin permiso para conectar | Baja, decidido | Si una persona pierde el permiso para conectar mientras autoriza en Mercado Libre pero conserva el permiso para ver, igual termina la vinculación, porque la vuelta solo exige ver. Es la misma decisión que quedó abierta en la revisión de integridad de Mercado Libre | **Decidido (2026-12-15) y corregido** en la [última tanda](ultima-tanda.md) (R-D3): la vuelta de la autorización revalida el permiso para conectar |
| Mercado Libre: el código de autorización queda en la dirección de retorno | Baja | Si la sesión venció, la pantalla de ingreso conserva en su dirección de retorno el código y el estado de la autorización. El código es de un solo uso y no sirve sin la clave de la aplicación | Si se quiere, quitar esos parámetros al volver al ingreso |
| Contraseña incorrecta durante un bloqueo | Baja, decidido | Muestra «Acceso bloqueado temporalmente», lo que confirma que la cuenta existe. Es el comportamiento estándar de ASP.NET Identity | **Decidido (2026-12-15) y corregido** en la [última tanda](ultima-tanda.md) (R-D4): mensaje genérico ante credenciales incorrectas, sin revelar la cuenta; se mantienen el bloqueo y la auditoría |
| **Corregido (cierre funcional, 2026-12-16).** Dos fechas que el navegador propone en UTC | Baja | La fecha de emisión que proponía «Facturar al confirmar» del Cotizador y la primera cuota sugerida al configurar un crédito salían de la hora UTC del navegador: desde las 21:00 proponían el día siguiente | **Corregido**: las dos salen de la hora comercial (`TheBury.ahoraComercial()`). Prueba del arnés con el navegador en UTC a las 22:30 |
| **Corregido (cierre funcional, 2026-12-16).** Año del pie de la pantalla de ingreso | Baja | Se calculaba con la zona del servidor: con el servidor en UTC, el 31/12 entre las 21:00 y las 24:00 mostraba el año siguiente | **Corregido**: usa el reloj comercial |
| **Corregido (cierre funcional, 2026-12-16).** Editar una venta con tarjeta en cuotas | Media | Al abrir Editar, el cálculo de totales salía dos veces sin el plan guardado (el selector de planes lo vaciaba antes de reaplicarlo): el servidor respondía 400 y quedaban errores en la consola. El total final era correcto | **Corregido** (`396211e5`): mientras se rehidrata, el cálculo lleva el plan guardado, solo con el mismo medio y la misma tarjeta. El servidor sigue exigiendo el plan |
| **Corregido (cierre funcional, 2026-12-16).** Comprobante: importe negativo cortado | Baja | En Firefox y Safari/WebKit, «-$ 1.234,56» se partía después del signo (el renglón «Descuento del medio de pago incluido: neto … + IVA …», a 320, 390 y 1366 px) | **Corregido** (`8775048a`): los importes del cuadro de totales no se cortan; el nombre del plan sí puede pasar de línea |

### Ficha del defecto O-1 (corregido en la última tanda)

| Campo | Detalle |
|---|---|
| Estado | **Corregido en la [última tanda](ultima-tanda.md)** (`5f0fe947`). Registrado el 2026-12-15 en la aceptación preliminar sobre `8386d5fb`. **Verificado en el navegador** el 2026-12-16 con la tarjeta sintética (ver «Cierre funcional y seguridad local») |
| Impacto | Alto: impide confirmar una venta con tarjeta de crédito en cuotas cuando la tarjeta está configurada «con interés», sin tasa mensual, y el recargo sale de sus planes. No daña datos: la venta queda sin confirmar, sin cobro ni factura |
| Reproducción | Previsualización, tarjeta «E2E Tarjeta Planes» (tipo de cuota «con interés», tasa vacía, planes de 1, 3 y 6 cuotas con +5 %, +12 % y +20 %). 1) Nueva venta, heladera con unidad, cliente Isabel Roldan, elegir «3 cuotas», tildar «Facturar al confirmar», «Confirmar Mi Venta»: aparece «Venta creada — no se pudo confirmar: el medio de pago requiere datos de tarjeta» (venta `VTA-202612-000004`). 2) Editar esa venta, Pago: tarjeta, 3 cuotas, número de autorización, Revisión (muestra recargo $114.000 y total $1.064.000), «Confirmar venta»: aparece «No se pudo guardar la operación: La tarjeta con interés no tiene tasa configurada» |
| Causa | `VentaService.CalcularCuotasTarjetaAsync` lanza esa excepción si la tarjeta es «con interés» y no tiene tasa, aunque la venta tenga un plan global elegido. Lo llama `AplicarSnapshotDatosTarjetaAsync`, tanto desde la conversión de la cotización (`CotizacionConversionService`, que registra «No se pudieron guardar los datos de tarjeta» y deja la venta sin confirmar) como desde Editar. La configuración de medios de pago permite guardar una tarjeta «con interés» sin tasa |
| Alcance probado | Solo con la tarjeta sintética del dataset E2E. No se probó con «sin interés» ni con una tasa cargada |
| Corrección aplicada | La primera opción: con un plan global elegido, el recargo, el total y la cuota salen del plan y la tasa no se exige ni se inventa. Sin plan, la tasa sigue siendo obligatoria para una tarjeta «con interés». La configuración de medios de pago no cambió. Pruebas: los dos flujos de la reproducción (conversión HTTP con confirmación y factura, y Editar), que fallaban antes del cambio |
| Qué hacer antes de producción | Configurar las tarjetas reales y hacer el flujo F-2 sobre un candidato que incluya la corrección |

## Cierre funcional y seguridad local (2026-12-16)

Verificación local sobre la rama `task/cierre-funcional-seguridad-local` (base `13f3afef`), en una instancia sintética propia (LocalDB
descartable, CSP Enforce, simulador de Mercado Libre). Sin servidor Ubuntu, cuentas reales ni datos comerciales. Evidencia:
`D:\git\QA-AUDITORIA\cierre-funcional-20261216\INFORME.md`. No reemplaza la aceptación del propietario: las filas de C1 a C6 siguen
siendo suyas.

| Código | Qué se verificó | Resultado |
|---|---|---|
| I-10 | Acciones de venta (autorizar, rechazar, cancelar, eliminar, confirmar y facturar) con los cinco roles y los estados reales: la matriz de botones visibles y las transiciones en el navegador; el Vendedor que fuerza los POST recibe «Acceso denegado» y el estado no cambia | **OK**, sin defectos |
| I-18 | Mora: gracia 12 días y tasa 0 % se guardan y se vuelven a mostrar; 999 se rechaza («menor o igual a 90»). Punitorio 0 % / 30 días / gracia 12 cargado por SuperAdmin (el Administrador no ve el formulario, según lo decidido), vista previa en $0 y control 7 de `p07` en OK. Las pantallas de mora no muestran importes «estimados» | **OK**, sin defectos |
| DEF-14 | Mercado Libre contra el simulador en Chromium, Firefox y WebKit: conexión OAuth, `state` vencido rechazado sin vincular, imágenes (fotos de `http2.mlstatic.com` permitidas por la CSP, otros orígenes bloqueados con aviso «Sin vista previa»), sin pedidos a otros orígenes. CSP Enforce sin violaciones de la aplicación | **OK**. Falta la cuenta real (C5, después del despliegue) |
| OP-11 | Webhooks: autenticidad (Mercado Libre no firma; solo se procesa el `user_id` de una cuenta propia activa), duplicados, idempotencia y retención ([mercadolibre-produccion.md](../mercadolibre-produccion.md) §4) | **OK** con un defecto corregido: una notificación ajena (o sin `user_id`) del mismo recurso anulaba la de la cuenta propia (`7b41e53a`) |
| QA-01 | O-1 (F-2 con la tarjeta sintética): formulario, borrador, Editar, confirmar y facturar; recargo del 12 %, cuota y total iguales en formulario, base, detalle y comprobante. Los residuales R1 a R10 de la conciliación del 15/12 ya estaban resueltos o acreditados (#404 a #412) y no se repitieron | **OK** con un defecto corregido (Editar con tarjeta en cuotas, `396211e5`) |
| QA-02 | P-3 «Detalle por cuota» a 1366 px (`0a2dff6a`) y el comprobante que cortaba importes negativos (`8775048a`). «El menú lateral marca Clientes en Crédito» es el diseño vigente. `SimularPlanVenta` con 400 se corrigió después (`d1e4dc88`, `9c638a05`; [estabilizacion-residual.md](estabilizacion-residual.md)) | **OK** |

## Riesgos residuales conciliados (consolidación final, 2026-12-16)

La consolidación une las ramas `task/cierre-funcional-seguridad-local` y `task/preparacion-infraestructura` sobre `main` `13f3afef`.
Evidencias: `D:\git\QA-AUDITORIA\consolidacion-final-20261216\`. Como la sección anterior, no reemplaza la aceptación del propietario.

| Riesgo | Qué se verificó | Disposición |
|---|---|---|
| **P1-1.** Interbloqueo entre la confirmación de una venta a crédito personal y un cobro simultáneo (Codex, 15/12, media, diferido) | El cobro bloquea Crédito → Cliente; Codex temía que el camino general de confirmación tomara Cliente → Venta y leyera el crédito después. El `Confirmar` del controlador deriva el crédito personal a `ConfirmarVentaCreditoAsync`, que bloquea Crédito → Cliente → Venta, y «Confirmar y facturar» lo devuelve al Detalle. La conversión desde el cotizador **sí** entra al camino general cuando se pide confirmar, también con crédito personal: lo señaló Codex en la consolidación y la primera versión de este texto decía lo contrario. Esa venta siempre queda en Pendiente de financiación, y la validación de estado la rechaza antes de escribir nada. Hasta ahí, el camino general solo toma Cliente y Venta y lee el crédito de esa misma venta, que está pendiente de configuración: no tiene cuotas, que recién se generan al confirmarlo, así que ningún cobro puede estar tomándolo. Codex tampoco encontró una secuencia que se interbloquee | **Cerrado: no alcanzable.** Sin cambio de código |
| **ADV2-1.** Alta automática de la configuración de crédito | `ClienteAptitudService.GetConfiguracionAsync` crea la configuración por defecto si la instalación no tiene ninguna; no hay semilla. Pasa una vez por instalación. Si dos pedidos llegan a la vez sobre una base sin configuración pueden quedar dos filas por defecto iguales, pero todos los lectores y la actualización toman la de mayor Id, así que ningún cálculo cambia | **Aceptado, riesgo bajo.** Se agregó a la Parte B guardar una vez Configuración de pagos → Crédito personal al instalar ([checklist-infraestructura.md](checklist-infraestructura.md), F5) |
| **Webhooks.** Autenticidad, firma e idempotencia | Documentación oficial de Mercado Libre, «Recibe notificaciones», leída el 16/12: no hay firma, HMAC ni secreto; el cuerpo trae `_id`, `resource`, `user_id`, `topic`, `application_id`, `attempts`, `sent` y `received`; pide responder 200 en 500 ms, reintenta durante una hora y `missed_feeds` guarda dos días; recomienda colas y volver a pedir el recurso; publica las IP de origen. La firma `x-signature` con clave secreta es de **Mercado Pago**, que el ERP no integra: no tiene endpoint de Mercado Pago, que solo aparece como nombre de medio de pago. La integración usada es la de ventas de Mercado Libre ([mercadolibre-produccion.md](../mercadolibre-produccion.md) §4) | **Dos correcciones.** 1) `32f84910`: la documentación muestra el `user_id` como texto en algunos tópicos (`questions`, `price_to_win`) y el ERP solo lo leía como número, así que esas notificaciones de la cuenta propia quedaban sin procesar. 2) CONS-1 (Codex, media, ya estaba en `main`; corregido con autorización del propietario): una notificación de `questions` o `messages` con el `user_id` de una cuenta propia, que es público, entraba a la bandeja sin verificar el recurso. Ahora entra solo si la API, con el token de esa cuenta, confirma que existe y es suyo. Los errores temporales se reintentan con espera durante ~1 h 20 min, y una fila que quedó sin texto se completa. Un mensaje se vincula a su orden también en compras de varios ítems (pack): revisado por Codex en dos rondas más, con las correcciones aplicadas. En modo simulación no se llama a la API y la notificación no se incorpora. Las notificaciones reales que llegan en modo simulación ya no se pierden: al pasar a modo real vuelven a la cola, por cuenta, en lotes y una vez cada una, y se verifican como nuevas (estabilización residual del 17/12, [mercadolibre-produccion.md](../mercadolibre-produccion.md) §4). Falta probarlo con la cuenta real (C5, PR-21). El filtro por IP en el proxy sigue opcional, con la lista vigente de Mercado Libre |
| **Uptime Kuma** | No está instalado. Trivy de A12: la versión fijada en `docker-compose.monitoring.yml` (2.5.5) tiene 4.490 altas y críticas, 283 de ellas críticas; la 2.x vigente, 1.303, con 22 críticas y 13 de ellas con arreglo publicado. Casi todas vienen del Chromium que trae la imagen | **Sigue sin instalar** hasta resolverlo. Para instalarlo: fijar la versión vigente por digest; Trivy sin críticas con arreglo publicado; evaluar una variante sin Chromium; probar el heartbeat desde otro sitio, para que la caída del equipo también avise, y configurar un canal humano de alertas. No se modificó el compose. **2026-12-16 (OP-09): descartado.** Las variantes «slim» siguen con 13 críticas (8 con arreglo). Se eligió Healthchecks.io como observador externo, sin nada instalado en el servidor: el agente `monitor.py` ya le manda el heartbeat. Evaluación y puesta en marcha en [monitoreo-alertas.md](../monitoreo-alertas.md#observador-externo-elección-op-09-2026-12-16) |
| **Pagos mixtos.** Aceptación funcional y visual | Confirmación de contado con «Pesos y dólares billete» como Cajero, sobre una copia sintética aislada con el dólar autorizado solo en ella (D1): resto en pesos, rechazos en el navegador y en el servidor, confirmar con y sin factura, caja en pesos y en dólares, comprobante y ocho anchos de pantalla ([etapa-2.md](../dolarizacion/etapa-2.md), «Aceptación de pagos mixtos») | **Validado, con dos correcciones** (`82e02aed`): el campo de dólares de Confirmación sin estilo y el aviso que no nombraba el resto en pesos. Las ventas pactadas en dólares siguen cerradas fuera del laboratorio (C-13 y VP-05) y las cubren las pruebas |

Los códigos OP-03, OP-04, OP-07 y OP-10 se corrigieron según lo fijado por el propietario ([checklist-infraestructura.md](checklist-infraestructura.md), A12).
