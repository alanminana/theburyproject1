# A10 — Preparación técnica de la activación comercial de la dolarización

> **Reemplazado el 2026-12-19** por [permisos-y-configuracion.md](permisos-y-configuracion.md): la autorización general de la instalación, su página
> (`/Configuracion/CreditosDolares`) y la palabra `AUTORIZAR` se retiraron; las operaciones en dólares dependen de los permisos de cada módulo
> (`caja.dolares`, `ventas.pactardolares` y permisos existentes). Las columnas `InstalacionDolares*` quedan como historial, sin migración. Los
> criterios pendientes (§3) siguen igual. Este documento queda como registro de A10.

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

### 3.1 Antes de resolver C-12 en código

Mientras C-12 esté pendiente, el contrato en dólares no se emite y por eso el código no lo exige. Si solo se cambiara el indicador, se podrían
otorgar créditos en dólares **sin contrato ni pagaré** y devolver la venta con la deuda viva. Antes hay que:

1. Emitir el contrato y el pagaré en dólares (`ContratoVentaCreditoService`, `DocumentoService`, `DocumentoContextoBuilder`).
2. Volver a exigirlo al confirmar y al facturar (`VentaService`: `ConfirmarVentaCreditoAsync` y `ValidarContratoCreditoPersonalGeneradoAsync`; `VentaController.Confirmar`).
3. Hacer que la devolución vea los créditos en dólares vigentes (`DevolucionService.ValidarCreditoNoVigenteAsync`).

`GuardaAperturaCreditosDolaresTests` falla si el indicador cambia con alguno de esos puntos sin resolver.

**Etapa 2 (2026-12-16):** los tres puntos están programados. El contrato y el pagaré en dólares se emiten por el motor documental y la confirmación
exige los dos vigentes; la devolución ve el crédito en dólares vigente. Lo que falta para resolver C-12 son los textos definitivos del asesor legal:
hasta entonces se imprimen con la leyenda provisoria y solo en el laboratorio. Ver [etapa-2.md](etapa-2.md).

### 3.2 Bloqueos por código aparte

Ya bloqueadas por código aparte, que A10 no toca:

- Cuenta corriente, cheques y notas de crédito como medio de pago de una venta en dólares: `PactoVentaUsd.MotivoMedioNoPermitido`.
- Acuerdos de pago y refinanciaciones de créditos en dólares (C-09): `MoraService`.

Desde la etapa 2 (decisiones 4 y 5 del propietario, 2026-12-14) ya no están bloqueados los pagos mixtos (pesos y dólares billete) ni las
devoluciones de ventas en dólares (VP-07): se devuelven en la moneda pagada y la nota de crédito queda en pesos.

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
| **Asesor legal** | C-00 viabilidad legal de comercializar en dólares; C-12 cláusulas de contrato y pagaré; forma de la aceptación del cliente; tasa y cláusula del punitorio en dólares (C-07); cancelación anticipada y derechos del consumidor (C-06); acuerdos y refinanciaciones (C-09) | C-12 resuelto → **no alcanza con `ContratosYPagares.Resuelto = true`**: antes hay que desarrollar lo que indica §3.1 y cargar las plantillas definitivas |
| **Contador** | C-13 / VP-06 tratamiento fiscal y contable de la diferencia de cambio (notas, IVA, asientos); VP-05 cotización y mención fiscal de la factura de una venta en dólares; cuenta corriente y cheques en dólares (VP-07 y los pagos mixtos se resolvieron con las decisiones 5 y 4 del propietario, 2026-12-14, y están programados en la etapa 2) | VP-05 → `FacturacionDeVentasEnDolares`; C-13 → `DiferenciaDeCambio`; cuenta corriente y cheques requieren además código nuevo (hoy bloqueados por código) |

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

## 11. Cierre técnico en Docker y SQL Server 2022 (2026-12-09)

