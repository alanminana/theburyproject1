// @ts-check
/**
 * Columnas configurables de Inventario › Productos (erp-tabla-columnas.js, 2026-12-20): mostrar, ordenar y ajustar el
 * ancho desde el panel «Columnas» o arrastrando el encabezado, guardado en el navegador por usuario, con el par pesos/dólares
 * encabezado por la moneda de «Ver en» y sin tocar la tarjeta de pantallas angostas.
 *
 * Sin app ni base: el CSS y el JS reales en una página sintética servida con page.route (localStorage necesita un origen). El
 * marcado imita el de _ProductosResultados, _ProductoFila y el panel de _Productos; el del servidor lo fija
 * CatalogoColumnasHttpTests.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js erp-tabla-columnas
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const USUARIO = 'usuario-de-prueba';
const CLAVE = 'erp:inventario:productos:columnas:v1:' + USUARIO;

/** Mismo orden y valores por defecto que ColumnasCatalogo.Para(conEquivalente: true, usdPrimero: false, puedeVerCosto: false). */
const COLUMNAS = [
    { clave: 'codigo', titulo: 'Código', visible: false, tarjeta: false },
    { clave: 'categoria', titulo: 'Categoría', visible: false, tarjeta: false },
    { clave: 'marca', titulo: 'Marca', visible: false, tarjeta: false },
    { clave: 'stock', titulo: 'Stock', visible: true, tarjeta: true },
    { clave: 'precio', titulo: 'Precio vigente', visible: true, tarjeta: true, numerica: true },
    { clave: 'precio-usd', titulo: 'Equivalente US$', visible: true, tarjeta: true, numerica: true, par: 'precio' },
    { clave: 'base', titulo: 'Precio base', visible: false, tarjeta: false, numerica: true },
    { clave: 'base-usd', titulo: 'Precio base US$', visible: false, tarjeta: false, numerica: true, par: 'base' },
    { clave: 'margen', titulo: 'Margen', visible: true, tarjeta: false, numerica: true },
    { clave: 'comision', titulo: 'Comisión', visible: true, tarjeta: true, numerica: true },
];
const POR_DEFECTO = ['seleccion', 'producto', 'stock', 'precio', 'precio-usd', 'margen', 'comision', 'acciones'];

/** Como el servidor: con «Ver en USD», cada columna en dólares va antes que su par en pesos. */
function ordenServidor(usd) {
    const lista = COLUMNAS.slice();
    if (usd) {
        for (let i = 1; i < lista.length; i++) {
            if (lista[i].par) [lista[i - 1], lista[i]] = [lista[i], lista[i - 1]];
        }
    }
    return lista;
}

const marcas = (c) => `${c.visible ? '' : ' data-col-oculta'}${c.tarjeta ? '' : ' data-col-extra'}`;
const clase = (c) => [c.numerica && 'inv-col-num', c.par && 'inv-col-equivalente'].filter(Boolean).join(' ');

function resultados({ usd = false, filas = 2 } = {}) {
    const cols = ordenServidor(usd);
    const encabezados = cols.map((c) => `<th scope="col" data-col="${c.clave}" class="erp-col-config ${clase(c)}"${marcas(c)}>`
        + `<span class="erp-col-asa" data-col-asa aria-hidden="true"></span><a class="erp-col-orden" href="?orderBy=${c.clave}">${c.titulo}</a>`
        + '<span class="erp-col-borde" data-col-borde aria-hidden="true"></span></th>').join('');
    const fila = (n) => `<tr><td class="inv-col-check" data-col="seleccion"><input type="checkbox" class="inv-check" aria-label="Seleccionar ${n}"></td>`
        + `<th scope="row" class="inv-cell-producto" data-col="producto"><div class="inv-producto"><div class="inv-producto__texto"><p class="inv-producto__nombre">Producto ${n}</p>`
        + `<p class="inv-producto__meta"><span data-meta="codigo">COD-${n}</span><span data-meta="categoria">Herramientas</span><span data-meta="marca">Acme</span></p></div></div></th>`
        + cols.map((c) => `<td data-col="${c.clave}" data-label="${c.titulo}" class="${clase(c)}"${marcas(c)}><p class="inv-importe">${c.titulo} ${n}</p></td>`).join('')
        + '<td class="inv-col-actions" data-col="acciones"><button type="button" class="inv-icon-btn" aria-label="Más acciones">…</button></td></tr>';
    return '<div class="inv-results__tools"><button type="button" class="inv-btn inv-btn--ghost inv-btn--sm erp-columnas-abrir" popovertarget="catalogo-columnas" data-columnas-abrir hidden>Columnas</button></div>'
        + `<div class="inv-table-wrap"><table class="inv-table inv-table--productos inv-table--con-equivalente" data-moneda-principal="${usd ? 'USD' : 'ARS'}">`
        + `<thead><tr><th scope="col" class="inv-col-check" data-col="seleccion"></th><th scope="col" data-col="producto">Producto<span class="erp-col-borde" data-col-borde aria-hidden="true"></span></th>${encabezados}`
        + '<th scope="col" class="inv-col-actions" data-col="acciones"></th></tr></thead>'
        + `<tbody id="productos-tbody">${Array.from({ length: filas }, (_, i) => fila(i + 1)).join('')}</tbody></table></div>`;
}

