// @ts-check
/**
 * Órdenes de compra (UI2): contratos de interacción del alta y del listado.
 * Sin app ni base: JS real (shared-ui.js, ordencompra-form.js, csp-actions.js) sobre markup sintético o extraído
 * de las vistas reales.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js ordencompra-ui2
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const JS = (nombre) => path.join(__dirname, '..', 'wwwroot', 'js', nombre);
const json = (valor) => JSON.stringify(valor).replace(/</g, '\\u003c');

const PRODUCTOS = [
    { id: 1, nombre: 'Cable A', codigo: 'CA-1', precioCompra: 1000.5, porcentajeIva: 21 },
    { id: 2, nombre: 'Cable B', codigo: 'CB-2', precioCompra: 200, porcentajeIva: 21 },
    { id: 3, nombre: 'Cable C', codigo: 'CC-3', precioCompra: 300, porcentajeIva: 21 },
];
const PROVEEDORES = [
    { id: 10, nombre: 'Con catálogo', productoIds: [1, 2] },
    { id: 11, nombre: 'Sin catálogo', productoIds: [] },
];

async function montarAlta(page) {
    await page.setContent(`<!doctype html><body>
      <form id="form-orden" action="/x" method="post" data-prevent-double-submit>
        <select id="ProveedorId" name="ProveedorId"><option value="">-</option><option value="10">Con catálogo</option><option value="11">Sin catálogo</option></select>
        <p id="ordencompra-proveedor-info"></p>
        <input id="inp-buscar-producto" role="combobox" aria-expanded="false" autocomplete="off">
        <div id="dropdown-productos" role="listbox" class="hidden"></div>
        <p id="ordencompra-resultados-estado" role="status"></p>
        <input type="number" id="inp-cantidad" value="1"><input type="number" id="inp-precio" step="0.01">
        <button type="button" id="btn-agregar">Agregar</button>
        <table><tbody id="tabla-productos"></tbody></table>
        <span id="lbl-productos"></span><span id="lbl-total"></span>
        <button type="submit" id="guardar">Guardar</button>
      </form>
      <style>.hidden{display:none}</style>
      <script type="application/json" id="ordencompra-productos-data">${json(PRODUCTOS)}</script>
      <script type="application/json" id="ordencompra-proveedores-data">${json(PROVEEDORES)}</script></body>`);
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.addScriptTag({ path: JS('ordencompra-form.js') });
    await page.evaluate(() => {
        // @ts-ignore
        window.__envios = 0;
        document.getElementById('form-orden').addEventListener('submit', (e) => {
            // @ts-ignore
            if (!e.defaultPrevented) window.__envios++;
            e.preventDefault();
        });
    });
}

test('buscador: las flechas recorren las opciones, Enter elige la activa y no envía la orden', async ({ page }) => {
    await montarAlta(page);
    const buscar = page.locator('#inp-buscar-producto');
    await buscar.fill('cable');
    await expect(page.locator('#ordencompra-resultados-estado')).toContainText('3 resultados');

    await buscar.press('ArrowDown');
    await buscar.press('ArrowDown');
    await expect(buscar).toHaveAttribute('aria-activedescendant', 'oc-opcion-2');
    await expect(page.locator('#oc-opcion-2')).toHaveAttribute('aria-selected', 'true');
    await buscar.press('ArrowUp');
    await buscar.press('ArrowUp'); // desde la primera da la vuelta a la última
    await expect(buscar).toHaveAttribute('aria-activedescendant', 'oc-opcion-3');

    await buscar.press('Enter');
    await expect(buscar).toHaveValue('Cable C');
    await expect(buscar).toHaveAttribute('aria-expanded', 'false');
    await expect(buscar).not.toHaveAttribute('aria-activedescendant', /./);
    await expect(page.locator('#inp-cantidad')).toBeFocused();
    expect(await page.evaluate(() => /** @type {any} */ (window).__envios)).toBe(0);
});

test('buscador: Enter sin usar flechas sigue eligiendo el primer resultado', async ({ page }) => {
    await montarAlta(page);
    await page.locator('#inp-buscar-producto').fill('cable');
    await page.locator('#inp-buscar-producto').press('Enter');
    await expect(page.locator('#inp-buscar-producto')).toHaveValue('Cable A');
});

