// @ts-check
/**
 * Alta de producto (wwwroot/js/producto-crear-modal.js): «Requiere número de serie» toma por defecto el
 * «Control de serie por defecto» de la categoría o de la subcategoría elegida (la vista publica los ids que lo
 * tienen en data-categorias-control-serie) y el usuario puede cambiarlo antes de guardar.
 *
 * No necesita app, base de datos ni Docker: carga el JS real en una página sintética y responde cada pedido
 * HTTP con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js e2e-js/producto-alta-control-serie.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const JS_DIR = path.join(__dirname, '..', 'wwwroot', 'js');

// Categoría 1 con control de serie y 2 sin; de las subcategorías de 2, la 5 lo tiene y la 6 no.
const CON_CONTROL_SERIE = [1, 5];
const SUBCATEGORIAS = { 1: [{ id: 4, nombre: 'Sub 4' }], 2: [{ id: 5, nombre: 'Sub 5' }, { id: 6, nombre: 'Sub 6' }] };

function autocomplete(nombre, campo) {
    return `<div class="autocomplete-erp" id="ac-${nombre}">
      <input type="text" id="ac-${nombre}-input" autocomplete="off">
      <button type="button" id="ac-${nombre}-clear" class="hidden">x</button>
      <input type="hidden" name="${campo}" id="modal-${nombre}Id">
      <div id="ac-${nombre}-dropdown" class="hidden"></div>
    </div>`;
}

function html() {
    return `<!doctype html><html><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>
<button type="button" id="abrir">Nuevo producto</button>
<dialog id="modal-nuevo-producto">
  <form id="form-nuevo-producto" method="post" action="/Producto/CreateAjax">
    <div id="modal-validation-summary" class="hidden"><p id="modal-validation-text"></p></div>
    <input name="Codigo" value=""><input name="Nombre" value="">
    ${autocomplete('categoria', 'CategoriaId')}
    <select name="SubcategoriaId" id="modal-subcategoriaId"><option value="">Seleccionar subcategoría</option></select>
    ${autocomplete('marca', 'MarcaId')}
    <select name="SubmarcaId" id="modal-submarcaId"><option value="">Seleccionar submarca</option></select>
    <input name="PrecioCompra" value="100"><input name="PrecioVenta" value="150">
    <input id="prod-create-RequiereNumeroSerie" name="RequiereNumeroSerie" type="checkbox" value="true"
           data-categorias-control-serie="${JSON.stringify(CON_CONTROL_SERIE)}">
    <table><tbody id="modal-caracteristicas-body"></tbody></table><span id="modal-caracteristicas-count"></span>
    <button type="button" data-catalogo-modal-close="producto">Cancelar</button>
    <button type="submit" id="btn-guardar-producto">Guardar Producto</button>
  </form>
</dialog>
<script>
  window.CatalogoData = { categorias: [{ id: 1, nombre: 'Electrónica' }, { id: 2, nombre: 'Hogar' }],
                          marcas: [{ id: 10, nombre: 'Marca 10' }] };
  window.ProductoFormSecciones = { wire: function () { return { abrir: function () {}, mostrarCampo: function () { return false; }, mostrarErrores: function () {}, reiniciar: function () {} }; } };
  window.ProductoCreditoPersonalUI = { renderCards: function () {}, aplicarModo: function () {}, wireModo: function () {} };
</script>
<script src="${ORIGIN}/shared-ui.js"></script>
<script src="${ORIGIN}/inventario-ui.js"></script>
<script src="${ORIGIN}/producto-modal-validacion.js"></script>
<script src="${ORIGIN}/producto-crear-modal.js"></script>
<script src="${ORIGIN}/harness-abrir.js"></script>
</body></html>`;
}

/** @param {import('playwright/test').Page} page */
async function preparar(page) {
    /** @type {string[]} */
    const posts = [];
    await page.route(ORIGIN + '/**', async route => {
        const req = route.request();
        const p = new URL(req.url()).pathname;
        const js = body => route.fulfill({ contentType: 'text/javascript; charset=utf-8', body });
        if (p === '/') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html() });
        if (p === '/harness-abrir.js') return js("document.getElementById('abrir').addEventListener('click', function () { ProductoModal.open(); });");
        if (/^\/[a-z-]+\.js$/.test(p)) return js(fs.readFileSync(path.join(JS_DIR, p.slice(1)), 'utf8'));
        if (req.method() === 'POST') {
            posts.push(req.postData() || '');
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify({ success: true, entity: { id: 99 } }) });
        }
        if (p === '/Producto/CreditoPersonalCandidatosJson') return route.fulfill({ contentType: 'application/json', body: '{"cuotas":[]}' });
        const m = p.match(/^\/Producto\/(GetSubcategorias|GetSubmarcas)\/(\d+)$/);
        if (!m) return route.fulfill({ status: 404, body: '' });
        const items = m[1] === 'GetSubcategorias' ? SUBCATEGORIAS[Number(m[2])] || [] : [];
        return route.fulfill({ contentType: 'application/json', body: JSON.stringify(items) });
    });
    await page.goto(ORIGIN + '/');
    await page.click('#abrir');
    return posts;
}

