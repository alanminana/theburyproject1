# Importación de maestros y Calidad de datos

Estado al 2026-12-24: en `main` desde la PR #435. La importación definitiva y el borrado de la base actual esperan la autorización del propietario (DEC-14). En un servidor nuevo, la importación es el paso N-22 de [la instalación definitiva](../instalacion-definitiva.md).

Sirve para pasar los maestros del sistema anterior (base MARTINEZ) al ERP: categorías, subcategorías, marcas, proveedores, productos y clientes. Después de importar, ayuda a completar lo que falta. Las decisiones del propietario son DEC-01 a DEC-14. Su texto y su evidencia están en `analisis-martinez/decisiones.json`, que va fuera del repositorio.

| Documento | Contenido |
|---|---|
| Este archivo | Piezas, tablas, migraciones, decisiones técnicas y pruebas |
| [procedimientos.md](procedimientos.md) | Importar, reintentar, reimportar y recuperar (recrear la base) |
| [calidad-datos.md](calidad-datos.md) | Reglas, controles en el servidor, pantalla, permisos y planillas de corrección (formato CSV) |

> **Atención: el importador y «Importar planilla» no se mezclan en una misma base.** Para la carga inicial de una base hay que elegir un solo camino: este importador o «Importar planilla» («Importar / Exportar» de cada listado; antes «Subir planilla», Q-43, [docs/planillas](../planillas/README.md)).
> - Lo que crea la planilla no queda vinculado al sistema anterior: no tiene `RegistrosOrigen`. Para un importador posterior es un registro «sin vínculo».
> - Por eso, si se importa después de cargar por planilla, cada código, documento o CUIT real que ya existe es un conflicto y no se importa, y tampoco lo que depende de él (por ejemplo, los productos de una categoría en conflicto).
> - Y los proveedores con CUIT provisional se crean otra vez, duplicados: el CUIT provisional no es una clave.
> - Al revés sí se puede: después de importar, «Importar planilla» encuentra cada registro por su código, su documento o su CUIT real y lo cambia. Un proveedor que quedó con el CUIT provisional se cambia desde la planilla de lo filtrado, en su fila, con su Id: una fila sin Id lo crearía de nuevo.

## Piezas

1. **Paquete de importación**, fuera del repositorio.
   - Es una carpeta reproducible, generada con Python a partir de una copia inmutable del origen.
   - Lleva `manifest.json`, `checksums.sha256`, el contrato `esquemas/paquete-1.0.0.json`, los CSV `normalizados/` y `equivalencias/`, y `inconsistencias/esperadas.csv`. También trae lo que no se importa (`revision-manual/`, `rechazados/`, `excluidos/`) y sus informes.
   - Contiene datos personales: nunca va a git ni a servicios externos. Su README explica cómo regenerarlo, verificarlo y respaldarlo.
