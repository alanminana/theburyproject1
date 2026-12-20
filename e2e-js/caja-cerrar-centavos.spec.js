// @ts-check
/**
 * Cerrar caja (revisión de Codex de la tanda de dólares, 2026-12-19): la diferencia del arqueo se compara en centavos, como el servidor
 * (decimal). En coma flotante 99,99 − 100 da 0,0100000000000051 y superaba la tolerancia de un centavo: el script pedía justificar y
 * confirmar un cierre que el servidor acepta sin diferencia.
 * Desde el 2026-12-20 (decisión del propietario) también el cierre exacto pide confirmar, con lo contado a la vista.
 *
 * Sin app ni base: un formulario mínimo con los ids y data-* de Views/Caja/Cerrar_tw.cshtml que usa el caja-cerrar.js real, bajo CSP
 * estricta, con TheBury (formatos y confirmación) simulado.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js caja-cerrar-centavos
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

// confirmAction acepta solo si la prueba lo pide (window.__aceptar): sin eso, la confirmación queda abierta (cancelada). Acepta en otra
// tarea, como el diálogo real: requestSubmit() adentro del propio submit no envía (el formulario está disparando su envío).
const STUB = `window.__confirmaciones = [];
window.TheBury = {
    formatCurrency: (v) => '$ ' + Number(v).toFixed(2),
    formatUsd: (v) => 'US$ ' + Number(v).toFixed(2),
    confirmAction: (mensaje, alConfirmar) => { window.__confirmaciones.push(mensaje); console.info('[confirmacion] ' + mensaje); if (window.__aceptar) setTimeout(alConfirmar); },
    autoDismissToasts: () => {}
};`;

const html = (esperadoPesos, esperadoUsd) => `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head>
<body>
<form id="form-cerrar" method="post" action="/cerrar" data-tolerancia-pesos="0.01" data-tolerancia-dolares="0.01">
  <span id="monto-esperado" data-value="${esperadoPesos}"></span>
  <input class="arqueo-input" name="EfectivoContado" id="efectivo" />
  <span data-caja-efectivo-error></span>
  <div id="result"><span id="total-real"></span><span id="diferencia-valor"></span><span id="diferencia-icon"></span>
    <span id="diferencia-status"></span><p id="diferencia-help"></p></div>
  <div data-caja-justificacion class="hidden"><textarea id="justificacion" name="JustificacionDiferencia"></textarea>
    <span data-caja-justificacion-error></span><span data-valmsg-for="JustificacionDiferencia"></span></div>
  <div data-arqueo-usd data-esperado="${esperadoUsd}">
    <input data-arqueo-usd-input name="DolaresContados" id="usd" required />
    <span data-caja-dolares-error></span>
    <div data-arqueo-usd-resultado><span data-arqueo-usd-valor></span><span data-arqueo-usd-status></span><p data-arqueo-usd-help></p></div>
  </div>
  <div data-caja-justificacion-usd class="hidden"><textarea name="JustificacionDiferenciaDolares"></textarea></div>
  <span data-caja-justificacion-usd-error></span>
  <button type="submit">Cerrar caja</button>
</form>
<script src="/stub.js"></script><script src="/caja-cerrar.js"></script></body></html>`;

async function montar(page, { esperadoPesos = 100, esperadoUsd = 100 } = {}) {
    const errores = [];
    const envios = [];
    // Las confirmaciones se leen de la consola: sobreviven a la navegación del envío (window.__confirmaciones no).
    const confirmaciones = [];
    page.on('console', (m) => {
        if (m.type() === 'error') errores.push(m.text());
        if (m.type() === 'info' && m.text().startsWith('[confirmacion] ')) confirmaciones.push(m.text().slice(15));
    });
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/stub.js') return route.fulfill({ contentType: 'text/javascript', body: STUB });
        if (url.pathname === '/caja-cerrar.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/caja-cerrar.js') });
        if (url.pathname === '/cerrar') {
            envios.push(route.request().postData());
            return route.fulfill({ contentType: 'text/html; charset=utf-8', body: '<!doctype html><title>enviado</title><p>enviado</p>' });
        }
        return route.fulfill({
            contentType: 'text/html; charset=utf-8', body: html(esperadoPesos, esperadoUsd),
            headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src-attr 'unsafe-inline'; img-src data:" },
        });
    });
    await page.goto(`${ORIGIN}/`);
    return { errores, envios, confirmaciones };
}

for (const [contado, rotulo] of [['99.99', 'faltante'], ['100.01', 'sobrante']]) {
    test(`un centavo de ${rotulo} en pesos y en dólares no pide justificar: confirma el cierre sin diferencias y se envía`, async ({ page }) => {
        const { errores, envios, confirmaciones } = await montar(page);
        await page.fill('#efectivo', contado);
        await page.fill('#usd', contado);

        await expect(page.locator('#diferencia-status')).toContainText('Exacto');
        await expect(page.locator('[data-arqueo-usd-status]')).toContainText('Exacto');
        await expect(page.locator('#justificacion')).toBeDisabled();
        await expect(page.locator('[data-caja-justificacion-usd]')).toHaveClass(/hidden/);

        await page.evaluate(() => { window['__aceptar'] = true; });
        await page.click('button[type="submit"]');
        await expect(page).toHaveTitle('enviado');
        expect(envios).toHaveLength(1);
        expect(confirmaciones).toHaveLength(1);
        expect(confirmaciones[0]).toContain('sin diferencias');
        expect(confirmaciones[0]).toContain(`$ ${contado} contados y US$ ${contado}`);
        expect(errores).toEqual([]);
    });
}

test('el cierre exacto no se envía si no se confirma', async ({ page }) => {
    const { errores, envios } = await montar(page);
    await page.fill('#efectivo', '100');
    await page.fill('#usd', '100');

    await page.click('button[type="submit"]');
    await expect.poll(() => page.evaluate(() => window['__confirmaciones'].length)).toBe(1);
    expect(await page.evaluate(() => window['__confirmaciones'][0])).toContain('sin diferencias ($ 100.00 contados y US$ 100.00)');
    expect(envios).toHaveLength(0);
    await expect(page.locator('#form-cerrar')).toBeVisible();
    expect(errores).toEqual([]);
});

test('dos centavos sí son diferencia en las dos monedas: piden justificación y no se envía', async ({ page }) => {
    const { errores, envios } = await montar(page);
    await page.fill('#efectivo', '99.98');
    await page.fill('#usd', '100.02');

    await expect(page.locator('#diferencia-status')).toContainText('Faltante');
    await expect(page.locator('[data-arqueo-usd-status]')).toContainText('Sobrante');
    await expect(page.locator('#justificacion')).toBeEnabled();
    await expect(page.locator('[data-caja-justificacion-usd]')).not.toHaveClass(/hidden/);

    await page.click('button[type="submit"]');
    await expect(page.locator('#justificacion')).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('[data-caja-justificacion-usd] textarea')).toHaveAttribute('aria-invalid', 'true');
    expect(envios).toHaveLength(0);
    expect(errores).toEqual([]);
});

test('importes que en coma flotante no restan exacto (0,1 + 0,2 contra 0,3) quedan exactos', async ({ page }) => {
    const { errores } = await montar(page, { esperadoPesos: 0.3, esperadoUsd: 0.3 });
    await page.fill('#efectivo', String(0.1 + 0.2));
    await page.fill('#usd', String(0.1 + 0.2));

    await expect(page.locator('#diferencia-status')).toContainText('Exacto');
    await expect(page.locator('#diferencia-valor')).toHaveText('$ 0.00');
    await expect(page.locator('[data-arqueo-usd-valor]')).toHaveText('US$ 0.00');
    expect(errores).toEqual([]);
});
