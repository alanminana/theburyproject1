# Dolarización de precios y costos — relevamiento y diseño

Fecha: 2026-11-28 · Base: `main` `5823ce82` · Rama: `task/dolarizacion-20261128`

Estado: **Fase 0 (este documento) y Fase 1 (cotizaciones) implementadas.** Las fases 2 a 4 son propuesta: no se
modificó ningún cálculo, precio, costo, deuda ni regla fiscal. Las decisiones abiertas están en
[decisiones-pendientes.md](decisiones-pendientes.md).

## 1. Estado inicial

- `main` local igual a `origin/main` (`5823ce82`, PR #384). Una sola PR abierta: #383 (firewall), ajena a esta tarea.
- El checkout principal tiene cambios ajenos sin commit (`.claude/settings.local.json`, `.agents/`, `.codex/`): no se tocaron.
- Hay trabajo visual en paralelo (siguiente módulo: Proveedores, Compras, CxP y Tesorería, laboratorio en `:5323`).
- No existía ningún concepto de moneda extranjera ni de tipo de cambio. «Cotización» en el código significa presupuesto de venta
  y `TipoCambio` es el tipo de ajuste de los cambios masivos; por eso lo nuevo usa el prefijo `Dolar` / `Moneda`.

## 2. Entorno aislado

| Elemento | Valor |
|---|---|
| Worktree | `D:\git\theburyproject1-dolarizacion` |
| Base | LocalDB `TheBuryDolar_dev` (nueva, solo datos de prueba) |
| Puerto de laboratorio | 5330 |

El worktree comparte el `UserSecretsId` con el checkout principal, cuyos secretos apuntan a la base real. Además de fijar
`ConnectionStrings__DefaultConnection`, la copia de laboratorio se marca con el archivo local `.laboratorio-dolarizacion`
(ignorado por Git; crearlo vacío en la raíz del worktree). Con la marca, [LaboratorioGuard](../../Data/LaboratorioGuard.cs)
solo admite `TheBuryDolar_dev` en `(localdb)\MSSQLLocalDB` y entorno Development: aborta el arranque con cualquier otra cadena
y rechaza cada conexión a otra base, también con `dotnet ef … --connection`, incluida `master`. Por eso la base del
laboratorio se crea una vez por fuera: `sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "CREATE DATABASE TheBuryDolar_dev"`.
Sin la marca no cambia nada.
Límites: cubre la aplicación y el CLI de EF; no cubre herramientas externas como `sqlcmd`, y borrar la marca la desactiva.

## 3. Arquitectura monetaria actual

**Fuentes de verdad vigentes**

| Dato | Dónde vive |
|---|---|
| Precio de venta base | `Producto.PrecioVenta` |
| Costo real | `Producto.PrecioCompra` (ya incluye `CostoEnvio`, `PercepcionesCompra`, `OtrosCostosCompra`) |
| Precio y costo por lista | `ProductoPrecioLista.Precio` / `.Costo`, con vigencias y `EsVigente` |
| Envío y armado | `ServicioVentaPrecio.Precio` / `.Costo` |
| Resolución para vender | `PrecioVigenteResolver`: lista pedida o predeterminada activa; si no hay, precio base |

**Puntos de escritura de precios y costos vigentes**

| Servicio | Operación |
|---|---|
| `ProductoService` | alta y edición de producto |
| `PrecioHistoricoService` | revertir un cambio (costo y precio base) |
| `PrecioService` | cambio directo y su reversión; precio manual de lista; aplicar y revertir lote |
| `ServicioVentaPrecioService` | precio y costo de envío y armado |

No hay importación de precios por Excel/CSV ni precios sembrados.

**El resolver no cubre todo.** Leen las columnas directamente, sin pasar por él: pedidos de compra (precarga del costo),
movimientos de stock (costo de la línea), costo congelado en ventas, conversión de presupuestos y pedidos de Mercado Libre,
catálogo, listas, alertas de stock, Dashboard, reportes, márgenes y publicaciones de Mercado Libre, filtros por rango de
precio y varios scripts del navegador (`venta-create.js`, `cotizacion-simulador.js`, `producto-*-modal.js`,
`lista-precio-ayuda.js`).

**Qué se congela y qué se recalcula**

- Factura, contrato y documentos usan los importes guardados en la venta: no releen el precio actual.
- La venta fija precio, IVA y costo al **crearse y al editarse** (`VentaService`, `AplicarPrecioVigenteADetallesAsync`).
  La confirmación no vuelve a fijarlos.
- El presupuesto guarda `PrecioUnitarioSnapshot`; al convertir se usa ese precio salvo que se pida el actual.
- Si una venta antigua no tiene costo congelado, `ReporteService` y `VentasNetas` usan el costo **actual** del producto.
- Recibir una orden de compra actualiza stock y estado, **no** el costo del producto.

## 4. Componentes afectados

| Área | Impacto con dolarización activa | Fase |
|---|---|---|
| Productos, costos, listas, vigencias | referencia en USD; ARS derivado | 2 |
| Cambios directos, lotes, historiales, reversiones | necesitan saber la moneda de cada valor guardado; una reversión no puede restaurar pesos como dólares | 2 |
| Márgenes y rentabilidad | se conservan si precio y costo usan la misma cotización | 2 |
| Envío y armado | entran o no según decisión D-05 | 2 |
| Ventas | congelar cotización usada; no cambiar importes en silencio al editar | 3 |
| Presupuestos y PDF | agregar trazabilidad; sin cambiar vigencia ni regla de conversión | 3 |
| Compras y proveedores | siguen en ARS; la precarga del costo usa la proyección en ARS | 3 |
| Stock y valuación | movimientos y promedio en ARS históricos; valuación actual con la proyección | 3 |
| Reportes y Dashboard | separar histórico en ARS de valuación actual; corregir la dependencia del costo actual (D-09) | 3 |
| Mercado Libre | publica en ARS; el webhook publica solo si la sincronización automática está activa | 3 |
| Caja, tesorería, facturación, IVA, CriterioFiscalV2 | sin cambios: siguen en ARS sobre importes congelados | — |
| Créditos, cuotas, mora, punitorios, acuerdos, cupos | modalidad USD solo en fase 4 | 4 |
| Caché y procesos automáticos | no hay caché de precios; nuevo proceso de cotizaciones | 1 |

## 5. Modelo de datos

### Implementado (migración `Moneda_CotizacionesDolar`, solo agrega tablas)

| Tabla | Contenido |
|---|---|
| `ConfiguracionesMoneda` | fila única (restricción `Id = 1`): modo, automática, fuente, frecuencia, antigüedad máxima, variación máxima. Nace en **modo pesos** y sin automática |
| `CotizacionesDolar` | historial: serie, fuente, origen, compra y venta `decimal(18,4)`, fecha del dato, registro, última verificación, vigencia de la carga manual, motivo, usuario |
| `IntentosActualizacionDolar` | bitácora de consultas, errores y valores retenidos |

### Propuesto para la fase 2 (requiere aprobar D-01)

- Referencias en `decimal(19,8)`: `Producto.PrecioVentaUsd` / `PrecioCompraUsd` y `ProductoPrecioLista.PrecioUsd` / `CostoUsd`
  (y, según D-05, envío y armado). Con 8 decimales la ida y vuelta ARS → USD → ARS al centavo es exacta para cotizaciones
  menores a $1.000.000, incluso en precios de centavos.
- `ConversionMonetaria` (identificador, tipo activación / revaluación / reversión, cotización usada, estado, usuario, motivo,
  cantidades, huella de la vista previa) y `ConversionMonetariaItem` (registro, campo, valor ARS anterior, USD, ARS resultante).
- `ConfiguracionesMoneda.CotizacionAplicadaId`: todas las columnas ARS corresponden siempre a **una** cotización identificada.
- Marca de moneda de referencia en `PrecioHistorico`, `CambioPrecioDetalle` y `PriceChangeItem`.
- Fase 3: cotización aplicada y precio unitario en USD congelados en el detalle de venta y de presupuesto.

## 6. Estrategia de dolarización y reversión

**Recomendación: el USD es la fuente de verdad y las columnas ARS actuales pasan a ser una proyección calculada.**

- `ARS = redondear(USD × cotización aplicada)`. Siempre desde el USD, nunca desde el ARS anterior: no hay acumulación.
- Cada cambio de cotización aplicado recalcula la proyección en una transacción y registra la cotización usada.
- Los lectores actuales siguen leyendo pesos correctos sin modificarse; no queda ningún punto que pueda mostrar dólares como pesos.
- Con el modo activo, todos los puntos de escritura deben pasar por un único servicio que reciba USD y derive ARS.
  Una prueba de arquitectura debe impedir escrituras directas nuevas.

Alternativa descartada: guardar USD en las columnas actuales y convertir al leer. Obliga a corregir todos los lectores
del punto 3, incluidos reportes y JavaScript, y una sola omisión muestra o cobra un importe en dólares como pesos.

**Activación:** vista previa (cantidades, valores antes y después, cotización) → confirmación con la huella de la vista previa
(si algo cambió, se rechaza) → permiso propio → transacción única con bloqueo exclusivo (`sp_getapplock`, ya usado en el
proyecto) → validación de integridad antes de confirmar → modo = dolarizado. Activar estando dolarizado se rechaza.

**Reversión comercial:** mismo proceso, con la cotización vigente al desactivar: `ARS = redondear(USD × cotización)`.
Conserva los USD en el historial de la conversión. No toca ventas, deudas, caja, comprobantes ni créditos en USD.

**Recuperación técnica** (cosa distinta): una conversión que falla no deja efecto porque es una sola transacción. Para deshacer
una conversión ya confirmada por error se restauran los valores exactos de `ConversionMonetariaItem`, solo si ningún
registro cambió después; no usa la cotización actual.

## 7. Integración con las APIs

Verificado el 2026-11-28 contra los endpoints y la documentación pública.

| | DolarAPI (principal) | Bluelytics (alternativa) |
|---|---|---|
| Consulta usada | `GET /v1/dolares` (oficial y blue en una petición) | `GET /v2/latest` |
| Valores ese día | oficial 1575 / 1625 | oficial 1575 / 1625 |
| Fecha del dato | una por serie | una sola para todas |
| Límite publicado | sin máximo numérico; recomienda una consulta cada 3 h por serie | no publica límite |
| Uso de datos | permitido citando la fuente; algunas series son de terceros | CC BY 4.0, citando la fuente |
| Garantías | ninguna: informativo, puede suspenderse sin aviso | ninguna |
| Procedencia del oficial | **la documentación se contradice**: la página del oficial cita Ámbito y el README cita DolarHoy | mediana de varios medios; para el oficial, billete del Banco Nación o Ámbito |

Ninguna es una publicación del BCRA ni del Banco Nación. La elección de fuente es la decisión D-12.

**Comportamiento implementado**

- Solo el servidor consulta; el navegador y las ventas leen la base.
- Timeout de 8 s, un reintento solo ante red, timeout o 5xx; respuesta limitada a 64 KB; `User-Agent` genérico.
- Se rechazan valores nulos, negativos, fuera de rango, vendedor menor que comprador, fecha futura y datos más viejos que el último.
- Un salto del oficial mayor al límite (15 % inicial) queda **retenido** hasta que un usuario lo confirme (24 h).
- Ante cualquier falla se conserva la última cotización válida, se registra y se notifica a SuperAdmin y Administrador
  (una vez por cambio de estado).
- Nunca cambia de fuente por su cuenta.
- Automática desactivada por defecto; frecuencia inicial 180 min (mínimo 60). Tras un error reintenta a los 30 min.
- Una consulta simultánea se rechaza (candado en el proceso); un índice único impide duplicar una publicación.
  Las consultas pedidas por un usuario tienen 1 min de espera.
- La base persistida es la caché: no hay otra capa que invalidar.
- El blue es informativo: ningún cálculo lo lee y su falla no afecta al oficial.

**Política de carga manual (implementada, a aprobar en D-12)**

1. Requiere motivo y vigencia explícita: hasta una fecha y hora (Argentina) o hasta que se quite.
2. Mientras rige, tiene prioridad: las automáticas se registran pero no la reemplazan.
3. Al vencer o quitarse, rige la última automática de la fuente configurada. Si esa fuente no tiene datos, se conserva la
   carga vencida por fecha, marcada como desactualizada; una carga **quitada** no vuelve a usarse (queda «sin cotización»).
4. Una carga nueva reemplaza a la anterior; el historial no se borra. Las cargas se procesan de a una, también entre instancias
   (bloqueo de aplicación en SQL Server tomado antes de validar): la segunda se valida contra la primera. La base admite una
   sola carga abierta.
5. Si difiere más que el límite respecto de la cotización efectiva, exige confirmación explícita.

La antigüedad máxima inicial es 96 h porque el oficial no publica fines de semana ni feriados.

**Permisos:** `moneda.view`, `moneda.updaterate` (SuperAdmin y Administrador) y `moneda.configure` (SuperAdmin).
La activación y la reversión tendrán un permiso propio en la fase 2. La tarjeta del Dashboard la ve quien ve el Dashboard.

**Operación:** el servidor necesita salida HTTPS a `dolarapi.com` o `api.bluelytics.com.ar` solo si se usa la consulta.

## 8. Riesgos

| # | Riesgo | Mitigación propuesta |
|---|---|---|
| R1 | Un punto lee o escribe un precio sin la conversión | proyección en ARS (§6) y prueba de arquitectura sobre las escrituras |
| R2 | Editar una venta pendiente cambia su total en silencio | D-06 |
| R3 | La rentabilidad histórica cambia con el dólar en ventas sin costo congelado | D-09 |
| R4 | Aplicar un lote con vigencia futura cierra ya el precio actual y el resolver cae al precio base (existente) | D-08 |
| R5 | Cambio directo sobre una lista sobrescribe el precio base y su reversión no restaura la lista (existente) | resolverlo antes de convertir o excluirlo expresamente |
| R6 | Las reversiones comparan el precio actual con el guardado; una revaluación rompe la igualdad | comparar en la moneda de referencia |
| R7 | Mercado Libre publica solo si la sincronización automática está activa | D-11 |
| R8 | El redondeo sugerido de listas (a 100) arruinaría valores en USD | separar redondeo de referencia y comercial |
| R9 | Fuente externa sin garantías ni acuerdo de servicio | última válida, carga manual, retención de saltos |
| R10 | Un salto cambiario real queda retenido hasta que alguien lo confirme | notificación y pantalla de confirmación; límite configurable |
| R11 | Candado solo dentro del proceso: dos instancias podrían consultar a la vez | hoy hay una instancia; el índice único evita duplicados |

## 9. Decisiones

Ver [decisiones-pendientes.md](decisiones-pendientes.md): D-01 a D-14 aprobadas el 2026-11-28; C-00 a C-15 pendientes.

## 10. Plan

| Fase | Contenido | Condición para empezar |
|---|---|---|
| 0 | relevamiento y diseño | hecho |
| 1 | cotizaciones, historial, configuración, Dashboard | implementada en esta rama |
| 2 | modelo en USD, servicio único de escritura, conversión, revaluación y reversión con vista previa; inventario y listas | implementada, solo laboratorio: [fase-2.md](fase-2.md) |
| 3 | ventas, presupuestos, compras, devoluciones, reportes, Mercado Libre | implementada, pendiente de aprobación integral: [fase-3.md](fase-3.md) |
| 4 | créditos referenciados en USD | C-01 a C-15, validadas con contador y asesor legal. No se habilita en producción sin eso |
| 5 | pruebas de integración, concurrencia sobre SQL Server y navegador; revisión de Codex; PR por tanda | continua |

Se propone una PR por tanda coherente: Fase 1; Fase 2; Fase 3; Fase 4.
