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

// Backlog residual (DEF-07): la lista del buscador se abría por debajo del borde de la ventana.
for (const [caso, arriba] of [['pegado al borde inferior abre hacia arriba', true], ['con lugar debajo abre hacia abajo', false]]) {
    test(`Proveedor: el buscador de productos ${caso} y no sale de la ventana`, async ({ page }) => {
        await page.setViewportSize({ width: 800, height: 500 });
        const productos = Array.from({ length: 12 }, (_, i) => ({ id: i + 1, codigo: `P${i}`, nombre: `Producto ${i}` }));
        await page.setContent(`<!doctype html><body style="margin:0">
            <script type="application/json" id="productos-picker-data">${json(productos)}</script>
            <div class="proveedor-product-picker" style="position:fixed;left:0;width:400px;${arriba ? 'bottom:10px' : 'top:10px'}">
              <div><input class="picker-search-input" style="height:44px"><div class="picker-dropdown" hidden></div></div>
              <div class="picker-chips-container"></div><div class="picker-hidden-inputs"></div></div></body>`);
        await page.addStyleTag({ path: path.join(__dirname, '..', 'wwwroot', 'css', 'tailwind.css') });
        await page.addScriptTag({ path: JS('shared-ui.js') });
        await page.addScriptTag({ path: JS('proveedor-product-picker.js') });
        await page.evaluate(() => {
            // @ts-ignore
            window.ProveedorProductPicker.init();
        });
        await page.locator('.picker-search-input').fill('Producto');

        const lista = page.getByRole('listbox');
        await expect(lista).toBeVisible();
        const caja = await lista.boundingBox();
        const input = await page.locator('.picker-search-input').boundingBox();
        expect(caja.y).toBeGreaterThanOrEqual(0);
        expect(caja.y + caja.height).toBeLessThanOrEqual(500);
        expect(arriba ? caja.y < input.y : caja.y > input.y).toBe(true);
    });
}

test('Proveedor: con la lista de productos abierta, el primer Escape cierra la lista y no llega al drawer', async ({ page }) => {
    await page.setContent(`<!doctype html><body>
        <script type="application/json" id="productos-picker-data">${json([{ id: 1, codigo: 'P1', nombre: 'Producto 1' }])}</script>
        <div class="proveedor-product-picker"><div><input class="picker-search-input"><div class="picker-dropdown" hidden></div></div>
        <div class="picker-chips-container"></div><div class="picker-hidden-inputs"></div></div></body>`);
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.addScriptTag({ path: JS('proveedor-product-picker.js') });
    await page.evaluate(() => {
        // @ts-ignore
        window.ProveedorProductPicker.init();
        // El drawer (modal-form-base.js) escucha Escape en document.
        // @ts-ignore
        window.escapesAlDrawer = 0;
        // @ts-ignore
        document.addEventListener('keydown', (e) => { if (e.key === 'Escape') window.escapesAlDrawer += 1; });
    });
    const buscador = page.locator('.picker-search-input');
    await buscador.fill('Producto');
    await expect(page.getByRole('listbox')).toBeVisible();

    await buscador.press('Escape');
    await expect(page.getByRole('listbox')).toBeHidden();
    await expect(buscador).toBeFocused();
    // @ts-ignore
    expect(await page.evaluate(() => window.escapesAlDrawer)).toBe(0);

    await buscador.press('Escape');
    // @ts-ignore
    expect(await page.evaluate(() => window.escapesAlDrawer)).toBe(1);
});

// F10: con la lista abierta, salir del buscador con Tab la dejaba abierta sobre «Guardar cambios» del drawer.
test('Proveedor: salir del buscador con Tab cierra la lista de productos; elegir con el mouse sigue funcionando', async ({ page }) => {
    await page.setContent(`<!doctype html><body>
        <script type="application/json" id="productos-picker-data">${json([{ id: 1, codigo: 'P1', nombre: 'Producto 1' }, { id: 2, codigo: 'P2', nombre: 'Producto 2' }])}</script>
        <form><div class="proveedor-product-picker"><div><input class="picker-search-input" aria-label="Buscar producto"><div class="picker-dropdown" hidden></div></div>
        <div class="picker-chips-container"></div><div class="picker-hidden-inputs"></div></div>
        <button type="submit" id="guardar">Guardar cambios</button></form></body>`);
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.addScriptTag({ path: JS('proveedor-product-picker.js') });
    await page.evaluate(() => {
        // @ts-ignore
        window.ProveedorProductPicker.init();
    });
    const buscador = page.locator('.picker-search-input');
    await buscador.fill('Producto');
    await expect(page.getByRole('listbox')).toBeVisible();

    await buscador.press('Tab');
    await expect(page.locator('#guardar')).toBeFocused();
    await expect(page.getByRole('listbox')).toBeHidden();
    await expect(buscador).toHaveAttribute('aria-expanded', 'false');

    // Shift+Tab vuelve al buscador; al escribir la lista se abre y un clic en una opción la elige (no se cierra antes).
    await page.keyboard.press('Shift+Tab');
    await expect(buscador).toBeFocused();
    await buscador.fill('Producto 2');
    await page.getByRole('option', { name: /Producto 2/ }).click();
    await expect(page.locator('input[type="hidden"][name="ProductosSeleccionados"]')).toHaveValue('2');
    await expect(page.getByRole('listbox')).toBeHidden();
});
