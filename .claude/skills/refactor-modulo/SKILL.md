---
name: refactor-modulo
description: "Refactor VERTICAL de un módulo de TheBuryProject detrás de su contrato congelado (I*Service, rutas, ViewModels, ids y data-*): mide el acoplamiento, detecta redundancia y código muerto con evidencia, caracteriza con tests antes de tocar cálculos y valida sin romper consumidores. Usar con 'refactor-modulo <modulo>' o al pedir refactorizar, optimizar o limpiar por dentro un módulo (venta, credito, caja, producto, cotizacion…). Barrido por tipo: purga-segura; objetivo visual: modulo-ui-refactor."
argument-hint: "<módulo>"
---

# /refactor-modulo `<modulo>`

Refactor **vertical** de un módulo: análisis → redundancia con evidencia → refactor detrás del contrato → validación → informe. Un módulo por corrida. Invariante: **no romper módulos relacionados**. Sin argumento: proponer el siguiente según el orden de abajo y pedir confirmación.

## Contrato congelado (no negociable)

- El módulo se refactoriza detrás de su `I<X>Service` (`Services/Interfaces/`): las firmas públicas no cambian dentro del lote.
- Si una firma debe cambiar, el módulo y **todos** sus consumidores van en el mismo lote, nunca sueltos.
- También son contrato: rutas y acciones, ViewModels y bindings, ids, `name` y `data-*` usados por JS o E2E (AGENTS → Frontend y UI).
- El backend es la autoridad de cálculo: no cambiar reglas de negocio sin diagnóstico y tests (AGENTS → Scope y seguridad).
- Un foco por micro-lote: no mezclar refactor interno con rework visual ni cambio funcional (AGENTS → Método de trabajo). Objetivo visual → `modulo-ui-refactor`; normalización de Razor → `normalize-razor-structure`.
- Pantallas cerradas en `docs/ui/UI-REFACTOR-STATUS.md`: no se modifican incidentalmente (CLAUDE.md). Si el refactor cambia lo renderizado de una, sale del lote salvo pedido explícito.

## Acoplamiento (medir siempre)

Los conteos envejecen: medir los consumidores no-test de cada `I<X>` (constructores, `GetRequiredService`) con `trace_path` (`direction: inbound`, `include_tests: false`) y confirmar con Grep. Clasificación al 2026-12-17:

- **Transversales** (no se refactorizan dentro de un lote de módulo): `ICurrentUserService`, `IRelojComercial`, `IFinancialCalculationService`.
- **Hubs** (contrato congelado y caracterización antes de tocar): `IProductoService`, `IConfiguracionPagoService`, `IVentaService`, `ICajaService`, `IMovimientoStockService`, `ICreditoService`, `IClienteService`, `IClienteAptitudService`.
- **Casi hoja:** Marca, Proveedor, Categoría, DocumentoCliente, Rol/Seguridad, Reporte/Dashboard.

## Orden de prioridad (hoja → hub → god class)

```
TIER A: seguridad → proveedor/marca/categoria → reporte/dashboard
TIER B: financial-calc → producto → configuracion-pago → movimiento-stock → caja → cliente
TIER C: cotizacion → precios → credito → venta → devolucion
```

Mora, tesorería y cuentas por pagar, órdenes de compra, documentos, moneda/dólares y Mercado Libre no se proponen solos: solo a pedido explícito (dinero, decisiones pendientes del propietario o integración externa). Si piden Tier C antes de estabilizar su dependencia de Tier B, advertir y ofrecer hacer primero la dependencia; decide el usuario.

## Resolver el módulo

Alias → `Controllers/<X>*Controller.cs`, `Services/<X>*.cs` con su `I<X>Service`, `Views/<X>/`. JS y CSS: los que **cargan** sus vistas (`@section Scripts`/`Styles`, parciales de estilos), no los de nombre parecido. Particularidades verificadas:

- Marcas y categorías no tienen carpeta de vistas: viven en `Views/Catalogo/` (`_Marcas.cshtml`, `_Categorias.cshtml`).
- Clases `partial` en varios archivos: `CajaService.Cheques.cs`, `CreditoService.Dolares.cs`, `ReporteService.ReferenciaUsd*.cs`, `CuentaPorPagarService.Anticipos.cs`.
- Dólares: `Services/Moneda/`. Documentos: `Services/Documentos/`. Mercado Libre: vistas en `Views/MercadoLibre1/` (`Extensions/MercadoLibre1ViewLocationExpander.cs`).
- Venta: validación en `ValidacionVentaService` y `Services/Validators/VentaValidator.cs`. El `Venta/Cotizar` legacy ya se retiró (54e1b3bf); el flujo canónico es `Cotizacion`.
- Crédito: `Architecture/ICreditoServiceContractAuditTests.cs` audita su contrato.

## Protocolo

### Paso 0 — Aislamiento y contexto
- Worktree propio desde `origin/main` (AGENTS → Entornos). `git status --short` y `git diff --stat` solo con cambios propios; el trabajo ajeno no se toca ni se guarda con `git stash`.
- Índice del worktree: `index_repository` en modo `fast` (AGENTS → "Índice vigente"). Si falla o está desactualizado, lectura directa y Grep (`codebase-memory-protocolo`).
- Historia: `git log --oneline -- <archivos del módulo>`, sus documentos en `docs/` y su fila en STATUS. No rehacer limpiezas ya cerradas.

### Paso 1 — Resolver y clasificar
Alias → módulo; si es ambiguo, preguntar. Confirmar el tier y advertir si es Tier C con dependencias sin estabilizar.

