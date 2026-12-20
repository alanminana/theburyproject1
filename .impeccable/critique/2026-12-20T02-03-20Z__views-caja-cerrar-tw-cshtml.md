---
target: Cerrar caja (tanda dólares L8)
total_score: 28
max_score: 40
na_heuristics: ""
p0_count: 0
p1_count: 0
target_identity: "file:D:\\git\\theburyproject1-t-dolar-permisos\\Views\\Caja\\Cerrar_tw.cshtml"
target_fingerprint: "sha256:394bde5d7e48f65d6d707538a0a7b7c38cf05c0f8c86690f3f86a8e96f912c89"
target_path: "D:\\git\\theburyproject1-t-dolar-permisos\\Views\\Caja\\Cerrar_tw.cshtml"
timestamp: 2026-12-20T02-03-20Z
slug: views-caja-cerrar-tw-cshtml
closed: true
---
DEGRADED: single-context (una sola evaluación por pedido del coordinador, para mantener la carga proporcional; A y B se ejecutaron en secuencia en el mismo contexto: primero la revisión de diseño cerrada, después el detector)

# Crítica L8 — Cerrar caja (`Views/Caja/Cerrar_tw.cshtml`, 2026-12-19)

Procedimiento: `.claude/skills/impeccable/reference/critique.md`, ejecutado por el agente visual leyendo el skill (la herramienta Skill no
puede invocar `impeccable` en este entorno). Una sola evaluación (no dual). Evidencia: Chromium a 390, 768, 1366 y 1920 en la copia QA
(:5199), con la apertura 1 (sin dólares) y la apertura 4 (fondo de US$ 120, abierta para esta revisión porque la 3 se cerró en L6), en los
estados inicial, exacto, con diferencia, con errores del cliente, campos obligatorios vacíos y confirmación (cancelada; no se cerró ninguna
caja). Capturas y métricas: `QA-AUDITORIA/dolar-permisos-20261219/capturas/antes-l8/chromium/`. axe (wcag2a, wcag2aa, wcag21aa, wcag22aa)
sin violaciones en los 28 estados medidos; sin desborde horizontal ni errores de consola; foco visible en todo el recorrido.

## Design Health Score

| # | Heurística | Nota | Hallazgo principal |
|---|---|---|---|
| 1 | Visibilidad del estado | 3 | Diferencia en vivo por moneda, chips, todos los errores a la vez, aviso irreversible fijo; la tarjeta de diferencia en pesos nunca toma el tono del estado (la de dólares sí) |
| 2 | Lenguaje del usuario | 3 | Vocabulario de arqueo propio («Dólares billete», «Contar por denominación», «No se suma a los pesos»); «Caja fisica esperada» sin tilde, voces mezcladas (usted y vos), «US$ 20,00 en dólares» |
| 3 | Control y libertad | 3 | Cancelar y Volver, confirmación cancelable, desplegable de dólares encontrados; Cancelar descarta el conteo sin aviso |
| 4 | Consistencia | 2 | Pesos y dólares parecen dos componentes: tono de la tarjeta, signo (`-$` contra `−US$`/`+US$`), color del importe (rosa 500 contra peligro 400), panel de justificación (pegado y con sombra en pesos; separado y sin sombra en dólares), ayuda y mensajes de error en voces distintas |
| 5 | Prevención de errores | 3 | Justificación exigida solo con diferencia, confirmación con ambas diferencias, doble envío bloqueado; el cierre exacto no pide confirmación (decisión del propietario) |
| 6 | Reconocer antes que recordar | 3 | Esperado visible junto a cada campo y desglose del de dólares; «Contar por denominación» abre otra pestaña y el total hay que copiarlo a mano |
| 7 | Flexibilidad y eficiencia | 2 | Teclado completo y Enter envía; sin contador de denominaciones en la misma pantalla, sin atajos |
| 8 | Diseño minimalista | 3 | Cabe en una pantalla desde 1366; tarjeta dentro de tarjeta (resultado y justificación dentro de la tarjeta de moneda), aviso rojo permanente, dos KPI lima compitiendo con el botón primario |
| 9 | Recuperación de errores | 3 | Error pegado al campo, foco en el primero, conserva lo cargado; «Este campo es obligatorio.» genérico en dólares contados |
| 10 | Ayuda | 3 | Ayuda en línea en cada diferencia, desglose del esperado en dólares, explicación del desplegable; sin ayuda sobre la tolerancia |
| **Total** | | **28/40** | **Bueno (banda baja)** |

## Design Specificity Verdict

