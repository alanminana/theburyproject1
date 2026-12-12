// @ts-check
/**
 * Crédito: diálogos de Details, detalle de punitorios y formularios de cobro/adelanto.
 *
 * Sin app ni base: el markup de los diálogos se extrae de Details_tw.cshtml y los formularios de cobro replican
 * los data-* de las vistas (se verifica que sigan existiendo), con el JS real y CSP estricta. Cada POST se
 * atiende con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js credito-t3
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const DETAILS = leer('Views/Credito/Details_tw.cshtml');

/** Bloque <dialog> real de Details, sin lo propio de Razor. */
function dialogoReal(clave) {
    const bloque = DETAILS.match(new RegExp(`<dialog id="modal-${clave}"[\\s\\S]*?</dialog>`));
    if (!bloque) throw new Error(`No se encontró el diálogo ${clave} en Details_tw.cshtml`);
    return bloque[0]
        .replace(/@Html\.AntiForgeryToken\(\)/g, '')
        .replace(/@if \([^\n]*\r?\n\s*\{[\s\S]*?\r?\n\s*\}/g, '')
        .replace(/asp-action="(\w+)"/g, 'action="/Credito/$1"')
        .replace(/@[\w.]+(\([^()"<>]*\))?/g, '1');
}

const DETALLE = `
<div data-credito-details class="cred-t3">
  <button type="button" id="btn-aprobar" data-credito-dialog-open="aprobar">Aprobar</button>
  <button type="button" id="btn-rechazar" data-credito-dialog-open="rechazar">Rechazar</button>
  <button type="button" id="btn-cancelar" data-credito-dialog-open="cancelar">Cancelar crédito</button>
  <button type="button" data-punitorio-toggle data-punitorio-url="/punitorio/5" aria-expanded="false" aria-controls="panel-5">
    <span data-punitorio-chevron>expand_more</span>Punitorio</button>
  <div id="panel-5" data-punitorio-panel hidden></div>
  ${['aprobar', 'rechazar', 'cancelar'].map(dialogoReal).join('\n')}
</div>`;

const COBRO = `
<div data-credito-pago>
  <form action="/Credito/PagarCuota/5" method="post" data-credito-pago-form data-pago-preview-url="/preview"
        data-preview-valid="true" data-result-present="false" novalidate>
    <input type="text" name="Input.Monto" data-pago-monto value="100" aria-label="Importe">
    <select name="Input.MedioPago" data-pago-medio aria-label="Medio"><option value="1" selected>Efectivo</option><option value="2">Transferencia</option></select>
    <p data-pago-preview-status role="status"></p>
    <dd data-preview-field="totalCaja">—</dd>
    <button type="submit" data-pago-confirmar>Confirmar pago</button>
  </form>
</div>`;

const ADELANTO = `
<div data-credito-adelanto>
  <form action="/Credito/AdelantarCuota/4" method="post" data-credito-adelanto-form data-adelanto-preview-url="/preview"
        data-preview-valid="true" data-result-present="false">
    <select name="Input.MedioPago" data-adelanto-medio aria-label="Medio"><option value="1" selected>Efectivo</option><option value="2">Transferencia</option></select>
    <p data-adelanto-preview-status role="status"></p>
    <dd data-preview-field="totalCaja">—</dd>
    <button type="submit" data-adelanto-confirmar>Confirmar adelanto</button>
  </form>
</div>`;

/**
 * @param {import('playwright/test').Page} page
 * @param {string} cuerpo
 * @param {string[]} scripts
 * @param {(pedido: import('playwright/test').Request, ruta: import('playwright/test').Route) => Promise<void> | void} [atender]
 */
async function montar(page, cuerpo, scripts, atender) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error' && !/status of \d{3}/.test(m.text())) errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head>
<body>${cuerpo}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname.startsWith('/Credito/')) {
            envios.push({ metodo: req.method(), ruta: url.pathname });
            return route.fulfill({ status: 204 });
        }
        if (atender) return atender(req, route);
        return route.fulfill({ status: 404 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

const SCRIPTS_DETALLE = ['shared-ui.js', 'credito-module.js', 'credito-details.js'];
const asentar = (page) => page.waitForTimeout(250);
// Por teclado y no con click(): WebKit no enfoca los botones al hacer click.
async function abrirConTeclado(page, clave) {
    await page.locator(`#btn-${clave}`).focus();
    await page.keyboard.press('Enter');
    await expect(page.locator(`#modal-${clave}`)).toBeVisible();
}

test('las vistas conservan los data-* que ejercita este arnés', () => {
    const pago = leer('Views/Credito/PagarCuota_tw.cshtml');
    const adelanto = leer('Views/Credito/AdelantarCuota_tw.cshtml');
    for (const atributo of ['data-credito-pago-form', 'data-pago-preview-url', 'data-preview-valid', 'data-result-present', 'data-pago-monto', 'data-pago-medio', 'data-pago-confirmar', 'data-pago-preview-status']) {
        expect(pago).toContain(atributo);
    }
    for (const atributo of ['data-credito-adelanto-form', 'data-adelanto-preview-url', 'data-preview-valid', 'data-result-present', 'data-adelanto-medio', 'data-adelanto-confirmar', 'data-adelanto-preview-status']) {
        expect(adelanto).toContain(atributo);
    }
    for (const clave of ['aprobar', 'rechazar', 'cancelar']) {
        expect(DETAILS).toContain(`id="btn-${clave}"`);
        expect(DETAILS).toContain(`data-credito-dialog-open="${clave}"`);
    }
});

for (const [clave, focoInicial] of [['aprobar', '.cred-dlg__actions [data-credito-dialog-close]'], ['rechazar', 'textarea'], ['cancelar', 'textarea']]) {
    test(`diálogo ${clave}: modal, foco inicial, Esc, fondo y botones de cierre sin enviar`, async ({ page }) => {
        const { envios, errores } = await montar(page, DETALLE, SCRIPTS_DETALLE);
        const dialogo = page.locator(`#modal-${clave}`);

        await abrirConTeclado(page, clave);
        expect(await dialogo.evaluate((d) => d.matches(':modal'))).toBe(true);
        await expect(dialogo.locator(focoInicial)).toBeFocused();
        await page.keyboard.press('Escape');
        await expect(dialogo).toBeHidden();
        await expect(page.locator(`#btn-${clave}`)).toBeFocused();

        await abrirConTeclado(page, clave);
        await page.mouse.click(5, 5);
        await expect(dialogo).toBeHidden();

        for (const cierre of await dialogo.locator('[data-credito-dialog-close]').all()) {
            await abrirConTeclado(page, clave);
            await cierre.click();
            await expect(dialogo).toBeHidden();
        }
        await asentar(page);
        expect(envios).toEqual([]);
        expect(errores).toEqual([]);
    });
}

test('cancelar crédito: sin motivo no envía; con motivo, el doble click registra un solo POST', async ({ page }) => {
    const { envios, errores } = await montar(page, DETALLE, SCRIPTS_DETALLE);
    await abrirConTeclado(page, 'cancelar');
    const enviar = page.locator('#modal-cancelar button[type="submit"]');
    await enviar.click();
    await asentar(page);
    expect(envios).toEqual([]);
    await expect(enviar).toBeEnabled();

    await page.locator('#credito-cancelar-motivo').fill('Motivo');
    await enviar.dblclick();
    await expect.poll(() => envios.length).toBe(1);
    await expect(enviar).toBeDisabled();
    await asentar(page);
    expect(envios).toEqual([{ metodo: 'POST', ruta: '/Credito/Cancelar' }]);
    expect(errores).toEqual([]);
});

test('punitorios: abrir con teclado carga el panel y el foco vuelve al botón', async ({ page }) => {
    const { errores } = await montar(page, DETALLE, SCRIPTS_DETALLE, async (_req, route) => {
        await new Promise((r) => setTimeout(r, 200));
        await route.fulfill({ contentType: 'text/html', body: '<p id="cargado">Detalle</p>' });
    });
    const boton = page.locator('[aria-controls="panel-5"]');
    await boton.focus();
    await page.keyboard.press('Enter');
    await expect(page.locator('#cargado')).toBeVisible();
    await expect(boton).toBeFocused();
    await expect(boton).toHaveAttribute('aria-expanded', 'true');
    expect(errores).toEqual([]);
});

const PREVIEW = (total) => JSON.stringify({ totalCaja: total, fechaComercial: '2026-01-02' });
const respuestaJson = (route, total) => route.fulfill({ contentType: 'application/json', body: PREVIEW(total) });

test('cobro: una vista previa atrasada no habilita la confirmación de datos que ya cambiaron', async ({ page }) => {
    const pendientes = [];
    await montar(page, COBRO, ['credito-module.js', 'credito-pagar-cuota.js'], (_req, route) => { pendientes.push(route); });
    const confirmar = page.locator('[data-pago-confirmar]');

    await page.locator('[data-pago-medio]').selectOption('2');
    await expect.poll(() => pendientes.length).toBe(1);
    // Cambia el importe con la primera respuesta todavía en vuelo.
    await page.locator('[data-pago-monto]').fill('50');
    await expect(confirmar).toBeDisabled();
    await respuestaJson(pendientes[0], 100).catch(() => {}); // el pedido abortado puede rechazar la respuesta
    await expect.poll(() => pendientes.length).toBe(2);
    await expect(confirmar).toBeDisabled();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toHaveText('—');

    await respuestaJson(pendientes[1], 50);
    await expect(confirmar).toBeEnabled();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toContainText('50,00');
});

test('adelanto: al cambiar el medio se bloquea hasta recibir la vista previa de ese medio', async ({ page }) => {
    const pendientes = [];
    await montar(page, ADELANTO, ['credito-module.js', 'credito-adelanto.js'], (_req, route) => { pendientes.push(route); });
    const confirmar = page.locator('[data-adelanto-confirmar]');
    await expect(confirmar).toBeEnabled();

    await page.locator('[data-adelanto-medio]').selectOption('2');
    await expect.poll(() => pendientes.length).toBe(1);
    await expect(confirmar).toBeDisabled();
    await page.locator('[data-adelanto-medio]').selectOption('1');
    await expect.poll(() => pendientes.length).toBe(2);
    await respuestaJson(pendientes[0], 999).catch(() => {});
    await asentar(page);
    await expect(confirmar).toBeDisabled();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toHaveText('—');

    await respuestaJson(pendientes[1], 75);
    await expect(confirmar).toBeEnabled();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toContainText('75,00');
});

for (const [nombre, cuerpo, script, prefijo, ruta] of [
    ['cobro', COBRO, 'credito-pagar-cuota.js', 'pago', '/Credito/PagarCuota/5'],
    ['adelanto', ADELANTO, 'credito-adelanto.js', 'adelanto', '/Credito/AdelantarCuota/4'],
]) {
    test(`${nombre}: un envío cancelado por validación no deja el botón bloqueado y luego se registra una sola vez`, async ({ page }) => {
        const { envios, errores } = await montar(page, cuerpo, ['credito-module.js', script]);
        const confirmar = page.locator(`[data-${prefijo}-confirmar]`);
        await page.evaluate(() => {
            window.cancelarEnvio = true;
            document.addEventListener('submit', (e) => { if (window.cancelarEnvio) e.preventDefault(); });
        });
        await confirmar.click();
        await expect(confirmar).toBeEnabled();
        await expect(page.locator(`[data-${prefijo}-preview-status]`)).toContainText('Revisá los datos');
        expect(envios).toEqual([]);

        await page.evaluate(() => { window.cancelarEnvio = false; });
        await page.evaluate(() => {
            const form = /** @type {HTMLFormElement} */ (document.querySelector('form'));
            form.requestSubmit();
            form.requestSubmit();
        });
        await expect.poll(() => envios.length).toBe(1);
        await expect(confirmar).toBeDisabled();
        await asentar(page);
        expect(envios).toEqual([{ metodo: 'POST', ruta }]);
        expect(errores).toEqual([]);
    });
}
