// @ts-check
/**
 * Pestañas de módulo (modulo-tabs.js): al volver a una pestaña se restaura su búsqueda, también la que se hizo en vivo sin recargar
 * (erp-listado.js cambia la dirección con history.replaceState y avisa con «listado:resultados»). S-11 de Proveedores.
 * Script real en una página sintética servida con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js e2e-js/modulo-tabs-memoria
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const SCRIPT = fs.readFileSync(path.join(__dirname, '..', 'wwwroot', 'js', 'modulo-tabs.js'), 'utf8');

const pagina = (actual) => `<!doctype html><html lang="es"><body>
<nav data-modulo-tabs aria-label="Proveedores">
  <a href="/Proveedor" data-modulo-tab="proveedores"${actual === 'proveedores' ? ' aria-current="page"' : ''}>Proveedores</a>
  <a href="/OrdenCompra" data-modulo-tab="ordenes"${actual === 'ordenes' ? ' aria-current="page"' : ''}>Órdenes de compra</a>
</nav><script src="/modulo-tabs.js"></script></body></html>`;

async function montar(page) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/modulo-tabs.js') return route.fulfill({ contentType: 'text/javascript', body: SCRIPT });
        const actual = url.pathname.startsWith('/OrdenCompra') ? 'ordenes' : 'proveedores';
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: pagina(actual) });
    });
    return errores;
}

test('la búsqueda en vivo de una pestaña se conserva al volver a ella', async ({ page }) => {
    const errores = await montar(page);
    await page.goto(`${ORIGIN}/Proveedor`);

    // Lo que hace erp-listado.js después de una búsqueda en vivo.
    await page.evaluate(() => {
        history.replaceState(null, '', '/Proveedor?searchTerm=sur&estado=inactivos');
        document.dispatchEvent(new CustomEvent('listado:resultados'));
    });

    await page.getByRole('link', { name: 'Órdenes de compra' }).click();
    await expect(page).toHaveURL(`${ORIGIN}/OrdenCompra`);
    await expect(page.getByRole('link', { name: 'Proveedores' })).toHaveAttribute('href', '/Proveedor?searchTerm=sur&estado=inactivos');
    expect(errores).toEqual([]);
});

test('el parámetro de vuelta no se guarda con la búsqueda', async ({ page }) => {
    await montar(page);
    await page.goto(`${ORIGIN}/Proveedor`);
    await page.evaluate(() => {
        history.replaceState(null, '', '/Proveedor?searchTerm=sur&returnUrl=%2FOrdenCompra');
        document.dispatchEvent(new CustomEvent('listado:resultados'));
    });

    await page.getByRole('link', { name: 'Órdenes de compra' }).click();
    await expect(page.getByRole('link', { name: 'Proveedores' })).toHaveAttribute('href', '/Proveedor?searchTerm=sur');
});
