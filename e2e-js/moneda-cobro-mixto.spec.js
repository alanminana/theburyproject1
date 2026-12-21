// @ts-check
/**
 * Etapa 2 de dolarización (decisión 4, pagos mixtos): «Moneda de cobro» con la opción «Pesos y dólares».
 *
 * Sin app ni base: el componente se toma de la vista real (Views/Shared/Components/MonedaCobro/Default.cshtml) y se monta con el
 * shared-ui.js y el moneda-cobro.js reales bajo CSP estricta. Comprueba lo que ve el cajero (resto en pesos, condiciones) y lo que se envía al servidor.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js moneda-cobro-mixto
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** El fieldset del componente sin lo propio de Razor (los valores del modelo se fijan después desde la prueba). */
function componente() {
    const vista = leer('Views/Shared/Components/MonedaCobro/Default.cshtml');
    const html = vista.slice(vista.indexOf('<fieldset'), vista.lastIndexOf('</fieldset>') + '</fieldset>'.length);
    return html
        // Valores reales de las opciones (constantes de CobroDolaresFormulario).
        .replace(/@CobroDolaresFormulario\.PesosYDolares"/g, 'MIX"')
        .replace(/@CobroDolaresFormulario\.Dolares"/g, 'USD"')
        .replace(/@CobroDolaresFormulario\.Pesos"/g, 'ARS"')
        .replace(/@\*[\s\S]*?\*@/g, '')
        .replace(/@\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)/g, 'x')
        .replace(/@[A-Za-z_][\w.]*(\([^()"<>]*\))?/g, 'x');
}

async function montar(page) {
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head>
<body><form method="post">${componente()}</form><script src="/shared-ui.js"></script><script src="/moneda-cobro.js"></script></body></html>`;
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (/^\/[\w-]+\.js$/.test(url.pathname)) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        return route.fulfill({
            contentType: 'text/html; charset=utf-8', body: html,
            // Misma excepción acotada que la CSP de la app (Security/Csp.cs): estilos en atributo, sin código.
            headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src-attr 'unsafe-inline'; img-src data:" },
        });
    });
    await page.goto(`${ORIGIN}/`);
    return errores;
}

/** Fija lo que en la app pone el servidor (cotización, tope del vuelto, total) y muestra el bloque como en la confirmación. */
const configurar = (page, { total, totalUsd = '' }) => page.locator('[data-moneda-cobro]').evaluate((root, datos) => {
    root.removeAttribute('data-medio-fuente');
    root.dataset.tipoCambio = '1000';
    root.dataset.vueltoMaximo = '100000';
    root.dataset.totalUsd = datos.totalUsd;
    // @ts-ignore
    window.MonedaCobro.configurar(root, { total: datos.total, esEfectivo: true });
}, { total, totalUsd });

/** El renglón de la cuenta con ese concepto. */
const renglon = (page, concepto) => page.locator('[data-moneda-cobro-calculo] dl > div', { has: page.getByText(concepto, { exact: true }) }).locator('dd');

const resumen = (page) => page.locator('[data-moneda-cobro]').evaluate((root) => {
    // @ts-ignore
    return window.MonedaCobro.resumen(root);
});

const leerCobro = (page) => page.locator('[data-moneda-cobro]').evaluate((root) => {
    // @ts-ignore
    return window.MonedaCobro.leer(root);
});

test('«Pesos y dólares»: muestra el resto en pesos y manda el modo mixto', async ({ page }) => {
    const errores = await montar(page);
    await configurar(page, { total: 145500 });

    await page.getByLabel('Pesos y dólares').check();
    await expect(page.locator('[data-moneda-cobro-dolares]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-condiciones="MIX"]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-condiciones="USD"]')).toBeHidden();
    await page.locator('[data-moneda-cobro-usd]').fill('100');

    await expect(renglon(page, 'Resto a cobrar en pesos')).toHaveText('$ 45.500,00');
    expect((await resumen(page)).replace(/\u00a0/g, ' ')).toBe('US$ 100,00 en billetes y $ 45.500,00 en pesos');
    expect(await leerCobro(page)).toMatchObject({ moneda: 'MIX', montoUsd: 100 });
    expect(errores).toEqual([]);
});

test('«Pesos y dólares» con dólares que cubren todo: pide «Dólares billete» y no se envía', async ({ page }) => {
    await montar(page);
    await configurar(page, { total: 145500 });

    await page.getByLabel('Pesos y dólares').check();
    await page.locator('[data-moneda-cobro-usd]').fill('150');

    await expect(page.locator('[data-moneda-cobro-calculo]')).toContainText('elegí «Dólares billete»');
    expect(await leerCobro(page)).toHaveProperty('error');
});

test('venta pactada en dólares: el mixto se mide contra el total pactado', async ({ page }) => {
    await montar(page);
    await configurar(page, { total: 145500, totalUsd: '145.5' });
    await page.getByLabel('Pesos y dólares').check();

    await page.locator('[data-moneda-cobro-usd]').fill('145.5');
    expect(await leerCobro(page)).toHaveProperty('error');

    await page.locator('[data-moneda-cobro-usd]').fill('100');
    expect(await leerCobro(page)).toMatchObject({ moneda: 'MIX', montoUsd: 100 });
});

test('la ayuda sigue a la moneda de la venta: en pesos «sigue en pesos», pactada en dólares no', async ({ page }) => {
    const errores = await montar(page);
    const grupo = page.getByRole('radiogroup');

    await configurar(page, { total: 145500 });
    await expect(page.locator('[data-moneda-cobro-ayuda="ARS"]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-ayuda="USD"]')).toBeHidden();
    await expect(grupo).toHaveAccessibleDescription('Es la moneda que entrega el cliente. La venta sigue en pesos.');

    await configurar(page, { total: 145500, totalUsd: '145.5' });
    await expect(page.locator('[data-moneda-cobro-ayuda="USD"]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-ayuda="ARS"]')).toBeHidden();
    await expect(grupo).toHaveAccessibleDescription('Es la moneda que entrega el cliente. La venta sigue en dólares.');

    // El asistente puede volver a pesos (quita el total pactado y avisa con «input»).
    await page.locator('[data-moneda-cobro]').evaluate((root) => {
        delete root.dataset.totalUsd;
        root.dispatchEvent(new Event('input'));
    });
    await expect(page.locator('[data-moneda-cobro-ayuda="ARS"]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-ayuda="USD"]')).toBeHidden();
    expect(errores).toEqual([]);
});

test('«Dólares billete» sigue exigiendo cubrir todo y manda USD', async ({ page }) => {
    await montar(page);
    await configurar(page, { total: 145500 });

    await page.getByLabel('Dólares billete').check();
    await expect(page.locator('[data-moneda-cobro-condiciones="USD"]')).toBeVisible();
    await expect(page.locator('[data-moneda-cobro-condiciones="MIX"]')).toBeHidden();
    // Con el campo vacío no hay ningún error a la vista, pero tampoco se puede cobrar.
    await expect(page.locator('[data-moneda-cobro-calculo]')).toBeEmpty();
    expect(await leerCobro(page)).toHaveProperty('error');

    // Si no alcanza, dice cuánto falta y qué se puede hacer.
    const campo = page.locator('[data-moneda-cobro-usd]');
    await campo.fill('100');
    await expect(page.locator('[data-moneda-cobro-calculo]')).toContainText('faltan $ 45.500,00 para llegar a $ 145.500,00. Pedí esa diferencia o elegí «Pesos y dólares»');
    await expect(campo).toHaveAttribute('aria-invalid', 'true');
    expect(await leerCobro(page)).toHaveProperty('error');
    expect(await resumen(page)).toBe('');

    await campo.fill('150');
    await expect(renglon(page, 'Vuelto en pesos')).toHaveText('$ 4.500,00');
    await expect(campo).not.toHaveAttribute('aria-invalid');
    expect(await leerCobro(page)).toMatchObject({ moneda: 'USD', montoUsd: 150 });
});

test('venta en dólares cobrada con dólares billete: el vuelto sale del total en dólares y se da en pesos', async ({ page }) => {
    const errores = await montar(page);
    await configurar(page, { total: 145500, totalUsd: '145.5' });
    await page.getByLabel('Dólares billete').check();
    const campo = page.locator('[data-moneda-cobro-usd]');

    await campo.fill('140');
    await expect(page.locator('[data-moneda-cobro-calculo]')).toContainText('Faltan US$ 5,50 para llegar a US$ 145,50.');

    await campo.fill('150');
    await expect(renglon(page, 'Total de la venta')).toHaveText('US$ 145,50');
    await expect(renglon(page, 'Vuelto en dólares')).toHaveText('US$ 4,50');
    await expect(renglon(page, 'Vuelto en pesos')).toHaveText('$ 4.500,00');

    // El vuelto tiene tope: lo dice con el importe.
    await campo.fill('300');
    await expect(page.locator('[data-moneda-cobro-calculo]')).toContainText('tiene que ser menor a $ 100.000,00. Recibí menos dólares.');
    expect(await leerCobro(page)).toHaveProperty('error');
    expect(errores).toEqual([]);
});
