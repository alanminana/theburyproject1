# Dolarización — preparación de la integración (fases 1 a 4)

Fecha: 2026-12-03. Fase 4 congelada en `b629101e`. **Nada se fusionó, migró ni desplegó.** C-00, C-07, C-12 y C-13 siguen pendientes.

## 1. Compatibilidad con `main`

| Rama | PR | Commits sobre `main` | Atrás de `main` | Checks |
|---|---|---|---|---|
| `task/dolarizacion-20261128` | #385 | 6 | 0 | 16/16 |
| `task/dolarizacion-fase2-20261128` | #386 | 14 | 0 | 16/16 |
| `task/dolarizacion-fase3-20261128` | #387 | 33 | 0 | 16/16 |
| `task/dolarizacion-fase4-20261202` | (sin PR) | 51 | 0 | suite local 9.833/0 + gate SQL Server |

- `main` = `5823ce82` (no se movió desde que se apilaron las fases). Las cuatro ramas forman **una pila lineal**: F1 ⊂ F2 ⊂ F3 ⊂ F4, todas contienen `main`.
- **Ensayo de integración** (worktree temporal, ya borrado): `main` + merge `--no-ff` de F1, F2, F3 y F4, en ese orden → **sin conflictos**, y el árbol
  resultante es **idéntico** al de `b629101e` (mismo hash de árbol `a22a6e0a`). Por eso el laboratorio de la fase 4 es el laboratorio integrado.
- **#383** (firewall, no se tocó): ningún archivo en común con la dolarización desde sus bases. Está 29 commits atrás de `main`.

## 2. Orden y forma de integración

1. #385 → 2. #386 → 3. #387 → 4. PR nueva de la fase 4 (solo cuando se levante el bloqueante B-1).

- **Merge commit**, no *squash* ni *rebase*: las PR están abiertas contra `main` y apiladas; con merge commit, al fusionar #385 la diferencia de #386 se reduce a lo
  suyo sin reescribir historia. Con *squash*, #386 y #387 volverían a traer los commits de la fase anterior y habría que rehacerlas.
- Después de cada fusión: esperar el CI de `main` en verde antes de la siguiente. No hace falta tocar las ramas: ya están al día.

## 3. Secuencia de migraciones

Última migración de `main`: `20261120015427_P02NotaCreditoFiscalExterna`. Todas las nuevas son posteriores y crecientes:

| Fase | Migración | Contenido |
|---|---|---|
| 1 | `20261128180309_Moneda_CotizacionesDolar` | 3 tablas nuevas (configuración, cotizaciones, intentos) |
| 2 | `20261128210433_Moneda_ReferenciasUsd` | 30 columnas + 2 tablas (referencias USD, conversiones) |
| 2 | `20261129003348_Moneda_RecuperacionConversiones` | 7 columnas + 1 índice |
| 3 | `20261129015937_Moneda_TrazabilidadOperaciones` | 5 columnas (cotización por operación) |
| 4 | `20261202144545_Credito_Dolarizacion_Fase4_Modelo` | 22 columnas + 3 restricciones CHECK |
| 4 | `20261203002237_Credito_Dolarizacion_Fase45_Habilitacion` | 1 columna (`PermiteDolares`) |

Todas son **aditivas**: ningún `DropColumn`, `DropTable`, `RenameColumn` ni `AlterColumn`; las columnas `NOT NULL` nuevas tienen valor por defecto
(`EpocaMonetaria`, `RevaluacionAutomatica`, `EpocaAnterior`, `Modalidad`, `CreditosEnDolaresHabilitados`, `PermiteDolares`). Consecuencia: la versión anterior
de la aplicación sigue funcionando sobre el esquema nuevo (vuelta atrás de la aplicación sin restaurar la base, §6).

Estado inicial tras migrar (semilla): modo **Pesos**, actualización automática **desactivada**, revaluación automática **desactivada**, créditos en dólares
**deshabilitados**. Integrar no cambia el comportamiento de una instalación real: no hay llamadas a las APIs hasta que un usuario active la actualización.