/** Elige una opción del autocompletado como lo hace el usuario (escribir y tocar la sugerencia). */
async function elegir(page, nombre, texto, id) {
    await page.fill(`#ac-${nombre}-input`, texto);
    await page.click(`#ac-${nombre}-dropdown button[data-ac-value="${id}"]`);
    await expect(page.locator(`#modal-${nombre}Id`)).toHaveValue(String(id));
}

/** Valor enviado para un campo del multipart, o undefined si la clave no viajó. */
function campo(body, name) {
    const m = body.match(new RegExp('name="' + name + '"\\r?\\n\\r?\\n([^\\r\\n]*)'));
    return m ? m[1] : undefined;
}

const casilla = page => page.locator('#prod-create-RequiereNumeroSerie');

test.describe('Alta de producto: número de serie según la categoría', () => {
    test('la categoría propone el valor: con control de serie se marca, sin él se desmarca', async ({ page }) => {
        await preparar(page);
        await expect(casilla(page)).not.toBeChecked();
        await elegir(page, 'categoria', 'Elec', 1);
        await expect(casilla(page)).toBeChecked();
        await elegir(page, 'categoria', 'Hog', 2);
        await expect(casilla(page)).not.toBeChecked();
        await page.click('#ac-categoria-clear');
        await expect(casilla(page)).not.toBeChecked();
    });

    test('una subcategoría con control de serie lo propone aunque la categoría no lo tenga', async ({ page }) => {
        await preparar(page);
        await elegir(page, 'categoria', 'Hog', 2);
        const sub = page.locator('#modal-subcategoriaId');
        await expect(sub.locator('option')).toHaveCount(3);
        await sub.selectOption('5');
        await expect(casilla(page)).toBeChecked();
        await sub.selectOption('6');
        await expect(casilla(page)).not.toBeChecked();
        await sub.selectOption('');
        await expect(casilla(page)).not.toBeChecked();
    });

    test('lo propuesto se puede cambiar y se envía lo que quedó marcado', async ({ page }) => {
        const posts = await preparar(page);
        await page.fill('#form-nuevo-producto [name="Codigo"]', 'P1');
        await page.fill('#form-nuevo-producto [name="Nombre"]', 'Producto 1');
        await elegir(page, 'marca', 'Marca', 10);
        await elegir(page, 'categoria', 'Elec', 1);
        await casilla(page).uncheck();
        await page.click('#btn-guardar-producto');
        await expect.poll(() => posts.length).toBe(1);
        expect(campo(posts[0], 'RequiereNumeroSerie')).toBeUndefined();

        // Al reabrir no queda nada de la carga anterior: ni la casilla ni la categoría oculta (que la propuso).
        await page.click('#abrir');
        await expect(casilla(page)).not.toBeChecked();
        await expect(page.locator('#modal-categoriaId')).toHaveValue('');
        await expect(page.locator('#modal-marcaId')).toHaveValue('');
        await page.fill('#form-nuevo-producto [name="Codigo"]', 'P2');
        await page.fill('#form-nuevo-producto [name="Nombre"]', 'Producto 2');
        await elegir(page, 'marca', 'Marca', 10);
        await elegir(page, 'categoria', 'Hog', 2);
        await casilla(page).check();
        await page.click('#btn-guardar-producto');
        await expect.poll(() => posts.length).toBe(2);
        expect(campo(posts[1], 'RequiereNumeroSerie')).toBe('true');
        expect(campo(posts[1], 'CategoriaId')).toBe('2');
    });
});
