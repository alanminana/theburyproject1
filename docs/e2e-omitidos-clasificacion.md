# C-03 — Clasificación de los E2E omitidos

Fecha: 2026-11-10. Base: `main` 61f5f886 (corrida de CI 42541881748: 203 correctos, **20 omitidos**, 0 fallidos). Reproducido en local con la réplica del stack CI (SQL Server + app Docker, mismos seeds, 1366x768): los mismos 20 specs se omiten por las mismas causas.

**Regla:** un test omitido no es un test aprobado. Esta clasificación existe para que ningún omitido quede sin explicación y para que un omitido nuevo rompa CI.

## 1. Resultado

| Estado | Cantidad |
|---|---:|
| Omitidos originales | 20 |
| **Pasaron a ejecutarse en CI (esta tarea)** | **14** |
| Siguen omitidos, clasificados | 6 |

## 2. Detalle por spec

| Spec / test | Causa del skip (leída del código y medida) | Clase | Resolución |
|---|---|---|---|
| `caja-abrir-monto-inicial` ×3 | `/Caja/Abrir` no muestra el selector si no hay una caja activa sin turno abierto; el dataset CI no la tenía | Ejecutable con datos | **Resuelto**: `OmitidosE2ESeeder` crea la caja `E2ECAJALIBRE`. Pasan los 3 |
| `configuracion-punitorio` ×6 (retroactividad, versiones, error del servidor) | Exigen `configuracion.managepunitorio` y `retroactivepunitorio`, que Administrador **no** recibe a propósito (`docs/permisos-matriz-roles.md`) | Ejecutable con permisos | **Resuelto**: el seeder otorga esos dos permisos al usuario E2E solo en la base efímera. La matriz real sigue cubierta por `ConfiguracionPunitorioHttpTests`. Pasan los 6 |
| `cotizacion-credito-personal-aptitud-contradiccion` ×1 | Cliente con DNI numérico "No apto" (`E2E_CLIENTE_NOAPTO_DNI`, por defecto 35996614) inexistente en CI | Ejecutable con datos | **Resuelto**: el seeder crea el cliente `90000502` (BCRA OK, mora de capital de 90 días → "No apto" real) y exporta la variable. **Pasa**. No se usa 35996614 porque `cliente-wizard-nuevo` lo da de alta por UI |
| `configuracion-punitorio` «sin permiso específico… no se renderiza» ×1 | El usuario E2E sí tiene `viewpunitorio`; el test niega acceso | Negativo por diseño | Cubierto por la matriz xUnit. Queda omitido y listado |
| `cotizacion-conversion` T9–T12 ×4 | `COTIZACION-SIMULAR-GUARDAR-DIRECTO-01`: guardar con cliente del sistema encadena a `Venta/Edit`; la cotización «Emitida sin convertir» en Detalles ya no se alcanza desde el simulador, pero el modal de conversión manual sigue existiendo | Ejecutable con datos (el contrato cambió, la pantalla no) | **Resuelto**: `OmitidosE2ESeeder` siembra 4 cotizaciones «Emitida» con cliente (una por test, T11 con descuento por importe de $50) y el spec las abre en Detalles (`E2E_COTIZACION_CONV_IDS`). Pasan los 4; en la base: las 4 quedan `ConvertidaAVenta` con su venta (T11 total 1.950). Una cotización convertida no sirve para repetir: base nueva por corrida |
| `cotizacion-credito-personal-excepcion` ×1 | Necesita `ValidarDocumentacion=true` (el dataset compartido la desactiva a propósito) y BCRA alcanzable (el stack CI no tiene internet). Probado: con el cliente sembrado y la validación apagada resulta «Apto» | Pendiente de configuración | Requiere aislar la configuración de crédito del spec o un doble de BCRA. Queda listado |
| `cotizacion-simulador` T5 ×1 | `ConfiguracionPagoPlanes` está vacía en el dataset: ningún medio con varios planes | Pendiente de configuración | Sembrar planes de tarjeta modifica la configuración global que usan otros specs; se evalúa aparte. Queda listado |
| `pr75-mora-visual-evidence` ×3 | `E2E_MORA_VISUAL=1`: es evidencia visual con seed y workflow propios (`pr75-mora-visual.yml`) | Evidencia con workflow propio | Fuera de esta suite por diseño |

