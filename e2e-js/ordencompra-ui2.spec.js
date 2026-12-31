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

// ── Rediseño de Proveedores, tanda 1: nada cambia solo y nada se pierde sin aviso ────────────────────────────────────────────
// La pantalla del alta servida con page.route (los handlers de DOMContentLoaded del diálogo compartido corren como en la app),
// con los ids y data-* de Create_tw.cshtml que usan el aviso al salir (data-oc-salir), el producto repetido, la fecha de emisión
// y el descuento. Los atributos de la vista los fija OrdenCompraUiContractTests.
const ORIGIN = 'http://harness.test';
const PARCIAL_CONFIRMAR = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
const ALTA = `
<nav aria-label="Ruta de navegación"><a href="/OrdenCompra" data-oc-salir>Órdenes de compra</a></nav>
<form id="form-orden" action="/OrdenCompra/Create" method="post" data-prevent-double-submit>
  <input type="hidden" name="__RequestVerificationToken" value="t">
  <p><strong>Sin catálogo</strong> <a href="/OrdenCompra/Create" data-oc-salir>Elegir otro proveedor</a></p>
  <input type="hidden" id="ProveedorId" name="ProveedorId" value="11">
  <label for="FechaEmision">Fecha de emisión</label>
  <input type="date" data-fecha="hoy-libre" id="FechaEmision" name="FechaEmision" min="2000-01-01" max="2099-12-31">
  <span id="FechaEmision-error" class="erp-campo__error"></span>
  <div id="ordencompra-feedback" class="ordencompra-feedback" data-variant="warning" role="status" aria-live="polite" hidden>
    <span data-feedback-icon aria-hidden="true">warning</span>
    <div><p data-feedback-title>Revisá este paso</p><p data-feedback-message></p><a data-feedback-link href="#" hidden></a></div>
    <button type="button" data-feedback-close aria-label="Cerrar mensaje">x</button>
  </div>
  <label for="inp-buscar-producto">Buscar producto</label>
  <input id="inp-buscar-producto" role="combobox" aria-expanded="false" autocomplete="off">
  <div id="dropdown-productos" class="hidden"></div>
  <label for="inp-cantidad">Cantidad</label><input type="number" id="inp-cantidad" value="1">
  <label for="inp-precio">Precio</label><input type="number" id="inp-precio" step="0.01">
  <button type="button" id="btn-agregar">Agregar producto</button>
  <table><tbody id="tabla-productos"></tbody></table>
  <span id="lbl-productos"></span><span id="lbl-subtotal"></span><span id="lbl-descuento"></span><span id="lbl-iva"></span><span id="lbl-total"></span>
  <details><summary>Descuento</summary>
    <label for="inp-descuento">Descuento en pesos</label>
    <input type="number" id="inp-descuento" step="0.01" min="0" value="0.00">
    <p id="oc-descuento-aviso" class="erp-campo__error"></p>
  </details>
  <input type="hidden" name="Subtotal" id="hdn-subtotal"><input type="hidden" name="Descuento" id="hdn-descuento">
  <input type="hidden" name="Iva" id="hdn-iva"><input type="hidden" name="Total" id="hdn-total">
  <a href="/OrdenCompra" data-oc-salir>Cancelar</a>
  <button type="submit" id="guardar">Guardar orden</button>
</form>
<style>.hidden{display:none}</style>
<script type="application/json" id="ordencompra-productos-data">${json(PRODUCTOS)}</script>
<script type="application/json" id="ordencompra-proveedores-data">${json(PROVEEDORES)}</script>
${PARCIAL_CONFIRMAR}`;

async function montarPantallaAlta(page, { reloj = false } = {}) {
    const envios = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    if (reloj) await page.clock.install();
    const scripts = ['csp-actions.js', 'shared-ui.js', 'fecha-defaults.js', 'ordencompra-form.js'];
    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) {
            return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        }
        if (req.method() !== 'GET') {
            envios.push({ ruta: url.pathname, datos: req.postData() });
            return route.fulfill({ status: 204 });
        }
        const cuerpo = url.pathname === '/' ? ALTA : `<h1>Destino ${url.pathname}</h1>`;
        return route.fulfill({
            contentType: 'text/html; charset=utf-8',
            headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'" },
            body: `<!doctype html><html lang="es"><head><meta charset="utf-8"></head><body>${cuerpo}`
                + `${url.pathname === '/' ? scripts.map((s) => `<script src="/${s}"></script>`).join('') : ''}</body></html>`,
        });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

async function agregar(page, nombre, cantidad, precio) {
    await page.locator('#inp-buscar-producto').fill(nombre);
    await page.locator('#inp-buscar-producto').press('Enter');
    await page.locator('#inp-cantidad').fill(cantidad);
    await page.locator('#inp-precio').fill(precio);
    await page.locator('#btn-agregar').click();
}

