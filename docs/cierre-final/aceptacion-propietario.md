# Aceptación del propietario (C1 a C6)

Lista para que el propietario acepte el ERP antes de la puesta en producción. **Ninguna fila se probó con dispositivos, impresoras, cuentas reales ni lector de pantalla**: eso lo hace el propietario. Lo automatizable ya corre en CI o en la pila sintética (`scripts/qa/ui-stack/run-ui-stack.sh`).

Cómo registrar: en cada fila, «Resultado» = **OK**, **Falla** (con captura y pasos) o **No aplica**. Una fila sin resultado queda **pendiente**: no se acepta por similitud con otra.

## C0. Acceso y dos etapas de aceptación

Dónde probar: la instancia de previsualización ([previsualizacion.md](previsualizacion.md)), con base sintética y usuarios de prueba. Nunca con la base real.

1. Abrir `http://preview.localhost:5288` en el equipo donde corre (escucha solo en ese equipo).
2. Entrar con `administrador` / `Admin123!`. Para probar permisos por rol: `gerente` / `Gerente123!`, `vendedor` / `Vendedor123!`, `cajero` / `Cajero123!`, `contador` / `Contador123!`.
3. La previsualización ya trae datos de todos los módulos; la tabla «Aceptación preliminar en curso» de [previsualizacion.md](previsualizacion.md) dice qué hay y dónde.
4. Si la instancia no responde: `scripts\previsualizacion-erp.ps1 -Accion Estado` y, si está detenida, iniciarla con el criterio fiscal V2 (mismo documento, paso 2).

| Etapa | Sobre qué versión | Qué se acepta | Cuándo |
|---|---|---|---|
| **Preliminar** | Candidato local `8386d5fb`, en la previsualización | C1 (flujos y recorrido), C3 (lector de pantalla) y C4 (impresión) | Ahora, mientras se publica y verifica la PR |
| **Definitiva** | El commit de `main` que incluya el candidato, con los workflows en verde | Lo mismo, más C2 (dispositivos), C5 (Mercado Libre) y C6 (licencias) | Después de fusionar; C2 y C5, sobre el servidor |

**Cuándo se reutiliza la preliminar.** Con el commit fusionado (`<main>`), correr `git diff --quiet 8386d5fb <main>`. Si termina en 0 (mismo contenido), los resultados de la preliminar valen para la definitiva: se vuelve a Preparar la previsualización con `-Ref <main>` solo para confirmar que arranca. Si hay diferencias, `git diff --stat 8386d5fb <main>` dice qué cambió y se repiten las filas de los módulos tocados.

## C1. Recorrido funcional y visual

### C1-a. Flujos comerciales de punta a punta (prioridad 1)

Probar primero. Cada flujo atraviesa varios módulos y es como se trabaja todos los días.

| # | Flujo | Pasos | Resultado esperado | Resultado |
|---|---|---|---|---|
| F-1 | Venta de contado facturada y devuelta | Nueva venta con dos productos de distinta alícuota (heladera 21 %, notebook 10,5 %), efectivo, facturar al confirmar → comprobante → devolver un producto → aprobar la devolución | Total con descuento por efectivo solo sobre productos; comprobante con IVA por alícuota; la devolución aprobada genera la nota de crédito y devuelve el stock; caja coherente | |
| F-2 | Venta con tarjeta en cuotas | Nueva venta, tarjeta real configurada, 3 cuotas, confirmar y facturar | Se confirma; recargo del plan igual en formulario, detalle y comprobante. **Ver O-1**: con la tarjeta sintética no se confirma | |
| F-3 | Venta con crédito personal | Nueva venta, crédito personal en 6 cuotas, confirmar → contrato y pagaré → cobrar la primera cuota por transferencia | Contrato y pagaré con los datos del cliente; recibo con capital, interés y recargo separados | |
| F-4 | Cotización convertida con número de serie | Cotizar la heladera, guardar, convertir y confirmar eligiendo una unidad | La unidad queda vendida al confirmar, no antes (A1) | |
| F-5 | Compra y pago a proveedor | Orden de compra → confirmar → recepción parcial → cuenta por pagar → pago | Stock y deuda coherentes; una cantidad no entera se rechaza (A3) | |
| F-6 | Turno de caja | Abrir turno, cobrar, registrar un egreso, cerrar con arqueo y diferencia | Diferencia informada; el cierre aparece en el historial (ya hay uno: `/Caja/DetallesCierre/1`) | |
| F-7 | Documentación y aptitud de crédito | Subir DNI y recibo de un cliente, verificar uno, rechazar otro, volver a cotizar a crédito | La aptitud del cliente cambia según los documentos verificados | |

