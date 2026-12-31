// @ts-check
/**
 * Tope de importes de input-rules.js (Clientes B-19 y Proveedores B-12): pasar el tope no vuelve atrás en silencio, se
 * avisa junto al campo; un campo puede declarar el tope del servidor con data-monto-max.
 *
 * Ejecutar:  npx playwright test -c playwright.js-harness.config.js importe-tope
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const REGLAS = fs.readFileSync(path.join(__dirname, '..', 'wwwroot/js/input-rules.js'), 'utf8');
const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>
<form id="f" method="post" action="/guardar" novalidate>
  <label for="monto">Importe</label><input id="monto" name="Importe" type="number" step="0.01">
  <label for="cxp">Neto</label><input id="cxp" name="Neto" data-rule="monto" data-monto-max="9999999999999" type="number" step="0.01">
  <label for="texto">Monto</label><input id="texto" name="Monto" type="text">
  <button id="enviar">Guardar</button>
</form>
<script src="/input-rules.js"></script></body></html>`;

test.use({ locale: 'es-AR' });

test.beforeEach(async ({ page }) => {
    await page.route(`${ORIGIN}/**`, (route) => new URL(route.request().url()).pathname === '/input-rules.js'
        ? route.fulfill({ contentType: 'text/javascript', body: REGLAS })
        : route.fulfill({ status: route.request().method() === 'POST' ? 204 : 200, contentType: 'text/html', body: PAGINA }));
    await page.goto(`${ORIGIN}/`);
});

async function teclear(page, id, texto) {
    await page.click(id);
    await page.keyboard.type(texto);
}

test('pasar el tope deja el valor anterior y avisa cuál es el máximo, sin marcar el campo como inválido', async ({ page }) => {
    await teclear(page, '#monto', '200000000');
    const campo = page.locator('#monto');
    await expect(campo).toHaveValue('20000000');
    const aviso = page.getByRole('alert');
    await expect(aviso).toHaveText('El importe máximo es $ 20.000.000.');
    await expect(campo).toHaveAttribute('aria-describedby', /monto-aviso-\d+/);
    await expect(campo).not.toHaveAttribute('aria-invalid', 'true');
    await expect(aviso).toHaveClass(/erp-campo__error/);
});

test('el aviso del tope se va con la próxima tecla válida', async ({ page }) => {
    await teclear(page, '#monto', '200000000');
    await expect(page.getByRole('alert')).toBeVisible();
    await page.keyboard.press('Backspace');
    await expect(page.locator('#monto')).toHaveValue('2000000');
    await expect(page.getByRole('alert')).toHaveCount(0);
});

test('un campo con data-monto-max usa ese tope (el del servidor) y no el de la regla compartida', async ({ page }) => {
    await teclear(page, '#cxp', '250000000');
    await expect(page.locator('#cxp')).toHaveValue('250000000');
    await expect(page.getByRole('alert')).toHaveCount(0);
    await expect(page.locator('#cxp')).toHaveAttribute('max', '9999999999999');
});

test('en un campo de texto también avisa el máximo', async ({ page }) => {
    await teclear(page, '#texto', '200000000');
    await expect(page.locator('#texto')).toHaveValue('20000000');
    await expect(page.getByRole('alert')).toHaveText('El importe máximo es $ 20.000.000.');
});
