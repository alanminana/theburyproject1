// @ts-check
/**
 * GLOB-02A — confirmador global sobre <dialog> nativo.
 *
 * Sin app ni base: carga el partial, csp-actions.js, shared-ui.js, modal-form-base.js y tailwind.css reales en una página sintética.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js confirm-modal-dialog
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const PAGINA = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="/tailwind.css"><link rel="stylesheet" href="/css/palette.css"><link rel="stylesheet" href="/css/theme-ml.css"><link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/erp-legible.css"></head><body class="bg-slate-950 text-slate-100">
<button type="button" id="abrir">Abrir</button>
<button type="button" id="abrirOtro">Abrir otro modal</button>
<dialog id="otro" aria-label="Otro modal" class="m-auto p-4"><button type="button" id="desdeOtro">Eliminar</button></dialog>
<form id="f" method="get" action="/enviado" data-confirm-message="¿Enviar?"><button type="submit" name="accion" value="si">Enviar</button></form>
${PARTIAL}
<script src="/csp-actions.js"></script><script src="/shared-ui.js"></script>
<script>
  window.llamadas = [];
  window.escDebajo = 0;
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' || e.key === 'Tab') window.escDebajo++; });
  var abrir = function () { TheBury.confirmAction('¿Seguro?', function (n) { window.llamadas.push(n); }); };
  document.getElementById('abrir').addEventListener('click', abrir);
  document.getElementById('desdeOtro').addEventListener('click', abrir);
  document.getElementById('abrirOtro').addEventListener('click', function () { document.getElementById('otro').showModal(); });
</script></body></html>`;

async function cargar(page) {
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/tailwind.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/tailwind.css') });
        // El confirmador usa el diálogo canónico (erp-legible.css), como en la página real.
        if (url.pathname.startsWith('/css/')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname === '/shared-ui.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/shared-ui.js') });
        if (url.pathname === '/csp-actions.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/csp-actions.js') });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: url.pathname === '/' ? PAGINA : 'ok' });
    });
    await page.goto(`${ORIGIN}/`);
}

const dialogo = (page) => page.locator('#confirmModal');
const cancelar = (page) => dialogo(page).getByRole('button', { name: 'Cancelar' });
const llamadas = (page) => page.evaluate(() => window.llamadas);
// Por teclado y no con click(): WebKit no enfoca los botones al hacer click.
async function abrirConTeclado(page, selector) {
    await page.locator(selector).focus();
    await page.keyboard.press('Enter');
    await expect(dialogo(page)).toBeVisible();
}

test.beforeEach(async ({ page }) => cargar(page));

test('cerrado no se muestra; abre modal, centrado y con el foco en Cancelar', async ({ page }) => {
    await expect(dialogo(page)).toBeHidden();
    await abrirConTeclado(page, '#abrir');
    expect(await dialogo(page).evaluate((d) => d.matches(':modal'))).toBe(true);
    await expect(cancelar(page)).toBeFocused();
    const caja = await dialogo(page).boundingBox();
    const vista = page.viewportSize();
    expect(Math.abs(caja.x + caja.width / 2 - vista.width / 2)).toBeLessThan(10);
    expect(Math.abs(caja.y + caja.height / 2 - vista.height / 2)).toBeLessThan(2);
});

for (const [nombre, cerrar] of [
    ['Cancelar', (page) => cancelar(page).click()],
    ['la X', (page) => dialogo(page).getByRole('button', { name: 'Cerrar' }).click()],
    ['Escape', (page) => page.keyboard.press('Escape')],
    ['click en el fondo', (page) => page.mouse.click(5, 5)],
]) {
    test(`cerrar con ${nombre} no ejecuta y devuelve el foco`, async ({ page }) => {
        await abrirConTeclado(page, '#abrir');
        await cerrar(page);
        await expect(dialogo(page)).toBeHidden();
        await expect(page.locator('#abrir')).toBeFocused();
        expect(await llamadas(page)).toEqual([]);
    });
}

test('confirmar ejecuta una sola vez aunque se repita el click', async ({ page }) => {
    await abrirConTeclado(page, '#abrir');
    await page.evaluate(() => { const b = document.getElementById('confirmModalAction'); b.click(); b.click(); });
    await expect(dialogo(page)).toBeHidden();
    await expect(page.locator('#abrir')).toBeFocused();
    expect(await llamadas(page)).toEqual(['']);
});

test('aperturas consecutivas solo ejecutan el callback vigente', async ({ page }) => {
    await page.evaluate(() => {
        TheBury.confirmAction('uno', () => window.llamadas.push('uno'), { title: 'Título 1', confirmLabel: 'Sí 1', tone: 'primary' });
        window.closeConfirmModal();
        TheBury.confirmAction('dos', () => window.llamadas.push('dos'));
    });
    await expect(page.locator('#confirmModalLabel')).toHaveText('Confirmar acción');
    await expect(page.locator('#confirmModalAction')).toHaveText('Confirmar');
    await expect(page.locator('#confirmModalAction')).toHaveClass(/btn-erp-danger--lleno/);
    await page.locator('#confirmModalAction').click();
    expect(await llamadas(page)).toEqual(['dos']);
});

test('una confirmación encadenada desde el callback queda abierta', async ({ page }) => {
    await page.evaluate(() => TheBury.confirmAction('uno', () => TheBury.confirmAction('dos', () => window.llamadas.push('dos'))));
    await page.locator('#confirmModalAction').click();
    await expect(page.locator('#confirmModalBody')).toHaveText('dos');
    await expect(dialogo(page)).toBeVisible();
});

test('observaciones: foco en la nota, se entrega su valor y se limpia', async ({ page }) => {
    await page.evaluate(() => TheBury.confirmActionWithNote('¿Resolver?', (n) => window.llamadas.push(n), 'Detalle'));
    const nota = page.locator('#confirmModalNote');
    await expect(nota).toBeFocused();
    await expect(nota).toHaveAttribute('placeholder', 'Detalle');
    await nota.fill('revisado');
    await page.locator('#confirmModalAction').click();
    expect(await llamadas(page)).toEqual(['revisado']);
    await page.evaluate(() => TheBury.confirmActionWithNote('otra', () => {}));
    await expect(nota).toHaveValue('');
});

test('sobre otro modal: queda arriba y Escape cierra solo el confirmador', async ({ page }) => {
    await page.locator('#abrirOtro').click();
    await abrirConTeclado(page, '#desdeOtro');
    await page.evaluate(() => { window.escDebajo = 0; });
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await expect(page.locator('#otro')).toBeVisible();
    await expect(page.locator('#desdeOtro')).toBeFocused();
    expect(await page.evaluate(() => window.escDebajo)).toBe(0);
});

test('Tab no sale a la página de atrás ni llega a sus oyentes', async ({ page }) => {
    await abrirConTeclado(page, '#abrir');
    await page.evaluate(() => { window.escDebajo = 0; });
    for (let i = 0; i < 6; i++) {
        await page.keyboard.press('Tab');
        // Los motores pueden pasar por la barra del navegador (activeElement = body); nunca por la página.
        expect(await page.evaluate(() => document.activeElement === document.body || !!document.activeElement.closest('#confirmModal'))).toBe(true);
    }
    expect(await page.evaluate(() => window.escDebajo)).toBe(0);
});

test('data-confirm-message envía una vez y conserva el botón usado', async ({ page }) => {
    const envios = [];
    page.on('request', (r) => { if (r.url().includes('/enviado')) envios.push(r.url()); });
    await page.locator('#f button').click();
    await expect(page.locator('#confirmModalBody')).toHaveText('¿Enviar?');
    await page.locator('#confirmModalAction').click();
    await page.waitForURL(/enviado/);
    expect(envios).toEqual([`${ORIGIN}/enviado?accion=si`]);
});

test('móvil 360px: entra en pantalla sin desbordar', async ({ page }) => {
    await page.setViewportSize({ width: 360, height: 640 });
    await page.evaluate(() => TheBury.confirmAction('Texto largo '.repeat(200), () => {}));
    const caja = await dialogo(page).boundingBox();
    expect(caja.x).toBeGreaterThanOrEqual(0);
    expect(caja.x + caja.width).toBeLessThanOrEqual(360);
    // El diálogo canónico (erp-dialogo) deja .75rem arriba y abajo.
    expect(caja.height).toBeLessThanOrEqual(640 - 24);
    await page.locator('#confirmModalAction').click();
    await expect(dialogo(page)).toBeHidden();
});
