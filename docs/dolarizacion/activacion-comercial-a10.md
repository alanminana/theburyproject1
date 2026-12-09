# A10 — Preparación técnica de la activación comercial de la dolarización

**Estado: preparada y DESACTIVADA.** Esta rama no activa nada, no toca producción ni la notebook y no resuelve ningún criterio fiscal, contable ni legal.
Parte de [activacion-comercial-pendientes-tecnicos.md](activacion-comercial-pendientes-tecnicos.md) (T1 a T7).

## 1. Qué cambió

| # | Pendiente | Qué se hizo |
|---|---|---|
| T1 | Autorizar una instalación | `ConfiguracionMoneda.InstalacionDolaresAutorizada` (4 columnas, migración aditiva `Moneda_A10_AutorizacionInstalacionDolares`). Nace en **false**. Solo la cambia `InstalacionDolares` (rol SuperAdmin verificado en el servidor, motivo de 5 a 300 caracteres, declaración de aprobaciones, palabra de confirmación en la pantalla) y cada cambio queda en la auditoría de seguridad. `CreditosDolaresSaveGuard` rechaza cualquier otro camino que escriba esos campos |
| T2 | Una sola regla | `IInstalacionDolares` + `ReglaInstalacionDolares` reemplazan a `CompuertaSoloLaboratorio`, al `EsLaboratorioFase4` de la compuerta de créditos y a `ILaboratorioDolares`. Ningún servicio, controlador ni vista consulta el laboratorio por su cuenta (lo verifica una prueba de arquitectura) |
| T3 | Pruebas | Actualizadas las que exigían la compuerta cerrada y agregadas las de A10 (ver §6) |
| T4 | Mensajes y pantalla | La compuerta ya no habla de una «integración pendiente»: dice que la instalación no está autorizada y quién puede autorizarla. Sección nueva en Configuración → Créditos en dólares |
| T5 | Rollback | `rollback.sh` rechaza (exit 9) volver a una imagen que no declara soporte de dólares si la base ya tiene operaciones en dólares. Ver §4 |
| T6 | Verificación | Pruebas focalizadas (§6) y revisión N2 con Codex (§7) |
| T7 | Criterios pendientes | Registro `CriteriosPendientesDolares`: todo nace sin resolver y sigue cerrado fuera del laboratorio **aunque la instalación esté autorizada** (§3) |

## 2. La regla de la instalación

| Estado | Operar en dólares (precios, caja, traslados, visualización) | Otorgar crédito / pactar venta | Cobrar un crédito en dólares ya otorgado |
|---|---|---|---|
| Laboratorio (Development + base de laboratorio de LocalDB) | abre | abre | abre |
| Instalación **nunca autorizada** (todo lo demás, producción incluida) | cerrado | cerrado | cerrado |
| **Autorizada** por un SuperAdmin | abre | abre (sujeto a §3, a la habilitación global y por plan y al permiso `creditos.otorgardolarizado`) | abre |
| **Revocada** (estuvo autorizada) | cerrado | cerrado | **abre**: cobrar lo ya otorgado nunca se corta |

- El entorno (`ASPNETCORE_ENVIRONMENT`), variables de configuración y permisos **no abren nada**. Solo la fila de `ConfiguracionesMoneda`.
- Si la base no responde o no hay fila, la compuerta **falla cerrada**.
- La revocación no es retroactiva para una operación que ya pasó la compuerta y está guardando (milisegundos); la auditoría tiene la hora exacta de cada cambio.
- Dos SuperAdmin cambiando a la vez: la fila tiene `RowVersion`; el segundo recibe un aviso y reintenta con el estado real.
- Revertir la dolarización de precios no pasa por la compuerta (siempre se puede volver a pesos).

## 3. Qué NO abre la autorización (T7)

Todas siguen cerradas fuera del laboratorio hasta que una PR cambie `Resuelto = true` en `CriteriosPendientesDolares` **citando la decisión**. Esa PR debe además cambiar la prueba `Criterios_TodosNacenSinResolver_YCierranFueraDelLaboratorio`, que está para que no pase desapercibido.

