# Cierre integral final (diciembre de 2026)

Documentos del cierre técnico, funcional y operativo. No se inicia otra modernización: se corrigen los defectos conocidos, se prepara la aceptación del propietario y se planifica la puesta en producción.

| Documento | Contenido |
|---|---|
| [estado-cierre-definitivo.md](estado-cierre-definitivo.md) | Estado por punto de la preparación del cierre definitivo, bloqueos y autorizaciones (2026-12-15) |
| [previsualizacion.md](previsualizacion.md) | B6: instancia propia para revisar una versión con datos sintéticos; datos cargados para la aceptación preliminar |
| [aceptacion-propietario.md](aceptacion-propietario.md) | C0 a C6: acceso, flujos comerciales y recorrido por módulo, dispositivos físicos, accesibilidad, impresión, Mercado Libre real y licencias |
| [dispositivos-fisicos.md](dispositivos-fisicos.md) | C2: cómo conectar celulares y tabletas a la previsualización y qué probar, antes de producción |
| [criterios-operativos.md](criterios-operativos.md) | Los 12 criterios aprobados por el propietario, las decisiones que se mantienen y P7, P9, P11 y P14 (opción A): qué hace hoy el sistema, qué validación profesional queda y el procedimiento manual de P14. No se vuelven a preguntar |
| [cuestionario-contador.md](cuestionario-contador.md) | Validaciones fiscales y contables pendientes (F1, F2, F4, F6, F7, F10, F11, D1, D2), con prioridad y qué depende de cada una |
| [cuestionario-abogado.md](cuestionario-abogado.md) | Validaciones legales pendientes (L1 a L8) de decisiones ya tomadas |
| [licencias.md](licencias.md) | Condiciones de AutoMapper y QuestPDF, y cómo obtener y cargar la clave de AutoMapper |
| [../instalacion-definitiva.md](../instalacion-definitiva.md) | **Procedimiento vigente para el servidor definitivo** (Ruta N, 2026-12-18): compuertas G-1 a G-5, pasos N-01 a N-28, copia externa, custodia, monitoreo, cuentas, carga inicial, reversión y registro de evidencias |
| [preparacion-produccion.md](preparacion-produccion.md) | D1 a D7: decisiones fiscales y legales, servidor, respaldos, migraciones, lista de producción PR-01 a PR-22 y bloqueos del dólar |
| [ultima-tanda.md](ultima-tanda.md) | Decisiones de la última tanda (R-D1 a R-D4, P9, P11 y O-1) y el resultado de su implementación |
| [checklist-infraestructura.md](checklist-infraestructura.md) | Checklist operativo de infraestructura (2026-12-16). Parte A, desarrollo local: instalación, actualización 145 → 164, reversión, esquema, permisos, recuperación de acceso, respaldos y AutoMapper, verificados en Windows, Docker Desktop y bases sintéticas. Parte B, futura instalación real: lo preparado y lo pendiente, con los comandos y los bloqueos, sin bloquear el desarrollo |
| [cierre-residual-operativo.md](cierre-residual-operativo.md) | Cierre residual y preparación operativa (2026-12-16): DEF-15, MON-03, MON-04, OP-04, OP-09, T2-08 y la matriz de brechas de evidencia QA-02, con lo resuelto, lo validado localmente y lo que requiere operación real |
| [estabilizacion-residual.md](estabilizacion-residual.md) | Estabilización residual (2026-12-17): `SimularPlanVenta` con error, BCRA simulado en las regresiones, axe-core fijo, `landmark-unique` en Reportes y notificaciones de Mercado Libre recibidas en modo simulación |

Herramientas de diagnóstico de solo lectura (no reparan nada; cualquier corrección de datos históricos requiere autorización):

| Herramienta | Uso |
|---|---|
| `scripts/sql/diagnostico-unidades-serie.sql` | B5: unidades con número de serie inconsistentes (ventas eliminadas o canceladas, estados contra movimientos y stock) |
| `scripts/sql/documentos-diagnostico-referencias.sql` | B4: referencias inconsistentes de documentos de cliente y emitidos |
| `scripts/documentos/verificar-archivos-documentos-cliente.sh` | B4: archivos faltantes o alterados, con cruce opcional contra un respaldo ([documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md)) |
| `scripts/qa/esquema/` | Comparación del esquema físico de SQL Server con el modelo y las migraciones ([README](../../scripts/qa/esquema/README.md)) |
| `scripts/sql/consulta-cuentas-2fa.sql` | PR-07: cuentas con doble factor activo antes de desplegar |
| `scripts/sql/devoluciones-cambio-aprobadas-consulta.sql` | PR-07 bis (QA-006): devoluciones de cambio aprobadas y salidas manuales posteriores, antes de actualizar una base con operaciones |
| `scripts/sql/p07-verificar-cuentas.sql` | PR-07 y PR-08: cuentas sintéticas activas y cantidad de SuperAdmin operativos (`@Cierre = 1`) |