## 3. Defecto real encontrado al habilitar los specs

`configuracion-punitorio` calculaba la fecha «retroactiva» en **UTC**, pero el servidor decide con el **día comercial (UTC-3)**. Entre 00:00 y 03:00 UTC «ayer UTC» ya era el día comercial de hoy: el formulario no abría el modal, el servidor aceptaba la versión como no retroactiva y esa versión consumía el dataset append-only, rompiendo los tests siguientes. Es un defecto del spec (no del producto), corregido con `fechaComercial()`. Estaba oculto porque el spec se omitía en CI.

## 4. Control que evita que vuelva a pasar

`scripts/qa/control-omitidos.js` (paso «Control de omitidos» del workflow) lee el JSON de Playwright y falla si hay un omitido que no figure en `scripts/qa/omitidos-esperados.json`, si el reporte está vacío, o si hay más omitidos que los clasificados. Un esperado que deja de omitirse solo avisa (hay que actualizar la lista).

## 5. Cómo reproducir en local

Stack: `docker compose -p <proyecto> -f docker-compose.yml -f docker-compose.ci.yml up -d --build app` con un `.env` sintético (ver `docs/ci-playwright-e2e.md`). Seeds, en orden: `GenericE2ESeedRunner`, `ClienteAptitudPunitorioE2ESeedRunner`, `DescuentoPermisoE2ESeedRunner`, `OmitidosE2ESeedRunner` (`dotnet test --filter "FullyQualifiedName~<Runner>.Sembrar"` con `E2E_SEED_CONNECTION`). Luego `npx playwright test --project=1366x768` con las variables de `e2e/.auth/*-seed-ids.json`.

Nota: los specs de punitorios son **no idempotentes** sobre una misma base (versionado append-only): repetir la suite exige base nueva.

## 6. Pendientes de esta línea

1. Excepción documental: aislar configuración de crédito o doble de BCRA.
2. T5: decidir si se siembran planes de tarjeta (impacto en otros specs).

---

## 7. Actualización 2026-11-11 (F1.1 / F1.2, base `main` 29dff9d9)

Estado previo: 217 correctas, 6 omitidas. Estado resultante: ver la tabla de cifras al final de esta sección (corrida local replicando CI; la cifra de CI la confirma el PR).

### 7.1 Los dos omitidos «pendiente de configuración» pasan a ejecutarse

| Spec | Causa raíz (medida) | Resolución |
|---|---|---|
| `cotizacion-credito-personal-excepcion` | Además de lo ya documentado (validación documental apagada, BCRA sin internet) había **tres defectos del propio spec** ocultos por el skip: (a) el selector `hasText: 'Credito personal'` no coincide con la etiqueta real «Crédito personal»; (b) con planes de Crédito personal la fila es un grupo y la acción «Solicitar excepción» vive en cada plan hijo (`tr.detail[data-g]`); (c) el flujo de «Continuar con excepción» cambió (modal «Confirmar venta a crédito»: fecha de 1ª cuota, «Generar contrato», «Confirmar venta»), el spec esperaba el viejo bloqueo «Continuar con wizard»; (d) el locator del panel `section` con `.first()` tomaba la sección exterior | Spec actualizado al flujo real. Cliente sembrado `90000503` (`OmitidosE2ESeeder`): sin documentos, sin créditos, consulta BCRA «OK» vigente (el cache de 7 días del servicio **real** evita la llamada a internet: no hay doble ni código de producto nuevo). La configuración que falta se activa solo en un paso aislado (7.3) |
| `cotizacion-simulador` T5 | No existe el medio Tarjeta de crédito en el dataset (`ConfiguracionPagoPlanes` vacía): ningún medio produce un grupo con varios planes | Mismo paso aislado: medio Tarjeta de crédito, tarjeta «E2E Tarjeta Planes» y planes de 1/3/6 cuotas (+5 %/+12 %/+20 %) |

### 7.2 Por qué no se siembra en el dataset común

