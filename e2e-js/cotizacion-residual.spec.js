// @ts-check
/**
 * Cotizador — cierre residual (2026-12-15).
 *
 * Punto 2: Crédito personal no se ofrece «Disponible» cuando la validación de venta que corre la conversión lo rechaza
 *          (dato `venta` de /api/cotizacion/aptitud-credito), aunque la aptitud del cliente diga «Apto».
 * Punto 3: un intento fallido de pasar a venta no deja otra cotización guardada: el reintento sin cambios reutiliza la
 *          del intento anterior; si algo cambió, el guardado nuevo la reemplaza (R-D2: lo hace el servidor en el mismo
 *          guardado, sin pedir el permiso de cancelar cotizaciones).
 * R1:      con la venta ya creada y pendiente de autorización, «Generar» otra vez no crea una segunda venta.
 * Total:   la barra muestra el total que calculó el servidor, sin volver a sumarle el envío.
 * B-9:     un cálculo rechazado porque falta el dólar de hoy suma «Configurar el dólar de hoy» (solo si el servidor lo manda);
 *          también el guardado y el paso a venta de un presupuesto en dólares que el servidor rechaza por lo mismo.
 *
 * Sin app ni base: el JS real del cotizador en una página sintética con CSP estricta; las respuestas del servidor se
 * controlan con page.route (los textos son los del servidor).
 *
 * Ejecutar:  node node_modules/playwright/cli.js test -c playwright.js-harness.config.js e2e-js/cotizacion-residual.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');

// Mismo recorte del modal de crédito que cotizacion-t3.spec.js (markup real de la vista, sin Razor).
const COTIZADOR = leer('Views/Cotizacion/_CotizadorForm.cshtml');
const MODAL_CREDITO = (/<div id="modal-confirmar-credito"[\s\S]*?(?=<!-- =+ MODAL: QUITAR PRODUCTO)/.exec(COTIZADOR)?.[0] ?? '')
    .replace(/@\*[\s\S]*?\*@/g, '').replace(/\s*else\s*\{[\s\S]*?<\/span>\s*\}/, '')
    .replace(/@if \(!puedeGenerarContrato\)\s*\{[\s\S]*?<\/p>\s*\}/, '').replace(/@if \(puedeGenerarContrato\)\s*\{([\s\S]*?<\/button>)\s*\}/, '$1')
    .replace(/hidden="@[^"]*"/g, '').replace(/min="@[^"]*" value="@[^"]*"/, 'value="2030-01-15"');

const MOTIVO_SIN_LIMITE = 'No hay límite de crédito configurado para el puntaje del cliente.';
// Texto de CotizacionConversionService cuando la validación de venta da NoViable.
const RECHAZO_CONVERSION = 'Crédito personal no está disponible para este cliente en este momento: OPERACIÓN NO VIABLE: El cliente no cumple '
    + `los requisitos mínimos para crédito.. Requisitos pendientes: ${MOTIVO_SIN_LIMITE}. Elegí otro medio de pago o resolvé la situación `
    + 'crediticia del cliente antes de continuar.';
const R1_MENSAJE = 'La venta quedó guardada, pero necesita autorización antes de armar el crédito. Seguí desde la venta.';

const SIMULACION = {
    exitoso: true, subtotal: 100000, descuentoTotal: 0, totalBase: 100000, productos: [], errores: [], advertencias: [],
    opcionesPago: [
        { medioPago: 0, nombreMedioPago: 'Efectivo', estado: 'Disponible', disponible: true,
            planes: [{ plan: 'Contado', cantidadCuotas: 1, total: 100000, valorCuota: 100000, recargoPorcentaje: 0 }] },
        { medioPago: 5, nombreMedioPago: 'Crédito personal', estado: 'Disponible', disponible: true, planes: [
            { plan: '6 cuotas', cantidadCuotas: 6, total: 130000, valorCuota: 21666.67, recargoPorcentaje: 0, interesPorcentaje: 30, saldoAFinanciar: 100000 },
            { plan: '12 cuotas', cantidadCuotas: 12, total: 160000, valorCuota: 13333.33, recargoPorcentaje: 0, interesPorcentaje: 60, saldoAFinanciar: 100000 },
        ] },
    ],
};

/** Aptitud del cliente «Apto» con la validación de cupo desactivada (dataset E2E) y, opcionalmente, el dato `venta`. */
function aptitud(venta, extra = {}) {
    return {
        estado: 'Apto', apto: true, motivo: null, motivos: [], cupoEvaluado: false, cupoDisponible: 0, montoSolicitado: 100000,
        excedeCupo: false, faltante: 0, mora: { tiene: false, dias: 0 },
        referencias: { evaluada: false, requeridas: 0, verificadas: 0, cumple: true, url: '/Cliente/Details/7#referencias-card' },
        documentacion: { completa: true, faltantes: [] },
        ...(venta === undefined ? {} : { venta }),
        ...extra,
    };
}
const VENTA_SIN_LIMITE = { noViable: true, requiereAutorizacion: false, motivos: [MOTIVO_SIN_LIMITE] };
const VENTA_DISPONIBLE = { noViable: false, requiereAutorizacion: false, motivos: [] };

