# Instancia de previsualización (B6)

Una copia del ERP para que el propietario revise una versión (un commit candidato, una rama o `main`) sin tocar su ERP local ni su base. Todo es propio de la previsualización:

| Recurso | Valor | Por qué |
|---|---|---|
| Código | Worktree `..\theburyproject1-previsualizacion`, sin rama, en el commit pedido | No cambia el checkout principal ni los worktrees de trabajo |
| Base | `TheBuryProject_Preview` en LocalDB, con datos sintéticos | El script se niega a usar una base que no termine en `_Preview` o un servidor que no sea local |
| Puerto | 5288, abierto como `http://preview.localhost:5288` | Otro puerto y otro nombre de host: las cookies no se mezclan con el ERP local (18787) ni con el clon de QA (5199) |
| Red | Solo `127.0.0.1` | Nadie fuera del equipo puede entrar. Los celulares se conectan como indica «Dispositivos físicos» |
| Archivos | `keys\`, `wwwroot\uploads\` y `App_Data\` del worktree | No lee los tokens cifrados ni los documentos del ERP local |
| Seguridad del navegador | CSP en Enforce | Igual que producción |

## Requisitos

- .NET 10 SDK, SQL Server LocalDB y `sqlcmd` (los de [desarrollo-local.md](../desarrollo-local.md)).
- Memoria: **al menos 4 GB libres** para iniciarla; el script lo comprueba y no arranca con menos. Preparar compila la aplicación y el proyecto de pruebas (para sembrar datos): hacerlo sin otras compilaciones ni pruebas en curso.

## Uso

```powershell
# 1. Preparar (una vez por versión): worktree, compilación, base, migraciones y datos sintéticos.
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Preparar -Ref origin/main
#    Un commit candidato que todavía no está en GitHub también sirve: -Ref 8386d5fb.
#    Una rama: -Ref origin/task/<rama>. Sin datos sintéticos: -SinDatos.

# 2. Iniciar con el criterio fiscal de producción (V2) y dejarla en segundo plano:
$env:Fiscal__CriterioV2Desde = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Iniciar

# 3. Ver el estado o detener:
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Estado
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Detener
```

**Por qué el paso 2 define `Fiscal__CriterioV2Desde`.** Producción tiene `FISCAL_CRITERIO_V2_DESDE` en su `.env` (criterio fiscal V2 desde la instalación: redondeo comercial a pesos y descuento por efectivo solo sobre productos). Sin esa variable la previsualización usa el criterio anterior (V1) y los totales de algunas ventas difieren en centavos de los de producción. El log lo confirma al arrancar: `CriterioFiscal vigente en este proceso = V2`. Usar siempre la misma fecha en los reinicios: una venta conserva el criterio con el que nació.

Abrir `http://preview.localhost:5288`. Usuarios de prueba (solo existen en esta base): `administrador` / `Admin123!`, `gerente` / `Gerente123!`, `vendedor` / `Vendedor123!`, `cajero` / `Cajero123!`, y `repositor`, `tecnico` y `contador` con la misma regla (`Repositor123!`, `Tecnico123!`, `Contador123!`).

Para pasar a otra versión: Detener, Preparar con el nuevo `-Ref` (aplica las migraciones nuevas a la base de previsualización y vuelve a sembrar sin duplicar) e Iniciar. Los datos cargados a mano se conservan.

## Qué hace y qué no

- **Preparar** se niega si la instancia está en ejecución, si el worktree tiene cambios o una rama, o si la carpeta existe y no es un worktree del repositorio. Crea la base solo si no existe. Aplica migraciones **solo** a la base de previsualización (en Development, que además crea los usuarios de prueba) y siembra el dataset E2E versionado (`TheBuryProyect.Tests/E2ESeeding/`, idempotente).
- **Iniciar** arranca la DLL compilada en `bin\preview` con `Database:InitializeOnStartup=false` y deja el PID en `bin\preview.pid`, el log en `bin\preview.log` y los errores en `bin\preview.err`.
  Conviene ejecutarlo desde una consola: si su salida se redirige (`>` o `|`), el comando no vuelve hasta detener la instancia, porque la aplicación hereda esa salida.