test('proveedor: se informa cuántos productos ofrece el buscador, o que ofrece todo el catálogo', async ({ page }) => {
    await montarAlta(page);
    const info = page.locator('#ordencompra-proveedor-info');
    await expect(info).toHaveText('');
    await page.selectOption('#ProveedorId', '10');
    await expect(info).toContainText('ofrece 2 productos asociados');
    await page.selectOption('#ProveedorId', '11');
    await expect(info).toContainText('ofrece todo el catálogo');
});

test('resumen: cuenta líneas y unidades, y los importes enviados no cambian de formato', async ({ page }) => {
    await montarAlta(page);
    await expect(page.locator('#lbl-productos')).toHaveText('Sin productos');
    for (const [nombre, cantidad] of [['Cable A', '2'], ['Cable B', '3']]) {
        await page.locator('#inp-buscar-producto').fill(nombre);
        await page.locator('#inp-buscar-producto').press('Enter');
        await page.locator('#inp-cantidad').fill(cantidad);
        await page.locator('#btn-agregar').click();
    }
    await expect(page.locator('#lbl-productos')).toHaveText('2 · 5 unidades');
    // Contrato real de envío: los hidden viajan con coma y dos decimales, sin miles. El DecimalModelBinder del
    // servidor acepta coma o punto (verificado contra la base: "1234,56" se guarda como 1234.56).
    await expect(page.locator('input[name="Detalles[0].PrecioUnitario"]')).toHaveValue('1000,50');
    await expect(page.locator('input[name="Detalles[0].Subtotal"]')).toHaveValue('2001,00');

    await page.locator('[data-remove="0"]').click();
    await expect(page.locator('#lbl-productos')).toHaveText('1 · 3 unidades');
});

test('alta: 9.5 unidades no se agregan como 9', async ({ page }) => {
    await montarAlta(page);
    await page.locator('#inp-buscar-producto').fill('Cable A');
    await page.locator('#inp-buscar-producto').press('Enter');
    const cantidad = page.locator('#inp-cantidad');
    await cantidad.fill('9.5');
    await page.locator('#btn-agregar').click();
    await expect(cantidad).toBeFocused();
    await expect(page.locator('#lbl-productos')).toHaveText('Sin productos');
    await cantidad.fill('9');
    await page.locator('#btn-agregar').click();
    await expect(page.locator('#lbl-productos')).toHaveText('1 · 9 unidades');
});

test('listado: cancelar la confirmación del cambio de estado no envía ni bloquea el botón', async ({ page }) => {
    const parcial = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
    // La acción principal de cada orden está en la fila del listado (_OrdenCompraFila); su texto lo da OrdenCompraAccionesUi.
    const vista = leer('Views/OrdenCompra/_OrdenCompraFila.cshtml');
    const inicio = vista.indexOf('<form asp-action="CambiarEstado"');
    const formulario = vista.slice(inicio, vista.indexOf('</form>', inicio) + 7)
        .replace('asp-action="CambiarEstado"', 'action="/x"')
        .replace(/@texto/g, 'Marcar como enviada')
        .replace(/data-confirm-message="[^"]*"/, 'data-confirm-message="La orden OC-1 pasa a Enviada."')
        .replace(/@\(\(int\)[\w.]+\)/g, '1')
        .replace(/@[\w.]+(\([^()"<>]*\))?/g, '1');
    await page.setContent(`<!doctype html><body>${formulario}${parcial}</body>`);
    await page.addScriptTag({ path: JS('csp-actions.js') });
    await page.addScriptTag({ path: JS('shared-ui.js') });
    await page.evaluate(() => {
        // @ts-ignore
        window.__envios = 0;
        document.querySelector('form[action="/x"]').addEventListener('submit', (e) => {
            // @ts-ignore
            if (!e.defaultPrevented) window.__envios++;
            e.preventDefault();
        });
    });

    const boton = page.getByRole('button', { name: /Marcar como enviada/ });
    await boton.click();
    await expect(page.locator('#confirmModal')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.locator('#confirmModal')).toBeHidden();
    await expect(boton).toBeEnabled();
    expect(await page.evaluate(() => /** @type {any} */ (window).__envios)).toBe(0);
});
