// @ts-check
/**
 * Devolución/Detalles — los seis formularios POST: un solo envío con respuesta demorada, y los diálogos que los contienen.
 *
 * Sin app ni base: los <form> salen de la vista real (las expresiones Razor se reemplazan por valores fijos) y corren con
 * csp-actions.js y shared-ui.js reales, bajo CSP estricta.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js devolucion-envios
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/^﻿/, '');
const VISTA = leer('Views/Devolucion/Detalles.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
const ERROR = '<div id="devolucion-error" class="alert-erp alert-erp-error" role="alert"><p>Rechazo de prueba</p></div>';

/** @param {string} razor @param {string} [reabrir] acción cuyo diálogo vuelve abierto tras un rechazo del servidor */
const aHtml = (razor, reabrir) => razor
    .replace(/@AlCargar\("(\w+)"\)/g, (_, accion) => (accion === reabrir ? 'data-dialogo-al-cargar' : ''))
    .replace(/@if \(reabrir == "(\w+)"\)\s*\{\s*AvisoError\(\);\s*\}/g, (_, accion) => (accion === reabrir ? ERROR : ''))
    .replace(/="@Descripcion\("(\w+)"\)"/g, (_, accion) => (accion === reabrir ? '="devolucion-error"' : '=""'))
    .replace(/asp-action="(\w+)"/g, 'action="/Devolucion/$1"')
    .replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="t">')
    .replace(/@foreach[\s\S]*?\n\s*\}\r?\n/g, '<option value="7">Proveedor</option>\n')
    .replace(/="@[^"]*(?:"[^"<>]*"[^"<>]*)*"/g, '="1"');

const FORMS = (VISTA.match(/<form [\s\S]*?<\/form>/g) || []).map((f) => aHtml(f));
/** Diálogo real de la vista con un botón que lo abre, como los de la barra de acciones. */
const dialogo = (id, reabrir) => {
    const razor = (VISTA.match(new RegExp(`<dialog id="devolucion-${id}"[\\s\\S]*?</dialog>`)) || [''])[0];
    return `<button type="button" data-dialogo-abrir="devolucion-${id}">Abrir ${id}</button>${aHtml(razor, reabrir)}`;
};

const ACCIONES = ['Aprobar', 'Completar', 'Rechazar', 'Cancelar', 'VincularNcFiscal', 'CrearRMA'];
const form = (accion) => FORMS.find((f) => f.includes(`action="/Devolucion/${accion}"`)) || '';

const CAMPOS = {
    Aprobar: ['id', 'rowVersion'],
    Completar: ['id', 'rowVersion'],
    Rechazar: ['id', 'rowVersion', 'motivo'],
    Cancelar: ['id', 'rowVersion', 'motivo'],
    VincularNcFiscal: ['id', 'Tipo', 'Fecha', 'PuntoVenta', 'Numero', 'Importe', 'Cae'],
    CrearRMA: ['devolucionId', 'devolucionRowVersion', 'proveedorId', 'motivoSolicitud'],
};

const LLENAR = {
    Rechazar: { motivo: 'Motivo de prueba' },
    Cancelar: { motivo: 'Motivo de prueba' },
    VincularNcFiscal: { PuntoVenta: '3', Numero: '12', Fecha: '2020-01-01', Importe: '1' },
    CrearRMA: { motivoSolicitud: 'Falla de prueba' },
};

async function montar(page, cuerpo) {
    const posts = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/shared-components.css"></head>
<body>${cuerpo}<script src="/js/csp-actions.js"></script><script src="/js/shared-ui.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (/\.(css|js)$/.test(url.pathname)) {
            return route.fulfill({ contentType: url.pathname.endsWith('.css') ? 'text/css' : 'text/javascript', body: leer(`wwwroot${url.pathname}`) });
        }
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        posts.push({ ruta: url.pathname, datos: new URLSearchParams(req.postData() || '') });
        // Respuesta demorada: el segundo gesto llega mientras el primero sigue en curso. 204 conserva el documento.
        await new Promise((listo) => setTimeout(listo, 900));
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { posts, errores };
}

async function completarCampos(page, accion) {
    for (const [name, value] of Object.entries(LLENAR[accion] || {})) await page.locator(`[name="${name}"]`).fill(value);
    if (accion === 'CrearRMA') await page.locator('[name="proveedorId"]').selectOption('7');
}

// element.click() sobre un botón deshabilitado no hace nada: es el mismo gesto que un segundo click del operador.
const clickEnvio = (page) => page.evaluate(() => /** @type {HTMLElement} */ (document.querySelector('form button[type="submit"]')).click());

