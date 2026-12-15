// @ts-check
/**
 * Mercado Libre, borrador: las miniaturas no se rehacen mientras se escribe. Antes cada tecla en «URLs de imágenes» borraba y volvía a crear
 * todas las <img>: se volvían a pedir las fotos ya cargadas y, además, una dirección a medio escribir por tecla.
 *
 * Sin app ni base: JS real en una página sintética; los pedidos de imagen se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js mercadolibre-borrador
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const GIF = Buffer.from('R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw==', 'base64');
const A = `${ORIGIN}/uploads/a.gif`, B = `${ORIGIN}/uploads/b.gif`;

async function montar(page) {
    const fotos = [];
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head><body>
<div id="ml-imagenes" data-url-subir="/subir" data-borrador-id="1"><div data-ml-img-preview hidden></div>
<textarea data-ml-img-input aria-label="URLs de imágenes" rows="4">${A}\n${B}</textarea>
<p data-ml-img-note hidden><span data-ml-img-note-text></span></p></div><button type="button">Otro campo</button>
<script src="/mercadolibre1-module.js"></script><script src="/mercadolibre-borrador.js"></script></body></html>`;
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${pathname}`) });
        if (pathname === '/pagina') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; img-src 'self' data: blob:" },
            });
        }
        fotos.push(pathname);
        // Como las fotos subidas tras un proxy que no guarda en caché: cada <img> nueva es un pedido nuevo.
        return route.fulfill({ contentType: 'image/gif', body: GIF, headers: { 'cache-control': 'no-store' } });
    });
    await page.goto(`${ORIGIN}/pagina`);
    await expect.poll(() => fotos.length).toBe(2);
    await page.evaluate(() => {
        const w = /** @type {any} */ (window);
        w.creadas = 0;
        new MutationObserver((cambios) => cambios.forEach((c) => c.addedNodes.forEach((n) => { if (n instanceof Element && n.querySelector('img')) w.creadas++; })))
            .observe(/** @type {Element} */ (document.querySelector('[data-ml-img-preview]')), { childList: true });
    });
    return { fotos, caja: page.getByLabel('URLs de imágenes'), miniaturas: page.locator('.ml-img-thumb'), creadas: () => page.evaluate(() => /** @type {any} */ (window).creadas) };
}

test('escribir una URL no vuelve a pedir las fotos cargadas ni pide una dirección por tecla', async ({ page }) => {
    const { fotos, caja, miniaturas, creadas } = await montar(page);

    await caja.press('Control+End');
    await caja.pressSequentially(`\n${ORIGIN}/uploads/nueva.gif`, { delay: 30 });
    await expect(miniaturas).toHaveCount(3);

    expect(await creadas()).toBe(1);
    expect(fotos).toEqual(['/uploads/a.gif', '/uploads/b.gif', '/uploads/nueva.gif']);
});

test('al salir del campo se actualiza en el acto: aviso de URL inválida y foto quitada, sin tocar la que queda', async ({ page }) => {
    const { fotos, caja, miniaturas, creadas } = await montar(page);

    await caja.fill(`${B}\nno-es-una-url`);
    await page.getByRole('button', { name: 'Otro campo' }).focus();
    await expect(page.getByText('1 URL inválida(s)')).toBeVisible({ timeout: 200 });
    await expect(miniaturas).toHaveCount(1);
    await expect(miniaturas).toHaveAttribute('title', B);
    expect(await creadas()).toBe(0);
    expect(fotos).toEqual(['/uploads/a.gif', '/uploads/b.gif']);
});

test('quitar, reordenar y una foto bloqueada por la CSP: las miniaturas siguen el orden de las URL', async ({ page }) => {
    const { fotos, caja, miniaturas, creadas } = await montar(page);
    const externa = 'https://otro-cdn.example/D_NQ_NP_1.jpg'; // un origen que la CSP no admite
    const titulos = () => miniaturas.evaluateAll((l) => l.map((m) => /** @type {HTMLElement} */ (m).title));

    await caja.fill(`${externa}\n${B}\n${A}`);
    await expect.poll(titulos).toEqual([externa, B, A]);
    await expect(miniaturas.first()).toHaveText(/Sin vista previa/);
    expect(await page.locator('.ml-img-thumb img:visible').count()).toBe(2);

    await miniaturas.nth(1).getByRole('button', { name: 'Quitar imagen' }).click();
    await expect(caja).toHaveValue(`${externa}\n${A}`);
    expect(await titulos()).toEqual([externa, A]);
    // La bloqueada conserva su aviso: no se la vuelve a intentar.
    await expect(miniaturas.first()).toHaveText(/Sin vista previa/);
    expect(fotos).toEqual(['/uploads/a.gif', '/uploads/b.gif']);
    expect(await creadas()).toBeLessThanOrEqual(3);
});
