// @ts-check
/**
 * Devolución/Detalles — los seis formularios POST: un solo envío con respuesta demorada y confirmación al completar.
 *
 * Sin app ni base: los <form> salen de la vista real (las expresiones Razor se reemplazan por valores fijos) y corren con
 * csp-actions.js, shared-ui.js, devolucion-detalles.js y el confirmador reales, bajo CSP estricta.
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
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const aHtml = (razor) => razor
    .replace(/asp-action="(\w+)"/g, 'action="/Devolucion/$1"')
    .replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="t">')
    .replace(/@foreach[\s\S]*?\n\s*\}\r?\n/g, '<option value="7">Proveedor</option>\n')
    .replace(/data-confirm="@mensajeCompletar"/, 'data-confirm="¿Completar la devolución?"')
    .replace(/="@[^"]*(?:"[^"<>]*"[^"<>]*)*"/g, '="1"');

const FORMS = (VISTA.match(/<form [\s\S]*?<\/form>/g) || []).map(aHtml);
const BOTONES_PANEL = (VISTA.match(/<button type="button"[\s\S]*?data-action="toggle-hide"[\s\S]*?<\/button>/g) || []).join('')
    .replace(/aria-expanded="@\(.*?\)"/g, 'aria-expanded="false"'); // sin un rechazo previo, los paneles empiezan cerrados

const ACCIONES = ['Aprobar', 'Completar', 'Rechazar', 'Cancelar', 'VincularNcFiscal', 'CrearRMA'];
const form = (accion) => FORMS.find((f) => f.includes(`action="/Devolucion/${accion}"`)) || '';

const CAMPOS = {
    Aprobar: ['id', 'rowVersion'],
    Completar: ['id', 'rowVersion'],
    Rechazar: ['id', 'rowVersion', 'motivo'],
    Cancelar: ['id', 'rowVersion', 'motivo'],
    VincularNcFiscal: ['id', 'Tipo', 'PuntoVenta', 'Numero', 'Fecha', 'Importe', 'Cae'],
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
<body>${cuerpo}${PARTIAL}<script src="/js/csp-actions.js"></script><script src="/js/shared-ui.js"></script><script src="/js/devolucion-detalles.js"></script></body></html>`;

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
const confirmador = (page) => page.locator('#confirmModal');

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
        if (accion === 'Completar') await page.locator('#confirmModalAction').click();
        await expect(page.locator('form button[type="submit"]')).toBeDisabled();
        await clickEnvio(page);
        await page.waitForTimeout(300);

        expect(posts).toHaveLength(1);
        expect(posts[0].ruta).toBe(`/Devolucion/${accion}`);
        expect([...posts[0].datos.keys()].filter((k) => k !== '__RequestVerificationToken')).toEqual(CAMPOS[accion]);
        // Solo completar pide confirmación; en las demás el diálogo no aparece.
        await expect(confirmador(page)).toBeHidden();
        expect(errores).toEqual([]);
    });
}

for (const [gesto, cerrar] of [
    ['Cancelar', (page) => confirmador(page).getByRole('button', { name: 'Cancelar' }).click()],
    ['Escape', (page) => page.keyboard.press('Escape')],
]) {
    test(`Completar: salir de la confirmación con ${gesto} no envía ni bloquea el botón`, async ({ page }) => {
        const { posts } = await montar(page, form('Completar'));
        const boton = page.locator('form button[type="submit"]');

        // Por teclado: WebKit no enfoca un botón al hacer click, así que ahí no habría foco que devolver.
        await boton.focus();
        await page.keyboard.press('Enter');
        await expect(confirmador(page)).toBeVisible();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Completar devolución');
        // Terminal: se conserva el tono de peligro por defecto.
        await expect(page.locator('#confirmModalAction')).toHaveClass(/bg-red-600/);
        await cerrar(page);

        await expect(confirmador(page)).toBeHidden();
        await expect(boton).toBeEnabled();
        await expect(boton).toBeFocused();
        await expect(page.locator('form')).not.toHaveAttribute('data-submitting', '1');
        expect(posts).toHaveLength(0);

        await boton.click();
        await page.locator('#confirmModalAction').click();
        await expect.poll(() => posts.length).toBe(1);
    });
}

test('Rechazar y Cancelar devolución abren un solo panel, anuncian su estado y enfocan el motivo', async ({ page }) => {
    const paneles = `<div id="rechazar-panel" class="hidden">${form('Rechazar')}</div><div id="cancelar-panel" class="hidden">${form('Cancelar')}</div>`;
    const { posts, errores } = await montar(page, BOTONES_PANEL + paneles);
    const rechazar = page.locator('[data-toggle="rechazar-panel"]');
    const cancelar = page.locator('[data-toggle="cancelar-panel"]');

    await expect(rechazar).toHaveAttribute('aria-expanded', 'false');
    await rechazar.focus();
    await page.keyboard.press('Enter');
    await expect(rechazar).toHaveAttribute('aria-expanded', 'true');
    await expect(page.getByLabel('Motivo de rechazo')).toBeFocused();

    await cancelar.click();
    await expect(cancelar).toHaveAttribute('aria-expanded', 'true');
    await expect(rechazar).toHaveAttribute('aria-expanded', 'false');
    await expect(page.locator('#rechazar-panel')).toBeHidden();
    await expect(page.getByLabel('Motivo de cancelación')).toBeFocused();

    await page.keyboard.press('Escape');
    await expect(cancelar).toBeFocused();
    await expect(cancelar).toHaveAttribute('aria-expanded', 'false');
    await expect(page.locator('#cancelar-panel')).toBeHidden();
    expect(posts).toHaveLength(0);
    expect(errores).toEqual([]);
});

// DEF-10: el servidor rechaza con una redirección a Detalles; la página vuelve con el plegable cerrado y el error arriba.
for (const [accion, marca, primero] of [
    ['VincularNcFiscal', 'data-devolucion-ncf-desplegable', '#ncf-tipo'],
    ['CrearRMA', 'data-devolucion-rma-desplegable', '#rma-proveedor'],
]) {
    test(`${accion}: al volver de un rechazo reabre su plegable con el error al lado y enfoca el primer campo`, async ({ page }) => {
        const plegables = ['VincularNcFiscal', 'CrearRMA'].map((a) =>
            `<details ${a === accion ? marca : ''}><summary>${a}</summary>${form(a)}</details>`).join('');
        const detalles = (error) => `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>Detalles</title><link rel="icon" href="data:,"></head><body>
            ${error ? '<div id="devolucion-error" class="alert-erp-error" role="alert">Rechazo de prueba</div>' : ''}<div style="height:1500px"></div>${plegables}
            <script src="/js/devolucion-detalles.js"></script></body></html>`;
        const fragmento = VISTA.match(new RegExp(`asp-action="${accion}" asp-fragment="([\\w-]+)"`))?.[1];
        let rechazado = false;
        await page.route(`${ORIGIN}/**`, (route) => {
            const url = new URL(route.request().url());
            if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${url.pathname}`) });
            return route.fulfill({ contentType: 'text/html; charset=utf-8', body: detalles(rechazado) });
        });
        // Sin error no se abre nada, aunque la URL traiga el fragmento.
        await page.goto(`${ORIGIN}/Devolucion/Detalles/1`);
        await expect(page.locator('details[open]')).toHaveCount(0);

        rechazado = true;
        await page.goto(`${ORIGIN}/Devolucion/Detalles/1?r=1#${fragmento}`);
        const plegable = page.locator(`[${marca}]`);
        await expect(plegable).toHaveAttribute('open', '');
        await expect(page.locator('details[open]')).toHaveCount(1);
        await expect(plegable.getByRole('alert')).toBeInViewport();
        await expect(page.locator(primero)).toBeFocused();
        await expect(page.locator(primero)).toHaveAccessibleDescription('Rechazo de prueba');
    });
}
