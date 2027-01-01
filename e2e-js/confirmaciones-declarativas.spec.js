// @ts-check
/**
 * GLOB-03A — data-confirm / data-confirm-message sobre el confirmador global.
 *
 * Sin app ni base: csp-actions.js, shared-ui.js y el partial reales en una página sintética servida con CSP estricta
 * (script-src 'self'); los envíos se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js confirmaciones-declarativas
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const CUERPO = `
<form id="f" method="post" action="/alta" data-confirm="¿Guardar?">
  <input id="monto" name="monto" required value="10">
  <button id="guardar" type="submit" name="accion" value="guardar">Guardar</button>
  <button id="otraRuta" type="submit" name="accion" value="otra" formaction="/otra" formnovalidate>Otra</button>
  <button id="porGet" type="submit" formmethod="get" formaction="/consulta" name="q" value="1">Consultar</button>
</form>
<form id="m" method="post" action="/baja" data-confirm-message="¿Eliminar caja?" data-confirm-title="Eliminar"
      data-confirm-label="Sí, eliminar" data-confirm-tone="primary" data-prevent-double-submit>
  <button id="baja" type="submit">Baja</button>
</form>
<form id="s" method="post" action="/fn" data-confirm="¿Con función?" data-submit-fn="stepRow"><button id="conFn" type="submit">fn</button></form>
<div><button id="oculto" type="button" data-action="submit-closest-form" data-closest="div" data-form=".f-oculto">icono</button>
  <form class="f-oculto" method="post" action="/oculto" data-confirm="¿Desvincular?" style="display:none"></form></div>
<form id="b" method="post" action="/boton"><button id="enForm" type="submit" name="p" value="9" data-confirm="¿Desactivar?">Desactivar</button></form>
<div id="padre" data-action="call" data-fn="activateTab">
  <button id="accion" type="button" data-confirm="¿Quitar?" data-action="toggle-hide" data-toggle="t" data-hide="h"><span id="hijo">quitar</span></button>
</div>
<div id="t" class="hidden">T</div><div id="h">H</div>
<a id="enlace" href="/destino" data-confirm="¿Salir?">salir</a>
<form id="e" method="post" action="/anular" data-erp-errores data-confirm-message="¿Anular los cheques?">
  <label for="motivo">Motivo</label><input id="motivo" name="motivo" required>
  <button id="anular" type="submit">Anular</button>
</form>`;

const PAGINA_JS = `
window.llamadas = { fn: 0, envios: 0, tab: 0, validar: 0 };
window.fnDevuelve = true;
window.stepRow = function () { window.llamadas.fn++; return window.fnDevuelve; };
window.activateTab = function () { window.llamadas.tab++; };
window.bloquear = false;
document.getElementById('f').addEventListener('submit', function (e) {
  window.llamadas.validar++;
  if (window.bloquear) e.preventDefault();
});`;

async function montar(page, { scripts = ['csp-actions.js', 'shared-ui.js'], partial = true } = {}) {
    const envios = [];
    const errores = [];
    const nativos = [];
    const respuesta = { aceptar: true };
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await (respuesta.aceptar ? d.accept() : d.dismiss()); });
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/tailwind.css"><link rel="stylesheet" href="/css/palette.css"><link rel="stylesheet" href="/css/theme-ml.css"><link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/erp-legible.css"></head><body class="bg-slate-950 text-slate-100">
${CUERPO}${partial ? PARTIAL : ''}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}<script src="/pagina.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/tailwind.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/tailwind.css') });
        // El confirmador usa el diálogo canónico (erp-legible.css), como en la página real.
        if (url.pathname.startsWith('/css/')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname === '/pagina.js') return route.fulfill({ contentType: 'text/javascript', body: PAGINA_JS });
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ metodo: req.method(), ruta: url.pathname + url.search, datos: req.postData() });
        // 204: el navegador no cambia de documento, así se puede seguir observando la página.
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores, nativos, respuesta };
}

const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const llamadas = (page) => page.evaluate(() => window.llamadas);
const asentar = (page) => page.waitForTimeout(250);

const CIERRES = [
    ['Cancelar', (page) => dialogo(page).getByRole('button', { name: 'Cancelar' }).click()],
    ['Escape', (page) => page.keyboard.press('Escape')],
    ['click en el fondo', (page) => page.mouse.click(5, 5)],
];

for (const [nombre, cerrar] of CIERRES) {
    test(`cancelar con ${nombre} no ejecuta nada en formularios, botones ni enlaces`, async ({ page }) => {
        const { envios, errores, nativos } = await montar(page);
        for (const id of ['#guardar', '#baja', '#conFn', '#oculto', '#enForm', '#hijo', '#enlace']) {
            await page.locator(id).click();
            await expect(dialogo(page)).toBeVisible();
            await cerrar(page);
            await expect(dialogo(page)).toBeHidden();
        }
        await asentar(page);
        expect(envios).toEqual([]);
        expect(await llamadas(page)).toEqual({ fn: 0, envios: 0, tab: 0, validar: 0 });
        await expect(page.locator('#t')).toBeHidden();
        expect(nativos).toEqual([]);
        expect(errores).toEqual([]);
    });
}

for (const [id, esperado] of [
    ['#guardar', { metodo: 'POST', ruta: '/alta', datos: 'monto=10&accion=guardar' }],
    ['#otraRuta', { metodo: 'POST', ruta: '/otra', datos: 'monto=10&accion=otra' }],
    ['#porGet', { metodo: 'GET', ruta: '/consulta?monto=10&q=1', datos: null }],
]) {
    test(`confirmar ${id} envía una sola vez y conserva el botón usado`, async ({ page }) => {
        const { envios, errores } = await montar(page);
        await page.locator(id).click();
        await expect(page.locator('#confirmModalBody')).toHaveText('¿Guardar?');
        expect(envios).toEqual([]);
        await aceptar(page).click();
        await expect.poll(() => envios.length).toBe(1);
        await asentar(page);
        expect(envios).toEqual([esperado]);
        expect((await llamadas(page)).validar).toBe(1);
        expect(errores).toEqual([]);
    });
}

test('formulario inválido: no pregunta ni envía, y después de corregir funciona', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#monto').fill('');
    await page.locator('#guardar').click();
    await asentar(page);
    await expect(dialogo(page)).toBeHidden();
    expect(envios).toEqual([]);
    await page.locator('#otraRuta').click(); // formnovalidate: pregunta igual
    await expect(dialogo(page)).toBeVisible();
    await page.keyboard.press('Escape');
    await page.locator('#monto').fill('5');
    await page.locator('#guardar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toBe('monto=5&accion=guardar');
});

test('con el resumen de errores (data-erp-errores): sin el dato no pregunta, lo muestra; completo, pregunta y envía una vez', async ({ page }) => {
    const { envios, errores } = await montar(page, { scripts: ['csp-actions.js', 'shared-ui.js', 'erp-errores.js'] });
    await page.locator('#anular').click();
    await asentar(page);
    await expect(dialogo(page)).toBeHidden();
    await expect(page.locator('#e .alert-erp-error')).toBeVisible();
    await expect(page.locator('#motivo')).toHaveAttribute('aria-invalid', 'true');
    expect(envios).toEqual([]);

    await page.locator('#motivo').fill('cheques viejos');
    await page.locator('#anular').click();
    await expect(page.locator('#confirmModalBody')).toHaveText('¿Anular los cheques?');
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await asentar(page);
    expect(envios).toEqual([{ metodo: 'POST', ruta: '/anular', datos: 'motivo=cheques+viejos' }]);
    expect(errores).toEqual([]);
});

test('validación JavaScript que falla tras confirmar no deja estado: se vuelve a preguntar', async ({ page }) => {
    const { envios } = await montar(page);
    await page.evaluate(() => { window.bloquear = true; });
    await page.locator('#guardar').click();
    await aceptar(page).click();
    await asentar(page);
    expect(envios).toEqual([]);
    await page.evaluate(() => { window.bloquear = false; });
    await page.locator('#guardar').click();
    await expect(dialogo(page)).toBeVisible();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    expect((await llamadas(page)).validar).toBe(2);
});

test('Enter pide confirmación y el Enter siguiente (foco en Cancelar) no ejecuta', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#monto').press('Enter');
    await expect(dialogo(page)).toBeVisible();
    await page.keyboard.press('Enter');
    await expect(dialogo(page)).toBeHidden();
    await asentar(page);
    expect(envios).toEqual([]);
    await page.locator('#monto').press('Enter');
    await aceptar(page).press('Enter');
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toBe('monto=10&accion=guardar'); // envío implícito: botón por defecto
});

test('doble click: el segundo no responde el diálogo y confirmar dos veces envía una', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#guardar').dblclick();
    await expect(dialogo(page)).toBeVisible();
    // Segundo click de un doble click justo sobre "Confirmar".
    await aceptar(page).dispatchEvent('click', { detail: 2 });
    await asentar(page);
    await expect(dialogo(page)).toBeVisible();
    expect(envios).toEqual([]);
    await aceptar(page).dblclick();
    await asentar(page);
    expect(envios.length).toBe(1);
});

test('data-confirm-message: título, rótulo y tono; con anti doble envío registra una sola vez', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#baja').click();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Eliminar');
    await expect(aceptar(page)).toHaveText('Sí, eliminar');
    await expect(aceptar(page)).toHaveClass(/btn-erp-primary/);
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('m')).requestSubmit());
    await aceptar(page).click();
    await asentar(page);
    expect(envios.map((e) => e.ruta)).toEqual(['/baja']);
});

test('confirmaciones superpuestas: solo se ejecuta la vigente, una vez', async ({ page }) => {
    const { envios } = await montar(page);
    await page.evaluate(() => {
        /** @type {HTMLFormElement} */ (document.getElementById('f')).requestSubmit();
        /** @type {HTMLFormElement} */ (document.getElementById('b')).querySelector('button').click();
    });
    await expect(page.locator('#confirmModalBody')).toHaveText('¿Desactivar?');
    await aceptar(page).click();
    await asentar(page);
    expect(envios).toEqual([{ metodo: 'POST', ruta: '/boton', datos: 'p=9' }]);
});