Se midió: no existe ruta HTTP/UI que edite `ConfiguracionCredito` (`UpdateConfiguracionAsync` no tiene controlador), y sembrar planes de tarjeta, Crédito personal y `ValidarDocumentacion=true` en la base compartida cambiaría el comportamiento de todos los specs de Cotización/Venta (el dataset apaga la validación a propósito). En vez de demostrar que «nada cambia», se evita el riesgo: **la suite principal corre exactamente con el dataset de antes**.

### 7.3 Paso aislado `@config-aislada`

- `ConfiguracionAisladaE2ESeedRunner.Activar` / `.Restaurar` (`TheBuryProyect.Tests/E2ESeeding/ConfiguracionAisladaE2ESeeder.cs`): activa `ValidarDocumentacion=true`, tasa y planes de Crédito personal y los planes de tarjeta; `Restaurar` deja la base como el dataset común (solo borra lo marcado por el seeder; verificado en SQL: `ValidarDocumentacion=0`, 0 planes de crédito, tasa NULL, 0 planes de pago, 0 tarjetas).
- `playwright.yml`: la corrida principal usa `--grep-invert "@config-aislada"`; luego `Activar` → segunda corrida `--grep "@config-aislada"` (con `--reporter`/`--output` propios para no pisar el reporte HTML ni las trazas) → `Restaurar` con `if: always()`. Playwright usa `workers: 1` (`playwright.config.js`) y la segunda corrida solo ejecuta esos tests: nada corre en paralelo mientras la configuración está activa.
- Tests `@config-aislada`: excepción documental, T5 y `cotizacion-credito-personal-aptitud-contradiccion` (sus aserciones sobre la fila de Crédito personal eran **vacuas**: el mismo selector sin tilde nunca coincidía y estaban bajo `if (count > 0)`).
- Con `E2E_CONFIG_AISLADA=1` (solo el paso de CI) la falta de la configuración es un **fallo**, no un omitido (comprobado: tras `Restaurar`, excepción y T5 fallan con mensaje claro). Sin esa variable (uso local) se conserva el comportamiento anterior.
- `control-omitidos.js` acepta varios JSON (fusiona las dos corridas) e imprime el desglose por clase y la cobertura alternativa.

### 7.4 Los omitidos que quedan (4)

| Spec | Clase | Cobertura |
|---|---|---|
| `configuracion-punitorio` «sin permiso específico…» ×1 | **Negativo por diseño. No cuenta como ejecutado.** El usuario E2E tiene `viewpunitorio` | xUnit `ConfiguracionPunitorioHttpTests`: `CreditoPersonal_SinViewpunitorio_NoRenderizaLaPestanaDePunitorios` (nuevo: renderiza la página real sin la pestaña) y su par `CreditoPersonal_ConViewpunitorio_RenderizaLaPestanaDePunitorios`; denegación de endpoints: `PreviewPunitorio_SinPermiso_DevuelveForbidden`, `CrearVersionPunitorio_SinNingunPermiso_DevuelveForbidden`, `CrearVersionPunitorio_SoloConfiguracionView_SinManagepunitorio_DevuelveForbidden`. Antes solo había un test de contrato sobre el texto de la vista; el render real no estaba cubierto |
| `pr75-mora-visual-evidence` ×3 | **Evidencia con workflow propio** | `.github/workflows/pr75-mora-visual.yml` (`workflow_dispatch`, y `pull_request` con cambios en el spec, `MoraVisual*.cs`, `Views/Mora/**`, `wwwroot/css/mora-*.css` o el propio workflow). Siembra `MoraVisualE2ESeedRunner.Sembrar` y corre solo ese spec con `E2E_MORA_VISUAL=1`. **Corrida 42967619825 (`workflow_dispatch` sobre `main`, 2026-11-11): success** |

### 7.5 F1.2 — estabilidad (hallazgos)

