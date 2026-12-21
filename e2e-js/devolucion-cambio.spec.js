// @ts-check
/**
 * Completar un cambio por otro producto: Enter en el código busca y elige, nunca envía. Completar no se deshace.
 *
 * Sin app ni base: devolucion-cambio.js y shared-ui.js reales sobre un formulario con los mismos atributos que _CambioEntrega.cshtml.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js devolucion-cambio
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const PRODUCTOS = [
    { id: 1, nombre: 'Televisor 50', codigo: 'TV-5', stockActual: 4 },
    { id: 2, nombre: 'Televisor 55', codigo: 'TV-55', stockActual: 2 },
];

/** @param {import('playwright/test').Page} page */
async function montar(page, conBuscador = true) {
    const envios = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname, searchParams } = new URL(route.request().url());
        if (route.request().method() === 'POST') { envios.push(route.request().postData()); return route.fulfill({ body: 'enviado' }); }
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname === '/api/ventas/BuscarProductos') {
            const texto = (searchParams.get('term') || '').toLowerCase();
            return route.fulfill({ json: PRODUCTOS.filter((p) => `${p.nombre} ${p.codigo}`.toLowerCase().includes(texto)) });
        }
        const combo = conBuscador ? 'role="combobox" aria-expanded="false"' : '';
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>
<form method="post" action="/Devolucion/Completar"><div data-cambio-entrega><div data-cambio-renglon>
<label for="codigo">Qué producto se lleva</label><input id="codigo" name="seLleva[0].Codigo" required ${combo}>
${conBuscador ? '<div role="listbox" aria-label="Productos" hidden></div>' : ''}<p data-cambio-ayuda="Buscalo."></p>
<label for="cantidad">Cuántos se lleva</label><input id="cantidad" name="seLleva[0].Cantidad" type="number" min="1" value="1" required data-cambio-cantidad>
<div data-cambio-unidades></div></div><button type="button" data-cambio-agregar>Se lleva otro más</button></div><button type="submit">Completar devolución</button></form>
<script src="/js/shared-ui.js"></script><script src="/js/devolucion-cambio.js"></script></body></html>` });
    });
    await page.goto(`${ORIGIN}/`);
    return envios;
}

test('Enter antes de que aparezca la lista elige el producto de ese código y no envía', async ({ page }) => {
    const envios = await montar(page);
    await page.getByLabel('Qué producto se lleva').pressSequentially('tv-5');
    await page.keyboard.press('Enter');

    await expect(page.locator('[data-cambio-ayuda]')).toHaveText('Televisor 50 · Hay 4 en stock');
    await expect(page.getByLabel('Qué producto se lleva')).toHaveValue('TV-5');
    await expect(page.locator('[role="listbox"]')).toBeHidden();
    expect(envios).toHaveLength(0);
});

test('Enter con un texto que no es un código muestra la lista y no envía', async ({ page }) => {
    const envios = await montar(page);
    await page.getByLabel('Qué producto se lleva').pressSequentially('televisor');
    await page.keyboard.press('Enter');

    await expect(page.getByRole('option')).toHaveCount(2);
    expect(envios).toHaveLength(0);
    await page.getByRole('button', { name: 'Completar devolución' }).focus();
    await page.getByLabel('Qué producto se lleva').fill('TV-55');
    await page.getByRole('button', { name: 'Completar devolución' }).click();
    await expect.poll(() => envios.length).toBe(1);
});

test('sin buscador, Enter en el código pasa a la cantidad y no envía', async ({ page }) => {
    const envios = await montar(page, false);
    await page.getByLabel('Qué producto se lleva').fill('TV-5');
    await page.getByLabel('Qué producto se lleva').press('Enter');

    await expect(page.getByLabel('Cuántos se lleva')).toBeFocused();
    expect(envios).toHaveLength(0);
});
