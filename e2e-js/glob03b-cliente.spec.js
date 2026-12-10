// @ts-check
/**
 * GLOB-03B (Cliente) — quitar garante y descartar cambios del modal pasan a TheBury.confirmAction.
 *
 * Sin app ni base: cliente-garante.js, cliente-modal.js, shared-ui.js, el partial de confirmación y el shell del modal
 * reales, en una página sintética con CSP estricta (script-src 'self'); los requests se cuentan con page.route.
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
const CSS = ['tailwind.css', 'palette.css', 'shared-components.css', 'cliente-module.css'];

const CUERPO = `
<input type="hidden" name="__RequestVerificationToken" value="token-sintetico">
<button type="button" data-garante-remover data-cliente-id="7">Quitar garante</button>
<div id="garanteModal" class="overlay hidden"></div>
<button type="button" data-cliente-modal-open="edit" data-cliente-id="5">Editar</button>
<button type="button" data-cliente-modal-open="create">Nuevo</button>
${razor('Views/Cliente/_ClienteModal.cshtml')}`;

const formulario = (alta) => `
<button type="button" id="modal-cliente-close">Cerrar formulario</button>
<form id="cliente-modal-form" method="post" action="/Cliente/Guardar"${alta ? ' data-cliente-wizard="create"' : ''}>
  <label>Nombre <input id="Nombre" name="Nombre" value="Ana"></label>
  <button type="button" id="modal-cliente-cancel">Cancelar edición</button>
  <button type="submit">Guardar</button>
</form>`;

async function montar(page, { confirmador = true } = {}) {
    const posts = [];
    const errores = [];
    const nativos = [];
    const respuesta = { aceptar: true };
    const cargas = { total: 0 };
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await (respuesta.aceptar ? d.accept() : d.dismiss()); });
    const scripts = ['csp-actions.js', ...(confirmador ? ['shared-ui.js'] : []), 'cliente-garante.js', 'cliente-modal.js'];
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
            return route.fulfill({ contentType: 'application/json', body: '{}' });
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
    ['botón Cancelar', (page) => page.locator('#modal-cliente-cancel').click()],
    ['botón Cerrar', (page) => page.locator('#modal-cliente-close').click()],
];

test('quitar garante: Cancelar, Escape y fondo no envían nada', async ({ page }) => {
    const { posts, nativos, errores, cargas } = await montar(page);
    for (const [, cerrar] of CIERRES) {
        await quitar(page).click();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Quitar garante');
        await expect(page.locator('#confirmModalBody')).toHaveText('¿Confirmás que querés quitar el garante de este cliente?');
        await expect(aceptar(page)).toHaveClass(/bg-red-600/);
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
        await expect(aceptar(page)).toHaveClass(/bg-red-600/);
        await aceptar(page).click();
        await expect(modal(page)).toBeHidden();
        await expect(page.locator('#cliente-modal-form')).toHaveCount(0);
        expect(nativos).toEqual([]);
        expect(errores).toEqual([]);
    });
}

test('sin cambios o en alta no pregunta', async ({ page }) => {
    const { nativos, errores } = await montar(page);
    await page.getByRole('button', { name: 'Editar' }).click();
    await expect(page.locator('#Nombre')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(modal(page)).toBeHidden();
    await page.getByRole('button', { name: 'Nuevo' }).click();
    await page.locator('#Nombre').fill('Beto');
    await page.keyboard.press('Escape');
    await expect(modal(page)).toBeHidden();
    await expect(dialogo(page)).toBeHidden();
    expect(nativos).toEqual([]);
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