- **Fixtures consumibles T9–T12** (`E2E_COTIZACION_CONV_IDS`): una segunda corrida sobre la misma base no se omite en silencio: el seeder es idempotente y devuelve las mismas cotizaciones, ya `ConvertidaAVenta`; el spec falla con un mensaje claro («fixture ya consumido… usar base nueva por corrida»; T9 fallaba antes por el badge «Emitida» sin explicar nada: ahora tiene el mismo mensaje). Es no idempotente por diseño: base nueva por corrida. Solo se omiten si falta la variable, y en CI el control de omitidos lo convierte en fallo.
- **UTC vs día comercial**: en `e2e/` la única fecha calculada era la de punitorios (ya corregida con `fechaComercial()`; `vigenciaFutura` suma 2 años, sin riesgo). Los DNI con `Date.now()` no dependen de la fecha. Los seeders usan `DateTime.UtcNow` con márgenes de decenas de días (vencimientos −10/−90), insensibles al desfase de 3 h. No se encontró otro defecto. (Fuera de alcance: `min="@DateTime.Today"` en `_CotizadorForm.cshtml` es código de producto.)
- **Skips condicionales** (108 ocurrencias en `e2e/`): todos son por dato/permiso ausente. En CI ninguno puede ocultar un fallo: `control-omitidos.js` falla ante cualquier omitido no clasificado. Los tres sitios donde el skip ocultaba un defecto real del spec (selector sin tilde, `if (count > 0)`) se corrigieron. `ui-4e-layout-visual` usa `if (!ok) test.skip()` por autenticación vencida: queda protegido por el mismo control.

### 7.6 Cifras de la corrida local (réplica de CI, 1366x768, 2026-11-11)

