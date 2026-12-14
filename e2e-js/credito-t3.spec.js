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
    for (const atributo of ['data-credito-pago-form', 'data-pago-preview-url', 'data-preview-valid', 'data-result-present', 'data-pago-monto', 'data-pago-medio', 'data-pago-confirmar', 'data-pago-preview-status',
        'data-pago-rowversion', 'data-pago-datos', 'data-puede-confirmar', 'data-pago-conflicto', 'data-pago-conflicto-importe', 'data-pago-conflicto-total', 'data-pago-conflicto-supera', 'data-pago-conflicto-admite', 'data-pago-conflicto-no-admite', 'data-pago-revisar']) {
        expect(pago).toContain(atributo);
    }
    for (const atributo of ['data-credito-adelanto-form', 'data-adelanto-preview-url', 'data-preview-valid', 'data-result-present', 'data-adelanto-medio', 'data-adelanto-confirmar', 'data-adelanto-preview-status',
        'data-adelanto-rowversion', 'data-adelanto-datos', 'data-puede-confirmar', 'data-cuota-numero', 'data-total-cobrable', 'data-adelanto-cuota-numero', 'data-adelanto-conflicto', 'data-adelanto-conflicto-total', 'data-adelanto-conflicto-admite', 'data-adelanto-conflicto-no-admite', 'data-adelanto-revisar']) {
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

test('cobro y adelanto: si el servidor rechaza el envío, el foco va al mensaje y la pantalla lo muestra', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 700 });
    for (const [cuerpo, script, vista] of [[COBRO, 'credito-pagar-cuota.js', 'PagarCuota'], [ADELANTO, 'credito-adelanto.js', 'AdelantarCuota']]) {
        // El resumen real de la vista, como lo escribe el servidor cuando hay errores.
        const resumen = leer(`Views/Credito/${vista}_tw.cshtml`).match(/<div asp-validation-summary="ModelOnly"[^>]*>/)?.[0] ?? '';
        const conError = resumen.replace('asp-validation-summary="ModelOnly"', 'data-resumen').replace('class="', 'class="validation-summary-errors ');
        await montar(page, `<div style="height:1200px">Datos de la cuota</div>${cuerpo.replace(/(<form[^>]*>)/, `$1${conError}Debe existir una caja abierta</div>`)}`, ['credito-module.js', script]);
        await expect(page.locator('[data-resumen]')).toBeFocused();
        await expect(page.locator('[data-resumen]')).toBeInViewport();
    }
});

// DEF-26: la cuota cambió entre que se abrió la pantalla y la vista previa.
const datosCuota = (total, puede = true) => `<section data-pago-datos data-puede-confirmar="${puede}"><p data-total-texto>Total ${total}</p></section>`;
const COBRO_CUOTA = `
<div data-credito-pago>
  <div data-pago-conflicto role="alert" tabindex="-1" hidden>
    <div data-pago-conflicto-admite><span data-pago-conflicto-importe></span> <span data-pago-conflicto-total></span>
      <p data-pago-conflicto-supera hidden>El importe supera el total</p><button type="button" data-pago-revisar>Revisar</button></div>
    <p data-pago-conflicto-no-admite hidden>La cuota ya no admite cobros</p>
  </div>
  ${datosCuota('1000')}
  <form action="/Credito/PagarCuota/5" method="post" data-credito-pago-form data-pago-preview-url="/preview"
        data-preview-valid="true" data-result-present="false" novalidate>
    <input type="hidden" name="Input.CuotaRowVersionBase64" value="v1" data-pago-rowversion>
    <input type="text" name="Input.MontoIngresado" data-pago-monto value="500" aria-label="Importe">
    <select name="Input.MedioPago" data-pago-medio aria-label="Medio"><option value="Efectivo" selected>Efectivo</option><option value="Transferencia">Transferencia</option></select>
    <textarea name="Input.Observaciones" aria-label="Observaciones">Nota del operador</textarea>
    <button type="button" data-pago-total data-total-cobrable="1000.00">Pagar total</button>
    <p data-pago-preview-status role="status"></p>
    <dd data-preview-field="totalCaja">$ 500,00</dd>
    <button type="submit" data-pago-confirmar>Confirmar pago</button>
  </form>
</div>`;

