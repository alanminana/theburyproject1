// @ts-check
/**
 * Completar un cambio por otro producto: Enter en el código busca y elige, nunca envía. Completar no se deshace.
 * La diferencia de precio la calcula el servidor: la pantalla la pide al elegir o cambiar la cantidad y solo la pinta.
 *
 * Sin app ni base: devolucion-cambio.js y shared-ui.js reales sobre un formulario con los mismos atributos que _CambioEntrega.cshtml.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js devolucion-cambio
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const PRODUCTOS = [
    { id: 1, nombre: 'Televisor 50', codigo: 'TV-5', stockActual: 4, precioVenta: 1000 },
    { id: 2, nombre: 'Televisor 55', codigo: 'TV-55', stockActual: 2, precioVenta: 0 },
];

/** Respuestas de /Devolucion/CambioDiferencia como las arma el servidor (importes y textos ya hechos). */
const CUENTAS = {
    cobra: {
        success: true, centavos: 5000, aCobrar: 50, saldo: 0, admiteReembolso: true, reembolsoPosible: true, avisoCaja: null, bloqueo: null,
        ayudaReembolso: 'Sale de tu caja.',
        cuenta: [
            { concepto: 'Lo que devuelve, a precio de hoy', importe: '$ 950,00', nota: null, resultado: false },
            { concepto: 'Lo que se lleva, a precio de hoy', importe: '$ 1.000,00', nota: null, resultado: false },
            { concepto: 'Diferencia', importe: 'El cliente paga $ 50,00', nota: null, resultado: true },
        ],
    },
    saldoSinCaja: {
        success: true, centavos: -5000, aCobrar: 0, saldo: 50, admiteReembolso: false, reembolsoPosible: false, avisoCaja: null, bloqueo: null,
        ayudaReembolso: 'Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito.',
        cuenta: [
            { concepto: 'Lo que devuelve, a precio de hoy', importe: '$ 1.050,00', nota: null, resultado: false },
            { concepto: 'Lo que se lleva, a precio de hoy', importe: '$ 1.000,00', nota: null, resultado: false },
            { concepto: 'Diferencia', importe: 'Le devolvés $ 50,00', nota: null, resultado: true },
        ],
    },
};

const DIFERENCIA = `<section data-cambio-diferencia="/Devolucion/CambioDiferencia/7">
<div data-cambio-resumen aria-live="polite"><dl><div><dt>Diferencia</dt><dd>—</dd></div></dl>
<div data-cambio-bloqueo hidden><p data-cambio-bloqueo-texto></p></div></div>
<input type="hidden" name="diferencia.VistaCentavos" value="" data-cambio-centavos>
<fieldset data-cambio-medio hidden disabled><legend>Cómo paga el cliente la diferencia</legend>
<label><input type="radio" name="diferencia.Medio" value="Efectivo" required> En efectivo</label>
<label><input type="radio" name="diferencia.Medio" value="Transferencia" required> Por transferencia</label></fieldset>
<fieldset data-cambio-saldo hidden disabled><legend>Cómo se le devuelve el saldo</legend>
<label><input type="radio" name="diferencia.Saldo" value="Reembolso" required data-cambio-reembolso> En efectivo
<span data-cambio-reembolso-ayuda></span></label>
<label><input type="radio" name="diferencia.Saldo" value="NotaCredito" required> Con nota de crédito</label></fieldset>
<div data-cambio-caja hidden><p data-cambio-caja-texto></p></div>
<p data-cambio-fiscal hidden>El comprobante fiscal de la diferencia se emite en el sistema fiscal, no acá.</p></section>`;

/**
 * @param {import('playwright/test').Page} page
 * @param {{ conBuscador?: boolean, cuenta?: keyof typeof CUENTAS }} [opciones]
 */
