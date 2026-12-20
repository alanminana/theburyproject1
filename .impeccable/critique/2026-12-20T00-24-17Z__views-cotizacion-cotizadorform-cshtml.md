---
target: Cotizador y asistente de Nueva Venta (tanda dólares L7)
total_score: 21
max_score: 40
na_heuristics: ""
p0_count: 0
p1_count: 3
target_identity: "file:D:\\git\\theburyproject1-t-dolar-permisos\\Views\\Cotizacion\\_CotizadorForm.cshtml"
target_fingerprint: "sha256:43685c7ba339fe8762d0433790e6b6a04dd9216013ed134b8cdcde19959a1351"
target_path: "D:\\git\\theburyproject1-t-dolar-permisos\\Views\\Cotizacion\\_CotizadorForm.cshtml"
timestamp: 2026-12-20T00-24-17Z
slug: views-cotizacion-cotizadorform-cshtml
---
Method: dual-agent (A: a679a72ec69e9205d · B: aecdcebb2fa8f00a3)

# Crítica L7 — Cotizador y asistente de Nueva Venta (2026-12-19)

Procedimiento: `.claude/skills/impeccable/reference/critique.md`, ejecutado por el coordinador porque la herramienta Skill rechaza
`impeccable` (deshabilitada para invocación del modelo en `skillOverrides`). Dos subagentes aislados: A (revisión de diseño, Playwright
propio en 1366/1920/390) y B (detector `impeccable detect --json` 0.1.5 + superposición en navegador en 1366/390). Sin escrituras en la
base salvo cálculos (`/api/cotizacion/simular`, `CalcularTotalesVenta`). Evidencia: `scratchpad/critica-a/`, `scratchpad/critica-b/`.
Complementa `L7-ux-heuristics.md` (Krug/Nielsen, 7/10 por pantalla).

## Design Health Score

| # | Heurística | Nota | Hallazgo principal |
|---|---|---|---|
| 1 | Visibilidad del estado | 2 | Pasos ocultos (contrato); el aviso de «Siguiente: Cliente» sale en `#cotizacion-feedback`, ~1000 px arriba del botón |
| 2 | Lenguaje del usuario | 2 | «Solo simulación. No modifica venta, stock ni caja.» junto a «Confirmar Mi Venta»; avisos de configuración que el vendedor no puede resolver |
| 3 | Control y libertad | 2 | «Cancelar» y «Ver guardadas» descartan el trabajo sin aviso |
| 4 | Consistencia | 1 | Dos buscadores de producto, dos de cliente, dos selectores de pago, dos fuentes, dos colores primarios |
| 5 | Prevención de errores | 2 | «Siguiente: Cliente» guarda, convierte y redirige cuando hay productos; con carrito vacío abre un paso vacío |
| 6 | Reconocer antes que recordar | 3 | Autocompletar, «Mejor precio», resumen lateral; en contra: pasos ocultos y precios sin rótulo en la línea |
| 7 | Flexibilidad y eficiencia | 2 | 28 tabulaciones del buscador a «Confirmar Mi Venta» (6 asas de arrastre); 2,3–2,6 pantallas para comparar en 1366 |
| 8 | Diseño minimalista | 2 | Hero que repite el título de la barra superior + descripción fija; franja de totales con 5 de 6 valores en $0 o repetidos |
| 9 | Recuperación de errores | 3 | Bloqueos con acción para resolverlos; en contra: el aviso fuera de pantalla |
| 10 | Ayuda | 2 | Mucha ayuda en línea; el significado de anticipo y descuento solo en `title=` |
| **Total** | | **21/40** | **Aceptable (banda baja)** |

## Design Specificity Verdict

**Revisión (A):** específico en contenido y genérico en composición. El comparador está hecho para este negocio (total final, cuotas,
recargo, «Mejor precio», equivalente US$, aptitud de crédito personal, armados, envío, por qué un medio no está disponible). La composición
es la de cualquier SaaS (dos paneles de formulario, franja de seis KPIs, tabla, barra al pie) y el paso Cotizar habla otro dialecto que
los pasos 2–6 (`--cz-*`, Inter, acento menta y botones en minúscula contra Hanken Grotesk, acento lima y botones en mayúscula).

**Detector (B):** 49 hallazgos `advisory`, una sola regla (`design-system-font-size`): clases `text-[9px]`, `text-[10px]` y `text-[11px]`
(9 en `_CotizadorForm.cshtml`, 40 en `_VentaWizardForm.cshtml`). **Falsos positivos al renderizar**: `theme-ml.css:69-71` y
`venta-module.css:514` las suben a 12–13 px (regla del piso de 12 px de DESIGN.md); en el navegador todas miden 12 o 13 px. Quedan como
deuda de fuente (clases arbitrarias en lugar de tokens), no como defecto visible.

**Superposición (B):** inyectada sin bloqueo (la app QA :5199 no envía CSP); 49–71 grupos por vista. Confirmados sobre elementos visibles:
- texto bajo el piso de 12 px: insignia «Dinámico por medio» 10,5 px (`venta-page-wizard.css:1951`), `.venta-label` 11 px
  (`venta-page-wizard.css:1890`), contador `bg-primary` 10 px y **rótulos del chip de cotizaciones del encabezado 11 px (`.cot-enc__rotulo`,
  `.cot-enc__cv`, código nuevo de esta tanda)**;
