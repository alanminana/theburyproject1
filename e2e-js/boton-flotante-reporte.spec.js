// @ts-check
/**
 * B3: el botón flotante de reporte (_Layout, .floating-ticket-action) no puede tapar una barra de acciones al pie.
 *
 * El <main> deja 6rem libres al final, pero al desplazarse «Guardar borrador» (Mercado Libre) cruzaba la franja del
 * flotante: 9 de 117 posiciones con superposición a 1440. Ahora el flotante se aparta mientras hay un botón o enlace
 * debajo (floating-ticket-action.js) y el foco por teclado deja libre esa franja (scroll-padding-bottom, layout.css).
 * Sin app ni base: layout.css y el JS reales en una página sintética con la misma estructura (main con scroll propio).
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/boton-flotante-reporte.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => {
    const ruta = path.join(__dirname, '..', rel);
    return fs.existsSync(ruta) ? fs.readFileSync(ruta, 'utf8') : null;
};

const pagina = (contenido) => `<!doctype html>
<html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="/layout.css"></head>
<body style="margin:0">
<div style="display:flex;height:100vh;overflow:hidden">
  <aside style="width:248px;flex-shrink:0"></aside>
  <div style="flex:1;display:flex;flex-direction:column;overflow:hidden;min-width:0">
    <header style="height:64px;flex-shrink:0"></header>
    <main id="main-content" tabindex="-1" style="flex:1;overflow-y:auto;padding:2rem 2rem 6rem">
      <label>Título <input id="titulo"></label>
      ${contenido}
      <div class="pageacts" style="display:flex;justify-content:flex-end;gap:9px;margin-top:18px">
        <a href="#cancelar" id="cancelar" style="display:inline-block;padding:10px">Cancelar</a>
        <button type="submit" id="guardar" style="height:39px;width:159px">Guardar borrador</button>
      </div>
    </main>
  </div>
</div>
<button type="button" data-open-ticket-modal title="Reportar una incidencia o mejora" class="floating-ticket-action"
        style="position:fixed;bottom:1.5rem;right:1.5rem;z-index:40;width:54px;height:44px">!</button>
<script src="/floating-ticket-action.js" defer></script>
</body></html>`;

async function cargar(page, contenido = '<div style="height:1400px"></div>') {
    await page.route(`${ORIGIN}/**`, async (route) => {
        const nombre = new URL(route.request().url()).pathname.slice(1);
        if (nombre.endsWith('.css') || nombre.endsWith('.js')) {
            const cuerpo = leer(`wwwroot/${nombre.endsWith('.css') ? 'css' : 'js'}/${nombre}`);
            if (cuerpo === null) return route.fulfill({ status: 404, body: '' });
            return route.fulfill({ contentType: nombre.endsWith('.css') ? 'text/css' : 'text/javascript', body: cuerpo });
        }
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: pagina(contenido) });
    });
    await page.goto(`${ORIGIN}/`);
    await page.waitForLoadState('load');
}

/** Recorre todo el desplazamiento de <main> y mide «Guardar borrador» contra el flotante en cada posición. */
const recorrer = (page) => page.evaluate(async () => {
    const main = document.getElementById('main-content');
    const guardar = document.getElementById('guardar');
    const flotante = document.querySelector('.floating-ticket-action');
    const dosCuadros = () => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r)));
    const cruza = (a, b) => Math.min(a.right, b.right) > Math.max(a.left, b.left) && Math.min(a.bottom, b.bottom) > Math.max(a.top, b.top);
    const visible = () => getComputedStyle(flotante).display !== 'none' && getComputedStyle(flotante).visibility !== 'hidden';
    const res = { posiciones: 0, guardarVisible: 0, tapado: 0, apartado: 0, primerTapado: null };
    const max = main.scrollHeight - main.clientHeight;
    for (let t = 0; t <= max + 8; t += 8) {
        main.scrollTop = Math.min(t, max);
        await dosCuadros();
        res.posiciones++;
        const g = guardar.getBoundingClientRect(), m = main.getBoundingClientRect();
        if (g.top < m.top || g.bottom > m.bottom) continue;
        res.guardarVisible++;
        if (!visible()) { res.apartado++; continue; }
        if (cruza(g, flotante.getBoundingClientRect())) {
            res.tapado++;
            if (res.primerTapado === null) res.primerTapado = { scrollTop: main.scrollTop, guardar: [g.top, g.bottom] };
        }
    }
    main.scrollTop = max;
    await dosCuadros();
    res.visibleAlFinal = visible();
    return res;
});