/**
 * Monta el cotizador real con un cliente y un producto ya cargados y la simulación hecha (Efectivo elegido).
 * @param {import('playwright/test').Page} page
 * @param {{ puedeCobrar?: boolean, aptitud?: object, convertir?: (n: number, id: number) => object, preflight?: (n: number) => object, simular?: (pedido: any) => object, guardar?: (n: number) => object | null, extraHtml?: string }} opciones
 */
async function montarCotizador(page, opciones = {}) {
    const errores = [];
    const guardadas = [];
    const convertidas = [];
    const preflights = [];
    const canceladas = [];
    let proximoId = 101;
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });

    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/cotizacion-simulador.css"><style>.hidden{display:none!important}</style></head><body>
<input type="hidden" name="__RequestVerificationToken" value="token-harness">
<div class="cotz-app" data-cotizacion-simulador data-puede-excepcion-documental="false" data-puede-confirmar-credito="true"
     data-puede-cobrar="${opciones.puedeCobrar ?? true}" data-puede-preparar-credito="true">
  <div id="cotizacion-feedback" class="hidden" role="status"></div>
  <div id="cotizacion-cliente-buscador"><input id="cotizacion-cliente-buscar" aria-label="Buscar cliente"><div id="cotizacion-clientes-dropdown" class="hidden"></div></div>
  <input type="hidden" id="cotizacion-cliente-id">
  <div id="cotizacion-cliente-seleccionado" class="hidden"><span id="cotizacion-cliente-nombre"></span> <span id="cotizacion-cliente-doc"></span></div>
  <div id="cotizacion-aptitud-credito" class="hidden"></div>
  <input id="cotizacion-producto-buscar" aria-label="Buscar producto"><div id="cotizacion-productos-dropdown" class="hidden"></div>
  <div id="cotizacion-productos-tbody"></div>
  <textarea id="cotizacion-observaciones" aria-label="Observaciones"></textarea>
  <div id="cotizacion-resultados-vacio"></div>
  <div id="cotizacion-resultados" class="hidden"><table class="cotz-tabla"><tbody id="cotizacion-resultados-tbody"></tbody></table></div>
  <div id="plan-elegibilidad" class="hidden"></div><button type="button" data-cotizacion-elegir-drawer>Elegir esta opción</button>
  <div id="cotizacion-bloqueos" class="hidden"><p id="cotizacion-bloqueos-titulo"></p><ul id="cotizacion-bloqueos-lista"></ul></div>
  <p id="cotizacion-pagos-error"></p>
  <button type="button" id="cotizacion-guardar">Guardar cotización</button>
  <button type="button" id="btn-cotizar-siguiente">Completar después</button>
  <button type="button" id="cotizacion-continuar"><span data-continuar-label>Cobrar ahora</span></button>
  ${MODAL_CREDITO}
  ${opciones.extraHtml ?? ''}
