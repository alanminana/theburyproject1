# Dólares por permisos de módulo, cotizaciones y caja por moneda (2026-12-19)

Fuente única de la tanda `task/dolar-permisos-integral` (L1–L8). Decisiones del propietario: D-1 a D-6 aprobadas el 2026-12-19;
se mantienen todas las restricciones fiscales, contables y legales pendientes (C-00, C-12, C-13/VP-05, C-13/VP-06, cuenta corriente,
cheques y NC en USD, C-06, C-09) y **no se modifica ninguna fórmula monetaria** (IVA, descuentos, recargos, redondeos, conversiones).
Todo equivalente en dólares nuevo es de **presentación**: lo calcula el servidor con los helpers existentes y nunca se guarda.

## 1. Qué cambió

- **Sin autorización general de la instalación (A10).** Se retiraron la página `/Configuracion/CreditosDolares`, la palabra `AUTORIZAR`,
  `ICompuertaDolarizacion`, `ReglaInstalacionDolares` y la autorización/revocación. Las operaciones en dólares dependen de los permisos de cada
  módulo, en el servidor y en la interfaz (no se ofrece lo que el servidor rechazaría). `ICriteriosDolares` conserva solo el laboratorio y los
  criterios pendientes (`CriteriosPendientesDolares`, sin cambios).
- **Dos permisos nuevos** (seeder, D-1: solo SuperAdmin; se delegan desde Seguridad > Roles): `caja.dolares` (operar dólares billete) y
  `ventas.pactardolares` (pactar una venta o un presupuesto en dólares).
- **Créditos en dólares dentro de Crédito personal**: sección «Créditos en dólares» de `ConfiguracionPago/CreditoPersonal` (habilitación global
  con motivo, «admite dólares» por plan, tasa, gastos y financiación, historial). Acciones `ConfiguracionPago/CreditosDolares{Global,Plan,Condiciones}`
  con `configuracion.update` (D-2). Motivo y auditoría se conservan.
- **Cotizaciones en el encabezado** (D-4, todo usuario autenticado): oficial (la efectiva; «manual» si corresponde) y blue «informativo», compra
  y venta, fecha y hora comerciales e indicador de desactualizada; «Sin cotización» si falta. Lee de la base con `IMemoryCache` de 60 s
  (clave `moneda:cotizaciones-encabezado`) que invalida cada escritura de `DolarCotizacionService`: **nunca** consulta a los proveedores por pantalla.
  El blue no entra en ninguna operación.
- **Equivalentes en dólares** (D-5: oficial comprador efectivo; con catálogo dolarizado, la cotización aplicada): columna «Equivalente US$» del
  catálogo (también con filtro por categoría; desde el 2026-12-20 también «Precio base US$» y, con `productos.update`, «Costo US$» como
  columnas que se agregan desde «Columnas»; sin costo registrado no hay equivalente; con «Ver en USD» cada importe en dólares va antes que su
  par en pesos), línea `≈ US$` en Listas de precio y Fijar precio, líneas, resumen y revisión de Nueva Venta,
  total y cuota por plan del cotizador. El modal de edición de producto **no** lo muestra: es un formulario de carga de precio y un equivalente
  del precio anterior confundiría.
- **Tres monedas en la venta**: moneda de la venta (comercial: pesos o dólares pactada), cobro (se elige al confirmar: pesos, dólares billete o
  una combinación; dólares solo con `caja.dolares`) y visualización (equivalentes informativos). Sin `ventas.pactardolares` no se ofrece la
  opción de pactar; el criterio VP-05 sigue cerrando fuera del laboratorio.
- **Caja por moneda**: ver §5.

## 2. Mapa de permisos (servidor e interfaz; sin rutas alternativas)

