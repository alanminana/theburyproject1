# UI Refactor Status

Estado de cada pantalla frente a [ERP-UI-STANDARD.md](./ERP-UI-STANDARD.md). Esta tabla es la autoridad sobre qué pantallas
están cerradas; el detalle vive en el [historial archivado](./historial/UI-REFACTOR-STATUS-historial.md). Una reapertura
acotada («acotada» en la tabla) no cambia el estado.

## Cómo consultar un módulo

1. Buscar la fila en la tabla.
2. Leer solo la sección citada del historial. Buscarla por título, no por número de línea (cambian):

   ```bash
   f=docs/ui/historial/UI-REFACTOR-STATUS-historial.md
   grep -nF '## Venta / Details — cerrado' "$f"  # inicio
   grep -nE '^#{2,3} ' "$f"  # títulos: el siguiente marca el fin
   ```

   Leer ese rango (`Read` con `offset` y `limit`, o `sed -n 'INICIO,FINp' "$f"`). O de una vez, con el título o su comienzo:

   ```bash
   awk -v t='## Venta / Details' 'index($0,t)==1{p=1;n=index(t," ");print;next} p&&/^#+ /&&index($0," ")<=n{exit} p' "$f"
   ```

3. Una fecha posterior al cierre remite a la sección con esa fecha en el título (`grep -nE '^#{2,3} .*2026-12-14' "$f"`).
4. «Tabla inicial» es la del comienzo del historial. No cargarlo entero (unos 80 mil tokens).

## Estado por pantalla

