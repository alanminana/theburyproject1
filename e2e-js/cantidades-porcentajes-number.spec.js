// @ts-check
/**
 * Cantidades, porcentajes y enteros tecleados en <input type="number"> (input-rules.js).
 *
 * Con el navegador en inglés, Chromium y WebKit descartan la coma sin avisar: "9,5" se guardaba como 95 y "-3,5" como
 * -35. Tiene que valer lo mismo que en español: 9.5 en un decimal y, en un entero, 9.5 para que se rechace (nunca 95
 * ni 9). No lleva el aviso de ambigüedad de los importes (importes-number.spec.js), salvo el ajuste de stock: ahí el
 * servidor rechaza "1,500" y la pantalla tiene que decir lo mismo en los tres motores.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js cantidades-porcentajes-number
 *            (--browser=firefox | --browser=webkit para los otros motores)
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');
const { proxy } = require('../playwright.sin-internet.js');

const ORIGIN = 'http://harness.test';
const leerJs = (nombre) => fs.readFileSync(path.join(__dirname, '..', 'wwwroot/js', nombre), 'utf8');

// El campo tal como lo escribe cada pantalla: si una pierde su regla, la prueba lo nota.
const leerCampo = (vista, marca) => {
    const campo = (fs.readFileSync(path.join(__dirname, '..', 'Views', vista), 'utf8').match(/<input[^>]*>/g) || []).find((c) => c.includes(marca));
    if (!campo) throw new Error(`No se encontró ${marca} en ${vista}`);
    return campo.replace('asp-for="Cantidad"', 'name="Cantidad"');
};
// La ficha de inventario tenía un tercero en línea; desde el rediseño de Inventario (2026-12-27, S-04) usa el diálogo.
const AJUSTES_DE_STOCK = /** @type {[string, string][]} */ ([
    ['MovimientoStock/Create_tw.cshtml', 'asp-for="Cantidad"'],
    ['MovimientoStock/_AjusteStockModal.cshtml', 'id="ajuste-stock-cantidad"'],
]);

const CAMPOS = `
<form id="f" method="post" action="/guardar" novalidate>
  <input id="porcentaje" name="AjustePorcentaje" type="number" step="0.0001" min="-100" max="999.9999" value="0">
  <input id="cantidad" name="Cantidad" type="number" step="0.01" min="0">
  <input id="tasa" name="TasaMoraBase" type="number" step="any">
  <input id="cuotas" name="CantidadCuotas" type="number" min="1">
  <span id="dinamico"></span>
  <button id="enviar">Guardar</button>
</form>
<input id="planilla">
<script>window.eventos = [];
document.addEventListener('input', function (e) { if (e.target.id === 'cantidad') eventos.push(e.target.value); });
document.getElementById('dinamico').innerHTML = '<input type="number" min="0" max="100" step="0.01" data-cotizacion-desc-pct-index="0">';</script>`;

/** @param {import('playwright/test').Page} page */
async function abrir(page, cuerpo = CAMPOS, scripts = ['input-rules.js'], api = {}) {
    const envios = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const req = route.request();
        const { pathname } = new URL(req.url());
        if (req.method() === 'POST' && pathname === '/guardar') {
            envios.push(Object.fromEntries(new URLSearchParams(req.postData() || '')));
            return route.fulfill({ status: 204 });
        }
        if (pathname.startsWith('/js/')) return route.fulfill({ contentType: 'text/javascript', body: leerJs(pathname.slice(4)) });
        if (pathname !== '/') return route.fulfill({ json: api[pathname] ?? [] });
        return route.fulfill({
            contentType: 'text/html; charset=utf-8',
            body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"><style>.hidden{display:none}</style></head><body>${cuerpo}${scripts.map((s) => `<script src="/js/${s}"></script>`).join('')}</body></html>`,
        });
    });
    await page.goto(`${ORIGIN}/`);
    return envios;
}

const teclear = async (page, id, texto) => {
    await page.click(id);
    await page.keyboard.press('ControlOrMeta+a');
    for (const tecla of texto.match(/\{\w+\}|./g) || []) {
        if (tecla === '{Todo}') await page.keyboard.press('ControlOrMeta+a');
        else if (tecla.length > 1) await page.keyboard.press(tecla.slice(1, -1));
        else await page.keyboard.type(tecla);
    }
};
const valor = async (page, id) => Number(await page.inputValue(id));