## 4. Bloqueantes y condiciones reales

| # | Tipo | Detalle | Qué lo levanta |
|---|---|---|---|
| B-1 | **Bloqueante de la fase 4** | Con la fase 4 en `main`, una base real con historial **no arranca** (ni con `--migrate` ni con `Database:AllowMigrations`) mientras tenga pendiente `Credito_Dolarizacion_Fase4_Modelo`: `MigracionesGuard.ExigirHabilitacionFase4Async` y `GuardDdlFase4Interceptor` exigen `Database:AllowDolarizacionFase4=true`. Es intencional (protección mientras C-00/C-13 estén pendientes), pero significa que **fusionar la fase 4 bloquea el próximo despliegue** de cualquier cosa | Autorización del propietario para migrar la fase 4 en la base real (la compuerta sigue cerrada por código aunque se migre), o dejar la fase 4 fuera de `main` hasta entonces |
| B-2 | Decisiones | C-00 (legal) y C-13 (contador) para usar créditos en dólares fuera del laboratorio; C-07 y C-12 para punitorios y documentos | Propietario / asesores |
| C-1 | Condición | La activación de la dolarización de precios sigue **cerrada por código** fuera del laboratorio (`CompuertaSoloLaboratorio`): integrar #385–#387 deja el ERP en pesos. Habilitarla en la instalación real requiere un cambio explícito posterior | Decisión del propietario |
| C-2 | Condición de red (no se tocó infraestructura) | La actualización automática consulta `dolarapi.com` y `api.bluelytics.com.ar` por HTTPS. El filtro `bury-firewall.sh` solo actúa sobre conexiones **entrantes** a contenedores, pero `docs/red-privada-lan-vpn.md` declara como política de salida del host «apt/updates, GitHub, registro Docker, DNS y NTP». Si esa política se aplica, hay que autorizar esos dos destinos antes de activar la actualización automática | Decisión de red del propietario |
| C-3 | Condición | La base real debe estar en `20261120015427_P02NotaCreditoFiscalExterna` antes de migrar (verificación en §5) | Comprobación previa |

Sin conflictos de código ni de migraciones con `main`.

## 5. Procedimiento de integración, respaldo y recuperación

Se apoya en los procedimientos vigentes: [despliegue-produccion.md](../despliegue-produccion.md) §7.1 (respaldos), §7.9 (protección de migraciones) y
[backup-restore.md](../backup-restore.md).

### 5.1 Antes de fusionar
1. Confirmar CI verde de #385, #386 y #387 y que `main` no avanzó (si avanzó, repetir el ensayo del §1).
2. Merge commit de #385; CI de `main` verde. Luego #386 y #387 igual. **La fase 4 no entra** mientras siga B-1.

### 5.2 Antes de desplegar en la instalación real
1. Respaldo completo verificado: `scripts/backup/backup.sh` (Docker) o `scripts\respaldo-local.ps1 -Accion Respaldar` + `-Accion Probar` (LocalDB). Conservar el
   `.bak` y su SHA256 fuera del servidor.
2. Verificar el punto de partida (solo lectura):
   `SELECT TOP 1 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC` → debe ser `20261120015427_P02NotaCreditoFiscalExterna`.
3. Ensayo en un **clon** de la base real (restaurar el respaldo con otro nombre): aplicar las migraciones con la versión nueva, arrancar, recorrer el humo del §5.4.

### 5.3 Despliegue
1. Detener la aplicación; servicio one-shot `migrate` (`TheBuryProyect.dll --migrate`) de la versión nueva. Aplica F1–F3 (no hay F4 en `main`).
2. Arrancar la aplicación. Quitar cualquier habilitación temporal de migraciones.

