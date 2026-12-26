// @ts-check
/**
 * Centro de ayuda (ERP-UI-STANDARD §15 bis): buscador del panel general (erp-ayuda.js) y recorridos guiados (erp-recorrido.js sobre
 * Driver.js). Un recorrido solo resalta y explica: salta lo que no se ve, no deja accionar lo resaltado, no envía formularios y al
 * cerrarse devuelve el foco. El buscador pinta las coincidencias con <mark> creado por DOM (nunca HTML recibido).
 *
 * Sin app ni base: el JS y el CSS reales sobre una página con el mismo contrato de data-* que Views/Shared/_AyudaGeneral.cshtml
 * (el primer test comprueba que la vista lo sigue cumpliendo); /Ayuda/Buscar se responde con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js ayuda-buscador-recorrido
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const archivo = (rel) => path.join(__dirname, '..', rel);

const RECORRIDOS = [{
    clave: 'prueba',
    titulo: 'Recorrido <b>de prueba</b>',
    introduccion: 'Te mostramos la pantalla.',
    pasos: [
        { ancla: '#campo', titulo: 'Un campo', texto: 'Se señala, no se completa.' },
        { ancla: '#ancla-oculta', titulo: 'Oculto', texto: 'No debe aparecer.' },
        { ancla: '#btn-enviar', titulo: 'Guardar', texto: 'Se señala, no se acciona.' },
        { ancla: '#no-existe', titulo: 'Ausente', texto: 'Tampoco.' },
        { ancla: '#btn-ayuda', titulo: 'Ayuda', texto: 'Volvé cuando quieras.' },
    ],
}];

const PAGINA = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="icon" href="data:,"><link rel="stylesheet" href="/css/erp-ayuda.css"><link rel="stylesheet" href="/lib/driver.js/dist/driver.css"></head>
<body style="margin:0;padding:1rem;background:#111;color:#eee;font-family:sans-serif">
<div data-ayuda-encabezado><button type="button" id="btn-ayuda" data-erp-ayuda-abrir>¿Cómo funciona?</button></div>
<form id="form-venta" method="post" action="/guardar"><label>Campo <input id="campo" name="x"></label> <button id="btn-enviar" type="submit">Guardar</button></form>
<div hidden><span id="ancla-oculta">oculto</span></div>
<dialog id="ayuda-general" class="lp-ayuda lp-ayuda--general" data-erp-ayuda-general aria-labelledby="ayuda-titulo"><div class="lp-ayuda__panel">
  <div class="lp-ayuda__cabecera"><h2 id="ayuda-titulo">Ayuda</h2><button type="button" data-erp-ayuda-cerrar aria-label="Cerrar ayuda">x</button></div>
  <div class="lp-ayuda__cuerpo">
    <search data-ayuda-buscador-raiz><form method="get" action="/Ayuda" data-ayuda-buscador="/Ayuda/Buscar">
      <label for="ayuda-general-q">¿Qué necesitás hacer?</label><input id="ayuda-general-q" type="search" name="q"><button type="submit">Buscar</button></form>
      <p role="status" data-ayuda-buscador-estado></p><ul data-ayuda-buscador-resultados hidden></ul></search>
    <div data-ayuda-buscador-defecto><button type="button" data-erp-recorrido-iniciar="prueba">Recorrer esta pantalla</button><p id="guias-modulo">Guías del módulo</p></div>
  </div></div></dialog>
<script type="application/json" id="erp-recorridos">${JSON.stringify(RECORRIDOS).replace(/</g, '\\u003c')}</script>
<script src="/lib/driver.js/dist/driver.js.iife.js"></script>
<script>/* Solo de la prueba: guarda la instancia que crea erp-recorrido.js para leer si Driver.js está en transición. */
(function () { var crear = window.driver.js.driver; window.driver.js.driver = function (opciones) { return (window.__recorridoDriver = crear(opciones)); }; })();</script>
<script src="/js/erp-ayuda.js"></script><script src="/js/erp-recorrido.js"></script>
</body></html>`;

/** Sirve la página y los estáticos reales; cuenta las búsquedas y los envíos del formulario. */
async function preparar(page, resultados = []) {
    const pedidos = { busquedas: [], envios: 0 };
    await page.route(`${ORIGIN}/**`, (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/') return route.fulfill({ contentType: 'text/html', body: PAGINA });
        if (url.pathname === '/Ayuda/Buscar') {
            pedidos.busquedas.push(url.searchParams.get('q'));
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify(resultados) });
        }
        if (url.pathname === '/guardar') { pedidos.envios++; return route.fulfill({ contentType: 'text/html', body: 'enviado' }); }
        return route.fulfill({ path: archivo('wwwroot' + url.pathname) });
    });
    return pedidos;
}

// Sin animaciones: el recorrido no anima y cada tecla llega con el paso ya armado.
test.use({ contextOptions: { reducedMotion: 'reduce' } });

test('el panel general de la vista cumple el contrato que usan erp-ayuda.js y erp-recorrido.js', () => {
    const vista = fs.readFileSync(archivo('Views/Shared/_AyudaGeneral.cshtml'), 'utf8');
    for (const contrato of ['data-erp-ayuda-general', 'data-ayuda-buscador-raiz', 'data-ayuda-buscador=', 'data-ayuda-buscador-estado',
        'data-ayuda-buscador-resultados', 'data-ayuda-buscador-defecto', 'data-erp-recorrido-iniciar', 'id="erp-recorridos"', 'type="search"']) {
        expect(vista, contrato).toContain(contrato);
    }
});

test('buscador: marca coincidencias sin interpretar HTML y reemplaza el contenido por defecto mientras hay resultados', async ({ page }) => {
    const pedidos = await preparar(page, [
        { clave: 'a', modulo: 'Moneda', url: '/Ayuda/Guia/a', titulo: [{ texto: 'Cotización del ', marca: false }, { texto: 'dólar', marca: true }],
            resumen: [{ texto: '<img src=x onerror="window.inyectado=1">', marca: false }] },
        { clave: 'b', modulo: 'Ventas', url: '/Ayuda/Guia/b', titulo: [{ texto: 'Vender en ', marca: false }, { texto: 'dólares', marca: true }], resumen: [] },
    ]);
    await page.goto(`${ORIGIN}/`);
    await page.click('#btn-ayuda');
    const panel = page.locator('#ayuda-general');
    await expect(panel).toBeVisible();

    await page.fill('#ayuda-general-q', 'd');
    await page.waitForTimeout(400);
    expect(pedidos.busquedas, 'con una letra no se busca').toEqual([]);

    await page.fill('#ayuda-general-q', 'dolar');
    await expect(panel.getByRole('status')).toHaveText('2 guías encontradas.');
    expect(pedidos.busquedas).toEqual(['dolar']);
    await expect(panel.locator('[data-ayuda-buscador-resultados] mark')).toHaveText(['dólar', 'dólares']);
    await expect(panel.locator('[data-ayuda-buscador-resultados] img')).toHaveCount(0);
    expect(await page.evaluate(() => /** @type {any} */ (window).inyectado)).toBeUndefined();
    await expect(panel.locator('[data-ayuda-buscador-defecto]')).toBeHidden();
    await expect(panel.getByRole('link', { name: /Cotización del dólar/ })).toHaveAttribute('href', '/Ayuda/Guia/a');

    await page.fill('#ayuda-general-q', '');
    await expect(panel.locator('[data-ayuda-buscador-resultados]')).toBeHidden();
    await expect(panel.locator('[data-ayuda-buscador-defecto]')).toBeVisible();
    await expect(panel.getByRole('status')).toHaveText('');
});

