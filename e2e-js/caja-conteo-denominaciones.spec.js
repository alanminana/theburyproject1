// @ts-check
/**
 * Calculadora de conteo por denominación (Views/Caja/_ConteoDenominaciones.cshtml, wwwroot/js/caja-conteo-denominaciones.js), compartida
 * por el detalle de la caja (pestaña Conciliación, con la diferencia contra la caja esperada) y Cerrar caja (2026-12-20: «Usar como
 * efectivo contado» reemplaza el enlace a otra pestaña).
 *
 * Sin app ni base: el marcado del parcial (recortado a tres denominaciones) con los ids y data-* reales, los scripts reales
 * (caja-conteo-denominaciones.js y, en Cerrar, caja-cerrar.js) bajo CSP estricta y TheBury simulado.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js caja-conteo-denominaciones
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

const STUB = `window.__confirmaciones = [];
window.TheBury = {
    formatCurrency: (v) => '$ ' + Number(v).toFixed(2),
    formatUsd: (v) => 'US$ ' + Number(v).toFixed(2),
    confirmAction: (mensaje, alConfirmar) => { window.__confirmaciones.push(mensaje); setTimeout(alConfirmar); },
    autoDismissToasts: () => {}
};`;

// El parcial renderizado: atributos opcionales según el uso (esperada en el detalle; destino, detalle y form en Cerrar).
const calculadora = ({ esperada = null, destino = null, detalle = null, form = null } = {}) => {
    const formAttr = form ? ` form="${form}"` : '';
    const fila = (valor) => `<tr><td>$ ${valor}</td>
        <td><input type="number" min="0" step="1" inputmode="numeric"${formAttr} class="field cc-conteo-qty" data-conteo-qty data-conteo-valor="${valor}" aria-label="Cantidad de billetes de ${valor}" /></td>
        <td data-conteo-subtotal>$ 0,00</td></tr>`;
    return `<div class="cc-conteo" data-conteo${esperada !== null ? ` data-conteo-esperada="${esperada}"` : ''}${destino ? ` data-conteo-destino="${destino}"` : ''}${detalle ? ` data-conteo-detalle="${detalle}"` : ''}>
      <table><tbody>${[20000, 1000, 50].map(fila).join('')}
        <tr><td>Monedas / otros</td><td><input data-rule="monto" type="number" min="0" step="0.01"${formAttr} data-conteo-otros aria-label="Monto en monedas u otros" /></td>
        <td data-conteo-otros-out>$ 0,00</td></tr></tbody></table>
      <div class="cc-conteo-resultado"><dl>
        <div><dt>Caja contada</dt><dd data-conteo-total>$ 0,00</dd></div>
        ${esperada !== null ? '<div><dt>Diferencia</dt><dd data-conteo-diferencia>$ 0,00</dd></div></dl><div data-conteo-estado></div>' : '</dl>'}
        ${destino ? '<button type="button" data-conteo-usar disabled>Usar como efectivo contado</button>' : ''}
      </div></div>`;
};

const paginaDetalle = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>detalle</title><link rel="icon" href="data:,"></head>
<body><section>${calculadora({ esperada: '42000.3' })}</section>
<script src="/stub.js"></script><script src="/caja-conteo-denominaciones.js"></script></body></html>`;

// Cerrar caja: el formulario de cierre (ids de Views/Caja/Cerrar_tw.cshtml que usa caja-cerrar.js) con la calculadora adentro, plegada,
// y sus campos asociados al formulario vacío de afuera.
const paginaCerrar = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>cerrar</title><link rel="icon" href="data:,"></head>
<body>
<form id="form-cerrar" method="post" action="/cerrar" data-tolerancia-pesos="0.01" data-tolerancia-dolares="0.01">
  <span id="monto-esperado" data-value="21050"></span>
  <label for="EfectivoContado">Efectivo real contado</label>
  <input class="arqueo-input" type="number" step="0.01" name="EfectivoContado" id="EfectivoContado" />
  <span data-caja-efectivo-error></span>
  <div id="result"><span id="total-real"></span><span id="diferencia-valor"></span><span id="diferencia-icon"></span>
    <span id="diferencia-status"></span><p id="diferencia-help"></p></div>
  <details class="cierre-conteo" data-cierre-conteo><summary>Contar por denominación</summary>
    ${calculadora({ destino: 'EfectivoContado', detalle: 'DetalleArqueo', form: 'form-conteo-cierre' })}
  </details>
  <div data-caja-justificacion class="hidden"><textarea id="justificacion" name="JustificacionDiferencia"></textarea>
    <span data-caja-justificacion-error></span><span data-valmsg-for="JustificacionDiferencia"></span></div>
  <label for="DetalleArqueo">Detalle del arqueo</label><textarea id="DetalleArqueo" name="DetalleArqueo"></textarea>
  <button type="submit">Cerrar caja</button>
</form>
<form id="form-conteo-cierre" data-conteo-formulario hidden></form>
<script src="/stub.js"></script><script src="/caja-conteo-denominaciones.js"></script><script src="/caja-cerrar.js"></script></body></html>`;

async function montar(page, cuerpo) {
    const errores = [];
    const envios = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/stub.js') return route.fulfill({ contentType: 'text/javascript', body: STUB });
        if (url.pathname === '/caja-conteo-denominaciones.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/caja-conteo-denominaciones.js') });
        if (url.pathname === '/caja-cerrar.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/caja-cerrar.js') });
        if (url.pathname === '/cerrar' || url.search) {
            envios.push({ url: url.pathname + url.search, cuerpo: route.request().postData() });
            return route.fulfill({ contentType: 'text/html; charset=utf-8', body: '<!doctype html><title>enviado</title><p>enviado</p>' });
        }
        return route.fulfill({
            contentType: 'text/html; charset=utf-8', body: cuerpo,
            headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src-attr 'unsafe-inline'; img-src data:" },
        });
    });
    await page.goto(`${ORIGIN}/`);
    return { errores, envios };
}

const cantidad = (page, valor) => page.locator(`[data-conteo-valor="${valor}"]`);

test('detalle de la caja: suma en centavos y compara contra la caja esperada', async ({ page }) => {
    const { errores } = await montar(page, paginaDetalle);
    await expect(page.locator('[data-conteo-estado]')).toContainText('Cargá el conteo');

    await cantidad(page, 20000).fill('2');
    await cantidad(page, 1000).fill('2');
    await page.locator('[data-conteo-otros]').fill(String(0.1 + 0.2));

    await expect(page.locator('[data-conteo-total]')).toHaveText(/42\.000,30/);
    await expect(page.locator('[data-conteo-diferencia]')).toHaveText(/0,00/);
    await expect(page.locator('[data-conteo-estado]')).toHaveText('Caja correcta');

    await cantidad(page, 50).fill('1');
    await expect(page.locator('[data-conteo-diferencia]')).toHaveText(/^\+ .*50,00/);
    await expect(page.locator('[data-conteo-estado]')).toHaveText('Sobra efectivo');
    expect(errores).toEqual([]);
});

test('Cerrar caja: «Usar como efectivo contado» copia el total, recalcula la diferencia, deja el desglose, pliega y enfoca el campo', async ({ page }) => {
    const { errores } = await montar(page, paginaCerrar);
    await page.locator('[data-cierre-conteo] > summary').click();
    await expect(page.locator('[data-conteo-usar]')).toBeDisabled();

    await cantidad(page, 20000).fill('1');
    await cantidad(page, 1000).fill('1');
    await cantidad(page, 50).fill('1');
    await page.locator('[data-conteo-usar]').click();

    await expect(page.locator('#EfectivoContado')).toHaveValue('21050.00');
    await expect(page.locator('#EfectivoContado')).toBeFocused();
    await expect(page.locator('[data-cierre-conteo]')).not.toHaveAttribute('open', '');
    await expect(page.locator('#diferencia-status')).toContainText('Exacto');
    await expect(page.locator('#DetalleArqueo')).toHaveValue(/^Conteo por denominación: 1 × .*20\.000 · 1 × .*1\.000 · 1 × .*50 · total .*21\.050,00$/);
    expect(errores).toEqual([]);
});

test('el desglose no pisa lo que escribió el cajero, pero sí actualiza el que dejó la calculadora', async ({ page }) => {
    const { errores } = await montar(page, paginaCerrar);
    await page.locator('[data-cierre-conteo] > summary').click();
    await cantidad(page, 1000).fill('3');
    await page.locator('[data-conteo-usar]').click();
    await expect(page.locator('#DetalleArqueo')).toHaveValue(/3 × .*1\.000 · total .*3\.000,00$/);

    await page.locator('[data-cierre-conteo] > summary').click();
    await cantidad(page, 1000).fill('4');
    await page.locator('[data-conteo-usar]').click();
    await expect(page.locator('#EfectivoContado')).toHaveValue('4000.00');
    await expect(page.locator('#DetalleArqueo')).toHaveValue(/4 × .*1\.000 · total .*4\.000,00$/);

    await page.fill('#DetalleArqueo', 'Contado por el cajero');
    await page.locator('[data-cierre-conteo] > summary').click();
    await cantidad(page, 1000).fill('5');
    await page.locator('[data-conteo-usar]').click();
    await expect(page.locator('#EfectivoContado')).toHaveValue('5000.00');
    await expect(page.locator('#DetalleArqueo')).toHaveValue('Contado por el cajero');
    expect(errores).toEqual([]);
});

test('los campos de la calculadora no son del formulario de cierre: Enter no lo envía y el POST no los lleva', async ({ page }) => {
    const { errores, envios } = await montar(page, paginaCerrar);
    await page.locator('[data-cierre-conteo] > summary').click();
    await cantidad(page, 20000).fill('1');
    await cantidad(page, 20000).press('Enter');
    await expect(cantidad(page, 1000)).toBeFocused();
    await page.locator('[data-conteo-otros]').fill('1050');
    await page.locator('[data-conteo-otros]').press('Enter');
    await expect(page.locator('[data-conteo-usar]')).toBeFocused();
    expect(envios).toHaveLength(0);
    expect(await page.evaluate(() => [...document.querySelectorAll('[data-conteo] input')].every((i) => i.form?.id === 'form-conteo-cierre'))).toBe(true);

    await page.locator('[data-conteo-usar]').click();
    await page.click('button[type="submit"]');
    await expect(page).toHaveTitle('enviado');
    expect(envios).toHaveLength(1);
    expect(envios[0].url).toBe('/cerrar');
    expect(new URLSearchParams(envios[0].cuerpo ?? '').get('EfectivoContado')).toBe('21050.00');
    expect([...new URLSearchParams(envios[0].cuerpo ?? '').keys()].sort()).toEqual(['DetalleArqueo', 'EfectivoContado']);
    expect(errores).toEqual([]);
});
