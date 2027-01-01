// @ts-check
/**
 * GLOB-04 — anti doble envío en Órdenes de compra.
 *
 * Sin app ni base: el markup de los formularios se extrae de las vistas reales (Details, Delete, la fila del listado y Create),
 * con el JS real (csp-actions.js, shared-ui.js, ordencompra-details.js) y el diálogo real, bajo CSP estricta.
 * Cada POST se cuenta con page.route y se responde 204: el documento no cambia, igual que mientras el
 * servidor todavía no respondió.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js ordencompra-doble-envio
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

/** Primer fragmento de la vista que va de `desde` hasta `hasta` (inclusive). */
function fragmento(vista, desde, hasta) {
    const texto = leer(`Views/OrdenCompra/${vista}`);
    const inicio = texto.search(desde);
    const fin = texto.indexOf(hasta, inicio);
    if (inicio < 0 || fin < 0) throw new Error(`No se encontró el fragmento ${desde} en ${vista}`);
    return texto.slice(inicio, fin + hasta.length);
}

/** Quita lo propio de Razor y conserva el resto del markup (ids, name, data-*, form=). */
const sinRazor = (html, accion) => html
    .replace(/@Html\.AntiForgeryToken\(\)/g, '')
    .replace(/<form asp-action="[^"]*"/, `<form action="${accion}"`)
    .replace(/\sasp-[\w-]+="(?:@\([^)]*\)|[^"])*"/g, '')
    .replace(/@\(\(int\)[\w.]+\)/g, '1')
    // Una expresión entre paréntesis (p. ej. la versión de la orden, B-2), con un nivel de paréntesis adentro.
    .replace(/@\((?:[^()]|\([^()]*\))*\)/g, '1')
    .replace(/@[\w.]+(\([^()"<>]*\))?/g, '1');

/** Los data-* que la vista arma con OrdenCompraUiHelper/OrdenCompraAccionesUi, con lo que el servidor genera para OC-1. */
const conDatos = (html, datos) => Object.entries(datos)
    .reduce((h, [nombre, valor]) => h.replace(new RegExp(`${nombre}="[^"]*"`), `${nombre}="${valor}"`), html);

const RECEPCION = `
${sinRazor(fragmento('Details_tw.cshtml', /<form asp-action="Recepcionar"/, '</form>'), '/OrdenCompra/Recepcionar/1')}
<input type="number" form="form-recepcionar" name="detalles[0].CantidadARecepcionar" value="0" min="0" max="5"
       class="input-recepcion" aria-label="Cantidad">
${sinRazor(fragmento('Details_tw.cshtml', /<section id="recepcion-panel"/, '</section>'), '')}`;

// H-06: la ficha no tiene selector de estado; la acción principal (aquí «Marcar como enviada») y «Cancelar orden» son formularios propios.
const CAMBIAR_ESTADO = conDatos(
    sinRazor(fragmento('Details_tw.cshtml', /<form asp-action="CambiarEstado" method="post" id="form-cambiar-estado"/, '</form>'), '/OrdenCompra/CambiarEstado'),
    {
        'data-oc-estado': 'Enviada',
        'data-oc-accion': 'Marcar como enviada',
        'data-oc-aviso': 'La orden OC-1 pasa a Enviada. Esto no se puede volver atrás; si te equivocaste, podés cancelarla.',
    })
    .replace(/(<button type="submit" id="btn-cambiar-estado"[^>]*>[\s\S]*?<\/span>)\s*1\s*/, '$1 Marcar como enviada ');
const CANCELAR = conDatos(
    sinRazor(fragmento('Details_tw.cshtml', /<form asp-action="CambiarEstado" method="post" id="form-cancelar-orden"/, '</form>')
        .replace('@((int)EstadoOrdenCompra.Cancelada)', '5'), '/OrdenCompra/CambiarEstado'),
    {
        'data-oc-estado': 'Cancelada',
        'data-oc-aviso': 'La orden OC-1 queda cancelada y no se puede volver atrás. Lo que falta recibir ya no se recibe; lo ya recibido queda en stock.',
    });

const ELIMINAR = sinRazor(fragmento('Delete_tw.cshtml', /<form asp-action="Delete"/, '</form>'), '/OrdenCompra/Delete/1');
// La acción principal de una fila del listado: el texto lo pone OrdenCompraAccionesUi.Texto.
const AVANZAR = sinRazor(fragmento('_OrdenCompraFila.cshtml', /<form asp-action="CambiarEstado"/, '</form>')
    .replace(/@texto/g, 'Marcar como enviada')
    .replace(/data-confirm-message="[^"]*"/, 'data-confirm-message="La orden OC-1 pasa a Enviada. Esto no se puede volver atrás."'), '/OrdenCompra/CambiarEstado');
// La etiqueta de alta/edición arma la ruta con expresiones Razor anidadas: se conserva desde method= en adelante.
const ALTA = `<form action="/OrdenCompra/Create" ${fragmento('Create_tw.cshtml', /method="post" id="form-orden"/, '>')}
<button type="submit" id="btn-guardar">Guardar</button></form>`;

async function montar(page, cuerpo, scripts = ['csp-actions.js', 'shared-ui.js']) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/tailwind.css"><link rel="stylesheet" href="/shared-components.css"></head><body class="bg-slate-950 text-slate-100">
${cuerpo}${PARTIAL}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/tailwind.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/tailwind.css') });
        if (url.pathname === '/shared-components.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/shared-components.css') });
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ metodo: req.method(), ruta: url.pathname, datos: req.postData() });
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

const SCRIPTS_DETALLE = ['csp-actions.js', 'shared-ui.js', 'ordencompra-details.js'];
const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const asentar = (page) => page.waitForTimeout(250);
const volverDelHistorial = (page) =>
    page.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));