Todo contra bases **descartables** (proyectos Compose propios, secretos sintéticos, volúmenes eliminados al terminar), sin tocar producción ni la notebook. Reproducible: `bash scripts/qa/a10-ensayo-docker.sh --img-145 <imagen> --img-163 <imagen> --img-new <imagen>` (imágenes construidas de `1ba62e7a`, de `main` y de esta rama).

| Verificación | Resultado |
|---|---|
| Instalación limpia (`scripts/qa/instalacion-limpia.sh`) | **164 migraciones** aplicadas = ids del repo, 1 SuperAdmin, 0 datos de negocio (se agregó `ConfiguracionesMoneda`, fila semilla de las migraciones de dolarización, a la lista esperada) |
| 145 → 164, imagen nueva **sin** `AllowDolarizacionFase4` | rechaza (exit 1); historial y huella de datos intactos |
| 145 → 164 con la autorización de la fase 4 | exit 0; 19 migraciones aplicadas; `migrate` repetido: 0 pendientes |
| 163 → 164 sin / con la autorización | rechaza (exit 1, nada cambia) / exit 0, 1 migración |
| Estado tras migrar (ambos caminos) | `InstalacionDolaresAutorizada = 0`, sin autor, fecha ni primera autorización; modo de precios en pesos; 4 columnas presentes |
| Preflight SQL de la fase 6 en 145, 163 y 164 | sin BLOQUEO (acepta exactamente 145, 163 o 164; A10 sin la dolarización completa es BLOQUEO). Justo después de `migrate` podía informar «1 sesión ajena». No eran unos segundos: con MARS, `migrate` a veces dejaba una sesión huérfana que duraba minutos. Desde la corrección L1 (`migrate` sin MARS) no queda ninguna, y el ensayo lo verifica después de cada B-1 ([checklist-infraestructura.md](../cierre-final/checklist-infraestructura.md) A4) |
| `rollback.sh` completo, sin operaciones en dólares | acepta (exit 0); la app vieja arranca sana sobre el esquema 164; base intacta |
| `rollback.sh`, con operaciones en dólares y destino sin etiqueta | **rechaza (exit 9)**; la app actual se restaura y responde sana; base intacta; registro `RECHAZADO` |
| `rollback.sh`, con operaciones y destino que declara soporte | acepta (exit 0) |
| Bandera para saltear la guarda | no existe (exit 1); con `--confirm-compatible` sigue rechazando |

El ensayo encontró un defecto real y se corrigió: al rechazar, `rollback.sh` restauraba la imagen del *registro* (que puede estar desactualizada si alguien cambió la app por fuera de los scripts) y no la que corría; ahora restaura la imagen en ejecución.

**Concurrencia SQL Server** (RCSI 0 y 1, SQL Server 2022): 49 pruebas de dólares sin omitidas ni fallas, entre ellas 7 nuevas de A10 (`InstalacionDolaresSqlServerTests`): autorizar en paralelo, autorizar vs revocar (el estado final coincide con el último evento auditado y la primera autorización no se reescribe), no-SuperAdmin sin efecto, barrera de guardado, desautorizada por defecto tras migrar y cobranza de lo ya otorgado que **nunca** se cierra mientras otro usuario alterna autorizar y revocar. `VentaUsdSqlServerTests` modela el laboratorio (la venta en USD fuera del laboratorio sigue cerrada por C-13/VP-05). Las clases de dólares que antes solo corrían en el laboratorio pasan a correr en CI (`fin-dev-sqlserver.yml`, ambos modos RCSI).

Compuerta fail-closed ante plataforma sin LocalDB: `LeerEstado` también cierra ante `PlatformNotSupportedException` (la prueba de producción ya no depende de LocalDB en Linux).

**No hecho / límites:** no se probó en la notebook ni en producción; el ensayo usa imágenes y bases sintéticas; los criterios fiscales, contables y legales (C-12, C-13/VP-05, C-13/VP-06) siguen sin resolverse y bloqueados.