| Área | Pantalla(s) | Estado | Sección del historial |
|---|---|---|---|
| Global | `_Layout` / Foundation | ✅ Cerrado; acotada hasta 2026-12-19 (encabezado de cotizaciones; selector «Ver en» en el menú de usuario por debajo de 1536 px; el título ocupa hasta dos renglones entre 640 y 1535 px); acotada 2026-12-20 (botón de ayuda siempre visible con sesión y panel general de ayuda) | `## Cierre residual — res-ui (2026-12-15)`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Ayuda | Centro de ayuda (`/Ayuda`, módulo y guía), panel general, recorridos guiados | ✅ Cerrado técnico (2026-12-20, prototipo con Ventas y Moneda); falta la aceptación visual; sin validar con lector de pantalla real ni el workflow de capturas en GitHub | `## Ayuda / Centro de ayuda — prototipo Ventas y Moneda (2026-12-20)` |
| Venta | `Index` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real; acotada 2026-12-23 (la venta que venció sin movimiento dice «Venció sin actividad (N días)») | `## Venta / Index — cerrado`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Venta | `Create`, `Edit` (wizard) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real. `Create` es el cotizador; `Edit` («Completar venta») son cuatro pasos | `## Venta / Create + Edit — cerrados conjuntamente`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)`; `## Ayuda / Centro de ayuda — prototipo Ventas y Moneda (2026-12-20)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)` |
| Venta | `Details` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real; acotada 2026-12-23 (vencimiento sin actividad en el encabezado y el historial; el nombre del paso ya no se parte por el motivo) | `## Venta / Details — cerrado`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Venta + Cotización | Envío a domicilio | ✅ Cerrado | `## Venta + Cotización / Envío a domicilio — cerrado (serie ENVIO-ML)` |
| Venta | `Autorizar`, `Cancelar`, `Rechazar`, `Delete`, `Facturar` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real. Autorizar, Rechazar y Cancelar son diálogos del detalle (las rutas viejas redirigen) | `## Tercera tanda modular — UI 3: Crédito, Venta y Cotización (2026-12-12)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)` |
| Venta | `Confirmacion`, `ComprobanteFactura` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real; falta la impresión en papel del comprobante | `## Consolidación final — Confirmación con cobro mixto (2026-12-16)`; `## Cierre funcional y seguridad local — comprobante (2026-12-16)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)` |
| Cotización | `Simular` (`_CotizadorForm`) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario y aceptada por él); falta un lector de pantalla real | `## Cotización / Simular — cerrado`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)` |
| Cotización | `Detalles`, `Listado`, `Imprimir` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); falta su aceptación visual y un lector de pantalla real | `## Tercera tanda modular — UI 3: Crédito, Venta y Cotización (2026-12-12)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 2 (2026-12-21)` |
| Crédito | `Index` (Cartera / Moras) | ✅ Cerrado técnico (2026-11-24); acotada 2026-12-19 (sin cambio visual) | Tabla inicial; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Crédito | `ConfigurarVenta` y asistente embebido | ✅ Cerrado; acotada hasta 2026-12-19; acotada 2026-12-21 (primera cuota propuesta a un mes calendario; textos y permisos del asistente embebido) | `## Estabilización residual — Reportes y Configurar crédito (2026-12-17)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)` |
| Crédito | `Details`, `CuotasVencidas`, `Delete`, `PagarCuota`, `AdelantarCuota` | REQUIERE AJUSTE (UI 3; correcciones hasta 2026-12-14); acotada 2026-12-23 (aviso del crédito cancelado con su fecha y motivo) | `## Tercera tanda modular — UI 3: Crédito, Venta y Cotización (2026-12-12)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Crédito | Vistas en dólares | ver historial (sin cierre registrado); acotada 2026-12-19 (permisos de dólares, sin cambio visual) | `## Tercera tanda modular — UI 3: Crédito, Venta y Cotización (2026-12-12)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Cliente | `Index` | ✅ Cerrado (2026-09-25); acotada hasta 2026-12-19 (`cliente-module.css`, sin cambio visual) | `## Cliente / Index — cerrado (CLIENTE-INDEX-SIN-HERO-01)`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Cliente | Drawer «Nuevo cliente» | ✅ Cerrado (2026-09-25) | `## Cliente / Nuevo cliente (drawer Create) — cerrado` |
| Cliente | `Details` | ✅ Cerrado (2026-09-25); acotada hasta 2026-12-19 | `## Cliente / Details — cerrado (serie CLIENTE-DETAILS-TABS)`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Cliente | `Create`, `Edit`, drawer de edición, `Delete` | ver historial (auditadas; cascada de `cliente-module.css` 2026-12-18) | `` ### Cliente / cierre de módulo — barrido `/ui-module` (2026-09-25) ``; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Inventario | Catálogo, diálogos, ficha, unidades, movimientos, Kardex, alertas, lotes | ✅ Cerrado (aprobado el 2026-11-28; reemplaza Catálogo y Stock de 2026-09-25); acotada hasta 2026-12-19 (modal de edición, avisos y Unidades; código sin uso, sin cambio visual; columna «Equivalente US$» del catálogo, también con filtro por categoría); acotada 2026-12-20 (Productos: columnas configurables y dólar a la par de los pesos); acotada 2026-12-23 (Unidades: el alta no deja más unidades que el stock aunque otra operación mueva stock a la vez; el lote entra entero o no entra; sin cambio visual) | `` ## Inventario — modernización integral (2026-11-27, rama `task/inventario-modernizacion-20261127`; aprobada visualmente el 2026-11-28) ``; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Inventario / Productos — columnas configurables y precio en dólares (2026-12-20)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Listas de precio | `Index`, `Create`, `Edit`, `Precios`, Fijar precio | ✅ Cerrado (aprobado el 2026-11-28 con la modernización de Inventario, #384; reemplaza el cierre técnico de `Index` del 2026-11-24); ayuda 2026-11-27; acotada 2026-12-19 (`Precios` y Fijar precio: equivalente `≈ US$` como dato secundario) | `` ## Inventario — modernización integral (2026-11-27, rama `task/inventario-modernizacion-20261127`; aprobada visualmente el 2026-11-28) ``; ayuda: Tabla inicial; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Proveedor | `Index`, `Details`, drawers, eliminar | ✅ Cerrado (2026-09-25; pasadas 2026-10-13); acotada 2026-12-15 | `` ## Proveedor — cierre de módulo `/ui-module proveedores` (2026-09-25, sin commit) `` |
| Órdenes de compra | `Index`, `Create`/`Edit`, `Delete` | REQUIERE AJUSTE (2026-12-11); `Index` sin variantes muertas 2026-12-18 y sin código sin uso 2026-12-19 | `## Segunda tanda modular — UI 2: Órdenes de compra, Mercado Libre, dólares y cheques (2026-12-11)`; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Órdenes de compra | `Details` con recepción | ver historial | `### OrdenCompra/Details + Recepcionar unificados (2026-09-25)`; `### Integración final de la segunda tanda (2026-12-11)` |
| Cuentas por pagar | `Index` | ✅ Cerrado técnico (2026-11-24) | Tabla inicial |
| Cuentas por pagar | Vistas secundarias | REQUIERE AJUSTE (2026-12-10; DEF-03 y DEF-11, 2026-12-13) | `## Primera tanda modular — I-1, I-2, I-3 (2026-12-10)` |
| Mercado Libre | `MercadoLibre1` | REQUIERE AJUSTE (sin cuenta real; 2026-12-14). Control del modo real validado con datos sintéticos (2026-12-17) | `## Segunda tanda modular — UI 2: Órdenes de compra, Mercado Libre, dólares y cheques (2026-12-11)`; `## Mercado Libre — control del modo real (2026-12-17)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Caja | `Index`, alta, apertura, movimientos, detalles, `Historial` | ✅ Cerrado (2026-09-25; acotada 2026-09-26; `Historial`, `aria-expanded` de filtros, 2026-12-18; código sin uso, 2026-12-19); acotada 2026-12-19 (`Historial` y detalle del cierre clasifican con la tolerancia de cada moneda; la apertura menciona la diferencia en dólares del último cierre) | `` ## Caja — cierre de módulo `/ui-module caja` (2026-09-25, sin commit) ``; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Caja | `Cerrar` (cierre por moneda) | ✅ Cerrado (rediseño del 2026-12-19, con crítica y pulido; 2026-12-20: calculadora por denominación integrada y confirmación también del cierre exacto) | `` ## Caja — cierre de módulo `/ui-module caja` (2026-09-25, sin commit) ``; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Caja / Dólares | `Caja/Cheques`, `CajaDolares` (`CreditosDolares` retirada el 2026-12-19: su configuración pasó a Crédito personal) | REQUIERE AJUSTE (2026-12-11; `CajaDolares` 2026-12-15; permisos de dólares y tolerancia por moneda 2026-12-19; `CajaDolares/Recibir` acotada 2026-12-20: venta pactada en dólares) | `## Segunda tanda modular — UI 2: Órdenes de compra, Mercado Libre, dólares y cheques (2026-12-11)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)` |
| Dólares | `DiferenciasCambio` | REQUIERE AJUSTE (404 fuera del laboratorio: C-13/VP-06; 2026-12-17) | `### Integración final de la segunda tanda (2026-12-11)` |
| Tesorería | `Index` (`Form` sin cierre propio) | ✅ Cerrado técnico (2026-11-24) | Tabla inicial |
| Mora | `Index`, `Alertas` | ✅ Cerrado técnico (2026-11-24); acotada 2026-12-19 (mismo HTML) | Tabla inicial; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Mora | `ClientesMora`, `FichaCliente`, `Logs` | ver historial (sin cierre registrado) | `## GLOB-04 — helpers, anti doble envío, Mora y QA visual (2026-12-10)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Mora | `ConfiguracionExpandida` (Configuración › Créditos y mora) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real | `## Configuración / Rediseño UX/UI integral (2026-12-21)` |
| Devolución | `Index` (devoluciones y garantías) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); falta su aceptación visual y un lector de pantalla real | Tabla inicial; `## Venta / Rediseño UX/UI, entrega 2 (2026-12-21)` |
| Devolución | `Detalles`, `NotasCredito`, alta desde la venta (`_VentaDevolucionModal`) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); falta su aceptación visual y un lector de pantalla real; acotada 2026-12-23 (el cambio por otro producto muestra, cobra o devuelve la diferencia a precios de hoy; el historial ya no parte la fecha en el teléfono) | `## Primera tanda modular — I-1, I-2, I-3 (2026-12-10)`; `## Contraste de consistencia del índice con el código (2026-12-17)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`; `## Venta / Rediseño UX/UI, entrega 2 (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Dashboard | `Index` | ✅ Cerrado (2026-11-24); tarjeta de cotizaciones: ✅ Cerrado técnico (2026-11-28) | `` ### Dashboard / Index — cierre de módulo `/ui-module dashboard` (2026-09-24, sin commit) `` |
| Home | `Privacy` (`Index` eliminada el 2026-12-13) | ver historial (sin cierre registrado) | `## Última tanda de modernización (2026-12-13)` |
| Configuración | `ConfiguracionMoneda` (Dólar de hoy, Ajustes, Precios en dólares, Historial) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real | `## Configuración / ConfiguracionMoneda — UI/UX rehecha (2026-12-20)`; `## Configuración / Rediseño UX/UI integral (2026-12-21)` |
| Configuración | `ConversionMoneda`, `PreciosDolares`; notas de dolarización (`AlertaStock`, `ValoracionStock`, `Reporte/Ventas`) | ✅ Cerrado técnico (2026-11-28); falta aceptación visual; acotada 2026-12-19 (activar, revertir y aplicar con `moneda.activate` / `moneda.revalue`, sin cambio visual) | Tabla inicial; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)` |
| Configuración | `ConfiguracionPago/CreditoPersonal` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real; acotada 2026-12-23 (recargo general «Sin configurar»: guardar otra sección lo conserva) | `## ConfiguracionPago / MediosPago + CreditoPersonal — unificación (CONFIGPAGO-UNIFICACION-01, 2026-09-25)`; `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`; `## Configuración / Rediseño UX/UI integral (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Configuración | `ConfiguracionPago/MediosPago` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real; acotada 2026-12-23 (un medio eliminado se vuelve a cargar desde «Agregar medio») | `## ConfiguracionPago / MediosPago + CreditoPersonal — unificación (CONFIGPAGO-UNIFICACION-01, 2026-09-25)`; `## Configuración / Rediseño UX/UI integral (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Configuración | `VencimientoCreditos` (Créditos y mora › Ventas a crédito sin confirmar: plazo y simulación) | ✅ Cerrado técnico (2026-12-23, nueva); falta la aceptación del propietario y un lector de pantalla real | `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Configuración | Datos de cliente, Rentabilidad, Prefijos, Envíos y armados, Recálculo de puntajes | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real; acotada 2026-12-23 (Envíos y armados: guardar sin cambios no crea filas) | `## Cuarta tanda modular — UI 4: Configuración general, Reportes y Usuarios (2026-12-12)`; `## Configuración / Rediseño UX/UI integral (2026-12-21)`; `## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)` |
| Contratos | `PlantillaContratoCredito`, `ConfiguracionContratoCredito` | REQUIERE AJUSTE (2026-12-14) | `## Seguridad, contratos e Identity (2026-12-14)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Contratos | `ContratoVentaCredito/Preparar` | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); falta su aceptación visual y un lector de pantalla real | `## Seguridad, contratos e Identity (2026-12-14)`; `## Venta / Rediseño UX/UI, entrega 2 (2026-12-21)` |
| Reportes | `Index` | REQUIERE AJUSTE (UI 4, 2026-12-12; antes ✅ Cerrado técnico) | `` ## Reporte/Index (hub de reportes) — `/ui-module` 2026-10-02 `` |
| Reportes | Ventas, Márgenes, Comisiones, Morosidad, IVA, Movimientos valorizados, Valoración de stock | REQUIERE AJUSTE (2026-12-12; landmarks 2026-12-17) | `## Cuarta tanda modular — UI 4: Configuración general, Reportes y Usuarios (2026-12-12)` |
| Seguridad | `Index` y sus pestañas, `RolDetails`, `EditUsuario`, modales | ✅ Cerrado (2026-11-24, por evidencia; acotada 2026-12-19, sin cambio visual); cierre formal sin `impeccable polish` (2026-12-14) | `` ## Seguridad — `/ui-module seguridad` (2026-09-30, sin commit) — REQUIERE AJUSTE (cierre formal pendiente) ``; `## Cierre de integridad y QA residual (2026-12-14)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Usuarios | `Details`, baja, modales de alta, bloqueo y contraseña | REQUIERE AJUSTE (2026-12-12; filtros 2026-12-14) | `## Cierre conjunto de las tandas 3 y 4 (2026-12-12)` |
| Tickets | `Index`, `Details`, panel, modales | ✅ Cerrado (2026-09-25); acotada hasta 2026-12-18 (avisos del panel) | `` ## Tickets — cierre de módulo `/ui-module tickets` (2026-09-25, sin commit) ``; `## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)` |
| Documentos | `Documento/Index` | Sin pendientes propios (2026-10-05) | `## Documento/Index (Documentos emitidos) — corrección visual y UX, 2026-10-05 (sin commit)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Documentos | `DocumentosConfig` (Plantillas, Reglas, Paquetes, Tipos, Datos de la empresa, Variables) | ✅ Cerrado técnico (2026-12-21, rehecha por pedido del propietario); aceptada por el propietario el 2026-12-21; falta un lector de pantalla real | `## Documentos (configuración) — corrección visual y UX, fases 2 y 3, 2026-10-05 (sin commit)`; `## Configuración / Rediseño UX/UI integral (2026-12-21)` |
| Documentos | Panel de la operación, firma manuscrita | REQUIERE AJUSTE (2026-10-04: firma con el dedo) | `### Documentos — seguimiento de pendientes (2026-10-04, sin commit)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Documentos | `DocumentoCliente` | REQUIERE AJUSTE (2026-12-10; permisos 2026-12-15) | `## Primera tanda modular — I-1, I-2, I-3 (2026-12-10)`; `## Simplificación de frontend, O-2 y sin-internet (2026-12-19)` |
| Identity | `Login`, `Lockout`, Acceso denegado, Mi perfil (el resto, 404) | REQUIERE AJUSTE (2026-12-14) | `## Seguridad, contratos e Identity (2026-12-14)` |