</div>
<script src="/js/fecha-defaults.js"></script><script src="/js/input-rules.js"></script><script src="/js/shared-ui.js"></script><script src="/js/configurar-faltante.js"></script><script src="/js/cotizacion-simulador-ui.js"></script><script src="/js/cotizacion-simulador.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const { pathname } = new URL(req.url());
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${pathname}`) });
        if (pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${pathname}`) });
        if (pathname === '/cotizador') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (pathname === '/Cotizacion/BuscarClientes') {
            return route.fulfill({ json: [{ id: 7, nombre: 'Ana', apellido: 'Martinez', tipoDocumento: 'DNI', numeroDocumento: '30111222', display: 'Martinez, Ana' }] });
        }
        if (pathname === '/Cotizacion/BuscarProductos') {
            return route.fulfill({ json: [{ id: 1, nombre: 'Heladera', codigo: 'P1', precioVenta: 100000, stockActual: 5 }] });
        }
        if (pathname === '/api/cotizacion/simular') return route.fulfill({ json: opciones.simular ? opciones.simular(req.postDataJSON()) : SIMULACION });
        if (pathname === '/api/cotizacion/aptitud-credito') return route.fulfill({ json: opciones.aptitud ?? aptitud(VENTA_DISPONIBLE) });
        if (pathname === '/api/cotizacion/guardar') {
            guardadas.push(req.postDataJSON());
            // Un rechazo del servidor (la respuesta que arme el test) o, sin él, la cotización guardada.
            const rechazo = opciones.guardar?.(guardadas.length);
            if (rechazo) return route.fulfill(rechazo);
            const id = proximoId++;
            return route.fulfill({ json: { id, numero: `COT-${id}`, detalleUrl: `/Cotizacion/Detalles/${id}` } });
        }
        const conversion = /^\/api\/cotizacion\/(\d+)\/(conversion\/convertir|conversion\/preflight|cancelar)$/.exec(pathname);
        if (conversion) {
            const id = Number(conversion[1]);
            if (conversion[2] === 'cancelar') {
                canceladas.push({ id, motivo: req.postDataJSON()?.motivo });
                return route.fulfill({ json: { exitoso: true } });
            }
            if (conversion[2] === 'conversion/preflight') {
                preflights.push(id);
                return route.fulfill(opciones.preflight ? opciones.preflight(preflights.length) : { json: { listo: true, bloqueos: [] } });
            }
            convertidas.push(id);
            return route.fulfill(opciones.convertir
                ? opciones.convertir(convertidas.length, id)
                : { status: 400, json: { errores: [RECHAZO_CONVERSION], advertencias: [] } });
        }
        return route.fulfill({ json: {} });
    });

    await page.goto(`${ORIGIN}/cotizador`);
    await page.fill('#cotizacion-cliente-buscar', 'Martinez');
    await page.getByRole('option', { name: 'Martinez, Ana' }).click();
    await page.fill('#cotizacion-producto-buscar', 'Heladera');
    await page.getByRole('option', { name: 'Heladera' }).click();
    await expect(filaCredito(page)).toBeVisible();
    await expect(page.locator('#cotizacion-aptitud-credito')).toBeVisible();
    await expect(page.locator('#cotizacion-aptitud-credito')).not.toContainText('Evaluando');
    await expect(completar(page)).toBeEnabled();
    return { errores, guardadas, convertidas, preflights, canceladas };
}

const filaCredito = (page) => page.locator('#cotizacion-resultados-tbody tr.parent', { hasText: 'Crédito personal' });
// La fila de la forma de pago ya es su primer plan; los demás se despliegan debajo.
const planesCredito = (page) => page.locator('#cotizacion-resultados-tbody tr[data-group="g5"], #cotizacion-resultados-tbody tr[data-g="g5"]');
const verMasPlanes = (page) => filaCredito(page).getByRole('button', { name: 'Ver 1 plan más' }).click();
const feedback = (page) => page.locator('#cotizacion-feedback');
const completar = (page) => page.getByRole('button', { name: 'Completar después' });

/** «Completar después»: guarda la cotización y la convierte en una venta sin confirmar. */
async function completarDespues(page, h, convertidasEsperadas) {
    await completar(page).click();
    await expect.poll(() => h.convertidas.length).toBe(convertidasEsperadas);
    // El botón queda deshabilitado durante todo el intento: habilitado otra vez = el intento terminó.
    await expect(completar(page)).toBeEnabled();
    await expect(feedback(page)).toContainText(MOTIVO_SIN_LIMITE);
}

async function capturar(page, nombre) {
    const dir = process.env.EVIDENCIA_DIR;
    if (!dir) return;
    for (const width of [1440, 390]) {
        await page.setViewportSize({ width, height: 900 });
        await page.screenshot({ path: path.join(dir, `${nombre}-${width}.png`), fullPage: true });
    }
}

// ---------------------------------------------------------------- punto 3