/** Lo que dice el elemento, con los espacios de los importes ($ 1.000,00 lleva un espacio duro) como espacios comunes. */
const texto = (page, selector) => page.locator(selector).evaluate((el) => (el.textContent || '').replace(/\s+/g, ' ').trim());
/** ¿Cerrar la pestaña o navegar con el navegador pediría confirmación? (el beforeunload de la página lo cancela). */
const avisaAlCerrar = (page) => page.evaluate(() => {
    const evento = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(evento);
    return evento.defaultPrevented;
});
const dialogoConfirmar = (page) => page.locator('#confirmModal');

test('producto repetido (P-16): suma la cantidad, conserva el precio de su línea, lo dice con los números y lleva el foco a la fila', async ({ page }) => {
    const { errores } = await montarPantallaAlta(page, { reloj: true });
    await agregar(page, 'Cable A', '2', '1000');
    await agregar(page, 'Cable A', '3', '800');

    await expect(page.locator('#lbl-productos')).toHaveText('1 · 5 unidades');
    await expect(page.locator('input[name="Detalles[0].Cantidad"]')).toHaveValue('5');
    await expect(page.locator('input[name="Detalles[0].PrecioUnitario"]')).toHaveValue('1000,00');
    await expect(page.locator('input[name="Detalles[0].Subtotal"]')).toHaveValue('5000,00');
    await expect(page.locator('[data-feedback-title]')).toHaveText('Producto repetido: se mantuvo el precio de su línea');
    expect(await texto(page, '[data-feedback-message]')).toBe(
        '«Cable A» ya estaba en la orden a $ 1.000,00: se sumaron las cantidades (2 + 3) y ahora son 5 unidades a $ 1.000,00. '
        + 'No se usó el precio que escribiste ($ 800,00). Si el precio cambió, tocá «Quitar» en esa fila y volvé a agregar las '
        + '5 unidades con el precio nuevo.');
    await expect(page.locator('tr[data-producto-id="1"]')).toBeFocused();

    // Catálogo A-2: la advertencia no se borra sola; se va con «Cerrar mensaje».
    await page.clock.runFor(15_000);
    await expect(page.locator('#ordencompra-feedback')).toBeVisible();
    await expect(page.locator('#ordencompra-feedback')).toHaveClass(/alert-erp-warning/);
    await page.getByRole('button', { name: 'Cerrar mensaje' }).click();
    await expect(page.locator('#ordencompra-feedback')).toBeHidden();

    // Con el mismo precio, el aviso es de éxito: lo dice y se retira solo.
    await agregar(page, 'Cable B', '2', '200');
    await agregar(page, 'Cable B', '1', '200');
    expect(await texto(page, '[data-feedback-message]')).toBe(
        '«Cable B» ya estaba en la orden: se sumaron las cantidades (2 + 1) y ahora son 3 unidades a $ 200,00.');
    await expect(page.locator('tr[data-producto-id="2"]')).toBeFocused();
    await page.clock.runFor(4_000);
    await expect(page.locator('#ordencompra-feedback')).toBeHidden();
    expect(errores).toEqual([]);
});

