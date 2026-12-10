// @ts-check
/**
 * GLOB-05 — escape de HTML dentro de atributos.
 *
 * `textContent -> innerHTML` no escapa comillas: dentro de un atributo, un nombre como `Monitor 24" LED`
 * quedaba truncado y el resto se convertía en atributos del elemento. Contrato: `TheBury.escapeHtml`.
 * Sin app ni base: JS real sobre una página sintética.
 */
const { test, expect } = require('playwright/test');
const path = require('path');

const JS = (nombre) => path.join(__dirname, '..', 'wwwroot', 'js', nombre);
const NOMBRE = `Monitor 24" LED 'Pro' <b>&amp;</b> data-x="1`;
const json = (valor) => JSON.stringify(valor).replace(/</g, '\\u003c');

test('TheBury.escapeHtml escapa texto y comillas, y admite vacíos', async ({ page }) => {
    await page.setContent('<!doctype html><body></body>');
    await page.addScriptTag({ path: JS('shared-ui.js') });
    const salida = await page.evaluate(() => {
        // @ts-ignore
        const esc = window.TheBury.escapeHtml;
        return [esc(`&<>"'`), esc(null), esc(undefined), esc(0)];
    });
    expect(salida).toEqual(['&amp;&lt;&gt;&quot;&#39;', '', '', '0']);
});

test('Orden de compra: nombre y código llegan completos a la tabla y a los campos enviados', async ({ page }) => {
    await page.setContent(`<!doctype html><body>
        <form id="form-orden"><table><tbody id="tabla-productos"></tbody></table></form>
        <script type="application/json" id="ordencompra-detalles-data">${json([
            { productoId: 3, productoNombre: NOMBRE, productoCodigo: 'M"24', cantidad: 1, precioUnitario: 10, subtotal: 10 },
        ])}</script></body>`);
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.addScriptTag({ path: JS('ordencompra-form.js') });

    await expect(page.locator('input[name="Detalles[0].ProductoNombre"]')).toHaveValue(NOMBRE);
    await expect(page.locator('input[name="Detalles[0].ProductoCodigo"]')).toHaveValue('M"24');
    await expect(page.locator('[data-remove="0"]')).toHaveAttribute('aria-label', `Quitar ${NOMBRE}`);
    await expect(page.locator('#tabla-productos b, #tabla-productos [data-x]')).toHaveCount(0);
});

test('Proveedor: el chip conserva el nombre completo en su etiqueta accesible', async ({ page }) => {
    await page.setContent(`<!doctype html><body>
        <script type="application/json" id="productos-picker-data">${json([{ id: 5, codigo: 'M24', nombre: NOMBRE }])}</script>
        <div class="proveedor-product-picker"><div><input class="picker-search-input"><div class="picker-dropdown" hidden></div></div>
        <div class="picker-chips-container"></div><div class="picker-hidden-inputs"></div></div></body>`);
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.addScriptTag({ path: JS('proveedor-product-picker.js') });
    await page.evaluate(() => {
        // @ts-ignore
        window.ProveedorProductPicker.init();
        // @ts-ignore
        document.querySelector('.proveedor-product-picker')._picker.preload([5]);
    });

    await expect(page.locator('.picker-chip-remove')).toHaveAttribute('aria-label', `Quitar ${NOMBRE}`);
    await expect(page.locator('.picker-chips-container b, .picker-chips-container [data-x]')).toHaveCount(0);
});
