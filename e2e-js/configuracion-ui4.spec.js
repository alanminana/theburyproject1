// @ts-check
/**
 * Configuración general (Datos de cliente, Rentabilidad, Prefijos, Envíos y armados, Recálculo de puntajes):
 * aviso de cambios sin guardar, validación junto al campo, un solo envío y confirmación del recálculo.
 *
 * Sin app ni base: corre los scripts reales de Configuración, csp-actions.js, shared-ui.js y el confirmador bajo CSP estricta.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js configuracion-ui4
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/^﻿/, '');
const sinComentarios = (razor) => razor.replace(/@\*[\s\S]*?\*@/g, '');
const PARTIAL = sinComentarios(leer('Views/Shared/_ConfirmModal.cshtml'));
const SCORING = sinComentarios(leer('Views/Mantenimiento/ScoringGlobal_tw.cshtml'));
// Con «Aplicar» habilitado, como después de una vista previa con cambios (el servidor decide disabled="@sinAplicar").
const PASOS = (SCORING.match(/<ol class="cfg-pasos"[\s\S]*?<\/ol>/) || [''])[0]
    .replace(/asp-action="(\w+)"/g, 'action="/Mantenimiento/$1"')
    .replace(/\sdisabled="@\w+"/g, '')
    .replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="t">');

const BARRA = `<div class="erp-barra-accion" data-cfg-barra>
  <p data-cfg-estado>Sin cambios pendientes</p>
  <button type="reset" data-cfg-descartar hidden>Descartar</button>
  <button type="submit">Guardar</button>
</div>`;

const SCRIPTS = ['configuracion-general', 'configuracion-pagos', 'credito-personal-config', 'configuracion-datos']
    .map((nombre) => `<script src="/js/${nombre}.js"></script>`).join('');

async function montar(page, cuerpo) {
    const posts = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/theme-ml.css"><link rel="stylesheet" href="/css/erp-legible.css"><link rel="stylesheet" href="/css/configuracion-general.css"></head>
<body><div class="cfg-page">${cuerpo}</div>${PARTIAL}<script src="/js/csp-actions.js"></script><script src="/js/shared-ui.js"></script>${SCRIPTS}</body></html>`;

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

const click = (page, selector) => page.evaluate((s) => /** @type {HTMLElement} */ (document.querySelector(s)).click(), selector);

test('las vistas de configuración protegen el envío y marcan sus formularios', () => {
    for (const vista of ['ConfiguracionCliente', 'ConfiguracionRentabilidad', 'PrefijosNumeracion', 'ServiciosVenta']) {
        const texto = sinComentarios(leer(`Views/${vista}/Index_tw.cshtml`));
        expect(texto, vista).toMatch(/data-cfg-form data-prevent-double-submit/);
        expect(texto, vista).not.toMatch(/<style|\sstyle=|\son[a-z]+=/);
    }
    expect(PASOS.match(/<form /g)).toHaveLength(2);
});

test('el aviso de cambios sin guardar aparece, se descarta y protege la salida', async ({ page }) => {
    const { errores } = await montar(page, `<form method="post" action="/guardar" data-cfg-form>
      <label for="d">Días</label><input id="d" name="Dias" type="number" value="180">${BARRA}</form>`);
    const estado = page.locator('[data-cfg-estado]');
    const descartar = page.getByRole('button', { name: 'Descartar' });
    await expect(estado).toHaveText('Sin cambios pendientes');
    await expect(descartar).toBeHidden();

    await page.locator('#d').fill('90');
    await expect(estado).toHaveText('Hay cambios sin guardar');
    const bloqueada = await page.evaluate(() => !window.dispatchEvent(new Event('beforeunload', { cancelable: true })));
    expect(bloqueada).toBe(true);

    await descartar.click();
    await expect(page.locator('#d')).toHaveValue('180');
    await expect(estado).toHaveText('Sin cambios pendientes');
    expect(await page.evaluate(() => !window.dispatchEvent(new Event('beforeunload', { cancelable: true })))).toBe(false);
    expect(errores).toEqual([]);
});

test('un formulario devuelto con errores se presenta como pendiente y la solo lectura no avisa', async ({ page }) => {
    const { errores } = await montar(page, `<form method="post" action="/a" data-cfg-form data-cfg-rechazado="si"><input name="x" value="1">${BARRA}</form>
      <form method="post" action="/b" data-cfg-form data-cfg-rechazado="no"><input name="y" value="1" readonly><div data-cfg-barra><a href="/">Cancelar</a></div></form>`);
    await expect(page.locator('[data-cfg-estado]')).toHaveText('Hay cambios sin guardar');
    await expect(page.getByRole('button', { name: 'Descartar' })).toBeHidden();
    expect(errores).toEqual([]);
});