**Revisión (A):** específica en contenido y en flujo: arqueo por moneda con el esperado al lado del campo, dólares billete que no se suman a
los pesos, declaración opcional de dólares encontrados como sobrante, cheques informativos fuera del efectivo y aviso irreversible fijo. La
composición (franja de KPIs, dos tarjetas de formulario, barra al pie) es la de cualquier herramienta de gestión, apropiada para el modo
Operate. Lo que la debilita no es la estructura sino la ejecución desigual entre monedas: la tarjeta de dólares (L6) habla el idioma del
módulo (`.result-card.is-*`, signo, tono 400, ayuda en voseo) y la de pesos conserva el JavaScript anterior (utilidades Tailwind reescritas
sobre `className`, tono 500, ayuda formal), así que el cajero lee dos sistemas de señales lado a lado en el momento de más riesgo.

**Detector (B), escaneo de fuente:** `impeccable detect --json Views/Caja/Cerrar_tw.cshtml` → 0 hallazgos (salida 0).

**Detector (B), superposición en navegador:** `detect.js` inyectado en Chromium (sin bloqueo de CSP en la copia QA) a 1366 y 390, sin y con
dólares y con diferencias cargadas: 31–37 hallazgos por vista. Propios de esta pantalla:
- `gpt-thin-border-wide-shadow` en `.cierre-acciones` (borde de 1 px + sombra de 24 px de desenfoque): coincide con la regla
  Flat-By-Default de DESIGN.md; la barra flota sobre el contenido, así que una separación está justificada, pero no una sombra ancha.
- `flat-type-hierarchy` (h1 16,8 px, cuerpo 13–14 px, salto 1,20:1): `.page-title` es del módulo entero; se registra, no se toca aquí.
Ajenos a la pantalla (cáscara global): `layout-transition` en la barra lateral, `clipped-overflow-container` en el contenedor de la app,
sombras de los paneles de notificaciones, notas y usuario, `dark-glow` del botón del modal de incidencias y `skipped-heading` de los modales
globales. **Falsos positivos:** todos los `text-occlusion` (miden el contenido del `<details>` cerrado de cotizaciones del encabezado).

**Coincidencias:** A y B coinciden en la sombra de la barra. B no ve la inconsistencia entre monedas (no es un patrón mecánico).

## Overall Impression

Una pantalla de cierre seria y bien resuelta en lo estructural: cabe en una pantalla en escritorio, el botón está siempre al alcance y el
servidor y el cliente informan los mismos errores a la vez. La mayor oportunidad es que las dos monedas hablen el mismo idioma visual y de
copia: hoy la de pesos, la más usada, es la menos pulida.

## What's Working

- **El esperado al lado del campo, por moneda.** El cajero no tiene que subir a los KPIs para comparar; en dólares se desglosa fondo,
  ingresos y egresos y se aclara que no se suma a los pesos.
- **Errores completos y pegados al campo.** Un solo intento informa efectivo, dólares y ambas justificaciones, con foco en el primero y
  `scroll-padding` para que la barra fija no lo tape.
- **Divulgación progresiva honesta.** La justificación aparece solo con diferencia; los dólares encontrados quedan plegados hasta que hacen
  falta y se abren solos si el servidor devuelve un error ahí.

## Priority Issues

**[P2] Pesos y dólares no comparten el lenguaje de estado**
- **Why it matters:** al cerrar, el cajero compara ambas tarjetas. Un faltante en pesos se ve en una tarjeta neutra con importe rosa 500 y
  guion ASCII; un faltante en dólares, en una tarjeta teñida con importe peligro 400 y signo «−»; el exacto en dólares se tiñe de verde y en
  pesos no. La señal de «todo cuadra» del final del turno es desigual, y el rosa 500 sobre fondo oscuro es el tono que DESIGN.md prohíbe para
  texto. «Diferencia en dólares» además parte en dos líneas a 1366 y descuadra las tarjetas.
- **Fix:** `caja-cerrar.js` aplica `is-ok`/`is-warn`/`is-bad` a la tarjeta de pesos como en dólares (el tono y el color 400 salen de
  `.result-card.is-*`), mismo formato de signo (`+`/`−`), misma ayuda («Sobran/Faltan $ X: justificá la diferencia en pesos.»); rótulo
  «Diferencia» en ambas tarjetas (la moneda ya la dicen el título y el importe).
- **Suggested command:** /impeccable polish

**[P2] El panel de justificación en pesos se desarma al primer cálculo**
- **Why it matters:** `setStatus` reescribe `className` con utilidades (`rounded-2xl border p-5 shadow-sm …`), borra
  `cierre-moneda__justificacion` y el panel queda pegado a la tarjeta de diferencia (0 px; en dólares, 14 px), con una sombra que el sistema
  no usa y 10 px de relleno contra 20 px del panel de dólares. Es el estado que más se ve cuando hay que justificar.
- **Fix:** normalizar ambos paneles desde `caja-module.css` con el selector por id que ya usa el módulo (margen, relleno compacto, radio de
  panel de 12 px, sin sombra), para que dentro de la tarjeta de moneda pesen menos (hoy son tarjeta dentro de tarjeta).
- **Suggested command:** /impeccable polish

