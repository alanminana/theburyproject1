// @ts-check
/**
 * GLOB-03B — cancelar cotización, publicar borrador ML y confirmaciones de orden de compra sobre el confirmador global,
 * más el contrato de tono y anti doble envío de las vistas.
 *
 * Sin app ni base: JS y partial reales en una página sintética con CSP estricta; los envíos se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js glob03b-cotizacion-ml
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

// El script de publicación es un archivo del módulo; del markup real solo se toma la etiqueta del formulario.
const BORRADOR = leer('Views/MercadoLibre1/Borrador.cshtml');
const BORRADOR_JS = leer('wwwroot/js/mercadolibre-borrador.js');
const BORRADOR_FORM = /id="ml-publish-form"[^>]*?(data-confirm="[^"]*"[^>]*)>/.exec(BORRADOR)?.[1] ?? '';

async function montar(page, cuerpo, scripts, responder) {
    const envios = [];
    const errores = [];
    const nativos = [];
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await d.dismiss(); });
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"></head><body>${cuerpo}${PARTIAL}${['csp-actions.js', 'shared-ui.js', ...scripts].map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/borrador.js') return route.fulfill({ contentType: 'text/javascript', body: BORRADOR_JS });
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ ruta: url.pathname, datos: req.postData() });
        return route.fulfill(responder ?? { status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores, nativos };
}

const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const mensaje = (page) => page.locator('#confirmModalBody');
const asentar = (page) => page.waitForTimeout(250);
const cancelar = async (page) => {
    await dialogo(page).getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(dialogo(page)).toBeHidden();
};

const COTIZACION = `
<section id="cotizacion-cancelar-panel" data-cancelar-url="/api/cotizacion/7/cancelar">
  <form id="cotizacion-cancelar-form" novalidate>
    <textarea id="cotizacion-cancelar-motivo" required></textarea>
    <p id="cotizacion-cancelar-error" class="hidden"></p>
    <button id="cotizacion-cancelar-btn" type="submit">Cancelar cotización</button>
  </form>
</section>`;

test('cotización: sin motivo no abre el diálogo; cancelar no envía; aceptar envía el motivo una vez', async ({ page }) => {
    const { envios, errores, nativos } = await montar(page, COTIZACION, ['cotizacion-cancelar.js'],
        { status: 400, contentType: 'application/json', body: '{"error":"no se puede"}' });

    await page.locator('#cotizacion-cancelar-motivo').fill('   ');
    await page.locator('#cotizacion-cancelar-btn').click();
    await expect(page.locator('#cotizacion-cancelar-error')).toHaveText('Ingresá el motivo de la cancelación.');
    await expect(dialogo(page)).toBeHidden();

    await page.locator('#cotizacion-cancelar-motivo').fill('  cliente desistió  ');
    await page.locator('#cotizacion-cancelar-btn').click();
    await expect(mensaje(page)).toHaveText('¿Cancelar esta cotización? Ya no podrá convertirse en venta.');
    await expect(aceptar(page)).toHaveText('Sí, cancelar cotización');
    await expect(aceptar(page)).toHaveClass(/bg-red-600/);
    await cancelar(page);
    await asentar(page);
    expect(envios).toEqual([]);

    await page.locator('#cotizacion-cancelar-btn').click();
    await aceptar(page).click();
    await expect(page.locator('#cotizacion-cancelar-error')).toHaveText('no se puede');
    await asentar(page);
    expect(envios).toEqual([{ ruta: '/api/cotizacion/7/cancelar', datos: '{"motivo":"cliente desistió"}' }]);
    await expect(page.locator('#cotizacion-cancelar-btn')).toBeEnabled();
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

const borrador = ({ validado = true, permitir = true, deshabilitado = false } = {}) => `
<div id="ml-publish-flow" data-permitir="${permitir ? 1 : 0}" data-cuenta="1" data-validado="${validado ? 1 : 0}">
  <p data-ml-status></p>
  <form id="ml-publish-form" method="post" action="/publicar" ${BORRADOR_FORM}>
    <input type="hidden" name="id" value="3">
    <input id="real" type="checkbox" name="confirmarReal" value="true" data-ml-real>
    <button id="ml-publish-btn" type="submit" ${deshabilitado ? 'disabled' : ''}><span data-ml-btn-icon></span><span data-ml-btn-text>Simular publicación</span></button>
  </form>
</div>`;

test('borrador ML: el mensaje sigue al check, cancelar no bloquea y aceptar envía una sola vez', async ({ page }) => {
    const { envios, errores, nativos } = await montar(page, borrador(), ['borrador.js']);
    const boton = page.locator('#ml-publish-btn');

    await boton.click();
    await expect(mensaje(page)).toHaveText('¿Simular este borrador localmente? No llama a Mercado Libre.');
    await expect(aceptar(page)).toHaveClass(/bg-primary/);
    await cancelar(page);

    await page.locator('#real').check();
    await boton.click();
    await expect(mensaje(page)).toHaveText('¿Publicar este borrador REALMENTE en Mercado Libre?');
    await cancelar(page);
    await asentar(page);
    expect(envios).toEqual([]);
    await expect(boton).toBeEnabled();

    await page.locator('#real').uncheck();
    await boton.click();
    await expect(mensaje(page)).toHaveText('¿Simular este borrador localmente? No llama a Mercado Libre.');
    await page.locator('#real').evaluate((c) => { /** @type {HTMLInputElement} */ (c).checked = true; c.dispatchEvent(new Event('change')); });
    await cancelar(page);
    await boton.click();
    await aceptar(page).click();
    await expect(boton).toBeDisabled();
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('ml-publish-form')).requestSubmit());
    await aceptar(page).click();
    await asentar(page);
    expect(envios).toEqual([{ ruta: '/publicar', datos: 'id=3&confirmarReal=true' }]);
    expect(nativos).toEqual([]);
    expect(errores).toEqual([]);
});