test('un dato inválido dentro de una sección plegada la abre y recibe el foco', async ({ page }) => {
    const { posts, errores } = await montar(page, `<form method="post" action="/guardar" data-cfg-form><details class="erp-seccion"><summary>Plazos</summary>
      <label for="d">Días</label><input id="d" name="Dias" type="number" min="1" value="0" data-cfg-validar data-msg-minimo="Ingresá al menos 1 día."><span id="d-error"></span></details>${BARRA}</form>`);
    await expect(page.locator('#d')).toBeHidden();
    await page.getByRole('button', { name: 'Guardar' }).click();
    await expect(page.locator('#d')).toBeVisible();
    await expect(page.locator('#d')).toBeFocused();
    await expect(page.locator('#d-error')).toHaveText('Ingresá al menos 1 día.');
    expect(posts).toHaveLength(0);
    expect(errores).toEqual([]);
});

test('un dato inválido se anuncia una sola vez, con su rótulo, en el anunciador de la página', async ({ page }) => {
    const { errores } = await montar(page, `<form method="post" action="/guardar" data-cfg-form>
      <label for="d">Días</label><input id="d" name="Dias" type="number" min="1" value="3" data-cfg-validar data-msg-minimo="Ingresá al menos 1 día."><span id="d-error"></span>
      <label for="n">Nombre</label><input id="n" name="Nombre">${BARRA}</form>`);
    const anunciador = page.locator('[data-cfg-anunciador]');
    await expect(anunciador).toHaveAttribute('aria-live', 'polite');
    await expect(page.locator('#d-error')).not.toHaveAttribute('role', /.+/);

    await page.locator('#d').fill('0');
    await page.keyboard.press('Tab');
    await expect(page.locator('#d-error')).toHaveText('Ingresá al menos 1 día.');
    await expect(anunciador).toHaveText('Días: Ingresá al menos 1 día.');

    await page.locator('#d').fill('2');
    await page.keyboard.press('Tab');
    await expect(page.locator('#d-error')).toHaveText('');
    await expect(anunciador).toHaveText('');
    expect(errores).toEqual([]);
});

test('ventana: Esc sin cambios cierra; con algo escrito pregunta antes y «Seguir escribiendo» conserva lo escrito', async ({ page }) => {
    const { posts, errores } = await montar(page, `<button type="button" data-dialogo-abrir="v">Agregar</button>
      <dialog id="v" class="erp-dialogo" aria-labelledby="v-t"><form method="post" action="/agregar"><h2 id="v-t">Agregar</h2>
        <label for="c">Cuotas</label><input id="c" name="Cuotas" value="3">
        <button type="button" data-dialogo-cerrar>Cancelar</button><button type="submit">Guardar</button></form></dialog>`);
    const ventana = page.locator('#v');
    const confirmar = page.locator('#confirmModal');

    await page.getByRole('button', { name: 'Agregar' }).click();
    await expect(ventana).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(ventana).toBeHidden();
    await expect(confirmar).toBeHidden();

    await page.getByRole('button', { name: 'Agregar' }).click();
    await page.locator('#c').fill('6');
    await page.keyboard.press('Escape');
    await expect(confirmar).toBeVisible();
    await expect(confirmar).toContainText('todavía no se guardó');
    await expect(ventana).toHaveJSProperty('open', true);
    await confirmar.getByRole('button', { name: 'Seguir escribiendo' }).click();
    await expect(confirmar).toBeHidden();
    await expect(ventana).toBeVisible();
    await expect(page.locator('#c')).toHaveValue('6');

    await page.locator('#c').fill('9');
    await page.keyboard.press('Escape');
    await confirmar.getByRole('button', { name: 'Cerrar sin guardar' }).click();
    await expect(ventana).toBeHidden();
    await expect(confirmar).toBeHidden();

    // «Cancelar» es una elección expresa: cierra sin preguntar.
    await page.getByRole('button', { name: 'Agregar' }).click();
    await page.locator('#c').fill('12');
    await ventana.getByRole('button', { name: 'Cancelar' }).click();
    await expect(ventana).toBeHidden();
    await expect(confirmar).toBeHidden();
    expect(posts).toHaveLength(0);
    expect(errores).toEqual([]);
});

