// @ts-check
/**
 * Proveedores, tanda 6 — los paneles «Nuevo proveedor» y «Editar proveedor» como <dialog> lateral (PRV-08 a PRV-12, P-14).
 *
 * Sin app ni base: los parciales reales (_ProveedorModales y _ProveedorFormFields, con las expresiones Razor reemplazadas por
 * valores fijos), el confirmador compartido y los scripts reales del módulo, en una página sintética con CSP estricta. Las
 * respuestas de GetEditData, CreateAjax y EditAjax salen de page.route.
 *
 * Cubre: abrir y cerrar con Esc, la vuelta del foco y el fondo inerte; el descarte con cambios (también con Esc repetido); abrir
 * en cada sección; el buscador de productos dentro del diálogo, en la capa superior; el CUIT; los errores del servidor; la ficha
 * al guardar un proveedor nuevo y el resumen de cada plegable en una línea.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js proveedor-panel
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/^\uFEFF/, '');
const sinComentarios = (texto) => texto.replace(/@\*[\s\S]*?\*@/g, '');
const json = (valor) => JSON.stringify(valor).replace(/</g, '\\u003c');

const CATEGORIAS = [['1', 'Calefacción'], ['2', 'Cocina'], ['3', 'Iluminación']];
const MARCAS = [['1', 'Longvie'], ['2', 'Orbis'], ['3', 'Philips']];
// El resumen nombra lo elegido en el orden del catálogo: los primeros, cortos, entran en cualquier ancho y con cualquier letra.
const PRODUCTOS = [
    { id: 1, codigo: 'E1', nombre: 'Estufa a leña', marca: 'Orbis', categoria: 'Calefacción', marcaId: 2, categoriaId: 1 },
    { id: 2, codigo: 'S2', nombre: 'Salamandra grande', marca: 'Orbis', categoria: 'Calefacción', marcaId: 2, categoriaId: 1 },
    { id: 3, codigo: 'C3', nombre: 'Calefactor tiro balanceado', marca: 'Longvie', categoria: 'Calefacción', marcaId: 1, categoriaId: 1 },
    { id: 4, codigo: 'A4', nombre: 'Anafe de dos hornallas', marca: 'Orbis', categoria: 'Cocina', marcaId: 2, categoriaId: 2 },
    { id: 5, codigo: 'H5', nombre: 'Horno eléctrico empotrable', marca: 'Longvie', categoria: 'Cocina', marcaId: 1, categoriaId: 2 },
    { id: 6, codigo: 'L6', nombre: 'Lámpara de pie regulable', marca: 'Philips', categoria: 'Iluminación', marcaId: 3, categoriaId: 3 },
    { id: 7, codigo: 'T7', nombre: 'Tubo led de dieciocho watts', marca: 'Philips', categoria: 'Iluminación', marcaId: 3, categoriaId: 3 },
    { id: 8, codigo: 'V8', nombre: 'Velador con pantalla de tela', marca: 'Philips', categoria: 'Iluminación', marcaId: 3, categoriaId: 3 },
];
// 30712345671: el verificador coincide (ProveedorService.ValidarVerificadorCuit).
const CUIT_VALIDO = '30712345671';
const EDITAR = {
    id: 7, rowVersion: 'AAAAAAAAB9E=', cuit: CUIT_VALIDO, razonSocial: 'Distribuidora Sur S.A.', nombreFantasia: 'Sur',
    email: 'compras@sur.test', telefono: '0223 400-1234', contacto: 'Ana Pérez', direccion: 'Av. Independencia 1234',
    ciudad: 'Mar del Plata', provincia: 'Buenos Aires', codigoPostal: '7600', aclaraciones: '', activo: true,
    categoriasSeleccionadas: [1], marcasSeleccionadas: [2], productosSeleccionados: [1, 2],
};

/** _ProveedorFormFields real con un prefijo; solo se reemplazan las expresiones Razor. */
function campos(prefijo, { activoPorDefecto, mostrarActivo }) {
    let t = sinComentarios(leer('Views/Proveedor/_ProveedorFormFields.cshtml'));
    t = t.replace(/^@model.*$/m, '').replace(/^@using.*$/gm, '').replace(/^@\{[\s\S]*?^\}/m, '');
    t = t.replace(/@\(p\)/g, prefijo);
    t = t.replace(/<partial name="_ProvinciaOpciones"[^>]*\/>/,
        '<option value="">Sin especificar</option><option value="Buenos Aires">Buenos Aires</option><option value="Córdoba">Córdoba</option>');
    t = t.replace(/@foreach \(var (\w+) in Model\.(Categorias|Marcas)\)\s*\{([\s\S]*?)\n\s*\}/g, (_, v, lista, plantilla) =>
        (lista === 'Categorias' ? CATEGORIAS : MARCAS).map(([id, nombre]) =>
            plantilla.replace(new RegExp(`@${v}\\.Value`, 'g'), id).replace(new RegExp(`@${v}\\.Text`, 'g'), nombre)).join(''));
    t = t.replace(/@if \(Model\.(?:Categorias|Marcas)\.Count > 0\)\s*\{([^{}]*)\}\s*else\s*\{[^{}]*\}/g, '$1');
    t = t.replace(/@if \(Model\.MostrarActivo\)\s*\{([^{}]*)\}\s*else\s*\{([^{}]*)\}/, (_, si, no) => (mostrarActivo ? si : no));
    return t.replace(/@\(Model\.ActivoPorDefecto \? "checked" : null\)/g, activoPorDefecto ? 'checked' : '');
}