| Corrida | Correctas | Fallidas | Omitidas |
|---|---:|---:|---:|
| Base nueva #1 (principal 216 + aislada 4, incluyen 1 `setup` cada una) | 220 | 0 | 4 |
| Base nueva #2 (idéntica) | 220 | 0 | 4 |
| Misma base ya usada (#3) | 206 | 14 | 4 |

220 correctas = 218 specs + 2 ejecuciones del `setup` de login (antes: 217 = 216 specs + 1 `setup`; ahora +2 specs que dejan de omitirse). Violaciones CSP: 0 en ambas corridas.

**Corrida repetida sobre la misma base (14 fallos): no idempotente por diseño, ninguno es silencioso.** `configuracion-punitorio` ×5 (versionado append-only de punitorios), `cotizacion-conversion` T9–T12 ×4 (cotizaciones ya convertidas), `credito-pago-cuota-individual` ×2 y `credito-punitorio-detalle` ×2 (cuotas/créditos ya consumidos por la primera corrida), `venta-descuento-permiso` ×1 (venta sembrada ya modificada). Se exige base nueva por corrida (como en CI). Los tests `@config-aislada` sí pasan en la repetición.

**Evidencia 4–6 en local:** con `MoraVisualE2ESeedRunner.Sembrar` y `E2E_MORA_VISUAL=1`, los 3 specs de `pr75-mora-visual-evidence` pasan (1366x768, 1920x1080, 390x844).

---

## 8. Verificación 2026-11-14: aptitud-contradicción contra SQL Server y los cuatro defectos históricos

**Los cuatro defectos históricos** (regresión del clon de `docs/aceptacion-erp.md`: `venta-descuento-permiso` totales, `aptitud-contradiccion`, `venta-excepcion-documental-reload`, `cotizacion-simulador` T9 móvil) se habían clasificado como datos/configuración de la base real, ninguno defecto de producto. Estado hoy: los cuatro se ejecutan y pasan en el CI de `main` (cd44a614: 220 correctos / 0 fallidos / 4 omitidos clasificados, ver §7.4) sobre base sembrada; no se reprodujeron en un clon de la base real (no se tocó `TheBuryProjectDb`).

**Ejecución propia sobre réplica de CI** (proyecto Docker `bury-c03d05`, SQL Server propio, seeders `Generic`, `ClienteAptitudPunitorio`, `DescuentoPermiso`, `Omitidos`; `ConfiguracionAislada.Activar` / `Restaurar`): `E2E_CLIENTE_NOAPTO_DNI=90000502`, spec `cotizacion-credito-personal-aptitud-contradiccion` **2/2 (setup + spec)**, base restaurada después.

**Cruce UI vs SQL Server** (cliente `90000502`, id 17): SQL: un crédito con 1 cuota, vencida hace **90 días**, `Estado=2` (pendiente), `MontoTotal=1000`, `MontoPagado=0`; `ConfiguracionesCredito.ValidarMora=1`. UI (`Cliente/Details/17`): «No apto · No puede operar a crédito» y «Mora crítica: 90 días, $ 1.000». Coinciden. Nota: `Clientes.MotivoNoApto` está en NULL porque la aptitud se calcula al vuelo y solo se persiste al recalcular; la UI no depende de ese campo.

**Clasificación vigente de omitidos (4):** 1 negativo por diseño (cubierto por xUnit), 3 de evidencia visual con workflow propio. Ninguno ejecutable con datos sintéticos adicionales sin cambiar su intención. Sin defectos de producto nuevos en C-03.

## 9. Corrida local de la tanda de dólares por permisos (2026-12-20): 4 fallos y 12 omisiones

La corrida local de la tanda (2026-12-19, copia de desarrollo, proyectos 390x844, 768x1024 y 1366x768) dio 4 fallos y 12 omisiones.
Se repitieron sobre una base migrada y sembrada como el CI, primero con `main` addea9cb y después con el código de la rama. **Ninguno es
una regresión de la tanda.**

| Prueba | Proyectos | Causa (evidencia) | Clase |
|---|---|---|---|
| `cotizacion-simulador.spec.js:380` T9 (3 fallos) | los tres (el test fuerza 390 px) | En la banda angosta, el grupo de planes que no tiene el mejor precio arranca plegado (`cotizacion-simulador.js`, `colapsarGrupo`, desde 3bb3a79d, 2026-09-21); el test, anterior (6aad23fb), espera el grupo abierto (`spec:450`). Solo se ejecuta si hay un medio con varios planes: la copia de desarrollo lo tenía y el dataset del CI no. Con `ConfiguracionAisladaE2ESeedRunner.Activar`, `main` falla igual en los tres proyectos; sobre la base sembrada pasa en `main` y en la rama | Preexistente, depende de los datos |
| `venta-create-nombres-accesibles.spec.js:185` (1 fallo) | 390x844 | En ≤ 767 px `venta-page-wizard.js` pliega `details[data-collapse-mobile]` de los filtros y el combobox «Filtrar por categoría» sale del árbol de accesibilidad (`spec:193`). El `<details>` es de 3bb3a79d; el test (05407eaa) nunca corrió en móvil. Falla igual en `main` y en la rama | Preexistente, determinista en móvil |
| `cotizacion-conversion.spec.js` T9–T12 (12 omisiones) | los tres | Faltaba `E2E_COTIZACION_CONV_IDS`: la copia de desarrollo no tenía la siembra de `OmitidosE2ESeeder`. Con la base sembrada pasan 12/12 en `main` (restaurando entre proyectos) y 5/5 en la rama a 1366 | Entorno (fixture consumible) |

En el CI (solo 1366x768) estas pruebas pasan: corrida 50548347318 de `main`. Con el código de la rama y los ajustes del 2026-12-20,
sobre la misma base: Venta y Cotizador (7 specs) 45/45 en 1366 y 44/44 en 768; en 390, 43 y el fallo preexistente de arriba;
`@config-aislada` con la configuración activada como en el CI: T5 pasa y la excepción documental se omite por su propia condición (sin
BCRA en una red aislada). Evidencia: `D:\git\QA-AUDITORIA\dolar-permisos-20261219\E2E-PREEXISTENTES.md` (corridas de `main`, trazas y
receta) y `e2e-rama-ajustes\` (corridas de la rama).

En el CI de la PR de la tanda (#425) fallaron tres pruebas que sí eran de la tanda: dos de `credito-pago-cuota-returnurl.spec.js` y una de `cuentas-por-pagar-flujo.spec.js`. Sus locators genéricos chocaban con elementos globales que la tanda deja siempre visibles: el selector «Ver en» (encabezado y menú de usuario, cada uno con su `returnUrl`) y la tabla del panel de cotizaciones del encabezado. Se acotaron al formulario de pago (`#pago-cuota-form-proxy`) y a `#main-content`. El producto no cambia: el selector ya descarta un `returnUrl` externo, y la prueba de que `evil.example.com` no se refleja sigue pasando. Localmente, sobre la base sembrada como el CI: los dos specs pasan 9/9, `@config-aislada` 4/4 y `@config-referencias` 6/6 (`e2e-rama-ajustes\r3-*`).