| Módulo | Acción | Permiso |
|---|---|---|
| Moneda | Ver configuración y cotizaciones | `moneda.view` |
| Moneda | Actualizar / carga manual | `moneda.updaterate` |
| Moneda | Fuente, vigencia, tope del vuelto en dólares | `moneda.configure` |
| Precios | Activar / revertir dolarización; aplicar cotización a precios | `moneda.activate`, `moneda.revalue` (sin el rol SuperAdmin adicional, D-2) |
| Precios | Editar referencias en dólares | `precios.apply` |
| Catálogo y listas | Ver equivalentes | el permiso de consulta del módulo |
| Encabezado | Ver cotizaciones | autenticado |
| Ventas | Ver equivalentes | `ventas.view` / `cotizaciones.view` |
| Ventas | Pactar venta o presupuesto en dólares | **`ventas.pactardolares`** + VP-05 (cerrado fuera del laboratorio) |
| Caja | Fondo, recepción, cobro USD/mixto, movimientos, traslados, declarar | **`caja.dolares`** + el permiso de caja (`open` / `movements`) |
| Caja | Descartar un cobro en dólares pendiente | `caja.movements` + padrón (sin `caja.dolares`: quien cierra siempre puede resolverlo) |
| Caja | Arqueo en dólares al cerrar | `caja.close` (nunca depende de `caja.dolares`) |
| Créditos | Habilitación global y por plan, tasa y gastos | `configuracion.update` (D-2) |
| Créditos | Otorgar crédito en dólares | `creditos.otorgardolarizado` + habilitación + C-12 + cotización |
| Créditos | Cancelar una venta o un crédito en dólares | operación `OperacionCreditoDolares.Anular`: no depende de C-12, habilitación ni cotización (C-11) |
| Cobranzas | Cobrar cuota de crédito en dólares en pesos | `cobranzas.payinstallment` (lo otorgado nunca se corta) |
| Cobranzas | Cobrar cuota en billetes | `cobranzas.payinstallment` + `caja.dolares` |
| Devoluciones | Reembolso en la moneda pagada | `devoluciones.complete` (sin `caja.dolares`) |
| Reportes | Diferencias de cambio | `reportes.view` / `export` + VP-06 (cerrado) |
| Configuración | Punitorio en dólares | `configuracion.managepunitorio` |

C-01 (autorizar una cotización vencida en un cobro) **sigue** atado al rol SuperAdmin: es una autorización por operación, no un permiso de módulo.
Circuito Vendedor → Cajero → Gerente sin cambios: `ventas.pactardolares` se exige al elegir o cambiar la moneda, no al confirmar.
Editar una venta que ya estaba pactada en dólares no lo vuelve a exigir: el guardado, el selector de moneda y la vista previa siguen la misma regla.
La preferencia de visualización en dólares solo sugiere pactar una venta nueva en dólares cuando el usuario puede hacerlo (permiso + VP-05).

## 3. Asignación por defecto y control previo al despliegue

Los permisos se asignan por rol (no por usuario). Reutilizar permisos existentes amplía su efecto: `moneda.activate`, `moneda.revalue`,
`configuracion.update`, `configuracion.managepunitorio` y `moneda.configure`. Antes de desplegar, el operador corre
`scripts/sql/permisos-dolares-preflight.sql` (solo lectura; `sqlcmd -I`, `BaseEsperada` obligatoria): lista los roles distintos de SuperAdmin
con esos permisos. Si lista filas (código de salida 1), el propietario decide antes del despliegue si esos roles los conservan; el script no cambia nada.

Resultado local del 2026-12-19: `TheBuryProjectDb` → GO; copia QA → REVISAR (el rol Administrador tiene `configuracion.managepunitorio`
asignado en esa base; el seeder actual no se lo da). La base del servidor no se consultó desde este equipo. 2026-12-20, antes de
actualizar la previsualización de aceptación: `TheBuryAceptacion_Preview` → GO.

## 4. Compatibilidad, respaldo y rollback

- **Sin migración** (D-3): las cuatro columnas `ConfiguracionMoneda.InstalacionDolares*` quedan como historial (el código no las lee ni las escribe);
  `dotnet ef migrations has-pending-model-changes` limpio. Los respaldos de antes y de después restauran en cualquiera de las dos imágenes.
