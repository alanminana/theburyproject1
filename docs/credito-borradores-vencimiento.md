# Vencimiento de ventas a credito sin confirmar (H2-C2, CRE-UX-01)

## Problema

Entrar al paso Credito de Venta/Create crea una venta en `PendienteFinanciacion` con su credito en
`PendienteConfiguracion` (`VentaService.CrearCreditoPendienteParaVentaAsync`). Ese credito esta en
`CreditoDisponibleService.EstadosVigentes`, asi que reserva cupo del cliente. Lo mismo pasa cuando se elige el plan y no se
llega al contrato (venta `Presupuesto`, credito `Configurado`), y cuando la venta se cancela, se elimina o pasa a otra forma
de pago sin soltar su credito. Si nadie retoma la venta, el cupo del cliente queda reducido sin una operacion real.

## Causa raiz de que no venciera ninguna (CRE-UX-01)

1. **Guardia de apertura de caja.** La version anterior exigia `AperturaCajaId == null`. `VentaService.CreateAsync` asigna a
   toda venta nueva la apertura de caja abierta del usuario, incluido el borrador, asi que esa guardia dejaba afuera
   practicamente todos los borradores reales. Las pruebas anteriores sembraban ventas sin apertura y no lo veian. La guardia
   se quito: lo que importa es el movimiento de caja real (anticipo, cobro), que sigue excluyendo. La prueba
   `Vencimiento_VentaCreadaConLaCajaAbierta_VenceYLiberaElCupo` crea la venta por el camino real y falla si la guardia vuelve.
2. **Poblacion corta.** Solo entraba el borrador sin plan; el plan elegido sin contrato no vencia nunca.
3. **Creditos en dolares invisibles.** El filtro `SoloPesosFijos` los ocultaba al job.
4. **Eliminar no liberaba.** `VentaService.DeleteAsync` borraba la venta y dejaba su credito reservando cupo.

## Solucion

Un job diario (`BorradorCreditoVencimientoBackgroundService`: espera inicial, una ejecucion por fecha comercial) llama a
`BorradorCreditoVencimientoService.VencerBorradoresAsync`. La regla es una sola, `VencimientoCreditoRegla` (en
`BorradorCreditoVencimientoService.cs`): la usan la simulacion de la pantalla, el prefiltro de la corrida y la
re-verificacion con los locks tomados. Cada candidato se vence con `IVentaService.VencerCreditoSinActividadAsync`:

- **Venta a credito vigente** (borrador sin plan o plan elegido sin contrato): se cancela **con la misma cancelacion que la
  baja manual** (`CancelarVentaCoreAsync`): lock Credito -> Venta, mismas guardias (devoluciones, anticipo cobrado, pagos
  aplicados), misma liberacion de cupo (credito `Cancelado`, `SaldoPendiente = 0`), mismo cierre de la autorizacion
  pendiente. El `UPDATE` que toma el lock de la venta solo prospera si sigue en `PendienteFinanciacion` o `Presupuesto` y si
  su ultima actividad (la propia y la de su autorizacion) sigue siendo vieja: una edicion simultanea lo descarta.
