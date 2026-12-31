// @ts-check
/**
 * Tablas a tarjetas según su lugar (P-37 del rediseño de Proveedores): en teléfono, siempre; en una pantalla más ancha,
 * solo si la tabla no entra en un lugar angosto (zoom de 200 %, tablet). Una tabla ancha de escritorio sigue siendo tabla.
 * CSS y JS reales; la tabla es sintética.
 *
 * Ejecutar:  npx playwright test -c playwright.js-harness.config.js erp-table-cards
 */
const { test, expect } = require('playwright/test');
const path = require('path');

const raiz = path.join(__dirname, '..');

const fila = '<tr><td>Proveedor con un nombre largo S.A.</td><td>20-12345678-9</td><td>Factura A-0001-00001234</td>'
    + '<td>31/12/2026</td><td>15/01/2027</td><td>$ 1.234.567,89</td><td>$ 1.234.567,89</td><td>Pendiente</td>'
    + '<td><button type="button">Pagar</button> <button type="button">Más</button></td></tr>';

function pagina(anchoLugar) {
    return `<!doctype html><html><body><main>
<div data-oc-scroll-region style="overflow-x:auto;width:${anchoLugar}px">
<table data-erp-cards style="border-collapse:collapse;white-space:nowrap">
<thead><tr><th>Proveedor</th><th>CUIT</th><th>Comprobante</th><th>Fecha</th><th>Vence</th><th>Total</th><th>Saldo</th><th>Estado</th><th>Acciones</th></tr></thead>
<tbody>${fila}${fila}</tbody></table></div></main></body></html>`;
}

async function cargar(page, anchoLugar) {
    await page.setContent(pagina(anchoLugar));
    await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css/erp-table-cards.css') });
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });
}

const tabla = (page) => page.locator('table[data-erp-cards]');

test('en teléfono la tabla es tarjetas y tiene sus roles de tabla', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 800 });
    await cargar(page, 360);
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
    await expect(tabla(page)).toHaveAttribute('role', 'table');
    await expect(page.locator('tbody td').first()).toHaveAttribute('data-label', 'Proveedor');
});

test('con zoom de 200 % (lugar angosto) la tabla que no entra pasa a tarjetas y sus botones quedan a la vista', async ({ page }) => {
    await page.setViewportSize({ width: 683, height: 384 });
    await cargar(page, 623);
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
    const lugar = page.locator('[data-oc-scroll-region]');
    const desborde = await lugar.evaluate((el) => el.scrollWidth - el.clientWidth);
    expect(desborde).toBeLessThanOrEqual(1);
    const boton = await page.getByRole('button', { name: 'Más' }).first().boundingBox();
    expect(boton && boton.x + boton.width).toBeLessThanOrEqual(623);
});

test('en escritorio una tabla ancha en un lugar amplio sigue siendo tabla, con su scroll horizontal', async ({ page }) => {
    await page.setViewportSize({ width: 1366, height: 768 });
    await cargar(page, 760);
    await expect(tabla(page)).not.toHaveAttribute('data-erp-tarjetas', '');
    await expect(tabla(page)).not.toHaveAttribute('role', 'table');
});

test('una tabla que entra en un lugar angosto sigue siendo tabla', async ({ page }) => {
    await page.setViewportSize({ width: 683, height: 384 });
    await page.setContent('<div data-oc-scroll-region style="width:600px"><table data-erp-cards><thead><tr><th>Nombre</th><th>Total</th></tr></thead>'
        + '<tbody><tr><td>Ana</td><td>$ 10</td></tr></tbody></table></div>');
    await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css/erp-table-cards.css') });
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });
    await expect(tabla(page)).not.toHaveAttribute('data-erp-tarjetas', '');
});

test('al agrandar el lugar vuelve a ser tabla, y al achicarlo otra vez tarjetas', async ({ page }) => {
    await page.setViewportSize({ width: 1366, height: 768 });
    await cargar(page, 623);
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
    await page.locator('[data-oc-scroll-region]').evaluate((el) => { el.style.width = '1200px'; });
    await expect(tabla(page)).not.toHaveAttribute('data-erp-tarjetas', '');
    await page.locator('[data-oc-scroll-region]').evaluate((el) => { el.style.width = '600px'; });
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
});

test('una tabla que llega después (búsqueda en vivo) se toma sola', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 800 });
    await page.setContent('<main id="m"></main>');
    await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css/erp-table-cards.css') });
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });
    await page.evaluate(() => {
        document.getElementById('m').innerHTML = '<div><table data-erp-cards><thead><tr><th>Nombre</th></tr></thead><tbody><tr><td>Ana</td></tr></tbody></table></div>';
    });
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
    await expect(page.locator('tbody td')).toHaveAttribute('data-label', 'Nombre');
});