test('borrador ML bloqueado: el botón queda deshabilitado y no abre el diálogo', async ({ page }) => {
    const { envios } = await montar(page, borrador({ permitir: false }), ['borrador.js']);
    await page.locator('#real').check();
    await expect(page.locator('#ml-publish-btn')).toBeDisabled();
    await page.locator('#ml-publish-btn').click({ force: true });
    await asentar(page);
    await expect(dialogo(page)).toBeHidden();
    expect(envios).toEqual([]);
});

const ORDEN = `
<form id="form-cambiar-estado" method="post" action="/estado">
  <select id="select-estado" name="nuevoEstado"><option value="2">Confirmada</option><option value="5">Cancelada</option></select>
  <button id="cambiar" type="submit">Actualizar</button>
</form>
<form id="form-recepcionar" method="post" action="/recepcionar">
  <input class="input-recepcion" type="number" name="cantidad" max="5" value="0">
  <button id="btn-confirmar" type="submit">Recepcionar</button>
</form>`;

test('orden de compra: tono según estado, cancelar no envía y cada envío vuelve a preguntar', async ({ page }) => {
    const { envios, errores } = await montar(page, ORDEN, ['ordencompra-details.js']);

    await page.locator('#cambiar').click();
    await expect(aceptar(page)).toHaveClass(/bg-primary/);
    await cancelar(page);
    await page.locator('#select-estado').selectOption('5');
    await page.locator('#cambiar').click();
    await expect(aceptar(page)).toHaveClass(/bg-red-600/);
    await cancelar(page);

    await page.locator('#btn-confirmar').click();
    await expect(dialogo(page)).toBeHidden(); // sin unidades
    await page.locator('.input-recepcion').fill('2');
    await page.locator('#btn-confirmar').click();
    await expect(aceptar(page)).toHaveClass(/bg-primary/);
    await cancelar(page);
    await asentar(page);
    expect(envios).toEqual([]);

    await page.locator('#btn-confirmar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await page.locator('#cambiar').click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(2);
    await page.locator('#cambiar').click();
    await expect(dialogo(page)).toBeVisible();
    expect(envios.map((e) => e.ruta)).toEqual(['/recepcionar', '/estado']);
    expect(errores).toEqual([]);
});

test('orden de compra sin confirmador: no envía sin preguntar', async ({ page }) => {
    const { envios } = await montar(page, ORDEN, ['ordencompra-details.js']);
    await page.evaluate(() => { delete (/** @type {any} */ (window).TheBury).confirmAction; });
    await page.locator('.input-recepcion').fill('2');
    await page.locator('#btn-confirmar').click();
    await page.locator('#cambiar').click();
    await asentar(page);
    expect(envios).toEqual([]);
});

// Contrato de las vistas: [archivo, acción o fragmento que identifica la etiqueta, tono, anti doble envío].
// En Mercado Libre todo POST bloquea el doble envío (UI 2).
const ML = 'Views/MercadoLibre1/';
const CONTRATO = [
    [ML + 'Aumento.cshtml', 'asp-action="AumentoAplicar"', 'primary', true],
    [ML + 'Aumento.cshtml', 'asp-action="AumentoCancelar"', 'danger', true],
    [ML + 'Aumento.cshtml', 'asp-action="AumentoRevertir"', 'danger', true],
    [ML + 'Aumentos.cshtml', 'asp-action="AumentoCancelar"', 'danger', true],
    [ML + 'Listing.cshtml', '¿Pausar la publicación', 'primary', true],
    [ML + 'Listing.cshtml', '¿Reactivar la publicación', 'primary', true],
    [ML + 'Listing.cshtml', 'FINALIZAR es IRREVERSIBLE', 'danger', true],
    [ML + 'Listing.cshtml', 'asp-action="ListingEditar"', 'primary', true],
    [ML + 'Listing.cshtml', 'asp-action="ListingEditarCategoria"', 'primary', true],
    [ML + 'Listing.cshtml', 'asp-action="ListingEditarDescripcion"', 'primary', true],
    [ML + 'Listing.cshtml', 'asp-action="ListingEditarImagenes"', 'danger', true],
    [ML + 'Orden.cshtml', 'asp-action="OrdenCrearVenta"', 'primary', true],
    [ML + 'Orden.cshtml', 'asp-action="OrdenIgnorar"', 'danger', true],
    [ML + 'Orden.cshtml', 'asp-action="MensajeResponder"', 'danger', true],
    [ML + 'Orden.cshtml', 'asp-action="OrdenLiquidar"', 'primary', true],
    [ML + 'Orden.cshtml', 'asp-action="OrdenDevolucion"', 'danger', true],
    [ML + 'Ordenes.cshtml', 'asp-action="OrdenGenerarOperativaSimulada"', 'primary', true],
    [ML + 'Pregunta.cshtml', 'asp-action="PreguntaResponder"', 'danger', true],
    [ML + 'Borrador.cshtml', 'asp-action="BorradorPublicar"', 'primary', true],
    [ML + 'Borrador.cshtml', 'asp-action="BorradorDescartar"', 'danger', true],
    ['Views/ConfiguracionMoneda/_DolarHoy.cshtml', 'asp-action="ConfirmarRechazada"', 'primary', true],
    ['Views/ConfiguracionMoneda/_DolarHoy.cshtml', 'asp-action="FinalizarManual"', 'primary', true],
    ['Views/Mantenimiento/ScoringGlobal_tw.cshtml', 'puntajes nuevos de los clientes activos', 'primary', false],
    ['Views/PlantillaContratoCredito/Index.cshtml', '¿Desactivar esta plantilla?', 'primary', false],
    ['Views/Mora/Alertas.cshtml', 'asp-action="Resolver"', 'primary', false],
    ['Views/Mora/FichaCliente.cshtml', 'asp-action="MarcarPromesaCumplida"', 'primary', false],
];

test('vistas: tono de cada confirmación y anti doble envío donde mueve stock o dinero', () => {
    for (const [archivo, ancla, tono, bloquea] of CONTRATO) {
        // Etiquetas <form>/<button> completas; el Razor de los atributos puede contener ">" solo entre comillas.
        const etiquetas = leer(archivo).match(/<(?:form|button)\b(?:"@\([^\n]*?\)"|"[^"]*"|[^>"])*>/g) ?? [];
        const etiqueta = etiquetas.find((t) => t.includes(ancla) && t.includes('data-confirm'));
        expect(etiqueta, `${archivo} · ${ancla}`).toBeTruthy();
        expect(String(etiqueta).includes('data-confirm-tone="primary"') ? 'primary' : 'danger', `${archivo} · ${ancla}`).toBe(tono);
        expect(String(etiqueta).includes('data-prevent-double-submit'), `${archivo} · ${ancla}`).toBe(bloquea);
    }
});
