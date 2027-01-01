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
    { id: 4, nombre: 'Enchufe D', codigo: 'ED-4', precioCompra: 400, porcentajeIva: 21 },
];
// cuit y contacto son los del buscador de proveedor (/api/proveedores/buscar); el formulario usa id, nombre, activo y productoIds.
const PROVEEDORES = [
    { id: 10, nombre: 'Con catálogo', activo: true, productoIds: [1, 2], cuit: '30-71234567-1', contacto: 'Marta Gómez' },
    { id: 11, nombre: 'Sin catálogo', activo: true, productoIds: [], cuit: '20-11111111-2', contacto: 'Abel Ruiz' },
    { id: 12, nombre: 'Cerrado', activo: false, productoIds: [], cuit: '30-70000001-9', contacto: null },
    { id: 13, nombre: 'Ferretería Sur S.R.L.', activo: true, productoIds: [1], cuit: '30-72222222-3', contacto: 'Luis Paz' },
];

async function montarAlta(page) {
    await page.setContent(`<!doctype html><body>
      <form id="form-orden" action="/x" method="post" data-prevent-double-submit>
        <input id="ProveedorId-buscar" type="text" data-proveedor-buscador data-proveedor-destino="#ProveedorId">
        <input type="hidden" id="ProveedorId" name="ProveedorId" value="">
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

/** Lo que hace proveedor-buscador.js al elegir de la lista: deja el id en el oculto y lanza change. */
const elegirProveedor = (page, id) => page.evaluate((valor) => {
    const oculto = /** @type {HTMLInputElement} */ (document.getElementById('ProveedorId'));
    oculto.value = String(valor);
    oculto.dispatchEvent(new Event('change', { bubbles: true }));
}, id);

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
    await elegirProveedor(page, 10);
    await expect(info).toContainText('ofrece 2 productos asociados');
    // El buscador de proveedor lo lleva como descripción.
    await expect(page.locator('#ProveedorId-buscar')).toHaveAttribute('aria-describedby', /ordencompra-proveedor-info/);
    await elegirProveedor(page, 11);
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

// ── Rediseño de Proveedores: nada cambia solo, nada se pierde sin aviso y la orden se arma sin dejar la pantalla ─────────────
// La pantalla del alta servida con page.route (los handlers de DOMContentLoaded del diálogo compartido, del resumen de errores y del
// buscador de proveedor corren como en la app), con los ids y data-* de Create_tw.cshtml que usan el aviso al salir (data-oc-salir),
// el producto repetido, las líneas editables, el cambio de proveedor, asociar en el lugar (data-oc-asociar-url), la fecha de emisión,
// el descuento y el resumen de errores (data-erp-errores). Los atributos de la vista los fija OrdenCompraUiContractTests.
const ORIGIN = 'http://harness.test';
const PARCIAL_CONFIRMAR = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

/**
 * @param {{ fijo?: boolean, asociar?: boolean, productos?: object[] }} [opciones]
 * fijo: la orden nace desde la ficha de «Sin catálogo» (proveedor fijo); asociar: quien la arma puede editar proveedores.
 */
const alta = ({ fijo = true, asociar = false, productos = PRODUCTOS } = {}) => `
<div id="ordencompra-form" data-oc-asociar-url="${asociar ? '/OrdenCompra/AsociarProducto' : ''}">
<nav aria-label="Ruta de navegación"><a href="/OrdenCompra" data-oc-salir>Órdenes de compra</a></nav>
<form id="form-orden" action="/OrdenCompra/Create" method="post" data-prevent-double-submit data-erp-errores>
  <input type="hidden" name="__RequestVerificationToken" value="t">
  ${fijo ? `<div data-oc-proveedor-fijo><span>Proveedor</span>
    <p><strong>Sin catálogo</strong> <button type="button" data-oc-elegir-otro aria-controls="oc-alta-buscador-proveedor">Elegir otro proveedor</button></p>
    <input type="hidden" name="proveedorFijo" value="true" data-oc-proveedor-fijo-valor></div>` : ''}
  <div id="oc-alta-buscador-proveedor"${fijo ? ' hidden' : ''}>
    <label for="ProveedorId-buscar">Proveedor</label>
    <input id="ProveedorId-buscar" type="text" autocomplete="off" required value="${fijo ? 'Sin catálogo' : ''}"
           data-proveedor-buscador data-proveedor-destino="#ProveedorId" data-proveedor-solo-activos>
    <input type="hidden" id="ProveedorId" name="ProveedorId" value="${fijo ? '11' : ''}">
  </div>
  <p id="ordencompra-proveedor-info" aria-live="polite"></p>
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
  <label for="inp-cantidad">Cantidad</label><input type="number" id="inp-cantidad" form="oc-agregar" min="1" step="1" value="1">
  <label for="inp-precio">Precio</label><input data-rule="monto" type="number" id="inp-precio" form="oc-agregar" step="0.01">
  <button type="button" id="btn-agregar" data-exige-montos="#inp-precio">Agregar producto</button>
  <table><tbody id="tabla-productos"></tbody></table>
  <span id="lbl-productos"></span><span id="lbl-subtotal"></span><span id="lbl-descuento"></span><span id="lbl-iva"></span><span id="lbl-total"></span>
  <details><summary>Descuento</summary>
    <label for="inp-descuento">Descuento en pesos</label>
    <input data-rule="monto" type="number" id="inp-descuento" step="0.01" min="0" value="0.00">
    <p id="oc-descuento-aviso" class="erp-campo__error"></p>
  </details>
  <input type="hidden" name="Subtotal" id="hdn-subtotal"><input type="hidden" name="Descuento" id="hdn-descuento">
  <input type="hidden" name="Iva" id="hdn-iva"><input type="hidden" name="Total" id="hdn-total">
  <a href="/OrdenCompra" data-oc-salir>Cancelar</a>
  <button type="submit" id="guardar">Guardar orden</button>
</form>
<form id="oc-agregar" hidden></form>
</div>
<style>.hidden{display:none}</style>
<script type="application/json" id="ordencompra-productos-data">${json(productos)}</script>
<script type="application/json" id="ordencompra-proveedores-data">${json(PROVEEDORES.map(({ id, nombre, activo, productoIds }) => ({ id, nombre, activo, productoIds })))}</script>
${PARCIAL_CONFIRMAR}`;

/**
 * @param {import('playwright/test').Page} page
 * @param {{ reloj?: boolean, fijo?: boolean, asociar?: boolean, productos?: object[], asociarFalla?: boolean }} [opciones]
 */
async function montarPantallaAlta(page, { reloj = false, asociarFalla = false, ...pantalla } = {}) {
    const envios = [];
    const asociaciones = [];
    const consultas = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    if (reloj) await page.clock.install();
    const scripts = ['csp-actions.js', 'shared-ui.js', 'input-rules.js', 'fecha-defaults.js', 'erp-errores.js', 'erp-sugerencias.js',
        'proveedor-buscador.js', 'ordencompra-form.js'];
    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) {
            return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        }
        if (url.pathname === '/api/proveedores/buscar') {
            consultas.push(Object.fromEntries(url.searchParams));
            const q = (url.searchParams.get('q') || '').toLowerCase();
            const producto = Number(url.searchParams.get('productoId') || 0);
            const lista = PROVEEDORES
                .filter((p) => (url.searchParams.get('soloActivos') !== 'true' || p.activo)
                    && (p.nombre.toLowerCase().includes(q) || (p.contacto || '').toLowerCase().includes(q) || p.cuit.includes(q)))
                .map(({ id, nombre, cuit, contacto, activo, productoIds }) => ({ id, nombre, cuit, contacto, activo, tieneProducto: productoIds.includes(producto) }));
            return route.fulfill({ json: lista }).catch(() => { /* el pedido se canceló */ });
        }
        if (url.pathname === '/OrdenCompra/AsociarProducto') {
            asociaciones.push(req.postData());
            const datos = new URLSearchParams(req.postData() || '');
            const producto = PRODUCTOS.find((p) => String(p.id) === datos.get('productoId'));
            const proveedor = PROVEEDORES.find((p) => String(p.id) === datos.get('proveedorId'));
            return route.fulfill(asociarFalla
                ? { status: 500, json: { success: false, error: 'No se pudo agregar el producto a los del proveedor. Probá de nuevo en un momento.' } }
                : { json: { success: true, yaEstaba: false, mensaje: `«${producto?.nombre}» ya está entre los productos de ${proveedor?.nombre.endsWith('.') ? proveedor.nombre : `${proveedor?.nombre}.`}` } });
        }
        if (req.method() !== 'GET') {
            envios.push({ ruta: url.pathname, datos: req.postData() });
            return route.fulfill({ status: 204 });
        }
        const cuerpo = url.pathname === '/' ? alta(pantalla) : `<h1>Destino ${url.pathname}</h1>`;
        return route.fulfill({
            contentType: 'text/html; charset=utf-8',
            headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'" },
            body: `<!doctype html><html lang="es"><head><meta charset="utf-8"></head><body>${cuerpo}`
                + `${url.pathname === '/' ? scripts.map((s) => `<script src="/${s}"></script>`).join('') : ''}</body></html>`,
        });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, asociaciones, consultas, errores };
}

async function agregar(page, nombre, cantidad, precio) {
    await page.locator('#inp-buscar-producto').fill(nombre);
    await page.locator('#inp-buscar-producto').press('Enter');
    await page.locator('#inp-cantidad').fill(cantidad);
    await page.locator('#inp-precio').fill(precio);
    await page.locator('#btn-agregar').click();
}

/** Elige el proveedor con el buscador real (erp-sugerencias.js y proveedor-buscador.js). */
async function buscarProveedor(page, texto, nombre) {
    const campo = page.getByLabel('Proveedor', { exact: true });
    await campo.fill('');
    await campo.pressSequentially(texto);
    await page.getByRole('listbox', { name: 'Sugerencias de proveedor' }).getByRole('option', { name: new RegExp(nombre) }).click();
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
const resumenErrores = (page) => page.locator('[data-erp-resumen-errores]');
const linea = (page, id) => page.locator(`tr[data-producto-id="${id}"]`);

test('producto repetido (P-16): suma la cantidad, conserva el precio de su línea, lo dice con los números y lleva el foco a la fila', async ({ page }) => {
    const { errores } = await montarPantallaAlta(page, { reloj: true });
    await agregar(page, 'Cable A', '2', '1000');
    await agregar(page, 'Cable A', '3', '800');

    await expect(page.locator('#lbl-productos')).toHaveText('1 · 5 unidades');
    await expect(page.locator('input[name="Detalles[0].Cantidad"]')).toHaveValue('5');
    await expect(page.getByRole('spinbutton', { name: 'Cantidad de Cable A' })).toHaveValue('5');
    await expect(page.locator('input[name="Detalles[0].PrecioUnitario"]')).toHaveValue('1000,00');
    await expect(page.locator('input[name="Detalles[0].Subtotal"]')).toHaveValue('5000,00');
    await expect(page.locator('[data-feedback-title]')).toHaveText('Producto repetido: se mantuvo el precio de su línea');
    expect(await texto(page, '[data-feedback-message]')).toBe(
        '«Cable A» ya estaba en la orden a $ 1.000,00: se sumaron las cantidades (2 + 3) y ahora son 5 unidades a $ 1.000,00. '
        + 'No se usó el precio que escribiste ($ 800,00). Si el precio cambió, corregilo en la fila.');
    await expect(linea(page, 1)).toBeFocused();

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
    await expect(linea(page, 2)).toBeFocused();
    await page.clock.runFor(4_000);
    await expect(page.locator('#ordencompra-feedback')).toBeHidden();
    expect(errores).toEqual([]);
});

test('líneas (S-07): la cantidad y el precio se corrigen en la fila, con los controles de siempre y sin que nada cambie solo', async ({ page }) => {
    const { envios, errores } = await montarPantallaAlta(page);
    await agregar(page, 'Cable A', '2', '1000');
    await agregar(page, 'Cable B', '1', '200');
    const cantidad = page.getByRole('spinbutton', { name: 'Cantidad de Cable A' });
    const precio = page.getByRole('spinbutton', { name: 'Precio de Cable A' });

    await cantidad.fill('4');
    await expect(page.locator('input[name="Detalles[0].Cantidad"]')).toHaveValue('4');
    await expect(page.locator('input[name="Detalles[0].Subtotal"]')).toHaveValue('4000,00');
    await expect(page.locator('#lbl-productos')).toHaveText('2 · 5 unidades');
    expect(await texto(page, '#lbl-total')).toBe('$ 4.200,00');
    await precio.fill('1250.5');
    await expect(page.locator('input[name="Detalles[0].PrecioUnitario"]')).toHaveValue('1250,50');
    expect(await texto(page, 'tr[data-producto-id="1"] .erp-listado__total')).toBe('$ 5.002,00');
    expect(await texto(page, '#lbl-total')).toBe('$ 5.202,00');

    // Una cantidad con decimales no se toma ni se redondea: la línea y el total dicen «—» y lo escrito queda.
    await cantidad.fill('2.5');
    await expect(cantidad).toHaveValue('2.5');
    await expect(page.locator('input[name="Detalles[0].Cantidad"]')).toHaveValue('4');
    expect(await texto(page, '#lbl-total')).toBe('—');
    // Al guardar, el resumen lo nombra con un enlace que lleva al campo; no se envía.
    await page.locator('#guardar').click();
    await expect(resumenErrores(page)).toBeFocused();
    const enlace = resumenErrores(page).getByRole('link', { name: 'Cantidad de «Cable A»: escribí un número entero, sin decimales.' });
    await expect(enlace).toBeVisible();
    await enlace.click();
    await expect(cantidad).toBeFocused();
    await expect(cantidad).toHaveAttribute('aria-invalid', 'true');
    expect(envios).toEqual([]);

    // Un precio ambiguo («1.500») lo frena input-rules.js como en todos los importes, y el total dice «—» mientras tanto.
    await cantidad.fill('3');
    await expect(cantidad).not.toHaveAttribute('aria-invalid', 'true');
    await precio.fill('');
    await precio.pressSequentially('1.500');
    expect(await texto(page, '#lbl-total')).toBe('—');
    await page.locator('#guardar').click();
    await expect(linea(page, 1).getByRole('alert')).toContainText('"1.500" es ambiguo');
    await expect(precio).toBeFocused();
    expect(envios).toEqual([]);

    await precio.fill('1500');
    expect(await texto(page, '#lbl-total')).toBe('$ 4.700,00');
    // Quitar una línea sigue como siempre: el foco pasa a la línea siguiente.
    await page.getByRole('button', { name: 'Quitar Cable A' }).click();
    await expect(page.getByRole('button', { name: 'Quitar Cable B' })).toBeFocused();
    await expect(page.locator('input[name="Detalles[0].ProductoId"]')).toHaveValue('2');
    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toContain('Detalles%5B0%5D.Cantidad=1');
    expect(envios[0].datos).not.toContain('Detalles%5B1%5D');
    expect(errores).toEqual([]);
});

test('cambiar de proveedor (OC-11): «Elegir otro proveedor» no sale, las líneas quedan y las que no son suyas se marcan', async ({ page }) => {
    const { envios, consultas, errores } = await montarPantallaAlta(page);
    const nativos = [];
    page.on('dialog', (d) => { nativos.push(d.type()); d.dismiss(); });
    await agregar(page, 'Cable A', '2', '1000');
    await agregar(page, 'Cable C', '1', '300');

    await page.getByRole('button', { name: 'Elegir otro proveedor' }).click();
    await expect(dialogoConfirmar(page)).toBeHidden();
    expect(page.url()).toBe(`${ORIGIN}/`);
    await expect(page.getByLabel('Proveedor', { exact: true })).toBeFocused();
    await expect(page.locator('[data-oc-proveedor-fijo-valor]')).toBeDisabled();

    await buscarProveedor(page, 'con', 'Con catálogo');
    // El buscador pone primero a los que tienen el primer producto de la orden, y solo activos.
    expect(consultas.at(-1)).toMatchObject({ q: 'con', soloActivos: 'true', productoId: '1' });
    await expect(page.locator('#ProveedorId')).toHaveValue('10');
    await expect(page.locator('#lbl-productos')).toHaveText('2 · 3 unidades');
    await expect(linea(page, 1)).not.toHaveAttribute('data-oc-no-asociado');
    await expect(linea(page, 3)).toHaveAttribute('data-oc-no-asociado', '');
    await expect(linea(page, 3)).toContainText('No está asociado a Con catálogo.');
    await expect(linea(page, 3)).toContainText('Pedile a quien administra los proveedores que lo asocie, o quitalo de la orden.');
    // Sin permiso para editar proveedores no se ofrece agregarlo.
    await expect(page.getByRole('button', { name: /Agregarlo a sus productos/ })).toHaveCount(0);
    await expect(page.locator('[data-feedback-title]')).toHaveText('Revisá los productos marcados');

    // Con la línea sin resolver, el resumen la nombra y no se envía.
    await page.locator('#guardar').click();
    await expect(resumenErrores(page).getByRole('link', {
        name: '«Cable C» no está asociado a Con catálogo. Pedile a quien administra los proveedores que lo asocie, o quitalo de la orden.',
    })).toBeVisible();
    expect(envios).toEqual([]);

    await page.getByRole('button', { name: 'Quitar Cable C' }).click();
    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toContain('ProveedorId=10');
    expect(envios[0].datos).not.toContain('proveedorFijo');
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('asociar en el lugar (S-07): con permiso, el producto se agrega a los del proveedor sin dejar la orden', async ({ page }) => {
    const { asociaciones, envios, errores } = await montarPantallaAlta(page, { asociar: true });
    await agregar(page, 'Cable C', '2', '300');
    await page.getByRole('button', { name: 'Elegir otro proveedor' }).click();
    await buscarProveedor(page, 'marta', 'Con catálogo');
    await expect(linea(page, 3)).toHaveAttribute('data-oc-no-asociado', '');

    // Desde la línea: confirma, manda el pedido con el token y la marca se va; la orden sigue igual.
    await linea(page, 3).getByRole('button', { name: 'Agregarlo a sus productos: Cable C' }).click();
    await expect(dialogoConfirmar(page)).toBeVisible();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Agregarlo a los productos del proveedor');
    await expect(page.locator('#confirmModalBody')).toHaveText('«Cable C» va a quedar entre los productos de Con catálogo. La orden sigue como está y todavía no se guarda.');
    await page.locator('#confirmModalAction').click();
    await expect.poll(() => asociaciones.length).toBe(1);
    const datos = new URLSearchParams(asociaciones[0]);
    expect(Object.fromEntries(datos)).toMatchObject({ proveedorId: '10', productoId: '3', __RequestVerificationToken: 't' });
    await expect(linea(page, 3)).not.toHaveAttribute('data-oc-no-asociado');
    await expect(page.locator('[data-feedback-title]')).toHaveText('Producto agregado al proveedor');
    await expect(page.getByRole('spinbutton', { name: 'Cantidad de Cable C' })).toBeFocused();
    expect(page.url()).toBe(`${ORIGIN}/`);
    await expect(page.locator('#lbl-productos')).toHaveText('1 · 2 unidades');

    // Desde el buscador de productos: el producto que no es del proveedor se agrega a los suyos y queda elegido para seguir.
    await page.locator('#inp-buscar-producto').fill('enchufe');
    await expect(page.locator('.oc-dropdown__aviso')).toContainText('Hay productos que coinciden, pero no están asociados a Con catálogo:');
    await page.getByRole('button', { name: 'Agregarlo a sus productos y seguir: Enchufe D' }).click();
    await page.locator('#confirmModalAction').click();
    await expect.poll(() => asociaciones.length).toBe(2);
    await expect(page.locator('#inp-buscar-producto')).toHaveValue('Enchufe D');
    await expect(page.locator('#inp-cantidad')).toBeFocused();

    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(errores).toEqual([]);
});

test('asociar en el lugar (S-07): un proveedor que termina en punto (S.R.L.) no lleva otro en los avisos', async ({ page }) => {
    const { asociaciones } = await montarPantallaAlta(page, { asociar: true });
    await agregar(page, 'Cable C', '2', '300');
    await page.getByRole('button', { name: 'Elegir otro proveedor' }).click();
    await buscarProveedor(page, 'luis', 'Ferretería Sur');
    await expect(linea(page, 3)).toContainText('No está asociado a Ferretería Sur S.R.L.');
    await expect(linea(page, 3)).not.toContainText('S.R.L..');

    await linea(page, 3).getByRole('button', { name: 'Agregarlo a sus productos: Cable C' }).click();
    await expect(page.locator('#confirmModalBody')).toHaveText('«Cable C» va a quedar entre los productos de Ferretería Sur S.R.L. La orden sigue como está y todavía no se guarda.');
    await page.locator('#confirmModalAction').click();
    await expect.poll(() => asociaciones.length).toBe(1);
    await expect(page.locator('[data-feedback-title]')).toHaveText('Producto agregado al proveedor');
});

test('asociar en el lugar (S-07): si el servidor no puede, lo dice y la orden queda como estaba', async ({ page }) => {
    const { asociaciones, envios } = await montarPantallaAlta(page, { asociar: true, asociarFalla: true });
    await agregar(page, 'Cable C', '2', '300');
    await page.getByRole('button', { name: 'Elegir otro proveedor' }).click();
    await buscarProveedor(page, 'con', 'Con catálogo');

    await linea(page, 3).getByRole('button', { name: 'Agregarlo a sus productos: Cable C' }).click();
    await page.locator('#confirmModalAction').click();
    await expect.poll(() => asociaciones.length).toBe(1);
    await expect(page.locator('[data-feedback-title]')).toHaveText('No se agregó el producto');
    expect(await texto(page, '[data-feedback-message]')).toBe('No se pudo agregar el producto a los del proveedor. Probá de nuevo en un momento.');
    await expect(linea(page, 3)).toHaveAttribute('data-oc-no-asociado', '');
    await expect(page.locator('#lbl-productos')).toHaveText('1 · 2 unidades');
    expect(envios).toEqual([]);
});

test('resumen de errores (OC-14): sin proveedor y sin productos, todo junto y con un enlace a cada campo', async ({ page }) => {
    const { envios, errores } = await montarPantallaAlta(page, { fijo: false });
    await page.locator('#guardar').click();

    await expect(resumenErrores(page)).toBeFocused();
    await expect(resumenErrores(page)).toContainText('Hay 2 datos para revisar:');
    await resumenErrores(page).getByRole('link', { name: 'Proveedor: completalo.' }).click();
    await expect(page.getByLabel('Proveedor', { exact: true })).toBeFocused();
    await resumenErrores(page).getByRole('link', { name: 'Agregá al menos un producto a la orden: buscalo por nombre o código.' }).click();
    await expect(page.locator('#inp-buscar-producto')).toBeFocused();
    // Cantidad y precio para agregar no son de la orden (form="oc-agregar"): no entran en el resumen.
    await expect(resumenErrores(page).getByRole('link')).toHaveCount(2);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('costo (A-4): sin el costo del servidor, el buscador no lo muestra y el precio se escribe', async ({ page }) => {
    const sinCosto = PRODUCTOS.map(({ precioCompra, ...resto }) => resto);
    const { envios } = await montarPantallaAlta(page, { productos: sinCosto });
    await page.locator('#inp-buscar-producto').fill('cable a');
    await expect(page.getByRole('option', { name: /Cable A/ })).toBeVisible();
    await expect(page.locator('.oc-option__precio')).toHaveCount(0);
    await page.locator('#inp-buscar-producto').press('Enter');
    await expect(page.locator('#inp-precio')).toHaveValue('');

    await page.locator('#inp-precio').fill('950');
    await page.locator('#btn-agregar').click();
    await expect(page.locator('input[name="Detalles[0].PrecioUnitario"]')).toHaveValue('950,00');
    await page.locator('#guardar').click();
    await expect.poll(() => envios.length).toBe(1);
});

test('aviso al salir (P-05): con productos cargados, «Cancelar» y la ruta preguntan; confirmar sale', async ({ page }) => {
    const { errores } = await montarPantallaAlta(page);
    const nativos = [];
    page.on('dialog', (d) => { nativos.push(d.type()); d.dismiss(); });
    expect(await avisaAlCerrar(page)).toBe(false);

    await agregar(page, 'Cable A', '2', '1000');
    expect(await avisaAlCerrar(page)).toBe(true);

    for (const nombre of ['Cancelar', 'Órdenes de compra']) {
        await page.getByRole('link', { name: nombre, exact: true }).click();
        await expect(dialogoConfirmar(page)).toBeVisible();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Salir sin guardar');
        await expect(page.locator('#confirmModalBody')).toHaveText('La orden tiene 1 producto cargado y todavía no se guardó. Si salís ahora, se pierde.');
        await expect(page.locator('#confirmModalAction')).toHaveText('Salir sin guardar');
        // «Seguir editando» no sale ni pierde nada.
        await page.locator('#confirmModal [data-confirm-modal-cancelar]').click();
        await expect(dialogoConfirmar(page)).toBeHidden();
        expect(page.url()).toBe(`${ORIGIN}/`);
        await expect(page.locator('#lbl-productos')).toHaveText('1 · 2 unidades');
    }
    await expect(page.locator('#confirmModal [data-confirm-modal-cancelar]')).toHaveText('Seguir editando');

    // Corregir una línea o cambiar de proveedor no apaga el aviso.
    await page.getByRole('spinbutton', { name: 'Cantidad de Cable A' }).fill('3');
    await page.getByRole('button', { name: 'Elegir otro proveedor' }).click();
    await buscarProveedor(page, 'con', 'Con catálogo');
    expect(await avisaAlCerrar(page)).toBe(true);

    await page.getByRole('link', { name: 'Cancelar', exact: true }).click();
    await expect(page.locator('#confirmModalBody')).toHaveText('La orden tiene 1 producto cargado y todavía no se guardó. Si salís ahora, se pierde.');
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

test('aviso al salir (P-05): sin permiso para asociar, «Asociarlos desde el proveedor» abre en otra pestaña', async ({ page }) => {
    await montarAlta(page);
    await elegirProveedor(page, 10);
    await page.locator('#inp-buscar-producto').fill('cable');
    const enlace = page.getByRole('link', { name: /Asociarlos desde el proveedor/ });
    await expect(enlace).toHaveAttribute('target', '_blank');
    await expect(enlace).toHaveAttribute('rel', 'noopener');
    await expect(enlace).toHaveAccessibleName('Asociarlos desde el proveedor (se abre en otra pestaña)');
});

test('fecha de emisión (P-18): acepta días pasados hasta el 01/01/2000 y lo que no entra se avisa junto al campo y en el resumen', async ({ page }) => {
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
    // OC-14: el foco va al resumen, que lleva al campo.
    await expect(resumenErrores(page)).toBeFocused();
    await resumenErrores(page).getByRole('link', { name: 'La fecha de emisión debe estar entre el 01/01/2000 y hoy.' }).click();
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
    await elegirProveedor(page, 10);
    await page.locator('#inp-buscar-producto').fill('cable');
    const tamano = (selector) => page.locator(selector).first().evaluate((el) => getComputedStyle(el).fontSize);
    expect(await tamano('.oc-option__nombre')).toBe('16px');
    expect(await tamano('.oc-option__dato')).toBe('14px');
    expect(await tamano('.oc-option__precio')).toBe('14px');
    expect(await tamano('.oc-dropdown__aviso')).toBe('14px');
});