### 5.4 Verificación posterior (humo)
- `/ConfiguracionMoneda`: modo **Pesos**, actualización automática desactivada, sin conversiones.
- Ventas, presupuestos, cobro de una cuota, caja: iguales que antes (las referencias en USD quedan nulas en modo pesos).
- `__EFMigrationsHistory`: última = `20261129015937_Moneda_TrazabilidadOperaciones`.

### 5.5 Recuperación
| Situación | Acción |
|---|---|
| Falla la migración | No arranca la versión nueva: cada migración corre en su transacción; restaurar el respaldo del §5.2 y volver a la imagen anterior |
| La versión nueva arranca pero hay un problema funcional | Volver a la imagen/commit anterior **sin restaurar la base** (esquema aditivo, compatible). Las tablas y columnas nuevas quedan sin uso |
| Se activó la dolarización por error (solo posible tras levantar C-1) | «Recuperar el estado anterior» de la última conversión, o reversión a pesos (fase 2) |
| Pérdida o corrupción de datos | Restaurar el respaldo del §5.2 (punto en el tiempo con el log de 15 min en Docker) |

## 6. Alcance de la conversión de precios y costos frente a las decisiones originales

| Decisión | Implementado | Evidencia |
|---|---|---|
| D-01 Columnas USD; pesos como proyección | Referencias `decimal(19,8)`; los pesos se derivan siempre del USD | `fase-2.md` §Modelo |
| D-02 8 decimales; redondeo al centavo | `USD = round(ARS/cot, 8)`, `ARS = round(USD×cot, 2)` | `fase-2.md`; captura 07 (US$ 8,60212435) |
| D-03 Aplicación automática o manual | Configurable; **manual por defecto**; hoy sigue manual | Captura 06 («La aplica un usuario…») |
| D-04 Última válida y aviso; sin válida no se activa | Falla de API conserva la última; «Desactualizada» > 96 h | Validación §7, capturas 03 y 04 |
| D-05 Costos, precios, listas, envío y armado | Productos no eliminados (61), precios de lista vigentes (8), envío y armado (2); costo con sus tres componentes | Captura 07 |
| D-06 Confirmar cambios de importe en ventas pendientes | Sí, también en modo pesos (2026-12-01) | `fase-3.md` |
| D-07 Presupuestos con las reglas actuales | Sí, con trazabilidad de la cotización | `fase-3.md` |
| D-08 Lotes y vigencias incompatibles bloquean | Sí (tabla de bloqueos) | `fase-2.md` §Conversiones |
| D-09 / D-15 Ventas sin costo; costo cero | Se identifican, no se inventan costos | `fase-3.md` |
| D-10 Costo de compra manual | La recepción no cambia costos | `Recepcionar_Dolarizado_NoModifica…` |
| D-11 Mercado Libre sin publicaciones involuntarias | Bloquea con precio automático; no publica en modo dolarizado | `fase-2.md` §Mercado Libre |
| D-12 DolarAPI principal, Bluelytics, 3 h, 96 h, 15 % | Valores por defecto 180 min / 96 h / 15 %; retención por variación | Validación §7 |
| D-13 Solo SuperAdmin activa o revierte | Permisos sembrados solo para SuperAdmin + exigencia de rol | `fase-2.md` §Permisos |
| D-14 Devoluciones en pesos con importes originales | Sí | `fase-3.md` |

No se encontraron desvíos respecto de las decisiones.

## 7. Validación de cotizaciones con datos reales (laboratorio, 2026-12-03)

Solo en `TheBuryDolar_f4`, desde la interfaz como SuperAdmin. Referencia tomada directamente de las APIs a las 00:20 (hora comercial): oficial $ 1.590 / $ 1.640
(DolarAPI 02/12 15:00; Bluelytics 02/12 19:55), blue $ 1.650 / $ 1.670. Huella de precios (productos, precios de lista, envío y armado) y cotización aplicada
medidas antes y después de cada paso.

