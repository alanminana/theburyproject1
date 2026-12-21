// @ts-check
/**
 * O-2 — Advertencia «la cantidad supera el stock común» al agregar un producto a la venta (wwwroot/js/venta-create.js).
 *
 * Con un producto flexible que tiene unidades físicas y stock no trazado en 0, el asistente elige por defecto la
 * unidad física; la advertencia no aplica y no debe quedar a la vista. Antes se calculaba antes de configurar el
 * origen (con el panel todavía oculto) y no se recalculaba al elegir la unidad.
 *
 * No necesita app, base ni Docker: carga el JS real en una página sintética y controla /api con page.route.
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js venta-origen-stock-advertencia
 * Contra el JS anterior:  $env:VENTA_CREATE_JS = "ruta\vieja\venta-create.js"
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const VENTA_JS = process.env.VENTA_CREATE_JS || path.join(__dirname, '..', 'wwwroot', 'js', 'venta-create.js');
const SHARED_UI_JS = path.join(__dirname, '..', 'wwwroot', 'js', 'shared-ui.js');

const BODY = `
<div>
  <input id="input-buscar-producto">
  <div id="dropdown-productos" class="hidden"></div>
  <div id="panel-agregar-producto" class="hidden">
    <input id="txt-producto-seleccionado">
    <input type="hidden" id="hdn-producto-id"><input type="hidden" id="hdn-producto-codigo">
    <input type="hidden" id="hdn-producto-precio"><input type="hidden" id="hdn-producto-stock">
    <input type="hidden" id="hdn-producto-requiere-numero-serie">
    <input id="txt-cantidad" type="number" value="1">
    <div id="stock-error" class="hidden"></div>
    <div id="panel-origen-stock" class="hidden">
      <label><input type="radio" name="origen-stock-radio" id="radio-origen-no-trazado"> No trazado <span id="badge-stock-no-trazado"></span></label>
      <label><input type="radio" name="origen-stock-radio" id="radio-origen-unidad"> Unidad física <span id="badge-unidades-en-stock"></span></label>
      <div id="origen-stock-error" class="hidden"></div>
    </div>
    <div id="panel-selector-unidad" class="hidden">
      <select id="select-producto-unidad"></select>
      <div id="producto-unidad-error" class="hidden"></div>
      <div id="producto-unidad-elegida"></div>
    </div>
    <div id="advertencia-stock-sin-identificar" class="hidden"></div>
  </div>
  <table><tbody id="tbody-detalles"></tbody></table><div id="detalles-hidden-inputs"></div>
</div>`;

function producto(over) {
    return {
        id: 41, codigo: 'TV-55', nombre: 'Televisor 55', precioVenta: 1000, stockActual: 2,
        requiereNumeroSerie: false, unidadesEnStock: 2, stockSinIdentificar: 0, ...over,
    };
}

async function elegirProducto(page, p) {
    await page.route(`${ORIGIN}/**`, (route) => {
        const url = route.request().url();
        if (url === `${ORIGIN}/`) {
            return route.fulfill({ contentType: 'text/html', body: `<!doctype html><html><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>${BODY}</body></html>` });
        }
        if (url.includes('/api/ventas/BuscarProductos')) {
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify([p]) });
        }
        if (url.includes(`/api/productos/${p.id}/unidades-disponibles`)) {
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify([{ id: 501, numeroSerie: 'SN-501' }, { id: 502, numeroSerie: 'SN-502' }]) });
        }
        return route.fulfill({ status: 200, contentType: 'application/json', body: '[]' });
    });
    await page.goto(`${ORIGIN}/`);
    // Como en la página real: shared-ui.js (formatCurrency y escapeHtml) se carga antes que venta-create.js.
    await page.addScriptTag({ path: SHARED_UI_JS });
    await page.addScriptTag({ content: fs.readFileSync(VENTA_JS, 'utf8') });
    // La inicialización del resto del asistente (pagos, totales) falla sin su marcado; acá solo importa
    // que el flujo de elegir producto y origen no tire errores.
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    await page.fill('#input-buscar-producto', 'tele');
    await page.locator('#dropdown-productos [data-id]').first().click();
    await expect(page.locator('#panel-agregar-producto')).toBeVisible();
    return errors;
}

const advertencia = (page) => page.locator('#advertencia-stock-sin-identificar');

test('stock no trazado en 0: se elige la unidad física y la advertencia no se muestra', async ({ page }) => {
    const errors = await elegirProducto(page, producto({ stockSinIdentificar: 0 }));
    await expect(page.locator('#radio-origen-unidad')).toBeChecked();
    await expect(page.locator('#panel-selector-unidad')).toBeVisible();
    await expect(advertencia(page)).toBeHidden();
    expect(errors).toEqual([]);
});

test('stock no trazado: la cantidad que lo supera muestra la advertencia y elegir la unidad física la oculta', async ({ page }) => {
    const errors = await elegirProducto(page, producto({ stockActual: 4, stockSinIdentificar: 2 }));
    await expect(page.locator('#radio-origen-no-trazado')).toBeChecked();
    await expect(advertencia(page)).toBeHidden();

    await page.fill('#txt-cantidad', '3');
    await expect(advertencia(page)).toBeVisible();
    await expect(advertencia(page)).toContainText('supera el stock común');

    await page.locator('#radio-origen-unidad').check();
    await expect(advertencia(page)).toBeHidden();
    await expect(page.locator('#txt-cantidad')).toHaveValue('1');
    expect(errors).toEqual([]);
});

test('aceptar un precio nuevo cambia solo ese producto, aunque otro se llame igual', async ({ page }) => {
    await page.route(`${ORIGIN}/**`, (route) => route.fulfill(route.request().url() === `${ORIGIN}/`
        ? { contentType: 'text/html', body: `<!doctype html><html><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>${BODY}</body></html>` }
        : { contentType: 'application/json', body: '[]' }));
    await page.addInitScript(() => {
        const silla = (productoId, precioUnitario) => ({ productoId, nombre: 'Silla', cantidad: 1, precioUnitario, descuento: 0, subtotal: precioUnitario, stock: 5 });
        Object.assign(window, { ventaInicial: { detalles: [silla(7, 100), silla(8, 200)] } });
    });
    await page.goto(`${ORIGIN}/`);
    await page.addScriptTag({ path: SHARED_UI_JS });
    await page.addScriptTag({ content: fs.readFileSync(VENTA_JS, 'utf8') });

    await page.evaluate(() => document.dispatchEvent(new CustomEvent('venta:importes-aceptados', {
        detail: { cambios: [{ concepto: 'Precio del producto', detalle: 'Silla', anterior: 100, nuevo: 120, productoId: 7 }] },
    })));

    const precio = (/** @type {number} */ i) => page.locator(`#detalles-hidden-inputs [name="Detalles[${i}].PrecioUnitario"]`);
    await expect(precio(0)).toHaveValue(/^120([.,]0+)?$/);
    await expect(precio(1)).toHaveValue(/^200([.,]0+)?$/);
});