- **Detener** detiene solo el proceso registrado y solo si su línea de comandos es la de esta instancia (un PID reutilizado por otro programa no se toca).
- Los servicios en segundo plano (mora, alertas, vencimiento de cotizaciones, documentos) actúan sobre la base de previsualización mientras la instancia esté viva. Mercado Libre no tiene cuenta conectada.
- No aplica migraciones a otra base, no descarta cambios, no cambia de rama y no se conecta a producción.

## Dispositivos físicos

La instancia escucha solo en `127.0.0.1`: un celular o una tableta no la alcanzan directamente. El propietario decidió probar los dispositivos antes de la puesta en producción, sobre esta previsualización: un Android se conecta por cable sin abrir la red, y el resto por la red local durante unas horas, con autorización en el momento. Procedimiento y casos: [dispositivos-fisicos.md](dispositivos-fisicos.md).

## Aceptación preliminar en curso (2026-12-15)

| Dato | Valor |
|---|---|
| Versión | Candidato `8386d5fb` (consolidado del cierre integral final), preparado el 2026-12-15 |
| Criterio fiscal | V2 desde `2026-12-15T18:05:41Z`. Reiniciar con esa misma fecha |
| Migraciones | 164 |
| Instancia | En ejecución al cerrar este documento, PID en `bin\preview.pid` del worktree de la previsualización. Detenerla con `-Accion Detener` cuando termine la revisión |

Datos representativos cargados desde la aplicación, además del dataset sintético (55 clientes, 50 créditos, 141 cuotas, 4 cajas, 18 cotizaciones):

| Módulo | Dato | Dónde verlo | Para probar |
|---|---|---|---|
| Inventario | «Heladera No Frost 360 L» (`ACEPT-HEL360`, 21 %), con número de serie: unidades `SN-HEL360-0001` a `0003` en stock | `/Producto/Unidades/7` | Venta con unidad, trazabilidad |
| Inventario | «Notebook 15 pulgadas» (`ACEPT-NB15`, 10,5 %), stock 4, mínimo 2 | Catálogo | Alícuota distinta de 21 %, alerta de stock al vender 3 |
| Ventas | `VTA-202612-000003`: Ana Martinez, notebook + ventana, efectivo, $782.000, factura B `FA-B-202612-000001`. **Emitida con V1**, antes de activar V2 | `/Venta/Details/4` | Comprobante, devolución |
| Ventas | `VTA-202612-000004`: Isabel Roldan, heladera, tarjeta en 3 cuotas. **Quedó en cotización sin confirmar** por O-1, ya corregido (en una previsualización nueva se confirma) | `/Venta/Details/5` | O-1 |
| Devoluciones | `DEV-202612-000001` sobre la venta anterior: una ventana, nota de crédito, **pendiente de aprobar** | Devoluciones | Aprobar: genera la nota de crédito y mueve el stock |
| Créditos | Cobro de la cuota 1 del crédito `E2E-0db18246-NoAptoPunitorio` por transferencia: $1.000 + recargo del 5 % = $1.050 | `/Credito/PagarCuota/6` | Recibo con desglose |
| Clientes | Isabel Roldan: DNI **verificado** y recibo de sueldo **pendiente** | `/DocumentoCliente?clienteId=2` | Verificar, rechazar, reemplazar |
| Tickets | Ticket 1 con un PDF adjunto, pendiente | `/Ticket` | Cambiar estado, ver adjunto |
| Precios | Lista «Contado mostrador» (`CONT-MOST`), margen 45 %, no predeterminada | `/ListaPrecio` | Precios por lista y cambios por lote sin afectar Ventas |
| Cajas | Cierre 1: caja del cajero, faltante de $500 justificado. Siguen abiertas las del administrador y el gerente; la caja 4 está libre | `/Caja/DetallesCierre/1`, `/Caja` | Arqueo, historial, abrir turno |

