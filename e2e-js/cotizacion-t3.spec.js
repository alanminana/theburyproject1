// @ts-check
/**
 * Cotización · Detalles — contratos de interacción del diálogo de conversión y de la cancelación.
 *
 * Sin app ni base: markup real de Detalles_tw.cshtml (el <dialog> y el formulario de cancelación) más el JS real, en una
 * página sintética con CSP estricta; las respuestas y los envíos se controlan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js cotizacion-t3
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');

const VISTA = leer('Views/Cotizacion/Detalles_tw.cshtml');
const DIALOGO = /<dialog id="cotizacion-conversion-modal"[\s\S]*?<\/dialog>/.exec(VISTA)?.[0] ?? '';
const CANCELACION = /<details>[\s\S]*?<\/details>/.exec(VISTA)?.[0].replace('@Html.AntiForgeryToken()', '') ?? '';
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const PREVIEW = {
    convertible: true, errores: [], advertencias: [], clienteFaltante: false, totalCotizado: 1500.5,
    detalles: [{ nombreProducto: 'Producto A', cantidad: 1, precioCambio: true, productoActivo: true, precioCotizado: 1500.5, precioActual: 1600, diferenciaUnitaria: 99.5, diferenciaTotal: 99.5 }],
};

/** Puerta para retener una respuesta hasta que el test la libere. */
function puerta() {
    let abrir;
    const esperar = new Promise((resolve) => { abrir = resolve; });
    return { esperar, abrir };
}

async function montar(page, opciones = {}) {
    const envios = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });

    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/cotizacion-pantallas.css"></head><body>
<section data-cotizacion-conversion data-preview-url="/api/preview" data-convertir-url="/api/convertir" data-clientes-url="/api/clientes">
  <button id="cotizacion-btn-convertir" type="button">Convertir a Venta</button>
</section>
<section id="cotizacion-cancelar-panel" data-cancelar-url="/api/cancelar">${CANCELACION}</section>
${DIALOGO}${PARTIAL}
<script src="/js/csp-actions.js"></script><script src="/js/shared-ui.js"></script>
<script src="/js/cotizacion-conversion.js"></script><script src="/js/cotizacion-cancelar.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname === '/api/clientes') return route.fulfill({ json: [{ id: 7, display: 'Gómez, María' }] });
        envios.push(url.pathname);
        const responder = opciones[url.pathname];
        if (responder) return route.fulfill(await responder(envios.filter((x) => x === url.pathname).length));
        return route.fulfill({ json: PREVIEW });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores, contar: (ruta) => envios.filter((x) => x === ruta).length };
}

const dialogo = (page) => page.locator('#cotizacion-conversion-modal');
const abrir = (page) => page.locator('#cotizacion-btn-convertir');
const confirmar = (page) => page.locator('#cotizacion-btn-confirmar-conversion');
const contenido = (page) => page.locator('#cotizacion-conversion-contenido');

test('el markup real se extrae completo de la vista', () => {
    expect(DIALOGO).toContain('cotizacion-btn-confirmar-conversion');
    expect(CANCELACION).toContain('cotizacion-cancelar-form');
});

test('diálogo modal: foco dentro, Esc cierra y devuelve el foco al disparador', async ({ page }) => {
    const { errores } = await montar(page);
    await expect(dialogo(page)).toBeHidden();
    await abrir(page).focus();
    await page.keyboard.press('Enter');
    await expect(contenido(page)).toBeVisible();
    expect(await dialogo(page).evaluate((d) => d.matches(':modal') && d.contains(document.activeElement))).toBe(true);
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await expect(abrir(page)).toBeFocused();
    expect(errores).toEqual([]);
});

