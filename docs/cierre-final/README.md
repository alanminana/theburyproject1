# Cierre integral final (diciembre de 2026)

Documentos del cierre técnico, funcional y operativo. No se inicia otra modernización: se corrigen los defectos conocidos, se prepara la aceptación del propietario y se planifica la puesta en producción.

| Documento | Contenido |
|---|---|
| [aceptacion-propietario.md](aceptacion-propietario.md) | C1 a C6: recorrido visual, dispositivos físicos, accesibilidad, impresión, Mercado Libre real y licencias |
| [preparacion-produccion.md](preparacion-produccion.md) | D1 a D7: decisiones fiscales y legales, servidor, respaldos, migraciones, despliegue con piloto y bloqueos del dólar |
| [previsualizacion.md](previsualizacion.md) | B6: instancia propia para revisar una versión con datos sintéticos |
| [ultima-tanda.md](ultima-tanda.md) | Decisiones tomadas pendientes de implementar en la última tanda (R-D1 a R-D4, P9, P11 y O-1) |

Herramientas de diagnóstico de solo lectura (no reparan nada; cualquier corrección de datos históricos requiere autorización):

| Herramienta | Uso |
|---|---|
| `scripts/sql/diagnostico-unidades-serie.sql` | B5: unidades con número de serie inconsistentes (ventas eliminadas o canceladas, estados contra movimientos y stock) |
| `scripts/sql/documentos-diagnostico-referencias.sql` | B4: referencias inconsistentes de documentos de cliente y emitidos |
| `scripts/documentos/verificar-archivos-documentos-cliente.sh` | B4: archivos faltantes o alterados, con cruce opcional contra un respaldo ([documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md)) |
| `scripts/sql/consulta-cuentas-2fa.sql` | D6: cuentas con doble factor activo antes de desplegar |