/** _ProveedorModales real, con los dos paneles (los valores de camposCrear y camposEditar del parcial). */
function modales() {
    let t = sinComentarios(leer('Views/Proveedor/_ProveedorModales.cshtml'));
    t = t.replace(/^@model.*$/m, '').replace(/^@\{[\s\S]*?^\}/m, '');
    t = t.replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="t">');
    t = t.replace('<partial name="_ProveedorFormFields" model="camposCrear" />', () => campos('crear', { activoPorDefecto: true, mostrarActivo: false }));
    t = t.replace('<partial name="_ProveedorFormFields" model="camposEditar" />', () => campos('editar', { activoPorDefecto: false, mostrarActivo: true }));
    t = t.replace(/@if \(Model\.Puede(?:Crear|Editar)\)\s*\{([^{}]*)\}/g, '$1');
    return t.replace('@Html.Raw(Model.ProductosPickerJson)', () => json(PRODUCTOS));
}

const MODALES = modales();
const CSS = ['tailwind.css', 'palette.css', 'theme-ml.css', 'shared-components.css', 'erp-legible.css',
    'proveedor-module.css', 'proveedor-ficha.css', 'proveedor-panel.css'];
const JS = ['csp-actions.js', 'shared-ui.js', 'proveedor-product-picker.js', 'modal-form-base.js', 'proveedor-module.js',
    'proveedor-crear-modal.js', 'proveedor-editar-modal.js'];

// Los botones que abren los paneles, como los del listado, el menú «Más» y la ficha (data-proveedor-modal-seccion).
const abrir = (texto, atributos) => `<button type="button" data-proveedor-modal-action="open" ${atributos}>${texto}</button>`;
const CUERPO = `
<main>
  ${abrir('Nuevo proveedor', 'id="abrir-alta" data-proveedor-modal="create"')}
  ${abrir('Editar datos', 'id="abrir-edicion" data-proveedor-modal="edit" data-proveedor-id="7"')}
  ${abrir('Editar el contacto', 'data-proveedor-modal="edit" data-proveedor-id="7" data-proveedor-modal-seccion="contacto"')}
  ${abrir('Editar la dirección', 'data-proveedor-modal="edit" data-proveedor-id="7" data-proveedor-modal-seccion="direccion"')}
  ${abrir('Editar los productos', 'data-proveedor-modal="edit" data-proveedor-id="7" data-proveedor-modal-seccion="productos"')}
  <button type="button" id="mas" popovertarget="menu-mas">Más</button>
  <div id="menu-mas" popover>${abrir('Editar proveedor', 'data-proveedor-modal="edit" data-proveedor-id="7"')}</div>
  <button type="button" id="fuera">Fuera del panel</button>
</main>`;

