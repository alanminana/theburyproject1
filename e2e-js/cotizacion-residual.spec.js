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
    .replace(/hidden="@[^"]*"/g, '').replace(/min="@[^"]*"/, '');

const MOTIVO_SIN_LIMITE = 'No hay límite de crédito configurado para el puntaje del cliente.';
// Texto de CotizacionConversionService cuando la validación de venta da NoViable.
const RECHAZO_CONVERSION = 'Crédito personal no está disponible para este cliente en este momento: OPERACIÓN NO VIABLE: El cliente no cumple '
    + `los requisitos mínimos para crédito.. Requisitos pendientes: ${MOTIVO_SIN_LIMITE}. Elegí otro medio de pago o resolvé la situación `
    + 'crediticia del cliente antes de continuar.';
const R1_MENSAJE = 'La venta quedó creada pero requiere autorización antes de configurar el crédito. Continuá desde el wizard.';

const SIMULACION = {
    exitoso: true, subtotal: 100000, descuentoTotal: 0, totalBase: 100000, productos: [], errores: [], advertencias: [],
    opcionesPago: [
        { medioPago: 0, nombreMedioPago: 'Efectivo', estado: 'Disponible', disponible: true,
            planes: [{ plan: 'Contado', cantidadCuotas: 1, total: 100000, valorCuota: 100000, recargoPorcentaje: 0 }] },
        { medioPago: 5, nombreMedioPago: 'Crédito personal', estado: 'Disponible', disponible: true, planes: [
            { plan: '6 cuotas', cantidadCuotas: 6, total: 130000, valorCuota: 21666.67, recargoPorcentaje: 0, interesPorcentaje: 30 },
            { plan: '12 cuotas', cantidadCuotas: 12, total: 160000, valorCuota: 13333.33, recargoPorcentaje: 0, interesPorcentaje: 60 },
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
 * @param {{ aptitud?: object, convertir?: (n: number, id: number) => object, preflight?: (n: number) => object }} opciones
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
<div class="cotz-app" data-cotizacion-simulador data-puede-excepcion-documental="false" data-puede-confirmar-credito="true">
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
  <div id="cotizacion-acciones-pre">
    <button type="button" id="cotizacion-simular">Simular</button>
    <button type="button" id="cotizacion-continuar">Confirmar Mi Venta</button>
    <button type="button" id="cotizacion-continuar-wizard">Continuar con wizard</button>
    <button type="button" id="cotizacion-guardar">Guardar cotización</button>
  </div>
  <div id="cotizacion-acciones-post" class="hidden"><button type="button" id="cotizacion-pasar-venta">Pasar a venta</button></div>
  ${MODAL_CREDITO}
  ${opciones.extraHtml ?? ''}
</div>
<script src="/js/fecha-defaults.js"></script><script src="/js/input-rules.js"></script><script src="/js/cotizacion-simulador-ui.js"></script><script src="/js/cotizacion-simulador.js"></script></body></html>`;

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
        if (pathname === '/api/cotizacion/simular') return route.fulfill({ json: SIMULACION });
        if (pathname === '/api/cotizacion/aptitud-credito') return route.fulfill({ json: opciones.aptitud ?? aptitud(VENTA_DISPONIBLE) });
        if (pathname === '/api/cotizacion/guardar') {
            guardadas.push(req.postDataJSON());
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
    await page.locator('#cotizacion-clientes-dropdown button', { hasText: 'Ana Martinez' }).click();
    await page.fill('#cotizacion-producto-buscar', 'Heladera');
    await page.locator('.cotz-producto-opcion', { hasText: 'Heladera' }).click();
    await expect(filaCredito(page)).toBeVisible();
    await expect(page.locator('#cotizacion-aptitud-credito')).toBeVisible();
    await expect(page.locator('#cotizacion-aptitud-credito')).not.toContainText('Evaluando');
    await expect(page.locator('#cotizacion-continuar-wizard')).toBeEnabled();
    return { errores, guardadas, convertidas, preflights, canceladas };
}

const filaCredito = (page) => page.locator('#cotizacion-resultados-tbody tr.parent', { hasText: 'Crédito personal' });
const planesCredito = (page) => page.locator('#cotizacion-resultados-tbody tr.detail[data-g="g5"]');
const feedback = (page) => page.locator('#cotizacion-feedback');

/** «Siguiente: Cliente» de Venta/Create: el wizard despacha el evento y el cotizador lo toma (lo cancela). */
async function siguiente(page, h, convertidasEsperadas) {
    const tomado = await page.evaluate(() => !document.querySelector('[data-cotizacion-simulador]')
        ?.dispatchEvent(new CustomEvent('cotizador:continuar-wizard', { cancelable: true })));
    expect(tomado).toBe(true);
    await expect.poll(() => h.convertidas.length).toBe(convertidasEsperadas);
    // El botón queda deshabilitado durante todo el intento: habilitado otra vez = el intento terminó.
    await expect(page.locator('#cotizacion-continuar-wizard')).toBeEnabled();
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

test('punto 3: «Siguiente» falla dos veces sin cambios → una sola cotización nueva, reintentada', async ({ page }) => {
    const h = await montarCotizador(page);
    await siguiente(page, h, 1);
    await siguiente(page, h, 2);

    expect(h.guardadas).toHaveLength(1);
    expect(h.convertidas).toEqual([101, 101]);
    expect(h.canceladas).toEqual([]);
    expect(h.errores).toEqual([]);
});

test('punto 3 / R-D2: con un cambio entre intentos se guarda otra que reemplaza a la anterior en el mismo guardado, sin pedir cancelarla', async ({ page }) => {
    const h = await montarCotizador(page);
    await siguiente(page, h, 1);
    await page.fill('#cotizacion-observaciones', 'Entregar por la tarde');
    await siguiente(page, h, 2);
    // Un tercer intento sin más cambios reutiliza la nueva.
    await siguiente(page, h, 3);

    expect(h.guardadas).toHaveLength(2);
    expect(h.guardadas[0].reemplazaCotizacionId).toBeUndefined();
    expect(h.guardadas[1].observaciones).toBe('Entregar por la tarde');
    expect(h.guardadas[1].reemplazaCotizacionId).toBe(101);
    expect(h.convertidas).toEqual([101, 102, 102]);
    // Ya no se llama a /cancelar (exige cotizaciones.cancel, que el Vendedor no tiene).
    expect(h.canceladas).toEqual([]);
    expect(h.errores).toEqual([]);
});

test('punto 3: «Confirmar Mi Venta» bloqueada dos veces sin cambios → una sola cotización', async ({ page }) => {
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

// ---------------------------------------------------------------- R1

test('R1: venta creada pendiente de autorización → se indica el wizard y «Generar» otra vez no crea otra venta', async ({ page }) => {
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
    const wizard = page.locator('#cotizacion-credito-ver-contrato');
    await generar.click();
    await expect(error).toHaveText(R1_MENSAJE);
    await expect(wizard).toBeVisible();
    await expect(wizard).toHaveAttribute('href', '/Venta/Edit/501');
    await expect(wizard).toContainText('Abrir en el wizard');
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
    await expect(wizard).toHaveAttribute('href', '/Venta/Edit/501');
    expect(h.errores).toEqual([]);
});

// ---------------------------------------------------------------- punto 2

test('punto 2: cliente «Apto» cuya venta se rechaza por falta de límite → Crédito personal No apto, con el motivo del servidor', async ({ page }) => {
    const h = await montarCotizador(page, { aptitud: aptitud(VENTA_SIN_LIMITE) });

    await expect(filaCredito(page)).toContainText('No apto');
    await expect(filaCredito(page)).not.toContainText('Disponible');
    await expect(filaCredito(page)).toContainText(MOTIVO_SIN_LIMITE);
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
    await planesCredito(page).first().locator('td').first().click();
    await expect(page.locator('#plan-elegibilidad')).toContainText('No apto para crédito');
    await expect(page.locator('#plan-elegibilidad')).toContainText(MOTIVO_SIN_LIMITE);
    await expect(page.locator('[data-cotizacion-elegir-drawer]')).toBeDisabled();

    // Los demás medios siguen disponibles.
    await expect(page.locator('#cotizacion-continuar')).toBeEnabled();
    await capturar(page, 'p2-harness-sin-limite');
    expect(h.errores).toEqual([]);
});

test('punto 2: con límite (venta viable) Crédito personal sigue Disponible y elegible', async ({ page }) => {
    const h = await montarCotizador(page, { aptitud: aptitud(VENTA_DISPONIBLE) });

    await expect(filaCredito(page)).toContainText('Disponible');
    await expect(planesCredito(page).getByRole('button', { name: 'Elegir' })).toHaveCount(2);
    await expect(page.locator('#cotizacion-aptitud-credito')).toContainText('Apto');
    await expect(page.locator('#cotizacion-aptitud-credito')).not.toContainText('No apto');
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
