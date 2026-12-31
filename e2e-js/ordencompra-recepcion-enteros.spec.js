// @ts-check
/**
 * A3 — Recepción de una orden de compra: las cantidades son enteras.
 *
 * Antes, con «9,5» (o «9.5») el resumen sumaba 9 en silencio, y con «9.» a medio escribir (navegador en español) el campo se
 * reescribía a 0 mientras se tecleaba. Ahora lo que no es entero queda inválido (mensaje propio en la validación del navegador),
 * fuera del total, con aviso visible y sin enviarse; al corregirlo se recepciona normalmente.
 *
 * P-15 (rediseño de Proveedores, tanda 1): ninguna cantidad se corrige sola. 15 sobre 10 pendientes ya no queda en 10, −2 ya no
 * queda en 0 y al borrar el campo no aparece «0»: lo que no se puede recibir se avisa junto al campo al salir de él (el aviso es su
 * descripción accesible) y la confirmación espera a que se corrija. Esc sale de la recepción y, con cantidades escritas, pregunta.
 *
 * Sin app ni base: el formulario, el panel y el input de cantidad salen de la vista real (Details_tw.cshtml), con el JS real
 * (csp-actions.js, shared-ui.js, ordencompra-details.js) y el diálogo real, bajo CSP estricta. Cada POST se cuenta con page.route.
 * Un navegador por idioma: <input type=number> toma los separadores del idioma de Chromium, no del «locale» de Playwright.
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/ordencompra-recepcion-enteros.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');
const { proxy } = require('../playwright.sin-internet.js');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const DETALLE = leer('Views/OrdenCompra/Details_tw.cshtml');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const MSG_LINEA = 'La cantidad a recepcionar debe ser un número entero.';
const MSG_PANEL = 'Corregí la cantidad de «Producto B» para poder confirmar la recepción.';
const MSG_DE_MAS = 'De este producto faltan 10: no se pueden recibir 15. Escribí 10 o menos; lo que llegó de más no entra con esta orden.';
const MSG_NEGATIVA = 'La cantidad no puede ser negativa. Si no llegó nada de este producto, dejá 0.';

/** Primer fragmento de la vista que va de `desde` hasta `hasta` (inclusive). */
function fragmento(desde, hasta) {
    const inicio = DETALLE.search(desde);
    const fin = DETALLE.indexOf(hasta, inicio);
    if (inicio < 0 || fin < 0) throw new Error(`No se encontró el fragmento ${desde} en Details_tw.cshtml`);
    return DETALLE.slice(inicio, fin + hasta.length);
}

