# Fase 6: procedimiento de integración y despliegue a producción (PREPARADO, NO EJECUTADO)

Estado: **preparación**. Este documento no ejecuta nada: no fusiona, no migra bases reales, no despliega y no toca infraestructura. Cada acción que cambia algo fuera de esta rama figura en la sección 11 con su pedido de autorización. Resultados del ensayo: `fase-5-integracion-ensayo.md`; controles previos: `fase-5-preparacion-produccion.md` (este documento los ordena y completa).

## 1. Estado verificado (2026-12-06)

| Elemento | Estado |
|---|---|
| `main` | `5823ce82` (PR #384). Sin avances desde la base del ensayo. |
| PR #385 (fase 1), #386 (fase 2), #387 (fase 3) | Abiertas, mergeables, CI 16/16 verde. Todas apuntan a `main` y **son ancestro** de la rama de integración (cabezas `b1fd0be4`, `e4941ab7`, `cb53d883`). Cubren solo las fases 1 a 3 (33 commits). |
| Fases 4 a 4.9 | **No tienen PR**: viven solo en la rama de integración. |
| Rama definitiva | `task/dolarizacion-fase5-integracion-20261206` en `332340b3`: 92 commits sobre `main`, incluye la corrección de reautorización (la venta autorizada vuelve a pendiente al aparecer una causal nueva). Árbol de F4.9 más `LaboratorioGuard.BaseFase5`. |
| Migraciones | `main` 145 → rama 163: **18 migraciones nuevas**, todas aditivas (ver 6). |
| Otras PR abiertas | #383 (firewall): no se toca. |

Consecuencia para la integración: las PR #385–#387 no alcanzan por sí solas (faltan 59 commits de las fases 4 a 5). Opciones:

- **A (recomendada, coherente con `integracion-por-tandas`):** abrir **una** PR desde la rama de integración contra `main`, con una sola corrida de CI sobre lo que se ensayó junto, y fusionar con *merge commit* (como #384). #385–#387 quedan contenidas: se cierran como integradas (GitHub las marca fusionadas si sus cabezas ya están en `main`; si no, se cierran con referencia a la PR nueva).
- B: fusionar #385 → #386 → #387 en orden y luego abrir una PR con lo restante: cuatro corridas de CI para el mismo árbol final y estados intermedios que nunca se ensayaron en producción.

La rama de integración ya se validó **completa** (fase 5); la opción A es la única que despliega exactamente lo ensayado.

## 2. Suite completa sobre el código definitivo

Corrida sobre `332340b3` (worktree limpio) con `dotnet test`, salida en `TheBuryProyect.Tests/bin/f6out` (**dentro del repositorio**: las pruebas de contrato de UI buscan la raíz del repo desde el directorio de salida y fallan —no por el código— si se compila fuera de él).

**Resultado: 10.045 superadas, 0 con error, 307 omitidas** (11 min 46 s; las omitidas son pruebas con compuertas `QA_*` que se corren por separado). Un primer intento con la salida fuera del repositorio dio 271 fallas de contrato de UI por esa causa; no son del código y no cuentan.

Pruebas SQL Server por clase y rendimiento: no se repiten (el cambio de la ronda de cierre solo tocó el circuito de autorización, cubierto por `VentaReferenciasCreditoServiceTests`); ver `fase-5-integracion-ensayo.md` §4.

## 3. Separación entre despliegue del software y activación comercial

Desplegar la rama **no activa nada comercial**. Para operar en dólares tienen que abrirse, en este orden, cuatro capas independientes; las dos primeras son de código y están cerradas en producción:

| Capa | Qué la controla | Estado tras el despliegue |
|---|---|---|
| 1. Compuerta de activación de la dolarización (`CompuertaSoloLaboratorio`) | **Código**: solo Development + base de laboratorio de la lista cerrada de `LaboratorioGuard` | **Cerrada** en Production: no se puede activar ni revaluar precios |
| 2. Compuerta de créditos y ventas en dólares (`CompuertaCreditosDolarizados`, `CreditosDolaresSaveGuard`) | **Código**: mismo criterio | **Cerrada**: no se puede otorgar ni cobrar ningún crédito en dólares; `CreditosDolarizadosArquitecturaTests` y `CreditosDolaresCompuertaTests` lo verifican |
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

En el contenedor, con la credencial de **migraciones** (no la de la aplicación). Salida: tabla con `BLOQUEO` / `ADVERTENCIA` / `INFO`, `RESULTADO: GO|NO-GO` y código de salida distinto de cero si hay bloqueo.

| # | Control | Qué mira | Criterio |
|---|---|---|---|
| C1 | Versión de SQL Server | `ProductVersion`, edición, compatibilidad, collation | Producción documentada: SQL Server **2022 (16.0.4295.3)** en contenedor. El ensayo F5 se hizo en **17.0 (LocalDB)**: ver diferencias (9). Menor que 2019 = bloqueo |
| C2 | Capacidad | tamaño de datos y log, espacio libre del volumen de los archivos | libre ≥ 2,5 × el tamaño de la base y nunca menos de 2 GB (migración + respaldo previo + posterior); en Express, advertencia con más del 70 % de los 10 GB |
| C3 | Historial de migraciones | cantidad y última migración; presencia de las de fase 1 y fase 4 | Debe coincidir con la línea base conocida (`main` = 145); si no, reconciliar antes |
| C4 | Lotes de precios | `PriceChangeBatches` en estado Simulado/Aprobado; precios vigentes con vigencia incompatible; sincronización automática de Mercado Libre | **Impiden la activación, no el despliegue.** Decisión del propietario lote por lote |
| C5 | Permisos | cantidad por rol, claims de usuario, tres marcas del circuito de venta | informativo; el cambio se hace con el procedimiento de permisos (sección 7) |
| C6 | Plantillas | plantillas activas con `{{INTERES_MORA}}`/`interesMoraDiario`; DNI del vendedor con caracteres no numéricos | advertencia: bloquean generar contratos en pesos con punitorio > 0 |
| C7 | Estado de la dolarización | `ConfiguracionesMoneda` (modo, créditos habilitados) | Si ya está activa: **bloqueo**, el despliegue no la activa y alguien debe explicar por qué |
| C8 | Huella | conteos de Clientes, Productos, Ventas, Créditos, Cuotas, Pagos, Movimientos de caja, Aperturas | Antes y después de migrar deben ser idénticos (la migración no reescribe datos) |
| C9 | Ventana limpia | cajas abiertas y sesiones ajenas en la base | La aplicación detenida y sin turno de caja en curso |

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

Bytes/fila ≤ 151 en todos los casos. Debe repetirse en el equipo destino (A3).

## 5. Procedimiento B-1 (migración autorizada)

Qué es: las migraciones de la fase 4 y siguientes se rechazan sobre una base **con datos** salvo en las bases de laboratorio. `Database:AllowMigrations` y `--migrate` solos **no** levantan el bloqueo (a propósito); hace falta nombrar la fase: `Database:AllowDolarizacionFase4=true` (variable `Database__AllowDolarizacionFase4`), solo durante la ventana. El guard no se modifica.

Sobre la base nueva o vacía (CI, instalación desde cero) el esquema se crea sin pedir nada.

Precondiciones (todas deben cumplirse antes de la autorización A6):
1. PR fusionada e imagen Release construida y etiquetada (A2).
2. Controles C1 a C9 en GO, resultados guardados fuera del servidor.
3. Respaldo completo y **restauración verificada** en un catálogo aparte (sección 8).
4. Aplicación detenida, sin turno de caja abierto, sin sesiones ajenas.
5. Base y servidor confirmados por el operador: nombre de la base, que no es de laboratorio y la imagen exacta.

Pasos (instalación Docker, la ruta documentada en `deploy-rollback.md`):
1. `scripts/deploy/preflight.sh --image <tag>` (solo lectura).
2. Respaldo con `scripts/backup/backup.sh` y verificación (ver `backup-restore.md`).
3. Aplicar **solo las migraciones**, con la autorización explícita y por única vez:
   `docker compose --env-file .env -p <proyecto> run --rm -e Database__AllowDolarizacionFase4=true migrate`
   con `ERP_IMAGE=<tag>`. El servicio `migrate` de `docker-compose.yml` **no** declara esa variable, por eso hace falta pasarla en esa corrida; sin ella `migrate` falla cerrado (exit ≠ 0, nada modificado). Este paso **no se ensayó en Docker** (el ensayo se hizo en LocalDB con el mismo guard): ensayarlo en el stack de QA antes de la ventana (A5).
4. Verificar: exit 0 de `migrate`; el preflight SQL muestra 163 migraciones, última `20261205212802_Moneda_Fase49_AutorizacionCreditoDolares`, huella idéntica a la previa y dolarización sin activar.
5. `scripts/deploy/deploy.sh --image <tag>`: repite `migrate` (0 pendientes, exit 0, sin necesidad de la variable) y reemplaza `app`; health y smoke.
6. Retirar la autorización: no hay nada que quitar (la variable se pasó solo en el paso 3). Confirmar que `.env` y el compose no la contienen.
7. Permisos (sección 7), si el propietario lo decide.

Variante LocalDB (ejecución en Windows sin Docker): igual con `dotnet TheBuryProyect.dll --migrate` y la variable de entorno de la sesión, o el procedimiento de scripts SQL de D-04 si se prefiere un script auditable.

Si algo falla durante el paso 3: **no reintentar a ciegas**. Cada migración corre en su propia transacción pero la secuencia no es atómica; un fallo a mitad puede dejar migraciones aplicadas y otras no. Se restaura el respaldo previo (sección 8) y se analiza fuera de producción.

## 6. Qué cambia en el esquema (revisión estática de las 18 migraciones)

- 114 `AddColumn`, **ninguna** `NOT NULL` sin valor por defecto; 10 `CreateTable`; 14 `AddCheckConstraint` (sobre columnas nuevas, satisfechas por sus valores por defecto: pesos / nulos).
- Solo dos migraciones eliminan algo (F4.7 y F4.9 reemplazan CHECK/índices **propios** de la dolarización). Sin `DropColumn`, `DropTable`, renombres ni `AlterColumn` sobre estructuras previas, y sin SQL que reescriba datos.
- Efecto: **la imagen anterior sigue funcionando contra el esquema nuevo** (categoría A de `deploy-rollback.md` §14: la versión anterior ignora lo agregado). Es una conclusión estática; el ensayo dinámico (arrancar `main` contra un clon migrado y operar una venta) queda como control opcional C11 del ensayo en QA.

## 7. Permisos: actualización y rollback

Procedimiento ya implementado y ensayado en clon (`scripts/ops/permisos-circuito-venta.ps1`, **sin cambios** en esta fase):

1. `Preflight` (solo lectura) sobre la base real: informa qué cambiaría y qué permisos personalizados existen.
2. `Respaldo` (`COPY_ONLY` + `CHECKSUM` + `RESTORE VERIFYONLY`).
3. `Aplicar` con token `PERM49-AAAAMMDD` del día y, sobre `TheBuryProjectDb`, `-ConfirmarBaseReal`. Revoca solo `ventas.invoice` a Vendedor y agrega solo `ventas.editdraft` (Vendedor) y `ventas.confirm`/`ventas.invoice` (Cajero); respeta bajas manuales y `-Conservar` para lo que el propietario decida mantener.
4. `Verificar`; si algo no cierra, `Rollback` (se basa en las marcas `permisos-circuito-4.9` en la base; no depende del archivo de diario).

Los permisos rigen en el siguiente request, sin reiniciar. Tras la migración, repetir el Preflight de permisos: el *seeder* solo **agrega** permisos nuevos y no debe cambiar los existentes; cualquier diferencia respecto de la huella previa se informa al propietario antes de seguir.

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
| `migrate` bien, falla `app`/health/smoke, **dolarización sin activar** | `scripts/deploy/rollback.sh --to-image <anterior> --confirm-compatible` (esquema categoría A, ver 6) | Ninguna: no hay datos en dólares posibles |
| Problema detectado después de operar normalmente, dolarización sin activar | Igual al anterior; alternativamente forward-fix | Ninguna por la dolarización |
| Después de la activación comercial | **No** hay vuelta atrás por imagen. Restaurar el respaldo (se pierde lo posterior) o corregir hacia adelante; revertir precios con la reversión propia de la dolarización | Depende del momento |
| Permisos | `permisos-circuito-venta.ps1 -Modo Rollback` | Ninguna |

No se ensayó `Down` de las migraciones sobre datos con dólares: la vía de datos es siempre restaurar el respaldo.

## 9. Diferencias entre el entorno ensayado y la instalación real

| Aspecto | Ensayo F5 | Instalación real | Control |
|---|---|---|---|
| Motor | LocalDB, SQL Server **17.0** (Express) | SQL Server **2022 (16.0.4295.3)** en contenedor (imagen fijada por digest) | C1 + ensayo A4: migrar y correr las pruebas SQL contra el digest de producción. Ninguna migración usa funciones posteriores a 2022 (solo `rowversion`, índices, CHECK) |
| Despliegue | `dotnet` directo / LocalDB | Docker: `db-init` → `migrate` → `app` con usuarios de base distintos (la app sin DDL) | A5: ensayar B-1 con el servicio `migrate` |
| Compilación | Debug | Release | C10 |
| Datos | Sintéticos; un cliente sin CUIL | Clientes reales con BCRA/Veraz | Las pruebas de BCRA/Veraz no se omitieron; ver ensayo §5 |
| Base de laboratorio | `LaboratorioGuard` abre las compuertas | Production: compuertas cerradas por código | Sección 3 |
| Cotización | Carga manual de prueba | Fuente y política a definir | Sección 10 |
| Plantillas | Editadas en el laboratorio | Texto legal definitivo pendiente | C6 |
| Concurrencia | Pruebas SQL por clase; el namespace `Concurrency` entero se colgó una vez en un solo proceso | Operación real | Correr por clase con `--blame-hang-timeout` |

## 10. Configuración, permisos, lotes y plantillas que requieren intervención **antes de habilitar la dolarización**

Medido, solo lectura, sobre `TheBuryProjectDb` de esta máquina (LocalDB) con el preflight; es la línea base del ensayo, no necesariamente la instalación real, que debe medirse igual:

| Tema | Hallazgo (línea base local) | Quién decide | Acción |
|---|---|---|---|
| Lotes de precios | **12** Simulado/Aprobado, el más antiguo 2026-09-29: impiden activar | Propietario, lote por lote | Aplicar, rechazar o cancelar con motivo (queda auditado). **No se cancelan en masa ni como paso del despliegue** |
| Permisos del circuito de venta | Vendedor con `ventas.invoice`=1 (modelo 0); Cajero sin `ventas.confirm`; Vendedor sin `ventas.editdraft` | Propietario | Procedimiento de la sección 7 |
| Plantilla de contrato | 1 activa con `{{INTERES_MORA}}`; DNI del vendedor con caracteres no numéricos | Propietario + asesor legal | `INTERES_MORA_TEXTO`/`interesMoraTexto`; DNI sin puntos; **texto legal definitivo es del propietario** |
| Historial de migraciones | 137 (`main` espera 145): la ventana aplicará 8 + 18 | Operador | Reconciliar con el preflight |
| Mercado Libre | Sincronización automática de precios: ninguna activa | Operador | Debe estar desactivada para activar |
| Cotización del dólar | Sin cotización cargada | Propietario | Fuente y política antes de activar |
| Moneda | Modo pesos, créditos en dólares sin habilitar | SuperAdmin | Solo después de las capas 1 y 2 |

Activación comercial (**fuera del alcance del despliegue**), en este orden: (1) aprobaciones legal y contable pendientes (sección 11); (2) PR de código que reemplace las compuertas por una regla de producción, con revisión N2 y CI; (3) lotes y precios resueltos; (4) cotización vigente cargada; (5) permisos aplicados; (6) habilitación por un SuperAdmin, global y por plan; (7) prueba con una operación mínima y respaldo previo.

## 11. Funcionalidades que siguen bloqueadas (no se asumió ningún criterio)

| Tema | Estado | Mecanismo | Quién |
|---|---|---|---|
| C-00 viabilidad legal; contratos/pagarés en dólares (C-12) | Pendiente | Los créditos en dólares se confirman **sin contrato**; compuerta cerrada en producción | Asesor legal |
| C-13 y VP-06: diferencia de cambio, tratamiento fiscal | Pendiente | Solo se registran datos; no hay IVA, notas ni asientos | Contador |
| VP-07: devoluciones y notas de crédito de ventas en USD | **Bloqueadas** en `DevolucionService` | Mensaje explícito | Contador + propietario |
| Factura *quote*, mención fiscal | Pendiente | Sin emisión fiscal en dólares | Contador |
| Pagos mixtos, cuenta corriente y cheques en USD | Bloqueados (D49-04) | Mensaje explícito | Propietario + contador |
| Convertir y confirmar en un paso desde el cotizador en USD | Bloqueado | Se convierte sin confirmar | Propietario |
| Cancelación anticipada, acuerdos y refinanciaciones en USD (C-06, C-09) | Sin habilitar | Sin camino | Asesor |

## 12. Autorizaciones necesarias (nada de esto se hizo)

| # | Acción | Quién autoriza | Cuándo |
|---|---|---|---|
| A1 | Abrir la PR de la rama de integración contra `main` (opción A) y qué hacer con #385–#387 | Propietario | Ahora |
| A2 | Fusionar la PR (CI verde, revisión) y construir/etiquetar la imagen Release | Propietario | Después de A1 |
| A3 | Medir en el equipo destino: preflight (C1–C9) y rendimiento Release (C10) | Propietario (acceso al equipo) | Antes de la ventana |
| A4 | Ensayo en SQL Server 2022 con el digest de producción (levantar Docker en un entorno de prueba; consume disco) | Propietario | Antes de la ventana |
| A5 | Ensayo de B-1 con el servicio `migrate` en el stack de QA (con una copia de la base real) | Propietario | Antes de la ventana |
| A6 | **Ventana de producción**: respaldo + migración B-1 (con `Database__AllowDolarizacionFase4=true` una sola vez) + despliegue de la imagen. Debe nombrar base, imagen, fecha y hora | Propietario | Con A1–A5 hechos |
| A7 | Aplicar el procedimiento de permisos sobre la base real (token del día, `-ConfirmarBaseReal`, `-Conservar` si corresponde) | Propietario | Después de A6 (o antes, a elección) |
| A8 | Decisión sobre cada lote de precios pendiente | Propietario | Antes de activar, no del despliegue |
| A9 | Texto legal de las plantillas y DNI del vendedor | Propietario + asesor legal | Antes de activar |
| A10 | Activación comercial: criterios C-00/C-13/VP-06/VP-07/factura/mención fiscal, PR de compuertas, cotización, habilitación | Propietario + legal + contable | Fase posterior, separada |

El **despliegue** de software termina en A7; la **activación comercial** es A8–A10 y no se inicia sin autorización expresa y separada.
