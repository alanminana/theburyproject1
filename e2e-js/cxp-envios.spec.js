// @ts-check
/**
 * Cuentas por pagar: un solo POST por operación, motivo obligatorio sin JavaScript y resumen de imputación.
 *
 * Sin app ni base: la etiqueta <form ...> de cada formulario POST se extrae de la vista real (así se prueba el
 * atributo real de anti doble envío) y los campos son sintéticos con el mismo contrato data-cxp-*. El JS es el real.
 * Cada POST se cuenta con page.route y se responde 204: el documento no cambia, igual que mientras el servidor
 * todavía no respondió.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js cxp-envios
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const CARPETA = path.join(__dirname, '..', 'Views', 'CuentaPorPagar');
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const vista = (nombre) => leer(`Views/CuentaPorPagar/${nombre}.cshtml`);

/** Etiquetas de apertura de los <form method="post"> de una vista, tal como están escritas. */
const formsPost = (html) => (html.match(/<form\b(?:"[^"]*"|[^>"])*>/g) || []).filter((tag) => tag.includes('method="post"'));

/** La misma etiqueta sin lo propio de Razor: conserva method, data-* y aria-label. */
const sinRazor = (tag) => tag.replace(/\sasp-[\w-]+="[^"]*"/g, '').replace('<form', '<form id="f" action="/CuentaPorPagar/x"');

const CAMPOS = `
<input type="hidden" name="ClaveIdempotencia" value="clave-1">
<label>Monto <input name="Monto" type="number" step="0.01" id="monto" value="10" data-cxp-monto-pago></label>
<label>Imputar <input name="Imputaciones[0].Monto" type="number" step="0.01" data-cxp-imputar value="10"></label>
<p><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p>
<button type="submit" id="go" data-cxp-submit>Registrar</button>`;

async function montar(page, cuerpo, scripts = ['shared-ui.js', 'cuenta-por-pagar-imputacion.js']) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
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
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; img-src data:" },
            });
        }
        envios.push({ metodo: req.method(), ruta: url.pathname, datos: req.postData() });
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

const asentar = (page) => page.waitForTimeout(250);
const reenviar = (page) => page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('form')).requestSubmit());
const volverDelHistorial = (page) =>
    page.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));

const VISTAS = fs.readdirSync(CARPETA).filter((f) => f.endsWith('.cshtml') && f !== 'Index_tw.cshtml').map((f) => f.slice(0, -7));
const FORMULARIOS = VISTAS.flatMap((nombre) => formsPost(vista(nombre)).map((tag) => ({ nombre, tag })));

test('el inventario de formularios POST es el esperado', () => {
    expect(FORMULARIOS.map((f) => f.nombre).sort()).toEqual(
        ['Anticipar_tw', 'Anticipo_tw', 'AplicarAnticipo_tw', 'Crear_tw', 'ImputarNotaCredito_tw', 'Pagar_tw', '_CxpAnular']);
});

for (const { nombre, tag } of FORMULARIOS) {
    test(`${nombre}: doble click y reenvío mandan un solo POST; volver del historial libera`, async ({ page }) => {
        const { envios, errores } = await montar(page, `${sinRazor(tag)}${CAMPOS}</form>`);
        await page.locator('#go').dblclick();
        await expect.poll(() => envios.length).toBe(1);
        await expect(page.locator('#go')).toBeDisabled();
        await reenviar(page);
        await asentar(page);
        expect(envios).toHaveLength(1);
        expect(envios[0].datos).toContain('ClaveIdempotencia=clave-1');

        await volverDelHistorial(page);
        await expect(page.locator('#go')).toBeEnabled();
        expect(errores).toEqual([]);
    });
}

