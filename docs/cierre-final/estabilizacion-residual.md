# Estabilización residual (2026-12-17)

Rama `task/estabilizacion-residual`, desde `main` `0f00a198`. Cinco puntos aprobados por el propietario, sin cambios de reglas
comerciales, financieras ni contractuales, sin cuentas ni bases reales, sin activar el dólar ni el modo real de Mercado Libre.
La evidencia de CI (PR, `regresion-manual.yml` y los workflows de `main`) queda en la PR y en el informe de cierre: este documento
no se vuelve a tocar después de la regresión, para que la corrida aprobada sea la del commit final.

| # | Punto | Commit | Estado |
|---|---|---|---|
| 1 | `SimularPlanVenta` con 400 dejaba «Calculando…» | `d1e4dc88`, `9c638a05` | Corregido |
| 2 | Regresiones independientes de la API real del BCRA | `e938e743` | Corregido |
| 3 | axe-core con versión fija | `718fcc3a` | Corregido |
| 4 | `landmark-unique` en Reportes | `b4b0e3e6`, `0a08d5a6` | Corregido |
| 5 | Notificaciones de Mercado Libre perdidas en modo simulación | `d6980fa6` | Corregido (opción A) |

## 1. Simulación del plan de crédito

**Causa.** En `configurar-venta-credito.js`, `simularPlan` mostraba el error de un 400, un 500 o una red caída sin reemplazar el
«Calculando…» del saldo a financiar ni el plan anterior. Además, el pedido no tenía tiempo límite y la rama de error leía el cuerpo
de la respuesta sin volver a comprobar que la simulación siguiera vigente: un error que llegaba tarde podía pisar el plan nuevo.
Y la vigencia cambiaba recién al empezar la simulación nueva, 400 ms después del cambio: una respuesta vieja que llegaba en esa
espera pintaba su plan y habilitaba Confirmar con los campos ya cambiados (hallazgo de Codex).

**Corrección.** Todo cambio que agenda una simulación invalida y cancela la que está en vuelo en ese momento, sin esperar los
400 ms (`AbortController`), y cada simulación tiene tiempo límite de 15 s (`AbortSignal.any` con `AbortSignal.timeout`). El token de vigencia se compara también después de leer el cuerpo del error. Con
error, tiempo agotado o red caída el resumen queda en «—», sin filas de cuotas, con el aviso visible y Confirmar deshabilitado; el
tiempo agotado tiene su propio mensaje. No cambia el servidor ni el contrato del 400.

**Pruebas.**
- `e2e-js/credito-simulacion-errores.spec.js`: 8 casos (400 con mensaje, 500 sin cuerpo, red caída, tiempo límite, cancelación con
  respuesta vieja, respuesta vieja durante la espera, error tardío y recuperación). Contra el JS de `0f00a198`, 7 de los 8 fallan;
  «un error que llega tarde no reemplaza el plan vigente» también pasaba antes. Repetido 10 veces: 80/80.
- El arnés completo pasa 460/460; los contratos C# que leen el JS, 197 en verde.
- Capturas del panel con la vista y el CSS reales, antes y después, a 1440 y 390 (`simular-plan/`).

## 2. BCRA simulado en las regresiones

**Causa.** P-07, el DR de datos y la ronda de interfaz consultaban `api.bcra.gob.ar`. Con la Central de Deudores en mantenimiento
(503, el 2026-12-17 entre 01:00 y 01:40 UTC), la conversión a crédito quedaba sin crédito y la corrida se cortaba en R8.8.

**Corrección.**
- **Simulador.** `scripts/qa/bcra-sim` es un Caddy con la misma imagen y el mismo digest que el proxy. Responde fijo según el CUIL
  sintético:

  | Respuesta | CUIL |
  |---|---|
  | 404 | el resto (por defecto) |
  | 200, situación 1 | `20-30111001-x` |
  | 200, situación 3 | `20-30111003-x` |
  | 503 en mantenimiento | `20-30111503-x` |
  | 500 | `20-30111500-x` |
  | 429 | `20-30111429-x` |

  El overlay `docker-compose.bcra-sim.yml` no publica puertos, solo está en `bury-net`, corre con la raíz de solo lectura y sin
  capacidades, y hace que `api.bcra.gob.ar` resuelva a la propia app (sumidero). Lo usan `run-p07.sh`, `run-dr-datos.sh` y
  `run-ui-stack.sh`; `playwright.yml` no cambia.
- **Restricción en la app.** `BcraEndpoint` sigue consultando la API real (`https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/`,
  sin cambios). `E2E:BcraBaseUrl` solo admite `http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/`: cualquier otro valor impide el
  arranque, y cuando está activo el log lo avisa.