test('buscador sin resultados: lo dice y deja las guías de la pantalla a la vista', async ({ page }) => {
    await preparar(page, []);
    await page.goto(`${ORIGIN}/`);
    await page.click('#btn-ayuda');
    await page.fill('#ayuda-general-q', 'zzzz');
    await expect(page.getByRole('status')).toHaveText('No hay guías para «zzzz». Probá con otra palabra.');
    await expect(page.locator('#guias-modulo')).toBeVisible();
});

for (const [ancho, alto] of [[390, 844], [768, 1024], [1366, 768], [1920, 1080]]) {
    test(`recorrido a ${ancho} px: salta lo que no se ve, no deja accionar ni enviar y Escape devuelve el foco`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: alto });
        const pedidos = await preparar(page);
        await page.goto(`${ORIGIN}/`);
        await page.click('#btn-ayuda');
        await page.getByRole('button', { name: 'Recorrer esta pantalla' }).click();
        await expect(page.locator('#ayuda-general')).toBeHidden();

        const globo = page.getByRole('dialog', { name: 'Recorrido <b>de prueba</b>' });
        await expect(globo, 'el título llega como texto, no como HTML').toBeVisible();
        await expect(globo).toHaveAttribute('aria-describedby', 'driver-popover-description');
        await expect(globo.locator('.driver-popover-progress-text')).toHaveText('1 de 4');
        await expect(globo.locator('.driver-popover-next-btn')).toBeFocused();

        const titulos = [];
        for (let i = 0; i < 3; i++) {
            // Driver.js muestra el globo a mitad de la animación del paso y descarta las flechas hasta que termina:
            // en el CI, una flecha apretada en ese intervalo dejaba el recorrido en «1 de 4» (1366 y 1920).
            await page.waitForFunction(() => window.__recorridoDriver && !window.__recorridoDriver.getState('__transitionCallback'));
            await page.keyboard.press('ArrowRight');
            await expect(page.locator('.driver-popover-progress-text')).toHaveText(`${i + 2} de 4`);
            titulos.push(await page.locator('.driver-popover-title').textContent());
            const caja = await page.locator('.driver-popover').boundingBox();
            expect(caja && caja.x >= 0 && caja.y >= 0 && caja.x + caja.width <= ancho + 1 && caja.y + caja.height <= alto + 1, 'el globo entra en la pantalla').toBe(true);
            if (titulos.at(-1) === 'Guardar') {
                await expect(page.locator('#btn-enviar')).toHaveClass(/driver-active-element/);
                await page.locator('#btn-enviar').click({ force: true });
                await page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('form-venta')).requestSubmit());
                await page.waitForTimeout(300);
                expect(pedidos.envios, 'durante el recorrido no se envía el formulario').toBe(0);
            }
        }
        expect(titulos).toEqual(['Un campo', 'Guardar', 'Ayuda']);

        await page.keyboard.press('Escape');
        await expect(page.locator('.driver-popover')).toHaveCount(0);
        await expect(page.locator('#btn-ayuda')).toBeFocused();
        expect(pedidos.envios).toBe(0);
    });
}

test('?recorrido= arranca el recorrido al cargar y se quita de la URL', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/?recorrido=prueba`);
    await expect(page.getByRole('dialog', { name: 'Recorrido <b>de prueba</b>' })).toBeVisible();
    expect(new URL(page.url()).search).toBe('');
    await page.getByRole('button', { name: 'Cerrar el recorrido' }).click();
    await expect(page.locator('.driver-popover')).toHaveCount(0);
    await expect(page.locator('#btn-ayuda'), 'sin control previo, el foco vuelve a la ayuda').toBeFocused();
});