function panel(usd) {
    const botones = (c) => [['mover', -1, 'Subir'], ['mover', 1, 'Bajar'], ['ancho', -1, 'Achicar'], ['ancho', 1, 'Agrandar']]
        .map(([tipo, delta, verbo]) => `<button type="button" class="btn-erp-icon" data-columna-${tipo}="${delta}" aria-label="${verbo} ${c.titulo}">${verbo[0]}</button>`).join('');
    const items = ordenServidor(usd).map((c) => `<li class="erp-columnas__item" data-col="${c.clave}" data-titulo="${c.titulo}" data-defecto="${c.visible ? 'visible' : 'oculta'}" data-par="${c.par || ''}">`
        + `<label class="erp-columnas__nombre"><input type="checkbox" class="inv-check" data-columna-ver${c.visible ? ' checked' : ''}><span>${c.titulo}</span></label>`
        + `<span class="erp-columnas__botones">${botones(c)}</span></li>`).join('');
    // Producto: columna principal, siempre primera; solo cambia su ancho.
    const principal = '<li class="erp-columnas__item" data-col-fija="producto" data-titulo="Producto">'
        + '<label class="erp-columnas__nombre"><input type="checkbox" checked disabled><span>Producto</span></label><span class="erp-columnas__botones">'
        + '<button type="button" class="btn-erp-icon" disabled aria-label="Subir Producto">S</button><button type="button" class="btn-erp-icon" disabled aria-label="Bajar Producto">B</button>'
        + '<button type="button" class="btn-erp-icon" data-columna-ancho="-1" aria-label="Achicar Producto">A</button><button type="button" class="btn-erp-icon" data-columna-ancho="1" aria-label="Agrandar Producto">A</button></span></li>';
    return `<div id="catalogo-columnas" class="erp-menu erp-columnas" popover="auto" data-erp-columnas data-columnas-pantalla="inventario:productos" data-columnas-usuario="${USUARIO}" data-columnas-tabla="#productos-resultados .inv-table--productos" data-columnas-evento="inventario:resultados">`
        + `<ol class="erp-columnas__lista" data-columnas-lista>${principal}${items}</ol><p class="sr-only" role="status" data-columnas-estado></p>`
        + '<button type="button" class="inv-btn inv-btn--ghost inv-btn--sm" data-columnas-restablecer>Restablecer</button></div>';
}

/**
 * @param {import('playwright/test').Page} page
 * @param {{ usd?: boolean, ancho?: number, guardado?: object | string }} [opciones]
 */
async function preparar(page, { usd = false, ancho = 1280, guardado } = {}) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.setViewportSize({ width: ancho, height: 800 });
    await page.route(ORIGIN + '/**', (route) => {
        const ruta = new URL(route.request().url()).pathname;
        if (ruta === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8',
                body: '<!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">'
                    + '<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/palette.css"><link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/theme-ml.css"><link rel="stylesheet" href="/css/inventario-ui.css"><link rel="stylesheet" href="/css/inventario-pantallas.css"><link rel="stylesheet" href="/css/erp-tabla-columnas.css"></head>'
                    + `<body style="margin:0;font-family:Arial,sans-serif"><main style="padding:16px"><div id="productos-resultados" class="inv-results">${resultados({ usd })}</div>${panel(usd)}</main>`
                    + '<script src="/js/shared-ui.js"></script><script src="/js/erp-tabla-columnas.js"></script></body></html>',
            });
        }
        return route.fulfill({
            contentType: ruta.endsWith('.css') ? 'text/css; charset=utf-8' : 'text/javascript; charset=utf-8',
            body: fs.readFileSync(path.join(RAIZ, 'wwwroot', ruta.slice(1)), 'utf8'),
        });
    });
    if (guardado !== undefined) {
        // Solo antes de la primera carga: las recargas leen lo que el script haya guardado.
        await page.addInitScript(([clave, valor]) => {
            if (!sessionStorage.getItem('sembrado')) {
                localStorage.setItem(clave, valor);
                sessionStorage.setItem('sembrado', '1');
            }
        }, [CLAVE, typeof guardado === 'string' ? guardado : JSON.stringify(guardado)]);
    }
    await page.goto(ORIGIN + '/');
    return errores;
}

