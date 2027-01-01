// @ts-check
/**
 * Piezas compartidas de la tanda 0 del rediseño de Proveedores, con el CSS y el JS reales en una página sintética:
 * la barra de acción fija no tapa el campo con foco (P-11), la confirmación legible (P-36), el menú «Más» que se cierra al
 * salir con Tab y el filtro elegido con una marca que no es solo color (P-39), y el foco por teclado de las casillas.
 *
 * Ejecutar:  npx playwright test -c playwright.js-harness.config.js compartidos-legibles
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const CSS = ['palette.css', 'theme-ml.css', 'tailwind.css', 'shared-components.css', 'erp-legible.css'];
const CONFIRMAR = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const campos = Array.from({ length: 14 }, (_, i) =>
    `<div class="erp-campo"><label for="c${i}">Campo ${i}</label><input id="c${i}" class="input-erp"></div>`).join('');

const PAGINA = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
${CSS.map((c) => `<link rel="stylesheet" href="/css/${c}">`).join('')}</head>
<body class="bg-slate-950 text-slate-100" style="margin:0">
<main id="main-content" tabindex="-1" style="height:100dvh;overflow-y:auto;padding:1rem">
  <div class="erp-legible">
    <nav class="erp-filtros-rapidos" aria-label="Filtros rápidos"><a href="#a" aria-current="page">Activos</a><a href="#t">Todos</a></nav>
    <label><input type="checkbox" id="casilla"> Marcar</label>
    <button type="button" id="mas" popovertarget="menu-mas">Más</button>
    <div id="menu-mas" class="erp-menu" popover="auto" role="group" aria-label="Más acciones">
      <a href="#uno" class="erp-menu__item">Uno</a><a href="#dos" class="erp-menu__item">Dos</a>
    </div>
    <button type="button" id="despues">Después del menú</button>
    <button type="button" id="abrir">Borrar</button>
    ${campos}
    <div class="erp-barra-accion"><p>Total $ 10</p><div class="erp-barra-accion__botones"><button type="button" class="btn-erp-primary">Guardar</button></div></div>
  </div>
</main>
${CONFIRMAR}
<script src="/js/csp-actions.js"></script><script src="/js/shared-ui.js"></script>
<script>document.getElementById('abrir').addEventListener('click', function () { TheBury.confirmAction('¿Borrar el comprobante?', function () {}); });</script>
</body></html>`;

// Un .sr-only (posición absoluta) muy abajo en el contenido que se desplaza: el documento no tiene que crecer por él. Si crece,
// ir a un campo desde un enlace (el resumen de errores) desplaza la página entera y se va el encabezado (QA t01, P1).
const PAGINA_SR = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
${['palette.css', 'theme-ml.css', 'tailwind.css', 'layout.css'].map((c) => `<link rel="stylesheet" href="/css/${c}">`).join('')}</head>
<body style="margin:0;height:100dvh;display:flex;flex-direction:column">
<header style="height:64px;flex:none">Encabezado</header>
<main id="main-content" tabindex="-1" style="flex:1;overflow-y:auto;padding:1rem">
  <a id="ir" href="#campo">Ir al importe</a>
  <div style="height:2400px"></div>
  <p class="sr-only" role="status">3 facturas</p>
  <label for="campo">Importe</label><input id="campo">
  <div style="height:1200px"></div>
</main></body></html>`;

test.beforeEach(async ({ page }) => {
    await page.route(`${ORIGIN}/**`, (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/sr') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: PAGINA_SR });
        if (url.pathname.startsWith('/css/')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname.startsWith('/js/')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname.startsWith('/fonts/')) return route.fulfill({ contentType: 'font/woff2', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', url.pathname)) });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: PAGINA });
    });
});

async function abrir(page, ancho, alto) {
    await page.setViewportSize({ width: ancho, height: alto });
    await page.goto(`${ORIGIN}/`);
}

function luminancia(rgb) {
    const [r, g, b] = rgb.match(/\d+(\.\d+)?/g).slice(0, 3).map(Number).map((c) => {
        const v = c / 255;
        return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
const contraste = (a, b) => {
    const [x, y] = [luminancia(a), luminancia(b)].sort((m, n) => n - m);
    return (x + 0.05) / (y + 0.05);
};

for (const [ancho, alto] of [[1366, 768], [390, 844], [683, 384]]) {
    test(`a ${ancho}×${alto} el campo que recibe el foco queda por encima de la barra fija`, async ({ page }) => {
        await abrir(page, ancho, alto);
        const main = page.locator('#main-content');
        await expect.poll(() => main.evaluate((el) => el.style.getPropertyValue('--erp-barra-alto'))).not.toBe('');
        // Tab desde el campo anterior, como la persona: el navegador desplaza lo justo para mostrarlo.
        for (const i of [7, 9, 11]) {
            await page.locator(`#c${i - 1}`).focus();
            await page.keyboard.press('Tab');
            await expect(page.locator(`#c${i}`)).toBeFocused();
            const campo = await page.locator(`#c${i}`).boundingBox();
            const barra = await page.locator('.erp-barra-accion').boundingBox();
            expect(campo && barra && campo.y + campo.height).toBeLessThanOrEqual(/** @type {any} */ (barra).y);
        }
    });
}

