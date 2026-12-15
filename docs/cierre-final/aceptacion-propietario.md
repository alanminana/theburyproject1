# Aceptación del propietario (C1 a C6)

Matriz para que el propietario acepte el ERP antes de la puesta en producción. **No se ejecutó con dispositivos, impresoras, cuentas reales ni lector de pantalla**: eso lo hace el propietario. Lo automatizable ya corre en CI o en la pila sintética (`scripts/qa/ui-stack/run-ui-stack.sh`).

Dónde probar: la instancia de previsualización ([previsualizacion.md](previsualizacion.md)), con base sintética y usuarios de prueba. Nunca con la base real.

Cómo registrar: en cada fila, «Resultado» = **OK**, **Falla** (con captura y pasos) o **No aplica**. Una fila sin resultado queda **pendiente**: no se acepta por similitud con otra.

## C1. Recorrido visual por módulo

Viewports: escritorio 1440×900 y 1366×768; tableta 1024×768; celular 390×844. Ya automatizado en la pila sintética para estas pantallas (sin desborde, sin errores de consola, axe): `cierre-pantallas.js` y el rastreo global de `ronda.sh`. Lo que falta es el juicio del propietario: que la pantalla sirva para el trabajo diario.

| Módulo | Recorrido | Resultado esperado | Resultado |
|---|---|---|---|
| Dashboard | Abrir con ventas, clientes y alertas del día | Indicadores coherentes; «Hace…» correcto (B1) | |
| Ventas | Crear venta de contado, con tarjeta y con crédito personal; confirmar, facturar y entregar | Totales, recargos y cuotas iguales en formulario, detalle y comprobante; una cantidad de cuotas no entera (9,5) se marca inválida con aviso y no se simula (A5) | |
| Cotizador | Simular, guardar, convertir en venta; con producto con número de serie (A1) | La conversión no bloquea la confirmación; la unidad queda vendida al confirmar | |
| Devoluciones | Devolver un producto de una venta facturada | Stock, nota de crédito y caja coherentes | |
| Clientes | Alta, edición, referencias, documentación (subir, verificar, rechazar) | Botones según el rol (A6) | |
| Créditos y cobranza | Cobrar una cuota, pago múltiple, punitorios | Recibo con el desglose correcto | |
| Cajas | Abrir, mover, cerrar, arqueo | Diferencias informadas, sin importes truncados | |
| Documentos | Emitir, reimprimir, firmar, cancelar, regenerar | Historial y estados correctos | |
| Inventario | Productos, categorías, marcas, movimientos, alertas | Stock y alertas coherentes | |
| Precios | Listas, cambios por lote con simulación | La simulación coincide con lo aplicado | |
| Proveedores y compras | Orden de compra, recepción parcial (A3), cuentas por pagar, tesorería | Una cantidad no entera se rechaza con aviso | |
| Reportes | Valoración de stock, reportes de ventas | Totales coherentes con los módulos | |
| Mercado Libre | Borrador con fotos; subir una imagen de más de 5 MB (B3) | Fotos visibles; la imagen de más no se sube y el aviso dice cuánto pesa y que el máximo es 5 MB | |
| Seguridad y configuración | Usuarios, roles, permisos, configuración de pago, mora, documentos | Cambios guardados; acceso por rol | |
| Tickets de soporte | Crear un ticket desde el botón flotante, adjuntar un archivo, cambiar su estado | El botón no tapa acciones de la pantalla (B3) | |

## C2. Dispositivos físicos

La emulación de Playwright (WebKit, `hasTouch`) no reemplaza un dispositivo real. Probar en:

| Dispositivo | Navegador | Qué verificar | Resultado |
|---|---|---|---|
| iPhone (iOS actual) | Safari | Login, menú por toque, crear venta, teclado numérico en importes, zoom sin desborde | |
| Android | Chrome | Lo mismo que iPhone | |
| iPad o tableta | Safari/Chrome | Pantallas anchas: Ventas, Cliente, Caja | |
| Mac | Safari | Recorrido C1 de escritorio | |
| PC con pantalla táctil (si existe en el local) | Edge/Chrome | Toque en tablas y diálogos | |

