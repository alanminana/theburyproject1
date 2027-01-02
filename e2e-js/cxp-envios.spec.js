// @ts-check
/**
 * Cuentas por pagar: un solo POST por operación, motivo obligatorio sin JavaScript, el monto del pago como suma de lo imputado
 * y el resumen de errores antes de enviar.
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

async function montar(page, cuerpo, scripts = ['shared-ui.js', 'cuenta-por-pagar-imputacion.js', 'erp-errores.js']) {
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
    // Tanda 3 de Proveedores: «Usar saldo a favor» (nota de crédito y adelanto) es una sola pantalla, _UsarSaldoAFavor; cada vista le pone
    // su acción. La elección del proveedor (_PagoElegirProveedor) es un formulario GET.
    expect(FORMULARIOS.map((f) => f.nombre).sort()).toEqual(
        ['Anticipar_tw', 'Crear_tw', 'Pagar_tw', '_CxpAnular', '_UsarSaldoAFavor']);
});

test('las anulaciones usan la pieza común _CxpAnular (H-22)', () => {
    for (const nombre of ['Detalle_tw', 'Pago_tw', 'Anticipo_tw']) {
        expect(vista(nombre), nombre).toContain('<partial name="_CxpAnular"');
        expect(vista(nombre), nombre).not.toContain('<textarea');
    }
    expect(vista('Anticipo_tw')).toContain('new AnulacionCxpViewModel("AnularAplicacionAnticipo"');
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

// Resumen real de Pagar_tw (el total del pago); el importe inicial lo pone Razor.
const RESUMEN_PAGO = (/<p\b[^>]*data-cxp-resumen>[\s\S]*?<\/p>/.exec(vista('Pagar_tw'))?.[0] ?? '')
    .replace('@CuentaPorPagarUiHelper.Moneda(totalInicial)', '$ 0,00');

/** Formulario sintético del pago con el contrato de _CxpImputacion: una fila por factura con «Pagar el saldo» y su importe. */
const conPago = (filas) => `<form data-cxp-imputacion>
<input type="hidden" id="monto" name="Monto" data-cxp-monto-pago>
<table><tbody>${filas.map(([saldo, valor], i) => `
<tr data-cxp-fila><td><input type="hidden" name="Imputaciones[${i}].ComprobanteId" value="${i + 1}">
<label><input type="checkbox" id="c${i}" data-cxp-pagar-saldo="${saldo}"> Pagar el saldo<span> de F${i}</span></label>
<input type="number" step="0.01" min="0" max="${saldo}" id="f${i}" name="Imputaciones[${i}].Monto" data-cxp-imputar aria-label="Importe F${i}" value="${valor}"></td></tr>`).join('')}
</tbody></table>${RESUMEN_PAGO}</form>`;