/** data-col de las celdas visibles de un selector, en orden. */
const visibles = (page, selector) => page.locator(selector).evaluateAll((es) =>
    es.filter((e) => getComputedStyle(e).display !== 'none').map((e) => e.getAttribute('data-col')));
const encabezado = (page) => visibles(page, '.inv-table--productos thead th');
const primeraFila = (page) => visibles(page, '#productos-tbody tr:first-child > *');
const guardado = (page) => page.evaluate((clave) => JSON.parse(localStorage.getItem(clave) || 'null'), CLAVE);
const ancho = (page, clave) => page.locator(`.inv-table--productos thead th[data-col="${clave}"]`).evaluate((e) => e.getBoundingClientRect().width);
const estado = (page) => page.locator('[data-columnas-estado]');

test('por defecto: encabezado y filas muestran las mismas columnas', async ({ page }) => {
    const errores = await preparar(page);
    expect(await encabezado(page)).toEqual(POR_DEFECTO);
    expect(await primeraFila(page)).toEqual(POR_DEFECTO);
    await page.getByRole('button', { name: 'Columnas' }).click();
    await expect(page.locator('#catalogo-columnas')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Subir Código' })).toBeDisabled();
    await expect(page.getByRole('button', { name: 'Bajar Comisión' })).toBeDisabled();
    expect(errores).toEqual([]);
});

test('cada importe en dólares se mueve junto con su par en pesos: botones, arrastre y orden guardado', async ({ page }) => {
    const errores = await preparar(page);
    await page.getByRole('button', { name: 'Columnas' }).click();
    await page.getByRole('button', { name: 'Subir Equivalente US$' }).click();
    await expect(estado(page)).toHaveText('Equivalente US$: posición 5 de 10.');
    expect(await encabezado(page)).toEqual(['seleccion', 'producto', 'precio', 'precio-usd', 'stock', 'margen', 'comision', 'acciones']);
    await page.getByRole('button', { name: 'Bajar Precio vigente' }).click();
    expect(await encabezado(page)).toEqual(POR_DEFECTO);
    await page.keyboard.press('Escape');

    // Soltar Comisión entre los dos importes del par la deja antes del par, y la marca de destino lo anticipa.
    await page.hover('.inv-table--productos thead th[data-col="comision"]');
    const asa = await page.locator('thead th[data-col="comision"] [data-col-asa]').boundingBox();
    const usd = await page.locator('thead th[data-col="precio-usd"]').boundingBox();
    const precio = await page.locator('thead th[data-col="precio"]').boundingBox();
    await page.mouse.move(asa.x + asa.width / 2, asa.y + asa.height / 2);
    await page.mouse.down();
    await page.mouse.move(usd.x + 4, asa.y + asa.height / 2, { steps: 10 });
    const marca = await page.locator('.inv-table-wrap').evaluate((e) => parseFloat(e.style.getPropertyValue('--erp-destino-x')));
    expect(Math.abs(marca - precio.x)).toBeLessThanOrEqual(1);
    await page.mouse.up();
    expect(await encabezado(page)).toEqual(['seleccion', 'producto', 'stock', 'comision', 'precio', 'precio-usd', 'margen', 'acciones']);
    expect(errores).toEqual([]);
});

test('un orden guardado que separa un par se muestra con el par junto', async ({ page }) => {
    await preparar(page, { guardado: { v: 1, orden: ['precio', 'stock', 'comision', 'precio-usd'], ocultas: [], anchos: {} } });
    const esperado = ['seleccion', 'producto', 'precio', 'precio-usd', 'stock', 'comision', 'margen', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    expect(await primeraFila(page)).toEqual(esperado);
});

test('mostrar y ocultar se guarda por usuario, vuelve al recargar y no repite el código bajo el nombre', async ({ page }) => {
    await preparar(page);
    await page.getByRole('button', { name: 'Columnas' }).click();
    await page.locator('li[data-col="codigo"] [data-columna-ver]').check();
    await page.locator('li[data-col="stock"] [data-columna-ver]').uncheck();
    await expect(estado(page)).toHaveText('Stock: oculta.');
    const esperado = ['seleccion', 'producto', 'codigo', 'precio', 'precio-usd', 'margen', 'comision', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    expect((await guardado(page)).ocultas).toContain('stock');

    await page.reload();
    expect(await encabezado(page)).toEqual(esperado);
    expect(await primeraFila(page)).toEqual(esperado);
    // Debajo del nombre queda «Herramientas · Acme»: sin el código y sin un separador suelto al principio.
    const meta = await page.locator('#productos-tbody tr:first-child [data-meta]').evaluateAll((es) => es.map((e) =>
        getComputedStyle(e).display === 'none' ? null : getComputedStyle(e, '::before').content));
    expect(meta).toEqual([null, 'none', '" · "']);
});

test('subir y bajar mueven el encabezado y las celdas juntos, sin perder el foco', async ({ page }) => {
    await preparar(page);
    await page.getByRole('button', { name: 'Columnas' }).click();
    const subir = page.getByRole('button', { name: 'Subir Comisión' });
    await subir.click();
    await subir.click();
    // El segundo paso cruza el par Precio base / Precio base US$ (ocultos) de una vez.
    await expect(estado(page)).toHaveText('Comisión: posición 7 de 10.');
    await expect(subir).toBeFocused();
    const esperado = ['seleccion', 'producto', 'stock', 'precio', 'precio-usd', 'comision', 'margen', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    for (const fila of await page.locator('#productos-tbody tr').all()) {
        expect(await fila.locator('> *').evaluateAll((es) => es.filter((e) => getComputedStyle(e).display !== 'none').map((e) => e.getAttribute('data-col')))).toEqual(esperado);
    }
});

test('con «Ver en USD» cada importe en dólares va antes que su par en pesos, también sobre un orden guardado', async ({ page }) => {
    await preparar(page, {
        usd: true,
        guardado: { v: 1, orden: ['precio', 'precio-usd', 'stock', 'comision', 'margen', 'codigo', 'categoria', 'marca', 'base', 'base-usd'], ocultas: ['codigo', 'categoria', 'marca'], anchos: {} },
    });
    const esperado = ['seleccion', 'producto', 'precio-usd', 'precio', 'stock', 'comision', 'margen', 'base-usd', 'base', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    expect(await primeraFila(page)).toEqual(esperado);
    await page.getByRole('button', { name: 'Columnas' }).click();
    await expect(page.getByRole('button', { name: 'Subir Precio vigente' })).toBeDisabled();
});

test('después de una búsqueda, un orden o una página nueva vuelve a aplicar la preferencia', async ({ page }) => {
    await preparar(page, { guardado: { v: 1, orden: COLUMNAS.map((c) => c.clave), ocultas: ['stock', 'codigo', 'categoria', 'marca', 'base', 'base-usd'], anchos: { margen: 200 } } });
    // Lo que hace inventario-productos.js: reemplaza la región con el HTML del servidor y avisa.
    await page.evaluate((html) => {
        document.getElementById('productos-resultados').innerHTML = html;
        document.dispatchEvent(new CustomEvent('inventario:resultados'));
    }, resultados({ filas: 1 }));
    const esperado = ['seleccion', 'producto', 'precio', 'precio-usd', 'margen', 'comision', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    expect(await primeraFila(page)).toEqual(esperado);
    expect(await ancho(page, 'margen')).toBeGreaterThanOrEqual(199);
    await expect(page.getByRole('button', { name: 'Columnas' })).toBeVisible();
});

test('el ancho elegido es un mínimo: agrandar suma, achicar no recorta y Restablecer borra lo guardado', async ({ page }) => {
    await preparar(page);
    const natural = await ancho(page, 'margen');
    await page.getByRole('button', { name: 'Columnas' }).click();
    const agrandar = page.getByRole('button', { name: 'Agrandar Margen' });
    await agrandar.click();
    await agrandar.click();
    expect(Math.abs(await ancho(page, 'margen') - (natural + 32))).toBeLessThanOrEqual(2);

    await page.getByRole('button', { name: 'Achicar Comisión' }).click();
    await expect(estado(page)).toHaveText('Comisión ya está en su ancho mínimo.');
    expect(Object.keys((await guardado(page)).anchos)).toEqual(['margen']);

    await page.getByRole('button', { name: 'Restablecer' }).click();
    await expect(estado(page)).toHaveText('Columnas restablecidas.');
    expect(await guardado(page)).toBeNull();
    expect(Math.abs(await ancho(page, 'margen') - natural)).toBeLessThanOrEqual(1);
    expect(await encabezado(page)).toEqual(POR_DEFECTO);
});

test('Producto: su ancho se elige con el borde o el panel, los datos quedan pegados y lo que sobra va a las acciones', async ({ page }) => {
    const errores = await preparar(page, { ancho: 1600 });
    const lleno = await ancho(page, 'producto');
    const encabezadoProducto = '.inv-table--productos thead th[data-col="producto"]';

    // Mouse: el borde lo angosta en vivo.
    await page.hover(encabezadoProducto);
    const borde = await page.locator(`${encabezadoProducto} [data-col-borde]`).boundingBox();
    await page.mouse.move(borde.x + borde.width / 2, borde.y + borde.height / 2);
    await page.mouse.down();
    await page.mouse.move(borde.x + borde.width / 2 - 400, borde.y + borde.height / 2, { steps: 8 });
    await page.mouse.up();
    const elegido = (await guardado(page)).anchos.producto;
    expect(Math.abs(elegido - (lleno - 400))).toBeLessThanOrEqual(2);
    expect(Math.abs(await ancho(page, 'producto') - elegido)).toBeLessThanOrEqual(1);

    // Stock queda pegado a Producto y los botones de la fila siguen contra el borde derecho de la tabla.
    const [producto, stock] = await Promise.all(['producto', 'stock'].map((k) => page.locator(`.inv-table--productos thead th[data-col="${k}"]`).boundingBox()));
    expect(Math.abs(stock.x - (producto.x + producto.width))).toBeLessThanOrEqual(1);
    const tabla = await page.locator('.inv-table--productos').boundingBox();
    const boton = await page.locator('#productos-tbody tr:first-child [data-col="acciones"] button').boundingBox();
    expect(tabla.x + tabla.width - (boton.x + boton.width)).toBeLessThanOrEqual(16);

    // Teclado: en el panel va primero, no se mueve, y «Achicar» lo angosta un paso.
    await page.getByRole('button', { name: 'Columnas' }).click();
    await expect(page.locator('#catalogo-columnas li').first()).toHaveAttribute('data-col-fija', 'producto');
    await expect(page.getByRole('button', { name: 'Subir Producto' })).toBeDisabled();
    await page.getByRole('button', { name: 'Achicar Producto' }).click();
    await expect(estado(page)).toHaveText(`Producto: ${elegido - 48} píxeles de ancho.`);
    await page.keyboard.press('Escape');

    // Al recargar se conserva; el doble clic en el borde lo devuelve a ocupar el resto.
    await page.reload();
    expect(Math.abs(await ancho(page, 'producto') - (elegido - 48))).toBeLessThanOrEqual(1);
    await page.hover(encabezadoProducto);
    await page.locator(`${encabezadoProducto} [data-col-borde]`).dblclick();
    await expect(estado(page)).toHaveText('Producto: ancho automático.');
    expect(Math.abs(await ancho(page, 'producto') - lleno)).toBeLessThanOrEqual(1);
    expect(errores).toEqual([]);
});

test('arrastrar un encabezado con el mouse lo mueve con marca de destino; Escape cancela', async ({ page }) => {
    await preparar(page);
    const arrastrar = async (clave, haciaClave, cancelar) => {
        await page.hover(`.inv-table--productos thead th[data-col="${clave}"]`);
        const asa = await page.locator(`thead th[data-col="${clave}"] [data-col-asa]`).boundingBox();
        const destino = await page.locator(`thead th[data-col="${haciaClave}"]`).boundingBox();
        await page.mouse.move(asa.x + asa.width / 2, asa.y + asa.height / 2);
        await page.mouse.down();
        await page.mouse.move(destino.x + 4, asa.y + asa.height / 2, { steps: 10 });
        await expect(page.locator('.inv-table-wrap')).toHaveAttribute('data-destino', '');
        if (cancelar) await page.keyboard.press('Escape');
        await page.mouse.up();
        await expect(page.locator('.inv-table-wrap')).not.toHaveAttribute('data-destino', '');
    };

    await arrastrar('comision', 'stock', false);
    const esperado = ['seleccion', 'producto', 'comision', 'stock', 'precio', 'precio-usd', 'margen', 'acciones'];
    expect(await encabezado(page)).toEqual(esperado);
    expect(await primeraFila(page)).toEqual(esperado);
    await expect(estado(page)).toHaveText('Comisión: posición 4 de 10.');

    await arrastrar('margen', 'comision', true);
    expect(await encabezado(page)).toEqual(esperado);
});

test('en tarjetas la preferencia no cambia la composición y «Columnas» no se ofrece', async ({ page }) => {
    await preparar(page, { ancho: 600, guardado: { v: 1, orden: ['comision', 'margen', 'precio-usd', 'precio', 'stock'], ocultas: ['stock', 'precio-usd'], anchos: { precio: 480 } } });
    await expect(page.getByRole('button', { name: 'Columnas' })).toBeHidden();
    const fila = await primeraFila(page);
    expect(fila).toEqual(expect.arrayContaining(['stock', 'precio', 'precio-usd', 'comision']));
    expect(fila).not.toContain('margen');
    const caja = (clave) => page.locator(`#productos-tbody tr:first-child [data-col="${clave}"]`).boundingBox();
    const [stock, precio, usd, comision] = await Promise.all(['stock', 'precio', 'precio-usd', 'comision'].map(caja));
    expect(stock.x < precio.x && precio.x < usd.x && usd.x < comision.x).toBe(true);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
});

test('en tarjetas con mouse (700 px) el borde de Producto no queda suelto sobre la lista', async ({ page }) => {
    await preparar(page, { ancho: 700 });
    await expect(page.locator('.inv-table--productos thead th[data-col="producto"] [data-col-borde]')).toBeHidden();
});

test('una preferencia ilegible se descarta sin errores', async ({ page }) => {
    const errores = await preparar(page, { guardado: '{no es json' });
    expect(await encabezado(page)).toEqual(POR_DEFECTO);
    expect(errores).toEqual([]);
});

test('un ancho guardado que no es un número se descarta sin romper la pantalla', async ({ page }) => {
    const errores = await preparar(page, { guardado: '{"v":1,"anchos":{"margen":{"toString":null},"stock":"300","comision":180}}' });
    expect(errores).toEqual([]);
    await expect(page.getByRole('button', { name: 'Columnas' })).toBeVisible();
    expect(await encabezado(page)).toEqual(POR_DEFECTO);
    expect(await ancho(page, 'comision')).toBeGreaterThanOrEqual(179);
    expect(await ancho(page, 'stock')).toBeLessThan(299);
});

test('si los resultados se reemplazan durante un arrastre, el arrastre se cancela y Escape sigue libre', async ({ page }) => {
    const errores = await preparar(page);
    await page.hover('.inv-table--productos thead th[data-col="comision"]');
    const asa = await page.locator('thead th[data-col="comision"] [data-col-asa]').boundingBox();
    const stock = await page.locator('thead th[data-col="stock"]').boundingBox();
    await page.mouse.move(asa.x + asa.width / 2, asa.y + asa.height / 2);
    await page.mouse.down();
    await page.mouse.move(stock.x + 4, asa.y + asa.height / 2, { steps: 10 });
    await expect(page.locator('.inv-table-wrap')).toHaveAttribute('data-destino', '');
    await page.evaluate((html) => {
        document.getElementById('productos-resultados').innerHTML = html;
        document.dispatchEvent(new CustomEvent('inventario:resultados'));
    }, resultados({ filas: 1 }));
    await expect(estado(page)).toHaveText('Movimiento cancelado.');
    await page.mouse.up();
    expect(await encabezado(page)).toEqual(POR_DEFECTO);

    const escapeBloqueado = await page.evaluate(() => new Promise((listo) => {
        document.addEventListener('keydown', (ev) => listo(ev.defaultPrevented), { once: true });
        document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
    }));
    expect(escapeBloqueado).toBe(false);
    expect(errores).toEqual([]);
});