Arrastrar y soltar (solo hay tres usos): subir documentos en `Cliente/Details` (`cliente-details.js`) y en Documentos (`documento-module.js`), y el simulador del Cotizador (`cotizacion-simulador.js`). En cada uno: arrastrar desde el escritorio, desde el explorador de archivos del celular (cuando el sistema lo permite) y con el botón alternativo de selección.

## C3. Accesibilidad

Automático (ya existe, corre en la pila sintética con Chromium, Firefox y WebKit): `scripts/qa/ui-stack/a11y-global.js` (teclado, trampas de foco, diálogos, errores, reflow al 200 % y 400 %, móviles, movimiento reducido, colores forzados) y el rastreo axe de `ronda.sh`. Antes de aceptar, correr la ronda completa sobre la versión candidata y adjuntar el informe.

Guion con lector de pantalla (NVDA en Windows; VoiceOver en iPhone o Mac):

| Paso | Esperado | Resultado |
|---|---|---|
| Iniciar sesión | Etiquetas de usuario y contraseña leídas; error de credenciales anunciado | |
| Recorrer el menú | Cada módulo anunciado con su nombre; el submenú dice si está expandido | |
| Crear una venta | Campos con etiqueta; errores de validación anunciados al enviar | |
| Abrir y cerrar un diálogo (por ejemplo, cobrar cuota) | El foco entra al diálogo y vuelve al botón que lo abrió; Esc lo cierra | |
| Tablas (Clientes, Ventas) | Encabezados de columna leídos; acciones con nombre accesible | |
| Mensajes de éxito o error | Anunciados sin mover el foco | |

## C4. Impresión

Automático: `scripts/qa/ui-stack/impresion-render.js` (A4 en pantalla de impresión, sin controles impresos, PDF válido). Falta comparar con papel real en la impresora del local.

| Documento | Cómo emitirlo | Verificar en papel | Resultado |
|---|---|---|---|
| Contrato de venta a crédito | Venta con crédito personal confirmada → Documentos | Márgenes, cláusulas completas, firmas en la misma hoja, sin cortes | |
| Pagaré | Igual que el contrato | Importe en números y letras, datos del deudor | |
| Recibo de cobro de cuota | Créditos → cobrar | Desglose de capital, interés y punitorios | |
| Comprobante de venta / factura | Venta facturada → comprobante | Datos fiscales, IVA según la condición del cliente | |
| Presupuesto (Cotizador) | Cotización → imprimir y descargar PDF | Igual en pantalla, PDF y papel | |

Comparar el PDF descargado con la hoja impresa: mismo contenido y saltos de página.

## C5. Mercado Libre con cuenta real

**No se conecta una cuenta real sin autorización del propietario.** Procedimiento: [mercadolibre-produccion.md](../mercadolibre-produccion.md). Lista mínima de aceptación, una vez autorizado:

| Paso | Esperado | Resultado |
|---|---|---|
| Conectar la cuenta (OAuth) desde la instancia definitiva | Vuelve al ERP con la cuenta vinculada; el token queda cifrado | |
| Importar publicaciones | Fotos visibles con la CSP en Enforce (B2). La política admite solo `https://http2.mlstatic.com`: si alguna foto real viene de otro host se ve «Sin vista previa» y agregarlo (host exacto) es una decisión aparte | |
| Crear un borrador con fotos y publicarlo en modo de prueba o pausado | Publicación creada sin errores | |
| Recibir una notificación (webhook) de una venta o pregunta de prueba | Registrada una sola vez | |
| Desconectar | El ERP deja de usar el token | |

## C6. Licencias de terceros

No se compra ninguna licencia ni se guarda ninguna clave en el repositorio.

