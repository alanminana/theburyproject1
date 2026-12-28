// @ts-check
/**
 * Teléfono del cliente con el código de área en su propio campo: filtro de tipeo (input-rules.js, data-rule="codigo-area" y
 * "telefono-cliente") y validación en el navegador (telefono-cliente.js con jQuery Validate, como el formulario del cliente, y
 * sin jQuery Validate, como el modal «Completar datos»). El servidor no suma estas reglas: un dato viejo que no se tocó no frena.
 *
 * Los scripts se cargan en el orden de la página real (antes de que termine de cargar), así unobtrusive lee las reglas propias.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js telefono-cliente
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const PARCIAL = fs.readFileSync(path.join(RAIZ, 'Views/Shared/_ValidationScriptsPartial.cshtml'), 'utf8');
const VALIDACION = [...PARCIAL.matchAll(/src="~\/([^"]+)"/g)].map((m) => m[1]);
const SCRIPTS = ['lib/jquery/dist/jquery.min.js', 'js/input-rules.js', ...VALIDACION, 'js/telefono-cliente.js'];

const MENSAJES = {
    areaCaracteres: 'El código de área va solo con números.',
    areaLargo: 'El código de área va con 2 a 4 números (000 si todavía no se sabe).',
    numeroCaracteres: 'El teléfono va solo con números, sin letras ni signos.',
    numero000: 'El 000 va en el código de área, no en el teléfono.',
    numeroLargo: 'El teléfono va con 6 a 10 números, sin el código de área.',
};

/** Como lo arma _ClienteFormCampos.cshtml (asp-for agrega data-val por el StringLength). */
function pagina({ area = '', numero = '', areaAlt = '', numeroAlt = '' } = {}) {
    const campo = (id, regla, val, tipo, valor) =>
        `<input id="${id}" name="${id}" data-rule="${regla}" data-val="true" ${val}="" type="${tipo}" value="${valor}">`;
    return `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>
<form id="f" method="post" action="/guardar">
  <span id="tel-titulo">Teléfono</span>
  <div role="group" aria-labelledby="tel-titulo">
    ${campo('CodigoArea', 'codigo-area', 'data-val-codigoarea', 'text', area)}
    ${campo('Telefono', 'telefono-cliente', 'data-val-telefonocliente', 'tel', numero)}
  </div>
  <p data-area-pendiente="CodigoArea"${area.trim() === '000' ? '' : ' hidden'}>Código de área pendiente de corregir</p>
  <span data-valmsg-for="CodigoArea" data-valmsg-replace="true"></span>
  <span data-valmsg-for="Telefono" data-valmsg-replace="true"></span>
  ${campo('CodigoAreaAlternativo', 'codigo-area', 'data-val-codigoarea', 'text', areaAlt)}
  ${campo('TelefonoAlternativo', 'telefono-cliente', 'data-val-telefonocliente', 'tel', numeroAlt)}
  <span data-valmsg-for="CodigoAreaAlternativo" data-valmsg-replace="true"></span>
  <span data-valmsg-for="TelefonoAlternativo" data-valmsg-replace="true"></span>
  <button id="enviar">Guardar</button>
</form>
${SCRIPTS.map((s) => `<script src="/${s}"></script>`).join('\n')}
</body></html>`;
}

async function abrir(page, valores) {
    const envios = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const req = route.request();
        const ruta = new URL(req.url()).pathname;
        if (req.method() === 'POST') {
            envios.push(Object.fromEntries(new URLSearchParams(req.postData() || '')));
            return route.fulfill({ status: 204 });
        }
        if (SCRIPTS.includes(ruta.slice(1))) {
            return route.fulfill({ contentType: 'text/javascript', body: fs.readFileSync(path.join(RAIZ, 'wwwroot', ruta.slice(1)), 'utf8') });
        }
        return route.fulfill({ contentType: 'text/html', body: pagina(valores) });
    });
    await page.goto(`${ORIGIN}/`);
    return envios;
}

const mensaje = (page, campo) => page.locator(`[data-valmsg-for="${campo}"]`);

/** Escribe, sale del campo y devuelve el mensaje que quedó (vacío si está bien). */
async function probar(page, campo, valor) {
    const input = page.locator(`#${campo}`);
    await input.fill(valor);
    await input.blur();
    return (await mensaje(page, campo).textContent())?.trim() ?? '';
}

test('al tipear o pegar se quitan solo los espacios y los guiones, sin cortar ni completar nada', async ({ page }) => {
    await abrir(page);
    const numero = page.locator('#Telefono');
    const area = page.locator('#CodigoArea');

    await numero.click();
    await page.keyboard.type('555-123');
    await expect(numero).toHaveValue('555123');
    await numero.fill('');
    await page.keyboard.insertText('15 5551 2345');
    await expect(numero).toHaveValue('1555512345');
    // Una letra no se borra en silencio: la avisa la validación.
    await numero.fill('ABC123456');
    await expect(numero).toHaveValue('ABC123456');
    // Lo largo tampoco se corta (sin maxlength, el navegador lo recortaría al pegar).
    await numero.fill('123456789012345');
    await expect(numero).toHaveValue('123456789012345');
    await expect(numero).not.toHaveAttribute('maxlength');

    await area.click();
    await page.keyboard.insertText('0 221');
    await expect(area).toHaveValue('0221');
    await area.fill('000');
    await expect(area).toHaveValue('000');
    await expect(area).toHaveAttribute('inputmode', 'numeric');
    await expect(area).not.toHaveAttribute('maxlength');
});

