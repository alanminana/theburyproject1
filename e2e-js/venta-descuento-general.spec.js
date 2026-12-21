// @ts-check
/**
 * Descuento sobre el total al completar o editar una venta (wwwroot/js/venta-create.js).
 *
 * Defecto: la pantalla recalculaba los totales enviando descuento 0 y copiaba el resultado en el campo del formulario, así que editar
 * cualquier cosa y guardar borraba el descuento de la venta. El campo solo lo cambia la persona.
 *
 * No necesita app, base ni Docker: carga el JS real en una página sintética y controla /api con page.route.
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js venta-descuento-general
 */
const { test, expect } = require('playwright/test');
const path = require('path');

const ORIGIN = 'http://harness.test';
const js = (/** @type {string} */ nombre) => path.join(__dirname, '..', 'wwwroot', 'js', nombre);

/**
 * Venta de 2 × $ 1.000 con el descuento general guardado. El «servidor» recorta el descuento a los productos, como el real.
 * @param {import('playwright/test').Page} page
 * @param {{ conPermiso: boolean }} opciones
 */
async function abrirVenta(page, { conPermiso }) {
    /** @type {any[]} */
    const pedidos = [];
    const campo = conPermiso
        ? '<label for="txt-descuento-general">Descuento sobre el total ($)</label><input id="txt-descuento-general" name="Descuento" type="number" min="0" step="0.01" value="500.00"><p id="txt-descuento-general-error"></p>'
        : '<input type="hidden" id="hdn-descuento" name="Descuento" value="0"><input type="hidden" name="DescuentosNoMostrados" value="true">';
    await page.route(`${ORIGIN}/**`, async (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname === '/') {
            return route.fulfill({
                contentType: 'text/html',
                body: `<!doctype html><html><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>
<form id="venta-form" data-puede-descuentos="${conPermiso}" novalidate><table><tbody id="tbody-detalles"></tbody></table><div id="detalles-hidden-inputs"></div>${campo}
<select name="TipoPago" id="select-tipo-pago"><option value="0" selected>Efectivo</option></select>
<span id="total-descuento"></span><span id="total-final"></span><input type="hidden" id="hdn-total" name="Total"></form></body></html>`,
            });
        }
        if (pathname === '/api/ventas/CalcularTotalesVenta') {
            const pedido = route.request().postDataJSON();
            pedidos.push(pedido);
            const productos = pedido.detalles.reduce((/** @type {number} */ s, /** @type {any} */ d) => s + d.cantidad * d.precioUnitario, 0);
            const aplicado = Math.min(pedido.descuentoGeneral, productos);
            return route.fulfill({ json: { subtotal: productos - aplicado, descuentoGeneralAplicado: aplicado, iva: 0, total: productos - aplicado, detalles: [] } });
        }
        return route.fulfill({ contentType: 'application/json', body: '[]' });
    });
    await page.addInitScript(() => {
        Object.assign(window, { ventaInicial: { detalles: [{ productoId: 7, nombre: 'Silla', cantidad: 2, precioUnitario: 1000, descuento: 0, subtotal: 2000, stock: 50 }] } });
    });
    await page.goto(`${ORIGIN}/`);
    for (const script of ['shared-ui.js', 'input-rules.js', 'venta-create.js']) await page.addScriptTag({ path: js(script) });
    await expect.poll(() => pedidos.length).toBeGreaterThan(0);
    return pedidos;
}

const ultimo = (/** @type {any[]} */ pedidos) => pedidos[pedidos.length - 1];

test('al abrir la venta se calcula con el descuento guardado y el campo queda como estaba', async ({ page }) => {
    const pedidos = await abrirVenta(page, { conPermiso: true });

    expect(ultimo(pedidos)).toMatchObject({ descuentoGeneral: 500, descuentoEsPorcentaje: false, descuentosNoMostrados: false });
    await expect(page.locator('#hdn-total')).toHaveValue(/^1500/);
    await expect(page.locator('#txt-descuento-general')).toHaveValue('500.00');
});

test('quitar todos los productos no borra el descuento escrito', async ({ page }) => {
    await abrirVenta(page, { conPermiso: true });
    await page.locator('.btn-eliminar-detalle').click();

    await expect(page.locator('#hdn-total')).toHaveValue(/^0/);
    await expect(page.locator('#txt-descuento-general')).toHaveValue('500.00');
    await expect(page.locator('#txt-descuento-general-error')).toBeEmpty();
});

test('cambiarlo recalcula con el valor nuevo; vaciarlo lo quita', async ({ page }) => {
    const pedidos = await abrirVenta(page, { conPermiso: true });
    const campo = page.locator('#txt-descuento-general');

    await campo.fill('300');
    await campo.press('Tab');
    await expect(page.locator('#hdn-total')).toHaveValue(/^1700/);
    expect(ultimo(pedidos).descuentoGeneral).toBe(300);

    await campo.fill('');
    await campo.press('Tab');
    await expect(page.locator('#hdn-total')).toHaveValue(/^2000/);
    expect(ultimo(pedidos).descuentoGeneral).toBe(0);
});

test('un descuento mayor que los productos se avisa junto al campo, sin cambiar lo escrito', async ({ page }) => {
    await abrirVenta(page, { conPermiso: true });
    const campo = page.locator('#txt-descuento-general');
    const error = page.locator('#txt-descuento-general-error');

    await campo.fill('5000');
    await campo.press('Tab');
    await expect(error).toContainText('no puede superar el importe de los productos');
    await expect(campo).toHaveAttribute('aria-invalid', 'true');
    await expect(campo).toHaveValue('5000');
    expect(await campo.evaluate((el) => /** @type {HTMLInputElement} */ (el).validity.valid)).toBe(false);

    await campo.fill('100');
    await campo.press('Tab');
    await expect(error).toBeEmpty();
    expect(await campo.evaluate((el) => /** @type {HTMLInputElement} */ (el).validity.valid)).toBe(true);
});

test('sin permiso de descuentos no se envía ninguno: lo repone el servidor', async ({ page }) => {
    const pedidos = await abrirVenta(page, { conPermiso: false });

    // La marca hace que se calcule con los guardados aunque el permiso se haya otorgado con la pantalla ya abierta.
    expect(ultimo(pedidos)).toMatchObject({ descuentoGeneral: 0, descuentosNoMostrados: true });
    await expect(page.locator('#hdn-descuento')).toHaveValue('0');
});