Transversales, sin estado de pantalla: `## GLOB-01A` a `## GLOB-05`, `## Mobile transversal`, `## Hito 8`, `## Agente 4`;
vistas por módulo: `## Inventario técnico de vistas`. La reorganización de navegación (2026-11-27, aprobada por el
propietario; tabla inicial y `ERP-UI-STANDARD.md` §15 bis) reabrió solo navegación, encabezados y ayuda: no cambió estados.

## Leyenda

- ✅ Cerrado — auditado y validado contra el estándar completo.
- ✅ Cerrado técnico — por evidencia renderizada, sin repetir el pipeline; puede faltar la aceptación visual del propietario.
- ◐ Foundation aplicada / refactor pendiente — solo recibió fixes estructurales globales
  (ej. scoping de `.hidden`, `main` único), sin auditoría ni refactor completo de la pantalla.
- ⏳ Pendiente — sin trabajo de este estándar todavía.
- REQUIERE AJUSTE — intervenida; quedan superficies NO VALIDADAS o decisiones, listadas en su sección.
- Sin pendientes propios / ver historial — texto literal del historial / no concluyente.

## Pendientes y backlog

- `## Backlog transversal`: sin pendientes (P2 resuelto el 2026-12-10). `## Backlog residual (2026-12-13)`: DEF-03 y DEF-09
  resueltos en `## Estabilización integral (2026-12-13)`.