test('aviso al salir (P-05): con productos cargados, «Cancelar», «Elegir otro proveedor» y la ruta preguntan; confirmar sale', async ({ page }) => {
    const { errores } = await montarPantallaAlta(page);
    const nativos = [];
    page.on('dialog', (d) => { nativos.push(d.type()); d.dismiss(); });
    expect(await avisaAlCerrar(page)).toBe(false);

    await agregar(page, 'Cable A', '2', '1000');
    expect(await avisaAlCerrar(page)).toBe(true);

    for (const nombre of ['Cancelar', 'Elegir otro proveedor', 'Órdenes de compra']) {
        await page.getByRole('link', { name: nombre, exact: true }).click();
        await expect(dialogoConfirmar(page)).toBeVisible();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Salir sin guardar');
        await expect(page.locator('#confirmModalBody')).toHaveText('La orden tiene 1 producto cargado y todavía no se guardó. Si salís ahora, se pierde.');
        await expect(page.locator('#confirmModalAction')).toHaveText('Salir sin guardar');
        // «Seguir editando» no sale ni pierde nada.
        await page.locator('#confirmModal .border-t [data-confirm-modal-close]').click();
        await expect(dialogoConfirmar(page)).toBeHidden();
        expect(page.url()).toBe(`${ORIGIN}/`);
        await expect(page.locator('#lbl-productos')).toHaveText('1 · 2 unidades');
    }
    await expect(page.locator('#confirmModal .border-t [data-confirm-modal-close]')).toHaveText('Seguir editando');

    await page.getByRole('link', { name: 'Cancelar', exact: true }).click();
    await page.locator('#confirmModalAction').click();
    await page.waitForURL(`${ORIGIN}/OrdenCompra`);
    // Ya confirmado: el navegador no vuelve a preguntar.
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('aviso al salir (P-05): sin productos sale sin preguntar, y al guardar la orden tampoco pregunta', async ({ page }) => {
    const { envios, errores } = await montarPantallaAlta(page);
    await agregar(page, 'Cable A', '1', '1000');
    await page.locator('[data-remove="0"]').click();
    expect(await avisaAlCerrar(page)).toBe(false);

    await agregar(page, 'Cable A', '1', '1000');
    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
    // El envío está en vuelo (data-prevent-double-submit): salir no pregunta.
    expect(await avisaAlCerrar(page)).toBe(false);
    await page.getByRole('link', { name: 'Cancelar', exact: true }).click();
    await page.waitForURL(`${ORIGIN}/OrdenCompra`);
    expect(errores).toEqual([]);
});

test('aviso al salir (P-05): «Asociarlos desde el proveedor» abre en otra pestaña', async ({ page }) => {
    await montarAlta(page);
    await page.selectOption('#ProveedorId', '10');
    await page.locator('#inp-buscar-producto').fill('cable');
    const enlace = page.getByRole('link', { name: /Asociarlos desde el proveedor/ });
    await expect(enlace).toHaveAttribute('target', '_blank');
    await expect(enlace).toHaveAttribute('rel', 'noopener');
    await expect(enlace).toHaveAccessibleName('Asociarlos desde el proveedor (se abre en otra pestaña)');
});

test('fecha de emisión (P-18): acepta días pasados hasta el 01/01/2000 y lo que no entra se avisa junto al campo', async ({ page }) => {
    const { envios, errores } = await montarPantallaAlta(page);
    const fecha = page.locator('#FechaEmision');
    // hoy-libre: hoy por defecto y sin el mínimo de hoy (fecha-defaults.js no lo pisa).
    await expect(fecha).not.toHaveValue('');
    await expect(fecha).toHaveAttribute('min', '2000-01-01');

    await agregar(page, 'Cable A', '1', '1000');
    await fecha.fill('1999-12-31');
    await page.locator('#guardar').click();
    await expect(page.locator('#FechaEmision-error')).toHaveText('La fecha de emisión debe estar entre el 01/01/2000 y hoy.');
    await expect(fecha).toHaveAttribute('aria-invalid', 'true');
    await expect(fecha).toHaveAccessibleDescription('La fecha de emisión debe estar entre el 01/01/2000 y hoy.');
    await expect(fecha).toBeFocused();
    expect(envios).toEqual([]);

    // Un día pasado vale: se corrige, el aviso se va y la orden se envía.
    await fecha.fill('2000-01-01');
    await expect(page.locator('#FechaEmision-error')).toBeEmpty();
    await expect(fecha).not.toHaveAttribute('aria-invalid', 'true');
    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toContain('FechaEmision=2000-01-01');
    expect(errores).toEqual([]);
});

test('descuento (P-19): mayor que el subtotal se avisa junto al campo; también si deja de entrar al quitar un producto', async ({ page }) => {
    const { errores } = await montarPantallaAlta(page);
    const descuento = page.locator('#inp-descuento');
    const aviso = page.locator('#oc-descuento-aviso');
    await agregar(page, 'Cable A', '2', '1000');
    await agregar(page, 'Cable B', '1', '200');

    await page.locator('summary').click();
    await descuento.fill('2500');
    await expect(aviso).toBeEmpty(); // mientras se escribe, todavía no
    await descuento.press('Tab');
    expect(await texto(page, '#oc-descuento-aviso')).toBe(
        'El descuento ($ 2.500,00) es mayor que el subtotal ($ 2.200,00): así el total queda en $ 0,00. Revisá el importe.');
    await expect(descuento).toHaveAccessibleDescription(/El descuento .* es mayor que el subtotal/);
    // Lo escrito no cambia.
    await expect(descuento).toHaveValue('2500');

    await descuento.fill('2100');
    await expect(aviso).toBeEmpty();

    // Con el plegable cerrado, quitar un producto deja el descuento por encima del subtotal: el aviso aparece y el plegable se abre.
    await page.locator('summary').click();
    await expect(page.locator('details')).not.toHaveAttribute('open', '');
    await page.locator('[data-remove="0"]').click();
    await expect(page.locator('details')).toHaveAttribute('open', '');
    expect(await texto(page, '#oc-descuento-aviso')).toBe(
        'El descuento ($ 2.100,00) es mayor que el subtotal ($ 200,00): así el total queda en $ 0,00. Revisá el importe.');
    expect(errores).toEqual([]);
});

test('buscador (P-35): el nombre del producto a 16 px y el código, el precio y el aviso a 14 px, con la escala del ERP', async ({ page }) => {
    await montarAlta(page);
    for (const css of ['palette.css', 'theme-ml.css', 'ordencompra-module.css']) {
        await page.addStyleTag({ path: path.join(__dirname, '..', 'wwwroot', 'css', css) });
    }
    await page.selectOption('#ProveedorId', '10');
    await page.locator('#inp-buscar-producto').fill('cable');
    const tamano = (selector) => page.locator(selector).first().evaluate((el) => getComputedStyle(el).fontSize);
    expect(await tamano('.oc-option__nombre')).toBe('16px');
    expect(await tamano('.oc-option__dato')).toBe('14px');
    expect(await tamano('.oc-option__precio')).toBe('14px');
    expect(await tamano('.oc-dropdown__aviso')).toBe('14px');
});