async function montar(page, { respuestaPost = { success: false, errors: { '': ['No se pudo guardar.'] } }, ancho = 1366 } = {}) {
    const posts = [];
    const errores = [];
    const nativos = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await d.dismiss(); });
    await page.setViewportSize({ width: ancho, height: 768 });
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
${CSS.map((c) => `<link rel="stylesheet" href="/css/${c}">`).join('')}</head><body class="bg-slate-950 text-slate-100">
${CUERPO}${MODALES}${sinComentarios(leer('Views/Shared/_ConfirmModal.cshtml'))}
${JS.map((s) => `<script src="/js/${s}"></script>`).join('')}<script src="/js/pagina.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const { pathname } = new URL(req.url());
        if (pathname === '/js/pagina.js') return route.fulfill({ contentType: 'text/javascript', body: 'window.TheBury.ProveedorModule.initIndex();' });
        if (pathname.startsWith('/css/')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${pathname}`) });
        if (pathname.startsWith('/js/')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${pathname}`) });
        if (pathname === '/Proveedor/GetEditData/7') return route.fulfill({ contentType: 'application/json', body: JSON.stringify({ success: true, data: EDITAR }) });
        if (req.method() === 'POST') {
            posts.push({ ruta: pathname, datos: new URLSearchParams(req.postData() || '') });
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify(respuestaPost) });
        }
        if (pathname === '/Proveedor/Details/9') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: '<!doctype html><title>Ficha</title><h1>Ficha del proveedor</h1>' });
        if (pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        return route.fulfill({ status: 404 });
    });
    await page.goto(`${ORIGIN}/`);
    return { posts, errores, nativos };
}

const alta = (page) => page.locator('#modal-crear-proveedor');
const edicion = (page) => page.locator('#modal-editar-proveedor');
const confirmacion = (page) => page.locator('#confirmModal');
const abierto = (locator, valor) => expect(locator).toHaveJSProperty('open', valor);
const plegable = (panel, clave) => panel.locator(`details[data-prov-plegable="${clave}"]`);

/** El texto del resumen de un plegable y si entra en su renglón (sin el corte del navegador). */
const resumen = (locator) => locator.evaluate((el) => ({ texto: el.textContent || '', entra: el.scrollWidth <= el.clientWidth }));
/** Los nombres de «N cosas: a, b, …» (o de «a, b, …»): enteros o el «…» del final. */
const nombresDe = (grupo) => grupo.replace(/^\d+ [^:]+:?\s*/, '').split(', ').filter((n) => n && n !== '…');

/**
 * Abre el alta y espera su foco inicial (la razón social): el panel lo pone en el cuadro siguiente. Sin esperarlo, en una máquina
 * lenta ese foco llega mientras se escribe en otro campo y el texto cae en la razón social (falló en el CI de la PR #498).
 */
async function abrirAlta(page) {
    await page.getByRole('button', { name: 'Nuevo proveedor' }).click();
    await expect(page.locator('#crear-RazonSocial')).toBeFocused();
}

async function abrirEdicion(page, nombre = 'Editar datos') {
    await page.getByRole('button', { name: nombre, exact: true }).click();
    await expect(page.locator('#editar-RazonSocial')).toHaveValue(EDITAR.razonSocial);
    await expect(page.locator('#edit-loading-overlay')).toBeHidden();
}