// Chromium toma los separadores del idioma del navegador, no del "locale" de Playwright: se abre uno por idioma.
for (const idioma of ['es-AR', 'en-US']) {
    test.describe(`navegador en ${idioma}`, () => {
        /** @type {import('playwright/test').Browser} */ let navegador;
        /** @type {import('playwright/test').Page} */ let page;
        test.beforeEach(async ({ playwright, browserName }) => {
            navegador = await playwright[browserName].launch(browserName === 'chromium'
                ? { proxy, args: [`--lang=${idioma}`], env: { ...process.env, LANGUAGE: idioma } } : { proxy });
            page = await navegador.newPage({ locale: idioma });
        });
        test.afterEach(() => navegador.close());

        test('porcentajes y cantidades se envían como se teclearon', async () => {
            const envios = await abrir(page);
            for (const [texto, esperado] of /** @type {[string, number][]} */ ([
                ['9,5', 9.5], ['0,25', 0.25], ['1,500', 1.5], ['-3,5', -3.5], [',5', 0.5], ['-,5', -0.5], ['12,0625', 12.0625], ['9.5', 9.5], ['95', 95],
            ])) {
                for (const [id, nombre] of [['#porcentaje', 'AjustePorcentaje'], ['#tasa', 'TasaMoraBase']]) {
                    await teclear(page, id, texto);
                    envios.length = 0;
                    await page.click('#enviar');
                    await expect.poll(() => envios.length).toBe(1);
                    expect(Number(envios[0][nombre]), `${nombre} "${texto}"`).toBe(esperado);
                }
            }
            await expect(page.getByRole('alert')).toHaveCount(0);
        });

        test('en un entero "9,5" queda en 9.5 y no se envía: ni 95 ni 9', async () => {
            const envios = await abrir(page);
            await teclear(page, '#cuotas', '9,5');
            expect(await valor(page, '#cuotas')).toBe(9.5);
            expect(await page.locator('#cuotas').evaluate((/** @type {HTMLInputElement} */ e) => e.validity.stepMismatch)).toBe(true);
            // Con novalidate (o jQuery Validate) llega 9.5 y lo rechaza el servidor; sin eso lo frena el navegador.
            await page.click('#enviar');
            await expect.poll(() => envios.length).toBe(1);
            expect(envios[0].CantidadCuotas).toBe('9.5');
            await page.locator('#f').evaluate((/** @type {HTMLFormElement} */ f) => { f.noValidate = false; });
            await page.click('#enviar');
            await teclear(page, '#cuotas', '12');
            await page.click('#enviar');
            await expect.poll(() => envios.length).toBe(2);
            expect(envios[1].CantidadCuotas).toBe('12');
        });

        test('borrar, corregir en el medio, reemplazar y salir con la coma colgada', async ({ browserName }) => {
            await abrir(page);
            for (const [texto, esperado] of /** @type {[string, number][]} */ ([
                ['9,{Backspace}5', 95], ['9,5{Backspace}7', 9.7], ['9,5{Backspace}{Backspace}4', 94], ['95{ArrowLeft},', 9.5], ['-12{ArrowLeft},', -1.2],
                ['77{Todo}9,5', 9.5], ['77{Todo},5', 0.5], ['9,', 9], ['9,{Tab}', 9],
                // Dos comas: Chromium y WebKit ignoran la segunda; Firefox lo deja sin valor, marcado como inválido.
                ['9,,5', browserName === 'firefox' ? 0 : 9.5], ['9,5,5', browserName === 'firefox' ? 0 : 9.55],
            ])) {
                await page.fill('#tasa', '');
                await teclear(page, '#tasa', texto);
                await expect.poll(() => valor(page, '#tasa'), texto).toBe(esperado);
            }
            // La coma pendiente no se escribe en otro campo.
            await page.fill('#cantidad', '');
            await teclear(page, '#tasa', '9,');
            await page.click('#cantidad');
            await page.keyboard.type('25');
            expect([await valor(page, '#tasa'), await valor(page, '#cantidad')]).toEqual([9, 25]);
        });

        test('pegar "9,5" desde una planilla', async () => {
            await abrir(page);
            for (const [texto, esperado] of /** @type {[string, number][]} */ ([['9,5', 9.5], ['-3,5 ', -3.5], ['1,500', 1.5], ['9.5', 9.5], ['95', 95]])) {
                await page.fill('#planilla', texto);
                await page.locator('#planilla').press('ControlOrMeta+a');
                await page.keyboard.press('ControlOrMeta+c');
                await page.fill('#tasa', '77');
                await page.locator('#tasa').press('ControlOrMeta+a');
                await page.keyboard.press('ControlOrMeta+v');
                expect(await valor(page, '#tasa'), texto).toBe(esperado);
            }
        });

        // B7 R4: pegar o arrastrar «1.500,50» dejaba 1.5005 en Chromium y en WebKit en inglés, vacío en Firefox y 1500.5 en
        // WebKit en español. Vale 1500.5 en todos (mismo contrato que el servidor: con los dos separadores, el último es el
        // decimal) y un formato que no se entiende se rechaza a la vista, sin tocar lo que había.
        // WebKit usa el portapapeles del sistema, compartido con otros procesos: se confirma que quedó el texto antes de pegarlo.
        const copiar = async (texto) => {
            await expect.poll(async () => {
                await page.fill('#planilla', texto);
                await page.locator('#planilla').press('ControlOrMeta+a');
                await page.keyboard.press('ControlOrMeta+c');
                await page.fill('#planilla', '');
                await page.locator('#planilla').press('ControlOrMeta+v');
                return page.inputValue('#planilla');
            }, `copiar "${texto}"`).toBe(texto);
        };
        const pegar = async (id, texto, previo = '') => {
            await copiar(texto);
            await page.fill(id, previo);
            await page.locator(id).press('ControlOrMeta+a');
            await page.keyboard.press('ControlOrMeta+v');
        };

        test('pegar "1.500,50" en una cantidad vale 1500,50 en todos los motores; un formato inválido se rechaza', async () => {
            const envios = await abrir(page);
            for (const [texto, esperado] of /** @type {[string, number][]} */ ([
                ['1.500,50', 1500.5], [' 1.500,50 ', 1500.5], ['1,500.50', 1500.5], ['1.500.000', 1500000], ['1.500.000,25', 1500000.25],
                ['1.500,125', 1500.125], ['-1.500,5', -1500.5],
            ])) {
                await pegar('#cantidad', texto);
                expect(await valor(page, '#cantidad'), texto).toBe(esperado);
            }
            await expect(page.getByRole('alert')).toHaveCount(0);
            // Se envía lo pegado, con su precisión: el paso del campo (0,01) lo valida el navegador o el servidor.
            await pegar('#cantidad', '1.500,50');
            envios.length = 0;
            await page.click('#enviar');
            await expect.poll(() => envios.length).toBe(1);
            expect(Number(envios[0].Cantidad)).toBe(1500.5);
            // En un entero queda 1500.5 y se rechaza por el paso: nunca 1.5005 ni 150050.
            await pegar('#cuotas', '1.500,50');
            expect(await valor(page, '#cuotas')).toBe(1500.5);
            expect(await page.locator('#cuotas').evaluate((/** @type {HTMLInputElement} */ e) => e.validity.stepMismatch)).toBe(true);

            for (const texto of ['1.50.0,5', '1,5,0', '15.00,50', '1.500,50 kg']) {
                await pegar('#cantidad', texto, '7');
                expect(await valor(page, '#cantidad'), texto).toBe(7);
                await expect(page.getByRole('alert'), texto).toHaveText(`"${texto}" no se entiende como cantidad. Escribí la cantidad sin separador de miles, por ejemplo 1500 o 1500,50.`);
                await expect(page.locator('#cantidad')).toHaveAttribute('aria-invalid', 'true');
            }
            await teclear(page, '#cantidad', '12');
            await expect(page.getByRole('alert')).toHaveCount(0);
            await expect(page.locator('#cantidad')).not.toHaveAttribute('aria-invalid', 'true');
            expect(await valor(page, '#cantidad')).toBe(12);
        });

        test('arrastrar "1.500,50" a una cantidad vale lo mismo que pegarlo', async () => {
            await abrir(page, `${CAMPOS}<p id="fuente" draggable="true">1.500,50</p><p id="fuente-mala" draggable="true">1.50.0,5</p>
<p id="fuente-decimal" draggable="true">9,5</p><p id="fuente-coma" draggable="true">,</p><p id="fuente-menos-coma" draggable="true">-,</p>
<script>document.querySelectorAll('[draggable]').forEach(function (p) { p.addEventListener('dragstart', function (e) { e.dataTransfer.setData('text/plain', p.textContent); }); });</script>`);
            await page.fill('#cantidad', '');
            await page.dragAndDrop('#fuente', '#cantidad');
            await expect.poll(() => valor(page, '#cantidad')).toBe(1500.5);
            await page.fill('#cantidad', '7');
            await page.dragAndDrop('#fuente-mala', '#cantidad');
            await expect(page.getByRole('alert')).toHaveText('"1.50.0,5" no se entiende como cantidad. Escribí la cantidad sin separador de miles, por ejemplo 1500 o 1500,50.');
            expect(await valor(page, '#cantidad')).toBe(7);
            // Una coma sola, sin dígitos, no borra lo que había (revisión de Codex).
            for (const [fuente, texto] of [['#fuente-coma', ','], ['#fuente-menos-coma', '-,']]) {
                await page.fill('#cantidad', '7');
                await page.dragAndDrop(fuente, '#cantidad');
                await expect(page.getByRole('alert'), texto).toHaveText(`"${texto}" no se entiende como cantidad. Escribí la cantidad sin separador de miles, por ejemplo 1500 o 1500,50.`);
                expect(await valor(page, '#cantidad'), texto).toBe(7);
            }
            await page.fill('#cantidad', '');
            await page.dragAndDrop('#fuente-decimal', '#cantidad');
            await expect.poll(() => valor(page, '#cantidad')).toBe(9.5);
            await expect(page.getByRole('alert')).toHaveCount(0);
        });

        test('la pantalla recibe los "input" con el valor bueno, también en campos creados por JS', async () => {
            await abrir(page);
            await teclear(page, '#cantidad', '9,5');
            const eventos = (await page.evaluate('eventos')).map(Number);
            expect(eventos.at(-1)).toBe(9.5);
            expect(eventos).not.toContain(95);
            await teclear(page, '[data-cotizacion-desc-pct-index]', '9,5');
            expect(await valor(page, '[data-cotizacion-desc-pct-index]')).toBe(9.5);
        });

        test('ajuste de stock: una cantidad ambigua no se envía y el resto vale lo tecleado', async () => {
            for (const [vista, marca] of AJUSTES_DE_STOCK) {
                await page.unrouteAll();
                const envios = await abrir(page, `<form method="post" action="/guardar">${leerCampo(vista, marca)}<button id="enviar">Guardar</button></form>`);
                for (const [texto, aviso] of [
                    ['1,500', '"1,500" es ambiguo: escribí 1500 si son miles, o 1,50 si son decimales.'],
                    ['1.500', '"1.500" es ambiguo: escribí 1500 si son miles, o 1,50 si son decimales.'],
                    ['1.500.00', '"1.500.00" no se entiende como cantidad. Escribí la cantidad sin separador de miles'],
                ]) {
                    await teclear(page, '[name=Cantidad]', texto);
                    await page.click('#enviar');
                    await expect(page.getByRole('alert'), `${vista} ${texto}`).toContainText(aviso);
                    expect(envios, `${vista} ${texto}`).toHaveLength(0);
                }
                for (const [texto, esperado] of /** @type {[string, number][]} */ ([
                    ['9,5', 9.5], ['0,25', 0.25], ['1,50', 1.5], ['1500', 1500], ['1.500,50', 1500.5], ['1.500.000', 1500000], ['0,250', 0.25],
                ])) {
                    envios.length = 0;
                    await teclear(page, '[name=Cantidad]', texto);
                    await page.click('#enviar');
                    await expect.poll(() => envios.length, `${vista} ${texto}`).toBe(1);
                    expect(Number(envios[0].Cantidad), `${vista} ${texto}`).toBe(esperado);
                }
            }
        });

        test('Venta: «Agregar producto» rechaza 9,5 unidades y agrega la cantidad corregida', async () => {
            const producto = { id: 3, codigo: 'P3', nombre: 'Motor', precioVenta: 2000, stockActual: 100, unidadesEnStock: 0, stockSinIdentificar: 100, requiereNumeroSerie: false };
            await abrir(page, `
<input id="input-buscar-producto"><div id="dropdown-productos" class="hidden"></div>
<div id="panel-agregar-producto" class="hidden"><input id="txt-producto-seleccionado"><input type="hidden" id="hdn-producto-id"><input type="hidden" id="hdn-producto-codigo"><input type="hidden" id="hdn-producto-precio"><input type="hidden" id="hdn-producto-stock">
<label for="txt-cantidad">Cantidad</label><input id="txt-cantidad" type="number" min="1" value="1"><p id="stock-error" role="alert" class="hidden"></p><button type="button" id="btn-agregar-producto">Agregar</button></div>
<table><tbody id="tbody-detalles"></tbody></table><div id="detalles-hidden-inputs"></div>`, ['shared-ui.js', 'input-rules.js', 'venta-create.js'], { '/api/ventas/BuscarProductos': [producto] });
            await page.fill('#input-buscar-producto', 'Motor');
            await page.locator('#dropdown-productos [data-id]').click();
            await teclear(page, '#txt-cantidad', '9,5');
            await page.click('#btn-agregar-producto');
            await expect(page.getByRole('alert')).toHaveText('Ingresá una cantidad entera mayor que cero.');
            await expect(page.locator('#txt-cantidad')).toBeFocused();
            await expect(page.locator('[data-quantity-input]')).toHaveCount(0);

            await teclear(page, '#txt-cantidad', '12');
            await expect(page.locator('#stock-error')).toBeHidden();
            await page.click('#btn-agregar-producto');
            await expect(page.locator('[data-quantity-input]')).toHaveValue('12');
        });
    });
}
