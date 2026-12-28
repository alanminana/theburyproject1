// @ts-check
/**
 * P0-1 (auditoría frontend 2026-12-18) — el modal "Editar producto" no debe enviar el costo real en 0.
 *
 * Defecto: producto-precio-calculo.js recalculaba el costo real (y el oculto name="PrecioCompra") al ver que el modal
 * perdía la clase 'hidden'; desde que el modal es un <dialog> abierto con showModal() esa clase no cambia, el
 * recálculo nunca corría y guardar solo la descripción persistía PrecioCompra = 0.
 * Contrato verificado acá, con los dos scripts reales (producto-editar-modal.js + producto-precio-calculo.js):
 *   - al abrir, el oculto y el "costo real" visible muestran el costo guardado (compra con IVA + gastos);
 *   - guardar sin tocar importes envía PrecioCompra = costo guardado y la compra con IVA descompuesta;
 *   - cambiar un gasto recalcula el costo enviado;
 *   - reabrir con otro producto no arrastra el costo del anterior;
 *   - el precio final cargado no se pisa al abrir;
 *   - con venta bajo el costo, el margen negativo calculado al abrir no bloquea el guardado (B8: se advierte, no se
 *     impide; revisión Codex): los campos de margen de la vista no llevan min="0".
 * El servidor además resuelve el costo desde sus componentes (ProductoController.ResolverCostoReal).
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js producto-editar-costo-real
 * Contra los JS anteriores (debe fallar):  $env:EDITAR_MODAL_JS = "ruta\viejo-editar.js"; $env:PRECIO_CALCULO_JS = "ruta\viejo-calculo.js"
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const JS_DIR = path.join(__dirname, '..', 'wwwroot', 'js');
const EDITAR_JS = process.env.EDITAR_MODAL_JS || path.join(JS_DIR, 'producto-editar-modal.js');
const CALCULO_JS = process.env.PRECIO_CALCULO_JS || path.join(JS_DIR, 'producto-precio-calculo.js');

// Sección de precios con los ids y names reales de Views/Catalogo/_ProductoFormulario.cshtml (modo edición).
const PRECIOS = `
<input id="prod-edit-precioCompra" name="PrecioCompraTotalConIva" type="number" step="0.01" min="0">
<select id="prod-edit-porcentajeIVACompra" name="PorcentajeIVACompra">
  <option value="0">0</option><option value="10.5">10,5</option><option value="21">21</option><option value="27">27</option>
</select>
<input id="prod-edit-precioCompraSinIva" type="text" readonly>
<input id="prod-edit-ivaCompraImporte" type="text" readonly>
<input id="prod-edit-costoEnvio" name="CostoEnvio" type="number" step="0.01" min="0" value="0">
<input id="prod-edit-percepcionesCompra" name="PercepcionesCompra" type="number" step="0.01" min="0" value="0">
<input id="prod-edit-otrosCostosCompra" name="OtrosCostosCompra" type="number" step="0.01" min="0" value="0">
<input id="prod-edit-costoRealFinal" type="text" readonly>
<input type="hidden" id="prod-edit-precioCompraRealFinal" name="PrecioCompra" value="0">
<input id="prod-edit-margenPorcentaje" name="MargenPorcentaje" type="number" step="0.01" value="0">
<input id="prod-edit-montoGanancia" type="number" step="0.01">
<input id="prod-edit-precioFinal" name="PrecioVenta" type="number" step="0.01" min="0">
<select id="prod-edit-alicuotaIVAId" name="AlicuotaIVAId"><option value="">—</option><option value="1" data-porcentaje="21">21%</option></select>
<input type="hidden" id="prod-edit-porcentajeIVA" name="PorcentajeIVA" value="21">
<input id="prod-edit-ventaSinIva" type="text" readonly>
<input id="prod-edit-ivaVentaImporte" type="text" readonly>`;

const SELECTS = {
    'prod-edit-categoriaId': 'CategoriaId',
    'prod-edit-subcategoriaId': 'SubcategoriaId',
    'prod-edit-marcaId': 'MarcaId',
    'prod-edit-submarcaId': 'SubmarcaId',
    'prod-edit-maxCuotasSinInteres': 'MaxCuotasSinInteres',
};

function html() {
    const src = fs.readFileSync(EDITAR_JS, 'utf8');
    const enPrecios = new Set([...PRECIOS.matchAll(/id="(prod-edit-[^"]+)"/g)].map(m => m[1]));
    const ids = [...new Set([...src.matchAll(/(?:el\(|id: )'(prod-edit-[A-Za-z0-9_-]+)'/g)].map(m => m[1]), ...Object.keys(SELECTS))]
        .filter(id => !enPrecios.has(id));
    const campos = ids.map(id => {
        if (SELECTS[id]) return `<select id="${id}" name="${SELECTS[id]}"></select>`;
        if (id === 'prod-edit-activo') return `<input id="${id}" name="Activo" type="checkbox">`;
        if (id === 'prod-edit-caracteristicas-body') return `<table><tbody id="${id}"></tbody></table>`;
        if (id === 'prod-edit-validation-summary' || id === 'prod-edit-precio-contexto-texto') return '';
        if (id.endsWith('-count') || id.endsWith('-texto')) return `<span id="${id}"></span>`;
        return `<input id="${id}" name="${id.replace('prod-edit-', '')}" value="">`;
    }).join('\n');
    return `<!doctype html><html><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>
<button type="button" data-prod-edit-id="7">Editar 7</button>
<button type="button" data-prod-edit-id="8">Editar 8</button>
<button type="button" data-prod-edit-id="9">Editar 9</button>
<button type="button" data-prod-edit-id="10">Editar 10</button>
<dialog id="modal-editar-producto">
  <div id="prod-edit-validation-summary" class="hidden"><span id="prod-edit-validation-text"></span></div>
  <form id="form-editar-producto" method="post" action="/Producto/EditAjax/0">
    ${campos}
    ${PRECIOS}
    <button type="button" data-prod-edit-modal-close>Cerrar</button>
    <button type="submit" id="btn-guardar-producto-edit">Guardar cambios</button>
  </form>
</dialog>
<script>
  window.CatalogoData = { categorias: [{id:1,nombre:'Cat 1'}], marcas: [{id:10,nombre:'Marca 10'}] };
  window.ProductoFormSecciones = { wire: function () { return { abrir: function () {}, mostrarCampo: function () { return false; }, mostrarErrores: function () {}, reiniciar: function () {} }; } };
  window.ProductoCreditoPersonalUI = { renderCards: function () {}, aplicarModo: function () {}, wireModo: function () {} };
</script>
<script src="${ORIGIN}/shared-ui.js"></script>
<script src="${ORIGIN}/inventario-ui.js"></script>
<script src="${ORIGIN}/producto-modal-validacion.js"></script>
<script src="${ORIGIN}/producto-editar-modal.js"></script>
<script src="${ORIGIN}/producto-precio-calculo.js"></script>
</body></html>`;
}

const BASE_PRODUCTO = { categoriaId: 1, subcategoriaId: null, marcaId: 10, submarcaId: null, activo: true,
                        alicuotaIVAId: 1, porcentajeIVA: 21, porcentajeIVACompra: 21, stockActual: 3, stockMinimo: 1 };
const PRODUCTOS = {
    // Sin gastos: compra con IVA = costo real = 1000.
    7: { ...BASE_PRODUCTO, id: 7, rowVersion: 'AAAA', codigo: 'P7', nombre: 'Producto 7', precioCompra: 1000, precioVenta: 1500,
         costoEnvio: 0, percepcionesCompra: 0, otrosCostosCompra: 0 },
    // Con gastos: costo real 1240 = compra 1200 + envío 15 + percepciones 10 + otros 15.
    8: { ...BASE_PRODUCTO, id: 8, rowVersion: 'BBBB', codigo: 'P8', nombre: 'Producto 8', precioCompra: 1240, precioVenta: 1860,
         costoEnvio: 15, percepcionesCompra: 10, otrosCostosCompra: 15 },
    // Venta bajo el costo (permitida con advertencia): el margen calculado al abrir es negativo.
    9: { ...BASE_PRODUCTO, id: 9, rowVersion: 'CCCC', codigo: 'P9', nombre: 'Producto 9', precioCompra: 1000, precioVenta: 900,
         costoEnvio: 0, percepcionesCompra: 0, otrosCostosCompra: 0 },
    // Sin costo cargado (0 = «Sin costo», como los importados con DEC-02): la ganancia no se conoce.
    10: { ...BASE_PRODUCTO, id: 10, rowVersion: 'DDDD', codigo: 'P10', nombre: 'Producto 10', precioCompra: 0, precioVenta: 50000,
          costoEnvio: 0, percepcionesCompra: 0, otrosCostosCompra: 0 },
};

/** @param {import('playwright/test').Page} page */
async function preparar(page) {
    /** @type {{url: string, body: string}[]} */
    const posts = [];
    await page.route(ORIGIN + '/**', async route => {
        const req = route.request();
        const p = new URL(req.url()).pathname;
        if (p === '/') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html() });
        if (p === '/producto-editar-modal.js') return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: fs.readFileSync(EDITAR_JS, 'utf8') });
        if (p === '/producto-precio-calculo.js') return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: fs.readFileSync(CALCULO_JS, 'utf8') });
        if (p === '/shared-ui.js' || p === '/inventario-ui.js' || p === '/producto-modal-validacion.js') {
            return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: fs.readFileSync(path.join(JS_DIR, p.slice(1)), 'utf8') });
        }
        if (req.method() === 'POST') {
            posts.push({ url: p, body: req.postData() || '' });
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify({ success: true, message: 'ok', entity: { nombre: 'Producto', activo: true } }) });
        }
        const m = p.match(/^\/Producto\/(GetJson|GetSubcategorias|GetSubmarcas)\/(\d+)$/);
        if (!m) return route.fulfill({ status: 404, body: '' });
        const json = m[1] === 'GetJson' ? PRODUCTOS[Number(m[2])] : [];
        return route.fulfill({ contentType: 'application/json', body: JSON.stringify(json) });
    });
    await page.goto(ORIGIN + '/');
    return posts;
}