- **Controles bloqueantes en producción.**
  - `preflight.sh` falla si el env-file declara `E2E_*` o si la configuración efectiva de Compose trae `E2E__*` o el servicio
    `bcra-sim`. Lo prueba `test-preflight-simuladores.sh`, que corre en `ci.yml`.
  - Un contrato comprueba que `docker-compose.yml`, `.env.example` y el despliegue no los incluyen, y que el overlay usa la dirección
    que acepta la app.
- **Sin salida al BCRA real.** P-07 agrega la sección R12:
  - El cliente del recorrido queda «sin registro» por el simulador.
  - Con `P07_BCRA_ESCENARIOS=1`, que solo pone `run-p07.sh`, cinco clientes más cubren éxito, situación 3, mantenimiento, 500 y
    429. La siembra de la ronda de interfaz y del DR no cambia.
  - Se comprueba que el simulador respondió, que la app arrancó apuntando a él y que no hubo ningún intento hacia
    `api.bcra.gob.ar`.

**Pruebas.**
- `BcraEndpointTests`: direcciones aceptadas y rechazadas.
- `BcraEndpointArranqueHttpTests`: con la DI real, la API real por defecto, el simulador con la clave y la app no arranca con otra
  dirección.
- 503 en mantenimiento conserva el último éxito.
- `BcraSimuladorAislamientoContractTests`.
- Las pruebas del BCRA, de arquitectura y de arranque: 199 en verde.
- Simulador probado con su contenedor: las seis respuestas, el healthcheck y el registro de accesos.
- `docker compose config` del overlay.

## 3. axe-core fijo

`scripts/qa/ui-stack/ronda.sh` instala `axe-core@4.14.1` y corta si la versión instalada no coincide. La ronda aprobada
(`regresion-manual` 49960196733, sin versión fija) instaló 4.14.1: es la `latest` publicada desde el 2026-11-16 y después solo hubo
versiones `next`. El control se probó en los dos sentidos.

## 4. `landmark-unique` en Reportes

**Causa.** Nueve regiones de desplazamiento de tablas, en siete vistas, tomaban el nombre del título de su sección
(`aria-labelledby`). Repetían así el nombre del landmark que las contiene. En la ronda del 2026-12-17 eran nueve nodos: 3 páginas en
3 tamaños; no eran nueve páginas, como se dijo antes.

**Corrección.** Cada región tiene nombre propio con `aria-label`; el componente compartido no cambia. El detalle por vista está en
[UI-REFACTOR-STATUS-historial.md](../ui/historial/UI-REFACTOR-STATUS-historial.md), «Estabilización residual — Reportes y Configurar crédito».

**Pruebas.**
- `LandmarksNombreUnicoContractTests`: contrato sobre todas las vistas, con detector por rol y nombre y control positivo.
- `ReportesLandmarksPobladosHttpTests`: las siete páginas renderizadas por la app con datos sintéticos y todas las tablas pobladas.
- Con las vistas de `0f00a198`, las dos fallan.
- axe 4.14.1 en Chromium a 1440 y 390: 9 nodos antes, 0 después, sin reglas nuevas.

## 5. Mercado Libre: notificaciones en modo simulación

**Causa.** Con una cuenta real conectada y el modo simulación activo, las preguntas y los mensajes notificados quedaban
procesados con la nota «Modo simulación…». Nadie los volvía a pedir al pasar a modo real.

**Corrección (opción A).** Con el modo real activo, el servicio de webhooks los vuelve a poner en la cola cada 5 minutos, antes de
procesar:
- Solo los de una cuenta propia activa.
- En lotes de 50 por cuenta y por pasada.
- Una vez cada uno: una actualización condicional y atómica sobre el estado guardado.
- Con los reintentos y la espera de siempre.
- Con una línea de auditoría por cuenta en `MercadoLibreSyncLogs` (`ReencolarWebhooksSimulacion`).

La verificación con el token de la cuenta no cambia. No cambia la retención ni se activa el modo real. No se agregan columnas.

**Pruebas.** Nueve casos nuevos (diez ejecuciones) cubren:
- simulación;
- incorporación de una pregunta y de un mensaje;
- otro vendedor;
- una sola vez;
- solo cuentas propias activas;
- lotes por cuenta;
- error temporal;
- dos procesos a la vez, con un interceptor que fuerza la carrera.

Las pruebas de Mercado Libre: 608 en verde.

**Documentación.** [mercadolibre-produccion.md](../mercadolibre-produccion.md) §4 incluye la corrección y sus límites. También se
corrigió el procedimiento «Volver a modo simulación», que describía un control de pantalla que ya no existe.

## Pendientes operativos

- **Mercado Libre con la cuenta real (C5, PR-21).** El reencolado está probado con la API simulada.
- **Cambiar `ModoSimulacion` en la instalación.** No hay control en el ERP. Queda por definir como procedimiento operativo.