- **Credito que ya no usa ninguna venta vigente** (la venta se cancelo, paso a otra forma de pago o se elimino): con la venta
  en la base, lock Credito -> Venta, `LiberarCreditoSinConfirmarAsync` (la liberacion del cambio de medio, #431) y cierre de
  su autorizacion pendiente. Con la venta eliminada, solo el credito bajo su lock (`PrepararCancelacionCreditoAsync` +
  `CancelarCreditoAsociadoAVenta`) y evento `LiberarCredito`.

Los creditos en dolares pasan por la misma compuerta «anular» que la baja manual (`CompuertaCreditosDolarizados`); la
entrada de `LectoresDeDeudaEnDolares` quedo `Adaptado`.

## Que vence (con el plazo cumplido)

- Venta `PendienteFinanciacion` a credito con su credito `PendienteConfiguracion` y sin plan (`BorradorSinPlan`).
- Venta `Presupuesto` a credito con su credito `Configurado` y sin contrato (`PlanSinContrato`).
- Credito `Solicitado`, `PendienteConfiguracion` o `Configurado`, no borrado, que reserva cupo en su moneda, cuya venta esta
  cancelada (`VentaCancelada`), eliminada (`VentaEliminada`) o paso a otra forma de pago (`VentaConOtroMedio`), sin otra
  venta vigente que lo use.

## Que no vence nunca

Cuotas generadas, anticipo cobrado (movimiento `AnticipoCredito` del credito o de su venta), movimientos de caja de la venta
(pesos o dolares), factura, devolucion, venta confirmada, facturada o entregada, credito ya confirmado. Las ventas sin
credito no entran. Se consultan tambien los registros dados de baja.

## Que se revisa a mano (no vence sola)

Credito que nunca tuvo venta (`SIN_VENTA`), usado por mas de una venta vigente (`VARIAS_VENTAS`), venta con contrato o
pagare generado (`CONTRATO`) o con un contrato dado de baja (`CONTRATO_SIN_EFECTO`), y cualquier otra combinacion de pasos
(`ESTADO`, por ejemplo una venta en `PendienteRequisitos`).

## Ultima actividad

La mas reciente entre la venta (`UpdatedAt ?? CreatedAt`), su credito y las fechas de pedido y resolucion de su
autorizacion. Si la venta ya no es la venta a credito vigente, cuenta solo la del credito. Vence cuando
`ahora - actividad >= plazo` (el limite exacto vence).

## Concurrencia, idempotencia y reintentos

- Un credito ya liberado sale de la poblacion: una segunda corrida (u otra instancia) lo omite.
- Lo que una operacion real gano entre la lectura y el lock (configurar, confirmar, cobrar el anticipo, editar) hace que la
  corrida lo omita con motivo.
- Una exclusion esperada (una guardia de negocio) es «omitida con motivo»: no fuerza reintento horario, se vuelve a evaluar
  al dia siguiente. Un error tecnico (conexion, interbloqueo, otra operacion al mismo tiempo) se reintenta en la proxima
  revision.
- `VencimientoCreditosSqlServerTests` lo prueba contra SQL Server real (RCSI 0 y 1), en tres ordenes: corrida contra
  corrida, contra configurar el plan, contra confirmar con anticipo y contra la edicion de la venta.

## Auditoria

En la misma transaccion: `CancelarVenta` o `LiberarCredito` (como la baja manual) mas `VencimientoSinActividad` por cada
vencimiento (caso, credito, venta, plazo, ultima actividad, dias, cupo liberado, si cerro una autorizacion). Un evento
`VencimientoSinActividadCorrida` por corrida con candidatos (vencidos, omitidos, con error). Cambiar el plazo deja
`PlazoVencimientoCreditoSinConfirmar`.

## Lo que ve el usuario

- La venta vencida dice «Venció sin actividad (N días)» en su detalle y en el listado; el motivo de cancelacion lo explica.
- El detalle de un credito cancelado muestra su observacion y la fecha de cancelacion.
- Eliminar una venta con el plan sin confirmar libera su credito y su autorizacion pendiente. Si el credito ya esta
  confirmado o tiene anticipo o pagos, la eliminacion se rechaza sin tocar nada.

## Pantalla

Configuración > Créditos y mora > **Ventas a crédito sin confirmar** (`/VencimientoCreditos`).

- Plazo en dias sin movimiento: vacio o 0 desactiva; de 1 a 90. Guardarlo exige `configuracion.update` (POST con
  antiforgery, auditado); sin ese permiso se ve en solo lectura.
- Muestra si el vencimiento automatico esta encendido en la instalacion (solo lectura: el interruptor no se cambia desde la
  pantalla).
- «Qué pasaría hoy»: simulacion de solo lectura (`configuracion.view`) con el plazo guardado: contadores y una fila por
  credito sin confirmar con su venta, el ultimo movimiento, el cupo que liberaria, la autorizacion que cerraria y el porque.
  No hay boton para aplicar.

## Script de simulacion

`scripts/sql/creditos-vencimiento-simulacion.sql`: el mismo criterio en SQL, de solo lectura (registrado en
`DiagnosticosSqlSoloLecturaContractTests`). Plazo en `@Dias` (7 por defecto). `VencimientoCreditosSqlServerTests` [CRE-05]
comprueba que da la misma lista que la simulacion del servicio y que ninguno escribe.

## Configuracion

`ConfiguracionCredito.DiasVencimientoBorradorCredito` (columna nullable en `ConfiguracionesCredito`).

- Valor por defecto **7 dias** (`ConfiguracionCredito.DiasVencimientoBorradorCreditoPorDefecto`). Sin fila de configuracion
  rige ese valor.
- `null` o menor que 1 desactiva el vencimiento.
- Se edita en la pantalla de arriba. `UpdateConfiguracionAsync` no lo pisa.

## Interruptor de arranque (Hito 11, Etapa D)

El job **no corre salvo que se habilite**: `BorradoresCredito:VencimientoAutomaticoHabilitado` (appsettings, variable de
entorno `BorradoresCredito__VencimientoAutomaticoHabilitado`) vale `false` por defecto. Con `false` el servicio se registra,
loguea que esta deshabilitado y termina sin consultar la base. Habilitarlo es una decision del propietario.

Que cancelaria la primera corrida sobre una base no se fija en este documento: lo muestra la simulacion de la pantalla, o el
script, corridos sobre esa base. Versiones anteriores nombraban ventas puntuales de una copia local (y no coincidian entre si);
no valen como dato.