/** Valor enviado para un campo del multipart, o undefined si la clave no viajó. */
function campo(body, name) {
    const m = body.match(new RegExp('name="' + name + '"\\r?\\n\\r?\\n([^\\r\\n]*)'));
    return m ? m[1] : undefined;
}

const abrir = async (page, id) => {
    await page.click(`[data-prod-edit-id="${id}"]`);
    await expect(page.locator('#modal-editar-producto')).toHaveJSProperty('open', true);
};
const guardar = async page => {
    await expect(page.locator('#btn-guardar-producto-edit')).toBeEnabled();
    await page.click('#btn-guardar-producto-edit');
    await expect(page.locator('#modal-editar-producto')).toHaveJSProperty('open', false);
};
const oculto = page => page.locator('#prod-edit-precioCompraRealFinal');
const costoVisible = page => page.locator('#prod-edit-costoRealFinal');

test.describe('Editar producto: el costo real no se pierde (P0-1)', () => {
    test('al abrir, el oculto y el costo real visible reflejan el costo guardado', async ({ page }) => {
        await preparar(page);
        await abrir(page, 7);
        await expect(oculto(page)).toHaveValue('1000.00');
        await expect(costoVisible(page)).toHaveValue('1.000,00');
        await expect(page.locator('#prod-edit-precioCompra')).toHaveValue('1000.00');
    });

    test('guardar sin tocar importes envía el costo guardado, no 0', async ({ page }) => {
        const posts = await preparar(page);
        await abrir(page, 7);
        await page.fill('#prod-edit-descripcion', 'Solo cambia la descripción');
        await guardar(page);
        expect(posts).toHaveLength(1);
        expect(campo(posts[0].body, 'PrecioCompra')).toBe('1000.00');
        expect(campo(posts[0].body, 'PrecioCompraTotalConIva')).toBe('1000.00');
        expect(campo(posts[0].body, 'PrecioVenta')).toBe('1500');
    });

    test('con gastos: descompone la compra con IVA y cambiar un gasto recalcula el costo enviado', async ({ page }) => {
        const posts = await preparar(page);
        await abrir(page, 8);
        await expect(page.locator('#prod-edit-precioCompra')).toHaveValue('1200.00');
        await expect(oculto(page)).toHaveValue('1240.00');
        await expect(costoVisible(page)).toHaveValue('1.240,00');

        await page.fill('#prod-edit-costoEnvio', '25');
        await expect(oculto(page)).toHaveValue('1250.00');
        await guardar(page);
        expect(campo(posts[0].body, 'PrecioCompra')).toBe('1250.00');
        expect(campo(posts[0].body, 'CostoEnvio')).toBe('25');
        expect(campo(posts[0].body, 'PrecioCompraTotalConIva')).toBe('1200.00');
    });

    test('reabrir con otro producto no arrastra el costo del anterior', async ({ page }) => {
        const posts = await preparar(page);
        await abrir(page, 7);
        await expect(oculto(page)).toHaveValue('1000.00');
        await page.click('[data-prod-edit-modal-close]');
        await expect(page.locator('#modal-editar-producto')).toHaveJSProperty('open', false);

        await abrir(page, 8);
        await expect(oculto(page)).toHaveValue('1240.00');
        await expect(costoVisible(page)).toHaveValue('1.240,00');
        await guardar(page);
        expect(campo(posts[0].body, 'PrecioCompra')).toBe('1240.00');
    });

    test('abrir no pisa el precio final cargado: deriva la ganancia desde él', async ({ page }) => {
        await preparar(page);
        await abrir(page, 8);
        await expect(oculto(page)).toHaveValue('1240.00');
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('1860');
        await expect(page.locator('#prod-edit-montoGanancia')).toHaveValue('620.00');
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('50.00');
    });

    test('venta bajo el costo: el margen negativo calculado al abrir no bloquea el guardado', async ({ page }) => {
        const posts = await preparar(page);
        await abrir(page, 9);
        await expect.poll(async () => Number(await page.locator('#prod-edit-margenPorcentaje').inputValue())).toBeLessThan(0);
        expect(await page.locator('#form-editar-producto').evaluate(f => /** @type {HTMLFormElement} */ (f).checkValidity())).toBe(true);
        await page.fill('#prod-edit-descripcion', 'Solo cambia la descripción');
        await guardar(page);
        expect(posts).toHaveLength(1);
        expect(campo(posts[0].body, 'PrecioCompra')).toBe('1000.00');
        expect(campo(posts[0].body, 'PrecioVenta')).toBe('900');
    });

    test('sin costo cargado: no muestra el precio como ganancia y cargar el costo después no cambia el precio', async ({ page }) => {
        const posts = await preparar(page);
        await abrir(page, 10);
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('50000');
        await expect(page.locator('#prod-edit-montoGanancia')).toHaveValue('');
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('');
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveAttribute('placeholder', 'Sin costo');

        // Tecla por tecla, como un usuario, y saliendo del campo: el precio no se mueve en ningún paso.
        await page.locator('#prod-edit-precioCompra').fill('');
        await page.locator('#prod-edit-precioCompra').pressSequentially('30000');
        await page.locator('#prod-edit-precioCompra').press('Tab');
        await expect(oculto(page)).toHaveValue('30000.00');
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('50000');
        await expect(page.locator('#prod-edit-montoGanancia')).toHaveValue('20000.00');
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('66.67');
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveAttribute('placeholder', '');

        // Con el costo ya conocido, el % vuelve a mandar.
        await page.fill('#prod-edit-margenPorcentaje', '50');
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('45000.00');
        await page.fill('#prod-edit-precioFinal', '50000');
        await guardar(page);
        expect(campo(posts[0].body, 'PrecioCompra')).toBe('30000.00');
        expect(campo(posts[0].body, 'PrecioVenta')).toBe('50000');
    });

    test('después de un producto sin costo, en otro con costo vuelve a mandar el margen', async ({ page }) => {
        await preparar(page);
        await abrir(page, 10);
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('');
        await page.click('[data-prod-edit-modal-close]');
        await expect(page.locator('#modal-editar-producto')).toHaveJSProperty('open', false);

        await abrir(page, 7);
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('50.00');
        await page.locator('#prod-edit-precioCompra').fill('');
        await page.locator('#prod-edit-precioCompra').pressSequentially('1200');
        await page.locator('#prod-edit-precioCompra').press('Tab');
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('1800.00');
    });

    test('con costo: borrar el margen y escribir otro no lo reescribe mientras se tipea', async ({ page }) => {
        await preparar(page);
        await abrir(page, 7);
        await expect(page.locator('#prod-edit-margenPorcentaje')).toHaveValue('50.00');
        const margen = page.locator('#prod-edit-margenPorcentaje');
        await margen.click();
        await margen.press('Control+A');
        await margen.press('Backspace');
        await expect(margen).toHaveValue('');
        await margen.pressSequentially('-10');
        await expect(margen).toHaveValue('-10');
        await margen.press('Tab');
        await expect(page.locator('#prod-edit-precioFinal')).toHaveValue('900.00');
        await expect(page.locator('#prod-edit-montoGanancia')).toHaveValue('-100.00');
    });

    // Alta y edición comparten el formulario (_ProductoFormulario, S-07): un solo campo con el id de cada modo.
    test('la vista no limita el margen a 0, ni en el alta ni en la edición', () => {
        const leer = (archivo) => fs.readFileSync(path.join(__dirname, '..', ...archivo), 'utf8');
        const vista = leer(['Views', 'Catalogo', '_ProductoFormulario.cshtml']);
        const ids = leer(['ViewModels', 'ProductoFormularioVista.cs']);
        for (const id of ['modal-margenPorcentaje', 'prod-edit-margenPorcentaje']) {
            expect(ids, id).toContain('Ganancia = "' + id + '"');
        }
        const tag = vista.match(/<input[^>]*\sid="@ids\.Ganancia"[^>]*>/);
        expect(tag).not.toBeNull();
        expect(/** @type {RegExpMatchArray} */ (tag)[0]).not.toMatch(/\smin=/);
    });
});