/** Segundo intento del usuario mientras el primer POST sigue en vuelo: gesto real + aceptar si vuelve a preguntar. */
async function insistir(page, gesto) {
    await gesto();
    await asentar(page);
    if (await dialogo(page).isVisible()) await aceptar(page).click();
    await asentar(page);
}

test('recepción: insistir con el botón externo (form=) o con Enter registra una sola vez', async ({ page }) => {
    const { envios, errores } = await montar(page, RECEPCION, SCRIPTS_DETALLE);
    await page.locator('.input-recepcion').fill('3');
    await page.locator('#btn-confirmar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await expect(page.locator('#form-recepcionar')).toHaveAttribute('aria-busy', 'true');

    await expect(page.locator('#btn-confirmar')).toBeDisabled(); // externo al <form>, asociado con form=
    await expect(page.locator('#btn-confirmar')).toHaveCSS('opacity', '0.6'); // el bloqueo se tiene que ver
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('form-recepcionar')).requestSubmit());
    await asentar(page);
    await expect(dialogo(page)).toBeHidden(); // ya se está enviando: no vuelve a preguntar
    await insistir(page, () => page.locator('.input-recepcion').press('Enter'));

    expect(envios).toHaveLength(1);
    expect(envios[0]).toMatchObject({ metodo: 'POST', ruta: '/OrdenCompra/Recepcionar/1' });
    expect(envios[0].datos).toContain('detalles%5B0%5D.CantidadARecepcionar=3');
    expect(errores).toEqual([]);
});