**O-1. Venta con tarjeta en cuotas que no se confirmaba (corregido en la [última tanda](ultima-tanda.md), `5f0fe947`).** Con la tarjeta sintética «E2E Tarjeta Planes», configurada «con interés» pero sin tasa mensual porque el recargo sale de sus planes, «Confirmar Mi Venta» crea la venta y no la confirma, y completarla desde Editar muestra «La tarjeta con interés no tiene tasa configurada». Así se comportaba en la base de la aceptación preliminar. Corrección y prueba en la ficha de [aceptacion-propietario.md](aceptacion-propietario.md#ficha-del-defecto-o-1-corregido-en-la-última-tanda); se vuelve a verificar con las tarjetas reales.

## Prueba

Ensayada el 2026-12-15 sobre `e7e37db1` (`origin/main`): Preparar creó la base con 164 migraciones y el dataset sintético (17 clientes, 6 productos, 2 cajas, 8 usuarios); Iniciar respondió 200 en el login de `http://preview.localhost:5288` con CSP Enforce; Estado y Detener funcionaron y el puerto quedó libre. Una carpeta `..\theburyproject1-preview` ajena (clon independiente) existía en el equipo: el script se negó a usarla, por eso el worktree por defecto es `..\theburyproject1-previsualizacion`.

Segunda corrida, el 2026-12-15 sobre la rama del cierre (`9c317d1d`): Preparar tardó 1,5 minutos (compilación incremental). Iniciar se negó con 3,0 GB libres, como corresponde, y arrancó con 6,2 GB; la instancia usa unos 370 MB. Se usó para validar en pantalla la recepción de órdenes de compra y la configuración del crédito de una venta.

Tercera corrida, el 2026-12-15 sobre el candidato `8386d5fb` (un commit local, sin publicar): Preparar tardó 1,3 minutos con siembra 2/2; Iniciar con `Fiscal__CriterioV2Desde` arrancó con V2. Sobre esa base corrieron, en solo lectura, el comparador de esquema (0 diferencias nuevas, 163 conocidas), el diagnóstico de unidades con número de serie (13 controles en 0), la consulta de cuentas con 2FA (0 filas), los invariantes financieros (14/14) y `p07-verificar-cuentas.sql`, que falla como corresponde en una base de prueba (7 cuentas sintéticas activas y un solo SuperAdmin).

## Datos para probar compras y crédito

Punitorios y mora: la base trae los del juego de datos de prueba (punitorio 10 % cada 20 días con 5 días de gracia, y gracia de mora de 3 días), no los aprobados (criterio 9: 0 % / 30 días / gracia 12, y gracia de mora 12; [criterios-operativos.md](criterios-operativos.md)). Sirven para ver el desglose del punitorio en el recibo, no sus importes. Para ver el comportamiento aprobado se cargan por pantalla (Configuración de pagos → Punitorios; Mora → Configuración), solo en esta base sintética. En el servidor se cargan en N-21 y los exige `verificar-servidor.sh --cierre` ([instalacion-definitiva.md](../instalacion-definitiva.md)).

El dataset no trae proveedores, órdenes de compra ni planes de crédito personal. Para probar esas pantallas:

- Proveedor y orden de compra: se cargan desde la aplicación (Proveedores > Nuevo proveedor; Órdenes de compra > Nueva, y «Actualizar Estado» a Confirmada para recepcionar). La base de la aceptación preliminar ya tiene uno de cada uno.
- Planes de crédito personal de 3, 6 y 12 cuotas y una tarjeta con planes: con la previsualización preparada, desde el worktree de la previsualización:

```powershell
$env:E2E_SEED_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Database=TheBuryProject_Preview;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --no-build --filter 'FullyQualifiedName~ConfiguracionAisladaE2ESeedRunner.Activar'
```

  `Restaurar`, con el mismo filtro, los quita. `Activar` también exige documentación para el crédito: para un cliente sin documentos hay que desactivarla en Configuración > Crédito personal. El cliente necesita además un límite para su puntaje (Configuración > Crédito personal > Límites por puntaje): el dataset solo trae el del puntaje 0. En la base de la aceptación preliminar `Activar` ya está aplicado y la validación documental está desactivada.

## Borrar la previsualización

Detener y, si ya no se usa:

```powershell
git worktree remove ..\theburyproject1-previsualizacion
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "DROP DATABASE [TheBuryProject_Preview]"
```
