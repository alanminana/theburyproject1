// @ts-check
/**
 * Mercado Libre — control del modo real: contratos de interacción de «Activar modo real» y «Volver a simulación» sobre el confirmador
 * global (foco inicial en «Cancelar», Escape no envía, un solo POST aunque se insista) y la validación nativa del formulario de
 * activación (declaraciones, motivo, contraseña y la frase «MODO REAL»). Además verifica que las vistas reales declaran ese contrato,
 * para que el formulario sintético de esta prueba no se aparte del real.
 *
 * Sin app ni base: csp-actions.js, shared-ui.js y el partial del confirmador reales en una página sintética con CSP estricta; los
 * envíos se cuentan con page.route. Nada llega a Mercado Libre.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js mercadolibre-modo-real
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const leer = (rel) => fs.readFileSync(path.join(RAIZ, rel), 'utf8').replace(/\r\n/g, '\n');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

async function montar(page, cuerpo, { demora = 0 } = {}) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"></head><body>${cuerpo}${PARTIAL}<script src="/csp-actions.js"></script><script src="/shared-ui.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/pagina') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ ruta: url.pathname, datos: new URLSearchParams(req.postData() ?? '') });
        if (demora) await new Promise((r) => setTimeout(r, demora));
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/pagina`);
    return { envios, errores };
}

// Espejo del formulario de Views/MercadoLibre1/ModoReal.cshtml (mismos nombres, restricciones y atributos del confirmador).
const ACTIVAR = `
<form method="post" action="/MercadoLibre/ActivarModoReal" data-prevent-double-submit data-ml-activar
      data-confirm="Mercado Libre pasa a modo real con la cuenta TIENDA_QA (user_id 990000123)."
      data-confirm-title="Pasar Mercado Libre a modo real" data-confirm-label="Sí, activar modo real">
  <input type="hidden" name="RowVersion" value="AAAAAAAAB9E=">
  <fieldset><legend>Advertencias</legend>
    <label><input type="checkbox" name="AdvertenciasLeidas" value="A4" required> A4 · Notificaciones apagadas</label></fieldset>
  <fieldset><legend>Declaraciones</legend>
    <label><input type="checkbox" name="DeclaraRespaldo" value="true" required> O1</label>
    <label><input type="checkbox" name="DeclaraAutorizacion" value="true" required> O2</label>
    <label><input type="checkbox" name="DeclaraLectura" value="true" required> O3</label>
    <label><input type="checkbox" name="DeclaraWebhook" value="true" required> O4</label></fieldset>
  <label for="m">Motivo</label><textarea id="m" name="Motivo" required minlength="5" maxlength="300"></textarea>
  <label for="c">Tu contraseña</label><input id="c" name="Contrasena" type="password" autocomplete="current-password" required>
  <label for="f">Para confirmar, escribí MODO REAL</label><input id="f" name="Confirmacion" type="text" required pattern="MODO REAL" autocomplete="off">
  <a href="/MercadoLibre/Configuracion">Volver sin activar</a>
  <button type="submit">Activar modo real</button>
</form>`;

// Espejo de Views/MercadoLibre1/_MlVolverSimulacion.cshtml.
const VOLVER = `
<form method="post" action="/MercadoLibre/VolverASimulacion" data-prevent-double-submit data-ml-volver
      data-confirm="Mercado Libre vuelve a simulación ahora." data-confirm-title="Volver a modo simulación"
      data-confirm-label="Volver a simulación" data-confirm-tone="primary">
  <label for="v">Motivo para volver a simulación</label><textarea id="v" name="motivo" required minlength="5" maxlength="300"></textarea>
  <button type="submit">Volver a simulación</button>
</form>`;

const dialogo = (page) => page.locator('#confirmModal');
const cancelar = (page) => dialogo(page).getByRole('button', { name: 'Cancelar', exact: true });

async function completarActivacion(page) {
    for (const casilla of ['A4 · Notificaciones apagadas', 'O1', 'O2', 'O3', 'O4']) await page.getByLabel(casilla).check();
    await page.getByLabel('Motivo').fill('Habilitar el canal real (prueba)');
    await page.getByLabel('Tu contraseña').fill('clave-sintetica');
    await page.getByLabel('Para confirmar, escribí MODO REAL').fill('MODO REAL');
}

test('activar: sin las declaraciones o con la frase mal escrita no abre el diálogo ni envía', async ({ page }) => {
    const { envios, errores } = await montar(page, ACTIVAR);
    const boton = page.getByRole('button', { name: 'Activar modo real' });

    await boton.click();
    await expect(dialogo(page)).toBeHidden();

    await completarActivacion(page);
    await page.getByLabel('Para confirmar, escribí MODO REAL').fill('modo real');
    await boton.click();
    await expect(dialogo(page)).toBeHidden();
    expect(await page.getByLabel('Para confirmar, escribí MODO REAL').evaluate((i) => /** @type {HTMLInputElement} */ (i).validity.patternMismatch)).toBe(true);

    await page.getByLabel('Para confirmar, escribí MODO REAL').fill('MODO REAL');
    await page.getByLabel('O3').uncheck();
    await boton.click();
    await expect(dialogo(page)).toBeHidden();

    expect(envios).toEqual([]);
    await expect(boton).toBeEnabled();
    expect(errores).toEqual([]);
});