test.describe('Botón flotante de reporte sobre la barra de acciones al pie', () => {
    test('1440: ninguna posición del desplazamiento deja «Guardar borrador» tapado; al final el flotante se ve', async ({ page }) => {
        await page.setViewportSize({ width: 1440, height: 900 });
        await cargar(page);

        const r = await recorrer(page);

        expect(r.guardarVisible).toBeGreaterThan(5); // Guardar entra en pantalla en el último tramo (pie de 6rem)
        expect(r.tapado, JSON.stringify(r.primerTapado)).toBe(0);
        expect(r.apartado).toBeGreaterThan(0); // el caso se ejercitó: Guardar cruzó la franja del flotante
        expect(r.visibleAlFinal).toBe(true);    // con la franja libre (pie de 6rem) vuelve a verse
    });

    test('1440: con Tab, «Guardar borrador» enfocado no queda tapado por el flotante (WCAG 2.4.11)', async ({ page }) => {
        await page.setViewportSize({ width: 1440, height: 900 });
        await cargar(page);

        // Caso real del defecto: Guardar ya entero en pantalla pero justo en la franja del flotante. El navegador no desplaza
        // al enfocar un elemento visible, así que el foco quedaba debajo del botón flotante.
        const bajoFlotante = await page.evaluate(async () => {
            const main = document.getElementById('main-content');
            const f = document.querySelector('.floating-ticket-action').getBoundingClientRect();
            const g = document.getElementById('guardar').getBoundingClientRect();
            main.scrollTop += g.top - (f.top + 2);
            await new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r)));
            const g2 = document.getElementById('guardar').getBoundingClientRect();
            return { guardar: [g2.top, g2.bottom], flotante: [f.top, f.bottom], mainAbajo: main.getBoundingClientRect().bottom };
        });
        expect(bajoFlotante.guardar[1]).toBeLessThanOrEqual(bajoFlotante.mainAbajo); // entero en pantalla

        await page.locator('#cancelar').focus(); // misma fila, fuera de la franja del flotante
        await page.keyboard.press('Tab');
        await expect(page.locator('#guardar')).toBeFocused();
        await page.evaluate(() => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r))));

        const m = await page.evaluate(() => {
            const g = document.getElementById('guardar').getBoundingClientRect();
            const el = document.querySelector('.floating-ticket-action');
            const f = el.getBoundingClientRect();
            const visible = getComputedStyle(el).visibility !== 'hidden';
            const cruza = Math.min(g.right, f.right) > Math.max(g.left, f.left) && Math.min(g.bottom, f.bottom) > Math.max(g.top, f.top);
            return { guardar: [g.top, g.bottom], flotante: [f.top, f.bottom], visible, cruza };
        });
        expect(m.visible && m.cruza, JSON.stringify(m)).toBe(false);
    });

    test('1440: las acciones de fila de una tabla no lo ocultan', async ({ page }) => {
        await page.setViewportSize({ width: 1440, height: 900 });
        const filas = Array.from({ length: 40 }, (_, i) =>
            `<tr style="height:48px"><td>Fila ${i}</td><td style="text-align:right"><button type="button">Editar</button></td></tr>`).join('');
        await cargar(page, `<table style="width:100%">${filas}</table>`);

        const estado = await page.evaluate(async () => {
            const main = document.getElementById('main-content');
            const flotante = document.querySelector('.floating-ticket-action');
            const ocultos = [];
            for (let t = 0; t < 1200; t += 24) {
                main.scrollTop = t;
                await new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r)));
                if (getComputedStyle(flotante).visibility === 'hidden') ocultos.push(t);
            }
            return ocultos;
        });
        expect(estado).toEqual([]);
    });

    test('1440: un campo o un encabezado plegable de ancho completo debajo no lo ocultan; con el foco en el campo, sí', async ({ page }) => {
        await page.setViewportSize({ width: 1440, height: 900 });
        await cargar(page, '<div style="height:1200px"></div><input id="ancho" style="display:block;width:100%;box-sizing:border-box;height:40px">'
            + '<div style="height:300px"></div><details><summary id="plegable" style="display:block;height:40px">Imágenes</summary><p>…</p></details>'
            + '<div style="height:1400px"></div>');

        const estado = () => page.evaluate(() => getComputedStyle(document.querySelector('.floating-ticket-action')).visibility);
        const dosCuadros = () => page.evaluate(() => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r))));
        const debajo = await page.evaluate(async () => {
            const main = document.getElementById('main-content');
            const f = document.querySelector('.floating-ticket-action').getBoundingClientRect();
            main.scrollTop += document.getElementById('ancho').getBoundingClientRect().top - (f.top + 2);
            await new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r)));
            const c = document.getElementById('ancho').getBoundingClientRect();
            return Math.min(c.right, f.right) > Math.max(c.left, f.left) && Math.min(c.bottom, f.bottom) > Math.max(c.top, f.top);
        });
        expect(debajo).toBe(true); // el campo cruza la franja del flotante
        expect(await estado()).toBe('visible'); // en un formulario largo el flotante no desaparece por cada campo

        await page.evaluate(() => document.getElementById('ancho').focus({ preventScroll: true }));
        await dosCuadros();
        expect(await estado()).toBe('hidden'); // el campo enfocado no queda debajo (WCAG 2.4.11)

        await page.evaluate(() => document.getElementById('ancho').blur());
        await dosCuadros();
        expect(await estado()).toBe('visible');

        // Encabezado plegable de ancho completo: el flotante solo cubriría su extremo derecho.
        await page.evaluate(async () => {
            const main = document.getElementById('main-content');
            const f = document.querySelector('.floating-ticket-action').getBoundingClientRect();
            main.scrollTop += document.getElementById('plegable').getBoundingClientRect().top - (f.top + 2);
        });
        await dosCuadros();
        expect(await estado()).toBe('visible');
    });

    test('1024: el flotante sigue oculto y nada cambia', async ({ page }) => {
        await page.setViewportSize({ width: 1024, height: 768 });
        await cargar(page);

        const r = await recorrer(page);
        const clase = await page.locator('.floating-ticket-action').getAttribute('class');

        expect(await page.locator('.floating-ticket-action').isVisible()).toBe(false);
        expect(r.tapado).toBe(0);
        expect(clase).not.toContain('is-apartado');
    });
});
