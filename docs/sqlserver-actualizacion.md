# Actualización de SQL Server en el contenedor `db` (OP-04)

Procedimiento para pasar SQL Server 2022 de una actualización acumulativa a otra, con su respaldo, sus controles y sus vueltas atrás. Lo que sigue se ensayó el 2026-12-16 sobre una pila descartable con datos sintéticos.

**Decisión del 2026-12-18: CU28-GDR1.** El repositorio fija desde entonces `2022-CU28-GDR1-ubuntu-22.04` en `docker-compose.yml` (`db` y `db-init`), en los respaldos del CI y en las 4 suites SQL Server del CI. Una **instalación limpia** ([instalacion-definitiva.md](instalacion-definitiva.md)) nace directamente en CU28-GDR1: no necesita este procedimiento. Este procedimiento queda para una instalación que **ya corre** CU27 con datos (la notebook de pruebas, Ruta U): no se aplicó en ninguna.

## 1. Versiones

| | Imagen | Versión | Nota |
|---|---|---|---|
| Anterior (la de la notebook de pruebas) | `mcr.microsoft.com/mssql/server@sha256:4402d880…` (`2022-CU27-ubuntu-22.04`) | 16.0.4295.3 | 97 vulnerabilidades altas (A12, Trivy 0.70.0) |
| **Fijada desde el 2026-12-18** en `docker-compose.yml` (`db` y `db-init`) | `mcr.microsoft.com/mssql/server@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff` (`2022-CU28-GDR1-ubuntu-22.04`) | 16.0.4335.5 | 19 altas. KB5133578 (2026-12-08): sin problemas conocidos |

Lectura de las notas de Microsoft y del registro el **2026-12-18**, al fijarla (repetirla antes de cada cambio de imagen, porque cambian):

- **KB5133578** (CU28 + GDR, 16.0.4335.5, 08/12/2026; aplica a SQL Server 2022 en Linux): «Microsoft is not currently aware of any issues in this update». Ninguna nota posterior la reemplaza: no hay CU29 ni otra GDR de 2022 publicadas.
- **KB5125472** (CU28, 16.0.4325.4): hoy dice que el CU28 para Linux «is no longer available and has been replaced by CU28 GDR1». Su problema conocido (`SESSION_CONTEXT` en planes paralelos) no afecta al ERP, que no usa `SESSION_CONTEXT`.
- Registro: `mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04` resuelve a `sha256:aa8b3d8c…` (`docker buildx imagetools inspect`), el mismo digest ensayado el 2026-12-16.

La versión interna de la base es **957** en las dos imágenes: la base no cambia de formato. Eso explica por qué en el laboratorio funcionaron las dos vueltas atrás experimentales (§4). No las vuelve soportadas.

## 2. Ensayo

`scripts/qa/ensayo-actualizacion-sqlserver.sh` hace todo el recorrido sobre una pila descartable. La guarda solo acepta los proyectos `buryp07<6 hex>` o `bury-ensayo-<nombre>`, nunca `theburyproject`. Cada contenedor, volumen y respaldo que crea lleva el nombre del proyecto y un identificador aleatorio de la corrida. Si uno ya existe, ese paso falla: nunca reutiliza ni borra algo que no creó. La contraseña de `sa` no aparece en los argumentos de ningún proceso.

```bash
bash scripts/qa/p07/run-p07.sh --keep --no-ui            # pila descartable con datos (o la de recuperación de PR-06 con la copia real)
docker pull mcr.microsoft.com/mssql/server@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff
bash scripts/qa/ensayo-actualizacion-sqlserver.sh --project <buryp07xxxxxx> --env-file <.env de la pila> \
  --hacia mcr.microsoft.com/mssql/server@sha256:aa8b3d8c… --out <carpeta de evidencias>
docker compose -p <buryp07xxxxxx> down -v                # al terminar
```

Resultado del 2026-12-16 (pila P-07 con 131/131, SQL Server Developer; las vueltas atrás en Express, la edición de producción): **0 fallas**.

| Paso | Resultado | Tiempo medido |
|---|---|---|
| Estado previo: versión, propiedades, CHECKDB, invariantes, `p02-verificar-instalacion.sql` | OK | |
| Congelar escrituras (`escrituras.sh`) y respaldo previo `COPY_ONLY, CHECKSUM` + `RESTORE VERIFYONLY` | OK | 1 s |
| Detener `db` y copiar el volumen en frío | OK | 2 s |
| Levantar `db` con la imagen nueva sobre el mismo volumen | OK. El errorlog muestra la actualización de las bases del sistema | 29 s hasta sana |
| Versión 16.0.4335.5; compatibilidad 160, intercalación, recuperación FULL, RCSI y versión 957 sin cambios | OK | |
| Huella de datos de todas las tablas idéntica, sin escrituras desde el congelamiento, CHECKDB, invariantes financieros iguales | OK | |
| `db-init` idempotente, `migrate` sin migraciones pendientes, `app` sana, `/health/live`, `/health/ready` y el login en 200, `p02` sin fallas | OK | app 7 s |
| Respaldo con la imagen nueva | OK, cabecera 16.0.4335 | |

