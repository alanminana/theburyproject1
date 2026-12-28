// @ts-check
/**
 * P0-4 y P0-6 (auditoría frontend 2026-12-18), con los JS reales en una página sintética:
 *   - P0-4: el aviso del evento 'catalogo:toast' lo muestra shared-ui.js (cargado en todo el layout), no solo
 *     Catálogo. ticket-panel.js (también global) lo usa para sus errores, que antes no se veían en /Ticket.
 *     Los avisos se apilan en una región fija (#avisos-flotantes): el éxito y la advertencia de un guardado bajo el
 *     costo llegan seguidos y, con una posición fija cada uno, se superponían.
 *   - P0-6: el panel de filtros colapsable de module-index.js mantiene aria-expanded igual al estado visible.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js avisos-y-filtros-compartidos
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const JS_DIR = path.join(__dirname, '..', 'wwwroot', 'js');
const CSS_DIR = path.join(__dirname, '..', 'wwwroot', 'css');

/** @param {import('playwright/test').Page} page @param {string} body @param {string[]} scripts */
async function preparar(page, body, scripts) {
    const tags = scripts.map(s => `<script src="${ORIGIN}/${s}"></script>`).join('\n');
    await page.route(ORIGIN + '/**', route => {
        const p = new URL(route.request().url()).pathname;
        if (p === '/') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html><head><meta charset="utf-8"><link rel="stylesheet" href="${ORIGIN}/css/tailwind.css"></head><body>${body}${tags}</body></html>` });
        if (p.startsWith('/css/')) return route.fulfill({ contentType: 'text/css; charset=utf-8', body: fs.readFileSync(path.join(CSS_DIR, p.slice(5)), 'utf8') });
        return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: fs.readFileSync(path.join(JS_DIR, p.slice(1)), 'utf8') });
    });
    await page.goto(ORIGIN + '/');
}

const avisar = (page, detail) => page.evaluate(d => document.dispatchEvent(new CustomEvent('catalogo:toast', { detail: d })), detail);

test.describe('P0-4: avisos del evento catalogo:toast fuera de Catálogo', () => {
    test('shared-ui.js solo (sin catalogo-index.js) muestra el error como alerta', async ({ page }) => {
        await preparar(page, '<main>Incidentes</main>', ['shared-ui.js']);
        await avisar(page, { message: 'Error al cambiar estado.', type: 'error' });
        const aviso = page.locator('.toast-msg');
        await expect(aviso).toHaveCount(1);
        await expect(aviso).toHaveClass(/alert-erp-error/);
        await expect(aviso).toHaveAttribute('role', 'alert');
        await expect(aviso).toContainText('Error al cambiar estado.');
    });

    test('el éxito usa role=status y un tipo desconocido cae en éxito', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js']);
        await avisar(page, { message: 'Guardado', type: 'otro' });
        await expect(page.locator('.toast-msg')).toHaveAttribute('role', 'status');
        await expect(page.locator('.toast-msg')).toHaveClass(/alert-erp-success/);
    });

    test('el mensaje se muestra como texto, nunca como HTML', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js']);
        await avisar(page, { message: '<img src=x id="inyectado">', type: 'error' });
        await expect(page.locator('.toast-msg')).toContainText('<img src=x id="inyectado">');
        await expect(page.locator('#inyectado')).toHaveCount(0);
    });

    test('cargar shared-ui.js dos veces no duplica el aviso', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js', 'shared-ui.js']);
        await avisar(page, { message: 'Una vez', type: 'warning' });
        await expect(page.locator('.toast-msg')).toHaveCount(1);
    });

    test('catalogo-index.js ya no registra su propio aviso (un solo listener en Catálogo)', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js', 'catalogo-index.js']);
        await avisar(page, { message: 'Producto actualizado', type: 'success' });
        await expect(page.locator('.toast-msg')).toHaveCount(1);
    });

    test('dos avisos seguidos se apilan en la región sin superponerse', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js']);
        await avisar(page, { message: 'Producto actualizado exitosamente', type: 'success' });
        await avisar(page, { message: 'El precio de venta quedó por debajo del costo: se vende con pérdida.', type: 'warning' });
        const avisos = page.locator('#avisos-flotantes > .toast-msg');
        await expect(avisos).toHaveCount(2);
        const [a, b] = await avisos.evaluateAll(els => els.map(el => el.getBoundingClientRect().toJSON()));
        expect(a.bottom <= b.top || b.bottom <= a.top).toBe(true);
        const r = await page.locator('#avisos-flotantes').evaluate(el => ({ pos: getComputedStyle(el).position, right: innerWidth - el.getBoundingClientRect().right }));
        expect(r).toEqual({ pos: 'fixed', right: 16 });
    });

    test('la región sobrevive al cierre automático y el aviso siguiente se vuelve a ver', async ({ page }) => {
        await preparar(page, '', ['shared-ui.js']);
        await page.clock.install();
        await avisar(page, { message: 'Primero', type: 'success' });
        await page.clock.runFor(6000);
        await expect(page.locator('.toast-msg')).toHaveCount(0);
        await expect(page.locator('#avisos-flotantes')).toHaveCount(1);
        await avisar(page, { message: 'Segundo', type: 'error' });
        await expect(page.locator('#avisos-flotantes > .toast-msg')).toHaveText(/Segundo/);
    });

    // A-2 (rediseño de Inventario, 2026-12-27): el error y la advertencia no se cierran solos; el éxito y el aviso del
    // servidor que es de éxito, sí. «Cerrar» quita el aviso. Vale para los avisos del evento y para los de la página.
    test('el error y la advertencia quedan hasta cerrarlos; el éxito se cierra solo', async ({ page }) => {
        await preparar(page,
            '<div id="toast-error" class="alert-erp alert-erp-error" role="alert">No se pudo guardar.</div>'
            + '<div id="toast-success" class="toast-msg alert-erp alert-erp-success" role="status">Guardado.</div>',
            ['shared-ui.js']);
        await page.clock.install();
        await page.evaluate(() => window.TheBury.autoDismissToasts(4000));
        await avisar(page, { message: 'Precio por debajo del costo', type: 'warning' });
        await page.clock.runFor(10000);
        await expect(page.locator('#toast-success')).toHaveCount(0);
        await expect(page.locator('#toast-error')).toBeVisible();
        const advertencia = page.locator('#avisos-flotantes > .toast-msg');
        await expect(advertencia).toHaveText(/Precio por debajo del costo/);
        await expect(page.locator('#avisos-flotantes')).toHaveAttribute('aria-label', 'Avisos');

        await page.locator('#toast-error').getByRole('button', { name: 'Cerrar aviso' }).click();
        await expect(page.locator('#toast-error')).toHaveCount(0);
        await advertencia.getByRole('button', { name: 'Cerrar aviso' }).click();
        await expect(page.locator('#avisos-flotantes > .toast-msg')).toHaveCount(0);
    });

    test('ticket-panel.js emite sus errores por el evento compartido', async () => {
        const src = fs.readFileSync(path.join(JS_DIR, 'ticket-panel.js'), 'utf8');
        expect(src).toMatch(/new CustomEvent\('catalogo:toast'/);
    });
});

const FILTROS = (expandido, conAria) => `
<button type="button" id="btn-toggle-filtros" data-expanded="${expandido}" ${conAria ? `aria-expanded="${expandido}"` : ''} aria-controls="filtros-body">Filtros</button>
<div id="filtros-body" data-hidden="${expandido === 'true' ? 'false' : 'true'}"><input name="q"></div>`;

test.describe('P0-6: aria-expanded del panel de filtros colapsable', () => {
    test('se sincroniza en cada clic con el estado visible', async ({ page }) => {
        await preparar(page, FILTROS('false', true), ['module-index.js']);
        const btn = page.locator('#btn-toggle-filtros');
        const body = page.locator('#filtros-body');
        await expect(btn).toHaveAttribute('aria-expanded', 'false');

        await btn.click();
        await expect(btn).toHaveAttribute('data-expanded', 'true');
        await expect(btn).toHaveAttribute('aria-expanded', 'true');
        await expect(body).toHaveAttribute('data-hidden', 'false');

        await btn.click();
        await expect(btn).toHaveAttribute('aria-expanded', 'false');
        await expect(body).toHaveAttribute('data-hidden', 'true');
    });

    test('sin aria-expanded en el marcado (Caja/Historial) lo inicializa desde data-expanded', async ({ page }) => {
        await preparar(page, FILTROS('true', false), ['module-index.js']);
        await expect(page.locator('#btn-toggle-filtros')).toHaveAttribute('aria-expanded', 'true');
        await page.locator('#btn-toggle-filtros').click();
        await expect(page.locator('#btn-toggle-filtros')).toHaveAttribute('aria-expanded', 'false');
    });
});