test('el número va con 6 a 10 números, sin el área y sin letras', async ({ page }) => {
    await abrir(page);
    for (const valido of ['555123', '5551237', '55512378', '555123789', '1555512345']) {
        expect(await probar(page, 'Telefono', valido), valido).toBe('');
    }
    expect(await probar(page, 'Telefono', '12345')).toBe(MENSAJES.numeroLargo);
    expect(await probar(page, 'Telefono', '12345678901')).toBe(MENSAJES.numeroLargo);
    expect(await probar(page, 'Telefono', 'ABC123456')).toBe(MENSAJES.numeroCaracteres);
    expect(await probar(page, 'Telefono', '000555123')).toBe(MENSAJES.numero000);
    await expect(page.locator('#Telefono')).toHaveAttribute('aria-invalid', 'true');
});

test('el área va con 2 a 4 números o 000, y puede quedar vacía', async ({ page }) => {
    await abrir(page);
    for (const valida of ['11', '221', '2271', '000', '0221']) {
        expect(await probar(page, 'CodigoArea', valida), valida).toBe('');
    }
    expect(await probar(page, 'CodigoArea', '2')).toBe(MENSAJES.areaLargo);
    expect(await probar(page, 'CodigoArea', '02226')).toBe(MENSAJES.areaLargo);
    expect(await probar(page, 'CodigoArea', '22a')).toBe(MENSAJES.areaCaracteres);
    expect(await probar(page, 'CodigoArea', '')).toBe('');
});

test('con un error no se envía; corregido, se envía tal cual, con los ceros de adelante', async ({ page }) => {
    const envios = await abrir(page);
    await page.locator('#CodigoArea').fill('0221');
    await page.locator('#Telefono').fill('12345');
    await page.click('#enviar');
    await expect(mensaje(page, 'Telefono')).toHaveText(MENSAJES.numeroLargo);
    expect(envios).toHaveLength(0);

    await page.locator('#Telefono').fill('15 5551-2345');
    // Al salir del campo se va el mensaje y el botón sube: se sale antes, como con Tab (si no, el clic cae fuera del botón).
    await page.locator('#Telefono').blur();
    await page.click('#enviar');
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0]).toMatchObject({ CodigoArea: '0221', Telefono: '1555512345', CodigoAreaAlternativo: '', TelefonoAlternativo: '' });
});

test('un dato viejo guardado que no se tocó no frena el guardado; si se cambia, se controla', async ({ page }) => {
    const envios = await abrir(page, { area: '02226', numero: '15-551234', numeroAlt: '12345' });
    await page.click('#enviar');
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0]).toMatchObject({ CodigoArea: '02226', Telefono: '15-551234', TelefonoAlternativo: '12345' });

    expect(await probar(page, 'TelefonoAlternativo', '12346')).toBe(MENSAJES.numeroLargo);
    await page.click('#enviar');
    expect(envios).toHaveLength(1);
});

test('el aviso de área pendiente aparece con 000 y se va al corregirla', async ({ page }) => {
    await abrir(page, { area: '000', numero: '555123' });
    const aviso = page.getByText('Código de área pendiente de corregir');
    await expect(aviso).toBeVisible();

    await page.locator('#CodigoArea').fill('2271');
    await expect(aviso).toBeHidden();
    await page.locator('#CodigoArea').fill('000');
    await expect(aviso).toBeVisible();
});

test('sin jQuery Validate (modal «Completar datos») da los mismos mensajes y respeta lo guardado', async ({ page }) => {
    await abrir(page, { numeroAlt: '12345' });
    const errores = (area, numero) => page.evaluate(([a, n]) => {
        const t = /** @type {any} */ (window).TheBury.telefonoCliente;
        const areaInput = /** @type {HTMLInputElement} */ (document.getElementById(a));
        const numeroInput = /** @type {HTMLInputElement} */ (document.getElementById(n));
        return t.errores(areaInput, numeroInput);
    }, [area, numero]);

    await page.locator('#CodigoArea').fill('22a');
    await page.locator('#Telefono').fill('12345678901');
    expect(await errores('CodigoArea', 'Telefono')).toEqual([MENSAJES.areaCaracteres, MENSAJES.numeroLargo]);
    // El alternativo trae «12345» guardado y nadie lo tocó.
    expect(await errores('CodigoAreaAlternativo', 'TelefonoAlternativo')).toEqual([]);
});