| Criterio | Decide | Qué queda cerrado | Dónde |
|---|---|---|---|
| C-12 contratos y pagarés en dólares | asesor legal | **Otorgar, configurar y simular créditos en dólares** (sin cláusulas aprobadas no hay contrato; antes solo se confirmaba sin contrato en el laboratorio). Vista previa de prueba del contrato y de documentos | `CompuertaCreditosDolarizados` (Otorgar), `ContratoVentaCreditoController`, `CreditoController.DocumentoPruebaDolares`, `DocumentoConfiguracionService` |
| C-13 / VP-05 factura de ventas en dólares | contador | **Ventas pactadas en dólares** (vista previa, pacto, confirmar y facturar) | `VentaService` |
| C-13 / VP-06 diferencia de cambio | contador | Reporte, CSV y vinculación de comprobantes de diferencias de cambio | `DiferenciasCambioController`, `Reporte/Index_tw` |

Ya bloqueadas por código aparte, que A10 no toca:

- Devoluciones y notas de crédito de ventas en dólares (VP-07): `DevolucionService`.
- Pagos mixtos, cuenta corriente, cheques y notas de crédito en una venta en dólares: `PactoVentaUsd.MotivoMedioNoPermitido`.
- Acuerdos de pago y refinanciaciones de créditos en dólares (C-09): `MoraService`.

**Consecuencia práctica:** con la instalación autorizada y todos los criterios sin resolver, un entorno real solo puede dolarizar precios y costos, operar la caja en dólares billete y configurar planes y punitorios. Otorgar créditos y vender en dólares siguen cerrados.

## 4. Rollback (T5)

`scripts/deploy/rollback.sh` consulta la base (solo lectura, `scripts/sql/dolarizacion-detectar-operaciones.sql`: precios dolarizados, conversiones, créditos, cobros, ventas, presupuestos, movimientos de caja y traslados en dólares) y la etiqueta de la imagen destino `com.theburyproject.dolares.soporte` (la agrega el `Dockerfile`).

- Base con registros en dólares + imagen sin la etiqueta → **rechaza** (exit 9). `--confirm-compatible` no lo saltea y no existe otra bandera.
- No poder consultar la base también rechaza, salvo que la imagen declare soporte.
- La consulta corre con el lock tomado y la app detenida, antes de sustituir la imagen; si rechaza, se vuelve a levantar la app actual (hallazgo alto de la revisión de Codex).
- Base sin operaciones en dólares → no cambia nada: la sola autorización de la instalación no bloquea un rollback.
- Las imágenes anteriores a A10 no tienen la etiqueta: **no se puede volver a ellas una vez que existan operaciones en dólares**. Es lo buscado; la salida es corregir hacia adelante o restaurar un respaldo anterior a la primera operación (ver [deploy-rollback.md](../deploy-rollback.md) §18).

## 5. Procedimiento de autorización (cuando existan las aprobaciones)

No se ejecuta en esta entrega. Orden (el procedimiento completo está en [fase-6-procedimiento-produccion.md](fase-6-procedimiento-produccion.md)):

1. Aprobaciones por escrito del propietario, el contador y el asesor legal que correspondan (§8). La pantalla pide declararlo.
2. Respaldo completo y restauración probada (O8 del documento de pendientes).
3. Aplicar la migración con `Database:AllowDolarizacionFase4=true`: esta migración está bajo la misma guarda de DDL que las de la fase 4 y **no corre sola** sobre una base con datos.
4. Configuración → Créditos en dólares → «Autorizar esta instalación»: motivo, declaración y la palabra `AUTORIZAR`.
5. Recién después, el resto de las capas: habilitación global y por plan, permisos, cotización vigente, activación de precios.

Para cerrar: «Revocar la autorización». Lo ya otorgado se sigue cobrando.

## 6. Evidencia

Ver el resumen de la PR (resultados reales de cada corrida). Cobertura nueva:

- `InstalacionDolaresTests`: regla por estado y capacidad; cerrada por defecto; el entorno no abre nada; solo SuperAdmin; motivo y declaración obligatorios; auditoría; idempotencia; revocar conserva la primera autorización y deja cobrar; el guardado directo de los campos se rechaza; falla cerrada si no hay fila o base; criterios pendientes cerrados aun autorizada; C-12 en la compuerta de créditos.
- `DolarizacionHttpTests.Instalacion`: pantalla, permisos, confirmación, ciclo autorizar/revocar por HTTP.
- `CreditosDolarizadosArquitecturaTests`: solo el servicio escribe la autorización; nadie consulta el laboratorio por su cuenta.
- `scripts/deploy/test-rollback-dolares.sh`: decisión de la guarda, lectura de la etiqueta, orden en `rollback.sh`, SQL de solo lectura (sin Docker ni base).
- SQL de detección verificado contra LocalDB: base de laboratorio con dólares → `TOTAL|14`; base anterior a la dolarización → `TOTAL|0`.

## 7. Revisión N2

Revisión independiente con Codex (solo lectura) sobre el diff completo; hallazgos y disposición en la descripción de la PR.

## 8. Decisiones que siguen abiertas (no son técnicas)

| Quién | Qué | Efecto en el código cuando se resuelva |
|---|---|---|
| **Propietario** | Autorizar la activación en cada instalación (el acto en sí); confirmar fuente, vigencia (96 h), variación máxima (15 %) y vuelto máximo (US$ 100); quién tiene los permisos `moneda.*` y `creditos.otorgardolarizado`; fecha y ventana de activación | Ninguno: es un acto de configuración auditado |
| **Asesor legal** | C-00 viabilidad legal de comercializar en dólares; C-12 cláusulas de contrato y pagaré; forma de la aceptación del cliente; tasa y cláusula del punitorio en dólares (C-07); cancelación anticipada y derechos del consumidor (C-06); acuerdos y refinanciaciones (C-09) | C-12 resuelto → `ContratosYPagares.Resuelto = true` y las plantillas definitivas |
| **Contador** | C-13 / VP-06 tratamiento fiscal y contable de la diferencia de cambio (notas, IVA, asientos); VP-05 cotización y mención fiscal de la factura de una venta en dólares; VP-07 devoluciones y notas de crédito en dólares; pagos mixtos, cuenta corriente y cheques en dólares | VP-05 → `FacturacionDeVentasEnDolares`; C-13 → `DiferenciaDeCambio`; VP-07 y medios de pago requieren además código nuevo (hoy bloqueados por código) |

## 9. Límites y bloqueos reales

- No se probó en la notebook ni en producción (fuera de alcance). La medición con el catálogo real (O7) y la salida HTTPS a los proveedores (O1) siguen pendientes de la notebook.
- `rollback.sh` se probó con dobles de `docker` y `dc` y con una imagen real etiquetada de forma temporal; **no** se ejecutó un rollback completo contra un stack Docker.
- Las pruebas SQL Server de concurrencia de dolarización requieren LocalDB de laboratorio; ver el resumen de la PR para lo que corrió y lo que quedó omitido.
- Las bases de laboratorio existentes no tienen las columnas nuevas hasta aplicar la migración (con la guarda de la fase 4).

## 10. Revisión adversarial (Codex, N2) y su disposición

- **[alto] Carrera en el rollback** (la guarda consultaba antes de detener los escritores): **corregido**. `rollback.sh` toma el lock, detiene la app, consulta, y recién entonces sustituye la imagen; si rechaza restaura la app actual. `test-rollback-dolares.sh` verifica el orden y la restauración.
- **[medio] Cobro de cuotas en billete tras revocar**: **corregido**. `ICompuertaDolarizacion.MotivoDeBloqueoCobroCredito` y `ICajaDolaresService.MotivoNoDisponibleParaCobroCredito` usan la capacidad `CobrarCredito`: cobrar cuotas de créditos ya otorgados (billete incluido: recibir, declarar, descartar) sigue abierto tras una revocación; operar, otorgar y vender en dólares quedan cerrados.
- Inventario versionado de acciones mutantes regenerado con `AutorizarInstalacion` y `RevocarInstalacion`.
- No se hizo la consulta de plan previa a Codex; sí la revisión adversarial final.
- Suite completa tras las correcciones: 10078 superados, 0 con error, 307 omitidos (incluye las pruebas de concurrencia SQL Server, que no corren sin base dedicada).