- **Rollback**: una imagen anterior vería la instalación como no autorizada y cerraría la caja en dólares (un cobro pendiente no podría
  resolverse). La etiqueta `com.theburyproject.dolares.soporte` pasa a `"2"` y `scripts/deploy/lib.sh` exige soporte ≥ 2 para volver atrás cuando
  la base tiene operaciones en dólares (exit 9, sin bandera para saltearlo). Sin operaciones en dólares el rollback no cambia.
  Prueba: `bash scripts/deploy/test-rollback-dolares.sh`. Ver `docs/deploy-rollback.md` §18.1.

## 5. Caja en dólares: cierre por moneda

- Tolerancias por moneda (D-6): `CajaConstants.TOLERANCIA_DIFERENCIA` (pesos) y `TOLERANCIA_DIFERENCIA_DOLARES` (dólares), ambas en 0,01
  (el propietario las mantuvo el 2026-12-20).
- Desde el 2026-12-20 también el cierre exacto pide confirmar el cierre irreversible (con lo contado en cada moneda), y Cerrar caja ofrece
  «Contar por denominación» plegado bajo el efectivo: la calculadora compartida con el detalle de la caja; «Usar como efectivo contado»
  copia el total. No se envía ni se guarda: vale el importe que queda en el campo.
- Sin dólares esperados, contar billetes (> 0) es un **sobrante** que hay que justificar (esperado 0); contado 0 o vacío no arquea dólares.
- Con dólares esperados, el contado es obligatorio; contado 0 es un faltante total.
- El servidor informa a la vez todos los errores (efectivo, dólares contados, justificación en pesos, justificación en dólares), cada uno pegado a
  su campo; las justificaciones siguen el mismo criterio (sin espacios sobrantes y solo con diferencia).
- Notificación «Cierre de Caja con Diferencia», log y auditoría consideran la diferencia en dólares. Historial, detalle del cierre y el
  componente de dólares clasifican con las tolerancias; la apertura menciona la diferencia en dólares del último cierre.
- Cerrar caja rediseñado: KPIs por moneda, tarjetas de arqueo pesos | dólares, declaración opcional de dólares encontrados, barra de acción fija
  con el aviso de cierre irreversible, confirmación con ambas diferencias. A 360/390 px el botón queda a la vista sin desplazar (antes, 241–323 px
  debajo) y la pantalla es 8–32 % más corta según el ancho (`QA-AUDITORIA/dolar-permisos-20261219/capturas/medidas-caja-cerrar.json`).
- SQL Server real (RCSI 0 y 1): `USD-REC-04` (cierre con un movimiento manual en dólares en vuelo: espera e incorpora) y `USD-REC-05` (sobrante con
  esperado 0 contra `CK_CierresCaja_ArqueoDolares`).

## 6. Lo que sigue cerrado (sin cambios)

C-12 (créditos en dólares fuera del laboratorio), VP-05 (venta pactada en dólares), VP-06 (diferencias de cambio), cuenta corriente, cheques y NC en
dólares, C-06, C-09. Los textos de C-12 no cambian. Ninguna fórmula monetaria cambió: las suites de dólares existentes pasan sin cambiar valores esperados.

## 7. Pendientes y riesgos

