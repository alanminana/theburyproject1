// @ts-check
/**
 * GLOB-03B (Cliente) — quitar garante y descartar cambios del modal pasan a TheBury.confirmAction.
 * Cierre integral (requerimiento maestro, 2026-12-25): DEF-005 (alta y edición comparan contra la foto del formulario
 * al abrir), DEF-003 (foco de vuelta al disparador y fondo inerte), DEF-004 (Cancelar solo en el pie) y DEF-002
 * (errores del servidor junto a cada campo), con la base compartida de Proveedor (modal-form-base.js).
 *
 * Sin app ni base: modal-form-base.js, cliente-garante.js, cliente-modal.js, shared-ui.js, el partial de
 * confirmación y el shell del modal reales, en una página sintética con CSP estricta (script-src 'self'); los requests
 * se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js glob03b-cliente
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const razor = (rel) => leer(rel).replace(/@\*[\s\S]*?\*@/g, '');
const CSS = ['tailwind.css', 'palette.css', 'theme-ml.css', 'shared-components.css', 'erp-legible.css', 'cliente-module.css'];

const CUERPO = `
<input type="hidden" name="__RequestVerificationToken" value="token-sintetico">
<button type="button" data-garante-remover data-cliente-id="7">Quitar garante</button>
<div id="garanteModal" class="overlay hidden"></div>
<button type="button" data-cliente-modal-open="edit" data-cliente-id="5">Editar</button>
<button type="button" data-cliente-modal-open="create">Nuevo</button>
${razor('Views/Cliente/_ClienteModal.cshtml')}`;

// Mismos ids y contenedores que _ClienteFormPartial/_ClienteFormCampos: X en el encabezado, Cancelar solo en el pie,
// resumen de errores arriba, solapas y un [data-valmsg-for] por campo.
const formulario = (alta) => `
<button type="button" id="modal-cliente-close" aria-label="Cerrar formulario">x</button>
<form id="cliente-modal-form" method="post" action="/Cliente/Guardar"${alta ? ' data-cliente-wizard="create"' : ''}>
  <div id="cliente-modal-validation" class="alert alert-bad" role="alert" tabindex="-1" hidden>
    <ul id="cliente-modal-error-list"></ul>
  </div>
  <div class="tabs" role="tablist" id="form-tabs">
    <button type="button" class="tab" role="tab" aria-selected="true" aria-controls="t-personal" data-cliente-tab="t-personal">Personales</button>
    <button type="button" class="tab" role="tab" aria-selected="false" aria-controls="t-contacto" data-cliente-tab="t-contacto">Contacto</button>
  </div>
  <section class="tab-panel is-active" id="t-personal">
    <label for="Nombre">Nombre *</label>
    <input id="Nombre" name="Nombre" value="${alta ? '' : 'Ana'}" aria-describedby="Nombre-ayuda">
    <span id="Nombre-ayuda">Como figura en el documento.</span>
    <span class="err-text field-validation-valid" data-valmsg-for="Nombre" data-valmsg-replace="true"></span>
  </section>
  <section class="tab-panel" id="t-contacto">
    <label for="Domicilio">Domicilio *</label>
    <input id="Domicilio" name="Domicilio" value="${alta ? '' : 'Calle 1'}">
    <span class="err-text field-validation-valid" data-valmsg-for="Domicilio" data-valmsg-replace="true"></span>
  </section>
  <button type="button" id="modal-cliente-cancel-bottom">Cancelar</button>
  <button type="submit">Guardar</button>
</form>`;

async function montar(page, { confirmador = true, respuestaPost = {} } = {}) {
    const posts = [];
    const errores = [];
    const nativos = [];
    const respuesta = { aceptar: true };
    const cargas = { total: 0 };
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await (respuesta.aceptar ? d.accept() : d.dismiss()); });
    const scripts = ['csp-actions.js', ...(confirmador ? ['shared-ui.js'] : []), 'modal-form-base.js', 'cliente-garante.js', 'cliente-modal.js'];
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,">${CSS.map((c) => `<link rel="stylesheet" href="/css/${c}">`).join('')}</head>
<body class="bg-slate-950 text-slate-100">${CUERPO}${razor('Views/Shared/_ConfirmModal.cshtml')}
${scripts.map((s) => `<script src="/js/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const { pathname } = new URL(req.url());
        if (pathname.startsWith('/css/')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${pathname}`) });
        if (pathname.startsWith('/js/')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${pathname}`) });
        if (req.method() === 'POST') {
            posts.push({ ruta: pathname, token: req.headers()['requestverificationtoken'], datos: req.postDataJSON() });
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify(respuestaPost) });
        }
        if (pathname === '/Cliente/ModalEdit/5') return route.fulfill({ contentType: 'text/html', body: formulario(false) });
        if (pathname === '/Cliente/ModalCreate') return route.fulfill({ contentType: 'text/html', body: formulario(true) });
        if (pathname === '/') {
            cargas.total++;
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        return route.fulfill({ status: 404 });
    });
    await page.goto(`${ORIGIN}/`);
    return { posts, errores, nativos, respuesta, cargas };
}

const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const modal = (page) => page.locator('#modal-cliente');
const quitar = (page) => page.getByRole('button', { name: 'Quitar garante' }).first();
const asentar = (page) => page.waitForTimeout(250);

const CIERRES = [
    ['Cancelar', (page) => dialogo(page).getByRole('button', { name: 'Cancelar' }).click()],
    ['Escape', (page) => page.keyboard.press('Escape')],
    ['click en el fondo', (page) => page.mouse.click(5, 5)],
];

async function editarYModificar(page) {
    await page.getByRole('button', { name: 'Editar' }).click();
    await page.locator('#Nombre').fill('Ana María');
}

const PEDIDOS_DE_CIERRE = [
    ['Escape', (page) => page.keyboard.press('Escape')],
    ['click en el fondo', (page) => page.mouse.click(5, 300)],
    ['botón Cancelar', (page) => page.locator('#modal-cliente-cancel-bottom').click()],
    ['botón Cerrar', (page) => page.locator('#modal-cliente-close').click()],
];

test('quitar garante: Cancelar, Escape y fondo no envían nada', async ({ page }) => {
    const { posts, nativos, errores, cargas } = await montar(page);
    for (const [, cerrar] of CIERRES) {
        await quitar(page).click();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Quitar garante');
        await expect(page.locator('#confirmModalBody')).toHaveText('¿Confirmás que querés quitar el garante de este cliente?');
        await expect(aceptar(page)).toHaveClass(/btn-erp-danger--lleno/);
        await cerrar(page);
        await expect(dialogo(page)).toBeHidden();
    }
    await asentar(page);
    expect(posts).toEqual([]);
    expect(cargas.total).toBe(1);
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('quitar garante: aceptar (con doble click) envía un solo POST con el mismo payload y antiforgery', async ({ page }) => {
    const { posts, nativos, errores, cargas } = await montar(page);
    await quitar(page).click();
    expect(posts).toEqual([]);
    await aceptar(page).dblclick();
    await expect.poll(() => cargas.total).toBe(2);
    await asentar(page);
    expect(posts).toEqual([{
        ruta: '/Cliente/RemoverGarante',
        token: 'token-sintetico',
        datos: { clienteId: 7, motivo: 'Removido desde ficha de cliente.' },
    }]);
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

for (const [nombre, pedirCierre] of PEDIDOS_DE_CIERRE) {
    test(`descartar cambios con ${nombre}: cancelar conserva el modal y aceptar lo cierra`, async ({ page }) => {
        const { nativos, errores } = await montar(page);
        await editarYModificar(page);
        // Dos vueltas por cada forma de cancelar: el navegador no debe agrupar ni saltear la confirmación.
        for (const [, cancelar] of [...CIERRES, ...CIERRES]) {
            await pedirCierre(page);
            await expect(dialogo(page)).toBeVisible();
            await asentar(page);
            await expect(dialogo(page)).toBeVisible();
            await cancelar(page);
            await expect(dialogo(page)).toBeHidden();
            await expect(modal(page)).toBeVisible();
            await expect(page.locator('#Nombre')).toHaveValue('Ana María');
        }
        await pedirCierre(page);
        await expect(page.locator('#confirmModalLabel')).toHaveText('Descartar cambios');
        await expect(page.locator('#confirmModalBody')).toHaveText('Hay cambios sin guardar. ¿Descartarlos y cerrar?');
        await expect(aceptar(page)).toHaveText('Descartar');
        await expect(aceptar(page)).toHaveClass(/btn-erp-danger--lleno/);
        await aceptar(page).click();
        await expect(modal(page)).toBeHidden();
        await expect(page.locator('#cliente-modal-form')).toHaveCount(0);
        expect(nativos).toEqual([]);
        expect(errores).toEqual([]);
    });
}

// DEF-005 del requerimiento maestro (2026-12-25): el alta también avisa antes de descartar lo escrito. Antes el
// contrato era el contrario ("en alta no pregunta"); ahora alta y edición comparan contra la foto tomada al abrir.
test('DEF-005: sin cambios, o escribiendo y volviendo al valor original, no pregunta (alta y edición)', async ({ page }) => {
    const { nativos, errores } = await montar(page);
    for (const boton of ['Editar', 'Nuevo']) {
        await page.getByRole('button', { name: boton }).click();
        await expect(page.locator('#Nombre')).toBeFocused();
        await page.keyboard.press('Escape');
        await expect(modal(page)).toBeHidden();

        await page.getByRole('button', { name: boton }).click();
        const original = await page.locator('#Nombre').inputValue();
        await page.locator('#Nombre').fill('Beto');
        await page.locator('#Nombre').fill(original);
        await page.locator('#modal-cliente-cancel-bottom').click();
        await expect(modal(page)).toBeHidden();
        await expect(dialogo(page)).toBeHidden();
    }
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('DEF-005: en alta, con datos escritos, pide confirmar antes de descartar', async ({ page }) => {
    const { nativos, errores } = await montar(page);
    await page.getByRole('button', { name: 'Nuevo' }).click();
    await page.locator('#Nombre').fill('Beto');
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeVisible();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Descartar cambios');
    await dialogo(page).getByRole('button', { name: 'Cancelar' }).click();
    await expect(modal(page)).toBeVisible();
    await expect(page.locator('#Nombre')).toHaveValue('Beto');
    await page.locator('#modal-cliente-close').click();
    await aceptar(page).click();
    await expect(modal(page)).toBeHidden();
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

// DEF-003: el drawer no es un <dialog>; la base le da lo que showModal() da solo.
test('DEF-003: abierto, el fondo queda inerte; al cerrar por cualquier vía el foco vuelve al botón que lo abrió', async ({ page }) => {
    const { errores } = await montar(page);
    // Por CSS y no por rol: lo inerte sale del árbol de accesibilidad.
    const editar = page.locator('[data-cliente-modal-open="edit"]');
    const nuevo = page.locator('[data-cliente-modal-open="create"]');
    const remover = page.locator('[data-garante-remover]');
    const vias = [
        ['Escape', () => page.keyboard.press('Escape')],
        ['X', () => page.locator('#modal-cliente-close').click()],
        ['Cancelar', () => page.locator('#modal-cliente-cancel-bottom').click()],
        ['fondo', () => page.mouse.click(5, 300)],
    ];
    for (const disparador of [editar, nuevo]) {
        for (const [, cerrar] of vias) {
            await disparador.click();
            await expect(page.locator('#Nombre')).toBeFocused();
            await expect(editar).toHaveJSProperty('inert', true);
            await expect(remover).toHaveJSProperty('inert', true);
            // El confirmador es un <dialog> hermano: nunca queda inerte.
            await expect(dialogo(page)).toHaveJSProperty('inert', false);
            await cerrar();
            await expect(modal(page)).toBeHidden();
            await expect(disparador).toBeFocused();
            await expect(editar).toHaveJSProperty('inert', false);
            await expect(remover).toHaveJSProperty('inert', false);
        }
    }
    // Tab no sale del drawer.
    await editar.click();
    for (let i = 0; i < 8; i++) {
        await page.keyboard.press('Tab');
        expect(await page.evaluate(() => document.getElementById('modal-cliente').contains(document.activeElement))).toBe(true);
    }
    expect(errores).toEqual([]);
});

test('DEF-004: en edición, un solo Cancelar (en el pie) y la X del encabezado', async ({ page }) => {
    const { errores } = await montar(page);
    await page.getByRole('button', { name: 'Editar' }).click();
    await expect(modal(page).getByRole('button', { name: 'Cancelar', exact: true })).toHaveCount(1);
    await expect(page.locator('#modal-cliente-close')).toHaveAccessibleName('Cerrar formulario');
    const partial = leer('Views/Cliente/_ClienteFormPartial.cshtml');
    expect(partial).not.toContain('id="modal-cliente-cancel"');
    expect(partial).toContain('id="modal-cliente-cancel-bottom"');
    expect(errores).toEqual([]);
});

test('DEF-002: errores del servidor junto a cada campo, la solapa del primero abierta y los generales arriba', async ({ page }) => {
    const { posts, errores } = await montar(page, {
        respuestaPost: {
            success: false,
            errors: { '': ['Ya existe un cliente con ese tipo y número de documento.'], Nombre: ['El nombre es requerido'] },
        },
    });
    await page.getByRole('button', { name: 'Editar' }).click();
    // Se guarda desde otra solapa: el campo con error queda en una oculta.
    await page.locator('#form-tabs [data-cliente-tab="t-contacto"]').click();
    await page.getByRole('button', { name: 'Guardar' }).click();
    await expect.poll(() => posts.length).toBe(1);

    const nombre = page.locator('#Nombre');
    const personales = page.locator('#form-tabs [data-cliente-tab="t-personal"]');
    await expect(personales).toHaveAttribute('aria-selected', 'true');
    await expect(personales).toHaveClass(/has-error/);
    await expect(nombre).toBeFocused();
    await expect(nombre).toHaveAttribute('aria-invalid', 'true');
    await expect(nombre).toHaveClass(/input-validation-error/);
    // El mensaje se suma a la ayuda que el campo ya tenía.
    await expect(nombre).toHaveAccessibleDescription('Como figura en el documento. El nombre es requerido');
    await expect(page.locator('[data-valmsg-for="Nombre"]')).toHaveText('El nombre es requerido');
    await expect(page.locator('[data-valmsg-for="Nombre"]')).toBeVisible();
    await expect(page.locator('#cliente-modal-validation')).toBeVisible();
    await expect(page.locator('#cliente-modal-error-list li')).toHaveText([
        'Ya existe un cliente con ese tipo y número de documento.',
        'Nombre: El nombre es requerido',
    ]);
    // El botón vuelve a habilitarse y el formulario sigue abierto con lo cargado.
    await expect(page.getByRole('button', { name: 'Guardar' })).toBeEnabled();
    await expect(page.locator('#Domicilio')).toHaveValue('Calle 1');

    // Al corregir el campo su error se va y queda solo la ayuda.
    await nombre.fill('Ana Laura');
    await expect(nombre).not.toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('[data-valmsg-for="Nombre"]')).toBeHidden();
    await expect(nombre).toHaveAccessibleDescription('Como figura en el documento.');
    expect(errores).toEqual([]);
});

for (const [nombre, redirectUrl, destino] of [
    ['a otra pantalla del sitio', '/Cliente/Details/9', `${ORIGIN}/Cliente/Details/9`],
    ['recarga si la dirección es de otro sitio', 'https://otro.test/x', `${ORIGIN}/`],
    ['recarga si la dirección empieza con //', '//otro.test/x', `${ORIGIN}/`],
    // El navegador quita tabulaciones y saltos de una dirección: «/\t/otro» terminaría en //otro.
    ['recarga si la dirección esconde // con un tabulador', '/\t/otro.test/x', `${ORIGIN}/`],
]) {
    test(`guardado con redirectUrl: va ${nombre}`, async ({ page }) => {
        const { posts, cargas } = await montar(page, { respuestaPost: { success: true, redirectUrl } });
        await page.getByRole('button', { name: 'Editar' }).click();
        await page.locator('#Nombre').fill('Ana María');
        await page.getByRole('button', { name: 'Guardar' }).click();
        await expect.poll(() => posts.length).toBe(1);
        await expect(page).toHaveURL(destino);
        if (destino.endsWith('/')) await expect.poll(() => cargas.total).toBe(2);
    });
}

test('DEF-002: una respuesta con la lista plana anterior se sigue mostrando arriba', async ({ page }) => {
    const { posts, errores } = await montar(page, { respuestaPost: { success: false, errors: ['Error al actualizar el cliente.'] } });
    await page.getByRole('button', { name: 'Editar' }).click();
    await page.getByRole('button', { name: 'Guardar' }).click();
    await expect.poll(() => posts.length).toBe(1);
    await expect(page.locator('#cliente-modal-error-list li')).toHaveText(['Error al actualizar el cliente.']);
    await expect(page.locator('#cliente-modal-validation')).toBeFocused();
    expect(errores).toEqual([]);
});

test('sin el confirmador global usa confirm() nativo: nunca quita ni descarta sin preguntar', async ({ page }) => {
    const { posts, nativos, errores, respuesta, cargas } = await montar(page, { confirmador: false });
    respuesta.aceptar = false;
    await quitar(page).click();
    await editarYModificar(page);
    await page.keyboard.press('Escape');
    await asentar(page);
    await expect(modal(page)).toBeVisible();
    expect(posts).toEqual([]);
    respuesta.aceptar = true;
    await page.keyboard.press('Escape');
    await expect(modal(page)).toBeHidden();
    await quitar(page).click();
    await expect.poll(() => cargas.total).toBe(2);
    expect(posts.map((p) => p.ruta)).toEqual(['/Cliente/RemoverGarante']);
    expect(nativos).toHaveLength(4);
    expect(errores).toEqual([]);
});
