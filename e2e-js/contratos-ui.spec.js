// @ts-check
/**
 * Contratos de crédito: interacciones de Plantillas de contrato y del panel "Generar contrato".
 * Sin app ni base: carga el JS real sobre una página mínima con los mismos ids y data-*; el servidor se
 * simula con page.route. No reemplaza el QA visual de las vistas.
 */
const path = require('path');
const { test, expect } = require('playwright/test');

const JS_DIR = process.env.JS_DIR || path.join(__dirname, '..', 'wwwroot/js');
const ORIGEN = 'http://contratos.test';

async function montar(page, cuerpo, script) {
    await page.route(`${ORIGEN}/**`, (r) => r.fulfill({
        contentType: 'text/html; charset=utf-8',
        body: `<!doctype html><html lang="es"><head><style>.hidden{display:none}</style></head><body>${cuerpo}</body></html>`,
    }));
    await page.goto(`${ORIGEN}/pantalla`);
    await page.addScriptTag({ path: path.join(JS_DIR, script) });
}

test.describe('Plantillas de contrato', () => {
    const PLANTILLA = `<div class="pl-module"><form id="pl-form" method="post" action="${ORIGEN}/guardar"><div id="pl-form-left">
        <button type="button" class="pl-tab" data-tab="general" id="pl-tab-general">General</button>
        <button type="button" class="pl-tab" data-tab="contrato" id="pl-tab-contrato">Contrato</button>
        <section class="pl-section" data-tab="general" id="pl-panel-general">general</section>
        <section class="pl-section" data-tab="contrato" id="pl-panel-contrato">
          <textarea id="TextoContrato" data-editor="TextoContrato"></textarea></section>
        <button type="submit">Guardar</button></div>
        <input type="search" id="pl-var-search"><span id="pl-var-count">1</span><p id="pl-var-empty" hidden>sin coincidencias</p>
        <div class="pl-var-group"><button type="button" class="pl-var-item" data-token="{{COMPRADOR_DNI}}" data-search="COMPRADOR_DNI">DNI</button></div>
      </form></div>
      <style>.pl-has-tabs .pl-section{display:none}.pl-has-tabs .pl-section.is-active{display:block}</style>`;

    test('Enter en el buscador no guarda la plantilla y avisa cuando no hay coincidencias', async ({ page }) => {
        await montar(page, PLANTILLA, 'plantillas-contrato.js');
        let envios = 0;
        page.on('request', (r) => { if (r.method() === 'POST') envios++; });
        await page.fill('#pl-var-search', 'zzz');
        await page.press('#pl-var-search', 'Enter');
        await expect(page.locator('#pl-var-empty')).toBeVisible();
        await page.waitForTimeout(200);
        expect(envios).toBe(0);
        await page.fill('#pl-var-search', 'dni');
        await expect(page.locator('#pl-var-empty')).toBeHidden();
    });

    test('insertar desde la paleta abre el editor donde quedó la variable', async ({ page }) => {
        await montar(page, PLANTILLA, 'plantillas-contrato.js');
        await expect(page.locator('#pl-panel-general')).toHaveAttribute('role', 'tabpanel');
        await page.click('.pl-var-item');
        await expect(page.locator('#pl-panel-contrato')).toBeVisible();
        await expect(page.locator('#TextoContrato')).toBeFocused();
        await expect(page.locator('#TextoContrato')).toHaveValue('{{COMPRADOR_DNI}}');
    });
});

test.describe('Generar contrato', () => {
    const PANEL = `<button id="fondo">fondo</button>
      <dialog open data-contrato-panel aria-label="Generar contrato">
        <a href="${ORIGEN}/venta" data-contrato-cerrar>Cerrar panel</a>
        <div id="contrato-feedback" class="hidden" role="alert" tabindex="-1"></div>
        <p role="status" data-contrato-anuncio></p>
        <a href="#" class="hidden" data-contrato-ver-link>Ver contrato</a>
        <form method="post" action="${ORIGEN}/generar" data-contrato-generar-form>
          <button type="submit" data-contrato-generar-btn>Generar</button></form>
      </dialog>`;

    test('se abre modal y Escape hace lo mismo que la X', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        expect(await page.locator('dialog').evaluate((d) => d.matches(':modal'))).toBe(true);
        await page.keyboard.press('Escape');
        await expect(page).toHaveURL(`${ORIGEN}/venta`);
    });

    test('mientras genera, Escape no abandona la pantalla; al terminar enfoca "Ver contrato"', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        let responder;
        const espera = new Promise((r) => { responder = r; });
        await page.route(`${ORIGEN}/generar`, async (r) => {
            await espera;
            await r.fulfill({ contentType: 'application/json', body: '{"success":true}' });
        });
        await page.evaluate(() => {
            window.open = () => null;
            document.querySelector('[data-contrato-ver-link]').classList.remove('hidden');
        });
        await page.click('[data-contrato-generar-btn]');
        await page.keyboard.press('Escape');
        await page.keyboard.press('Escape');
        await page.waitForTimeout(200);
        await expect(page).toHaveURL(`${ORIGEN}/pantalla`);
        await expect(page.locator('dialog')).toBeVisible();
        responder();
        await expect(page.locator('[data-contrato-ver-link]')).toBeFocused();
        await expect(page.locator('[data-contrato-anuncio]')).toHaveText('Contrato generado');
    });

    test('un 403 sin cuerpo se informa como falta de permiso, no como problema de conexión', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        await page.route(`${ORIGEN}/generar`, (r) => r.fulfill({ status: 403, body: '' }));
        await page.click('[data-contrato-generar-btn]');
        await expect(page.locator('#contrato-feedback')).toHaveText('No tenés permiso para generar el contrato.');
        await expect(page.locator('#contrato-feedback')).toBeFocused();
        await expect(page.locator('[data-contrato-generar-btn]')).toBeEnabled();
    });
});