2. **Importador** (`Services/ImportacionMaestros/`): un modo del ERP por línea de comandos, `--importar-maestros`, como `--migrate`.
   - Abre y verifica el paquete (`PaqueteMaestros`).
   - Valida, simula o aplica (`ImportadorMaestrosService`), todo el paquete o una parte (`--entidades`, ver [procedimientos](procedimientos.md#importar-de-a-partes)).
   - Crea con los servicios canónicos (`*Service.CreateAsync`) y valida cada fila con el ViewModel del formulario (`Validator.TryValidateObject`), igual que un alta manual.
3. **Calidad de datos** (`Services/CalidadDatos/`, `Controllers/CalidadDatosController.cs`, `Views/CalidadDatos/`):
   - catálogo de reglas, detección continua, pantalla con filtros;
   - avisos en los listados de Clientes, Proveedores y Catálogo;
   - descarga en CSV y corrección con una planilla.
4. **Controles en el servidor** sobre los valores provisionales y los registros inactivos (`RestriccionesOperativas`, `DomicilioRealAttribute`, `ProveedorService`). El detalle está en [calidad-datos.md](calidad-datos.md#controles-en-el-servidor).

## Valores provisionales autorizados

Son los únicos que se aceptan, y solo en su campo (`Helpers/ValoresProvisionales.cs`). Ninguno se extiende a otros campos.

| Valor | Campo | Decisión | Qué pasa |
|---|---|---|---|
| `00000000000` | CUIT del proveedor | DEC-07 | Puede repetirse; los CUIT reales siguen únicos. Se muestra «CUIT pendiente» |
| `SIN DOMICILIO` | Domicilio del cliente | DEC-10 | No se factura ni se emite contrato, pagaré o envío |
| `000` + número | Teléfono | DEC-11 | No se usa para mensajería |
| `PendienteDeterminar` (9) | Condición del cliente frente al IVA | DEC-12 | No se emite comprobante fiscal; nunca se toma como consumidor final |

## Tablas nuevas

Las crea la migración `ImportacionMaestrosYCalidadDatos`.

| Tabla | Para qué |
|---|---|
| `RegistrosOrigen` | Vínculo entre el registro del ERP y su clave en el sistema anterior. Columnas: `SistemaOrigen`, `EntidadTipo`, `ClaveOrigen`, `EntidadId`, `CodigoAsignado`, `HashOrigen`, `DatosOrigen` (JSON con las reglas de origen y, solo en categorías, marcas y productos, los valores originales y normalizados, como el costo original; de clientes y proveedores no guarda valores, para no copiar datos personales ni las notas que no se migran: N-22, 2026-12-25) y `LoteId`. El índice único es (`SistemaOrigen`, `EntidadTipo`, `ClaveOrigen`). Es la base de la idempotencia |
| `ImportacionLotes` | Cada corrida del importador (tipo Inicial) o cada planilla de corrección (tipo Corrección). Registra estado, hash del paquete o del archivo, usuario, inicio y fin, y cantidades |
| `ImportacionLoteItems` | Una fila por registro procesado: acción (crear, vincular, sin cambios, origen modificado, conflicto, rechazado, modificar, error, conflicto de versión, no encontrado), mensaje y cambios antes y después (`CambiosJson`) |
| `InconsistenciasDatos` | Lo que una regla encontró en un registro: regla, campo, gravedad, estado (Abierta o Resuelta), fechas y usuario. Tiene un índice único filtrado: una sola inconsistencia abierta por registro y regla |

## Migraciones

No son todas aditivas: `ProveedorCuitProvisional` recrea el índice único de `Proveedores.Cuit` con un filtro (su `Down` falla si hay más de un CUIT provisional) y `ClienteCondicionIva` agrega una columna obligatoria y la completa con la condición fiscal por defecto de la empresa (con la guarda de `MigracionesGuard`). `ImportacionMaestrosYCalidadDatos` sí es aditiva. El 2026-12-25 se aplicaron a la base local `TheBuryProjectDb` (sin clientes ni proveedores), con respaldo probado y ensayo previo ([compatibilidad-esquema.md](../compatibilidad-esquema.md)).

| Migración | Qué hace | Notas |
|---|---|---|
| `20261224024936_ProveedorCuitProvisional` | El índice único de `Proveedores.Cuit` pasa a tener el filtro `IsDeleted = 0 AND Cuit <> '00000000000'` | El `Down` vuelve al índice anterior. Falla si ya hay más de un proveedor con el CUIT provisional: después de importar, revertir exige antes cargar los CUIT reales o dar de baja esos proveedores |
| `20261224025613_ClienteCondicionIva` | Agrega `Clientes.CondicionIva`. En SQL Server completa los clientes existentes con la condición por defecto de la empresa, la que hasta ahora se imprimía para todos. La traduce como `CondicionesIva.DesdeTexto`: sin espacios de más y sin distinguir mayúsculas ni tildes. Si no se puede traducir, o si la empresa no tiene una cargada, usa 9, «pendiente de determinar» | **En una base con clientes** no se aplica si la condición fiscal por defecto está vacía o no se reconoce, porque todos quedarían pendientes y sin poder facturarse: `MigracionesGuard` detiene el arranque y `--migrate` sin tocar nada, con el mismo SQL de la migración (`ClienteCondicionIva.CondicionDeLaEmpresaSql`). Se carga la condición o se habilita `Database__AllowCondicionIvaPendiente=true` para esa ejecución ([procedimientos.md](procedimientos.md#antes-de-empezar)). La columna queda con DEFAULT 9 en SQL Server. El modelo no tiene valor por defecto y EF siempre envía el valor, así que no interviene: está aceptado en la línea base del comparador de esquema como diferencia cosmética |
| `20261224030518_ImportacionMaestrosYCalidadDatos` | Las cuatro tablas de arriba, sus índices y claves foráneas | — |

## Decisiones técnicas

- **El importador es un modo del ERP y no una herramienta aparte.**
  - Usa los mismos servicios, validaciones, auditoría y reglas que el alta manual: no hay un segundo camino que escriba en la base.
  - Corre sin levantar el servidor web.
  - Para aplicar exige el nombre de la base conectada (`--base`) y el sha256 del `manifest.json` (`--confirmar`), para que nadie importe por error en otra base ni otro paquete.
- **El paquete se verifica entero antes de leer una fila.**
  - Cada archivo tiene que coincidir con `checksums.sha256`, y el `hash_funcional` del manifiesto se recalcula a partir de esos archivos. Así, editar un CSV y regenerar `checksums.sha256` tampoco pasa: el manifiesto es lo que se confirma con `--confirmar`.
  - La clave de origen no puede repetirse en un archivo, y respeta los largos de las columnas de trazabilidad. Una marca sembrada se reutiliza desde una sola fila.
  - Una fila fuera del contrato se rechaza sola y la corrida sigue. Pasa con un obligatorio vacío, un importe con separador de miles (el contrato usa punto decimal y nada más) o un `activo` que no es `SI` ni `NO`.
- **Idempotencia por el registro de origen, no por nombres.**
  - Una clave de origen ya vinculada no se vuelve a crear.
  - Si el `HashOrigen` y el `HashNormalizado` son los mismos, el registro queda sin cambios. Si cambió el origen, o si cambió cómo lo importa el paquete (una decisión nueva), se informa «origen modificado» y no se pisa lo que se corrigió en el ERP.
  - Un código o un CUIT real que ya usa otro registro sin vínculo es un conflicto: no se crea nada y no se asume que sea el mismo registro.
  - Las marcas sembradas (SAM, LG, WHI) se reutilizan solo con la equivalencia declarada en el paquete.
- **Transacción por lote de 100 filas, con `sp_getapplock` exclusivo durante toda la corrida.**
  - El bloqueo es de sesión y sin espera: una segunda importación sobre la misma base se rechaza.
  - El bloqueo se libera al terminar, también si la corrida falla.
  - Las altas, sus registros de origen y su revalidación se confirman juntas. Las cantidades del informe se suman recién al confirmar cada lote.
  - Si un lote falla, se revierte entero y la corrida se detiene con el estado `Fallido`. Volver a correr sigue donde quedó. Una cancelación también deja el estado `Fallido`, nunca «en curso».
  - Un servicio puede rechazar la fila con una regla de negocio, por ejemplo el mismo CUIL en otro cliente; en ese caso la corrida sigue. Una falla de la base no, aunque EF la envuelva en la misma excepción (deadlock, conexión caída): revierte el lote.
- **Sin datos personales en la consola ni en el informe.**
  - Durante `--importar-maestros`, los logs de los servicios de dominio se filtran a advertencias, porque cada alta de cliente registra su documento.
  - El informe no copia los mensajes de los servicios, que pueden nombrar a otro cliente. Muestra la acción, y el mensaje completo queda en el ítem del lote.
- **`simular` corre todo dentro de una transacción que siempre se revierte**, incluido el lote. `validar` no abre ninguna transacción ni escribe nada.
- **La corrección por planilla no usa applock.**
  - Cada fila lleva una firma: Data Protection sobre la entidad, el Id y una huella (SHA-256) de los valores de las columnas editables al descargar. Si al subirla esos valores ya no son los mismos, la fila se informa como «cambió después de descargar». Un cambio en otro dato no invalida la fila; por ejemplo, un movimiento de stock, que sí cambia la `RowVersion`.
  - Al aplicar se vuelve a comparar la huella, y el servicio de cada maestro controla la `RowVersion` al guardar.
  - La vista previa se reclama una sola vez con un `UPDATE` condicional (`Simulado` → `EnCurso`): dos «Aplicar» simultáneos no aplican dos veces.
  - Si otro usuario cambia el registro entre la vista previa y la aplicación, esa fila queda «conflicto de versión» y el resto se aplica.
  - Un applock serializaría a todos los usuarios sin agregar ninguna garantía.
- **La detección es derivada y nunca hace fallar un guardado.**
  - `AppDbContext.SaveChangesAsync` junta los clientes, proveedores, productos, categorías y marcas tocados por cualquier camino (`Data/CalidadDatosAlGuardar.cs`). Solo cuenta un cambio en una propiedad que mira alguna regla: guardar el saldo o el stock no revalida.
  - Sin transacción del llamador, se revalida al terminar el guardado. Dentro de una transacción (un cobro, una confirmación de venta), la revalidación espera a que se confirme y corre con un contexto y una conexión propios. Así no alarga ni bloquea esa transacción; si se revierte, no se revalida nada.
  - Si la revalidación falla, queda en el log y el guardado del negocio sigue: nunca lanza después de un guardado confirmado. La próxima revisión integral lo corrige.
  - Un duplicado abierto solo se vuelve a evaluar si dejó de serlo. Así, guardar un registro no reescribe todos los duplicados abiertos de la tabla.
  - El importador y la planilla de corrección la suspenden: el importador revalida por lote, y la planilla una sola vez, al final, con lo aplicado.
- **Una inconsistencia solo se resuelve al revalidar.** No hay «marcar como resuelta» a mano, porque no se autorizó un mecanismo de excepciones.
- **Un cliente o un producto inactivo no inicia una operación nueva por ningún camino.** Eso incluye editar una venta para pasarla a un cliente inactivo o para agregarle un producto inactivo, y convertir en venta la cotización de un cliente que quedó inactivo. Lo que una venta ya tenía se conserva, y confirmar o facturar una venta ya iniciada no se bloquea.
- **Ninguna corrección de Calidad de datos cambia el estado comercial.** La planilla de corrección (Calidad de datos › Corregir) nunca toca `Activo`, límites ni puntaje de crédito, saldos ni permisos, y nunca crea registros. Inactivo es un estado comercial (DEC-04, DEC-07 y DEC-08), no una inconsistencia. Esto vale para esa planilla: «Subir planilla», en las Planillas de cada maestro, sí crea registros y cambia el «Estado» (Q-43), con su vista previa, todo junto o nada, y su deshacer.
- **Ubicación de la pantalla: Configuración › Datos y documentos › «Calidad de datos».** Es una herramienta de administración de datos. La tarea diaria se resuelve desde los avisos de cada listado, que llevan a la pantalla ya filtrada.
- **CSV canónico `Helpers/CsvErp`**, promovido desde Devoluciones. Escribe UTF-8 con BOM, separa con `;` y neutraliza fórmulas (CWE-1236). Lo usan Devoluciones, Diferencias de cambio y Calidad de datos, con la misma salida que antes.
- **Decisiones del propietario del 2026-12-24:**
  - sin domicilio real no se factura: el control rige también para la facturación, además de contrato, pagaré y envío;
  - el costo pendiente no bloquea una venta: es un aviso.

## Pruebas

| Qué | Dónde |
|---|---|
| Paquete: un archivo alterado, un CSV editado con `checksums.sha256` regenerado o una clave de origen repetida hacen que no se importe nada | `TheBuryProyect.Tests/Integration/ImportadorMaestrosTests.cs`, con un paquete sintético de `Helpers/PaqueteMaestrosSintetico.cs` |
| Importador: validar, simular sin escribir, aplicar, segunda corrida, origen modificado, conflicto, falla a mitad de un lote y reintento, filas fuera del contrato, fallas de la base que no se toman por un rechazo | Mismo archivo, sobre SQLite |
| Reglas, revalidación (incluida la que espera a la transacción y la que no corre por un cambio ajeno a las reglas) y controles en el servidor | `EvaluadorCalidadTests`, `ValoresProvisionalesTests`, `CalidadDatosServiceTests`, `CalidadDatosRevalidacionTests`, `RestriccionesOperativasTests` y las pruebas de Cliente, Proveedor, Cotización (`Convertir_ConClienteInactivo_NoCreaVenta`), edición de venta (`VentaDetalleSnapshotProductoTests`), Contrato y comprobante fiscal |
| Planilla de corrección: firma, huella, permisos (también el de ver el maestro), conflicto de versión, fórmulas, Windows-1252, celda demasiado larga, archivos malformados, vista previa ajena, descartar, compra con IVA y gastos | `Integration/CalidadDatosCorreccionHttpTests.cs`, `Unit/PlantillasCorreccionTests.cs`, `Unit/CsvErpTests.cs` |
| Esquema en SQL Server | `EsquemaSqlServerTests` con `QA_ESQUEMA_SQL`, contra un SQL Server descartable en loopback |
| Condición fiscal al migrar | `CondicionIvaMigracionTests` (el motivo) y `CondicionIvaMigracionSqlServerTests` con `QA_ESQUEMA_SQL`: el SQL de la migración traduce igual que `CondicionesIva.DesdeTexto`, y una base con clientes y sin condición reconocida no se migra salvo que se cargue o se permita |
| Paquete real | `simular` y `aplicar` dos veces sobre bases LocalDB descartables, borradas al terminar. Valida el applock, el índice filtrado del CUIT y la idempotencia con el volumen real |

Las pruebas automatizadas usan solo datos sintéticos. CUIT de ejemplo: `30123456781` y `20123456786`.

### Ensayo del paquete vigente (2026-12-25)

Paquete regenerado el 2026-12-25 con las decisiones delegadas por el propietario (`docs/cierre-final/decisiones-cierre-integral.md`, Q-18 y Q-19): `hash_funcional` `e84690ac…`, sha256 de `manifest.json` `f96cf794…`. `verificar.py` terminó con «VERIFICACIÓN CORRECTA». Quedan pendientes solo las revisiones registro por registro: N-15, N-16, P5 y P6.

Lo corrió `--migrate` → `validar` → `simular` → `aplicar` → `aplicar` otra vez, en modo Staging, sobre una base LocalDB nueva y descartable (borrada al terminar):

| Control | Resultado |
|---|---|
| Filas por entidad | categorías 82, subcategorías 410, marcas 243 (240 nuevas y 3 sembradas vinculadas), proveedores 152 (25 activos), productos 1863 (724 activos), clientes 3334 (430 activos). Coinciden con `manifest.json` → `cantidades`. 0 errores, 0 conflictos y 0 avisos |
| Segunda corrida | todo «sin cambios» |
| Inconsistencias | las 12 reglas esperadas coinciden con las detectadas: ninguna sobra y ninguna falta |
| Importes | suma de precios de venta $ 283.685.944,00 y de compra con IVA $ 180.104.815,73, iguales en el paquete y en la base. Los productos con marca (1863) y con subcategoría (1770) también coinciden |
| Datos personales en `RegistrosOrigen` | 0 registros de clientes o proveedores con valores originales o normalizados |
| Integridad | `DBCC CHECKDB` sin errores |
| Restauración | respaldo con `CHECKSUM`, `RESTORE VERIFYONLY`, restauración con otro nombre: los mismos conteos y sumas, y `CHECKDB` sin errores |

Falta lo de la importación definitiva (T12): servidor instalado, autorización del propietario, grilla de cupos cargada (Q-20) y la baja de las categorías sembradas `ELEC` y `FRIO` (Q-21).
