// @ts-check
/**
 * UI2 dólares — anti doble envío en los formularios que mueven dinero o habilitan operar en dólares.
 *
 * Sin app ni base: cada <form method="post"> se extrae de la vista real (ids, name, data-*) y se monta con el
 * shared-ui.js real bajo CSP estricta. Cada POST se cuenta con page.route y se responde 204 (el documento no
 * cambia, igual que mientras el servidor todavía no respondió).
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js dolares-ui2
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** Quita lo propio de Razor y conserva el resto del formulario. */
const sinRazor = (html) => html
    .replace(/@\*[\s\S]*?\*@/g, '')
    .replace(/@Html\.AntiForgeryToken\(\)/g, '')
    .replace(/<select([^>]*)>[\s\S]*?<\/select>/g, '<select$1><option value="1">Uno</option></select>')
    .replace(/\sasp-for="(\w+)"/g, ' name="$1"')
    .replace(/\sasp-[\w-]+="(?:@\([^)]*\)|[^"])*"/g, '')
    .replace(/^\s*@?(if|else|foreach)\b[^\n<]*$/gm, '')
    .replace(/^\s*[{}]\s*$/gm, '')
    .replace(/@\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)/g, '1')
    .replace(/@[A-Za-z_][\w.]*(\([^()"<>]*\))?/g, '1');

const formularios = (vista) => leer(vista).match(/<form\b[^>]*method="post"[\s\S]*?<\/form>/g) || [];

const VISTAS = [
    ['Views/CajaDolares/Recibir_tw.cshtml', 2],
    ['Views/CajaDolares/RegistrarMovimiento_tw.cshtml', 1],
    ['Views/CajaDolares/Trasladar_tw.cshtml', 1],
    // Tanda de permisos de dólares: la configuración de créditos en dólares vive en Crédito personal (sección s8); sin la autorización A10.
    ['Views/ConfiguracionPago/_CreditosDolares.cshtml', 3],
    ['Views/DiferenciasCambio/Index_tw.cshtml', 2],
];

async function montar(page, cuerpo) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head>
<body>${cuerpo}<script src="/shared-ui.js"></script></body></html>`;
    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/shared-ui.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/shared-ui.js') });
        if (req.method() === 'GET') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; img-src data:" },
            });
        }
        envios.push(req.postData());
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

/** Completa lo obligatorio con valores sintéticos, como haría el usuario. */
const completar = (page) => page.locator('form').evaluate((el) => {
    const form = /** @type {HTMLFormElement} */ (el);
    for (const campo of /** @type {any} */ (form.elements)) {
        if (!campo.required) continue;
        if (campo.type === 'checkbox') campo.checked = true;
        else if (campo.type === 'number') campo.value = '10';
        else if (campo.type === 'date') campo.value = '2026-01-15';
        else if (campo.tagName !== 'SELECT') campo.value = 'texto de prueba';
    }
});

for (const [vista, cantidad] of VISTAS) {
    test(`${vista}: todo POST tiene el guard de doble envío`, async () => {
        const forms = formularios(vista);
        expect(forms).toHaveLength(cantidad);
        for (const form of forms) expect(form.slice(0, form.indexOf('>\n'))).toContain('data-prevent-double-submit');
    });

    for (let i = 0; i < cantidad; i++) {
        test(`${vista} formulario ${i + 1}: doble click y reenvío mandan un solo POST`, async ({ page }) => {
            const { envios, errores } = await montar(page, sinRazor(formularios(vista)[i]));
            await completar(page);
            const boton = page.locator('button[type="submit"]');
            await boton.dblclick();
            await expect.poll(() => envios.length).toBe(1);
            await expect(boton).toBeDisabled();
            await page.locator('form').evaluate((f) => /** @type {HTMLFormElement} */ (f).requestSubmit());
            await page.waitForTimeout(200);
            expect(envios).toHaveLength(1);
            expect(errores).toEqual([]);
        });
    }
}

test('un envío rechazado por la validación nativa no deja el botón bloqueado', async ({ page }) => {
    const { envios } = await montar(page, sinRazor(formularios('Views/CajaDolares/RegistrarMovimiento_tw.cshtml')[0]));
    const boton = page.locator('button[type="submit"]');
    await boton.click();
    expect(envios).toEqual([]);
    await expect(boton).toBeEnabled();
    await completar(page);
    await boton.click();
    await expect.poll(() => envios.length).toBe(1);
});
