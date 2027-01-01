// @ts-check
/**
 * Buscador de localidad (Q-44): sugiere la lista oficial mientras se escribe y, al elegir, completa la provincia. Es una
 * sugerencia: se puede dejar escrita otra. Enter elige sin enviar, Escape cierra solo la lista, una respuesta vieja no se
 * muestra, los nombres van como texto y no agrega campos al formulario.
 *
 * Sin app ni base: shared-ui.js, input-rules.js, erp-sugerencias.js, localidad-buscador.js y shared-components.css reales sobre un formulario con
 * los mismos atributos que _ClienteFormCampos.cshtml; /api/localidades/buscar responde con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js localidad-buscador
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const LISTA = [
    { nombre: 'Lanús Este', provincia: 'Buenos Aires', departamento: 'Lanús' },
    { nombre: 'Lanús Oeste', provincia: 'Buenos Aires', departamento: 'Lanús' },
    { nombre: 'Gerli', provincia: 'Buenos Aires', departamento: 'Avellaneda' },
    { nombre: 'Palermo', provincia: 'Ciudad Autónoma de Buenos Aires', departamento: 'Comuna 14' },
    { nombre: 'Villa General Belgrano', provincia: 'Córdoba', departamento: 'Calamuchita' },
];

const PROVINCIAS = ['Buenos Aires', 'Ciudad Autónoma de Buenos Aires', 'Córdoba'];

/**
 * @param {import('playwright/test').Page} page
 * @param {{ provincia?: string, enDialogo?: boolean, abajo?: boolean, sinLista?: boolean,
 *           responder?: (q: string) => { json: any[], demora?: number } }} [opciones]
 */