test.describe('sin JavaScript', () => {
    test.use({ javaScriptEnabled: false });

    test('la anulación exige motivo antes de enviar', async ({ page }) => {
        const textarea = /<textarea\b(?:"[^"]*"|[^>"])*>/.exec(vista('_CxpAnular'));
        expect(textarea?.[0]).toContain('required');
        const aplicacion = /<textarea\b(?:"[^"]*"|[^>"])*>/.exec(vista('Anticipo_tw'));
        expect(aplicacion?.[0]).toContain('required');

        const campo = textarea[0].replace(/\s(id|class)="[^"]*"/g, '');
        const { envios } = await montar(page, `${sinRazor(formsPost(vista('_CxpAnular'))[0])}
${campo}</textarea><button type="submit" id="go">Confirmar anulación</button></form>`, []);
        await page.locator('#go').click();
        await asentar(page);
        expect(envios).toEqual([]);
        await page.locator('textarea[name="motivo"]').fill('carga duplicada');
        await page.locator('#go').click();
        await expect.poll(() => envios.length).toBe(1);
    });
});

test('el resumen de imputación conserva textos, formato argentino y no envía nada por su cuenta', async ({ page }) => {
    const { envios, errores } = await montar(page, `<form data-cxp-imputacion>
<input type="number" step="0.01" id="monto" data-cxp-monto-pago>
<div><input type="number" step="0.01" id="fila" data-cxp-imputar><button type="button" data-cxp-saldo="1234567.89">Saldo</button></div>
<p><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`);
    const total = page.locator('[data-cxp-total]');
    const diferencia = page.locator('[data-cxp-diferencia]');
    const texto = async (loc) => (await loc.textContent())?.replace(/\u00a0/g, ' ');

    await expect(diferencia).toHaveText('Ingresá el monto del pago.');
    expect(await texto(total)).toBe('$ 0,00');
    await page.getByRole('button', { name: 'Saldo' }).click();
    await expect(page.locator('#fila')).toBeFocused();
    expect(await texto(total)).toBe('$ 1.234.567,89');
    await page.locator('#monto').fill('1234567.89');
    await expect(diferencia).toHaveText('Coincide con el monto del pago.');
    await page.locator('#monto').fill('2000000');
    expect(await texto(diferencia)).toBe('Faltan $ 765.432,11 por imputar.');
    await page.locator('#monto').fill('1000');
    expect(await texto(diferencia)).toBe('Se imputó $ 1.233.567,89 de más.');
    await page.locator('#fila').fill('-1500.5');
    expect(await texto(total)).toBe('-$ 1.500,50');
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('el resumen de nota de crédito y anticipo informa lo que queda o lo que excede', async ({ page }) => {
    await montar(page, `<form data-cxp-imputacion><input type="number" step="0.01" id="fila" data-cxp-imputar>
<p data-cxp-limite="100.00"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`);
    const diferencia = page.locator('[data-cxp-diferencia]');
    await page.locator('#fila').fill('100');
    await expect(diferencia).toContainText('Queda sin aplicar');
    await expect(diferencia).toContainText('0,00 de la nota de crédito.');
    await page.locator('#fila').fill('100.01');
    await expect(diferencia).toContainText('Supera en');
    await expect(diferencia).toContainText('0,01 el saldo de la nota de crédito.');
});

test('al aplicar un anticipo el resumen no habla de nota de crédito', async ({ page }) => {
    const resumen = /<p\b[^>]*data-cxp-limite[^>]*>/.exec(vista('AplicarAnticipo_tw'))?.[0] ?? '';
    expect(resumen).toContain('data-cxp-origen="anticipo"');
    await montar(page, `<form data-cxp-imputacion><input type="number" step="0.01" id="fila" data-cxp-imputar>
<p data-cxp-limite="100.00" data-cxp-origen="anticipo"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`);
    const diferencia = page.locator('[data-cxp-diferencia]');
    await page.locator('#fila').fill('40');
    await expect(diferencia).toContainText('60,00 del anticipo.');
    await page.locator('#fila').fill('140');
    await expect(diferencia).toContainText('40,00 el saldo a favor del anticipo.');
    await expect(diferencia).not.toContainText('nota de crédito');
});

/** Formulario sintético de «Saldo» con el contrato de las vistas: una fila por saldo y, opcional, el disponible. */
const conSaldo = (saldos, limite, origen) => `<form data-cxp-imputacion>${saldos.map((s, i) => `
<div><div><input type="number" step="0.01" min="0" max="${s}" id="f${i}" name="imputaciones[${i}].Monto" data-cxp-imputar>
<button type="button" id="s${i}" data-cxp-saldo="${s}">Saldo</button></div></div>`).join('')}
<p ${limite === null ? '' : `data-cxp-limite="${limite}"`} ${origen ? `data-cxp-origen="${origen}"` : ''} role="status"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`;

const valores = (page) => page.locator('[data-cxp-imputar]').evaluateAll((c) => c.map((i) => /** @type {HTMLInputElement} */ (i).value));

test('«Saldo» se limita a lo disponible menos las otras filas, en cualquier orden y al recompletar', async ({ page }) => {
    const { envios, errores } = await montar(page, conSaldo(['810.00', '50.00', '300.00'], '100.00'));
    await page.locator('#s1').click();
    expect(await valores(page)).toEqual(['', '50.00', '']);
    await page.locator('#s0').click();
    expect(await valores(page)).toEqual(['50.00', '50.00', '']);
    await page.locator('#s0').click(); // recompletar no descuenta su propio importe
    expect(await valores(page)).toEqual(['50.00', '50.00', '']);
    await page.locator('#f1').fill('20.5');
    await page.locator('#s0').click();
    expect(await valores(page)).toEqual(['79.50', '20.5', '']);
    await expect(page.locator('[data-cxp-diferencia]')).toContainText('0,00 de la nota de crédito.');
    await page.locator('#f0').fill('');
    await page.locator('#f1').fill('');
    await page.locator('#s2').click(); // orden inverso
    expect(await valores(page)).toEqual(['', '', '100.00']);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('«Saldo» opera a centavos exactos con disponibles decimales', async ({ page }) => {
    await montar(page, conSaldo(['5.00', '5.00', '5.00'], '0.60'));
    await page.locator('#f0').fill('0.1');
    await page.locator('#f1').fill('0.2');
    await page.locator('#s2').click(); // 0,60 - (0,1 + 0,2) sin 0.29999999999999993
    expect(await valores(page)).toEqual(['0.1', '0.2', '0.30']);
    await expect(page.locator('#f2')).toHaveJSProperty('validity.valid', true);
    await expect(page.locator('[data-cxp-diferencia]')).not.toContainText('Supera');
});

for (const [origen, nombre] of [['', 'de la nota de crédito'], ['anticipo', 'del anticipo']]) {
    test(`«Saldo» sin disponible ${nombre}: no completa y explica el motivo`, async ({ page }) => {
        const { errores } = await montar(page, conSaldo(['810.00', '50.00'], '100.00', origen));
        await page.locator('#f0').fill('120'); // sobreimputado a mano: nunca da negativo
        await page.locator('#s1').click();
        expect(await valores(page)).toEqual(['120', '']);
        await expect(page.locator('#f1')).toBeFocused();
        const aviso = page.locator('[data-cxp-aviso]');
        await expect(aviso).toContainText(`No queda saldo disponible ${nombre}`);
        await expect(page.getByRole('status')).toContainText(`No queda saldo disponible ${nombre}`);
        await expect(page.locator('#f1')).toHaveAttribute('aria-describedby', 'cxp-sin-disponible');
        await page.locator('#s1').click();
        await expect(aviso).toHaveCount(1);
        await page.locator('#f0').fill('60');
        await expect(aviso).toHaveCount(0);
        await expect(page.locator('#f1')).not.toHaveAttribute('aria-describedby', /./);
        await page.locator('#s1').click();
        expect(await valores(page)).toEqual(['60', '40.00']);
        expect(errores).toEqual([]);
    });
}

test('«Saldo» en el pago, sin disponible declarado, completa siempre el saldo de la fila', async ({ page }) => {
    await montar(page, conSaldo(['810.00', '50.00'], null));
    await page.locator('#f1').fill('999');
    await page.locator('#s0').click();
    expect(await valores(page)).toEqual(['810.00', '999']);
    await expect(page.locator('[data-cxp-aviso]')).toHaveCount(0);
});

// DEF-11: resumen y botón reales de Pagar_tw (desde el resumen hasta el cierre del grupo).
const RESUMEN_PAGO = /<p\b[^>]*data-cxp-resumen>[\s\S]*?<\/p>\s*<button\b[^>]*data-cxp-usar-total[^>]*>[^<]*<\/button>/.exec(vista('Pagar_tw'))?.[0] ?? '';
const conMonto = (monto) => `<form data-cxp-imputacion><input type="number" step="0.01" min="0.01" id="monto" value="${monto}" data-cxp-monto-pago>
<input type="number" step="0.01" id="f0" data-cxp-imputar><input type="number" step="0.01" id="f1" data-cxp-imputar>${RESUMEN_PAGO}</form>`;

test('«Usar el total imputado como monto» copia el total solo al tocarlo, sin enviar ni perder el foco', async ({ page }) => {
    expect(RESUMEN_PAGO).not.toBe('');
    const { envios, errores } = await montar(page, conMonto(''));
    const monto = page.locator('#monto');
    const boton = page.getByRole('button', { name: 'Usar el total imputado como monto' });

    // Sin nada imputado no hay total que copiar.
    await expect(boton).toBeDisabled();
    await page.locator('#f0').fill('0.1');
    await page.locator('#f1').fill('0.2');
    await expect(monto).toHaveValue(''); // no actúa solo
    await boton.focus();
    await page.keyboard.press('Enter');
    await expect(monto).toHaveValue('0.30'); // centavos exactos
    await expect(monto).toHaveJSProperty('validity.valid', true);
    await expect(boton).toBeFocused();
    await expect(page.getByRole('status')).toHaveCount(1);
    await expect(page.getByRole('status')).toContainText('Coincide con el monto del pago.');

    await page.locator('#f0').fill('');
    await page.locator('#f1').fill('0');
    await expect(boton).toBeDisabled();
    await expect(monto).toHaveValue('0.30');
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('«Usar el total imputado como monto» respeta un monto distinto hasta que se lo pide', async ({ page }) => {
    const { envios } = await montar(page, conMonto('500'));
    const monto = page.locator('#monto');
    await page.locator('#f0').fill('1210');
    await page.locator('#f1').fill('35.5');
    await expect(monto).toHaveValue('500');
    await expect(page.getByRole('status')).toContainText('de más.');
    await page.getByRole('button', { name: 'Usar el total imputado como monto' }).click();
    await expect(monto).toHaveValue('1245.50');
    await expect(page.getByRole('status')).toContainText('Coincide con el monto del pago.');
    // Cambiar una imputación después no vuelve a tocar el monto.
    await page.locator('#f1').fill('');
    await expect(monto).toHaveValue('1245.50');
    await expect(page.getByRole('status')).toContainText('Faltan');
    await asentar(page);
    expect(envios).toEqual([]);
});

test('TheBury.formatCurrency produce la misma salida que el formateador que reemplaza', async ({ page }) => {
    await montar(page, '', ['shared-ui.js']);
    const diferencias = await page.evaluate(() => {
        const anterior = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS' });
        const valores = [0, 0.004, 0.005, 0.01, -0.01, -1, 1, 999.99, 1000, -1000, 1234567.89, -1234567.89, 1e12 + 0.5];
        for (let centavos = -200000; centavos <= 200000; centavos += 137) valores.push(centavos / 100);
        // @ts-ignore: global de shared-ui.js
        return valores.filter((v) => anterior.format(v) !== window.TheBury.formatCurrency(v));
    });
    expect(diferencias).toEqual([]);
});

// Backlog residual (DEF-06): a 390 px el saldo pendiente se salía de su tarjeta.
for (const importe of ['$ 987.762.362,49', '-$ 9.999.999.999,99']) {
    test(`Index: el saldo ${importe} no sale de su tarjeta a 390 px`, async ({ page }) => {
        const raiz = require('path').join(__dirname, '..');
        const vista = require('fs').readFileSync(require('path').join(raiz, 'Views/CuentaPorPagar/Index_tw.cshtml'), 'utf8');
        const resumen = vista.match(/<dl class="mt-4 grid[\s\S]*?<\/dl>/)[0]
            .replace('@CuentaPorPagarUiHelper.Moneda(l.SaldoDeuda)', importe)
            .replace(/@\(filtroActivo[^)]*\)|@l\.Total/g, '3');
        await page.setViewportSize({ width: 390, height: 800 });
        await page.setContent(`<!doctype html><html class="dark"><body><main style="padding:16px"><section style="padding:16px">${resumen}</section></main></body></html>`);
        for (const hoja of ['tailwind.css', 'shared-components.css']) {
            await page.addStyleTag({ path: require('path').join(raiz, 'wwwroot', 'css', hoja) });
        }
        const sobresale = await page.locator('.card-erp-metric').nth(1).evaluate((tarjeta) => {
            const rango = document.createRange();
            rango.selectNodeContents(tarjeta.querySelectorAll('dd')[0]);
            return rango.getBoundingClientRect().right - tarjeta.getBoundingClientRect().right;
        });
        expect(sobresale).toBeLessThanOrEqual(0);
    });
}

// H-11 con D1-A: el cheque emitido solo se ofrece con medio Cheque (el servidor rechaza un cheque con otro medio). El bloque
// tiene el mismo contrato que Pagar_tw y Anticipar_tw: [data-cxp-cheque="Cheque"], oculto y deshabilitado si el medio es otro.
const MEDIO = `<label for="Medio">Medio</label>
<select id="Medio" name="Medio"><option value="Efectivo" selected>Efectivo</option><option value="Cheque">Cheque</option></select>
<p id="ayuda-ref">Nº de transferencia o recibo</p>
<label for="Referencia">Referencia</label><input id="Referencia" name="Referencia" aria-describedby="ayuda-ref">`;

test('cheque emitido: el selector aparece solo con medio Cheque y, oculto, el cheque elegido no viaja', async ({ page }) => {
    const { envios, errores } = await montar(page, `<form id="f" method="post" action="/CuentaPorPagar/x">${MEDIO}
<div data-cxp-cheque="Cheque" hidden><label for="ChequeId">Cheque emitido</label>
<select id="ChequeId" name="ChequeId" disabled><option value="">Sin cheque</option><option value="7">Cheque 7</option></select></div>
<button type="submit" id="go">Registrar</button></form>`);
    const cheque = page.getByLabel('Cheque emitido');
    await expect(cheque).toBeHidden();

    await page.selectOption('#Medio', 'Cheque');
    await expect(cheque).toBeVisible();
    await expect(cheque).toBeEnabled();
    await page.selectOption('#ChequeId', '7');

    await page.selectOption('#Medio', 'Efectivo');
    await expect(cheque).toBeHidden();
    await page.locator('#go').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toBe('Medio=Efectivo&Referencia=');
    expect(errores).toEqual([]);
});

test('cheque emitido: sin cheques para elegir, con medio Cheque una línea dice que el número va en Referencia', async ({ page }) => {
    const { errores } = await montar(page, `<form id="f" method="post" action="/CuentaPorPagar/x">${MEDIO}
<div data-cxp-cheque="Cheque" hidden><p id="nota-cheque" data-cxp-cheque-nota>El número del cheque va en Referencia.</p></div></form>`);
    const nota = page.getByText('El número del cheque va en Referencia.');
    const referencia = page.getByLabel('Referencia');
    await expect(nota).toBeHidden();
    await expect(referencia).toHaveAttribute('aria-describedby', 'ayuda-ref');

    await page.selectOption('#Medio', 'Cheque');
    await expect(nota).toBeVisible();
    await expect(referencia).toHaveAttribute('aria-describedby', 'ayuda-ref nota-cheque');
    await expect(referencia).toHaveAccessibleDescription('Nº de transferencia o recibo El número del cheque va en Referencia.');

    await page.selectOption('#Medio', 'Efectivo');
    await expect(nota).toBeHidden();
    await expect(referencia).toHaveAttribute('aria-describedby', 'ayuda-ref');
    expect(errores).toEqual([]);
});