### C1-b. Recorrido por módulo

Viewports: escritorio 1440×900 y 1366×768; tableta 1024×768; celular 390×844 (en el navegador del equipo, con la emulación de dispositivo). Ya automatizado en la pila sintética para estas pantallas (sin desborde, sin errores de consola, axe): `cierre-pantallas.js` y el rastreo global de `ronda.sh`. Lo que falta es el juicio del propietario: que la pantalla sirva para el trabajo diario.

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

La emulación del navegador no reemplaza un dispositivo real, y la previsualización no acepta conexiones desde otro equipo. **Decisión del propietario**: hacer esta sección después del despliegue, sobre el servidor (recomendado), o autorizar exponer la previsualización en la red local por un rato ([previsualizacion.md](previsualizacion.md), «Dispositivos físicos»).

| Dispositivo | Navegador | Qué verificar | Resultado |
|---|---|---|---|
| iPhone (iOS actual) | Safari | Login, menú por toque, crear venta, teclado numérico en importes, zoom sin desborde | |
| Android | Chrome | Lo mismo que iPhone | |
| iPad o tableta | Safari/Chrome | Pantallas anchas: Ventas, Cliente, Caja | |
| Mac | Safari | Recorrido C1 de escritorio | |
| PC con pantalla táctil (si existe en el local) | Edge/Chrome | Toque en tablas y diálogos | |

Arrastrar y soltar (solo hay tres usos): subir documentos en `Cliente/Details` (`cliente-details.js`) y en Documentos (`documento-module.js`), y el simulador del Cotizador (`cotizacion-simulador.js`). En cada uno: arrastrar desde el escritorio, desde el explorador de archivos del celular (cuando el sistema lo permite) y con el botón alternativo de selección.

## C3. Accesibilidad

Automático (ya existe, corre en la pila sintética con Chromium, Firefox y WebKit): `scripts/qa/ui-stack/a11y-global.js` (teclado, trampas de foco, diálogos, errores, reflow al 200 % y 400 %, móviles, movimiento reducido, colores forzados) y el rastreo axe de `ronda.sh`. Antes de la aceptación definitiva, correr la ronda completa sobre el commit fusionado y adjuntar el informe; es una prueba pesada: no correrla mientras otra intervención compila o prueba.

Guion con lector de pantalla (NVDA en Windows, sobre la previsualización; VoiceOver en iPhone o Mac, con la decisión de C2):

| Paso | Esperado | Resultado |
|---|---|---|
| Iniciar sesión | Etiquetas de usuario y contraseña leídas; error de credenciales anunciado | |
| Recorrer el menú | Cada módulo anunciado con su nombre; el submenú dice si está expandido | |
| Crear una venta | Campos con etiqueta; errores de validación anunciados al enviar | |
| Abrir y cerrar un diálogo (por ejemplo, cobrar cuota) | El foco entra al diálogo y vuelve al botón que lo abrió; Esc lo cierra | |
| Tablas (Clientes, Ventas) | Encabezados de columna leídos; acciones con nombre accesible | |
| Mensajes de éxito o error | Anunciados sin mover el foco | |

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
| Recibir una notificación (webhook) de una venta o pregunta de prueba | Registrada una sola vez | |
| Desconectar | El ERP deja de usar el token | |

## C6. Licencias de terceros

Procedimiento completo, condiciones y casillas anuales: [licencias.md](licencias.md). No se compra ninguna licencia ni se guarda ninguna clave en el repositorio.