test('prefijos: el ejemplo sigue lo escrito y un formato inválido no se envía', async ({ page }) => {
    const { posts, errores } = await montar(page, `<form method="post" action="/PrefijosNumeracion/Guardar" data-cfg-form data-prevent-double-submit>
      <label for="p">Prefijo de Venta</label><output id="p-ejemplo" data-sufijo="-202610-000001">VTA-202610-000001</output>
      <input id="p" name="Items[0].Prefijo" value="VTA" maxlength="5" pattern="\\s*[A-Za-z0-9]+(-[A-Za-z0-9]+)*\\s*" data-defecto="VTA"
             data-cfg-prefijo data-cfg-validar data-msg-formato="Usá letras o números." aria-describedby="p-error">
      <span class="cfg-error" id="p-error" role="alert"></span>${BARRA}</form>`);

    await page.locator('#p').fill('ab-c');
    await expect(page.locator('#p-ejemplo')).toHaveText('AB-C-202610-000001');
    await page.locator('#p').fill('');
    await expect(page.locator('#p-ejemplo')).toHaveText('VTA-202610-000001');

    await page.locator('#p').fill('!!');
    await page.getByRole('button', { name: 'Guardar' }).click();
    await expect(page.locator('#p-error')).toHaveText('Usá letras o números.');
    await expect(page.locator('#p')).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('#p')).toBeFocused();
    expect(posts).toHaveLength(0);

    await page.locator('#p').fill('VQA');
    await expect(page.locator('#p-error')).toBeEmpty();
    await click(page, 'button[type="submit"]');
    await click(page, 'button[type="submit"]');
    await expect.poll(() => posts.length).toBe(1);
    await page.waitForTimeout(1100);
    expect(posts).toHaveLength(1);
    expect(posts[0].datos.get('Items[0].Prefijo')).toBe('VQA');
    expect(errores).toEqual([]);
});

test('rentabilidad: la escala sigue los valores y un rango invertido oculta la leyenda', async ({ page }) => {
    const { errores } = await montar(page, `<input data-cfg-bajo type="number" value="20"><input data-cfg-alto type="number" value="35">
      <p data-cfg-escala-aviso hidden>Rango inválido</p>
      <svg data-cfg-escala viewBox="0 0 100 8"><rect data-cfg-tramo="bajo"></rect><rect data-cfg-tramo="medio"></rect><rect data-cfg-tramo="alto"></rect></svg>
      <ul data-cfg-leyenda><li>Menos de <span data-cfg-valor-bajo></span>, desde <span data-cfg-valor-alto></span></li></ul>`);
    await expect(page.locator('[data-cfg-tramo="medio"]')).toHaveAttribute('width', '15');

    await page.locator('[data-cfg-bajo]').fill('50');
    await expect(page.locator('[data-cfg-escala-aviso]')).toBeVisible();
    await expect(page.locator('[data-cfg-leyenda]')).toBeHidden();

    await page.locator('[data-cfg-alto]').fill('60');
    await expect(page.locator('[data-cfg-leyenda]')).toBeVisible();
    await expect(page.locator('[data-cfg-tramo="alto"]')).toHaveAttribute('width', '40');
    await expect(page.locator('[data-cfg-valor-bajo]')).toHaveText('50 %');
    expect(errores).toEqual([]);
});

test('recálculo: cancelar no envía ni bloquea; confirmar envía una vez y bloquea las dos acciones', async ({ page }) => {
    const { posts, errores } = await montar(page, `${PASOS}<p data-cfg-ocupado role="status"></p>`);
    const ejecutar = page.locator('.cfg-paso--escribe').getByRole('button', { name: 'Aplicar' });
    const previa = page.getByRole('button', { name: 'Ver qué cambiaría' });
    const modal = page.locator('#confirmModal');

    await ejecutar.click();
    await expect(modal).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();
    await expect(ejecutar).toBeEnabled();
    await expect(previa).toBeEnabled();
    expect(posts).toHaveLength(0);

    await ejecutar.click();
    await modal.getByRole('button', { name: 'Aplicar' }).click();
    await expect(ejecutar).toBeDisabled();
    await expect(previa).toBeDisabled();
    await expect(page.locator('[data-cfg-ocupado]')).toContainText('No cierres la página');
    await page.waitForTimeout(1100);
    expect(posts).toHaveLength(1);
    expect(posts[0].datos.get('preview')).toBe('false');
    expect(errores).toEqual([]);
});

test('recálculo: un corte de red libera las dos acciones sin reenviar', async ({ page }) => {
    const { posts, errores } = await montar(page, `${PASOS}<p data-cfg-ocupado role="status"></p>`);
    const ejecutar = page.locator('.cfg-paso--escribe').getByRole('button', { name: 'Aplicar' });
    const previa = page.getByRole('button', { name: 'Ver qué cambiaría' });

    await ejecutar.click();
    await page.locator('#confirmModal').getByRole('button', { name: 'Aplicar' }).click();
    await expect(previa).toBeDisabled();

    await page.evaluate(() => window.dispatchEvent(new Event('offline')));
    await expect(ejecutar).toBeEnabled();
    await expect(previa).toBeEnabled();
    await expect(page.locator('[data-cfg-ocupado]')).toHaveText('');
    await page.waitForTimeout(1100);
    expect(posts).toHaveLength(1);
    expect(errores).toEqual([]);
});

