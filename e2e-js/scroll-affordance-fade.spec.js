// @ts-check
/**
 * Aviso de scroll horizontal: el fade derecho no puede quedar a la vista con el scroll al final.
 *
 * Chromium descuenta de clientWidth el canal de `scrollbar-gutter: stable` aun sin barra vertical, así que
 * `scrollWidth - clientWidth` es un final inalcanzable. Sin app ni base: CSS y JS reales en una página sintética.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js scroll-affordance-fade
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

// Barras como las ve el usuario: el headless las oculta por defecto y la barra vertical no ocuparía lugar.
test.use({ launchOptions: { ignoreDefaultArgs: ['--hide-scrollbars'] } });

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

const pagina = ({ css, pageId = 'p', rootStyle = '', regionStyle = '', alto = '40px' }) => `<!doctype html>
<html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="/${css}"></head><body style="margin:0">
<div id="${pageId}"><div id="root" data-oc-scroll style="${rootStyle}">
  <p data-oc-scroll-hint hidden>Deslizá la tabla.</p>
  <div data-oc-scroll-shell>
    <div data-oc-scroll-fade="left" hidden></div>
    <div data-oc-scroll-fade="right" hidden></div>
    <div data-oc-scroll-region class="table-scroll" tabindex="0" role="region" aria-label="Tabla" style="${regionStyle}">
      <div id="contenido" style="width:calc(100% + 150px);height:${alto}"></div>
    </div>
  </div>
</div></div>
<script src="/horizontal-scroll-affordance.js"></script>
<script>TheBury.initHorizontalScrollAffordance('#root');</script>
</body></html>`;

async function cargar(page, opciones) {
    await page.route(`${ORIGIN}/**`, async (route) => {
        const nombre = new URL(route.request().url()).pathname.slice(1);
        if (nombre.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot/css/${nombre}`) });
        if (nombre.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js/${nombre}`) });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: pagina(opciones) });
    });
    await page.goto(`${ORIGIN}/`);
}

const izquierdo = (page) => page.locator('[data-oc-scroll-fade="left"]');
const derecho = (page) => page.locator('[data-oc-scroll-fade="right"]');
const irA = (page, left) => page.locator('[data-oc-scroll-region]').evaluate((r, x) => r.scrollTo({ left: x, behavior: 'instant' }), left);

const VARIANTES = [
    ['CSS compartido (gutter stable)', { css: 'horizontal-scroll-affordance.css' }],
    ['gutter stable both-edges (OrdenCompra/Create)',
        { css: 'horizontal-scroll-affordance.css', rootStyle: '--oc-scrollbar-gutter: stable both-edges' }],
    ['CSS propio sin overflow-y (Venta/Index)', { css: 'ventas-index.css', pageId: 'venta-index-rework' }],
    ['con barra vertical real',
        { css: 'horizontal-scroll-affordance.css', regionStyle: 'max-height:100px;overflow-y:auto', alto: '300px' }],
];

for (const [nombre, opciones] of VARIANTES) {
    test(`fades según la posición: ${nombre}`, async ({ page }) => {
        await cargar(page, opciones);
        for (const width of [390, 768, 1024, 1440]) {
            await page.setViewportSize({ width, height: 800 });
            await irA(page, 0);
            await expect(derecho(page), `inicio ${width}`).toBeVisible();
            await expect(izquierdo(page), `inicio ${width}`).toBeHidden();
            await irA(page, 75);
            await expect(derecho(page), `medio ${width}`).toBeVisible();
            await expect(izquierdo(page), `medio ${width}`).toBeVisible();
            await irA(page, 100000);
            await expect(izquierdo(page), `final ${width}`).toBeVisible();
            await expect(derecho(page), `final ${width}`).toBeHidden();
        }
    });
}
