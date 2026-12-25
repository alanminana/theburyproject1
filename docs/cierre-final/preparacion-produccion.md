# Preparación para producción (D1 a D7)

> **Ruta U.** D6 (PR-01 a PR-22) está escrito para actualizar la notebook de pruebas (`theburyproject-prov`, 145 → 164 migraciones).
> Para el servidor definitivo, que es un equipo nuevo con instalación limpia, seguir [instalacion-definitiva.md](../instalacion-definitiva.md). D1 a D5 y D7 siguen vigentes.

**Solo planificación.** Nada de esto se ejecutó: no hubo despliegue, migración real, cambio de infraestructura, acceso a producción, activación del dólar ni cambio de cálculos fiscales o textos contractuales. Cada paso que toca el servidor o la base real requiere una autorización específica del propietario. **El propietario decidió diferir producción y migraciones hasta terminar la aceptación** ([aceptacion-propietario.md](aceptacion-propietario.md)) **y no usar 2FA por ahora.**

Estado de partida (verificado el 2026-12-12 en solo lectura): la instalación `theburyproject-prov` corre la imagen de `1ba62e7a` (#374) con 145 migraciones y .NET 10.0.13, con Fiscal V2 vigente desde la instalación y sin datos comerciales. `main` y el candidato `8386d5fb` tienen 164 migraciones y .NET 10.0.16.

## D1. Decisiones fiscales

Las decisiones operativas están cerradas: los 12 criterios aprobados por el propietario el 2026-12-15 y las decisiones que se mantienen ([criterios-operativos.md](criterios-operativos.md)). Lo que falta son validaciones profesionales. Cuestionario, con prioridades y qué funcionalidad depende de cada respuesta: [cuestionario-contador.md](cuestionario-contador.md). Fuente histórica: [iva-decisiones-contador.md](../iva-decisiones-contador.md) y [p02-respuestas-contador-20261119.md](../p02-respuestas-contador-20261119.md).

| Preguntas | Necesarias antes de | Qué hace el ERP mientras tanto |
|---|---|---|
| F1, F2 y F4 (alícuota del recargo, pantalla para facturar, impreso interno) | El piloto | Criterios vigentes; el importe cobrado no depende de ellas |
| F6 (comprobante del interés y del recargo de la cuota) | El primer crédito personal | Cuotas sin comprobante fiscal propio |
| F7 (IVA de punitorios) | Cargar una tasa de punitorios mayor a 0 % | Punitorios al 0 % (criterio 9) |
| F10 y F11 (reconocimiento de devoluciones, valuación) | Usar los reportes de ventas y stock como dato contable | Reportes informativos |
| D1 y D2 (dólar) | Activar el dólar | Dolarización desactivada |

Cerradas por los criterios, sin respuesta del contador: F3 (criterio 1), F5 (criterio 5), F8 (criterio 4), F9 (mes de emisión) y D3 (criterio 8).

Cada respuesta que cambie un cálculo es un cambio de código aparte, con pruebas y autorización; no se activan criterios nuevos por configuración.

## D2. Consultas legales

Igual que en D1, las decisiones están cerradas y faltan las validaciones legales: [cuestionario-abogado.md](cuestionario-abogado.md).

| Preguntas | Necesarias antes de | Qué hace el ERP mientras tanto |
|---|---|---|
| L1 (precios por medio de pago) y L4 (arrepentimiento) | El piloto | Aplica los porcentajes configurados; la política de devoluciones avisa y no bloquea |
| L2 y L5 (contrato y pagaré en pesos, adelanto de cuotas sin descuento) | El primer crédito personal | Textos cargados sin revisión legal; tasa de mora 0 % |
| L3 y la parte de mora de L2 | Cargar o cambiar una tasa de mora mayor a 0 % | Tasa 0 % (criterio 9) |
| L6 a L8 (dólar) | Activar el dólar | Créditos y ventas pactadas en dólares cerrados por código |

Licencias de AutoMapper y QuestPDF: [licencias.md](licencias.md).

## D3. Servidor, SQL Server, firewall y monitoreo

| Componente | Estado | Documentación | Pendiente |
|---|---|---|---|
| Equipo | Notebook de laboratorio (la VM `tbp` quedó fuera del plan el 2026-11-24). Servidor definitivo diferido (P-04) | [operacion-servidor-ubuntu.md](../operacion-servidor-ubuntu.md), [instalacion-servidor.md](../instalacion-servidor.md) | Decidir el equipo definitivo; alimentación estable (hubo cortes y batería baja el 2026-12-12) |
| Sistema y contenedores | Ubuntu + Docker Compose; imagen de `1ba62e7a` | [docker-produccion.md](../docker-produccion.md) | Actualizar a la versión aceptada por el camino B de [redespliegue-net-10016.md](../redespliegue-net-10016.md) §5 (`main` completo, con migraciones): trae .NET 10.0.16 y el parche de glibc. El camino A (parche sin migraciones) no se mezcla con este |
| SQL Server | Contenedor con credenciales separadas para app y migraciones | [despliegue-produccion.md](../despliegue-produccion.md) | Consultar si la base tiene RCSI (PR-04) |
| Firewall | Cierre por defecto y vigilancia con Docker (#382, #383 fusionadas) | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md), [monitoreo-alertas.md](../monitoreo-alertas.md) § Firewall | Verificar después del despliegue (PR-19) y en el equipo definitivo |
| Acceso remoto | Tailscale | [p05-tailscale-acceso-remoto.md](../p05-tailscale-acceso-remoto.md) | Confirmar la política real |
| Monitoreo y alertas | Implementado (P-08) | [monitoreo-alertas.md](../monitoreo-alertas.md) | Seguimientos diferidos de P-08; revisar `config.json` si cambia el proyecto de Compose |

## D4. Respaldo, recuperación y reversión

Fuente: [backup-restore.md](../backup-restore.md), [deploy-rollback.md](../deploy-rollback.md) y [fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §8.

| Paso | Cuándo | Verificación |
|---|---|---|
| Respaldo completo (SQL + archivos, `all`) | Antes de cada despliegue y de cada migración | `.sha256` y manifiesto del par |
| Copia fuera del equipo | Diaria (PC administradora, #379) | Último archivo con fecha del día |
| Prueba de restauración | Antes del despliegue, en una carpeta aparte | `restore-test.sh` en verde |
| Reversión de imagen | Si la app falla después de migrar | `rollback.sh --project theburyproject-prov` (§16). Las 19 migraciones son de categoría A (§14): la imagen anterior funciona con el esquema nuevo, verificado en el ensayo de fase 6 |
| Reversión de la migración | Si B-1 falla a mitad de camino | Restaurar el respaldo tomado con las escrituras congeladas (requiere autorización). No reintentar a ciegas |
| Diagnósticos de documentos y unidades | Sobre la copia restaurada del ensayo (PR-06) y después del despliegue | `scripts/sql/documentos-diagnostico-referencias.sql`, `scripts/documentos/verificar-archivos-documentos-cliente.sh` ([documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md)) y `scripts/sql/diagnostico-unidades-serie.sql`, solo lectura |

## D5. Migraciones pendientes

Respecto de la instalación actual (145 aplicadas) faltan **19**, todas del módulo de moneda y dolarización. La dolarización sigue desactivada: estas migraciones crean estructura y no la activan.

```
20261128180309_Moneda_CotizacionesDolar
20261128210433_Moneda_ReferenciasUsd
20261129003348_Moneda_RecuperacionConversiones
20261129015937_Moneda_TrazabilidadOperaciones
20261202144545_Credito_Dolarizacion_Fase4_Modelo
20261203002237_Credito_Dolarizacion_Fase45_Habilitacion
20261203131743_Credito_Dolarizacion_Fase47_Complementos
20261203183231_Moneda_Fase48_Visualizacion
20261203184710_Moneda_Fase48_CajaDolares
20261203191131_Moneda_Fase48_RecepcionDolares
20261203203528_Moneda_Fase48_CobroPendienteYVuelto
20261204162705_Moneda_Fase48_TrasladosDolares
20261205070544_Moneda_Fase49_ConfirmacionIdempotente
20261205072327_Moneda_Fase49_VentaComercialUsd
20261205154502_Moneda_Fase49_FinanciacionUsd
20261205160114_Moneda_Fase49_PresupuestoUsd
20261205171959_Moneda_Fase49_PactoUsdSinNulos
20261205212802_Moneda_Fase49_AutorizacionCreditoDolares
20261209164330_Moneda_A10_AutorizacionInstalacionDolares
```

**No se aplican con un `deploy.sh` común.** Las migraciones de la fase 4 en adelante se rechazan sobre una base con datos (y el bloqueo detiene toda la secuencia, no solo la fase 4). Se aplican con el procedimiento B-1 ([fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5): escrituras congeladas, respaldo, y `migrate` con `Database__AllowDolarizacionFase4=true` **solo en esa corrida**. Sin la variable falla cerrado (salida 1, nada modificado); `deploy.sh` solo diría «migrate falló».

**El despliegue cambia permisos** (§7 del mismo documento): el sembrador que corre con `migrate` agrega `ventas.confirm`, `ventas.editdraft`, `ventas.invoice` y los de moneda según el rol. Consecuencia operativa: Vendedor y los roles personalizados sin `ventas.confirm` dejan de confirmar ventas. No se les quita ningún permiso: el código nuevo exige `ventas.confirm` para confirmar (antes alcanzaba `ventas.create`) y el rol Vendedor no lo recibe. Origen: Fase 4.9 de la dolarización (commits `34c12af3` del 2026-12-05 y `2e26d41d` del 2026-12-06), en `main` desde la PR #388 (2026-12-09); la instalación actual (`1ba62e7a`) no lo tiene. Es el circuito Vendedor → Cajero → Gerente que aprobó el propietario ([fase-4-9-venta-comercial-usd.md](../dolarizacion/fase-4-9-venta-comercial-usd.md), «Circuito de permisos definitivo»). Hace falta que Cajero y Vendedor estén en el padrón de la caja.

El cierre integral final no agrega migraciones. Los permisos documentales nuevos (A6) se cargan en una base existente con `scripts/sql/def01-permisos-documentales.sql` (ensayo con `DryRun = 1` primero; requiere autorización).

Ensayo ya documentado: 145 → 164 sobre copia restaurada, `migrate` con salida 0 y repetido sin pendientes ([dolarizacion/activacion-comercial-a10.md](../dolarizacion/activacion-comercial-a10.md)). Antes de producción se repite sobre una copia del respaldo más reciente, con la imagen exacta a desplegar (PR-06).

## D6. Lista de producción

En orden. Cada paso dice quién lo autoriza. «Solo lectura» no cambia nada, pero igual se corre con el propietario al tanto. Todos los comandos sobre el servidor nombran el proyecto: `export PROY=theburyproject-prov ENVF="$PWD/.env" COMPOSE_PROJECT_NAME=theburyproject-prov COMPOSE_ENV_FILES="$PWD/.env"` desde `~/theburyproject-prov` ([fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5).

### Antes de la ventana

| Paso | Acción | Verificación | Autoriza |
|---|---|---|---|
| PR-01 | Aceptación definitiva sobre el commit de `main` que incluye el candidato, con los workflows en verde ([aceptacion-propietario.md](aceptacion-propietario.md), C0 y C1 a C4) | Filas registradas; O-1 resuelta con las tarjetas reales | Propietario |
| PR-02 | Validaciones del contador F1, F2 y F4 y del abogado L1 y L4 ([criterios-operativos.md](criterios-operativos.md)). Si alguna objeta un criterio o cambia un cálculo, el propietario decide si se programa antes de desplegar o después | Tablas de registro de los cuestionarios completas | Propietario |
| PR-03 | Equipo enchufado y con energía estable; respaldo diario y copia a la PC al día ([fase-6](../dolarizacion/fase-6-procedimiento-produccion.md) §14, «Antes» 1 y 2) | Último respaldo y última copia con fecha del día | Propietario |
| PR-04 | Solo lectura: imagen instalada, 145 migraciones y runtime ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §3); `SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()` | Coincide con el estado de partida. A2 quedó resuelto sin RCSI ([aceptacion-propietario.md](aceptacion-propietario.md)): no se activa | Propietario |
| PR-05 | Construir en el servidor la imagen del commit aceptado, etiquetarla con el SHA, escanearla ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §8) y conservar la anterior para `rollback.sh` | Etiqueta con el SHA; imagen anterior presente | Propietario |
| PR-06 | Ensayo sobre una copia del último respaldo, en un proyecto de Compose aparte (nunca sobre la base real): B-1 145 → 164, `migrate` repetido sin pendientes, preflight SQL, comparador de esquema ([scripts/qa/esquema/README.md](../../scripts/qa/esquema/README.md)), diagnósticos de documentos y unidades e invariantes financieros | B-1 con salida 0; comparador con **0 NUEVAS**; diagnósticos sin inconsistencias; informe guardado | Propietario |
| PR-07 | Cuentas y configuración inicial, en la base real y en solo lectura: `scripts/sql/consulta-cuentas-2fa.sql`, `scripts/sql/p07-verificar-cuentas.sql` con `@Cierre = 1` y `scripts/sql/p07-verificar-credito-cerrado.sql` (control 7, punitorios); en pantalla, Mora → Configuración | 2FA: cero filas (con filas, el propietario decide cuenta por cuenta; no se modifica ninguna automáticamente). p07: sin cuentas sintéticas activas y al menos 2 SuperAdmin operativos. Criterio 9: punitorio vigente 0 % / 30 días / gracia 12, activo, y gracia de mora 12. Si no coincide, se carga por pantalla antes del piloto: la instalación no lo siembra | Propietario |
| PR-07 bis | Solo en una base que ya tenga operaciones (no en una instalación nueva): `scripts/sql/devoluciones-cambio-aprobadas-consulta.sql`, solo lectura (QA-006, precaución de #431) | Lista 1 vacía. Con filas: antes de completar cada devolución, confirmar con quien la cargó que la salida del producto entregado no se registró ya a mano en Inventario (si se registró, completarla la duplicaría) | Propietario |
| PR-08 | SuperAdmin de recuperación: si PR-07 muestra un solo SuperAdmin, crear el segundo desde Seguridad (cuenta personal del propietario o de quien él designe), guardar la contraseña fuera del equipo y volver a correr p07 | p07 en verde. Recuperación automática: `migrate` reactiva solo la cuenta de `Admin:UserName` y solo si no queda ningún SuperAdmin utilizable ([seguridad-roles-y-superadmin.md](../seguridad-roles-y-superadmin.md), «Recuperación») | Propietario |
| PR-09 | Circuito de venta: quiénes son Vendedor, Cajero y Gerente; padrón de cada caja con Cajero y Vendedor. Vendedor deja de facturar (respondida A el 2026-12-13). El `preflight` de `scripts/ops/permisos-circuito-venta.sh` se corre en PR-17: el script no está en el clon instalado y los permisos que revisa los siembra el `migrate` nuevo ([checklist-infraestructura.md](checklist-infraestructura.md), F5) | Lista de personas por rol y padrón de cajas | Propietario |
| PR-10 | Fijar fecha y hora de la ventana: 60 minutos fuera del horario de ventas, equipo enchufado, operador presente; hora límite: a los 40 minutos sin PR-15 en verde, volver atrás | Fecha anotada | Propietario |

### En la ventana

Sigue la tabla de [fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §14, con dos agregados: la clave de AutoMapper (PR-11) y los permisos documentales (PR-17).

| Paso | Acción | Corte si |
|---|---|---|
| PR-11 | Cerrar todas las cajas; `scripts/deploy/escrituras.sh congelar --env-file "$ENVF" --project "$PROY"`; preflight SQL. Con `app` detenida, cargar la clave de AutoMapper en el `.env` ([licencias.md](licencias.md) §3) | Preflight NO-GO |
| PR-12 | `scripts/backup/backup.sh all`, `scripts/backup/restore-test.sh` y copia fuera del equipo. Anotar el `.bak` full | Salida distinta de 0 |
| PR-13 | `escrituras.sh verificar` y enseguida B-1: `ERP_IMAGE=<tag> docker compose --env-file "$ENVF" -p "$PROY" run --rm -e Database__AllowDolarizacionFase4=true migrate` | `verificar` falla → repetir PR-12; B-1 falla → restaurar el respaldo de PR-12 |
| PR-14 | Preflight SQL: 164 migraciones, huella de conteos idéntica, dolarización sin activar | Discrepancia → restaurar |
| PR-15 | `escrituras.sh descongelar` y `scripts/deploy/deploy.sh --image <tag> --env-file "$ENVF" --project "$PROY"` (repite `migrate` sin la variable y reemplaza `app`) | Falla → `scripts/deploy/rollback.sh` a la imagen anterior, con `--project` |
| PR-16 | Confirmar que ni el `.env` ni el compose contienen `AllowDolarizacionFase4`. Logs de `app`: la línea de licencia de AutoMapper ya no avisa que falta la clave | Variable presente → quitarla antes de seguir |
| PR-17 | Permisos: `def01-permisos-documentales.sql` con `DryRun = 1` y luego aplicado; `permisos-circuito-venta.sh aplicar` y `verificar` (token `PERM49-<yyyyMMdd>`); `scripts/deploy/verificar-post-despliegue.py` por rol | Falla → `rollback.sh` |
| PR-18 | Operaciones P1 a P9 de [fase-6-aceptacion.md](../dolarizacion/fase-6-aceptacion.md) con los usuarios reales de cada rol: menú, catálogo, abrir caja, venta del vendedor confirmada y facturada por el cajero, crédito, cobro de cuota, cierre de caja y moneda bloqueada | Falla en P3, P5, P7 u P8 → `rollback.sh` |

Punto de no retorno: **ninguno** mientras la dolarización no se active.

### Después de la ventana

| Paso | Acción | Verificación | Autoriza |
|---|---|---|---|
| PR-19 | Firewall y monitoreo: puertos publicados según [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md); señales y alertas de [monitoreo-alertas.md](../monitoreo-alertas.md). El servidor tiene el firewall anterior, que falla abierto: antes hace falta la ventana FW-1 ([checklist-infraestructura.md](checklist-infraestructura.md), F2) | `verificar-servidor.sh` sin FAIL; sin puertos de más; alerta de prueba recibida | Propietario |
| PR-20 | Respaldo nocturno y copia a la PC del día siguiente; diagnósticos de documentos y unidades sobre la base real (solo lectura) | Archivos del día; diagnósticos en 0 | Propietario |
| PR-21 | Aceptación sobre el servidor: C5 (Mercado Libre con cuenta real, si se autoriza conectarla) y el caso D-1 de [dispositivos-fisicos.md](dispositivos-fisicos.md) en un teléfono contra la dirección real con HTTPS. El resto de C2 se hizo antes, en la previsualización (PR-01) | Filas registradas | Propietario |
| PR-22 | Piloto de 30 días ([piloto-30-dias-preparacion.md](../piloto-30-dias-preparacion.md)), con la instrucción manual de P14 (ajuste de stock). P11 ya está corregida | Revisión semanal; tickets de soporte | Propietario |

## D7. Bloqueos de la dolarización

La activación requiere una autorización independiente, posterior al piloto en pesos. Fuente: [dolarizacion/decisiones-pendientes.md](../dolarizacion/decisiones-pendientes.md) y [activacion-comercial-pendientes-tecnicos.md](../dolarizacion/activacion-comercial-pendientes-tecnicos.md). Los criterios del propietario no destraban por sí solos los bloqueos del código: `CriteriosPendientesDolares` (en `Services/Moneda/InstalacionDolares.cs`) exige la definición del contador para C-13/VP-05 y C-13/VP-06 y la del abogado para C-12, y se marca resuelta solo con una PR.

| Bloqueo | Tipo | Estado |
|---|---|---|
| C-00 viabilidad legal | Legal (L6) | Abierto |
| C-12 contrato y pagaré en dólares | Legal (L7) y código | Estructura decidida (criterio 10). Faltan la validación legal y programarlo: hoy un crédito en dólares se confirmaría sin ellos; una prueba impide habilitarlo así |
| C-13 y VP-06 diferencia de cambio | Fiscal (D1) | Registro por separado decidido (criterio 6); falta el tratamiento fiscal |
| VP-05 factura y nota de crédito fiscales | Fiscal (D2) | Comprobante interno decidido (criterios 7 y 8); falta la cotización y la leyenda fiscales |
| Mora en dólares | Legal (L8) | Abierto; base decidida (equivalente en pesos) y tasa 0 % (criterio 9) |
| Pagos mixtos (decisión mantenida) | Código | **Programado** en la etapa 2 de dolarización ([etapa-2.md](../dolarizacion/etapa-2.md)) y aceptado en pantalla el 2026-12-16 sobre una copia sintética. En las ventas pactadas en dólares sigue cerrado fuera del laboratorio, como toda la venta en dólares (C-13 y VP-05) |
| Devolución en la moneda pagada (criterio 8) | Código | Criterio completo, ya no depende del contador. Falta programar; `DevolucionService` rechaza devolver ventas en dólares |
| Devolución con crédito en dólares sin saldar (P8) | Código | Arreglo probado y sin aplicar; no ocurre mientras esos créditos estén cerrados |
| Compuerta «solo laboratorio» | Código | Activa: fuera del laboratorio se rechaza |
| Sincronización de precios con Mercado Libre | Código | Bloqueada |

## Fuera del alcance del cierre (solo se listan)

| Punto | Qué es | Estado |
|---|---|---|
| P7 | ¿El Gerente puede resolver tickets? | **Cerrada, A** (2026-12-15): no, queda como está |
| P9 | Mostrar en el detalle de la venta el recargo que integra el total | **Decidida A** (2026-12-15) y **corregida** en la [última tanda](ultima-tanda.md) |
| P11 | Una orden de compra con factura o cheque puede cambiar de proveedor | **Decidida A** (2026-12-15) y **corregida** en la [última tanda](ultima-tanda.md), para cheques y comprobantes del proveedor |
| P14 | Unidad devuelta por Mercado Libre y marcada para reparar o descartar sigue contada en el stock | **Cerrada, A** (2026-12-15): procedimiento manual con un ajuste de stock, sin automatizar ([criterios-operativos.md](criterios-operativos.md)) |
| P13 bis | Stock que vuelve dos veces (Mercado Libre y Devoluciones) | Contestada; la cancelación está corregida |
| T2-06 | Actualizaciones de dependencias (`jquery-validation`, paquetes, acciones de GitHub) | Requieren autorización |
| T2-07 | Deriva física del esquema (índices y claves en la base que el modelo no tiene) | Riesgo bajo; el comparador de PR-06 la mide |
