# Instancia de previsualización (B6)

Una copia del ERP para que el propietario revise una versión (la rama candidata o `main`) sin tocar su ERP local ni su base. Todo es propio de la previsualización:

| Recurso | Valor | Por qué |
|---|---|---|
| Código | Worktree `..\theburyproject1-previsualizacion`, sin rama, en el commit pedido | No cambia el checkout principal ni los worktrees de trabajo |
| Base | `TheBuryProject_Preview` en LocalDB, con datos sintéticos | El script se niega a usar una base que no termine en `_Preview` o un servidor que no sea local |
| Puerto | 5288, abierto como `http://preview.localhost:5288` | Otro puerto y otro nombre de host: las cookies no se mezclan con el ERP local (18787) ni con el clon de QA (5199) |
| Archivos | `keys\`, `wwwroot\uploads\` y `App_Data\` del worktree | No lee los tokens cifrados ni los documentos del ERP local |
| Seguridad del navegador | CSP en Enforce | Igual que producción |

## Requisitos

- .NET 10 SDK, SQL Server LocalDB y `sqlcmd` (los de [desarrollo-local.md](../desarrollo-local.md)).
- Memoria: **al menos 4 GB libres** para iniciarla; el script lo comprueba y no arranca con menos. Preparar compila la aplicación y el proyecto de pruebas (para sembrar datos): conviene hacerlo sin otras compilaciones en curso.

## Uso

```powershell
# 1. Preparar (una vez por versión): worktree, compilación, base, migraciones y datos sintéticos.
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Preparar -Ref origin/main
#    Para revisar una rama candidata: -Ref origin/task/<rama>. Sin datos sintéticos: -SinDatos.

# 2. Iniciar (queda en segundo plano):
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Iniciar

# 3. Ver el estado o detener:
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Estado
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Detener
```

Abrir `http://preview.localhost:5288`. Usuarios de prueba (solo existen en esta base): `administrador` / `Admin123!`, `gerente` / `Gerente123!`, `vendedor` / `Vendedor123!`, `cajero` / `Cajero123!`, `repositor`, `tecnico` y `contador` con la misma regla.

Para pasar a otra versión: Detener, Preparar con el nuevo `-Ref` (aplica las migraciones nuevas a la base de previsualización y vuelve a sembrar sin duplicar) e Iniciar.

## Qué hace y qué no

- **Preparar** se niega si la instancia está en ejecución, si el worktree tiene cambios o una rama, o si la carpeta existe y no es un worktree del repositorio. Crea la base solo si no existe. Aplica migraciones **solo** a la base de previsualización (en Development, que además crea los usuarios de prueba) y siembra el dataset E2E versionado (`TheBuryProyect.Tests/E2ESeeding/`, idempotente).
- **Iniciar** arranca la DLL compilada en `bin\preview` con `Database:InitializeOnStartup=false` y deja el PID en `bin\preview.pid`, el log en `bin\preview.log` y los errores en `bin\preview.err`.
  Conviene ejecutarlo desde una consola: si su salida se redirige (`>` o `|`), el comando no vuelve hasta detener la instancia, porque la aplicación hereda esa salida.
- **Detener** detiene solo el proceso registrado y solo si su línea de comandos es la de esta instancia (un PID reutilizado por otro programa no se toca).
- Los servicios en segundo plano (mora, alertas, vencimiento de cotizaciones, documentos) actúan sobre la base de previsualización mientras la instancia esté viva. Mercado Libre no tiene cuenta conectada.
- No aplica migraciones a otra base, no descarta cambios, no cambia de rama y no se conecta a producción.

## Prueba

Ensayada el 2026-12-15 sobre `e7e37db1` (`origin/main`): Preparar creó la base con 164 migraciones y el dataset sintético (17 clientes, 6 productos, 2 cajas, 8 usuarios); Iniciar respondió 200 en el login de `http://preview.localhost:5288` con CSP Enforce; Estado y Detener funcionaron y el puerto quedó libre. Una carpeta `..\theburyproject1-preview` ajena (clon independiente) existía en el equipo: el script se negó a usarla, por eso el worktree por defecto es `..\theburyproject1-previsualizacion`.

Segunda corrida, el 2026-12-15 sobre la rama del cierre (`9c317d1d`): Preparar tardó 1,5 minutos (compilación incremental). Iniciar se negó con 3,0 GB libres, como corresponde, y arrancó con 6,2 GB; la instancia usa unos 370 MB. Se usó para validar en pantalla la recepción de órdenes de compra y la configuración del crédito de una venta.

## Datos para probar compras y crédito

El dataset no trae proveedores, órdenes de compra ni planes de crédito personal. Para probar esas pantallas:

- Proveedor y orden de compra: se cargan desde la aplicación (Proveedores > Nuevo proveedor; Órdenes de compra > Nueva, y «Actualizar Estado» a Confirmada para recepcionar).
- Planes de crédito personal de 3, 6 y 12 cuotas y una tarjeta con planes: con la previsualización preparada, desde el worktree de la previsualización:

```powershell
$env:E2E_SEED_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Database=TheBuryProject_Preview;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --no-build --filter 'FullyQualifiedName~ConfiguracionAisladaE2ESeedRunner.Activar'
```

  `Restaurar`, con el mismo filtro, los quita. `Activar` también exige documentación para el crédito: para un cliente sin documentos hay que desactivarla en Configuración > Crédito personal. El cliente necesita además un límite para su puntaje (Configuración > Crédito personal > Límites por puntaje): el dataset solo trae el del puntaje 0.

## Borrar la previsualización

Detener y, si ya no se usa:

```powershell
git worktree remove ..\theburyproject1-previsualizacion
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "DROP DATABASE [TheBuryProject_Preview]"
```
