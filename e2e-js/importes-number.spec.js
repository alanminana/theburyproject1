// @ts-check
/**
 * I-13 — importes tecleados en <input type="number"> con la regla de montos de input-rules.js.
 *
 * El navegador entrega un número y no lo tecleado: "9.500" se guardaba como 9,50 y "1.500.000" como 1,50, sin aviso.
 * Lo inequívoco se convierte; lo ambiguo o incompleto queda a la vista, se avisa y no se envía. El mismo criterio en los
 * campos de texto está en e2e/input-rules-monto.spec.js y en el servidor en DecimalParsingHelper.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js importes-number
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const REGLAS = fs.readFileSync(process.env.INPUT_RULES || path.join(__dirname, '..', 'wwwroot/js/input-rules.js'), 'utf8');
const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"><style>.hidden{display:none}</style></head><body>
<form id="f" method="post" action="/guardar" novalidate>
  <div class="relative"><span>$</span><input id="monto" name="Monto" type="number" step="0.01" min="0" value="" aria-describedby="ayuda"></div>
  <p id="ayuda">Ayuda</p>
  <input id="saldo" name="Imputaciones[0].Monto" type="number" step="0.01" max="5000">
  <input id="usd" name="Costo" type="number" step="0.00000001">
  <input type="number" step="0.01" data-cotizacion-desc-importe-index="0">
  <input id="cantidad" name="Cantidad" type="number" step="0.001">
  <input id="libre" data-rule="monto-libre" name="Limite" type="number" step="0.01">
  <button type="button" id="solapa" aria-controls="panel">Precios</button>
  <div id="panel" class="hidden"><input id="oculto" name="PrecioVenta" type="number" step="0.01"></div>
  <button id="enviar">Guardar</button>
</form>
<input id="planilla">
<button id="agregar" type="button" data-exige-montos="#monto">Agregar</button>
<script>window.cambios = []; window.agregados = [];
document.getElementById('monto').addEventListener('change', function (e) { cambios.push(e.target.value); });
document.getElementById('solapa').addEventListener('click', function () { document.getElementById('panel').classList.toggle('hidden'); });
document.getElementById('agregar').addEventListener('click', function () { agregados.push(document.getElementById('monto').value); });</script>
<script src="/input-rules.js"></script></body></html>`;

const LINEA = '[data-cotizacion-desc-importe-index]'; // sin name ni id, como en el Cotizador

test.use({ locale: 'es-AR' });

async function abrir(page) {
    const envios = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const req = route.request();
        if (req.method() === 'POST') {
            envios.push(Object.fromEntries(new URLSearchParams(req.postData() || '')));
            return route.fulfill({ status: 204 });
        }
        return new URL(req.url()).pathname === '/input-rules.js'
            ? route.fulfill({ contentType: 'text/javascript', body: REGLAS })
            : route.fulfill({ contentType: 'text/html', body: PAGINA });
    });
    await page.goto(`${ORIGIN}/`);
    return envios;
}

const teclear = async (page, id, texto) => {
    await page.click(id);
    await page.keyboard.type(texto);
};
const enviar = (page) => page.click('#enviar');
const aviso = (page) => page.getByRole('alert');

for (const [texto, importe] of [
    ['9500', 9500], ['9500,50', 9500.5], ['9500.50', 9500.5], ['9.500,50', 9500.5], ['9,500.50', 9500.5],
    ['1.500.000', 1500000], ['1,500,000', 1500000], ['1.500.000,75', 1500000.75], ['0.500', 0.5], ['9,50', 9.5],
]) {
    test(`"${texto}" se envía como ${importe}`, async ({ page }) => {
        const envios = await abrir(page);
        await teclear(page, '#monto', texto);
        await enviar(page);
        await expect.poll(() => envios.length).toBe(1);
        expect(Number(envios[0].Monto)).toBe(importe);
        await expect(aviso(page)).toHaveCount(0);
    });
}

for (const [texto, mensaje] of [
    ['9.500', 'escribí 9500 si son miles, o 9,50 si son decimales'], ['9,500', 'escribí 9500 si son miles, o 9,50 si son decimales'],
    ['12.345', 'escribí 12345 si son miles'], ['1.500.0', 'no se entiende como importe'], ['1.500.00', 'no se entiende como importe'],
    ['1500.000', 'no se entiende como importe'], ['1.500.0000', 'no se entiende como importe'],
]) {
    test(`"${texto}" no se envía: avisa y deja corregir`, async ({ page }) => {
        const envios = await abrir(page);
        await teclear(page, '#monto', texto);
        await enviar(page);
        await expect(aviso(page)).toContainText(mensaje);
        await expect(page.locator('#monto')).toBeFocused();
        await expect(page.locator('#monto')).toHaveAttribute('aria-invalid', 'true');
        await expect(page.locator('#monto')).toHaveAttribute('aria-describedby', /^ayuda monto-aviso-\d+$/);

        await page.locator('#monto').press('ControlOrMeta+a');
        await page.keyboard.type('9500');
        await expect(aviso(page)).toHaveCount(0);
        await expect(page.locator('#monto')).toHaveAttribute('aria-describedby', 'ayuda');
        await enviar(page);
        await expect.poll(() => envios.length).toBe(1);
        expect(envios[0].Monto).toBe('9500');
    });
}

test('el aviso aparece al salir del campo, no mientras se escribe', async ({ page }) => {
    await abrir(page);
    await teclear(page, '#monto', '9.500');
    await expect(aviso(page)).toHaveCount(0);
    await page.keyboard.press('Tab');
    await expect(aviso(page)).toContainText('"9.500" es ambiguo');
});

test('Enter dentro del campo tampoco envía un importe ambiguo', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#monto', '9.500');
    await page.keyboard.press('Enter');
    await expect(aviso(page)).toBeVisible();
    expect(envios).toHaveLength(0);
});

test('un botón que lee el valor por JS no corre con un importe ambiguo', async ({ page }) => {
    await abrir(page);
    await teclear(page, '#monto', '9.500');
    await page.click('#agregar');
    await expect(aviso(page)).toBeVisible();
    expect(await page.evaluate('agregados')).toEqual([]);
    await teclear(page, '#monto', ',50');
    await page.click('#agregar');
    expect((await page.evaluate('agregados')).map(Number)).toEqual([9500.5]);
});

test('editar lo tecleado vuelve a evaluar el importe', async ({ page }) => {
    const envios = await abrir(page);
    // Borrar un dígito de "9.500" deja 9,50; "1.500." ya muestra 1500 y desde ahí vale lo que se ve.
    await teclear(page, '#monto', '9,500');
    await page.keyboard.press('Backspace');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
    expect(Number(envios[0].Monto)).toBe(9.5);

    await page.locator('#monto').press('ControlOrMeta+a');
    await page.keyboard.type('1.500.');
    await page.keyboard.press('Backspace');
    await page.keyboard.type('7');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(2);
    expect(envios[1].Monto).toBe('1507');
});

test('la coma agregada en el medio de "9500" también es ambigua', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#monto', '9500');
    for (let i = 0; i < 3; i++) await page.keyboard.press('ArrowLeft');
    await page.keyboard.type(',');
    await enviar(page);
    await expect(aviso(page)).toBeVisible();
    expect(envios).toHaveLength(0);
});

test('reemplazar "0.00" por otro importe no arrastra los separadores anteriores', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#monto', '0.00');
    await page.locator('#monto').press('ControlOrMeta+a');
    await page.keyboard.type('0,50');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
    expect(Number(envios[0].Monto)).toBe(0.5);
});

test('lo tecleado después de un "0.01" no se lee como miles', async ({ page }) => {
    // Un clic en las flechas del campo deja 0,01; "1.500" escrito a continuación llegó a leerse como 11500.
    const envios = await abrir(page);
    await teclear(page, '#monto', '0.011.500');
    await page.click('#enviar');
    await expect(page.locator('[role=alert]')).toContainText('Escribí el importe sin separador de miles');
    expect(envios).toEqual([]);
});

test('pegar desde una planilla conserva el importe', async ({ page }) => {
    await abrir(page);
    const pegar = async (texto) => {
        await page.fill('#planilla', texto);
        await page.locator('#planilla').press('ControlOrMeta+a');
        await page.keyboard.press('ControlOrMeta+c');
        await page.locator('#monto').press('ControlOrMeta+a');
        await page.keyboard.press('ControlOrMeta+v');
        return page.inputValue('#monto');
    };
    expect(Number(await pegar('$\u00a09.500,50'))).toBe(9500.5);
    expect(Number(await pegar('1.500.000'))).toBe(1500000);
    await pegar('9.500');
    await page.click('#enviar');
    await expect(aviso(page)).toContainText('"9.500" es ambiguo');
});

// Chromium toma los separadores del idioma del navegador, no del "locale" de Playwright, y en inglés descarta la coma: se
// abre uno por idioma para no depender del equipo donde corre la prueba.
for (const idioma of ['es-AR', 'en-US']) {
    test.describe(`navegador en ${idioma}`, () => {
        let navegador, page, envios;
        test.beforeEach(async ({ playwright, browserName }) => {
            navegador = await playwright[browserName].launch(browserName === 'chromium'
                ? { args: [`--lang=${idioma}`], env: { ...process.env, LANGUAGE: idioma } } : {});
            page = await navegador.newPage({ locale: idioma });
            envios = await abrir(page);
        });
        test.afterEach(() => navegador.close());

        for (const [texto, importe] of [
            ['9500,50', 9500.5], ['9,5', 9.5], [',5', 0.5], ['9.500,50', 9500.5], ['9,500.50', 9500.5], ['1,500,000', 1500000],
        ]) {
            test(`"${texto}" se envía como ${importe}`, async () => {
                await teclear(page, '#monto', texto);
                await enviar(page);
                await expect.poll(() => envios.length).toBe(1);
                expect(Number(envios[0].Monto)).toBe(importe);
            });
        }

        test('"9,500" no se envía y el aviso repite lo tecleado', async () => {
            await teclear(page, '#monto', '9,500');
            await enviar(page);
            await expect(aviso(page)).toContainText('"9,500" es ambiguo');
            expect(envios).toHaveLength(0);
        });

        // Se borra y se teclea de a una tecla: {Todo} selecciona lo escrito y {ArrowLeft} mueve el cursor.
        const escribir = async (id, texto) => {
            await page.fill(id, '');
            await page.click(id);
            for (const tecla of texto.match(/\{\w+\}|./g)) {
                if (tecla.length === 1) await page.keyboard.type(tecla);
                else await page.keyboard.press(tecla === '{Todo}' ? 'ControlOrMeta+a' : tecla.slice(1, -1));
            }
        };

        test('un importe negativo conserva la coma y el signo', async () => {
            for (const [texto, importe] of [
                ['-3,5', -3.5], ['-3.5', -3.5], ['-0,25', -0.25], ['-,5', -0.5], ['-9500,50', -9500.5], ['-9.500,50', -9500.5], ['-1.500.000', -1500000],
                ['-12{ArrowLeft},', -1.2], ['77{Todo}-3,5', -3.5], ['-9,5{Backspace}7', -9.7],
            ]) {
                envios.length = 0;
                await escribir('#libre', texto);
                await enviar(page);
                await expect.poll(() => envios.length, texto).toBe(1);
                expect(Number(envios[0].Limite), texto).toBe(importe);
                await expect(aviso(page)).toHaveCount(0);
            }
            envios.length = 0;
            await escribir('#libre', '-9,500');
            await enviar(page);
            await expect(aviso(page)).toContainText('"-9,500" es ambiguo: escribí -9500 si son miles, o -9,50 si son decimales.');
            expect(envios).toHaveLength(0);

            for (const [texto, importe] of [['-3,5', -3.5], ['-9.500,50', -9500.5]]) {
                await page.fill('#planilla', texto);
                await page.locator('#planilla').press('ControlOrMeta+a');
                await page.keyboard.press('ControlOrMeta+c');
                await page.fill('#libre', '');
                await page.click('#libre');
                await page.keyboard.press('ControlOrMeta+v');
                expect(Number(await page.inputValue('#libre')), `pegar ${texto}`).toBe(importe);
            }
        });

        test('la coma entra donde está el cursor y sobre lo seleccionado', async () => {
            for (const [texto, importe] of [['12{ArrowLeft},', 1.2], ['77{Todo},5', 0.5], ['77{Todo}3,5', 3.5], ['3,5', 3.5]]) {
                envios.length = 0;
                await escribir('#monto', texto);
                await enviar(page);
                await expect.poll(() => envios.length, texto).toBe(1);
                expect(Number(envios[0].Monto), texto).toBe(importe);
            }
        });
    });
}

test('las pantallas que escuchan "change" reciben el importe convertido', async ({ page }) => {
    await abrir(page);
    await teclear(page, '#monto', '9.500,5');
    await page.keyboard.press('Tab');
    expect((await page.evaluate('cambios')).map(Number)).toEqual([9500.5]);
});

test('un valor puesto por la pantalla no se marca ni frena el envío', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#monto', '9.500');
    await page.locator('#monto').evaluate((el) => { el.value = '10000'; el.dispatchEvent(new Event('input')); });
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].Monto).toBe('10000');
});

test('un campo oculto no deja el formulario trabado sin explicación', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#monto', '9.500');
    await page.locator('#monto').evaluate((el) => el.parentElement.classList.add('hidden'));
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
});

test('un importe ambiguo que quedó en otra pestaña del formulario se trae a la vista', async ({ page }) => {
    const envios = await abrir(page);
    await page.click('#solapa');
    await teclear(page, '#oculto', '250.000');
    await page.click('#solapa');
    await expect(page.locator('#oculto')).toBeHidden();
    // Como en el alta de producto: el navegador corta antes del submit por otro campo oculto y no explica nada.
    await page.evaluate(() => {
        document.getElementById('f').noValidate = false;
        document.getElementById('panel').insertAdjacentHTML('beforeend', '<input type="number" min="0" value="-1">');
    });
    await enviar(page);
    await expect(page.locator('#oculto')).toBeFocused();
    await expect(aviso(page)).toContainText('"250.000" es ambiguo');
    expect(envios).toHaveLength(0);
});

test('"monto-libre" interpreta los separadores sin tope ni cambio de signo', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#libre', '500.000');
    await enviar(page);
    await expect(aviso(page)).toContainText('escribí 500000 si son miles');
    await page.locator('#libre').press('ControlOrMeta+a');
    await page.keyboard.type('50.000.000');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0].Limite).toBe('50000000');

    await page.locator('#libre').press('ControlOrMeta+a');
    await page.keyboard.type('-9.500');
    await enviar(page);
    await expect(aviso(page)).toContainText('escribí -9500 si son miles, o -9,50 si son decimales');
    await page.locator('#libre').press('ControlOrMeta+a');
    await page.keyboard.type('-9500');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(2);
    expect(envios[1].Limite).toBe('-9500');
});

test('topes, decimales y campos alcanzados', async ({ page }) => {
    const envios = await abrir(page);
    await teclear(page, '#saldo', '99999999');
    await expect(page.locator('#saldo')).toHaveValue('9999999');
    await expect(page.locator('#saldo')).toHaveAttribute('max', '5000');
    // Pasar el tope de la regla no vuelve atrás en silencio (Clientes B-19): se avisa junto al campo.
    await expect(aviso(page)).toHaveText('El importe máximo es $ 20.000.000.');
    // Dólares con ocho decimales: se admiten; sólo "d.ddd" exacto necesita aclararse.
    await teclear(page, '#usd', '1.1255');
    await teclear(page, '#cantidad', '1.500');
    await teclear(page, LINEA, '1.500');
    await enviar(page);
    await expect(page.locator(LINEA)).toBeFocused();
    await expect(aviso(page)).toHaveCount(2);
    await page.locator(LINEA).fill('1500');
    await page.locator('#usd').fill('');
    await teclear(page, '#usd', '1.125');
    await enviar(page);
    await expect(aviso(page).filter({ hasText: 'ambiguo' })).toContainText('escribí 1125 si son miles, o 1,1250 si son decimales');
    expect(envios).toHaveLength(0);
    await page.keyboard.type('0');
    await enviar(page);
    await expect.poll(() => envios.length).toBe(1);
    expect(Number(envios[0].Costo)).toBe(1.125);
});