test('punto 3: «Completar después» falla dos veces sin cambios → una sola cotización nueva, reintentada', async ({ page }) => {
    const h = await montarCotizador(page);
    await completarDespues(page, h, 1);
    await completarDespues(page, h, 2);

    expect(h.guardadas).toHaveLength(1);
    expect(h.convertidas).toEqual([101, 101]);
    expect(h.canceladas).toEqual([]);
    expect(h.errores).toEqual([]);
});

test('punto 3 / R-D2: con un cambio entre intentos se guarda otra que reemplaza a la anterior en el mismo guardado, sin pedir cancelarla', async ({ page }) => {
    const h = await montarCotizador(page);
    await completarDespues(page, h, 1);
    await page.fill('#cotizacion-observaciones', 'Entregar por la tarde');
    await completarDespues(page, h, 2);
    // Un tercer intento sin más cambios reutiliza la nueva.
    await completarDespues(page, h, 3);

    expect(h.guardadas).toHaveLength(2);
    expect(h.guardadas[0].reemplazaCotizacionId).toBeUndefined();
    expect(h.guardadas[1].observaciones).toBe('Entregar por la tarde');
    expect(h.guardadas[1].reemplazaCotizacionId).toBe(101);
    expect(h.convertidas).toEqual([101, 102, 102]);
    // Ya no se llama a /cancelar (exige cotizaciones.cancel, que el Vendedor no tiene).
    expect(h.canceladas).toEqual([]);
    expect(h.errores).toEqual([]);
});