**[P2] Mensajes de error en dos voces y uno genérico**
- **Why it matters:** en el mismo intento aparecen «Debe proporcionar una justificación para la diferencia encontrada» (usted) y «Justificá
  la diferencia en dólares para cerrar la caja.» (vos); con los campos vacíos, «El efectivo contado es obligatorio» junto a «Este campo es
  obligatorio.» (mensaje por defecto de jquery.validate, no nombra el campo).
- **Fix:** mensaje del cliente para pesos en voseo y paralelo al de dólares; `data-msg-required` en dólares contados con el mismo patrón
  que el de pesos. El mensaje del servidor (`DiferenciaCajaSinJustificacionException.MensajePesos`) queda para el coordinador (C#).
- **Suggested command:** /impeccable clarify

**[P2] Barra de acción: objetivos de 38 px en móvil y alarma permanente**
- **Why it matters:** DESIGN.md fija 44 px para controles y ERP-UI-STANDARD §7 pide ~40 px en móvil; Cancelar y Cerrar caja miden 38 px a
  390. El aviso entero en rojo desde que se abre la pantalla es una alarma constante (el riesgo lo comunica el rótulo, no el párrafo); la
  sombra ancha la marca el detector.
- **Fix:** 44 px en táctil y en anchos de móvil; el rótulo «El cierre es irreversible» y el icono en rojo, el detalle en texto secundario;
  sombra corta con desplazamiento.
- **Suggested command:** /impeccable adapt

**[P3] Microcopia y formato de importes**
- **Why it matters:** «Caja fisica esperada» (sin tilde, cuando la conciliación dice «Caja física esperada»); la confirmación dice
  «un faltante de US$ 20,00 en dólares»; el helper Razor `Usd()` separa «US$» del importe con un espacio común y a 1366 corta
  «egresos US$ / 0,00)».
- **Fix:** tilde; quitar «en dólares» después de un importe en US$; espacio no separable en `Usd()` (igual que `TheBury.formatUsd`).
- **Suggested command:** /impeccable clarify

## Persona Red Flags

**Casey (móvil, una mano):** Cancelar y Cerrar caja de 38 px; la barra ocupa 92 px de 844; «Contar por denominación» abre otra pestaña y
obliga a volver y copiar el total a mano.

**Sam (lector de pantalla y teclado):** los chips anuncian «Faltante» o «Sobrante» sin moneda ni importe; con diferencia en ambas monedas se
oye dos veces «Faltante» sin contexto. Orden de tabulación lógico, desplegable operable con Enter, errores con `role="alert"`.

**Alex (usuario experto):** Enter envía y valida; el enlace «Contar por denominación» agrega una parada de tabulación entre el importe y la
justificación; no hay contador de denominaciones en la misma pantalla.

**Cajero de cierre de turno (persona del proyecto, PRODUCT.md: tres empleados con rol de caja):** al final de un turno largo busca una señal
inequívoca de «cuadra». En dólares la tiene (tarjeta verde, «Los dólares coinciden con lo esperado.»); en pesos, un «$ 0,00» verde en una
tarjeta neutra y una frase larga. El cierre exacto sale en un clic, sin resumen previo.

## Minor Observations

- Dos KPI lima («Caja física esperada» y «Dólares esperados») compiten con el botón primario lima (The One Voice Rule); `.kpi--accent` es
  convención del módulo entero, no se cambia en esta pantalla.
- Importes del servidor sin espacio («$794.000,00») y del cliente con espacio («$ 500,00»): convención del ERP, fuera de alcance.
- Títulos de tarjeta (leyenda de 14–15 px) más débiles que los importes de los KPIs; jerarquía tipográfica plana (detector).
- Flechas del `input type="number"` visibles al enfocar en escritorio.
- `#diferencia-icon` y `#total-real` ocultos se conservan como contrato del script.

## Cognitive Load

Checklist: foco único ✓, agrupación por moneda ✓, agrupación visual ✓, jerarquía visual parcial (lima repartido), una cosa por vez ✓,
pocas opciones ✓ (Cancelar / Cerrar caja), memoria de trabajo ✗ (conteo por denominación en otra pestaña), divulgación progresiva ✓.
Una falla y media: carga baja a moderada.

## Emotional Journey

Arranque tranquilo (campo enfocado, esperado visible), tensión bien contenida en el error (todo junto, foco en el primero) y final abrupto
en el caso feliz: el cierre exacto no tiene un momento de «todo cuadra» antes del clic irreversible.

## Questions to Consider

- ¿Y si «Contar por denominación» fuera un desplegable en la misma tarjeta que completa el efectivo contado?
- ¿El cierre exacto, siendo irreversible, también debería mostrar un resumen y pedir confirmación? (decisión del propietario)
- ¿En móvil hace falta la franja completa de cinco KPIs arriba del conteo, o alcanza con el esperado de cada tarjeta?