| Biblioteca | Licencia | Condición | Acción del propietario | Estado |
|---|---|---|---|---|
| AutoMapper 16.3.0 | Community, con clave anual gratuita | Facturación anual bruta menor a USD 5 millones (cumple: el propietario confirmó menos de USD 1 millón) | Registrarse, obtener la clave y cargarla en el servidor en la ventana de despliegue (paso PR-11 de [preparacion-produccion.md](preparacion-produccion.md)) | Pendiente del propietario |
| QuestPDF 2026.2.4 | Community, fijada en el código | Facturación anual bruta menor a USD 1 millón (cumple) | Ninguna; revisar la condición una vez por año | Cumple |

## Decisiones y defectos conocidos que quedan abiertos

Resueltos en los ajustes finales (2026-12-15):

- **Reemplazar un documento de cliente (A6, C-1).** Decisión del propietario: reemplazar da de baja el anterior, así que exige subir **y** eliminar documentos. Lo controla el servidor y el botón «Reemplazar» aparece solo con los dos permisos. Llega con el candidato de permisos documentales.
- **Pegar o arrastrar «1.500,50» en una cantidad (B7 R4).** Ahora vale 1500,50 en Chrome, Edge, Firefox y Safari. Un formato que no se entiende («1.50.0,5») deja el campo como estaba y lo avisa.

No se corrigieron en este cierre. Ninguno pone en riesgo datos ni dinero. Cada uno necesita una decisión del propietario o una ficha aparte.

Impacto: **alta**, puede impedir una operación habitual; **media**, confunde a quien opera o devuelve un error técnico, sin dañar datos; **baja**, texto o detalle visual.

| Tema | Impacto | Qué pasa hoy | Propuesta |
|---|---|---|---|
| O-1. Venta con tarjeta «con interés» sin tasa, con planes (aceptación preliminar) | Alta, a confirmar con las tarjetas reales | «Confirmar Mi Venta» crea la venta sin confirmarla y Editar avisa «La tarjeta con interés no tiene tasa configurada». La configuración permite guardar una tarjeta así ([previsualizacion.md](previsualizacion.md), O-1) | Probar F-2 con las tarjetas reales antes del piloto. Si falla, ficha para que el plan elegido alcance sin tasa, o para exigir la tasa al configurar |
| Confirmar y cancelar a la vez la misma venta (A2) | Media | Con la base sin RCSI, la cancelación puede recibir un error técnico por interbloqueo; el estado final es coherente. Con RCSI (configuración recomendada) no ocurre | Confirmar que producción tenga RCSI (preparación de producción). Si no, ficha aparte para ordenar los bloqueos de la cancelación |
| Error al cargar el listado de Proveedores (B7 R9) | Media | El aviso se oculta a los 5 segundos y queda «Todavía no cargaste proveedores» | Estado de error persistente con «Reintentar» |
| Nueva venta: crédito personal «disponible» que después se rechaza | Media | Si al puntaje del cliente le falta el límite de crédito, la cotización muestra al cliente «Apto» y el crédito personal «Disponible», pero al avanzar el servidor lo rechaza con el motivo («No hay límite de crédito configurado para el puntaje del cliente»). No se crea nada mal | Que la evaluación de la cotización use el mismo requisito de límite por puntaje |
| Nueva venta: cada intento fallido guarda otra cotización | Baja | Si «Siguiente» no puede convertir la cotización, igual la deja guardada; cada reintento suma una más en «Ver guardadas» | Reusar la cotización del intento anterior |
| Confirmar un email mientras otro edita al usuario (B7 R5) | Baja | El estado queda bien, pero el aviso sale en inglés («Optimistic concurrency failure…») | Mensaje propio, como en Desactivar |
| Botón flotante mientras se desplaza (B3) | Baja | Al final de la página no tapa nada; mientras «Guardar borrador» cruza los últimos centímetros de la pantalla, lo cubre en parte | `scroll-margin-bottom` en la barra de acciones, si molesta |
| Registrar un movimiento en dólares a 390 px con error (B7 R10) | Baja, sin validar | El botón queda debajo de la primera pantalla | Revisar en la aceptación con un celular |