- Sin la autorización general, al desplegar queda disponible la visualización en dólares y lo que cada rol tenga asignado: correr el preflight (§3).
- Un cierre con un cobro en dólares pendiente lo **declara o recibe** quien tenga `caja.dolares` (por defecto SuperAdmin); **descartarlo** no lo exige.
- QA del pacto en dólares (VP-05) y de créditos en dólares (C-12): hecha el 2026-12-20 en una copia descartable del laboratorio
  (`TheBuryDolar_f5`, restaurada después). Pasan el catálogo dolarizado, la venta y el presupuesto pactados en dólares (cobro en billetes y
  mixto), los rechazos sin `ventas.pactardolares` o sin `caja.dolares` (también por POST manipulado, sin efectos), la configuración de
  créditos en dólares con y sin `configuracion.update` y el otorgamiento. Fuera del laboratorio VP-05 y C-12 siguen cerrados.
  Los dos defectos preexistentes que registró (iguales en `main` 2765edd1) se corrigieron el 2026-12-20 (`task/usd-confirmacion-fiscal`):
  la Confirmación de una venta en dólares de cobro inmediato ya no ofrece «Confirmar sin facturar» (VP-05 exige confirmar y facturar en el
  mismo paso; sin `ventas.invoice` se muestra un bloqueo), y la ayuda del cobro dice que la venta está pactada en dólares y se factura su
  equivalente en pesos. Sin cambios de fórmulas ni de reglas del servidor.
- Una venta pactada en dólares solo recibe dólares billete al confirmarse (Fase 4.9). Desde el 2026-12-20, si se cobró en pesos o mixto,
  Details no ofrece «Recibir dólares billete», Declarar rechaza el pendiente con el mismo mensaje que Recibir y Recibir muestra la regla en
  lugar del formulario. Antes se podía declarar un pendiente que bloqueaba el cierre y que no se podía recibir.
- Decisiones del propietario del 2026-12-20: se conservan los dos caminos del paso Cotizar, la tolerancia de 0,01 en cada moneda y la
  asignación por defecto (D-1); se implementaron la franja del paso Cotizar sin superposición, la estética del ERP en el Cotizador,
  «Contar por denominación» dentro de Cerrar caja y la confirmación del cierre exacto (§5).

### Revisión independiente de seguridad, permisos e integridad monetaria (2026-12-19)

Sin hallazgos críticos ni altos: ninguna operación en dólares se saltea el permiso en el servidor, ninguna fórmula monetaria cambió y los
equivalentes no se guardan. Se corrigieron (commit «Revisión de la tanda: pacto en dólares coherente entre interfaz y servidor»):

| Severidad | Hallazgo | Corrección |
|---|---|---|
| Media | Venta/Create sugería USD por la preferencia de visualización aunque el servidor lo rechazara al guardar | Solo con `ventas.pactardolares` y VP-05 |
| Baja | Presupuesto en USD sin VP-05 (al revés de este mapa) | El cálculo y la vista exigen VP-05; sin el servicio de criterios falla cerrado |
| Baja | Editar una venta ya en USD sin el permiso: la interfaz y la vista previa no coincidían con el guardado | Misma regla en los tres |
| Baja | La prueba HTTP de Descartar respondía 400 por antiforgery sin llegar a la acción | Token de una página real; afirma la redirección |
| Baja | «Anular» aceptaba reescribir un crédito o una cuota ya cancelados | Solo la transición a cancelado |

No se agregó el control «los saldos no aumentan al anular»: el recálculo del saldo en dólares de `CancelarCreditoAsync` podría rechazar una
cancelación legítima por redondeo; los llamadores actuales ya rechazan estados terminales.

Revisión final de Codex (N2, `xhigh`, sobre el diff consolidado; sin escrituras: el hash del worktree no cambió). Dos hallazgos P2,
confirmados y corregidos con pruebas que fallan sin la corrección:

| Severidad | Hallazgo | Corrección |
|---|---|---|
| P2 | Cerrar caja: en coma flotante, un centavo de diferencia (99,99 contra 100) superaba la tolerancia y el script pedía justificar y confirmar un cierre que el servidor acepta | La diferencia se calcula en centavos en las dos monedas (`caja-cerrar.js`); `e2e-js/caja-cerrar-centavos.spec.js` |
| P2 | Un descarte rechazado (motivo corto con espacios) volvía a Recibir, que exige `caja.dolares`: quien no lo tiene terminaba en acceso denegado con el pendiente bloqueando el cierre | Sin `caja.dolares` vuelve al detalle de la caja; prueba HTTP `DescartarRechazado_SinCajaDolares_VuelveALaCaja_NoARecibir` |