test('data-submit-fn corre una vez, después de confirmar, y puede cancelar', async ({ page }) => {
    const { envios } = await montar(page);
    await page.evaluate(() => { window.fnDevuelve = false; });
    await page.locator('#conFn').click();
    expect((await llamadas(page)).fn).toBe(0);
    await aceptar(page).click();
    await asentar(page);
    expect((await llamadas(page)).fn).toBe(1);
    expect(envios).toEqual([]);
    await page.evaluate(() => { window.fnDevuelve = true; });
    await page.locator('#conFn').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    expect((await llamadas(page)).fn).toBe(2);
});

test('formulario oculto disparado por submit-closest-form', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#oculto').click();
    await expect(page.locator('#confirmModalBody')).toHaveText('¿Desvincular?');
    await aceptar(page).click();
    await asentar(page);
    expect(envios.map((e) => e.ruta)).toEqual(['/oculto']);
});

test('botón con data-action: ejecuta una vez y propaga a las acciones de sus ancestros', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#hijo').click();
    await expect(page.locator('#t')).toBeHidden();
    await aceptar(page).click();
    await expect(page.locator('#t')).toBeVisible();
    await expect(page.locator('#h')).toBeHidden();
    expect((await llamadas(page)).tab).toBe(1);
    expect(envios).toEqual([]);
});