/** Quita lo propio de Razor y conserva el resto del markup (ids, name, data-*, form=). */
const sinRazor = (html, accion) => html
    .replace(/@Html\.AntiForgeryToken\(\)/g, '')
    .replace(/<form asp-action="[^"]*"/, `<form action="${accion}"`)
    .replace(/\sasp-[\w-]+="(?:@\([^)]*\)|[^"])*"/g, '')
    .replace(/@[\w.]+(\([^()"<>]*\))?/g, '1');

// El input editable de la columna «Recibo ahora» y su aviso debajo, tal cual la vista (sin step: vale el 1 del navegador).
const INPUT = fragmento(/<input type="number" form="form-recepcionar"\s+name="detalles\[@i\]\.CantidadARecepcionar"\s+value="0" min="0" max="@pendiente"/, '</p>');
const linea = (i, nombre, pendiente) => INPUT
    .replace(/@i/g, String(i))
    .replace(/@pendiente/g, String(pendiente))
    .replace(/@d\.ProductoNombre/g, nombre);

// La ficha en modo recepción (data-oc-ficha con data-recibiendo), con el botón que la abre: Esc sale de ese modo.
const RECEPCION = `
<div id="ordencompra-detalle" data-oc-ficha data-recibiendo>
${sinRazor(fragmento(/<button type="button" id="btn-recibir"/, '</button>'), '')}
${sinRazor(fragmento(/<form asp-action="Recepcionar"/, '</form>'), '/OrdenCompra/Recepcionar/1')}
<table><tbody>
  <tr><td>Producto A</td><td>${linea(0, 'Producto A', 5)}</td></tr>
  <tr><td>Producto B</td><td>${linea(1, 'Producto B', 10)}</td></tr>
</tbody></table>
${sinRazor(fragmento(/<section id="recepcion-panel"/, '</section>'), '').replace(/data-total-pendiente="1"/, 'data-total-pendiente="15"')}
</div>`;

async function montar(page) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    // Mismo orden que _Layout: input-rules.js también corre en la página real (sin él, «9,5» depende del Chromium de cada sistema).
    const scripts = ['csp-actions.js', 'shared-ui.js', 'input-rules.js', 'ordencompra-details.js'];
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/tailwind.css"><link rel="stylesheet" href="/shared-components.css"></head><body class="bg-slate-950 text-slate-100">
${RECEPCION}${PARTIAL}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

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

    const cantidad = (nombre) => page.getByLabel(`Cantidad a recepcionar de ${nombre}`, { exact: true });
    const teclear = async (nombre, texto) => {
        await cantidad(nombre).click();
        await page.keyboard.press('ControlOrMeta+a');
        await page.keyboard.type(texto);
    };
    return { envios, errores, cantidad, teclear };
}

// Lo que cada idioma escribe como decimal. En inglés «9,5» no es un decimal: Chromium lee la coma como separador de miles (95).
const CASOS = { 'es-AR': ['9,5', '9.5'], 'en-US': ['9.5'] };

for (const [idioma, textos] of Object.entries(CASOS)) {
    test.describe(`recepción con el navegador en ${idioma}`, () => {
        let navegador, page;
        test.beforeEach(async ({ playwright, browserName }) => {
            navegador = await playwright[browserName].launch(browserName === 'chromium'
                ? { proxy, args: [`--lang=${idioma}`], env: { ...process.env, LANGUAGE: idioma } } : { proxy });
            page = await navegador.newPage({ locale: idioma });
        });
        test.afterEach(() => navegador.close());

        for (const texto of textos) {
            test(`«${texto}» unidades no se trunca: queda inválida, fuera del total, con aviso y sin enviarse`, async () => {
                const { envios, errores, cantidad, teclear } = await montar(page);
                await teclear('Producto A', '2');
                await teclear('Producto B', texto);

                // Lo escrito no se reescribe (ni 9 ni 0) y no suma: el resumen muestra solo las 2 unidades enteras.
                expect(Number(await cantidad('Producto B').inputValue())).toBe(9.5);
                await expect(page.locator('#lbl-ingresar')).toHaveText('2');
                await expect(page.locator('#lbl-productos-seleccionados')).toHaveText('1');
                await expect(page.locator('#lbl-pendientes')).toHaveText('13');
                expect(await cantidad('Producto B').evaluate((el) => /** @type {HTMLInputElement} */ (el).validationMessage)).toBe(MSG_LINEA);

                // Al salir del campo se avisa y el campo queda marcado.
                await page.keyboard.press('Tab');
                await expect(page.locator('#recepcionar-feedback')).toBeVisible();
                await expect(page.locator('#recepcionar-feedback-text')).toHaveText(MSG_PANEL);
                await expect(cantidad('Producto B')).toHaveAttribute('aria-invalid', 'true');
                // P-15: el aviso está junto al campo y es su descripción accesible; la barra dice qué hay que corregir.
                await expect(page.locator('#oc-recibo-error-1')).toHaveText(MSG_LINEA);
                await expect(cantidad('Producto B')).toHaveAccessibleDescription(MSG_LINEA);

                // Ni el botón ni Enter lo envían, y tampoco preguntan.
                await page.locator('#btn-confirmar').click();
                await cantidad('Producto B').press('Enter');
                await page.waitForTimeout(250);
                await expect(page.locator('#confirmModal')).toBeHidden();
                expect(envios).toEqual([]);
                await expect(page.locator('#recepcionar-feedback-text')).toHaveText(MSG_PANEL);

                // Corregido, el aviso se va y se recepciona lo que se ve.
                await teclear('Producto B', '3');
                await expect(page.locator('#recepcionar-feedback')).toBeHidden();
                await expect(page.locator('#oc-recibo-error-1')).toBeEmpty();
                await expect(page.locator('#lbl-ingresar')).toHaveText('5');
                await expect(cantidad('Producto B')).not.toHaveAttribute('aria-invalid', 'true');
                expect(await cantidad('Producto B').evaluate((el) => /** @type {HTMLInputElement} */ (el).validationMessage)).toBe('');

                await page.locator('#btn-confirmar').click();
                await expect(page.locator('#confirmModalLabel')).toHaveText('Recibir mercadería');
                await expect(page.locator('#confirmModal')).toContainText('Vas a sumar 5 unidades al stock de 2 productos.');
                await page.locator('#confirmModalAction').click();
                await expect.poll(() => envios.length).toBe(1);
                expect(envios[0]).toMatchObject({ metodo: 'POST', ruta: '/OrdenCompra/Recepcionar/1' });
                expect(envios[0].datos).toContain('detalles%5B0%5D.CantidadARecepcionar=2');
                expect(envios[0].datos).toContain('detalles%5B1%5D.CantidadARecepcionar=3');
                expect(errores).toEqual([]);
            });
        }
    });
}

// P-15: lo que no se puede recibir no se corrige solo. Con el navegador en español, como la instalación real.
test.describe('recepción: ninguna cantidad cambia sola (P-15)', () => {
    let navegador, page;
    test.beforeEach(async ({ playwright, browserName }) => {
        navegador = await playwright[browserName].launch(browserName === 'chromium'
            ? { proxy, args: ['--lang=es-AR'], env: { ...process.env, LANGUAGE: 'es-AR' } } : { proxy });
        page = await navegador.newPage({ locale: 'es-AR' });
    });
    test.afterEach(() => navegador.close());

    test('15 sobre 10 que faltan queda en 15, con el aviso junto al campo, y la confirmación espera a que se corrija', async () => {
        const { envios, errores, cantidad, teclear } = await montar(page);
        await teclear('Producto A', '2');
        await teclear('Producto B', '15');

        // No se reescribe mientras se escribe, ni al salir del campo; no suma.
        await expect(cantidad('Producto B')).toHaveValue('15');
        await expect(page.locator('#lbl-ingresar')).toHaveText('2');
        await expect(page.locator('#oc-recibo-error-1')).toBeEmpty();

        await page.keyboard.press('Tab');
        await expect(cantidad('Producto B')).toHaveValue('15');
        await expect(page.locator('#oc-recibo-error-1')).toHaveText(MSG_DE_MAS);
        await expect(page.locator('#oc-recibo-error-1')).toBeVisible();
        await expect(cantidad('Producto B')).toHaveAttribute('aria-invalid', 'true');
        await expect(cantidad('Producto B')).toHaveAccessibleDescription(MSG_DE_MAS);
        await expect(page.locator('#recepcionar-feedback-text')).toHaveText(MSG_PANEL);

        // La confirmación espera: sin diálogo, sin envío, y el foco vuelve al campo a corregir.
        await page.locator('#btn-confirmar').click();
        await page.waitForTimeout(250);
        await expect(page.locator('#confirmModal')).toBeHidden();
        await expect(cantidad('Producto B')).toBeFocused();
        await expect(cantidad('Producto B')).toHaveValue('15');
        expect(envios).toEqual([]);

        // Corregido mientras se escribe, el aviso se va; se recibe lo que se ve.
        await teclear('Producto B', '10');
        await expect(page.locator('#oc-recibo-error-1')).toBeEmpty();
        await expect(page.locator('#recepcionar-feedback')).toBeHidden();
        await expect(page.locator('#lbl-ingresar')).toHaveText('12');
        await page.locator('#btn-confirmar').click();
        await expect(page.locator('#confirmModal')).toContainText('Vas a sumar 12 unidades al stock de 2 productos.');
        await page.locator('#confirmModalAction').click();
        await expect.poll(() => envios.length).toBe(1);
        expect(envios[0].datos).toContain('detalles%5B1%5D.CantidadARecepcionar=10');
        expect(errores).toEqual([]);
    });

    test('−2 queda en −2 con su aviso, y no se envía', async () => {
        const { envios, errores, cantidad, teclear } = await montar(page);
        await teclear('Producto A', '-2');
        await expect(cantidad('Producto A')).toHaveValue('-2');
        await page.keyboard.press('Tab');
        await expect(cantidad('Producto A')).toHaveValue('-2');
        await expect(page.locator('#oc-recibo-error-0')).toHaveText(MSG_NEGATIVA);
        await expect(cantidad('Producto A')).toHaveAccessibleDescription(MSG_NEGATIVA);

        await page.locator('#btn-confirmar').click();
        await page.waitForTimeout(250);
        await expect(page.locator('#confirmModal')).toBeHidden();
        await expect(cantidad('Producto A')).toBeFocused();
        expect(envios).toEqual([]);
        expect(errores).toEqual([]);
    });

    test('al borrar el campo no aparece «0» y lo que se escribe después no queda pegado', async () => {
        const { errores, cantidad } = await montar(page);
        await cantidad('Producto A').click();
        await page.keyboard.press('ControlOrMeta+a');
        await page.keyboard.press('Backspace');
        await expect(cantidad('Producto A')).toHaveValue('');
        await page.keyboard.type('3');
        await expect(cantidad('Producto A')).toHaveValue('3');
        await expect(page.locator('#lbl-ingresar')).toHaveText('3');
        expect(errores).toEqual([]);
    });

    test('Esc sale de la recepción: sin cantidades, enseguida; con cantidades, pregunta antes de borrarlas', async () => {
        const { envios, errores, cantidad, teclear } = await montar(page);
        const ficha = page.locator('[data-oc-ficha]');

        await teclear('Producto B', '4');
        await page.keyboard.press('Escape');
        await expect(page.locator('#confirmModal')).toBeVisible();
        await expect(page.locator('#confirmModalLabel')).toHaveText('Cerrar sin recibir');
        await expect(page.locator('#confirmModalBody')).toContainText('Si cerrás, se borran y el stock no cambia.');
        await expect(page.locator('#confirmModalAction')).toHaveText('Cerrar sin recibir');
        await expect(page.locator('#confirmModal .border-t [data-confirm-modal-close]')).toHaveText('Seguir recibiendo');

        // «Seguir recibiendo»: Esc del diálogo lo cierra y no saca de la recepción.
        await page.keyboard.press('Escape');
        await expect(page.locator('#confirmModal')).toBeHidden();
        await expect(ficha).toHaveAttribute('data-recibiendo', '');
        await expect(cantidad('Producto B')).toHaveValue('4');

        await cantidad('Producto B').press('Escape');
        await page.locator('#confirmModalAction').click();
        await expect(ficha).not.toHaveAttribute('data-recibiendo');
        await expect(cantidad('Producto B')).toHaveValue('0');
        await expect(page.locator('#lbl-ingresar')).toHaveText('0');
        await expect(page.locator('#btn-recibir')).toBeFocused();

        // Sin nada escrito, Esc sale sin preguntar.
        await page.locator('#btn-recibir').click();
        await expect(ficha).toHaveAttribute('data-recibiendo', '');
        await cantidad('Producto A').press('Escape');
        await expect(page.locator('#confirmModal')).toBeHidden();
        await expect(ficha).not.toHaveAttribute('data-recibiendo');
        expect(envios).toEqual([]);
        expect(errores).toEqual([]);
    });
});