test('punto 3: «Cobrar ahora» bloqueado dos veces sin cambios → una sola cotización', async ({ page }) => {
    const h = await montarCotizador(page, {
        preflight: () => ({ json: { listo: false, bloqueos: [{ codigo: 'caja', mensaje: 'No hay una caja abierta para confirmar la venta.' }] } }),
    });
    const confirmar = page.locator('#cotizacion-continuar');
    await confirmar.click();
    await expect(page.locator('#cotizacion-bloqueos')).toContainText('No hay una caja abierta');
    await expect(confirmar).toBeEnabled();
    await confirmar.click();
    await expect.poll(() => h.preflights.length).toBe(2);
    await expect(confirmar).toBeEnabled();

    expect(h.guardadas).toHaveLength(1);
    expect(h.preflights).toEqual([101, 101]);
    expect(h.canceladas).toEqual([]);
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- Permiso de cobro

test('sin permiso para cobrar no se ofrece «Cobrar ahora»; con crédito el mismo botón prepara el contrato', async ({ page }) => {
    const h = await montarCotizador(page, { puedeCobrar: false });
    const continuar = page.locator('#cotizacion-continuar');
    const guardar = page.locator('#btn-cotizar-siguiente');

    await expect(continuar).toBeHidden();
    await expect(guardar).toHaveClass(/btn-erp-primary/);

    await verMasPlanes(page);
    await planesCredito(page).getByRole('button', { name: /^Elegir/ }).first().click();
    await expect(continuar).toBeVisible();
    await expect(continuar).toHaveText('Seguir con el crédito');
    await expect(guardar).toHaveClass(/btn-erp-secondary/);
    expect(h.errores).toEqual([]);
});

test('con permiso para cobrar, «Cobrar ahora» es la acción principal', async ({ page }) => {
    await montarCotizador(page);

    await expect(page.locator('#cotizacion-continuar')).toBeVisible();
    await expect(page.locator('#btn-cotizar-siguiente')).toHaveClass(/btn-erp-secondary/);
});

// ---------------------------------------------------------------- R1

test('R1: venta creada pendiente de autorización → se ofrece abrirla y «Generar» otra vez no crea otra venta', async ({ page }) => {
    const h = await montarCotizador(page, {
        aptitud: aptitud({ noViable: false, requiereAutorizacion: true, motivos: ['Referencias verificadas insuficientes: 0 de 1 requeridas'] }, {
            estado: 'RequiereAutorizacion', apto: false, motivos: ['Referencias verificadas insuficientes: 0 de 1 requeridas'],
            referencias: { evaluada: true, requeridas: 1, verificadas: 0, cumple: false, url: '/Cliente/Details/7#referencias-card' },
        }),
        convertir: (n) => ({ json: { exitoso: true, ventaId: 500 + n, numeroVenta: `VTA-${500 + n}`, creditoId: null, ventaConfirmada: false, errores: [], advertencias: [] } }),
    });
    await planesCredito(page).first().getByRole('button', { name: 'Solicitar autorización' }).click();
    await page.locator('#cotizacion-continuar').click();
    const modal = page.locator('#modal-confirmar-credito');
    await expect(modal).toBeVisible();

    const generar = page.locator('#cotizacion-credito-generar');
    const error = page.locator('#cotizacion-credito-error');
    const venta = page.locator('#cotizacion-credito-ver-contrato');
    await generar.click();
    await expect(error).toHaveText(R1_MENSAJE);
    await expect(venta).toBeVisible();
    await expect(venta).toHaveAttribute('href', '/Venta/Edit/501');
    await expect(venta).toContainText('Abrir la venta');
    await capturar(page, 'r1-harness-venta-pendiente');
    await page.setViewportSize({ width: 1280, height: 720 });

    // Otro «Generar» sin cambios: el mismo aviso, sin otra cotización ni otra venta.
    await page.evaluate(() => { const e = document.getElementById('cotizacion-credito-error'); if (e) e.textContent = ''; });
    await expect(generar).toBeEnabled();
    await generar.click();
    await expect(error).toHaveText(R1_MENSAJE);
    await expect(generar).toBeEnabled();

    expect(h.guardadas).toHaveLength(1);
    expect(h.convertidas).toEqual([101]);
    await expect(venta).toHaveAttribute('href', '/Venta/Edit/501');
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- punto 2

test('punto 2: cliente «Apto» cuya venta se rechaza por falta de límite → Crédito personal No apto, con el motivo del servidor', async ({ page }) => {
    const h = await montarCotizador(page, { aptitud: aptitud(VENTA_SIN_LIMITE) });

    await expect(filaCredito(page)).toContainText('No apto');
    await expect(filaCredito(page)).toContainText(MOTIVO_SIN_LIMITE);
    await verMasPlanes(page);
    await expect(planesCredito(page)).toHaveCount(2);
    for (const fila of await planesCredito(page).all()) {
        await expect(fila).toContainText('No disponible');
        await expect(fila.locator('[data-cotizacion-elegir]')).toHaveCount(0);
    }
    const tarjeta = page.locator('#cotizacion-aptitud-credito');
    await expect(tarjeta).toContainText('No apto');
    await expect(tarjeta).toContainText(MOTIVO_SIN_LIMITE);
    await expect(tarjeta).not.toContainText('Cupo: sin validar');

    // El detalle del plan tampoco ofrece elegirlo y da el mismo motivo.
    await filaCredito(page).getByRole('button', { name: 'Ver cuotas' }).click();
    await expect(page.locator('#plan-elegibilidad')).toContainText('No apto');
    await expect(page.locator('#plan-elegibilidad')).toContainText(MOTIVO_SIN_LIMITE);
    await expect(page.locator('[data-cotizacion-elegir-drawer]')).toBeDisabled();

    // Los demás medios siguen disponibles.
    await expect(page.locator('#cotizacion-continuar')).toBeEnabled();
    await capturar(page, 'p2-harness-sin-limite');
    expect(h.errores).toEqual([]);
});

test('punto 2: con límite (venta viable) Crédito personal sigue elegible', async ({ page }) => {
    const h = await montarCotizador(page, { aptitud: aptitud(VENTA_DISPONIBLE) });

    await verMasPlanes(page);
    await expect(filaCredito(page)).not.toContainText('No apto');
    await expect(planesCredito(page).getByRole('button', { name: /^Elegir/ })).toHaveCount(2);
    await expect(page.locator('#cotizacion-aptitud-credito')).toContainText('Apto');
    await expect(page.locator('#cotizacion-aptitud-credito')).not.toContainText('No apto');
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- total a cobrar
// El total de cada plan ya incluye el envío (CotizacionPagoCalculator): la barra le volvía a sumar $500 y prometía otro importe que el cobrado.
const ENTREGA = `<input type="hidden" id="cotizacion-servicios-json" value='[{"tipo":1,"nombre":"Ciudad","precio":500,"envio":true}]'>
<p id="cotizacion-totales-bar"><span id="cotizacion-seleccion-resumen"></span> <strong id="cotizacion-seleccion-total-a-cobrar"></strong></p>
<label><input type="radio" id="cotizacion-retira-local" form="cotizacion-sin-formulario" checked> Retira</label>
<label><input type="radio" id="cotizacion-tiene-envio" form="cotizacion-sin-formulario"> Envío</label>
<div id="cotizacion-envio" class="hidden"><select id="cotizacion-envio-tipo" aria-label="Tipo de envío"><option value="">Elegí</option><option value="1">Ciudad</option></select></div>
<details id="cotizacion-desglose"><summary>Ver desglose</summary><dl><div id="cotizacion-seg-envio"><dt>Envío</dt><dd id="cotizacion-envio-importe"></dd></div></dl></details>`;

test('el total a cobrar es el del servidor: el envío no se suma otra vez', async ({ page }) => {
    const h = await montarCotizador(page, {
        extraHtml: ENTREGA,
        simular: (pedido) => {
            const envio = pedido.tipoEnvio === 1 ? 500 : 0;
            return {
                ...SIMULACION, importeEnvio: envio, totalProductos: 100000, totalBase: 100000 + envio,
                opcionesPago: SIMULACION.opcionesPago.map((o) => ({ ...o, planes: o.planes.map((p) => ({ ...p, total: p.total + envio })) })),
            };
        },
    });
    const total = page.locator('#cotizacion-seleccion-total-a-cobrar');
    await expect(total).toHaveText(/100\.000,00$/);

    await page.getByRole('radio', { name: 'Envío' }).check();
    await page.getByLabel('Tipo de envío').selectOption('1');
    // Mientras se vuelve a calcular no queda a la vista el importe viejo.
    await expect(total).toHaveText('—');
    await expect(total).toHaveText(/100\.500,00$/);
    await page.getByText('Ver desglose').click();
    await expect(page.locator('#cotizacion-envio-importe')).toHaveText(/^\$\s?500,00$/);
    expect(h.errores).toEqual([]);
});

test('la forma de pago elegida se conserva al cambiar la venta; si deja de ofrecerse, vuelve la más barata', async ({ page }) => {
    let conCredito = true;
    const h = await montarCotizador(page, {
        aptitud: aptitud(VENTA_DISPONIBLE), extraHtml: ENTREGA,
        simular: () => ({ ...SIMULACION, opcionesPago: conCredito ? SIMULACION.opcionesPago : SIMULACION.opcionesPago.slice(0, 1) }),
    });
    const elegida = page.locator('#cotizacion-seleccion-resumen');
    const total = page.locator('#cotizacion-seleccion-total-a-cobrar');
    await expect(elegida).toContainText('Efectivo');
    await verMasPlanes(page);
    await planesCredito(page).getByRole('button', { name: /^Elegir/ }).first().click();
    await expect(elegida).toContainText('6 cuotas');

    await page.getByRole('radio', { name: 'Envío' }).check();
    await page.getByLabel('Tipo de envío').selectOption('1');
    await expect(total).toHaveText('—');
    await expect(elegida).toContainText('6 cuotas');
    await expect(total).toHaveText(/130\.000,00$/);

    conCredito = false;
    await page.getByLabel('Tipo de envío').selectOption('');
    await expect(elegida).toContainText('Efectivo');
    await expect(total).toHaveText(/100\.000,00$/);
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- B-9: rechazo por configuración faltante

test('B-9: un cálculo rechazado por falta del dólar de hoy ofrece «Configurar el dólar de hoy» con la vuelta al cotizador', async ({ page }) => {
    let configurar;
    let falla = false;
    const RECHAZO = 'No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente.';
    const h = await montarCotizador(page, {
        extraHtml: ENTREGA,
        simular: () => (falla ? { ...SIMULACION, exitoso: false, opcionesPago: [], errores: [RECHAZO], configurar } : SIMULACION),
    });
    await page.getByRole('radio', { name: 'Envío' }).check();

    falla = true;
    configurar = { texto: 'Configurar el dólar de hoy', url: '/ConfiguracionMoneda?tab=hoy' };
    await page.getByLabel('Tipo de envío').selectOption('1');
    await expect(feedback(page)).toContainText(RECHAZO);
    await expect(feedback(page).getByRole('link', { name: 'Configurar el dólar de hoy' }))
        .toHaveAttribute('href', '/ConfiguracionMoneda?tab=hoy&returnUrl=%2Fcotizador');

    // Sin permiso el servidor no manda `configurar`: el aviso queda como siempre.
    configurar = null;
    await page.getByLabel('Tipo de envío').selectOption('');
    await expect(feedback(page)).toHaveText(RECHAZO);
    await expect(feedback(page).getByRole('link')).toHaveCount(0);
    expect(h.errores).toEqual([]);
});

// El dólar de hoy dejó de estar vigente entre el cálculo y el guardado (textos de CotizacionService y CotizacionApiController).
const CONFIGURAR_DOLAR = { texto: 'Configurar el dólar de hoy', url: '/ConfiguracionMoneda?tab=hoy' };
const HREF_CONFIGURAR_DOLAR = '/ConfiguracionMoneda?tab=hoy&returnUrl=%2Fcotizador';

test('B-9: el guardado rechazado por falta del dólar de hoy ofrece «Configurar el dólar de hoy»; sin permiso, el aviso de siempre', async ({ page }) => {
    const RECHAZO = 'No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente.';
    let configurar = CONFIGURAR_DOLAR;
    const h = await montarCotizador(page, { guardar: () => ({ status: 400, json: { error: RECHAZO, configurar } }) });
    const guardar = page.getByRole('button', { name: 'Guardar cotización' });

    await guardar.click();
    await expect(feedback(page)).toContainText(RECHAZO);
    await expect(feedback(page).getByRole('link', { name: 'Configurar el dólar de hoy' })).toHaveAttribute('href', HREF_CONFIGURAR_DOLAR);

    configurar = null;
    await guardar.click();
    await expect.poll(() => h.guardadas.length).toBe(2);
    await expect(feedback(page)).toHaveText(RECHAZO);
    await expect(feedback(page).getByRole('link')).toHaveCount(0);
    expect(h.errores).toEqual([]);
});

test('B-9: pasar a venta rechazado por falta del dólar de hoy ofrece «Configurar el dólar de hoy»; sin permiso, el aviso de siempre', async ({ page }) => {
    const RECHAZO = 'No hay una cotización del dólar vigente: el presupuesto en dólares no se puede convertir. Actualizá la cotización y volvé a intentar.';
    let configurar = CONFIGURAR_DOLAR;
    const h = await montarCotizador(page, { convertir: () => ({ status: 400, json: { errores: [RECHAZO], advertencias: [], configurar } }) });

    await completar(page).click();
    await expect(feedback(page)).toContainText(RECHAZO);
    await expect(feedback(page).getByRole('link', { name: 'Configurar el dólar de hoy' })).toHaveAttribute('href', HREF_CONFIGURAR_DOLAR);
    await expect(completar(page)).toBeEnabled();

    configurar = null;
    await completar(page).click();
    await expect.poll(() => h.convertidas.length).toBe(2);
    await expect(completar(page)).toBeEnabled();
    await expect(feedback(page)).toHaveText(RECHAZO);
    await expect(feedback(page).getByRole('link')).toHaveCount(0);
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- fechas sugeridas en hora comercial
// Facturar al confirmar: mínimo del modal real (_FacturaCamposEmision usa data-fecha="hoy"; el JS lee los campos por id).
const MODAL_FACTURAR = `<input type="checkbox" id="cotizacion-facturar">
<div id="modal-facturar-config" class="hidden"><input id="cotizacion-factura-fecha-emision" type="date" data-fecha="hoy"></div>`;

test.describe('con el navegador en UTC a las 22:30 de Argentina', () => {
    test.use({ timezoneId: 'UTC' });

    test('la fecha de emisión que propone «Facturar al confirmar» es el día comercial, no el de UTC', async ({ page }) => {
        // 15/12/2026 22:30 en Argentina = 16/12 01:30 UTC. Antes el JS pisaba el «hoy» comercial con toISOString() y proponía el 16/12.
        await page.clock.setFixedTime(new Date('2026-12-16T01:30:00Z'));
        const h = await montarCotizador(page, { aptitud: aptitud(VENTA_DISPONIBLE), extraHtml: MODAL_FACTURAR });
        await page.locator('#cotizacion-facturar').check();
        await expect.poll(() => h.guardadas.length).toBe(1);
        await expect(page.locator('#cotizacion-factura-fecha-emision')).toHaveValue('2026-12-15');
        expect(h.errores.filter((e) => !/preview/i.test(e))).toEqual([]);
    });
});