test('conversión lenta: un solo POST y no se puede cerrar ni reenviar mientras está en vuelo', async ({ page }) => {
    const respuesta = puerta();
    const { contar, errores } = await montar(page, {
        '/api/convertir': async () => { await respuesta.esperar; return { status: 400, json: { errores: ['Sin stock'] } }; },
    });
    await abrir(page).click();
    await confirmar(page).dblclick();
    await expect(page.locator('#cotizacion-modal-cerrar')).toBeDisabled();
    await expect(page.locator('#cotizacion-modal-cancelar')).toBeDisabled();
    await page.keyboard.press('Escape');
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeVisible();
    respuesta.abrir();
    await expect(page.locator('#cotizacion-conversion-errores')).toContainText('Sin stock');
    await expect(confirmar(page)).toBeEnabled();
    await expect(page.locator('#cotizacion-modal-cancelar')).toBeEnabled();
    expect(contar('/api/convertir')).toBe(1);
    expect(errores).toEqual([]);
});

test('cerrar durante el cálculo: la respuesta vieja no rellena el diálogo reabierto', async ({ page }) => {
    const primera = puerta();
    const segunda = puerta();
    const { contar } = await montar(page, {
        '/api/preview': async (n) => {
            await (n === 1 ? primera : segunda).esperar;
            return { json: { ...PREVIEW, totalCotizado: n === 1 ? 111 : 222 } };
        },
    });
    await abrir(page).click();
    await page.keyboard.press('Escape');
    await abrir(page).click();
    primera.abrir();
    await page.waitForTimeout(150);
    await expect(contenido(page)).toBeHidden();
    segunda.abrir();
    await expect(page.locator('#cotizacion-total-cotizado')).toContainText('222');
    expect(contar('/api/preview')).toBe(2);
});

test('cliente faltante: opciones por teclado y Esc cierra solo la lista', async ({ page }) => {
    await montar(page, { '/api/preview': async () => ({ json: { ...PREVIEW, clienteFaltante: true } }) });
    await abrir(page).click();
    await expect(confirmar(page)).toBeDisabled();
    const buscar = page.locator('#cotizacion-override-cliente-buscar');
    const opcion = page.locator('#cotizacion-override-clientes-dropdown button');
    await buscar.fill('gom');
    await expect(opcion).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(opcion).toBeHidden();
    await expect(dialogo(page)).toBeVisible();
    await buscar.fill('gome');
    await expect(opcion).toBeVisible();
    await opcion.focus();
    await page.keyboard.press('Enter');
    await expect(confirmar(page)).toBeEnabled();
});

test('falla del preview: se informa y queda la salida por Cancelar, sin poder confirmar', async ({ page }) => {
    await montar(page, { '/api/preview': async () => ({ status: 500, json: {} }) });
    await abrir(page).click();
    await expect(page.locator('#cotizacion-conversion-error-general')).toContainText('No se pudo obtener el preview');
    await expect(confirmar(page)).toBeDisabled();
    await page.locator('#cotizacion-modal-cancelar').click();
    await expect(dialogo(page)).toBeHidden();
});

test('cancelar cotización: motivo vacío marcado; con respuesta demorada un solo POST', async ({ page }) => {
    const respuesta = puerta();
    const { contar } = await montar(page, {
        '/api/cancelar': async () => { await respuesta.esperar; return { status: 400, json: { error: 'no se puede' } }; },
    });
    await page.locator('#cotizacion-cancelar-panel summary').click();
    const motivo = page.locator('#cotizacion-cancelar-motivo');
    const boton = page.locator('#cotizacion-cancelar-btn');
    await boton.click();
    await expect(motivo).toHaveAttribute('aria-invalid', 'true');
    await motivo.fill('desistió');
    await boton.click();
    await page.locator('#confirmModalAction').click();
    await expect(boton).toBeDisabled();
    await motivo.press('Enter');
    await expect(page.locator('#confirmModal')).toBeHidden();
    respuesta.abrir();
    await expect(page.locator('#cotizacion-cancelar-error')).toHaveText('no se puede');
    await expect(boton).toBeEnabled();
    expect(contar('/api/cancelar')).toBe(1);
});
