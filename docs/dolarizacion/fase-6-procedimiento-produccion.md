# Fase 6: procedimiento de integración y despliegue a producción (ENSAYADO, NO EJECUTADO EN PRODUCCIÓN)

Estado: **ensayado en pilas descartables** (autorizaciones A1, A3, A4 y A5; ver §13). **La ventana de producción (§14) no está autorizada ni ejecutada.** Este documento no ejecuta nada: no fusiona, no migra bases reales, no despliega y no toca infraestructura. Cada acción que cambia algo fuera de esta rama figura en la sección 11 con su pedido de autorización. Matriz de aceptación y pruebas posteriores: `fase-6-aceptacion.md`. Pendientes de la activación comercial: `activacion-comercial-pendientes-tecnicos.md`. Resultados del ensayo: `fase-5-integracion-ensayo.md`; controles previos: `fase-5-preparacion-produccion.md` (este documento los ordena y completa).

## 1. Estado verificado e instalación de destino

| Elemento | Estado |
|---|---|
| `main` | `5823ce82` (PR #384). |
| Integración | **Una sola PR** desde `task/dolarizacion-fase5-integracion-20261206` contra `main`, con las fases 1 a 5 completas (A1). **Sin fusionar.** #385, #386 y #387 son ancestro de la rama: quedan contenidas y se cierran al fusionar. |
| Migraciones | `main` 145 → rama 163: 18 nuevas, todas aditivas (§6); A10 agrega la 164 (`Moneda_A10_AutorizacionInstalacionDolares`, aditiva: 4 columnas, instalación desautorizada). |
| #383 (firewall) | No se toca. |

**Instalación real del ERP:** la notebook Ubuntu `«IP de la notebook»`, proyecto Compose `theburyproject-prov` (`https://tbp-prov:8443`), la del piloto. Según el último registro corre la imagen de `1ba62e7a` (145 migraciones, fiscal V2 activo). La base `TheBuryProjectDb` de la PC de desarrollo (LocalDB, 137 migraciones) **no es** la instalación real.

**La notebook está apagada desde el 2026-11-30 23:27** (el observador registró la batería agotándose sin corriente). Por eso el preflight sobre el destino, la medición de rendimiento ahí y la confirmación de su imagen e historial **siguen pendientes**; no hay respaldos externos posteriores al 2026-11-30.

Consecuencia: la ventana lleva a la notebook no solo la dolarización, sino todo lo fusionado en `main` después de `1ba62e7a` (reorganización de la navegación #380, infraestructura #382 y modernización de Inventario #384), además del cambio de permisos de §7.

## 2. Suite completa sobre el código definitivo

Corrida sobre `332340b3` (worktree limpio) con `dotnet test`, salida en `TheBuryProyect.Tests/bin/f6out` (**dentro del repositorio**: las pruebas de contrato de UI buscan la raíz del repo desde el directorio de salida y fallan —no por el código— si se compila fuera de él).

**Resultado: 10.045 superadas, 0 con error, 307 omitidas** (11 min 46 s; las omitidas son pruebas con compuertas `QA_*` que se corren por separado). Un primer intento con la salida fuera del repositorio dio 271 fallas de contrato de UI por esa causa; no son del código y no cuentan.

Pruebas SQL Server por clase y rendimiento: no se repiten (el cambio de la ronda de cierre solo tocó el circuito de autorización, cubierto por `VentaReferenciasCreditoServiceTests`); ver `fase-5-integracion-ensayo.md` §4.

## 3. Separación entre despliegue del software y activación comercial

Desplegar la rama **no activa nada comercial**. Para operar en dólares tienen que abrirse, en este orden, cuatro capas independientes; las dos primeras son de código y están cerradas en producción:

| Capa | Qué la controla | Estado tras el despliegue |
|---|---|---|
| 1. Compuerta de activación de la dolarización (`CompuertaInstalacionDolares`; antes de A10, `CompuertaSoloLaboratorio`) | **Código + autorización explícita de la instalación** (A10): laboratorio, o la autorización que solo un SuperAdmin guarda en la base ([activacion-comercial-a10.md](activacion-comercial-a10.md)) | **Cerrada** por defecto: no se puede activar ni revaluar precios hasta que un SuperAdmin autorice la instalación |
| 2. Compuerta de créditos y ventas en dólares (`CompuertaCreditosDolarizados`, `CreditosDolaresSaveGuard`) | **Código**: mismo criterio, más los criterios fiscales, contables y legales pendientes (`CriteriosPendientesDolares`) | **Cerrada**: no se puede otorgar ni cobrar ningún crédito en dólares; aun autorizada la instalación, otorgar créditos y vender en dólares siguen cerrados hasta resolver C-12 y C-13; `CreditosDolarizadosArquitecturaTests`, `CreditosDolaresCompuertaTests` e `InstalacionDolaresTests` lo verifican |
| 3. Configuración | `ConfiguracionMoneda`: modo pesos, `CreditosEnDolaresHabilitados=false`, habilitación por plan (solo SuperAdmin) | Por defecto en pesos y sin habilitar |
| 4. Permisos y cotización vigente | Permiso específico de otorgamiento en dólares; cotización oficial vigente | Sin cotización cargada |

Qué **sí** cambia al desplegar: el esquema (18 migraciones), pantallas nuevas de configuración y cotización del dólar, columnas y tablas vacías, y los permisos nuevos que siembra el *seeder*. No cambia ningún precio, importe, crédito, caja ni documento existente.

Qué **no** se hace con el despliegue (y por lo tanto es otra autorización): cambiar las compuertas de código para producción, habilitar los créditos en dólares, activar la dolarización, cargar cotizaciones, tocar permisos o resolver lotes de precios. La activación comercial exige además un **cambio de código** (las compuertas hoy lo impiden por diseño) que debe pasar por PR, revisión y CI propios; no se puede hacer "con una configuración". Sección 10.

Consecuencia operativa para el rollback: mientras la activación no ocurra, **ningún dato en dólares puede generarse en producción**, así que la vuelta atrás de la imagen es de bajo riesgo (sección 8). Después de activar, solo vale restaurar el respaldo o corregir hacia adelante.

## 4. Controles previos (los ejecuta el operador; ninguno modifica datos)

Todos usan `scripts/sql/dolarizacion-f6-preflight.sql` (solo lectura) y se repiten **antes** y **después** de la ventana:

```powershell
sqlcmd -S <servidor> -d <base> -E -C -I -b -f 65001 -W -s "|" -i scripts\sql\dolarizacion-f6-preflight.sql
```

En el contenedor, con un **login administrador (`sa`)**: sin `VIEW SERVER STATE` no se pueden ver las sesiones ajenas y el script responde NO-GO (los usuarios de migraciones y de la aplicación no lo tienen). Salida: tabla con `BLOQUEO` / `ADVERTENCIA` / `INFO`, `RESULTADO: GO|NO-GO` y código de salida distinto de cero si hay bloqueo.

| # | Control | Qué mira | Criterio |
|---|---|---|---|
| C1 | Versión de SQL Server | `ProductVersion`, edición, compatibilidad, collation | Producción documentada: SQL Server **2022 (16.0.4295.3)** en contenedor. El ensayo F5 se hizo en **17.0 (LocalDB)**: ver diferencias (9). Menor que 2019 = bloqueo |
| C2 | Capacidad | tamaño de datos y log, espacio libre del volumen de los archivos | libre ≥ 2,5 × el tamaño de la base y nunca menos de 2 GB (migración + respaldo previo + posterior); en Express, advertencia con más del 70 % de los 10 GB |
| C3 | Historial de migraciones | comparado **nombre por nombre** con la línea base (145) y las 18 nuevas | Solo se admite exactamente 145 (antes), 163 (dolarización sin A10) o 164 (con A10, que exige las 18 anteriores); las posteriores de `main` que lista el script (fase 3: tipos de documento de identidad y antigüedad laboral del cliente) son conocidas y no bloquean. Faltantes, desconocidas o dolarización incompleta = **bloqueo** |
| C4 | Lotes de precios | `PriceChangeBatches` en estado Simulado/Aprobado; precios vigentes con vigencia incompatible; sincronización automática de Mercado Libre | **Impiden la activación, no el despliegue.** Decisión del propietario lote por lote |
| C5 | Permisos | cantidad por rol, claims de usuario, tres marcas del circuito de venta | informativo; el cambio se hace con el procedimiento de permisos (sección 7) |
| C6 | Plantillas | plantillas activas con `{{INTERES_MORA}}`/`interesMoraDiario`; documento del vendedor con caracteres que ningún tipo de documento admite | advertencia: bloquean generar contratos en pesos con punitorio > 0 |
| C7 | Estado de la dolarización | `ConfiguracionesMoneda` (modo, créditos habilitados) | Si ya está activa: **bloqueo**, el despliegue no la activa y alguien debe explicar por qué |
| C8 | Huella | conteos de Clientes, Productos, Ventas, Créditos, Cuotas, Pagos, Movimientos de caja, Aperturas | Antes y después de migrar deben ser idénticos (la migración no reescribe datos) |
| C9 | Ventana limpia | cajas abiertas, sesiones ajenas y permiso para verlas | Cualquiera de las tres = **bloqueo** |

### Rendimiento en Release (control C10)

La referencia de la fase 3 fue Release; la del ensayo F5 (Debug, con el laboratorio corriendo) es solo tendencia. En el equipo destino (o equivalente), con la aplicación detenida:

```powershell
$env:QA_DOLAR_PERF='1'
dotnet test TheBuryProyect.Tests -c Release --filter "FullyQualifiedName~DolarizacionRendimientoSqlServerTests" --logger "console;verbosity=detailed"
```

Antes: verificar espacio libre (la prueba crea un catálogo descartable de pocos MB). Umbrales de aceptación (de `fase-5-integracion-ensayo.md` §6b): bytes por fila de auditoría ≤ 151; aplicación con 1.000 productos ≤ 5 s; con 5.000 ≤ 15 s; con 20.000 productos se espera superar los 20 s de espera de las ventas (ya documentado), por eso la activación se hace en ventana sin ventas en curso. Una medición por encima de estos umbrales no bloquea el despliegue (la activación está cerrada) pero sí la activación comercial.

Medición ya hecha aquí en **Release** (LocalDB 17.0, equipo de desarrollo, sin la aplicación corriendo; es indicativa, no el equipo destino):

| Productos | Operación | Filas de auditoría | Bytes/fila | Vista previa | Aplicación | Umbral |
|---|---|---|---|---|---|---|
| 1.000 | activar | 6.000 | 129 | 0,5 s | 4,0 s | ≤ 5 s: cumple (margen estrecho) |
| 1.000 | revaluar | 6.000 | 121 | 0,1 s | 2,8 s | ≤ 5 s: cumple |
| 5.000 | revaluar | 30.000 | 122 | 0,4 s | 6,7 s | ≤ 15 s: cumple |
| 20.000 | revaluar | 120.000 | 122 | 0,9 s | 38,4 s | supera 20 s, esperado |

Bytes/fila ≤ 151 en todos los casos. Repetido en **Release contra SQL Server 2022 (16.0.4295.3, contenedor con el digest de producción)**:

| Productos | Operación | Vista previa | Aplicación | Umbral |
|---|---|---|---|---|
| 1.000 | activar | 0,5 s | 4,6 s | ≤ 5 s: cumple (margen de 0,4 s) |
| 1.000 | revaluar | 0,1 s | 3,1 s | ≤ 5 s: cumple |
| 5.000 | revaluar | 0,2 s | 12,0 s | ≤ 15 s: cumple |
| 20.000 | revaluar | 0,9 s | 53,7 s | supera 20 s, esperado |

Falta medir en la notebook (equipo destino).

## 5. Procedimiento B-1 (migración autorizada)

Las migraciones de la fase 4 y siguientes se rechazan sobre una base **con datos** salvo en las bases de laboratorio. `Database:AllowMigrations` y `--migrate` solos **no** levantan el bloqueo; hace falta `Database__AllowDolarizacionFase4=true`, solo en esa corrida. El guard no se modifica.

El bloqueo detiene **toda** la secuencia pendiente, no solo la fase 4: una base atrasada respecto de `main` no se puede poner al día con la imagen nueva sin autorizar también la fase 4. Se reconcilia en dos pasos:

1. Solo si la base tiene menos de 145: `migrate` con la imagen de `main`/instalada (sin la variable), hasta 145, y preflight en GO. (Ensayado 137 → 145 sobre una copia de la base de desarrollo.)
2. B-1 con la imagen nueva: 145 → 164 (o 163 → 164 si la base ya tenía la dolarización sin A10).

Pasos (Docker, ensayados completos en §13). **Todos los comandos nombran el proyecto**: sin `--project`, `deploy.sh`, `rollback.sh` y `preflight.sh` actúan sobre `theburyproject`, que **no** es la instalación del piloto. Desde el clon de la instalación (`~/theburyproject-prov`), al abrir la sesión:

```bash
export PROY=theburyproject-prov ENVF="$PWD/.env" COMPOSE_PROJECT_NAME=theburyproject-prov COMPOSE_ENV_FILES="$PWD/.env"
docker compose ps        # confirmar que son los contenedores del piloto antes de seguir
```

1. `scripts/deploy/preflight.sh --image <tag> --env-file "$ENVF" --project "$PROY"`.
2. Cerrar todas las cajas y **congelar las escrituras**: `scripts/deploy/escrituras.sh congelar --env-file "$ENVF" --project "$PROY"` (detiene `app`, deshabilita su login SQL y guarda la huella del contenido de todas las tablas). Preflight SQL en GO.
3. `scripts/backup/backup.sh all` y `scripts/backup/restore-test.sh` (ambos deben terminar en 0). Anotar el nombre del `.bak` full. Con `app` ya detenida, el respaldo **no** la vuelve a levantar.
4. **Justo antes de migrar:** `scripts/deploy/escrituras.sh verificar --env-file "$ENVF" --project "$PROY"`. Si falla, algo escribió: `descongelar`, `congelar` y repetir el paso 3.
5. `ERP_IMAGE=<tag> docker compose --env-file "$ENVF" -p "$PROY" run --rm -e Database__AllowDolarizacionFase4=true migrate`. Sin la variable falla cerrado (exit 1, nada modificado).
6. Preflight SQL: 164 migraciones, huella de conteos idéntica, dolarización sin activar. Si informa sesiones del usuario de migraciones ya terminado, esperar y repetir; **no** saltear el bloqueo. Desde la corrección L1 (`migrate` sin MARS en `docker-compose.yml`) no deberían aparecer. Antes, `migrate` con MARS podía dejar una sesión huérfana que no se iba esperando: se observó más de 4 minutos ([checklist-infraestructura.md](../cierre-final/checklist-infraestructura.md) A4).
7. `scripts/deploy/escrituras.sh descongelar --env-file "$ENVF" --project "$PROY"` y luego `scripts/deploy/deploy.sh --image <tag> --env-file "$ENVF" --project "$PROY"` (repite `migrate` sin la variable, 0 pendientes, y reemplaza `app`; health y smoke).
8. Confirmar que ni `.env` ni el compose contienen la variable. Permisos según §7.

Mientras dure el congelamiento no programar nada que escriba como `sa`. El respaldo diario por cron no lo rompe: no levanta una `app` detenida a mano y, aunque la recuperara tras un corte, no podría conectarse.

Si algo falla en el paso 5: no reintentar a ciegas; la secuencia no es atómica. Restaurar el respaldo del paso 3 (§8). Si se abandona la ventana en cualquier punto, `descongelar` antes de levantar `app`.

## 6. Qué cambia en el esquema (revisión estática de las 18 migraciones)

- 114 `AddColumn`, **ninguna** `NOT NULL` sin valor por defecto; 10 `CreateTable`; 14 `AddCheckConstraint` (sobre columnas nuevas, satisfechas por sus valores por defecto: pesos / nulos).
- Solo dos migraciones eliminan algo (F4.7 y F4.9 reemplazan CHECK/índices **propios** de la dolarización). Sin `DropColumn`, `DropTable`, renombres ni `AlterColumn` sobre estructuras previas, y sin SQL que reescriba datos.
- Efecto: **la imagen anterior sigue funcionando contra el esquema nuevo** (categoría A de `deploy-rollback.md` §14). Verificado en ejecución, no solo por lectura: §13, escenario B.

## 7. Permisos: el despliegue ya los cambia

> 2026-12-19 (tanda de permisos de dólares): el seeder agrega además `caja.dolares` y `ventas.pactardolares`, solo para SuperAdmin, y varios
> permisos existentes amplían su efecto. Antes de desplegar, correr `scripts/sql/permisos-dolares-preflight.sql` (solo lectura) y decidir sobre los
> roles que liste. Ver [permisos-y-configuracion.md](permisos-y-configuracion.md) §3.

`migrate` ejecuta el *seeder*, que **agrega** permisos (no quita ninguno). Medido en el ensayo 145 → 163:

| Rol | Gana al desplegar |
|---|---|
| SuperAdmin | `moneda.view/configure/activate/revalue/updaterate`, `creditos.otorgardolarizado`, `ventas.confirm`, `ventas.editdraft` |
| Administrador | `moneda.view`, `moneda.updaterate`, `ventas.confirm`, `ventas.editdraft` |
| Gerente | `ventas.confirm`, `ventas.editdraft` |
| Cajero | `ventas.confirm`, `ventas.invoice` |
| Vendedor | `ventas.editdraft` |

**Cambio operativo del despliegue (no de la activación):** hoy `Venta/Confirmar` exige `ventas.create`, así que Vendedor confirma ventas. En la rama, confirmar desde el asistente exige `ventas.confirm` **y** `ventas.create`, y la pantalla `/Venta/Confirmacion` exige `ventas.confirm`. Después del despliegue **Vendedor y los roles personalizados sin `ventas.confirm` dejan de poder confirmar**. Cajero (sin `ventas.create`) confirma solo desde la pantalla de Confirmación; Gerente, Administrador y SuperAdmin, por ambas vías. Antes de la ventana, el propietario debe aceptar el circuito vendedor → cajero y verificar que haya un usuario que confirme.

**El propietario aprobó el circuito Vendedor → Cajero → Gerente** (Gerente cuando haga falta autorizar). Requisito para que funcione: **Cajero y Vendedor en el padrón de la caja** (`fase-6-aceptacion.md` §3).

Para **quitar** `ventas.invoice` a Vendedor (decisión aparte, A7), en la instalación Docker se usa `scripts/ops/permisos-circuito-venta.sh` (en Windows/LocalDB, el `.ps1` equivalente), ensayado con SQL Server en contenedor:

```bash
scripts/ops/permisos-circuito-venta.sh preflight --env-file "$ENVF" --project "$PROY"
scripts/backup/backup.sh full
scripts/ops/permisos-circuito-venta.sh aplicar   --env-file "$ENVF" --project "$PROY" --autorizado PERM49-<yyyyMMdd>
scripts/ops/permisos-circuito-venta.sh verificar --env-file "$ENVF" --project "$PROY"
# deshacer:
scripts/ops/permisos-circuito-venta.sh rollback  --env-file "$ENVF" --project "$PROY" --autorizado PERM49-<yyyyMMdd>
```

La vuelta atrás de la imagen no quita las filas agregadas; la versión anterior las ignora. Se eliminan solo restaurando el respaldo o a mano.

## 8. Respaldo, restauración y rollback

Antes de la ventana:
- Respaldo completo de base y archivos con el procedimiento vigente (`scripts/backup/backup.sh`; ver `backup-restore.md` y `backup-custodia.md`), guardado **fuera del volumen del sistema**; en LocalDB, `BACKUP DATABASE … WITH COPY_ONLY, CHECKSUM, INIT` + `RESTORE VERIFYONLY … WITH CHECKSUM`.
- **Restauración probada** en un catálogo con otro nombre y verificación con el preflight SQL (huella idéntica) y arranque de la aplicación contra la copia.
- Espacio libre según C2.

Matriz de rollback:

| Situación | Acción | Pérdida de datos |
|---|---|---|
| Falla en el paso 1 o 2 (preflight, respaldo) | Detener; nada se tocó | Ninguna |
| Falla en `migrate` | Restaurar el respaldo previo; analizar fuera de producción | Nada posterior al respaldo (la app estaba detenida) |
| `migrate` bien, falla `app`/health/smoke, **dolarización sin activar** | `scripts/deploy/rollback.sh --to-image <anterior> --confirm-compatible --env-file "$ENVF" --project "$PROY"` (esquema categoría A, ver 6) | Ninguna: no hay datos en dólares posibles |
| Problema detectado después de operar normalmente, dolarización sin activar | Igual al anterior; alternativamente forward-fix | Ninguna por la dolarización |
| Después de la activación comercial | **No** hay vuelta atrás por imagen. Restaurar el respaldo (se pierde lo posterior) o corregir hacia adelante; revertir precios con la reversión propia de la dolarización | Depende del momento |
| Permisos (solo si se aplicó A7) | `permisos-circuito-venta.sh rollback`. Volver la imagen **no** restaura permisos | Ninguna |

No se ensayó `Down` de las migraciones sobre datos con dólares: la vía de datos es siempre restaurar el respaldo.

## 9. Diferencias entre el entorno ensayado y la instalación real

| Aspecto | Ensayo F5 | Instalación real | Control |
|---|---|---|---|
| Motor | LocalDB 17.0 (fase 5) y **SQL Server 2022 16.0.4295.3** con el digest de producción (fase 6) | SQL Server 2022 en contenedor | Cubierto (§13). El ensayo usó la edición Developer: verificar la edición real (`MSSQL_PID`) con C1 |
| Despliegue | Docker en WSL con los scripts oficiales | Docker en la notebook, con Caddy y firewall | Caddy no se levantó en el ensayo |
| Compilación | Debug | Release | C10 |
| Datos | Sintéticos; un cliente sin CUIL | Clientes reales con BCRA/Veraz | Las pruebas de BCRA/Veraz no se omitieron; ver ensayo §5 |
| Base de laboratorio | `LaboratorioGuard` abre las compuertas | Production: compuertas cerradas por código | Sección 3 |
| Cotización | Carga manual de prueba | Fuente y política a definir | Sección 10 |
| Plantillas | Editadas en el laboratorio | Texto legal definitivo pendiente | C6 |
| Concurrencia | Pruebas SQL por clase; el namespace `Concurrency` entero se colgó una vez en un solo proceso | Operación real | Correr por clase con `--blame-hang-timeout` |

## 10. Qué requiere intervención **antes de habilitar la dolarización**

Medir en la notebook con el preflight cuando esté encendida. Referencia de la base de desarrollo (no es la instalación real): 12 lotes de precios sin resolver (el más antiguo 2026-09-29), una plantilla con `{{INTERES_MORA}}` y DNI del vendedor con puntos. Según los registros, el piloto no tenía productos ni clientes al 2026-11-27.

| Tema | Quién decide | Acción |
|---|---|---|
| Lotes de precios Simulado/Aprobado | Propietario, lote por lote | Aplicar, rechazar o cancelar con motivo. No en masa ni como paso del despliegue |
| Permisos | Propietario | §7 |
| Plantillas de contrato | Propietario + asesor legal | `INTERES_MORA_TEXTO`/`interesMoraTexto`; DNI sin puntos; texto legal definitivo |
| Mercado Libre | Operador | Sincronización automática de precios desactivada |
| Cotización del dólar | Propietario | Fuente y política |
| Moneda | SuperAdmin | Solo después de las capas 1 y 2 de §3 |

Activación comercial (**fuera del alcance del despliegue**), en este orden: (1) aprobaciones legal y contable; (2) PR de código que reemplace las compuertas, con revisión N2 y CI; (3) lotes resueltos; (4) cotización vigente; (5) permisos; (6) habilitación por un SuperAdmin, global y por plan; (7) operación mínima de prueba con respaldo previo.

## 11. Funcionalidades que siguen bloqueadas (no se asumió ningún criterio)

| Tema | Estado | Mecanismo | Quién |
|---|---|---|---|
| C-00 viabilidad legal; contratos/pagarés en dólares (C-12) | Pendiente | Los créditos en dólares se confirman **sin contrato**; compuerta cerrada en producción | Asesor legal |
| C-13 y VP-06: diferencia de cambio, tratamiento fiscal | Pendiente | Solo se registran datos; no hay IVA, notas ni asientos | Contador |
| VP-07: devoluciones y notas de crédito de ventas en USD | **Bloqueadas** en `DevolucionService` | Mensaje explícito | Contador + propietario |
| Factura *quote*, mención fiscal | Pendiente | Sin emisión fiscal en dólares | Contador |
| Cuenta corriente y cheques en USD | Bloqueados (D49-04) | Mensaje explícito | Propietario + contador |
| Convertir y confirmar en un paso desde el cotizador en USD | Bloqueado | Se convierte sin confirmar | Propietario |
| Cancelación anticipada, acuerdos y refinanciaciones en USD (C-06, C-09) | Sin habilitar | Sin camino | Asesor |

Los pagos mixtos dejaron de estar bloqueados en la etapa 2 de dolarización (decisión 4, [etapa-2.md](etapa-2.md)): «Pesos y dólares» al confirmar, aceptado en pantalla el 2026-12-16.

## 12. Autorizaciones

| # | Acción | Estado |
|---|---|---|
| A1 | PR única contra `main` | **Hecha** (sin fusionar) |
| A2 | Fusionar la PR y construir/etiquetar la imagen Release | Pendiente |
| A3 | Preflight y rendimiento Release en el destino | **Bloqueada**: notebook apagada. Hecho sobre copias y contenedores |
| A4 | Ensayo en SQL Server 2022 | **Hecha** |
| A5 | Ensayo de B-1 con `migrate` en Docker | **Hecha** |
| A6 | Ventana de producción (§14), nombrando imagen, fecha y hora | Pendiente |
| A7 | Quitar `ventas.invoice` a Vendedor con el script de permisos | Pendiente (ensayado; el resto de §7 llega con A6) |
| A8 | Decisión sobre cada lote de precios | Pendiente, antes de activar |
| A9 | Texto legal de plantillas | Pendiente, antes de activar |
| A10 | Activación comercial | Fase posterior, separada |

## 13. Resultados del ensayo de fase 6

Pilas descartables (`docker-compose.yml` de producción más puertos locales), SQL Server 2022 16.0.4295.3, imagen anterior `1ba62e7a` e imagen nueva de la rama.

| Prueba | Resultado |
|---|---|
| A. Instalación anterior con datos sintéticos (recorridos P-07) | 105 controles correctos, 4 fallas |
| B. **Versión anterior sobre el esquema de 163** (mismos recorridos) | Idéntico a A: 105 y las mismas 4 |
| C. Versión nueva sobre SQL Server 2022 | 105 y las mismas 4 |
| `backup.sh all` + `restore-test.sh` | exit 0; DBCC correcto; 145 migraciones y 141 tablas |
| `migrate` nuevo **sin** autorización sobre base con datos | exit 1, 145, datos intactos |
| B-1 autorizado 145 → 163 | exit 0; conteos y sumas de ventas, caja y stock idénticos |
| `deploy.sh` con la imagen nueva | exit 0 (health y smoke) |
| `rollback.sh` a la versión anterior | exit 0; 12 pantallas en 200 sobre datos migrados, sin errores SQL en el log |
| Restauración del respaldo previo sobre la base | 145 migraciones, mismos datos, app anterior sana |
| 137 → 145 → 163 sobre copia de la base de desarrollo (LocalDB) | exit 0 en ambos pasos; huella de productos intacta |
| Preflight: app conectada / caja abierta / login sin permiso / 137 migraciones | NO-GO en los cuatro |
| Pruebas SQL de dolarización contra 2022 | 42 correctas, 0 con error (10 clases) |

Primera ronda (2026-12-08). Las 4 fallas de los recorridos son del script de pruebas y aparecen igual en las dos versiones: usa fechas fijas de noviembre en reportes y la conversión a crédito (R8.8) no devuelve crédito. Por esa causa **no se ejercitaron en ejecución las cuotas y cobros de crédito personal en pesos de la versión anterior sobre el esquema nuevo**, ni los tres últimos controles de permisos; eso se apoya en la revisión estática de §6. Los recorridos se corrieron con una copia del script que omite el tramo de crédito en vez de abortar.

**Segunda ronda (2026-12-09): ese hueco quedó cerrado.** Con las fechas del script corregidas, la versión instalada pasa 131/131 sobre su esquema (la falla de R8.8 no se reprodujo; causa no determinada) y 18/18 de crédito sobre el esquema 163. Detalle completo en `fase-6-aceptacion.md`.

## 14. Propuesta de ventana de producción (requiere A2 y A6)

**Antes (sin ventana, en este orden):**
1. Conectar el cargador y encender la notebook; revisar por qué se queda sin corriente. Con el equipo dependiendo de la batería **no** se abre la ventana.
2. Comprobar que vuelven los respaldos (diario y copia a la PC).
3. Preflight SQL y rendimiento Release en la notebook (cierra A3). Confirmar imagen instalada e historial (145 esperadas).
4. A2: fusionar, construir la imagen en la notebook desde el commit fusionado y etiquetarla.
5. Decidir A7 (si Vendedor deja de facturar) y confirmar quiénes son Vendedor, Cajero y Gerente.

El despliegue incluye también la navegación nueva (#380) y la modernización de Inventario (#384): **aprobado por el propietario**.

**Ventana:** fuera del horario de ventas, notebook enchufada, operador presente. Duración propuesta: **60 minutos reservados** (en el ensayo, con base mínima, respaldo, migración y despliegue sumaron pocos minutos).

| Paso | Acción | Corte si |
|---|---|---|
| 1 | Cerrar cajas, `escrituras.sh congelar`, preflight SQL | NO-GO |
| 2 | Respaldo completo, restore-test, copia fuera de la notebook | exit distinto de 0 |
| 3 | `escrituras.sh verificar` y, enseguida, B-1 | `verificar` falla → repetir 2; B-1 falla → restaurar |
| 4 | Preflight SQL (164, huella igual, dolarización inactiva) | discrepancia → restaurar |
| 5 | `escrituras.sh descongelar` y `deploy.sh` | falla → `rollback.sh` a la imagen anterior (con `--project theburyproject-prov`) |
| 6 | Permisos (si se autorizó A7), padrón de cajas y `verificar-post-despliegue.py` por rol | falla → `rollback.sh` |
| 7 | Operaciones P1 a P9 de `fase-6-aceptacion.md` | falla en P3, P5, P7 u P8 → `rollback.sh` |

Punto de no retorno: **ninguno** mientras la dolarización no se active. Hora límite propuesta: a los 40 minutos sin el paso 5 en verde, volver atrás.


## 15. Cómo retomar cuando la notebook esté disponible (A3, A2, A6, A7)

Estado al cerrar el trabajo técnico: la PR #388 sigue **sin fusionar**; compila con el SDK fijado por `global.json` (10.0.401, `latestPatch`; instalado 10.0.405, convive con el 11.0.101) y el CI pasa completo. No hay funcionalidades nuevas pendientes y la dolarización comercial no está activa.

| Orden | Autorización | Qué hacer | Evidencia que se espera |
|---|---|---|---|
| 1 | A3 | Enchufar y encender la notebook; confirmar que vuelven los respaldos (§14 "Antes", 1–2). Preflight SQL y rendimiento Release en el destino; verificar imagen instalada y 145 migraciones | Preflight sin NO-GO; tiempos Release anotados en `fase-6-aceptacion.md` |
| 2 | A2 | Fusionar la PR #388 (requiere autorización expresa); construir la imagen en la notebook desde el commit fusionado y etiquetarla | Imagen etiquetada con el SHA fusionado; imagen anterior conservada para `rollback.sh` |
| 3 | A7 | Decidir si Vendedor deja de facturar. Si se autoriza: `permisos-circuito-venta.sh preflight`, luego `aplicar`, luego `verificar` (token `PERM49-<yyyyMMdd>`, respaldo completo de menos de 120 min). Confirmar quiénes son Vendedor, Cajero y Gerente y el padrón de cajas | `verificar` en verde; rollback ensayado disponible |
| 4 | A6 | Fijar imagen, fecha y hora de la ventana y ejecutar la tabla de §14 (pasos 1–7) con `--project theburyproject-prov` y `--env-file` | `verificar-post-despliegue.py` por rol y P1–P9 de `fase-6-aceptacion.md` |

Lo que **no** se retoma aquí: A8 (lotes de precios), A9 (texto legal) y A10 (activación comercial), que son decisiones separadas y posteriores.