test('el parcial se arma sin expresiones Razor y los paneles son <dialog> sin role ni aria-modal', async ({ page }) => {
    expect(MODALES).not.toMatch(/@(Model|Html|if|foreach|\(p\)|\{)/);
    const { errores } = await montar(page);
    for (const id of ['modal-crear-proveedor', 'modal-editar-proveedor']) {
        const panel = page.locator(`#${id}`);
        await expect(panel).toHaveJSProperty('tagName', 'DIALOG');
        await expect(panel).not.toHaveAttribute('role', /./);
        await expect(panel).not.toHaveAttribute('aria-modal', /./);
        await abierto(panel, false);
    }
    expect(errores).toEqual([]);
});

test('Nuevo proveedor: abre modal con el foco en la razón social, el fondo inerte, y Esc cierra y devuelve el foco', async ({ page }) => {
    const { errores, nativos } = await montar(page);
    await page.getByRole('button', { name: 'Nuevo proveedor' }).click();
    await abierto(alta(page), true);
    expect(await alta(page).evaluate((d) => d.matches(':modal'))).toBe(true);
    await expect(page.locator('#crear-RazonSocial')).toBeFocused();

    // Fondo inerte: lo de afuera no toma el foco.
    expect(await page.evaluate(() => { document.getElementById('fuera').focus(); return document.activeElement?.id; })).not.toBe('fuera');

    // Sin cambios, Esc cierra sin preguntar y el foco vuelve al botón que lo abrió.
    await page.keyboard.press('Escape');
    await abierto(alta(page), false);
    await abierto(confirmacion(page), false);
    await expect(page.locator('#abrir-alta')).toBeFocused();
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('Editar desde el menú «Más»: carga los datos y al cerrar el foco vuelve a «Más»', async ({ page }) => {
    const { errores } = await montar(page);
    await page.locator('#mas').click();
    await abrirEdicion(page, 'Editar proveedor');
    await expect(page.locator('#menu-mas')).toBeHidden();
    await expect(page.locator('#editar-Contacto')).toHaveValue('Ana Pérez');
    await expect(page.locator('#editar-Activo')).toBeChecked();
    // Sin tocar nada, la cruz cierra sin preguntar.
    await edicion(page).getByRole('button', { name: 'Cerrar sin guardar' }).click();
    await abierto(edicion(page), false);
    await expect(page.locator('#mas')).toBeFocused();
    expect(errores).toEqual([]);
});

test('con cambios, Esc pregunta con verbos claros; Esc repetido no cierra sin preguntar y «Descartar los cambios» cierra', async ({ page }) => {
    const { errores, nativos } = await montar(page);
    await abrirAlta(page);
    await page.locator('#crear-RazonSocial').fill('ACME');

    await page.keyboard.press('Escape');
    await abierto(confirmacion(page), true);
    await expect(page.locator('#confirmModalLabel')).toHaveText('¿Descartar los cambios?');
    await expect(page.locator('#confirmModalBody')).toHaveText('Tenés cambios sin guardar en este proveedor. Si los descartás, se pierden.');
    await expect(page.locator('#confirmModalAction')).toHaveText('Descartar los cambios');
    await expect(confirmacion(page).locator('[data-confirm-modal-cancelar]')).toHaveText('Seguir editando');

    // Esc en la pregunta la cierra; el panel sigue con lo escrito. Otro Esc vuelve a preguntar: no cierra de golpe.
    await page.keyboard.press('Escape');
    await abierto(confirmacion(page), false);
    await abierto(alta(page), true);
    await page.keyboard.press('Escape');
    await abierto(confirmacion(page), true);
    await abierto(alta(page), true);

    await confirmacion(page).getByRole('button', { name: 'Seguir editando' }).click();
    await abierto(confirmacion(page), false);
    await abierto(alta(page), true);
    await expect(page.locator('#crear-RazonSocial')).toHaveValue('ACME');

    await page.keyboard.press('Escape');
    await page.locator('#confirmModalAction').click();
    await abierto(confirmacion(page), false);
    await abierto(alta(page), false);
    await expect(page.locator('#abrir-alta')).toBeFocused();
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

for (const [como, cerrar] of [
    ['la cruz', (page) => alta(page).getByRole('button', { name: 'Cerrar sin guardar' }).click()],
    ['Cancelar', (page) => alta(page).getByRole('button', { name: 'Cancelar' }).click()],
    ['el clic en el fondo', (page) => page.mouse.click(8, 380)],
]) {
    test(`con cambios, ${como} pregunta antes de cerrar; sin cambios cierra`, async ({ page }) => {
        const { errores } = await montar(page);
        await abrirAlta(page);
        await page.locator('#crear-Telefono').fill('0223 555-0000');
        await cerrar(page);
        await abierto(confirmacion(page), true);
        await confirmacion(page).getByRole('button', { name: 'Seguir editando' }).click();
        await abierto(alta(page), true);

        // Volver al valor original no cuenta como cambio.
        await page.locator('#crear-Telefono').fill('');
        await cerrar(page);
        await abierto(alta(page), false);
        await abierto(confirmacion(page), false);
        expect(errores).toEqual([]);
    });
}

test('abrir la edición sin sección: los plegables cerrados, cada uno dice en una línea lo que tiene', async ({ page }) => {
    const { errores } = await montar(page);
    await abrirEdicion(page);
    await expect(page.locator('#editar-RazonSocial')).toBeFocused();
    await expect(edicion(page).locator('details[open]')).toHaveCount(0);

    // Cuántos nombres entran depende del ancho y de la letra: se comprueba que entre y que no corte un nombre por la mitad.
    const direccion = await resumen(plegable(edicion(page), 'direccion').locator('[data-prov-resumen]'));
    expect(direccion.entra).toBe(true);
    const partes = nombresDe(direccion.texto);
    expect(partes[0]).toBe('Av. Independencia 1234');
    for (const parte of partes) expect(['Av. Independencia 1234', 'Mar del Plata', 'Buenos Aires', 'CP 7600']).toContain(parte);

    const compra = await resumen(plegable(edicion(page), 'compra').locator('[data-prov-resumen]'));
    expect(compra.entra).toBe(true);
    const [productos, categorias, marcas] = compra.texto.split(' · ');
    expect(productos).toMatch(/^2 productos: Estufa a leña(, Salamandra grande|, …)$/);
    expect(categorias).toMatch(/^1 categoría(: Calefacción)?$/);
    expect(marcas).toMatch(/^1 marca(: Orbis)?$/);

    await expect(plegable(edicion(page), 'notas').locator('[data-prov-resumen]')).toHaveText('Sur');
    expect(errores).toEqual([]);
});

for (const [seccion, boton, campo, clave] of [
    ['contacto', 'Editar el contacto', '#editar-Contacto', null],
    ['direccion', 'Editar la dirección', '#editar-Direccion', 'direccion'],
    ['productos', 'Editar los productos', '#editar-ProductoBuscar', 'compra'],
]) {
    test(`abrir la edición en la sección «${seccion}»: abierta, a la vista y con el foco en su primer campo`, async ({ page }) => {
        const { errores } = await montar(page, { ancho: 390 });
        await abrirEdicion(page, boton);
        await expect(page.locator(campo)).toBeFocused();
        // Solo se abre el plegable de la sección (el contacto está a la vista, fuera de los plegables).
        await expect(edicion(page).locator('details[open]')).toHaveCount(clave ? 1 : 0);
        if (clave) await expect(plegable(edicion(page), clave)).toHaveAttribute('open', '');
        const cuerpo = await edicion(page).locator('.prov-drawer__body').boundingBox();
        const caja = await page.locator(campo).boundingBox();
        expect(caja.y).toBeGreaterThanOrEqual(cuerpo.y);
        expect(caja.y + caja.height).toBeLessThanOrEqual(cuerpo.y + cuerpo.height);
        expect(errores).toEqual([]);
    });
}

test('el buscador de productos se ve dentro del diálogo, en la capa superior, y Esc cierra solo la lista sin borrar lo escrito', async ({ page }) => {
    const { errores } = await montar(page);
    await abrirAlta(page);
    await plegable(alta(page), 'compra').locator('summary').click();
    const buscador = page.locator('#crear-ProductoBuscar');
    await buscador.fill('Estufa');
    const lista = alta(page).getByRole('listbox');
    await expect(lista).toBeVisible();

    const capa = await page.evaluate(() => {
        const panel = document.getElementById('modal-crear-proveedor');
        const capa = panel.querySelector('.picker-dropdown');
        const opcion = capa.querySelector('[role="option"]');
        const r = opcion.getBoundingClientRect();
        const enElPunto = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return { dentro: panel.contains(capa), capaSuperior: capa.matches(':popover-open'), encima: opcion.contains(enElPunto) };
    });
    expect(capa).toEqual({ dentro: true, capaSuperior: true, encima: true });

    await buscador.press('Escape');
    await expect(lista).toBeHidden();
    await expect(buscador).toHaveValue('Estufa');
    await expect(buscador).toBeFocused();
    await abierto(alta(page), true);
    await abierto(confirmacion(page), false);

    // Con el teclado: elegir no envía el formulario; con el mouse, la lista no se cierra antes de elegir.
    await buscador.fill('');
    await buscador.fill('Estufa');
    await buscador.press('ArrowDown');
    await buscador.press('Enter');
    await page.locator('#crear-ProductoBuscar').fill('Calefactor');
    await alta(page).getByRole('option', { name: /Calefactor tiro balanceado/ }).click();
    await expect(alta(page).locator('.picker-chip')).toHaveCount(2);
    await expect(alta(page).locator('input[type="hidden"][name="ProductosSeleccionados"]')).toHaveCount(2);
    await abierto(alta(page), true);
    expect(errores).toEqual([]);
});

test('el CUIT: solo dígitos al pegar, cuántos faltan y el aviso del dígito verificador', async ({ page }) => {
    const { errores } = await montar(page);
    await abrirAlta(page);
    const cuit = page.locator('#crear-Cuit');
    const ayuda = page.locator('#crear-Cuit-hint');
    await expect(ayuda).toHaveText('11 dígitos, sin guiones.');

    await cuit.fill('3071234');
    await expect(ayuda).toHaveText('Faltan 4 números: son 11, sin guiones.');
    await cuit.fill('30712345679');
    await expect(ayuda).toHaveText('Con esos 10 primeros números, el último tendría que ser 1 y no 9. Revisá que el CUIT esté bien escrito.');
    await expect(ayuda).toHaveClass(/prov-hint--warn/);

    await cuit.fill('');
    await cuit.focus();
    await page.evaluate(() => {
        const datos = new DataTransfer();
        datos.setData('text', '30-71234567-1');
        document.getElementById('crear-Cuit').dispatchEvent(new ClipboardEvent('paste', { clipboardData: datos, bubbles: true, cancelable: true }));
    });
    await expect(cuit).toHaveValue(CUIT_VALIDO);
    await expect(ayuda).toHaveText('CUIT completo.');
    await expect(ayuda).not.toHaveClass(/prov-hint--warn/);
    expect(errores).toEqual([]);
});

test('los errores del servidor: arriba y junto a cada campo; el plegable del campo con error se abre', async ({ page }) => {
    const { posts, errores } = await montar(page, {
        respuestaPost: { success: false, errors: { Cuit: ['Ya existe un proveedor con este CUIT'], Direccion: ['Es demasiado larga.'], '': ['Revisá los datos.'] } },
    });
    await abrirAlta(page);
    await page.locator('#crear-RazonSocial').fill('ACME');
    await page.locator('#crear-Cuit').fill(CUIT_VALIDO);
    await alta(page).getByRole('button', { name: 'Guardar proveedor' }).click();

    await expect(page.locator('#proveedor-validation-summary')).toBeVisible();
    await expect(page.locator('#proveedor-error-list li')).toHaveText(['CUIT: Ya existe un proveedor con este CUIT', 'Calle y número: Es demasiado larga.', 'Revisá los datos.']);
    await expect(page.locator('#crear-Cuit')).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('#crear-Cuit')).toBeFocused();
    await expect(plegable(alta(page), 'direccion')).toHaveAttribute('open', '');
    await expect(page.locator('#crear-Direccion')).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('#crear-Direccion-error')).toHaveText('Es demasiado larga.');
    await abierto(alta(page), true);
    expect(posts).toHaveLength(1);
    expect(errores).toEqual([]);
});

test('al guardar un proveedor nuevo abre su ficha; el alta lo manda activo sin mostrar la casilla', async ({ page }) => {
    const { posts } = await montar(page, { respuestaPost: { success: true, redirectUrl: '/Proveedor/Details/9' } });
    await abrirAlta(page);
    await expect(alta(page).getByText('Proveedor activo')).toHaveCount(0);
    await page.locator('#crear-RazonSocial').fill('ACME');
    await page.locator('#crear-Cuit').fill(CUIT_VALIDO);
    await page.locator('#crear-Contacto').fill('Juan Pérez');
    await alta(page).getByRole('button', { name: 'Guardar proveedor' }).click();

    await expect(page).toHaveURL(`${ORIGIN}/Proveedor/Details/9`);
    expect(posts).toHaveLength(1);
    expect(posts[0].ruta).toBe('/Proveedor/CreateAjax');
    expect(posts[0].datos.getAll('Activo')).toEqual(['true']);
    expect(posts[0].datos.get('Contacto')).toBe('Juan Pérez');
});

test('editar conserva la casilla «Proveedor activo»: desmarcada, viaja Activo=false', async ({ page }) => {
    const { posts } = await montar(page, { respuestaPost: { success: false, errors: { '': ['Rechazo de prueba'] } } });
    await abrirEdicion(page);
    await page.locator('#editar-Activo').uncheck();
    await edicion(page).getByRole('button', { name: 'Guardar cambios' }).click();
    await expect(page.locator('#edit-error-list li')).toHaveText(['Rechazo de prueba']);
    expect(posts[0].ruta).toBe('/Proveedor/EditAjax');
    expect(posts[0].datos.getAll('Activo')).toEqual(['false']);
    expect(posts[0].datos.getAll('ProductosSeleccionados')).toEqual(['1', '2']);
});

for (const ancho of [1366, 390]) {
    test(`a ${ancho} px, el resumen de «Qué le compramos» entra en una línea sin cortar un nombre`, async ({ page }) => {
        const { errores } = await montar(page, { ancho });
        await abrirAlta(page);
        await page.evaluate(() => {
            // @ts-ignore
            document.querySelector('#modal-crear-proveedor .proveedor-product-picker')._picker.preload([1, 2, 3, 4, 5, 6, 7, 8]);
        });
        const compra = plegable(alta(page), 'compra').locator('[data-prov-resumen]');
        await expect(compra).toHaveText(/^8 productos/);
        const medida = await resumen(compra);
        expect(medida.entra).toBe(true);
        const nombres = nombresDe(medida.texto);
        expect(nombres[0]).toBe('Estufa a leña');
        expect(nombres.length).toBeLessThan(8);
        for (const nombre of nombres) expect(PRODUCTOS.map((p) => p.nombre)).toContain(nombre);
        expect(medida.texto.endsWith(', …')).toBe(true);
        expect(errores).toEqual([]);
    });
}