- Inter es el 55–68 % del texto visible del Cotizador (`cotizacion-simulador.css:83`), fuera de la fuente de DESIGN.md (coincide con A);
- jerarquía tipográfica plana (13 / 14,5 / 16 px, saltos de 1,12–1,16);
- tarjeta dentro de tarjeta en `#venta-sidebar-totales`; sombras amplias en el toast, la barra de totales y el hero a 390.
Falsos positivos: oclusión de texto dentro del `<details>` cerrado del encabezado y del icono de búsqueda con `pointer-events:none`;
mayúsculas, tracking, brillos y saltos de encabezado dentro de paneles o diálogos ocultos; «padding vertical 0» en botones de alto fijo;
guiones largos que son marcadores de valor vacío; «violeta neón» que es el glifo de tarjeta de crédito. Saltos de encabezado latentes
(h2→h4 «Datos de Tarjeta») al abrir el pago con tarjeta: no se probó ese estado.

Las superposiciones no quedan abiertas: el navegador era headless y se cerró; el servidor del detector se detuvo (`live-server stop --keep-inject`).

## Priority Issues

1. **[P1] El comparador y la acción para avanzar quedan bajo el pliegue en todos los anchos.**
   Cotizador con resultados: 2,27 pantallas en 1366 (comparador en y=906) y 3,07 en 390. Paso Cotizar del asistente: «Siguiente: Cliente»
   488 px bajo el pliegue en 1366 con el carrito vacío y 1036 px con resultados (1665 px en 390). Causas: hero de 180 px (título repetido,
   migas, descripción fija), panel Cliente de 522 px con hueco de 112–255 px bajo Productos, franja de totales a todo el ancho (83 + 20 px),
   filas del comparador de ~65 px con 12 px entre grupos. Coinciden A, `L7-ux-heuristics` H-1/H-2/H-3 y las medidas propias.
   **Arreglo:** hero de una fila sin descripción ni migas; totales en el hueco de la columna de Productos; filas y separaciones del
   comparador más compactas; barra de avance fija de una fila en el paso Cotizar.
2. **[P1] Avisos y progreso fuera de la vista.** El aviso del botón de avance aparece arriba de todo; el botón parece no hacer nada.
   **Arreglo:** mensaje junto al botón (región `aria-live` de la barra de avance) y foco en el buscador de cliente.
3. **[P1] Dos caminos para terminar desde el paso Cotizar** («Confirmar Mi Venta» y «Siguiente: Cliente», que cambia de efecto según el carrito).
   Es una decisión de flujo comercial (cuál es el camino canónico en el mostrador): **no se cambia en esta tanda**; queda como decisión del propietario.
4. **[P2] Dos dialectos visuales y contraste bajo el piso del proyecto.** `--cz-text-4` (#8f84ac) da 5,43:1 en rótulos y cabeceras del
   comparador (DESIGN.md pide ≥ 6,4:1). **Arreglo en esta tanda:** contraste. Unificar acento y fuente con el resto del ERP es un rediseño
   del Cotizador (pantalla con maqueta propia): queda como decisión.
5. **[P2] Textos contradictorios o sin tildes.** «Solo simulación…» dentro de Nueva Venta; «no valido para creditos», «Cotizacion simulada
   correctamente.», «No hay configuracion activa…»; insignias decorativas («Cliente + contexto», «Dinámico por medio»).
   **Arreglo:** tildes y la nota de simulación fuera del asistente. Los avisos de configuración global quedan fuera de alcance (H-5).
6. **[P2] Texto renderizado bajo 12 px** (detector): insignia 10,5 px, `.venta-label` 11 px, contador 10 px y el chip de cotizaciones del encabezado 11 px.
7. **[P3] El campo de cantidad del carrito no muestra foco** (A, `foco-cantidad.png`).

## Persona Red Flags

- **Alex (mostrador todo el día):** 28 tabulaciones hasta confirmar; 2,27 pantallas de desplazamiento para comparar; botón de avance que cambia de efecto.
- **Sam (baja visión):** cantidad sin foco visible; rótulos a 5,43:1; paneles de pasos rotulados por pestañas ocultas; título del cajón de planes con «3 cuotas» repetido.
- **Casey (390 px):** barra superior del Cotizador de 163–194 px; totales fijos sin acción y el avance a 974–1665 px; contacto libre antes del buscador de clientes.

## Minor Observations

Precio unitario y subtotal sin rótulo en la línea del carrito; «Mejor precio» solo para Efectivo aunque Transferencia empata; la opción más
barata preseleccionada habilita «Confirmar Mi Venta»; «Confirmar Mi Venta» guarda la cotización antes de abrir su confirmación (leído en el
código, no ejecutado); en 1920 el comparador ocupa ~1550 px; el paso Cliente deja ~45 % vacío en 1920; «T. crédito» frente a «Tarjeta de crédito».

## Questions

Questions skipped: el informe tiene 7 Priority Issues (el procedimiento exige preguntar desde 3), pero el propietario ya fijó dirección,
alcance y límites al aprobar la tanda («priorizá la ergonomía real, la reducción de desplazamientos y espacios desperdiciados, sin
sacrificar legibilidad»; sin cambiar reglas de negocio) y pidió no pausar hasta presentar resultados. Se aplican P1-1, P1-2, P2-4
(contraste), P2-5 (tildes y nota), P2-6 y P3-7; P1-3 y la unificación visual de P2-4 quedan como decisiones del propietario en el informe
final. Desvío declarado del procedimiento.