test('la confirmación se lee a 16 px, con botones de 44 px, la cruz de 40 y el rojo a 7:1', async ({ page }) => {
    await abrir(page, 1366, 768);
    await page.locator('#abrir').click();
    const dialogo = page.locator('#confirmModal');
    await expect(dialogo).toBeVisible();
    const medidas = await page.evaluate(() => {
        const q = (s) => /** @type {HTMLElement} */ (document.querySelector(s));
        const cs = (s) => getComputedStyle(q(s));
        const cancelar = /** @type {HTMLElement} */ (document.querySelector('[data-confirm-modal-cancelar]'));
        return {
            cuerpo: cs('#confirmModalBody').fontSize,
            accion: q('#confirmModalAction').getBoundingClientRect().height,
            cancelar: cancelar.getBoundingClientRect().height,
            cruz: q('[data-confirm-modal-close].btn-erp-icon').getBoundingClientRect().height,
            fondo: cs('#confirmModalAction').backgroundColor,
            texto: cs('#confirmModalAction').color,
        };
    });
    expect(medidas.cuerpo).toBe('16px');
    expect(medidas.accion).toBeGreaterThanOrEqual(44);
    expect(medidas.cancelar).toBeGreaterThanOrEqual(44);
    expect(medidas.cruz).toBeGreaterThanOrEqual(40);
    expect(contraste(medidas.fondo, medidas.texto)).toBeGreaterThanOrEqual(7);
    await expect(dialogo.getByRole('button', { name: 'Cancelar' })).toBeFocused();
});

test('salir del menú «Más» con Tab lo cierra, y el foco sigue en lo que viene después', async ({ page }) => {
    await abrir(page, 1366, 768);
    await page.locator('#mas').click();
    const menu = page.locator('#menu-mas');
    await expect(menu).toBeVisible();
    await page.locator('#menu-mas a').last().focus();
    await page.keyboard.press('Tab');
    await expect(menu).toBeHidden();
    await expect(page.locator('#despues')).toBeFocused();
});

test('moverse por el menú con Tab no lo cierra', async ({ page }) => {
    await abrir(page, 1366, 768);
    await page.locator('#mas').click();
    await page.locator('#menu-mas a').first().focus();
    await page.keyboard.press('Tab');
    await expect(page.locator('#menu-mas a').last()).toBeFocused();
    await expect(page.locator('#menu-mas')).toBeVisible();
});

test('una casilla con foco por teclado muestra el contorno de 3 px del ERP', async ({ page }) => {
    await abrir(page, 1366, 768);
    await page.locator('.erp-filtros-rapidos a').last().focus();
    await page.keyboard.press('Tab');
    const casilla = page.locator('#casilla');
    await expect(casilla).toBeFocused();
    await expect(casilla).toHaveCSS('outline-width', '3px');
    await expect(casilla).toHaveCSS('outline-style', 'solid');
});