- Brechas de evidencia vigentes: QA-02 de [cierre-residual-operativo.md](../cierre-final/cierre-residual-operativo.md). Las filas 9 y 10
  se vieron el 2026-12-18 (`## QA-02 filas 9 y 10 — pasada visual (2026-12-18)`). H-QA02-1 a H-QA02-3 se corrigieron el mismo día
  (`## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)`) y la baja de proveedor bloqueada por cheques se validó en navegador en la previsualización de aceptación. Queda
  la observación O-1 (cheques a proveedores) de `docs/agentes/STATE.md` §3; O-2 (advertencia del asistente de venta) se corrigió
  el 2026-12-19 (`## Simplificación de frontend, O-2 y sin-internet (2026-12-19)`).
- Tanda de dólares por permisos (2026-12-19): decisiones del propietario pendientes (dos caminos para terminar desde el paso Cotizar,
  acento y fuente del Cotizador, tolerancias del arqueo, confirmación de un cierre exacto, objetivos táctiles bajo la barra fija) en
  `## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)`.
- Cambio transversal de color y bordes de campos (no cambia estados de pantalla): `## Paleta y bordes de campos en toda la web (2026-12-19)`.
- Abiertos en el último registro: recargo de `Venta/Details` contra el comprobante (`### Correcciones finales`), Excel de
  Movimientos valorizados (`## Cierre de integridad`), Dashboard y unidades con serie (`## Integridad de datos`).

## Regla para mantener estos documentos

Al cerrar una pantalla:

1. actualizar su fila en este índice;
2. agregar el detalle como sección nueva al final del historial, con título `## <Área> / <Pantalla> — <resultado> (<fecha>)`;
3. actualizar `ERP-UI-STANDARD.md` únicamente si apareció una regla reusable nueva;
4. no agregar detalles específicos que no generalicen (datos de una corrida de QA, cantidades, usuarios de prueba);
5. una pantalla cerrada no se rediseña de nuevo salvo regresión demostrada o pedido explícito del usuario.
