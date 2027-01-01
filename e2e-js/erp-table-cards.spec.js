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

test('una tabla que se ensancha después de iniciarse (anchos de columna, fuente) pasa a tarjetas si ya no entra', async ({ page }) => {
    await page.setViewportSize({ width: 683, height: 384 });
    await page.setContent('<div data-oc-scroll-region style="overflow-x:auto;width:600px"><table data-erp-cards style="white-space:nowrap">'
        + '<thead><tr><th>Nombre</th><th>Total</th></tr></thead><tbody><tr><td>Ana</td><td>$ 10</td></tr></tbody></table></div>');
    await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css/erp-table-cards.css') });
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });
    await expect(tabla(page)).not.toHaveAttribute('data-erp-tarjetas', '');
    // Como erp-tabla-columnas.js: el ancho de una columna llega después, sin cambiar el lugar ni agregar filas.
    await page.locator('th').first().evaluate((th) => { th.style.minWidth = '900px'; });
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

test('un listado con su tarjeta de teléfono usa esa misma tarjeta con zoom de 200 %, no la genérica', async ({ page }) => {
    await page.setViewportSize({ width: 683, height: 384 });
    await page.setContent(`<div class="erp-listado__region" style="width:600px;overflow-x:auto">
<table class="erp-tabla erp-listado__tabla" data-erp-cards style="white-space:nowrap">
<thead><tr><th data-col="numero">Comprobante</th><th data-col="cliente">Proveedor</th><th data-col="fecha">Emisión</th>
<th data-col="vence">Vencimiento</th><th data-col="importe">Total</th><th data-col="total">Saldo</th><th data-col="estado">Estado</th>
<th>Acciones</th></tr></thead>
<tbody><tr><td data-col="numero">A-3161-00000002</td><td data-col="cliente">Proveedor con un nombre largo S.A.</td>
<td data-col="fecha"><span class="erp-listado__solo-tarjeta">Emitido el </span>01/06/2027</td><td data-col="vence">01/07/2027</td>
<td data-col="importe">$ 2.420,00</td><td data-col="total"><span class="erp-listado__total">$ 2.420,00</span></td>
<td data-col="estado">Pendiente</td><td class="erp-listado__acciones"><button type="button">Pagar</button> <button type="button">Más</button></td></tr></tbody>
</table></div>`);
    for (const css of ['erp-table-cards.css', 'erp-listado.css']) await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css', css) });
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });
    await expect(tabla(page)).toHaveAttribute('data-erp-tarjetas', '');
    // La del listado: sin encabezado ni rótulos por dato, el estado arriba a la derecha y la fecha con su texto de tarjeta.
    await expect(page.locator('thead')).toBeHidden();
    const rotulo = await page.locator('td[data-col="cliente"]').evaluate((td) => getComputedStyle(td, '::before').display);
    expect(rotulo).toBe('none');
    const fila = await page.locator('tbody tr').evaluate((tr) => getComputedStyle(tr).display);
    expect(fila).toBe('grid');
    await expect(page.getByText('Emitido el')).toBeVisible();
    const numero = await page.locator('td[data-col="numero"]').boundingBox();
    const estado = await page.locator('td[data-col="estado"]').boundingBox();
    expect(Math.abs((numero?.y ?? 0) - (estado?.y ?? 99))).toBeLessThan(12);
});