test('el filtro elegido lleva una marca además del color', async ({ page }) => {
    await abrir(page, 1366, 768);
    const marca = await page.locator('.erp-filtros-rapidos a[aria-current]').evaluate((el) => getComputedStyle(el, '::before').content);
    expect(marca).toContain('✓');
    const otro = await page.locator('.erp-filtros-rapidos a:not([aria-current])').evaluate((el) => getComputedStyle(el, '::before').content);
    expect(otro).toBe('none');
});

test('lo que solo leen los lectores de pantalla, abajo en el contenido, no agranda la página: ir a un campo no se lleva el encabezado', async ({ page }) => {
    await page.setViewportSize({ width: 1366, height: 768 });
    await page.goto(`${ORIGIN}/sr`);
    expect(await page.evaluate(() => document.scrollingElement.scrollHeight - innerHeight)).toBeLessThanOrEqual(0);
    await page.locator('#ir').click();
    await expect(page.locator('#campo')).toBeInViewport();
    expect(await page.evaluate(() => document.scrollingElement.scrollTop)).toBe(0);
    expect(await page.locator('header').evaluate((h) => h.getBoundingClientRect().top)).toBe(0);
    // Con aire arriba (#main-content :target): se ve su etiqueta, no queda pegado al borde.
    const aire = await page.evaluate(() => document.getElementById('campo').getBoundingClientRect().top
        - document.getElementById('main-content').getBoundingClientRect().top);
    expect(aire).toBeGreaterThanOrEqual(60);
    await expect(page.locator('label[for="campo"]')).toBeInViewport();
});

test('la barra que aparece junto con el foco (recepción de una orden) no deja el campo tapado', async ({ page }) => {
    await abrir(page, 683, 384);
    const barra = page.locator('.erp-barra-accion');
    // Más alta que los 6rem que se reservan mientras no se midió (la de la recepción mide de 141 a 235 px).
    await barra.evaluate((b) => { b.style.display = 'none'; b.style.minHeight = '180px'; });
    // Un campo del medio, por encima de los 6rem del borde inferior (el navegador no lo mueve al enfocarlo) pero donde va a
    // estar la barra: como en la recepción a 683×384, queda tapado si nadie lo trae por encima.
    await page.locator('#main-content').evaluate((m) => {
        const c = document.getElementById('c6');
        m.scrollTop += c.getBoundingClientRect().bottom - m.getBoundingClientRect().bottom + 110;
    });
    await page.evaluate(() => {
        document.querySelector('.erp-barra-accion').style.display = '';
        document.getElementById('c6').focus();
    });
    await expect.poll(async () => {
        const campo = await page.locator('#c6').boundingBox();
        const b = await barra.boundingBox();
        return campo && b ? b.y - (campo.y + campo.height) : -1;
    }).toBeGreaterThanOrEqual(0);
});

test('a 390 una barra con cancelar y una acción de texto largo va en un solo renglón', async ({ page }) => {
    await abrir(page, 390, 844);
    // Con la letra del ERP (Inter, local-fonts.css), como en la aplicación: sin ella el ancho depende de la fuente de reemplazo
    // del sistema (DejaVu Sans en el runner de Linux es más ancha que Arial en Windows) y el renglón no se puede comparar.
    await page.addStyleTag({ url: '/css/local-fonts.css' });
    await page.evaluate(async () => { await document.fonts.load('600 16px Inter'); await document.fonts.ready; });
    expect(await page.evaluate(() => document.fonts.check('600 16px Inter'))).toBe(true);
    await page.evaluate(() => {
        const botones = document.querySelector('.erp-barra-accion__botones');
        botones.innerHTML = '<a href="#c0" class="btn-erp-ghost">Cancelar</a><button type="button" class="btn-erp-primary whitespace-nowrap">Confirmar recepción</button>';
    });
    const [cancelar, accion] = await page.locator('.erp-barra-accion__botones > *').evaluateAll((els) => els.map((e) => {
        const r = e.getBoundingClientRect();
        return { top: Math.round(r.top), ancho: Math.round(r.width) };
    }));
    expect(cancelar.top).toBe(accion.top);
    expect(Math.min(cancelar.ancho, accion.ancho)).toBeGreaterThan(100);
});