test('la vista tiene los seis formularios POST y todos se protegen contra el doble envío', () => {
    expect(FORMS).toHaveLength(ACCIONES.length);
    for (const accion of ACCIONES) {
        const apertura = form(accion).slice(0, form(accion).indexOf('<input'));
        expect(apertura, accion).toContain('method="post"');
        expect(apertura, accion).toContain('data-prevent-double-submit');
    }
    expect(form('VincularNcFiscal')).toContain('data-testid="nc-fiscal-form"');
});

for (const accion of ACCIONES) {
    test(`${accion}: un solo POST con respuesta demorada y los mismos campos`, async ({ page }) => {
        const { posts, errores } = await montar(page, form(accion));
        await completarCampos(page, accion);

        await clickEnvio(page);
        await expect(page.locator('form button[type="submit"]')).toBeDisabled();
        await clickEnvio(page);
        await page.waitForTimeout(300);

        expect(posts).toHaveLength(1);
        expect(posts[0].ruta).toBe(`/Devolucion/${accion}`);
        expect([...posts[0].datos.keys()].filter((k) => k !== '__RequestVerificationToken')).toEqual(CAMPOS[accion]);
        expect(errores).toEqual([]);
    });
}

for (const [gesto, cerrar] of [
    ['Volver', (page) => page.getByRole('button', { name: 'Volver' }).click()],
    ['Escape', (page) => page.keyboard.press('Escape')],
]) {
    test(`Completar: salir de la confirmación con ${gesto} no envía nada y devuelve el foco`, async ({ page }) => {
        const { posts, errores } = await montar(page, dialogo('completar'));
        const abrir = page.getByRole('button', { name: 'Abrir completar' });

        // Por teclado: WebKit no enfoca un botón al hacer click, así que ahí no habría foco que devolver.
        await abrir.focus();
        await page.keyboard.press('Enter');
        await expect(page.getByRole('dialog', { name: /^Completar la devolución/ })).toBeVisible();
        // No se puede deshacer: el foco inicial no cae en el botón que completa.
        await expect(page.getByRole('button', { name: 'Completar devolución' })).not.toBeFocused();
        await cerrar(page);

        await expect(page.locator('dialog[open]')).toHaveCount(0);
        await expect(abrir).toBeFocused();
        expect(posts).toHaveLength(0);

        await abrir.click();
        await page.getByRole('button', { name: 'Completar devolución' }).click();
        await expect.poll(() => posts.length).toBe(1);
        expect(errores).toEqual([]);
    });
}

test('Rechazar y Cancelar devolución se abren de a uno, enfocan el motivo y no lo pierden al cerrarse', async ({ page }) => {
    const { posts, errores } = await montar(page, dialogo('rechazar') + dialogo('cancelar'));
    for (const [id, etiqueta] of [['rechazar', 'Por qué se rechaza'], ['cancelar', 'Por qué se cancela']]) {
        const abrir = page.getByRole('button', { name: `Abrir ${id}` });
        await abrir.focus();
        await page.keyboard.press('Enter');
        await expect(page.locator('dialog[open]')).toHaveCount(1);
        await expect(page.getByLabel(etiqueta)).toBeFocused();
        await page.getByLabel(etiqueta).fill('Motivo a medio escribir');

        await page.keyboard.press('Escape');
        await expect(page.locator('dialog[open]')).toHaveCount(0);
        await expect(abrir).toBeFocused();
        await abrir.click();
        await expect(page.getByLabel(etiqueta)).toHaveValue('Motivo a medio escribir');
        await page.keyboard.press('Escape');
    }
    expect(posts).toHaveLength(0);
    expect(errores).toEqual([]);
});

// DEF-10: el servidor rechaza con una redirección a Detalles; la página vuelve con el diálogo de esa acción abierto y el error adentro.
for (const [accion, id, primero] of [
    ['VincularNcFiscal', 'fiscal', '#ncf-tipo'],
    ['CrearRMA', 'reclamar', '#rma-proveedor'],
]) {
    test(`${accion}: al volver de un rechazo se abre solo su diálogo, con el error adentro y el primer campo enfocado`, async ({ page }) => {
        const dialogos = (reabrir) => dialogo('fiscal', reabrir) + dialogo('reclamar', reabrir);
        await montar(page, dialogos());
        await expect(page.locator('dialog[open]')).toHaveCount(0);

        await page.unroute(`${ORIGIN}/**`);
        const { errores } = await montar(page, dialogos(id));
        const abierto = page.locator('dialog[open]');
        await expect(abierto).toHaveCount(1);
        await expect(abierto).toHaveAttribute('id', `devolucion-${id}`);
        await expect(abierto.getByRole('alert')).toBeInViewport();
        await expect(page.locator(primero)).toBeFocused();
        await expect(page.locator(primero)).toHaveAccessibleDescription('Rechazo de prueba');
        expect(errores).toEqual([]);
    });
}