test('enlace con data-confirm navega una vez al aceptar', async ({ page }) => {
    const { envios } = await montar(page);
    await page.locator('#enlace').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await asentar(page);
    expect(envios.map((e) => e.ruta)).toEqual(['/destino']);
});

for (const [caso, opciones] of [
    ['sin shared-ui.js', { scripts: ['csp-actions.js'] }],
    ['sin el diálogo en la página', { partial: false }],
]) {
    test(`confirmador no disponible (${caso}): usa confirm() nativo y nunca ejecuta sin preguntar`, async ({ page }) => {
        const { envios, errores, nativos, respuesta } = await montar(page, opciones);
        respuesta.aceptar = false;
        await page.locator('#guardar').click();
        await page.locator('#baja').click();
        await page.locator('#hijo').click();
        await asentar(page);
        expect(envios).toEqual([]);
        await expect(page.locator('#t')).toBeHidden();
        respuesta.aceptar = true;
        await page.locator('#guardar').click();
        await expect.poll(() => envios.length).toBe(1);
        await asentar(page);
        expect(envios.map((e) => e.ruta)).toEqual(['/alta']);
        expect(nativos).toEqual(['¿Guardar?', '¿Eliminar caja?', '¿Quitar?', '¿Guardar?']);
        expect(errores).toEqual([]);
    });
}