/** Vista previa que rechaza con 409 mientras el formulario mande la versión vieja; el GET devuelve la pantalla vigente. */
async function montarCambio(page, { version, total, puede = true }) {
    const lecturas = [];
    const registro = await montar(page, COBRO_CUOTA, ['credito-module.js', 'credito-pagar-cuota.js'], (req, route) => {
        const vigente = (req.postData() || '').includes(`\r\n\r\n${version}\r\n`) && version !== 'v1';
        return vigente
            ? route.fulfill({ contentType: 'application/json', body: PREVIEW(500) })
            : route.fulfill({ status: 409, contentType: 'application/json', body: JSON.stringify({ message: 'Mensaje del servidor' }) });
    });
    await page.route(`${ORIGIN}/Credito/PagarCuota/5`, (route) => {
        lecturas.push(route.request().method());
        const boton = puede ? `<button data-pago-total data-total-cobrable="${total}">Pagar total</button>` : '';
        return route.fulfill({
            contentType: 'text/html; charset=utf-8',
            body: `${datosCuota(total, puede)}<input type="hidden" value="${version}" data-pago-rowversion>${boton}`,
        });
    });
    return { ...registro, lecturas };
}

test('cobro: si la cuota cambió, actualiza sus datos, conserva el formulario y no reenvía el pago', async ({ page }) => {
    const { envios, errores, lecturas } = await montarCambio(page, { version: 'v2', total: '300.00' });
    const confirmar = page.locator('[data-pago-confirmar]');
    const aviso = page.locator('[data-pago-conflicto]');

    await page.locator('[data-pago-medio]').selectOption('Transferencia');
    await expect(aviso).toBeVisible();
    await expect(page.locator('[data-pago-rowversion]')).toHaveValue('v2');
    await expect(page.locator('[data-total-texto]')).toHaveText('Total 300.00');
    await expect(page.locator('[data-pago-total]')).toHaveAttribute('data-total-cobrable', '300.00');
    await expect(page.locator('[data-pago-monto]')).toHaveValue('500');
    await expect(page.locator('[data-pago-medio]')).toHaveValue('Transferencia');
    await expect(page.locator('[name="Input.Observaciones"]')).toHaveValue('Nota del operador');
    await expect(page.locator('[data-pago-conflicto-importe]')).toHaveText('$ 500');
    await expect(page.locator('[data-pago-conflicto-total]')).toContainText('300,00');
    await expect(page.locator('[data-pago-conflicto-supera]')).toBeVisible();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toHaveText('—');
    await expect(confirmar).toBeDisabled();
    expect(lecturas).toEqual(['GET']);

    // La confirmación vuelve recién después de una vista previa pedida por el operador, y sigue sin enviarse sola.
    await page.locator('[data-pago-revisar]').click();
    await expect(confirmar).toBeEnabled();
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('cobro: al corregir el importe, el aviso de cuota modificada deja de pedir la corrección', async ({ page }) => {
    await montarCambio(page, { version: 'v2', total: '300.00' });
    await page.locator('[data-pago-medio]').selectOption('Transferencia');
    await expect(page.locator('[data-pago-conflicto-supera]')).toBeVisible();

    await page.locator('[data-pago-monto]').fill('200');
    await expect(page.locator('[data-pago-confirmar]')).toBeEnabled();
    await expect(page.locator('[data-pago-conflicto-importe]')).toHaveText('$ 200');
    await expect(page.locator('[data-pago-conflicto-supera]')).toBeHidden();
});

test('cobro: si la cuota ya no admite cobros, lo dice y no permite confirmar', async ({ page }) => {
    const { envios } = await montarCambio(page, { version: 'v2', total: '0.00', puede: false });

    await page.locator('[data-pago-medio]').selectOption('Transferencia');
    await expect(page.locator('[data-pago-conflicto-no-admite]')).toBeVisible();
    await expect(page.locator('[data-pago-revisar]')).toBeHidden();
    await expect(page.locator('[data-pago-total]')).toBeDisabled();
    await expect(page.locator('[data-pago-confirmar]')).toBeDisabled();
    expect(envios).toEqual([]);
});

test('cobro: un rechazo 409 sin cambio de versión mantiene el mensaje del servidor', async ({ page }) => {
    const { lecturas } = await montarCambio(page, { version: 'v1', total: '1000.00' });

    await page.locator('[data-pago-medio]').selectOption('Transferencia');
    await expect(page.locator('[data-pago-preview-status]')).toHaveText('Mensaje del servidor');
    await expect(page.locator('[data-pago-conflicto]')).toBeHidden();
    await expect(page.locator('[data-preview-field="totalCaja"]')).toHaveText('$ 500,00');
    expect(lecturas).toEqual(['GET']);
});

// DEF-26 en el adelanto: la cuota adelantable puede pasar a ser otra.
const datosAdelanto = (numero, total, puede = true) =>
    `<section data-adelanto-datos data-puede-confirmar="${puede}" data-cuota-numero="${numero}" data-total-cobrable="${total}"><p data-total-texto>Total ${total}</p></section>`;
const avisoAdelanto = (visible) => `
  <div data-adelanto-conflicto role="alert" tabindex="-1" ${visible ? '' : 'hidden'}>
    <p>Cuota <span data-adelanto-cuota-numero>3</span></p>
    <div data-adelanto-conflicto-admite><span data-adelanto-conflicto-total></span><button type="button" data-adelanto-revisar>Revisar</button></div>
    <p data-adelanto-conflicto-no-admite hidden>No admite el adelanto</p>
  </div>`;
const adelantoCuota = (conflictoVisible) => `
<div data-credito-adelanto>
  <p>Cuota <span data-adelanto-cuota-numero>3</span></p>
  ${avisoAdelanto(conflictoVisible)}
  ${datosAdelanto(3, '1000.00')}
  <form action="/Credito/AdelantarCuota/4" method="post" data-credito-adelanto-form data-adelanto-preview-url="/preview"
        data-preview-valid="${conflictoVisible ? 'false' : 'true'}" data-result-present="false">
    <input type="hidden" name="Input.CuotaRowVersionBase64" value="v1" data-adelanto-rowversion>
    <select name="Input.MedioPago" data-adelanto-medio aria-label="Medio"><option value="Efectivo" selected>Efectivo</option><option value="Transferencia">Transferencia</option></select>
    <textarea name="Input.Observaciones" aria-label="Observaciones">Nota del adelanto</textarea>
    <p data-adelanto-preview-status role="status"></p>
    <dd data-preview-field="totalCaja">$ 1.000,00</dd>
    <button type="submit" data-adelanto-confirmar>Registrar adelanto</button>
  </form>
</div>`;

test('adelanto: si la adelantable pasó a ser otra cuota, la nombra, conserva el formulario y no reenvía', async ({ page }) => {
    const lecturas = [];
    const { envios, errores } = await montar(page, adelantoCuota(false), ['credito-module.js', 'credito-adelanto.js'], (req, route) =>
        (req.postData() || '').includes('\r\n\r\nv2\r\n')
            ? route.fulfill({ contentType: 'application/json', body: PREVIEW(800) })
            : route.fulfill({ status: 409, contentType: 'application/json', body: JSON.stringify({ message: 'Mensaje del servidor' }) }));
    await page.route(`${ORIGIN}/Credito/AdelantarCuota/4`, (route) => {
        lecturas.push(route.request().method());
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `${datosAdelanto(2, '800.00')}<input type="hidden" value="v2" data-adelanto-rowversion>` });
    });
    const confirmar = page.locator('[data-adelanto-confirmar]');

    await page.locator('[data-adelanto-medio]').selectOption('Transferencia');
    await expect(page.locator('[data-adelanto-conflicto]')).toBeVisible();
    await expect(page.locator('[data-adelanto-cuota-numero]')).toHaveText(['2', '2']);
    await expect(page.locator('[data-adelanto-rowversion]')).toHaveValue('v2');
    await expect(page.locator('[data-total-texto]')).toHaveText('Total 800.00');
    await expect(page.locator('[data-adelanto-conflicto-total]')).toContainText('800,00');
    await expect(page.locator('[data-adelanto-medio]')).toHaveValue('Transferencia');
    await expect(page.locator('[name="Input.Observaciones"]')).toHaveValue('Nota del adelanto');
    await expect(page.locator('[data-preview-field="totalCaja"]')).toHaveText('—');
    await expect(confirmar).toBeDisabled();
    expect(lecturas).toEqual(['GET']);

    await page.locator('[data-adelanto-revisar]').click();
    await expect(confirmar).toBeEnabled();
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('adelanto: tras un envío rechazado no previsualiza ni habilita solo; lo pide el operador', async ({ page }) => {
    const previas = [];
    const { envios } = await montar(page, adelantoCuota(true), ['credito-module.js', 'credito-adelanto.js'], (_req, route) => {
        previas.push(1);
        return route.fulfill({ contentType: 'application/json', body: PREVIEW(800) });
    });
    const confirmar = page.locator('[data-adelanto-confirmar]');

    await expect(page.locator('[data-adelanto-conflicto]')).toBeFocused();
    await asentar(page);
    expect(previas).toEqual([]);
    await expect(confirmar).toBeDisabled();

    await page.locator('[data-adelanto-revisar]').press('Enter');
    await expect(confirmar).toBeEnabled();
    expect(previas).toHaveLength(1);
    expect(envios).toEqual([]);
});