test('recálculo: sin vista previa «Aplicar» llega deshabilitado y un corte de red no lo habilita', async ({ page }) => {
    const sinMirar = PASOS.replace('<button type="submit" class="btn-erp-secondary"', '<button type="submit" class="btn-erp-secondary" disabled');
    const { posts, errores } = await montar(page, `${sinMirar}<p data-cfg-ocupado role="status"></p>`);
    const ejecutar = page.locator('.cfg-paso--escribe').getByRole('button', { name: 'Aplicar' });
    const previa = page.getByRole('button', { name: 'Ver qué cambiaría' });

    await expect(ejecutar).toBeDisabled();
    await previa.click();
    await expect(previa).toBeDisabled();
    await page.evaluate(() => window.dispatchEvent(new Event('offline')));
    await expect(previa).toBeEnabled();
    await expect(ejecutar).toBeDisabled();
    await page.waitForTimeout(1100);
    expect(posts).toHaveLength(1);
    expect(posts[0].datos.get('preview')).toBe('true');
    expect(errores).toEqual([]);
});

test('recálculo: la vista previa demorada se envía una sola vez', async ({ page }) => {
    const { posts } = await montar(page, `${PASOS}<p data-cfg-ocupado role="status"></p>`);
    const selector = 'input[name="preview"][value="true"] ~ button';
    await click(page, selector);
    await click(page, selector);
    await page.waitForTimeout(1100);
    expect(posts).toHaveLength(1);
    expect(posts[0].datos.get('preview')).toBe('true');
});

// Crédito personal: «Agregar el plan» guarda solo el plan (formaction propio). La ventana está dentro del formulario de la página.
const CREDITO = `<form id="credito-config-form" method="post" action="/ConfiguracionPago/CreditoPersonal" data-cfg-form>
  <label for="tasa">Recargo general</label><input id="tasa" name="DefaultsGlobales.TasaMensual" type="number" value="5">
  <button type="button" data-dialogo-abrir="m-cuota">Agregar un plan</button>
  <dialog id="m-cuota" class="erp-dialogo" aria-labelledby="m-cuota-t" data-credito-dialogo data-credito-solo>
    <h2 id="m-cuota-t">Agregar un plan</h2>
    <label for="nuevaCuotaCantidad">Cantidad de cuotas</label>
    <input id="nuevaCuotaCantidad" name="nuevaCuotaCantidad" type="number" min="1" max="120" data-obligatorio data-inicial="">
    <div data-credito-otros hidden><p>Tenés cambios sin guardar en la página.</p>
      <button type="button" data-credito-guardar-pagina>Guardar los cambios primero</button>
      <button type="button" data-credito-descartar>Descartarlos</button></div>
    <button type="button" data-dialogo-cerrar>Cancelar</button>
    <button type="submit" data-credito-aceptar formnovalidate formaction="/ConfiguracionPago/AgregarPlanCreditoPersonal">Agregar el plan</button>
  </dialog>
  ${BARRA}
</form>`;

test('crédito personal: Enter en la página guarda la página aunque el primer botón sea el de una ventana cerrada', async ({ page }) => {
    const { posts, errores } = await montar(page, CREDITO);
    await page.locator('#tasa').fill('7');
    await page.locator('#tasa').press('Enter');
    await expect.poll(() => posts.length).toBe(1);
    expect(posts[0].ruta).toBe('/ConfiguracionPago/CreditoPersonal');
    expect(posts[0].datos.get('DefaultsGlobales.TasaMensual')).toBe('7');
    expect(errores).toEqual([]);
});

test('crédito personal: «Guardar los cambios primero» envía la página aunque antes se intentó agregar sin cuotas', async ({ page }) => {
    const { posts, errores } = await montar(page, CREDITO);
    await page.locator('#tasa').fill('8');
    await page.getByRole('button', { name: 'Agregar un plan' }).click();
    const ventana = page.locator('#m-cuota');
    await expect(ventana.getByText('Tenés cambios sin guardar en la página.')).toBeVisible();

    // Sin cantidad, «Agregar el plan» no envía y deja el campo marcado como obligatorio.
    await ventana.getByRole('button', { name: 'Agregar el plan' }).click();
    await expect(page.locator('#nuevaCuotaCantidad')).toBeFocused();
    expect(posts).toHaveLength(0);

    await ventana.getByRole('button', { name: 'Guardar los cambios primero' }).click();
    await expect(ventana).toBeHidden();
    await expect.poll(() => posts.length).toBe(1);
    expect(posts[0].ruta).toBe('/ConfiguracionPago/CreditoPersonal');
    expect(posts[0].datos.get('DefaultsGlobales.TasaMensual')).toBe('8');
    expect(posts[0].datos.get('nuevaCuotaCantidad')).toBe('');
    expect(errores).toEqual([]);
});