### Paso 2 — Analizar con evidencia
- Leer los archivos de entrada. Medir: lógica de negocio en controller, Razor o JS; duplicación interna (crear/editar, queries repetidas); código muerto; solapamiento entre servicios satélite.
- Lista exacta de consumidores entrantes de cada interfaz: es lo que no se puede romper.
- Canónico frente a legacy, duplicado o incierto (AGENTS → Método de trabajo).
- **JS del módulo**
  1. `<script>` inline: la lógica de dominio va al JS del módulo; el glue trivial (≤5 líneas, sin lógica) puede quedar y recibe nonce de `CspNonceTagHelper`. Handlers `on*=` prohibidos por la CSP: usar `data-action` de `wwwroot/js/csp-actions.js`.
  2. Funciones duplicadas entre archivos del módulo o que reimplementan helpers compartidos (`TheBury.escapeHtml`, `TheBury.formatCurrency`, `TheBury.confirmAction`; REGISTRY §4 y §6).
  3. Funciones sin llamadores, contando `data-fn` y afines vía `csp-actions.js`, eventos, callbacks globales y specs `e2e-js`.
  4. Archivos que no carga ninguna vista ni `_Layout.cshtml`.
- **CSS del módulo**
  1. `<style>` en vistas → CSS del módulo (REGISTRY §6); ≤3 reglas de inicialización de una librería pueden quedar con un comentario.
  2. Hojas que nada carga.
  3. Selectores sin uso en el HTML renderizado real, incluido el que genera JS (STANDARD §12).
  4. Reglas que duplican tokens o componentes compartidos (`theme-ml.css`, `palette.css`, `shared-components.css`, `erp-responsive-system.css`; p. ej. el `.shell` legacy frente a `.erp-page-shell-*`): converger según STANDARD §12.1.
  5. Hojas paralelas para la misma pantalla: consolidar en la canónica.
  6. Clases genéricas sin alcance → acotadas al contenedor del módulo; `erp-*` queda reservado a lo global.
- Antes de tocar código, listar `hallazgo — archivo:línea — evidencia → acción`. Aplicar solo lo probado. No tocar JS ni CSS de otros módulos salvo un destino acordado; los recursos compartidos (`_Layout.cshtml`, `shared-components.css`, `shared-ui.js`, `palette.css`, `tailwind*.css`) tienen un solo escritor (AGENTS → Ejecución paralela).

### Paso 3 — Planear el micro-lote
La intervención de menor riesgo que fortalezca el camino canónico. Un foco; archivos a tocar y firmas congeladas. Si requiere una decisión de negocio (retirar un flujo, cambiar una regla), consultar antes.

### Paso 4 — Caracterización primero
- Hubs y todo cálculo: tests que fijen el comportamiento público **antes** de refactorizar, con `csharp-testing` (xUnit, SQLite en memoria, stubs manuales, `RelojComercialFake`).
- Concurrencia y transacciones: los `*SqlServerTests` (sobre todo en `TheBuryProyect.Tests/Concurrency/`) requieren SQL Server y se habilitan con variables `QA_*`; omitidos en local no cuentan como pasados.
- Codex según `codex-review-protocolo`: dinero (Caja, Crédito, Venta, cuotas, mora), permisos, EF con datos o concurrencia = N2, con consulta de plan antes de implementar; el resto, N1.

### Paso 5 — Refactorizar detrás del contrato
Extraer privados, deduplicar, mover lógica de controller a service. Firmas públicas intactas. Borrar activos muertos solo tras verificar 0 referencias con las sondas de `purga-segura`.

### Paso 6 — Validar
- Build y tests focalizados del módulo y de cada consumidor entrante crítico. Comandos y cuelgues: `timeouts-y-procesos`. La suite completa la corre el CI (`integracion-por-tandas` §2). El riesgo alto, como un hub de dinero, se cubre con las clases de prueba del módulo y de sus consumidores, y con los workflows de SQL Server del CI.
- Si se tocó Razor, CSS o JS: levantar el ERP con `scripts/iniciar-erp-local.ps1`, recorrer todas las vistas del módulo con la matriz de viewports y estados de `ui-responsive-protocolo`, consola y requests. Sin prueba visual real no se afirma "CSS refactorizado OK". Utilidades Tailwind agregadas o quitadas: `npm run css:build` y `npm run css:check`.
- Reportes, PDF y exportes: comparar la salida antes y después.
- E2E existentes del módulo (`e2e*/`): no eliminar comportamiento cubierto por un e2e sin decisión explícita (CLAUDE.md → Evitar sobrevalidación).
- `git diff --check`.

### Paso 7 — Integrar
Commit local por micro-lote, con staging selectivo. Push, PR, CI y revisión: `integracion-por-tandas` (una PR por tanda; el refactor de un módulo viaja con tareas compatibles) y `codex-review-protocolo`. Si sigue otro lote, re-indexar (`index_repository`) y medir el impacto del diff con `detect_changes`.

### Paso 8 — Informe
Formato "Entregable" de AGENTS.md, más:

```
Contrato: I<X>Service intacto — consumidores verificados: <lista>
JS:  inline extraído | duplicados consolidados | código muerto | huérfanos   (o "ninguno")
CSS: inline extraído | huérfanos | selectores muertos | duplicación global | hojas paralelas | alcance de clases   (o "ninguno")
Tests: build OK · focalizados N/N · caracterización <sí/no aplica>
Viewports: <matriz de ui-responsive-protocolo> | no aplicó
```

Veredicto: `Listo para commit`, `Requiere ajuste` o `Bloqueado`. Cerrar con el siguiente módulo según el orden. Sin logs largos salvo error relevante (comando, mensaje, causa probable, archivo:línea, acción, estado final).

## Alcance

Solo el módulo pedido. Lo que aparezca fuera → deuda en el informe, sin corregir ni abrir subfases sin autorización.