Los tiempos son de una base chica. Con la base real, el respaldo y la copia crecen con su tamaño: medirlos en el ensayo sobre la copia (PR-06).

## 3. Procedimiento en la instalación

**Antes de la ventana**

1. Decisión del propietario y el digest nuevo en `docker-compose.yml` (`db` y `db-init`), con las 4 suites contra SQL Server del CI en verde. Para CU28-GDR1 ya está hecho (2026-12-18): en la instalación solo cambia el commit del clon.
2. Ensayo con el script de arriba sobre la copia restaurada de la base real (PR-06), no solo sobre datos sintéticos.
3. Descargar la imagen en el equipo con anticipación (`docker pull` del digest) y comprobar que hay espacio para un respaldo completo y una copia del volumen.

**En la ventana**, con la aplicación cerrada para los usuarios:

1. `scripts/deploy/escrituras.sh congelar`. Detiene `app` y deshabilita el login de la aplicación en la base.
2. Respaldo previo con `COPY_ONLY, CHECKSUM` y `RESTORE VERIFYONLY`. **Es la vuelta atrás oficial**: copiarlo fuera del equipo antes de seguir.
3. `docker compose stop -t 60 db` y copia en frío del volumen `<proyecto>_bury-sqldata` a un volumen aparte (`cp -a` con la imagen alpine fijada). Es la vuelta atrás más rápida.
4. Con el commit del digest nuevo en el clon, levantar **solo** `db`: `docker compose up -d --no-deps --wait db`. Recrea el contenedor sobre el mismo volumen y SQL Server actualiza sus bases del sistema al arrancar.
5. Controles de datos, todavía con las escrituras congeladas: versión nueva, mismas propiedades de la base, `escrituras.sh verificar`, CHECKDB y `verificar-invariantes-financieros.sql` con la misma salida que antes.
6. Si algo falla en el paso 5: **la vuelta atrás se decide ahora, antes de descongelar**. Como nadie escribió nada desde el congelamiento, no se pierde ningún dato (§4).
7. Si todo está bien: `escrituras.sh descongelar` y después `scripts/deploy/deploy.sh` con ese commit (`db-init`, `migrate`, `app`, salud y prueba de humo). El orden importa: con las escrituras congeladas, `app` no puede conectarse a la base. Después, `p02-verificar-instalacion.sql` sin fallas, respaldo con la imagen nueva y reapertura. Desde que se descongela, volver atrás significa perder lo que se escriba.

## 4. Vueltas atrás

Que una vuelta atrás funcione en el laboratorio no significa que esté soportada. Las cuatro se probaron en contenedores aparte, sin red, con la imagen anterior en edición Express.

| | Qué es | Soporte | Ensayo |
|---|---|---|---|
| **R1** | Restaurar el respaldo **previo** en la imagen anterior | **Oficial.** Un respaldo se restaura en la misma versión o en una posterior | Restauró. Huella de datos igual a la previa y CHECKDB sin errores |
| **R2** | Levantar la imagen anterior sobre la **copia en frío** del volumen | **De plataforma**, no un procedimiento de SQL Server: son los mismos archivos que esa misma versión dejó al cerrarse en orden | Arrancó. Huella igual y CHECKDB sin errores |
| **R3** | Restaurar el respaldo hecho con la imagen **nueva** en la anterior | **Experimental, no soportado.** Microsoft: ningún respaldo se restaura en una versión anterior a la que lo generó | Restauró, solo porque la versión de la base no cambió (957) |
| **R4** | Levantar la imagen anterior sobre el volumen **ya actualizado** | **Experimental.** Microsoft documenta volver a un paquete anterior dentro de la misma versión mayor en Linux; para contenedores no lo documenta | Arrancó: el binario anterior reescribió el nivel de scripts de `master` hacia abajo. Huella igual y CHECKDB sin errores |

En la instalación solo se usan **R1 o R2**, y solo con lo que haya antes del congelamiento: todo lo escrito después de descongelar se pierde. R3 y R4 no se usan aunque hayan funcionado. Si alguna vez hiciera falta volver atrás con datos nuevos, el camino es exportar esos datos y no volver a montar un volumen actualizado con la imagen anterior.

## 5. Lo que queda para la operación real

- Hecho el 2026-12-18: la decisión (CU28-GDR1) y el digest en el repositorio, con las 4 suites SQL Server del CI.
- El ensayo sobre la copia de la base real (PR-06) y sus tiempos.
- La ventana: congelar, respaldo previo fuera del equipo, copia en frío, despliegue, controles y reapertura.
- El glibc del anfitrión es otra tarea, con su propia ventana ([checklist-infraestructura.md](cierre-final/checklist-infraestructura.md), OP-04).