| Biblioteca | Versión | Licencia elegida | Condición de elegibilidad (verificar en el sitio del fabricante al decidir) | Acción del propietario | Estado |
|---|---|---|---|---|---|
| AutoMapper | 16.3.0 | Community (decisión 2026-10-03, confirmada 2026-12-13) | Facturación anual bruta por debajo del tope que fija Lucky Penny Software en su FAQ | Registrarse, obtener la clave (12 meses) y cargar `AUTOMAPPER_LICENSE_KEY` en el `.env` del servidor ([despliegue-produccion.md](../despliegue-produccion.md) §9). Sin clave solo hay avisos en el log | Pendiente del propietario |
| QuestPDF | 2026.2.4 | Community (fijada en el código: `LicenseType.Community` en cuatro servicios de PDF) | Uso gratuito para empresas con facturación anual bruta inferior a USD 1 millón, según la licencia publicada por QuestPDF | Confirmar que la empresa cumple el tope; si no, contratar la licencia profesional y cambiar el tipo en el código | Pendiente del propietario |

Ninguna de las dos requiere conexión a internet ni limita funciones.

## Decisiones y defectos conocidos que quedan abiertos

Resueltos en los ajustes finales (2026-12-15):

- **Reemplazar un documento de cliente (A6, C-1).** Decisión del propietario: reemplazar da de baja el anterior, así que exige subir **y** eliminar documentos. Lo controla el servidor y el botón «Reemplazar» aparece solo con los dos permisos. Llega con el candidato de permisos documentales.
- **Pegar o arrastrar «1.500,50» en una cantidad (B7 R4).** Ahora vale 1500,50 en Chrome, Edge, Firefox y Safari. Un formato que no se entiende («1.50.0,5») deja el campo como estaba y lo avisa.

No se corrigieron en este cierre. Ninguno pone en riesgo datos ni dinero. Cada uno necesita una decisión del propietario o una ficha aparte.

Impacto: **media**, confunde a quien opera o devuelve un error técnico, sin dañar datos; **baja**, texto o detalle visual.

| Tema | Impacto | Qué pasa hoy | Propuesta |
|---|---|---|---|
| Confirmar y cancelar a la vez la misma venta (A2) | Media | Con la base sin RCSI, la cancelación puede recibir un error técnico por interbloqueo; el estado final es coherente. Con RCSI (configuración recomendada) no ocurre | Confirmar que producción tenga RCSI (preparación de producción). Si no, ficha aparte para ordenar los bloqueos de la cancelación |
| Error al cargar el listado de Proveedores (B7 R9) | Media | El aviso se oculta a los 5 segundos y queda «Todavía no cargaste proveedores» | Estado de error persistente con «Reintentar» |
| Nueva venta: crédito personal «disponible» que después se rechaza | Media | Si al puntaje del cliente le falta el límite de crédito, la cotización muestra al cliente «Apto» y el crédito personal «Disponible», pero al avanzar el servidor lo rechaza con el motivo («No hay límite de crédito configurado para el puntaje del cliente»). No se crea nada mal | Que la evaluación de la cotización use el mismo requisito de límite por puntaje |
| Nueva venta: cada intento fallido guarda otra cotización | Baja | Si «Siguiente» no puede convertir la cotización, igual la deja guardada; cada reintento suma una más en «Ver guardadas» | Reusar la cotización del intento anterior |
| Confirmar un email mientras otro edita al usuario (B7 R5) | Baja | El estado queda bien, pero el aviso sale en inglés («Optimistic concurrency failure…») | Mensaje propio, como en Desactivar |
| Botón flotante mientras se desplaza (B3) | Baja | Al final de la página no tapa nada; mientras «Guardar borrador» cruza los últimos centímetros de la pantalla, lo cubre en parte | `scroll-margin-bottom` en la barra de acciones, si molesta |
| Registrar un movimiento en dólares a 390 px con error (B7 R10) | Baja, sin validar | El botón queda debajo de la primera pantalla | Revisar en la aceptación con un celular |