test('recepción: ni la validación sin unidades ni cancelar dejan el formulario bloqueado; volver atrás libera', async ({ page }) => {
    const { envios } = await montar(page, RECEPCION, SCRIPTS_DETALLE);
    await page.locator('#btn-confirmar').click();
    await expect(page.locator('#recepcionar-feedback')).toBeVisible();
    // F2: «Recibir todo lo que falta» completa cada campo con lo pendiente, quita el aviso y lleva a confirmar (no envía).
    await page.locator('#btn-recibir-todo').click();
    await expect(page.locator('.input-recepcion')).toHaveValue('5');
    await expect(page.locator('#lbl-ingresar')).toHaveText('5');
    await expect(page.locator('#recepcionar-feedback')).toBeHidden();
    await expect(page.locator('#btn-confirmar')).toBeFocused();
    expect(envios).toEqual([]);
    await page.locator('.input-recepcion').fill('2');
    await page.locator('#btn-confirmar').click();
    await page.keyboard.press('Escape');
    expect(envios).toEqual([]);
    await page.locator('#btn-confirmar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);

    await volverDelHistorial(page);
    await expect(page.locator('#btn-confirmar')).toBeEnabled();
    await page.locator('#btn-confirmar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(2);
});

test('cambio de estado: un solo POST, botón bloqueado y sin segunda confirmación', async ({ page }) => {
    const { envios, errores } = await montar(page, CAMBIAR_ESTADO, SCRIPTS_DETALLE);
    await page.locator('#btn-cambiar-estado').click();
    await page.keyboard.press('Escape'); // cancelar no bloquea
    await page.locator('#btn-cambiar-estado').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await expect(page.locator('#btn-cambiar-estado')).toBeDisabled();
    await insistir(page, () => page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('form-cambiar-estado')).requestSubmit()));
    await expect(dialogo(page)).toBeHidden();
    expect(envios).toHaveLength(1);
    // S-11: el formulario también lleva la vuelta (returnUrl, la dirección de la ficha) y, desde B-2, la versión de la orden
    // (rowVersion); acá el harness cambia el Razor por «1».
    expect(envios[0]).toMatchObject({ metodo: 'POST', datos: 'id=1&nuevoEstado=1&returnUrl=1&rowVersion=1' });
    expect(errores).toEqual([]);

    await volverDelHistorial(page);
    await expect(page.locator('#btn-cambiar-estado')).toBeEnabled();
});

// F7 y H-01: el diálogo nombra la acción y dice que no se vuelve atrás; cancelar lleva su propio título y es rojo.
test('cambio de estado: el diálogo dice la acción y la consecuencia; cancelar es rojo', async ({ page }) => {
    const { envios, errores } = await montar(page, CAMBIAR_ESTADO + CANCELAR, SCRIPTS_DETALLE);
    await page.locator('#btn-cambiar-estado').click();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Marcar como enviada');
    await expect(page.locator('#confirmModalBody')).toHaveText('La orden OC-1 pasa a Enviada. Esto no se puede volver atrás; si te equivocaste, podés cancelarla.');
    await expect(aceptar(page)).toHaveText('Marcar como enviada');
    await expect(aceptar(page)).not.toHaveClass(/btn-erp-danger--lleno/);
    await page.keyboard.press('Escape');

    await page.locator('#form-cancelar-orden button[type="submit"]').click();
    await expect(page.locator('#confirmModalLabel')).toHaveText('Cancelar la orden');
    await expect(page.locator('#confirmModalBody')).toContainText('no se puede volver atrás');
    await expect(page.locator('#confirmModalBody')).toContainText('lo ya recibido queda en stock');
    await expect(aceptar(page)).toHaveText('Sí, cancelar la orden');
    await expect(aceptar(page)).toHaveClass(/btn-erp-danger--lleno/);
    await page.keyboard.press('Escape');
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('acción principal del listado (data-confirm-message): un solo POST', async ({ page }) => {
    const { envios, errores } = await montar(page, AVANZAR);
    const boton = page.getByRole('button', { name: /Marcar como enviada/ });
    await boton.click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await expect(boton).toBeDisabled();
    await insistir(page, () => page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('form')).requestSubmit()));
    expect(envios).toHaveLength(1);
    // S-11: la fila también manda la vuelta (returnUrl, la dirección del listado) y, desde B-2, la versión de la orden
    // (rowVersion); acá el harness cambia el Razor por «1».
    expect(envios[0].datos).toBe('id=1&nuevoEstado=1&desdeIndex=true&returnUrl=1&rowVersion=1');
    expect(errores).toEqual([]);
});

for (const [nombre, cuerpo, selector, ruta] of [
    ['eliminación', ELIMINAR, 'button[type="submit"]', '/OrdenCompra/Delete/1'],
    ['alta/edición (ya protegida)', ALTA, '#btn-guardar', '/OrdenCompra/Create'],
]) {
    test(`${nombre}: doble click y reenvío registran una sola vez`, async ({ page }) => {
        const { envios, errores } = await montar(page, cuerpo);
        await page.locator(selector).dblclick();
        await expect.poll(() => envios.length).toBe(1);
        await expect(page.locator(selector)).toBeDisabled();
        await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('form')).requestSubmit());
        await asentar(page);
        expect(envios.map((e) => e.ruta)).toEqual([ruta]);
        expect(errores).toEqual([]);
    });
}
