// @ts-check
/**
 * Búsqueda en vivo de los listados (erp-listado.js): Ventas, Cotizaciones y Devoluciones. Script real en una página sintética servida
 * con page.route; el marcado del servidor lo cubren las pruebas HTTP de cada pantalla.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js e2e-js/erp-listado
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const SCRIPT = fs.readFileSync(path.join(__dirname, '..', 'wwwroot', 'js', 'erp-listado.js'), 'utf8');

const pantalla = (texto, region) => `<!doctype html><html lang="es"><body>
<form action="/Lista" method="get" data-listado="resultados">
  <input type="hidden" name="vista" value="PorVencer"><input type="hidden" name="orden" value="">
  <label for="b">Buscar</label><input id="b" type="search" name="busqueda"><button type="submit">Buscar</button>
</form>${region ? `<div id="resultados">${texto}</div>` : `<p>${texto}</p>`}<script src="/listado.js"></script></body></html>`;

/** responder(busqueda, parcial) → { html, espera } para cada búsqueda en vivo. */
async function montar(page, responder) {
    const pedidos = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/listado.js') return route.fulfill({ contentType: 'text/javascript', body: SCRIPT });
        if (!url.searchParams.has('busqueda')) return route.fulfill({ contentType: 'text/html; charset=utf-8', body: pantalla('Inicial', true) });
        pedidos.push(url.search);
        const { html, espera } = responder(url.searchParams.get('busqueda'), url.searchParams.has('parcial'));
        await espera;
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html }).catch(() => {});
    });
    await page.goto(`${ORIGIN}/Lista`);
    await page.evaluate(() => {
        const w = /** @type {any} */ (window);
        w.avisos = 0;
        document.addEventListener('listado:resultados', () => { w.avisos++; });
    });
    return { pedidos, errores };
}

test('al escribir reemplaza solo la región, conserva foco y texto, y la dirección queda para compartir', async ({ page }) => {
    // La pantalla puede responder solo la región o entera: acá, entera.
    const { pedidos, errores } = await montar(page, (b) => ({ html: pantalla(`Encontrado ${b}`, true) }));
    await page.locator('#b').pressSequentially('luna', { delay: 30 });
    await expect(page.locator('#resultados')).toHaveText('Encontrado luna');
    await expect(page.locator('#resultados')).toHaveCount(1);
    await expect(page.locator('#b')).toBeFocused();
    await expect(page.locator('#b')).toHaveValue('luna');
    expect(pedidos).toEqual(['?vista=PorVencer&busqueda=luna&parcial=true']); // una sola búsqueda y sin campos vacíos
    expect(page.url()).toBe(`${ORIGIN}/Lista?vista=PorVencer&busqueda=luna`);
    expect(await page.evaluate(() => /** @type {any} */ (window).avisos)).toBe(1);
    expect(errores).toEqual([]);
});

test('una respuesta vieja no pisa la búsqueda nueva', async ({ page }) => {
    let soltar = () => {};
    const lenta = new Promise((r) => { soltar = () => r(undefined); });
    const { pedidos, errores } = await montar(page, (b) => ({ html: pantalla(`Encontrado ${b}`, true), espera: b === 'lu' ? lenta : undefined }));
    await page.locator('#b').fill('lu');
    await expect.poll(() => pedidos.length).toBe(1);
    await page.locator('#b').fill('luna');
    await expect(page.locator('#resultados')).toHaveText('Encontrado luna');
    soltar();
    await page.waitForTimeout(150);
    await expect(page.locator('#resultados')).toHaveText('Encontrado luna');
    expect(errores).toEqual([]);
});

test('si la respuesta no trae la región (sesión vencida), navega de verdad', async ({ page }) => {
    const { errores } = await montar(page, (_, parcial) => ({ html: parcial ? pantalla('Iniciar sesión', false) : pantalla('Página completa', true) }));
    await page.locator('#b').fill('luna');
    await expect(page.locator('#resultados')).toHaveText('Página completa');
    expect(page.url()).toContain('busqueda=luna');
    expect(errores).toEqual([]);
});

// El conteo de la región llegaba dentro de lo que se reemplaza: una región viva nueva, ya con texto, no siempre se lee (P-48).
test('el conteo lo anuncia una región de estado que no se reemplaza, sin el texto de los enlaces', async ({ page }) => {
    const conteo = (b) => `<p role="status"><span>${b.length} proveedores: «${b}»</span> <a href="/Lista">Quitar la búsqueda</a></p>`;
    const { errores } = await montar(page, (b) => ({ html: pantalla(conteo(b), true) }));
    const anuncio = page.locator('form [data-listado-anuncio]');
    await expect(anuncio).toHaveAttribute('role', 'status');
    await expect(anuncio).toHaveText('');
    await page.locator('#b').pressSequentially('luna', { delay: 30 });
    await expect(anuncio).toHaveText('4 proveedores: «luna»');
    // Dentro de la región el conteo sigue a la vista, sin ser otra región viva.
    await expect(page.locator('#resultados [data-listado-conteo]')).toContainText('4 proveedores');
    await expect(page.locator('#resultados [role="status"]')).toHaveCount(0);
    await expect(page.getByRole('status')).toHaveCount(1);
    expect(errores).toEqual([]);
});