async function montar(page, { conBuscador = true, cuenta } = {}) {
    const envios = [];
    const consultas = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname, searchParams } = new URL(route.request().url());
        if (route.request().method() === 'POST') { envios.push(route.request().postData()); return route.fulfill({ body: 'enviado' }); }
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname === '/api/ventas/BuscarProductos') {
            const texto = (searchParams.get('term') || '').toLowerCase();
            return route.fulfill({ json: PRODUCTOS.filter((p) => `${p.nombre} ${p.codigo}`.toLowerCase().includes(texto)) });
        }
        if (pathname === '/Devolucion/CambioDiferencia/7') {
            consultas.push(Object.fromEntries(searchParams));
            return route.fulfill({ json: CUENTAS[cuenta || 'cobra'] });
        }
        const combo = conBuscador ? 'role="combobox" aria-expanded="false"' : '';
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>
<form method="post" action="/Devolucion/Completar"><div data-cambio-entrega><div data-cambio-renglon>
<label for="codigo">Qué producto se lleva</label><input id="codigo" name="seLleva[0].Codigo" required ${combo}>
${conBuscador ? '<div role="listbox" aria-label="Productos" hidden></div>' : ''}<p data-cambio-ayuda="Buscalo."></p>
<label for="cantidad">Cuántos se lleva</label><input id="cantidad" name="seLleva[0].Cantidad" type="number" min="1" value="1" required data-cambio-cantidad>
<div data-cambio-unidades></div></div><button type="button" data-cambio-agregar>Se lleva otro más</button>${cuenta ? DIFERENCIA : ''}</div><button type="submit">Completar devolución</button></form>
<script src="/js/shared-ui.js"></script><script src="/js/devolucion-cambio.js"></script></body></html>` });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, consultas };
}

test('Enter antes de que aparezca la lista elige el producto de ese código y no envía', async ({ page }) => {
    const { envios } = await montar(page);
    await page.getByLabel('Qué producto se lleva').pressSequentially('tv-5');
    await page.keyboard.press('Enter');

    // Con el precio de hoy que trae el buscador de Nueva venta.
    await expect(page.locator('[data-cambio-ayuda]')).toHaveText(/^Televisor 50 · Hay 4 en stock · Hoy \$\s1\.000,00$/);
    await expect(page.getByLabel('Qué producto se lleva')).toHaveValue('TV-5');
    await expect(page.locator('[role="listbox"]')).toBeHidden();
    expect(envios).toHaveLength(0);
});

test('Enter con un texto que no es un código muestra la lista y no envía', async ({ page }) => {
    const { envios } = await montar(page);
    await page.getByLabel('Qué producto se lleva').pressSequentially('televisor');
    await page.keyboard.press('Enter');

    await expect(page.getByRole('option')).toHaveCount(2);
    await expect(page.getByRole('option').first()).toContainText(/Hoy \$\s1\.000,00/);
    // Sin precio de hoy, no se inventa uno.
    await expect(page.getByRole('option').nth(1)).not.toContainText('Hoy');
    expect(envios).toHaveLength(0);
    await page.getByRole('button', { name: 'Completar devolución' }).focus();
    await page.getByLabel('Qué producto se lleva').fill('TV-55');
    await page.getByRole('button', { name: 'Completar devolución' }).click();
    await expect.poll(() => envios.length).toBe(1);
});

test('sin buscador, Enter en el código pasa a la cantidad y no envía', async ({ page }) => {
    const { envios } = await montar(page, { conBuscador: false });
    await page.getByLabel('Qué producto se lleva').fill('TV-5');
    await page.getByLabel('Qué producto se lleva').press('Enter');

    await expect(page.getByLabel('Cuántos se lleva')).toBeFocused();
    expect(envios).toHaveLength(0);
});

test('al elegir lo que se lleva, la diferencia que calcula el servidor se muestra y se pregunta cómo paga', async ({ page }) => {
    const { consultas, envios } = await montar(page, { cuenta: 'cobra' });
    await page.getByLabel('Qué producto se lleva').pressSequentially('tv-5');
    await page.keyboard.press('Enter');

    await expect(page.locator('[data-cambio-resumen] .erp-cuenta__resultado')).toHaveText(/Diferencia\s*El cliente paga \$ 50,00/);
    expect(consultas.at(-1)).toMatchObject({ 'seLleva[0].Codigo': 'TV-5', 'seLleva[0].Cantidad': '1' });
    await expect(page.locator('[data-cambio-centavos]')).toHaveValue('5000');
    await expect(page.getByRole('group', { name: 'Cómo paga el cliente la diferencia' })).toBeVisible();
    await expect(page.getByRole('radio', { name: 'En efectivo' }).first()).toBeEnabled();
    // El grupo que no corresponde no se ve ni se envía.
    await expect(page.locator('[data-cambio-saldo]')).toBeHidden();
    await expect(page.locator('[data-cambio-saldo]')).toHaveAttribute('disabled', '');
    await expect(page.locator('[data-cambio-fiscal]')).toBeVisible();
    // Elegir cómo paga no envía nada: completar es un paso aparte.
    await page.getByRole('radio', { name: 'Por transferencia' }).check();
    expect(envios).toHaveLength(0);
});

test('si cuesta menos y la venta no pasó por caja, queda la nota de crédito y el efectivo dice por qué no se puede', async ({ page }) => {
    await montar(page, { cuenta: 'saldoSinCaja', conBuscador: false });
    await page.getByLabel('Qué producto se lleva').fill('TV-5');

    await expect(page.locator('[data-cambio-resumen] .erp-cuenta__resultado')).toHaveText(/Le devolvés \$ 50,00/);
    const efectivo = page.locator('[data-cambio-reembolso]');
    await expect(efectivo).toBeDisabled();
    // El motivo es parte de su nombre: se lee junto con la opción.
    await expect(efectivo).toHaveAccessibleName(/^En efectivo\s+Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito\.$/);
    await expect(page.getByRole('radio', { name: /^Con nota de crédito/ })).toBeChecked();
    await expect(page.locator('[data-cambio-medio]')).toBeHidden();
    await expect(page.locator('[data-cambio-centavos]')).toHaveValue('-5000');
});

test('al cambiar la cantidad, la diferencia que se vio deja de valer hasta que llega la nueva', async ({ page }) => {
    const { consultas } = await montar(page, { cuenta: 'cobra', conBuscador: false });
    await page.getByLabel('Qué producto se lleva').fill('TV-5');
    await expect(page.locator('[data-cambio-centavos]')).toHaveValue('5000');

    await page.getByLabel('Cuántos se lleva').fill('2');
    // Si se enviara en este momento, el servidor pediría revisar la diferencia en vez de cobrar una vieja.
    expect(await page.locator('[data-cambio-centavos]').inputValue()).toBe('');
    await expect(page.locator('[data-cambio-centavos]')).toHaveValue('5000');
    expect(consultas.at(-1)).toMatchObject({ 'seLleva[0].Cantidad': '2' });
});

test('una diferencia que llega después de editar no se usa: vale solo la de lo que quedó cargado', async ({ page }) => {
    await montar(page, { cuenta: 'cobra', conBuscador: false });
    // Cada consulta queda retenida hasta soltarla; la segunda trae otra cuenta para distinguirlas.
    const retenidas = [];
    await page.route(`${ORIGIN}/Devolucion/CambioDiferencia/7**`, async (route) => {
        await new Promise((soltar) => retenidas.push(soltar));
        const segunda = retenidas.length > 1;
        await route.fulfill({ json: segunda
            ? { ...CUENTAS.cobra, centavos: 10000, aCobrar: 100, cuenta: [{ concepto: 'Diferencia', importe: 'El cliente paga $ 100,00', nota: null, resultado: true }] }
            : CUENTAS.cobra });
    });

    await page.getByLabel('Qué producto se lleva').fill('TV-5');
    await expect.poll(() => retenidas.length).toBe(1);
    await page.getByLabel('Cuántos se lleva').fill('2');
    // La cuenta de 1 llega cuando en pantalla ya dice 2: no se pinta ni se envía.
    const vieja = page.waitForResponse((r) => r.url().includes('seLleva%5B0%5D.Cantidad=1'));
    retenidas[0]();
    await vieja;
    await page.evaluate(() => new Promise((listo) => setTimeout(listo, 0)));
    expect(await page.locator('[data-cambio-centavos]').inputValue()).toBe('');
    await expect(page.locator('[data-cambio-resumen]')).not.toContainText('50,00');

    await expect.poll(() => retenidas.length).toBe(2);
    retenidas[1]();
    await expect(page.locator('[data-cambio-centavos]')).toHaveValue('10000');
    await expect(page.locator('[data-cambio-resumen] .erp-cuenta__resultado')).toHaveText(/El cliente paga \$ 100,00/);
});