async function montar(page, { provincia = '', enDialogo = false, abajo = false, sinLista = false, responder } = {}) {
    const consultas = [];
    const envios = [];
    await page.route(`${ORIGIN}/**`, async (route) => {
        const { pathname, searchParams } = new URL(route.request().url());
        if (route.request().method() === 'POST') { envios.push(route.request().postData()); return route.fulfill({ body: 'enviado' }); }
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname === '/api/localidades/buscar') {
            const q = searchParams.get('q') || '';
            consultas.push(Object.fromEntries(searchParams));
            if (sinLista) return route.fulfill({ json: [], headers: { 'X-Lista-Oficial': 'sin-descargar' } });
            // Como el servidor: con provincia, las de esa provincia.
            const enProvincia = searchParams.get('provincia');
            const respuesta = responder ? responder(q) : {
                json: LISTA.filter((l) => (!enProvincia || l.provincia === enProvincia)
                    && l.nombre.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
                        .includes(q.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase())),
            };
            if (respuesta.demora) await new Promise((r) => setTimeout(r, respuesta.demora));
            return route.fulfill({ json: respuesta.json }).catch(() => { /* el pedido se canceló */ });
        }
        const opciones = ['<option value="">Seleccionar...</option>']
            .concat(PROVINCIAS.map((p) => `<option value="${p}"${p === provincia ? ' selected' : ''}>${p}</option>`)).join('');
        const formulario = `<form id="form" method="post" action="/Cliente/Create">
<div${abajo ? ' style="margin-top: calc(100vh - 90px)"' : ''}>
<label for="Localidad">Localidad</label>
<input id="Localidad" name="Localidad" type="text" maxlength="100" data-rule="lugar" data-max-words="12" data-max-word="30"
       data-localidad data-localidad-provincia="#Provincia" autocomplete="off">
<label for="Provincia">Provincia</label>
<select id="Provincia" name="Provincia">${opciones}</select>
</div>
<button type="submit">Guardar</button></form>`;
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,">
<link rel="stylesheet" href="/css/shared-components.css"><style>body{margin:0;padding:16px}</style></head><body>
${enDialogo ? `<button type="button" id="abrir">Abrir</button><dialog id="dialogo">${formulario}</dialog>` : formulario}
<script src="/js/shared-ui.js"></script><script src="/js/input-rules.js"></script><script src="/js/erp-sugerencias.js"></script><script src="/js/localidad-buscador.js"></script>
<script>
window.__cambios = [];
document.addEventListener('change', (e) => window.__cambios.push(e.target.id));
document.getElementById('abrir')?.addEventListener('click', () => document.getElementById('dialogo').showModal());
</script></body></html>` });
    });
    await page.goto(`${ORIGIN}/`);
    if (enDialogo) await page.locator('#abrir').click();
    return { consultas, envios };
}

const campo = (page) => page.getByLabel('Localidad', { exact: true });
const localidad = (page) => page.getByRole('combobox', { name: 'Localidad', exact: true });
const lista = (page) => page.getByRole('listbox', { name: 'Sugerencias de localidad' });
const opciones = (page) => lista(page).getByRole('option');

test('sugiere desde dos letras, con la provincia elegida, y muestra partido y provincia', async ({ page }) => {
    const { consultas } = await montar(page, { provincia: 'Buenos Aires' });
    await campo(page).pressSequentially('l');
    await page.waitForTimeout(350);
    expect(consultas).toHaveLength(0);

    await campo(page).pressSequentially('a');

    await expect(opciones(page)).toHaveCount(2);
    await expect(opciones(page).first()).toHaveText(/Lanús Este\s*Lanús · Buenos Aires/);
    expect(consultas.at(-1)).toMatchObject({ q: 'la', provincia: 'Buenos Aires', take: '10' });
    await expect(localidad(page)).toHaveAttribute('aria-expanded', 'true');
});

test('flechas y Enter eligen: escribe el nombre oficial, completa la provincia, avisa con change y no envía', async ({ page }) => {
    const { envios } = await montar(page);
    await campo(page).pressSequentially('palermo');
    await expect(opciones(page)).toHaveCount(1);

    await page.keyboard.press('ArrowDown');
    await expect(localidad(page)).toHaveAttribute('aria-activedescendant', /erp-sugerencias-\d+-0/);
    await expect(opciones(page).first()).toHaveAttribute('aria-selected', 'true');
    await page.keyboard.press('Enter');

    await expect(campo(page)).toHaveValue('Palermo');
    await expect(page.getByLabel('Provincia')).toHaveValue('Ciudad Autónoma de Buenos Aires');
    await expect(lista(page)).toBeHidden();
    await expect(localidad(page)).toHaveAttribute('aria-expanded', 'false');
    expect(await page.evaluate(() => window.__cambios)).toEqual(['Localidad', 'Provincia']);
    await page.waitForTimeout(200);
    expect(envios).toHaveLength(0);
    // Sin la lista abierta, Enter vuelve a enviar como siempre.
    await page.keyboard.press('Enter');
    await expect.poll(() => envios.length).toBe(1);
});

test('un clic elige sin sacar el foco del campo', async ({ page }) => {
    await montar(page);
    await campo(page).pressSequentially('gerli');

    await lista(page).getByRole('option', { name: /Gerli/ }).click();

    await expect(campo(page)).toHaveValue('Gerli');
    await expect(page.getByLabel('Provincia')).toHaveValue('Buenos Aires');
    await expect(campo(page)).toBeFocused();
});

test('Escape cierra solo la lista: el diálogo sigue abierto', async ({ page }) => {
    await montar(page, { enDialogo: true });
    await campo(page).pressSequentially('lanus');
    await expect(opciones(page)).toHaveCount(2);

    await page.keyboard.press('Escape');

    await expect(lista(page)).toBeHidden();
    await expect(page.locator('#dialogo')).toHaveJSProperty('open', true);
    await expect(campo(page)).toHaveValue('lanus');
    await page.keyboard.press('Escape');
    await expect(page.locator('#dialogo')).toHaveJSProperty('open', false);
});

test('dentro de un diálogo modal la lista se puede usar', async ({ page }) => {
    await montar(page, { enDialogo: true });
    await campo(page).pressSequentially('villa');

    await lista(page).getByRole('option', { name: /Villa General Belgrano/ }).click();

    await expect(campo(page)).toHaveValue('Villa General Belgrano');
    await expect(page.getByLabel('Provincia')).toHaveValue('Córdoba');
});

test('una respuesta vieja no pisa la de lo último que se escribió', async ({ page }) => {
    await montar(page, {
        responder: (q) => q === 'la'
            ? { json: [{ nombre: 'Respuesta vieja', provincia: 'Córdoba', departamento: null }], demora: 700 }
            : { json: LISTA.slice(0, 2) },
    });
    await campo(page).pressSequentially('la');
    await page.waitForTimeout(300);
    await campo(page).pressSequentially('nus');

    await expect(opciones(page)).toHaveCount(2);
    await page.waitForTimeout(800);
    await expect(opciones(page)).toHaveCount(2);
    await expect(lista(page)).not.toContainText('Respuesta vieja');
});

test('los nombres que llegan se muestran como texto', async ({ page }) => {
    await montar(page, {
        responder: () => ({ json: [{ nombre: '<img src=x onerror="window.__xss=1">', provincia: '<b>Córdoba</b>', departamento: null }] }),
    });
    await campo(page).pressSequentially('img');

    await expect(opciones(page)).toHaveCount(1);
    await expect(opciones(page)).toContainText('<img src=x onerror="window.__xss=1">');
    await expect(lista(page).locator('img, b')).toHaveCount(0);
    expect(await page.evaluate(() => /** @type {any} */ (window).__xss)).toBeUndefined();
});

test('no agrega campos al formulario', async ({ page }) => {
    await montar(page);
    const campos = () => page.evaluate(() => [...new FormData(/** @type {HTMLFormElement} */ (document.getElementById('form'))).keys()]);
    const antes = await campos();
    await campo(page).pressSequentially('lanus');
    await expect(opciones(page)).toHaveCount(2);

    expect(await campos()).toEqual(antes);
    expect(antes).toEqual(['Localidad', 'Provincia']);
});

test('cerca del borde de abajo, la lista se abre hacia arriba', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 640 });
    await montar(page, { abajo: true });
    await campo(page).pressSequentially('lanus');
    await expect(opciones(page)).toHaveCount(2);

    const delCampo = await campo(page).boundingBox();
    const caja = await page.locator('.erp-sugerencias').boundingBox();
    expect(caja && delCampo && caja.y + caja.height <= delCampo.y + 1).toBe(true);
    expect(caja && caja.x >= 0 && caja.x + caja.width <= 390).toBe(true);
    await expect(page.locator('.erp-sugerencias')).toHaveAttribute('data-lado', 'arriba');
});

test('sin coincidencias lo dice, y sin la lista descargada no dice nada', async ({ page }) => {
    await montar(page);
    await campo(page).pressSequentially('udaondo');
    await expect(page.getByText('No está en la lista oficial. Podés dejarla así.')).toBeVisible();
    await page.keyboard.press('Tab');
    await expect(page.locator('.erp-sugerencias')).toBeHidden();

    await page.unrouteAll({ behavior: 'ignoreErrors' });
    const { consultas } = await montar(page, { sinLista: true });
    await campo(page).pressSequentially('udaondo');
    await expect.poll(() => consultas.length).toBeGreaterThan(0);
    await page.waitForTimeout(150);
    await expect(page.locator('.erp-sugerencias')).toBeHidden();
    await expect(campo(page)).toHaveValue('udaondo');
});

test('la regla «lugar» deja escribir los nombres oficiales y sigue sacando otros signos', async ({ page }) => {
    await montar(page);
    for (const nombre of ['Villa San Martín (Est. Loreto)', '1° de Mayo', 'Tierra del Fuego, Antártida e Islas del Atlántico Sur']) {
        await campo(page).fill('');
        await campo(page).pressSequentially(nombre);
        await expect(campo(page)).toHaveValue(nombre);
    }
    await campo(page).fill('');
    await campo(page).pressSequentially('Córdoba <123>');
    await expect(campo(page)).toHaveValue('Córdoba 123');
});

test('asegurarOpcion conserva una provincia guardada que no está en la lista, sin repetirla', async ({ page }) => {
    await montar(page);

    const opciones = await page.evaluate(() => {
        const select = /** @type {HTMLSelectElement} */ (document.getElementById('Provincia'));
        window.TheBury.asegurarOpcion(select, 'Provincia vieja');
        window.TheBury.asegurarOpcion(select, 'Provincia vieja');
        window.TheBury.asegurarOpcion(select, 'Córdoba');
        window.TheBury.asegurarOpcion(select, '');
        select.value = 'Provincia vieja';
        return { valor: select.value, cantidad: select.options.length };
    });

    expect(opciones).toEqual({ valor: 'Provincia vieja', cantidad: PROVINCIAS.length + 2 });
});