| Caso | Resultado | Precios | Evidencia |
|---|---|---|---|
| Consulta manual a DolarAPI | Trajo $ 1.590/1.640 y el blue $ 1.650/1.670. El oficial quedó **retenido**: variaba 17,62 % contra el último dato automático (límite 15 %); aviso al SuperAdmin | Sin cambios | Intento 6, notificación 22 |
| Aceptar el valor retenido | Registrado con «Variación de 17,62 % confirmada por admin» | Sin cambios | Captura 01, historial |
| Fin de la carga manual de prueba | Rige la automática: $ 1.590, **Vigente**, DolarApi, dato del 02/12 15:00 | Sin cambios; aplicada sigue $ 1.930 | Captura 02 |
| Cambio de fuente a Bluelytics | Rige el último dato de Bluelytics (29/11) marcado **Desactualizada** hasta la próxima consulta | Sin cambios | — |
| Actualización **automática** | La tarea programada consultó sola a los 2 min: Bluelytics, disparador Programada, usuario Sistema, $ 1.590/1.640, dato 02/12 19:55 | Sin cambios | Intento 7, captura 03 |
| Falla de la API (proxy inexistente, app reiniciada; sin cambios de código) | «No se pudo conectar con el proveedor. Se conserva la última cotización válida.» Sigue $ 1.590 vigente; aviso al SuperAdmin | Sin cambios | Intento 8, notificaciones 23–24, captura 04 |
| Independencia de la revaluación | Tres actualizaciones (manual, automática, fallida): 0 conversiones nuevas, cotización aplicada $ 1.930 y época 33 sin cambios, huella idéntica | — | Base |

Historial: fecha del dato, serie, fuente, compra, venta, hora de registro, usuario y detalle; las fechas se muestran en hora comercial y coinciden con las de las APIs.
Revaluación automática: **desactivada** (se mantuvo). Al terminar se dejó DolarAPI como fuente principal con la actualización automática activada (cada 180 min).

Observación (no es un defecto): al cambiar de fuente, la cotización efectiva pasa al último dato de esa fuente aunque sea viejo, y se informa como
«Desactualizada» hasta la consulta siguiente, que la tarea programada hace enseguida.

## 8. Laboratorio integrado para la revisión visual

Es el laboratorio de la fase 4 (mismo árbol que `main` + las cuatro fases), en `http://localhost:5245` (base `TheBuryDolar_f4`, LocalDB, Development).
Respaldos: `TheBuryDolar_f4_pre46.bak` (antes de la 4.6) y `TheBuryDolar_f4_congelado_b629101e.bak` (estado congelado, antes de esta validación).

| Área | Dónde | Captura |
|---|---|---|
| Dashboard y cotizaciones | `/Dashboard`, `/ConfiguracionMoneda` | 05, 06 |
| Configuración monetaria | `/ConfiguracionMoneda` (fuente, frecuencia, vigencia, variación, forma de aplicación) | 06 |
| Conversión y reversión | `/ConversionMoneda/VistaPrevia?tipo=Revaluacion` y `?tipo=Reversion` (vista previa; confirmar es una operación real del laboratorio) | 07, 08 |
| Precios en dólares | `/PreciosDolares` | 09 |
| Catálogo y listas | `/Catalogo`, `/ListaPrecio` | 10, 11 |
| Ventas y presupuestos | `/Venta`, `/Cotizacion` | 12, 13 |
| Créditos en pesos y dólares | `/Credito`, `/Configuracion/CreditosDolares` | 14, 15 |
| Caja y reportes | `/Caja`, `/Reporte`, `/Reporte/Margenes` | 16–18 |

Las 14 pantallas cargan (200) y no desbordan a 1440 px. Estado: modo dolarizado con precios aplicados a $ 1.930 y cotización vigente $ 1.590, así que la vista
previa de revaluación muestra cambios reales para revisar. Cajas cerradas (para operar: Cajas → Abrir). Accesos: ver
[fase-4-laboratorio.md](fase-4-laboratorio.md) (las contraseñas no se versionan).