test('activar: el diálogo enfoca «Cancelar», Escape no envía y confirmar manda un solo POST', async ({ page }) => {
    const { envios, errores } = await montar(page, ACTIVAR, { demora: 600 });
    const boton = page.getByRole('button', { name: 'Activar modo real' });
    await completarActivacion(page);

    await boton.click();
    await expect(dialogo(page)).toBeVisible();
    await expect(cancelar(page)).toBeFocused();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Pasar Mercado Libre a modo real');
    await expect(page.locator('#confirmModalBody')).toContainText('TIENDA_QA (user_id 990000123)');
    await expect(page.locator('#confirmModalAction')).toHaveText('Sí, activar modo real');
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await page.waitForTimeout(300);
    expect(envios).toEqual([]);
    await expect(boton).toBeEnabled();

    await boton.click();
    await cancelar(page).click();
    await expect(dialogo(page)).toBeHidden();
    expect(envios).toEqual([]);

    await boton.click();
    await page.locator('#confirmModalAction').click();
    await expect(boton).toBeDisabled();
    // Insistir (Enter en un campo, otro requestSubmit) no genera un segundo envío.
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('[data-ml-activar]')).requestSubmit());
    if (await dialogo(page).isVisible()) await page.locator('#confirmModalAction').click();
    await page.waitForTimeout(900);

    expect(envios).toHaveLength(1);
    expect(envios[0].ruta).toBe('/MercadoLibre/ActivarModoReal');
    const datos = envios[0].datos;
    expect(datos.get('Confirmacion')).toBe('MODO REAL');
    expect(datos.get('Contrasena')).toBe('clave-sintetica');
    expect(datos.get('RowVersion')).toBe('AAAAAAAAB9E=');
    expect(datos.getAll('AdvertenciasLeidas')).toEqual(['A4']);
    expect(['DeclaraRespaldo', 'DeclaraAutorizacion', 'DeclaraLectura', 'DeclaraWebhook'].map((n) => datos.get(n))).toEqual(['true', 'true', 'true', 'true']);
    expect(errores).toEqual([]);
});

test('volver a simulación: exige motivo, confirma en tono primario, Escape no envía y manda un solo POST', async ({ page }) => {
    const { envios, errores } = await montar(page, VOLVER, { demora: 600 });
    const boton = page.getByRole('button', { name: 'Volver a simulación' });

    await boton.click();
    await expect(dialogo(page)).toBeHidden();
    await page.getByLabel('Motivo para volver a simulación').pressSequentially('Falla');   // tecleado: minlength solo cuenta lo que escribe la persona
    await page.getByLabel('Motivo para volver a simulación').press('Backspace');
    await boton.click();
    await expect(dialogo(page)).toBeHidden();   // menos de 5 caracteres

    await page.getByLabel('Motivo para volver a simulación').fill('Falla en el canal');
    await boton.click();
    await expect(dialogo(page)).toBeVisible();
    await expect(cancelar(page)).toBeFocused();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Volver a modo simulación');
    await expect(page.locator('#confirmModalAction')).not.toHaveClass(/btn-erp-danger--lleno/);
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await page.waitForTimeout(300);
    expect(envios).toEqual([]);

    await boton.click();
    await page.locator('#confirmModalAction').click();
    await expect(boton).toBeDisabled();
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('[data-ml-volver]')).requestSubmit());
    if (await dialogo(page).isVisible()) await page.locator('#confirmModalAction').click();
    await page.waitForTimeout(900);

    expect(envios.map((e) => [e.ruta, e.datos.get('motivo')])).toEqual([['/MercadoLibre/VolverASimulacion', 'Falla en el canal']]);
    expect(errores).toEqual([]);
});

test('vistas: los formularios reales del modo declaran el mismo contrato que esta prueba', () => {
    const activar = leer('Views/MercadoLibre1/ModoReal.cshtml');
    const formActivar = activar.match(/<form asp-action="ActivarModoReal"[\s\S]*?>/)?.[0] ?? '';
    for (const atributo of ['method="post"', 'data-prevent-double-submit', 'data-ml-activar', 'data-confirm="@Model.TextoConfirmacion"',
        'data-confirm-title="Pasar Mercado Libre a modo real"', 'data-confirm-label="Sí, activar modo real"']) {
        expect(formActivar, atributo).toContain(atributo);
    }
    expect(formActivar).not.toContain('data-confirm-tone');   // activar conserva el tono de peligro
    expect(activar).toMatch(/name="Contrasena" type="password" autocomplete="current-password" required/);
    expect(activar).toMatch(/name="Confirmacion" type="text" required pattern="MODO REAL"/);
    expect(activar).toMatch(/name="Motivo" rows="2" required minlength="5" maxlength="300"/);
    for (const nombre of ['AdvertenciasLeidas', 'DeclaraRespaldo', 'DeclaraAutorizacion', 'DeclaraLectura', 'DeclaraWebhook']) {
        expect(activar, nombre).toMatch(new RegExp(`name="${nombre}" value="[^"]+" required`));
    }

    const volver = leer('Views/MercadoLibre1/_MlVolverSimulacion.cshtml');
    const formVolver = volver.match(/<form asp-controller="MercadoLibre" asp-action="VolverASimulacion"[\s\S]*?>/)?.[0] ?? '';
    for (const atributo of ['method="post"', 'data-prevent-double-submit', 'data-ml-volver', 'data-confirm-title="Volver a modo simulación"',
        'data-confirm-label="Volver a simulación"', 'data-confirm-tone="primary"']) {
        expect(formVolver, atributo).toContain(atributo);
    }
    expect(volver).toMatch(/name="motivo" rows="2" required minlength="5" maxlength="300"/);
    expect(volver).not.toMatch(/type="password"/);   // volver no pide contraseña (D3)
});
