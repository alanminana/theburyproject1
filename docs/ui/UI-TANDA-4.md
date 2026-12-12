# Cuarta tanda visual — Configuración general, Reportes y Usuarios (2026-12-12)

Base `32a4e458`. Rama `task/t4-coord`, **sin integrar**: sin push, PR ni CI. Este archivo es propio de la tanda para no
competir con la tercera tanda por `UI-REFACTOR-STATUS`, `UI-COMPONENT-REGISTRY` ni `UI-MODULAR-PLAN`; al integrar ambas,
volcar el texto de abajo y eliminarlo.

## Alcance

| Módulo | Pantallas | Estado |
|---|---|---|
| Configuración general | Datos de cliente, Rentabilidad, Prefijos, Envíos y armados, Recálculo de puntajes | Modernizadas |
| Contrato de crédito | `ConfiguracionContratoCredito` | **Diferida**: usa `Credito/_CreditoModuleStyles`, compartido con la tercera tanda |
| Reportes y valoración | Índice, Ventas, Márgenes, Comisiones, Morosidad, IVA, Movimientos valorizados, Valoración de stock | Modernizadas |
| Usuarios | Detalle, baja lógica y modales de alta, bloqueo y contraseña | Modernizadas; **REQUIERE AJUSTE** (foco de modales) |
| Listado de usuarios | `Shared/_SeguridadUsuariosTab` | No intervenido: Seguridad cerrada |

Solo frontend. Sin cambios de backend, permisos efectivos, cálculos, exportaciones, dependencias ni migraciones.

## Evaluación independiente a ciegas

26 parejas antes/después (orden A/B aleatorio, un evaluador, escala 0 a 10), sobre las capturas previas a las correcciones
finales: el diseño nuevo gana 24, 2 empates, el anterior 0.

| Módulo | Media antes → después | Parejas ganadas |
|---|---|---|
| Configuración general | 5,9 → 8,4 | 8 de 8 |
| Usuarios | 5,9 → 8,3 | 8 de 8 |
| Reportes y valoración | 6,1 → 7,9 | 8 de 10 (2 empates) |

Corregido a partir de ella: tablas de reportes con filas ocultas en un scroll interno, ganancia potencial negativa en verde
(Márgenes) y filtro «Estado venta» truncado (Comisiones). La revisión de Codex halló además el bloqueo del recálculo sin
recuperación ante un envío cortado (P2, corregido con prueba).

## Componentes propios (registro propuesto, estado `local`)

`configuracion-general.{css,js}` y `ConfiguracionCliente/_EncabezadoConfiguracion`; `reportes-ui.{css,js}` (`rep-*`),
`valoracion-stock.css` y `Reporte/_ReporteNav` (nivel debajo de `_ModuloTabs`: usar ese componente exigiría cambiar
`Helpers/NavegacionModulos.cs`).

## Requiere coordinación (no modificado)

1. `ConfiguracionPago/_ConfiguracionPagoTabs.cshtml`: en 390 las pestañas ocupan media pantalla. Propuesta, en
   `max-width: 640px`: `.cfgpago-tabs { flex-wrap: nowrap; overflow-x: auto; } .cfgpago-tab { flex: 0 0 auto; }`, y mover su
   `<style>` a un CSS. Lo consumen también ConfiguracionPago, ConfiguracionMoneda, CreditosDolares y Mora.
2. `wwwroot/css/layout.css`: las reglas globales `header` y `header>div:last-child` afectan a cualquier `<header>` de vista.
3. `wwwroot/js/seguridad-module.js` (`bindModalFrame`): los modales abren sin mover el foco ni retenerlo. Seguridad está
   cerrada: requiere autorización.
4. Recálculo: `data-prevent-double-submit` en el formulario de ejecutar implica cambiar la aserción de
   `glob03b-cotizacion-ml.spec.js`.

## Pendientes

- Sin validar: modo dólares en Reportes; Morosidad vacía; fallos o interrupción del recálculo; aviso de cotización en
  Envíos con dolarización activa; recorrido por teclado de Detalle y Baja de usuario; contraste de estados de error en
  modales; contraste en Reportes; lector de pantalla.
- Backend (solo documentado): confirmar la baja de un usuario ya inactivo sobrescribe fecha, autor y motivo; fechas de
  usuario sin convertir desde UTC; Prefijos y Envíos pierden lo escrito si el servidor rechaza; la tabla de Movimientos muestra
  nombres internos.
- `Usuarios/Details` consulta `IRolService.GetAllModulosAsync()` desde la vista para nombrar los permisos (una consulta más).

## Texto para `UI-REFACTOR-STATUS`

> Tanda 4 (2026-12-12): Configuración general (salvo Contrato de crédito), Reportes, Valoración de stock y Usuarios
> modernizados. Pendiente: foco de los modales de Usuarios (`seguridad-module.js`), modo dólares de Reportes y Contrato de
> crédito.