test('el monto del pago es la suma de lo imputado, en centavos exactos y con formato argentino, sin enviar nada', async ({ page }) => {
    expect(RESUMEN_PAGO).toContain('data-cxp-total');
    const { envios, errores } = await montar(page, conPago([['1234567.89', ''], ['0.20', '']]));
    const total = page.locator('[data-cxp-total]');
    const monto = page.locator('#monto');
    const estado = page.getByRole('status');
    const texto = async (loc) => (await loc.textContent())?.replace(/\u00a0/g, ' ');

    await expect(estado).toContainText('Marcá «Pagar el saldo» o escribí cuánto le pagás a cada factura.');
    expect(await texto(total)).toBe('$ 0,00');
    await expect(monto).toHaveValue('');

    await page.getByLabel('Pagar el saldo de F0').check();
    await expect(page.locator('#f0')).toHaveValue('1234567.89');
    expect(await texto(total)).toBe('$ 1.234.567,89');
    await expect(monto).toHaveValue('1234567.89');
    await expect(estado).toContainText('Pagás 1 factura.');

    // Escribir otro importe desmarca la casilla; el monto sigue a la suma.
    await page.locator('#f0').fill('0.1');
    await expect(page.locator('#c0')).not.toBeChecked();
    await page.locator('#f1').fill('0.2');
    await expect(page.locator('#c1')).toBeChecked(); // 0,20 es su saldo
    await expect(monto).toHaveValue('0.30'); // sin 0.30000000000000004
    await expect(estado).toContainText('Pagás 2 facturas.');

    await page.locator('#c1').uncheck();
    await expect(page.locator('#f1')).toHaveValue('');
    await expect(monto).toHaveValue('0.10');

    await page.locator('#f0').fill('-1500.5');
    expect(await texto(total)).toBe('-$ 1.500,50');
    await expect(monto).toHaveValue(''); // nada que pagar: el servidor rechaza un monto no positivo
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('al volver con importes cargados, «Pagar el saldo» se marca sola en las filas pagadas completas', async ({ page }) => {
    await montar(page, conPago([['810.00', '810.00'], ['50.00', '20']]));
    await expect(page.locator('#c0')).toBeChecked();
    await expect(page.locator('#c1')).not.toBeChecked();
    await expect(page.locator('#monto')).toHaveValue('830.00');
});

test('sin ninguna factura elegida no envía: el resumen de errores lo dice y lleva al primer importe', async ({ page }) => {
    const { envios, errores } = await montar(page, `<form id="f" method="post" action="/CuentaPorPagar/x" data-prevent-double-submit data-erp-errores${conPago([['300.00', ''], ['500.00', '']]).slice('<form'.length).replace('</form>', '')}
<label for="Fecha">Fecha del pago</label><input id="Fecha" name="Fecha" type="date" required>
<label for="Origen">Origen de los fondos</label><select id="Origen" name="OrigenFondosId" required><option value="">Elegí…</option><option value="1">Banco</option></select>
<button type="submit" id="go">Registrar pago</button></form>`);
    await page.locator('#go').click();
    const resumen = page.locator('[data-erp-resumen-errores]');
    await expect(resumen).toBeVisible();
    // Recibe el foco y por eso no es role="alert": se leería dos veces (P-47).
    await expect(resumen).toBeFocused();
    await expect(resumen).not.toHaveAttribute('role', /./);
    await expect(resumen.locator('li')).toHaveText([
        'Elegí al menos una factura y cuánto le pagás.', 'Fecha del pago: completalo.', 'Origen de los fondos: elegí una opción.']);
    await expect(page.locator('#Fecha')).toHaveAttribute('aria-invalid', 'true');
    await resumen.getByRole('link', { name: 'Fecha del pago: completalo.' }).click();
    await expect(page.locator('#Fecha')).toBeFocused();
    expect(envios).toEqual([]);

    // Un importe por encima del saldo se informa con el máximo en pesos.
    await page.locator('#f1').fill('600');
    await page.locator('#Fecha').fill('2026-12-01');
    await page.locator('#Origen').selectOption('1');
    await expect(page.locator('#Fecha')).not.toHaveAttribute('aria-invalid', /./);
    await page.locator('#go').click();
    await expect(resumen.locator('li')).toHaveText([/^Importe F1: no puede superar \$\s500,00\.$/]);
    expect(envios).toEqual([]);

    await page.getByLabel('Pagar el saldo de F1').check();
    await page.locator('#go').click();
    await expect.poll(() => envios.length).toBe(1);
    await expect(resumen).toHaveCount(0);
    expect(envios[0].datos).toContain('Monto=500.00');
    expect(envios[0].datos).toContain('Imputaciones%5B1%5D.Monto=500.00');
    expect(errores).toEqual([]);
});

test('nuevo comprobante (D9): el total es neto + IVA, a la vista y en el campo oculto, en centavos exactos', async ({ page }) => {
    const total = (/<input type="hidden" id="ImporteTotal"[^>]*>/.exec(vista('Crear_tw'))?.[0] ?? '').replace(/value="[^"]*"/, 'value=""');
    const importe = (/<strong class="erp-total__importe" data-cxp-total-comprobante-texto>[^<]*<\/strong>/.exec(vista('Crear_tw'))?.[0] ?? '')
        .replace(/>[^<]*</, '><');
    expect(total).toContain('data-cxp-total-comprobante');
    expect(importe).not.toBe('');
    const { envios, errores } = await montar(page, `<form data-cxp-comprobante>
<label for="ImporteNeto">Neto</label><input id="ImporteNeto" type="number" step="0.01" data-cxp-neto>
<label for="ImporteIva">IVA</label><input id="ImporteIva" type="number" step="0.01" data-cxp-iva>${total}<p>${importe}</p></form>`,
    ['shared-ui.js', 'cuenta-por-pagar-comprobante.js']);
    const oculto = page.locator('#ImporteTotal');
    const texto = async () => (await page.locator('[data-cxp-total-comprobante-texto]').textContent())?.replace(/\u00a0/g, ' ');

    await expect(oculto).toHaveValue('');
    expect(await texto()).toBe('$ 0,00');
    await page.getByLabel('Neto').fill('1000');
    await page.getByLabel('IVA').fill('210');
    await expect(oculto).toHaveValue('1210.00');
    expect(await texto()).toBe('$ 1.210,00');
    await page.getByLabel('Neto').fill('0.1');
    await page.getByLabel('IVA').fill('0.2');
    await expect(oculto).toHaveValue('0.30');
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

// P-17: «18.150» es ambiguo (FIN-S-017: no se envía) y el navegador lo lee como 18,15. Mientras quede así, ningún total muestra
// ese número falso: «—». Con la regla de montos real (input-rules.js) y tecleado como lo haría la persona.
test.describe('P-17: un importe ambiguo no da un total falso', () => {
    test.use({ locale: 'es-AR' });
    const CON_REGLAS = ['shared-ui.js', 'input-rules.js', 'cuenta-por-pagar-imputacion.js', 'erp-errores.js'];
    const sinNbsp = async (loc) => (await loc.textContent())?.replace(/\u00a0/g, ' ');
    const teclear = async (page, selector, texto) => {
        await page.locator(selector).fill('');
        await page.locator(selector).click();
        await page.keyboard.type(texto);
    };

    test('pago: «18.150» deja el total en «—» y sin monto; al corregirlo, el total vuelve', async ({ page }) => {
        const { envios, errores } = await montar(page, conPago([['50000.00', ''], ['300.00', '']]), CON_REGLAS);
        const total = page.locator('[data-cxp-total]');
        const estado = page.getByRole('status');

        await page.getByLabel('Pagar el saldo de F1').check();
        expect(await sinNbsp(total)).toBe('$ 300,00');
        await teclear(page, '#f0', '18.150');
        expect(await sinNbsp(total)).toBe('—');
        await expect(page.locator('#monto')).toHaveValue('');
        await expect(estado).toContainText('Hay un importe que no se entiende: corregilo para ver el total.');
        await page.keyboard.press('Tab'); // al salir sigue sin corregir
        expect(await sinNbsp(total)).toBe('—');
        await expect(page.locator('#c0')).not.toBeChecked();

        await teclear(page, '#f0', '18150');
        expect(await sinNbsp(total)).toBe('$ 18.450,00');
        await expect(page.locator('#monto')).toHaveValue('18450.00');
        await expect(estado).toContainText('Pagás 2 facturas.');
        await asentar(page);
        expect(envios).toEqual([]);
        expect(errores).toEqual([]);
    });

    test('nota de crédito: con un importe ambiguo no dice cuánto queda sin aplicar', async ({ page }) => {
        const { errores } = await montar(page, `<form data-cxp-imputacion><input type="number" step="0.01" id="fila" name="imputaciones[0].Monto" data-cxp-imputar>
<p data-cxp-limite="20000.00" role="status"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`, CON_REGLAS);
        await teclear(page, '#fila', '1.500');
        expect(await sinNbsp(page.locator('[data-cxp-total]'))).toBe('—');
        await expect(page.locator('[data-cxp-diferencia]')).toHaveText('Hay un importe que no se entiende: corregilo para ver el total.');
        await teclear(page, '#fila', '1500');
        await expect(page.locator('[data-cxp-diferencia]')).toHaveText(/^Queda sin usar \$\s18\.500,00\.$/);
        expect(errores).toEqual([]);
    });

    test('nuevo comprobante: «121.000» de neto deja el total en «—» y el campo oculto vacío', async ({ page }) => {
        const { errores } = await montar(page, `<form data-cxp-comprobante>
<label for="ImporteNeto">Neto</label><input id="ImporteNeto" name="ImporteNeto" type="number" step="0.01" data-cxp-neto>
<label for="ImporteIva">IVA</label><input id="ImporteIva" name="ImporteIva" type="number" step="0.01" data-cxp-iva>
<input type="hidden" id="ImporteTotal" data-cxp-total-comprobante><p><strong data-cxp-total-comprobante-texto></strong></p></form>`,
        ['shared-ui.js', 'input-rules.js', 'cuenta-por-pagar-comprobante.js']);
        const texto = page.locator('[data-cxp-total-comprobante-texto]');
        await teclear(page, '#ImporteIva', '25410');
        await teclear(page, '#ImporteNeto', '121.000');
        expect(await sinNbsp(texto)).toBe('—');
        await expect(page.locator('#ImporteTotal')).toHaveValue('');
        await page.keyboard.press('Tab');
        expect(await sinNbsp(texto)).toBe('—');
        await teclear(page, '#ImporteNeto', '121000');
        expect(await sinNbsp(texto)).toBe('$ 146.410,00');
        await expect(page.locator('#ImporteTotal')).toHaveValue('146410.00');
        expect(errores).toEqual([]);
    });
});

test('el resumen de nota de crédito y anticipo informa lo que queda o lo que excede', async ({ page }) => {
    await montar(page, `<form data-cxp-imputacion><input type="number" step="0.01" id="fila" data-cxp-imputar>
<p data-cxp-limite="100.00"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`);
    const diferencia = page.locator('[data-cxp-diferencia]');
    await page.locator('#fila').fill('100');
    await expect(diferencia).toHaveText(/^Queda sin usar \$\s0,00\.$/);
    await page.locator('#fila').fill('100.01');
    await expect(diferencia).toHaveText(/^Supera en \$\s0,01 lo disponible\.$/);
});

test('al usar un adelanto el resumen no habla de nota de crédito', async ({ page }) => {
    const usar = vista('_UsarSaldoAFavor');
    const resumen = /<p\b[^>]*data-cxp-limite[^>]*>/.exec(usar)?.[0] ?? '';
    expect(resumen).toContain('data-cxp-origen="@origenLimite"');
    expect(usar).toContain('var origenLimite = Model.EsAdelanto ? "anticipo" : null;');
    await montar(page, `<form data-cxp-imputacion><input type="number" step="0.01" id="fila" data-cxp-imputar>
<p data-cxp-limite="100.00" data-cxp-origen="anticipo"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`);
    const diferencia = page.locator('[data-cxp-diferencia]');
    await page.locator('#fila').fill('40');
    await expect(diferencia).toHaveText(/^Queda sin usar \$\s60,00\.$/);
    await page.locator('#fila').fill('140');
    await expect(diferencia).toHaveText(/^Supera en \$\s40,00 lo disponible\.$/);
    await expect(diferencia).not.toContainText('nota de crédito');
});

/** Formulario sintético de «Completar» con el contrato de las vistas: una fila por saldo y, opcional, el disponible. */
const conSaldo = (saldos, limite, origen) => `<form data-cxp-imputacion>${saldos.map((s, i) => `
<div><div><input type="number" step="0.01" min="0" max="${s}" id="f${i}" name="imputaciones[${i}].Monto" data-cxp-imputar>
<button type="button" id="s${i}" data-cxp-saldo="${s}">Saldo</button></div></div>`).join('')}
<p ${limite === null ? '' : `data-cxp-limite="${limite}"`} ${origen ? `data-cxp-origen="${origen}"` : ''} role="status"><strong data-cxp-total></strong> <span data-cxp-diferencia></span></p></form>`;

const valores = (page) => page.locator('[data-cxp-imputar]').evaluateAll((c) => c.map((i) => /** @type {HTMLInputElement} */ (i).value));

test('«Completar» se limita a lo disponible menos las otras filas, en cualquier orden y al recompletar', async ({ page }) => {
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
    await expect(page.locator('[data-cxp-diferencia]')).toHaveText(/^Queda sin usar \$\s0,00\.$/);
    await page.locator('#f0').fill('');
    await page.locator('#f1').fill('');
    await page.locator('#s2').click(); // orden inverso
    expect(await valores(page)).toEqual(['', '', '100.00']);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('«Completar» opera a centavos exactos con disponibles decimales', async ({ page }) => {
    await montar(page, conSaldo(['5.00', '5.00', '5.00'], '0.60'));
    await page.locator('#f0').fill('0.1');
    await page.locator('#f1').fill('0.2');
    await page.locator('#s2').click(); // 0,60 - (0,1 + 0,2) sin 0.29999999999999993
    expect(await valores(page)).toEqual(['0.1', '0.2', '0.30']);
    await expect(page.locator('#f2')).toHaveJSProperty('validity.valid', true);
    await expect(page.locator('[data-cxp-diferencia]')).not.toContainText('Supera');
});

for (const [origen, nombre] of [['', 'de la nota de crédito'], ['anticipo', 'del anticipo']]) {
    test(`«Completar» sin disponible ${nombre}: no completa y explica el motivo`, async ({ page }) => {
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

test('«Completar» sin disponible declarado completa siempre el saldo de la fila', async ({ page }) => {
    await montar(page, conSaldo(['810.00', '50.00'], null));
    await page.locator('#f1').fill('999');
    await page.locator('#s0').click();
    expect(await valores(page)).toEqual(['810.00', '999']);
    await expect(page.locator('[data-cxp-aviso]')).toHaveCount(0);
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

// Backlog residual (DEF-06): a 390 px el saldo pendiente se salía de su tarjeta. Ahora es un erp-total dentro de erp-datos.
// Tanda 2 de Proveedores (S-02): el saldo es «Le debés» (parcial _LeDebes, con su desglose) y al lado van «Vencido» y «Vence en
// 7 días»; se arma el resumen real de Index_tw con el marcado real de _LeDebes en lugar del <partial>.
const LE_DEBES = (/<div class="erp-total" data-le-debes>[\s\S]*?<\/div>/.exec(vista('_LeDebes'))?.[0] ?? '');
function resumenIndex(importe) {
    const leDebes = LE_DEBES
        .replace('@etiqueta', 'Les debés')
        .replace('@CuentaPorPagarUiHelper.Moneda(Math.Abs(d.LeDebes))', importe)
        // Las ramas de Razor del desglose: queda el desglose, el renglón más largo.
        .replace(/@if \(desglose[\s\S]*$/, `<dd class="erp-total__otra">Facturas sin pagar ${importe} − a favor tuyo ${importe} (notas de crédito ${importe} · adelantos ${importe})</dd>\n</div>`);
    return (/<dl class="erp-datos[\s\S]*?<\/dl>/.exec(vista('Index_tw'))?.[0] ?? '')
        .replace(/<partial name="_LeDebes"[^>]*\/>/, leDebes)
        .replace(/^\s*@if \(Model\.Deuda is \{ \} deuda\)\s*$/m, '')
        .replace(/^\s*[{}]\s*$/gm, '')
        .replace(/@CuentaPorPagarUiHelper\.Moneda\(deuda\.(Vencido|VenceEn7Dias)\)/g, importe)
        .replace(/@l\.Total/g, '3');
}

for (const importe of ['$ 987.762.362,49', '-$ 9.999.999.999,99']) {
    test(`Index: el saldo ${importe} no sale de su recuadro a 390 px`, async ({ page }) => {
        const raiz = path.join(__dirname, '..');
        const resumen = resumenIndex(importe);
        expect(LE_DEBES).toContain('data-le-debes-importe');
        expect(resumen).toContain('data-le-debes-importe');
        expect(resumen).toContain('Vence en 7 días');
        expect(resumen).not.toContain('@');
        await page.setViewportSize({ width: 390, height: 800 });
        await page.setContent(`<!doctype html><html class="dark"><body><main style="padding:16px"><div class="erp-legible"><section class="erp-seccion">${resumen}</section></div></main></body></html>`);
        for (const hoja of ['theme-ml.css', 'tailwind.css', 'shared-components.css', 'erp-legible.css']) {
            await page.addStyleTag({ path: path.join(raiz, 'wwwroot', 'css', hoja) });
        }
        const sobresale = await page.locator('.erp-seccion').evaluate((seccion) => {
            const rango = document.createRange();
            rango.selectNodeContents(seccion.querySelector('.erp-total__importe'));
            const estilo = getComputedStyle(seccion);
            return rango.getBoundingClientRect().right - (seccion.getBoundingClientRect().right - parseFloat(estilo.paddingRight));
        });
        expect(sobresale).toBeLessThanOrEqual(0);
    });
}

// Tanda 2 de Proveedores: la búsqueda en vivo reemplaza solo la región; el script copia la cantidad al resumen (el saldo ya no: «Le
// debés» no depende de la búsqueda) y pone al día la vuelta (returnUrl, S-11) de «Registrar pago» y «Nuevo comprobante», que están
// fuera de la región, con la dirección nueva.
test('búsqueda en vivo: el resumen copia la cantidad y «Registrar pago» y «Nuevo comprobante» vuelven con lo buscado', async ({ page }) => {
    const index = vista('Index_tw');
    expect(index).toMatch(/<a asp-action="Pagar" asp-route-proveedorId="@f\.ProveedorId" asp-route-returnUrl="@aca" data-cxp-vuelta/);
    expect(index).toMatch(/<a asp-action="Crear" asp-route-proveedorId="@f\.ProveedorId" asp-route-returnUrl="@aca" data-cxp-vuelta/);
    const { errores } = await montar(page, `<dl><div><dt>Comprobantes</dt><dd data-cxp-resumen-cantidad>5</dd></div></dl>
<a id="pagar" data-cxp-vuelta href="/CuentaPorPagar/Pagar?proveedorId=3&amp;returnUrl=%2FCuentaPorPagar">Registrar pago</a>
<a id="nuevo" data-cxp-vuelta href="/CuentaPorPagar/Crear?returnUrl=%2FCuentaPorPagar">Nuevo comprobante</a>
<a id="otro" href="/CuentaPorPagar/Antiguedad">Antigüedad de deuda</a>
<div id="cxp-resultados" data-cxp-cantidad="5"></div>`, ['cuenta-por-pagar-listado.js']);

    await page.evaluate(() => {
        // Lo que hace erp-listado.js al terminar: la dirección nueva, la región nueva y el aviso.
        history.replaceState(null, '', '/CuentaPorPagar?ProveedorId=3&Busqueda=A-1');
        document.getElementById('cxp-resultados')?.setAttribute('data-cxp-cantidad', '1');
        document.dispatchEvent(new CustomEvent('listado:resultados'));
    });

    const vuelta = encodeURIComponent('/CuentaPorPagar?ProveedorId=3&Busqueda=A-1');
    await expect(page.locator('[data-cxp-resumen-cantidad]')).toHaveText('1');
    await expect(page.locator('#pagar')).toHaveAttribute('href', `/CuentaPorPagar/Pagar?proveedorId=3&returnUrl=${vuelta}`);
    await expect(page.locator('#nuevo')).toHaveAttribute('href', `/CuentaPorPagar/Crear?returnUrl=${vuelta}`);
    await expect(page.locator('#otro')).toHaveAttribute('href', '/CuentaPorPagar/Antiguedad');
    expect(errores).toEqual([]);
});

// Tanda 7 de Proveedores: en «Pagos hechos» la búsqueda en vivo reemplaza solo #tes-resultados. El período, cada cuenta, el campo
// oculto del período y la vuelta de la ventana «Cuentas de pago» ([data-tes-busqueda]) están fuera: el script les pone la búsqueda.
test('Pagos hechos: el período, cada cuenta y la vuelta de «Cuentas de pago» conservan lo buscado, y lo sueltan al borrarlo', async ({ page }) => {
    const index = fs.readFileSync(path.join(__dirname, '..', 'Views', 'Tesoreria', 'Index_tw.cshtml'), 'utf8');
    expect(index).toContain('<script src="~/js/cuenta-por-pagar-listado.js" asp-append-version="true"></script>');
    expect((index.match(/data-tes-busqueda/g) || []).length).toBeGreaterThanOrEqual(5);
    const { errores } = await montar(page, `<a id="mes" data-tes-busqueda href="/Tesoreria?desde=2026-12-01&amp;hasta=2026-12-31">Este mes</a>
<a id="banco" data-tes-busqueda data-tes-cuenta="3" href="/Tesoreria?desde=2026-12-01&amp;hasta=2026-12-31&amp;cuenta=3">Banco</a>
<form id="periodo"><input type="hidden" name="busqueda" value="" disabled data-tes-busqueda /></form>
<form id="borrar"><input type="hidden" name="returnUrl" value="/Tesoreria?desde=2026-12-01&amp;hasta=2026-12-31&amp;cuentas=lista" data-tes-busqueda /></form>
<a id="otro" href="/Tesoreria?desde=2026-11-01">Otro</a>
<div id="tes-resultados"></div>`, ['cuenta-por-pagar-listado.js']);

    await page.evaluate(() => {
        history.replaceState(null, '', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31&busqueda=Pérez SA');
        document.dispatchEvent(new CustomEvent('listado:resultados'));
    });
    await expect(page.locator('#mes')).toHaveAttribute('href', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31&busqueda=P%C3%A9rez+SA');
    await expect(page.locator('#banco')).toHaveAttribute('href', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31&cuenta=3&busqueda=P%C3%A9rez+SA');
    await expect(page.locator('#periodo input')).toHaveValue('Pérez SA');
    await expect(page.locator('#periodo input')).toBeEnabled();
    await expect(page.locator('#borrar input')).toHaveValue('/Tesoreria?desde=2026-12-01&hasta=2026-12-31&cuentas=lista&busqueda=P%C3%A9rez+SA');
    await expect(page.locator('#otro')).toHaveAttribute('href', '/Tesoreria?desde=2026-11-01');

    // Borrar la búsqueda la saca de todos, y el período ya no la envía.
    await page.evaluate(() => {
        history.replaceState(null, '', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31');
        document.dispatchEvent(new CustomEvent('listado:resultados'));
    });
    await expect(page.locator('#mes')).toHaveAttribute('href', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31');
    await expect(page.locator('#banco')).toHaveAttribute('href', '/Tesoreria?desde=2026-12-01&hasta=2026-12-31&cuenta=3');
    await expect(page.locator('#periodo input')).toBeDisabled();
    await expect(page.locator('#borrar input')).toHaveValue('/Tesoreria?desde=2026-12-01&hasta=2026-12-31&cuentas=lista');
    expect(errores).toEqual([]);
});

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

test('cheque emitido con el medio como botones de opción (Pagar_tw y Anticipar_tw)', async ({ page }) => {
    const { envios, errores } = await montar(page, `<form id="f" method="post" action="/CuentaPorPagar/x">
<fieldset><legend>Medio</legend>
<label><input type="radio" id="Medio-Efectivo" name="Medio" value="Efectivo" checked> Efectivo</label>
<label><input type="radio" id="Medio-Cheque" name="Medio" value="Cheque"> Cheque</label></fieldset>
<div data-cxp-cheque="Cheque" hidden><label for="ChequeId">Cheque emitido</label>
<select id="ChequeId" name="ChequeId" disabled><option value="">Sin cheque</option><option value="7">Cheque 7</option></select></div>
<button type="submit" id="go">Registrar</button></form>`);
    const cheque = page.getByLabel('Cheque emitido');
    await expect(cheque).toBeHidden();
    await page.getByRole('radio', { name: 'Cheque' }).check();
    await expect(cheque).toBeVisible();
    await expect(cheque).toBeEnabled();
    await page.selectOption('#ChequeId', '7');
    await page.getByRole('radio', { name: 'Efectivo' }).check();
    await expect(cheque).toBeHidden();
    await page.locator('#go').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toBe('Medio=Efectivo');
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

// ── Tanda 5 de Proveedores: el comprobante en el orden del papel (S-10 a), sin vencimiento ni orden en la nota de crédito, el aviso
// de número repetido (B-3) y el panel de la orden (S-05). Campos sintéticos con el contrato data-cxp-* de Crear_tw y
// _CxpComprobanteOrden; el script es el real.
const COMPROBANTE = `
<fieldset><legend>Tipo</legend>
<label><input type="radio" name="Tipo" value="Factura" checked> Factura</label>
<label><input type="radio" name="Tipo" value="NotaCredito"> Nota de crédito</label></fieldset>
<label for="NumeroComprobante">Número de comprobante</label><input id="NumeroComprobante" name="NumeroComprobante" data-cxp-numero>
<div id="parecidos" role="status" data-cxp-parecidos data-url="/CuentaPorPagar/ComprobantesParecidos"></div>
<label for="FechaEmision">Fecha de emisión</label><input id="FechaEmision" name="FechaEmision" type="date" data-cxp-emision>
<div id="zona-vence" data-cxp-sin-nota-credito>
<label for="FechaVencimiento">Vencimiento (opcional)</label><input id="FechaVencimiento" name="FechaVencimiento" type="date" data-cxp-vence>
<button type="button" aria-pressed="false" data-cxp-plazo="0">Contado</button>
<button type="button" aria-pressed="false" data-cxp-plazo="30">A 30 días</button>
<button type="button" aria-pressed="false" data-cxp-plazo="60">A 60 días</button></div>
<label for="ImporteNeto">Neto</label><input id="ImporteNeto" name="ImporteNeto" type="number" step="0.01" data-cxp-neto>
<label for="ImporteIva">IVA</label><input id="ImporteIva" name="ImporteIva" type="number" step="0.01" data-cxp-iva>
<input type="hidden" id="ImporteTotal" name="ImporteTotal" data-cxp-total-comprobante><p><strong data-cxp-total-comprobante-texto></strong></p>`;

const SIN_ORDEN = `<input type="hidden" id="ProveedorId" name="ProveedorId" value="">
<div id="zona-orden" data-cxp-sin-nota-credito><label for="OrdenCompraId">Orden de compra (opcional)</label>
<select id="OrdenCompraId" name="OrdenCompraId" data-cxp-ordenes data-url="/CuentaPorPagar/OrdenesDelProveedor"><option value="">Sin orden de compra</option></select></div>`;

const opcionOrden = (id, numero, total, neto, iva, recibido, unidades, facturada) =>
    `<option value="${id}" data-resumen="${numero} · $ ${total}" data-total="${total}" data-neto="${neto}" data-iva="${iva}" data-recibido="${recibido}"
data-total-texto="$ ${total}" data-iva-texto="$ ${iva}" data-recibido-texto="$ ${recibido}" data-unidades="(${unidades})" data-facturada="${facturada}">${numero}</option>`;

const CON_ORDEN = `<input type="hidden" name="ProveedorId" value="7">
<details id="panel" data-cxp-orden-panel data-cxp-sin-nota-credito><summary>Importes de la orden <span data-cxp-orden-resumen></span></summary>
<label for="OrdenCompraId">Orden</label><select id="OrdenCompraId" name="OrdenCompraId" data-cxp-orden>
${opcionOrden(1, 'OC-1', '1210.00', '1000.00', '210.00', '484.00', '4 de 10', 'false')}
${opcionOrden(2, 'OC-2', '500.00', '500.00', '0.00', '0.00', '0 de 5', 'true')}</select>
<dl><dt>Total de la orden</dt><dd data-cxp-orden-total></dd><dt>IVA incluido</dt><dd data-cxp-orden-iva></dd>
<dt>Lo recibido <span data-cxp-orden-unidades></span></dt><dd data-cxp-orden-recibido></dd></dl>
<p data-cxp-orden-facturada hidden>Esta orden ya tiene una factura cargada.</p>
<button type="button" data-cxp-usar-orden>Usar los importes de la orden</button>
<p role="status" data-cxp-comparacion></p></details>`;

const formComprobante = (extra) => `<form id="f" method="post" action="/CuentaPorPagar/Crear" data-cxp-comprobante>${extra}${COMPROBANTE}
<button type="submit" id="go">Registrar comprobante</button></form>`;
const SCRIPTS_COMPROBANTE = ['shared-ui.js', 'cuenta-por-pagar-comprobante.js'];

/** Responde una lectura JSON del formulario y anota cada pedido. */
async function responder(page, ruta, datos) {
    const pedidos = [];
    await page.route(`${ORIGIN}${ruta}**`, (route) => {
        pedidos.push(new URL(route.request().url()).searchParams);
        return route.fulfill({ contentType: 'application/json', body: JSON.stringify(datos) });
    });
    return pedidos;
}

test('comprobante (tanda 5): «A 30 días» pone el vencimiento desde la emisión y se corre con ella', async ({ page }) => {
    const { errores } = await montar(page, formComprobante(SIN_ORDEN), SCRIPTS_COMPROBANTE);
    const vence = page.getByLabel('Vencimiento (opcional)');
    const a30 = page.getByRole('button', { name: 'A 30 días' });

    await page.getByLabel('Fecha de emisión').fill('');
    await a30.click();
    await expect(page.getByLabel('Fecha de emisión')).toBeFocused();
    await expect(vence).toHaveValue('');

    await page.getByLabel('Fecha de emisión').fill('2026-12-31');
    await a30.click();
    await expect(vence).toHaveValue('2027-01-30');
    await expect(a30).toHaveAttribute('aria-pressed', 'true');
    await expect(page.getByRole('button', { name: 'Contado' })).toHaveAttribute('aria-pressed', 'false');

    await page.getByLabel('Fecha de emisión').fill('2026-02-01');
    await expect(vence).toHaveValue('2026-03-03');
    await page.getByRole('button', { name: 'A 60 días' }).click();
    await expect(vence).toHaveValue('2026-04-02');
    await page.getByRole('button', { name: 'Contado' }).click();
    await expect(vence).toHaveValue('2026-02-01');

    // Escrito a mano, ningún plazo queda marcado.
    await vence.fill('2026-02-20');
    for (const nombre of ['Contado', 'A 30 días', 'A 60 días'])
        await expect(page.getByRole('button', { name: nombre })).toHaveAttribute('aria-pressed', 'false');
    expect(errores).toEqual([]);
});

test('comprobante (tanda 5): con nota de crédito el vencimiento y la orden se ocultan y no se envían', async ({ page }) => {
    const { envios, errores } = await montar(page, formComprobante(SIN_ORDEN), SCRIPTS_COMPROBANTE);
    await page.getByLabel('Fecha de emisión').fill('2026-12-01');
    await page.getByRole('button', { name: 'A 30 días' }).click();
    await page.getByLabel('Número de comprobante').fill('NC-1');
    await page.getByLabel('Neto').fill('100');
    await page.getByLabel('IVA').fill('0');

    await page.getByRole('radio', { name: 'Nota de crédito' }).check();
    await expect(page.locator('#zona-vence')).toBeHidden();
    await expect(page.locator('#zona-orden')).toBeHidden();
    await expect(page.locator('#FechaVencimiento')).toBeDisabled();
    await expect(page.locator('#OrdenCompraId')).toBeDisabled();
    await page.locator('#go').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].datos).toContain('Tipo=NotaCredito');
    expect(envios[0].datos).toContain('ImporteTotal=100.00');
    expect(envios[0].datos).not.toContain('FechaVencimiento');
    expect(envios[0].datos).not.toContain('OrdenCompraId');

    // Vuelta a factura: el vencimiento escrito sigue ahí y se envía.
    await page.getByRole('radio', { name: 'Factura' }).check();
    await expect(page.getByLabel('Vencimiento (opcional)')).toHaveValue('2026-12-31');
    await expect(page.locator('#OrdenCompraId')).toBeEnabled();
    expect(errores).toEqual([]);
});

test('comprobante (B-3): un número ya cargado se avisa con «Ver» junto al número y no frena el envío', async ({ page }) => {
    const { envios, errores } = await montar(page, formComprobante(SIN_ORDEN), SCRIPTS_COMPROBANTE);
    const pedidos = await responder(page, '/CuentaPorPagar/ComprobantesParecidos',
        [{ id: 12, texto: 'Ya cargaste A-0001-00001234 el 12/12/2026 por $ 9.000,00', url: '/CuentaPorPagar/Detalle/12' }]);
    const zona = page.locator('#parecidos');

    // Sin proveedor todavía no se pregunta nada.
    await page.getByLabel('Número de comprobante').fill('A-1-1234');
    await page.getByLabel('Número de comprobante').blur();
    await asentar(page);
    expect(pedidos).toEqual([]);

    await page.evaluate(() => {
        const p = /** @type {HTMLInputElement} */ (document.querySelector('#ProveedorId'));
        p.value = '7';
        p.dispatchEvent(new Event('change', { bubbles: true }));
    });
    await expect(zona).toContainText('Ya cargaste A-0001-00001234 el 12/12/2026 por $ 9.000,00 (Ver).');
    await expect(zona).toContainText('Si es otro comprobante, seguí.');
    expect(pedidos.at(-1)?.get('proveedorId')).toBe('7');
    expect(pedidos.at(-1)?.get('tipo')).toBe('Factura');
    expect(pedidos.at(-1)?.get('numero')).toBe('A-1-1234');
    await expect(zona.getByRole('link', { name: 'Ver' })).toHaveAttribute('href', '/CuentaPorPagar/Detalle/12?returnUrl=%2F');

    // Un número sin dígitos borra el aviso sin preguntar.
    const antes = pedidos.length;
    await page.getByLabel('Número de comprobante').fill('sin número');
    await page.getByLabel('Número de comprobante').blur();
    await expect(zona).toBeEmpty();
    expect(pedidos.length).toBe(antes);

    await page.getByLabel('Número de comprobante').fill('A-1-1234');
    await page.getByLabel('Neto').fill('1000');
    await page.getByLabel('IVA').fill('210');
    await page.locator('#go').click();
    // Lo único enviado es el alta (al elegir el proveedor también se leyeron sus órdenes, con GET).
    const altas = () => envios.filter((e) => e.metodo === 'POST');
    await expect.poll(() => altas().length).toBe(1);
    expect(altas()[0].datos).toContain('NumeroComprobante=A-1-1234');
    expect(errores).toEqual([]);
});

test('comprobante sin orden: al elegir el proveedor, «Orden de compra (opcional)» muestra las suyas', async ({ page }) => {
    const { errores } = await montar(page, formComprobante(SIN_ORDEN), SCRIPTS_COMPROBANTE);
    const pedidos = await responder(page, '/CuentaPorPagar/OrdenesDelProveedor', [{ id: 5, numero: 'OC-5' }, { id: 6, numero: 'OC-6' }]);
    const elegir = (valor) => page.evaluate((v) => {
        const p = /** @type {HTMLInputElement} */ (document.querySelector('#ProveedorId'));
        p.value = v;
        p.dispatchEvent(new Event('change', { bubbles: true }));
    }, valor);

    await elegir('7');
    await expect(page.locator('#OrdenCompraId option')).toHaveText(['Sin orden de compra', 'OC-5', 'OC-6']);
    expect(pedidos.at(-1)?.get('proveedorId')).toBe('7');
    await elegir('');
    await expect(page.locator('#OrdenCompraId option')).toHaveText(['Sin orden de compra']);
    expect(errores).toEqual([]);
});

test('comprobante desde una orden (S-05): «Usar los importes de la orden» los copia y la comparación dice si suma lo mismo', async ({ page }) => {
    const { errores } = await montar(page, formComprobante(CON_ORDEN), SCRIPTS_COMPROBANTE);
    const comparacion = page.locator('[data-cxp-comparacion]');
    const sinNbsp = async (loc) => (await loc.textContent())?.replace(/\u00a0/g, ' ');

    // Nunca solos (D-03): los importes empiezan vacíos.
    await expect(page.getByLabel('Neto')).toHaveValue('');
    await expect(page.locator('[data-cxp-orden-total]')).toHaveText('$ 1210.00');
    await expect(comparacion).toHaveText('Escribí el neto y el IVA, o usá los importes de la orden.');

    await page.locator('#panel').evaluate((d) => { /** @type {HTMLDetailsElement} */ (d).open = true; });
    await page.getByRole('button', { name: 'Usar los importes de la orden' }).click();
    await expect(page.getByLabel('Neto')).toHaveValue('1000.00');
    await expect(page.getByLabel('IVA')).toHaveValue('210.00');
    await expect(page.locator('#ImporteTotal')).toHaveValue('1210.00');
    await expect.poll(() => sinNbsp(comparacion)).toBe('La factura suma $ 1.210,00: igual que la orden.');

    await page.getByLabel('IVA').fill('200');
    await expect.poll(() => sinNbsp(comparacion)).toBe('La factura suma $ 1.200,00: $ 10,00 menos que la orden.');
    await page.getByLabel('Neto').fill('284');
    await expect.poll(() => sinNbsp(comparacion)).toBe('La factura suma $ 484,00: igual que lo recibido.');

    // Otra orden del proveedor: el panel cambia sin ir al servidor y avisa si ya tiene factura.
    await page.selectOption('#OrdenCompraId', '2');
    await expect(page.locator('[data-cxp-orden-resumen]')).toHaveText('OC-2 · $ 500.00');
    await expect(page.locator('[data-cxp-orden-unidades]')).toHaveText('(0 de 5)');
    await expect(page.getByText('Esta orden ya tiene una factura cargada.')).toBeVisible();
    await expect.poll(() => sinNbsp(comparacion)).toBe('La factura suma $ 484,00: $ 16,00 menos que la orden.');

    // Con nota de crédito el panel se oculta y la orden no viaja.
    await page.getByRole('radio', { name: 'Nota de crédito' }).check();
    await expect(page.locator('#panel')).toBeHidden();
    await expect(page.locator('#OrdenCompraId')).toBeDisabled();
    expect(errores).toEqual([]);
});

// ── Tanda 3 de Proveedores: el pago ──────────────────────────────────────────────────────────────────────────────────────────
// El botón dice el importe (S-03), «Marcar las vencidas», el adelanto con su monto, la línea de «Efectivo» (B-7), la fecha hasta
// mañana (B-4), los dos modos de la pantalla y «Tenés $ X a favor» (P-02). Lo que arma el servidor (el origen elegido, la sugerencia
// y la vuelta al pago después de usar un saldo a favor) lo prueban CuentaPorPagarHttpTests.Tanda3 y CuentaPorPagarUiContractTests.

/** El botón real de una vista, sin la expresión de Razor que dibuja el importe inicial. */
const botonDe = (nombre) => (/<button\b[^>]*data-cxp-submit>[\s\S]*?<\/button>/.exec(vista(nombre))?.[0] ?? '')
    .replace(/<span class="material-symbols-outlined"[^>]*>[^<]*<\/span>/, '')
    .replace(/(data-cxp-submit-importe="[^"]*">)@\([^<]*\)(<\/span>)/, '$1$2')
    .replace('<button', '<button id="go"');

const textoDe = async (loc) => ((await loc.textContent()) ?? '').replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();

test('el botón del pago dice el importe y, sin importe, queda con su texto solo', async ({ page }) => {
    const boton = botonDe('Pagar_tw');
    expect(boton).toContain('<span data-cxp-submit-importe=" de "></span>');
    const { envios, errores } = await montar(page, conPago([['300.00', ''], ['81000.00', '']]).replace('</form>', `${boton}</form>`));
    const go = page.locator('#go');
    expect(await textoDe(go)).toBe('Registrar pago');
    await page.getByLabel('Pagar el saldo de F1').check();
    expect(await textoDe(go)).toBe('Registrar pago de $ 81.000,00');
    await page.getByLabel('Pagar el saldo de F0').check();
    expect(await textoDe(go)).toBe('Registrar pago de $ 81.300,00');
    await page.getByLabel('Pagar el saldo de F0').uncheck();
    await page.getByLabel('Pagar el saldo de F1').uncheck();
    expect(await textoDe(go)).toBe('Registrar pago');
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('«Usar» dice cuánto se usa del saldo a favor', async ({ page }) => {
    const boton = botonDe('_UsarSaldoAFavor');
    expect(boton).toContain('<span data-cxp-submit-importe=" "></span>');
    const { errores } = await montar(page, conSaldo(['19200.00', '500.00'], '20000.00').replace('</form>', `${boton}</form>`));
    const go = page.locator('#go');
    expect(await textoDe(go)).toBe('Usar');
    await page.locator('#s0').click();
    expect(await textoDe(go)).toBe('Usar $ 19.200,00');
    await expect(page.locator('[data-cxp-diferencia]')).toHaveText(/^Queda sin usar \$\s800,00\.$/);
    await page.locator('#f1').fill('900');
    await expect(page.locator('[data-cxp-diferencia]')).toHaveText(/^Supera en \$\s100,00 lo disponible\.$/);
    expect(await textoDe(go)).toBe('Usar $ 20.100,00');
    expect(errores).toEqual([]);
});

test('«Marcar las vencidas» marca «Pagar el saldo» en cada factura vencida y en ninguna otra', async ({ page }) => {
    const parcial = vista('_CxpImputacion');
    const marcar = /<button\b[^>]*data-cxp-marcar-vencidas[^>]*>[^<]*<\/button>/.exec(parcial)?.[0] ?? '';
    expect(marcar).toContain('type="button"');
    expect(marcar).toContain(' hidden>');
    expect(parcial).toContain('<tr data-cxp-fila data-cxp-vencida="@(c.DiasVencido > 0 ? "" : null)">');
    const vencidas = [true, false, true];
    const html = conPago([['100.00', ''], ['200.00', '50'], ['300.00', '']])
        .replace('<table>', `${marcar}<table>`)
        .replace(/<tr data-cxp-fila>/g, (() => { let i = 0; return () => `<tr data-cxp-fila${vencidas[i++] ? ' data-cxp-vencida' : ''}>`; })());
    const { envios, errores } = await montar(page, html);
    const boton = page.getByRole('button', { name: 'Marcar las vencidas' });
    await expect(boton).toBeVisible(); // sin script queda oculto: no haría nada
    await boton.click();
    await expect(page.locator('#c0')).toBeChecked();
    await expect(page.locator('#c1')).not.toBeChecked();
    await expect(page.locator('#c2')).toBeChecked();
    expect(await valores(page)).toEqual(['100.00', '50', '300.00']);
    await expect(page.locator('#monto')).toHaveValue('450.00');
    await expect(page.getByRole('status')).toContainText('Pagás 3 facturas.');
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test('el adelanto: el botón repite el monto escrito', async ({ page }) => {
    const anticipar = vista('Anticipar_tw');
    expect(formsPost(anticipar)[0]).toContain('data-cxp-adelanto');
    expect(/<input id="Monto"[^>]*>/.exec(anticipar)?.[0]).toContain('data-cxp-adelanto-monto');
    const boton = botonDe('Anticipar_tw');
    expect(boton).toContain('<span data-cxp-submit-importe=" de "></span>');
    const { envios, errores } = await montar(page, `<form id="f" data-cxp-adelanto>
<label for="Monto">Importe del adelanto</label><input id="Monto" name="Monto" type="number" step="0.01" min="0.01" data-cxp-adelanto-monto>
${boton}</form>`);
    const go = page.locator('#go');
    expect(await textoDe(go)).toBe('Registrar adelanto');
    await page.getByLabel('Importe del adelanto').fill('600');
    expect(await textoDe(go)).toBe('Registrar adelanto de $ 600,00');
    await page.getByLabel('Importe del adelanto').fill('0');
    expect(await textoDe(go)).toBe('Registrar adelanto');
    await asentar(page);
    expect(envios).toEqual([]);
    expect(errores).toEqual([]);
});

test.describe('el adelanto con la regla de montos', () => {
    test.use({ locale: 'es-AR' });

    test('con un monto ambiguo («18.150») el botón no dice un importe falso', async ({ page }) => {
        const { errores } = await montar(page, `<form id="f" data-cxp-adelanto>
<label for="Monto">Importe del adelanto</label><input id="Monto" name="Monto" type="number" step="0.01" data-rule="monto" data-cxp-adelanto-monto>
${botonDe('Anticipar_tw')}</form>`, ['shared-ui.js', 'input-rules.js', 'cuenta-por-pagar-imputacion.js']);
        const go = page.locator('#go');
        await page.locator('#Monto').click();
        await page.keyboard.type('18.150');
        await page.keyboard.press('Tab');
        expect(await textoDe(go)).toBe('Registrar adelanto');
        await page.locator('#Monto').fill('');
        await page.locator('#Monto').click();
        await page.keyboard.type('18150');
        await page.keyboard.press('Tab');
        expect(await textoDe(go)).toBe('Registrar adelanto de $ 18.150,00');
        expect(errores).toEqual([]);
    });
});

test('la fecha del pago no puede pasar de mañana: el resumen de errores lo dice antes de enviar', async ({ page }) => {
    const fecha = /<input id="Fecha"[^>]*>/.exec(vista('_PagoComoPagas'))?.[0] ?? '';
    expect(fecha).toContain('max="@Reloj.HoyIso(1)"');
    const campo = fecha.replace('max="@Reloj.HoyIso(1)"', 'max="2026-12-02"').replace(/value="@\([\s\S]*?\)\)"/, 'value="2026-12-03"');
    expect(campo).not.toContain('@');
    const { envios, errores } = await montar(page, `<form id="f" method="post" action="/CuentaPorPagar/x" data-prevent-double-submit data-erp-errores>
<label for="Fecha">Fecha del pago</label>${campo}<button type="submit" id="go">Registrar pago</button></form>`);
    await page.locator('#go').click();
    const resumen = page.locator('[data-erp-resumen-errores]');
    await expect(resumen.locator('li')).toHaveText([/^Fecha del pago: no puede superar /]);
    expect(envios).toEqual([]);
    await page.locator('#Fecha').fill('2026-12-02');
    await page.locator('#go').click();
    await expect.poll(() => envios.length).toBe(1);
    expect(errores).toEqual([]);
});

/** Una pantalla con el CSS real del layout y del módulo (sin script): para lo que resuelve solo el CSS. */
async function conEstilos(page, cuerpo, ancho = 1280) {
    await page.setViewportSize({ width: ancho, height: 800 });
    await page.setContent(`<!doctype html><html lang="es" class="dark"><body><main style="padding:16px"><div class="erp-legible grid gap-4">${cuerpo}</div></main></body></html>`);
    for (const hoja of ['theme-ml.css', 'tailwind.css', 'palette.css', 'shared-components.css', 'modulo-tabs.css', 'erp-legible.css', 'erp-listado.css', 'cuentaporpagar.css']) {
        await page.addStyleTag({ path: path.join(__dirname, '..', 'wwwroot', 'css', hoja) });
    }
}

test('B-7: con «Efectivo» elegido se ve que el pago no sale de la Caja de ventas, sin script', async ({ page }) => {
    const como = vista('_PagoComoPagas');
    expect(como).toContain('<fieldset data-ayuda-ancla="proveedores-pago-medio" class="erp-campo cxp-medio">');
    const aviso = /<p id="cxp-pago-efectivo"[^>]*>[^<]*<\/p>/.exec(como)?.[0] ?? '';
    expect(aviso).toContain('class="erp-campo__ayuda cxp-aviso-efectivo"');
    await conEstilos(page, `<form><fieldset class="erp-campo cxp-medio"><legend class="erp-campo__etiqueta mb-2">Medio</legend>
<label class="erp-opcion"><input type="radio" id="Medio-Efectivo" name="Medio" value="Efectivo" aria-describedby="cxp-pago-efectivo"> Efectivo</label>
<label class="erp-opcion"><input type="radio" id="Medio-Transferencia" name="Medio" value="Transferencia" checked> Transferencia</label>
${aviso.replace('@avisoEfectivo', 'Este pago no sale de la Caja de ventas.')}</fieldset></form>`);
    const linea = page.getByText('Este pago no sale de la Caja de ventas.');
    await expect(linea).toBeHidden();
    await page.getByRole('radio', { name: 'Efectivo' }).check();
    await expect(linea).toBeVisible();
    await expect(page.getByRole('radio', { name: 'Efectivo' })).toHaveAccessibleDescription('Este pago no sale de la Caja de ventas.');
    await page.getByRole('radio', { name: 'Transferencia' }).check();
    await expect(linea).toBeHidden();
});

test('los dos modos: «Pagar facturas» y «Adelantar dinero» son enlaces, la elegida marcada también sin color', async ({ page }) => {
    const nav = (/<nav class="modulo-subtabs cxp-modos[\s\S]*?<\/nav>/.exec(vista('_PagoEncabezado'))?.[0] ?? '')
        .replace(/asp-action="(\w+)" asp-route-proveedorId="@p\?\.Id" asp-route-returnUrl="@vuelta\?\.Url"/g,
            (_, accion) => `href="/CuentaPorPagar/${accion}?proveedorId=3"`)
        .replace('aria-current="@(Model.EsAdelanto ? null : "page")"', 'aria-current="page"')
        .replace('aria-current="@(Model.EsAdelanto ? "page" : null)"', '');
    expect(nav).not.toContain('@');
    await conEstilos(page, `<header class="erp-seccion">${nav}</header>`, 390);
    const pagar = page.getByRole('link', { name: 'Pagar facturas' });
    const adelantar = page.getByRole('link', { name: 'Adelantar dinero' });
    await expect(page.getByRole('navigation', { name: 'Qué registrás' })).toBeVisible();
    await expect(pagar).toHaveAttribute('aria-current', 'page');
    await expect(adelantar).not.toHaveAttribute('aria-current', /./);
    await expect(adelantar).toHaveAttribute('href', '/CuentaPorPagar/Anticipar?proveedorId=3');
    expect(await pagar.evaluate((e) => getComputedStyle(e).textDecorationLine)).toContain('underline');
    expect(await adelantar.evaluate((e) => getComputedStyle(e).textDecorationLine)).not.toContain('underline');
    // Sin separador arriba (va debajo del título) y sin salirse a 390 px.
    expect(await page.locator('.cxp-modos').evaluate((e) => getComputedStyle(e).borderTopWidth)).toBe('0px');
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});

test('«Tenés $ X a favor»: cada saldo con «Usar en facturas», que vuelve al pago, sin salirse a 390 px', async ({ page }) => {
    const encabezado = vista('_PagoEncabezado');
    expect(encabezado).toContain('<a asp-action="ImputarNotaCredito" asp-route-id="@nc.Id" asp-route-returnUrl="@aca"');
    expect(encabezado).toContain('<a asp-action="AplicarAnticipo" asp-route-id="@a.Id" asp-route-returnUrl="@aca"');
    expect(encabezado).toContain('Url.Action("Pagar", new { proveedorId = p?.Id, comprobanteId, returnUrl = vuelta?.Url })');
    expect(encabezado).toContain('Url.Action("Anticipar", new { proveedorId = p?.Id, returnUrl = vuelta?.Url })');
    const item = (texto, href, contexto) => `<li class="cxp-a-favor__item"><span>${texto}</span>
<a href="${href}" class="btn-erp-secondary btn-erp-sm">Usar en facturas<span class="sr-only"> ${contexto}</span></a></li>`;
    const vuelta = encodeURIComponent('/CuentaPorPagar/Pagar?proveedorId=3');
    await conEstilos(page, `<section class="erp-seccion cxp-a-favor" aria-labelledby="t"><h2 id="t" class="erp-seccion__titulo">Tenés $ 9.999.999.999,99 a favor</h2>
<p class="erp-campo__ayuda">Usalo en sus facturas antes de pagar: así no le pagás de más. Al terminar volvés a esta pantalla.</p>
<ul class="cxp-a-favor__lista" role="list">
${item('Nota de crédito NC-0001-000012345678 · <strong>$ 9.999.999.999,99</strong>', `/CuentaPorPagar/ImputarNotaCredito/7?returnUrl=${vuelta}`, 'la nota de crédito NC-0001-000012345678')}
${item('Adelanto del 15/12/2026 · <strong>$ 1.000,00</strong>', `/CuentaPorPagar/AplicarAnticipo/8?returnUrl=${vuelta}`, 'el adelanto del 15/12/2026')}
</ul></section>`, 390);
    await expect(page.getByRole('link', { name: 'Usar en facturas la nota de crédito NC-0001-000012345678' }))
        .toHaveAttribute('href', `/CuentaPorPagar/ImputarNotaCredito/7?returnUrl=${vuelta}`);
    await expect(page.getByRole('link', { name: 'Usar en facturas el adelanto del 15/12/2026' }))
        .toHaveAttribute('href', `/CuentaPorPagar/AplicarAnticipo/8?returnUrl=${vuelta}`);
    const sobresale = await page.locator('.cxp-a-favor').evaluate((seccion) => {
        const borde = seccion.getBoundingClientRect().right;
        return Math.max(...[...seccion.querySelectorAll('li > *')].map((e) => e.getBoundingClientRect().right - borde));
    });
    expect(sobresale).toBeLessThanOrEqual(0);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});
