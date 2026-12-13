// @ts-check
/**
 * DEF-04 / DEF-23 — reglas de layout.css acotadas al encabezado de la aplicación y pestañas de Configuración
 * en una sola fila en pantallas angostas.
 *
 * Sin app ni base: carga layout.css y el CSS del partial reales en una página sintética.
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const ESTILO_PESTANAS = leer('Views/ConfiguracionPago/_ConfiguracionPagoTabs.cshtml')
    .match(/<style>([\s\S]*?)<\/style>/)[1].replace(/@@/g, '@');
const PESTANAS = Array.from({ length: 12 }, (_, i) =>
    `<a href="#" class="cfgpago-tab"${i === 7 ? ' aria-current="page"' : ''}>Sección ${i + 1}</a>`).join('');

const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<style>${leer('wwwroot/css/layout.css')}${ESTILO_PESTANAS} *{box-sizing:border-box} body{margin:0}</style></head><body>
<div id="erp-columna">
  <header id="app"><div>Título</div><div id="app-acciones"><button type="button">Menú</button></div></header>
  <main>
    <header id="pagina"><h1>Página</h1><div id="pagina-acciones" style="display:flex;flex-wrap:wrap">
      <button type="button" style="display:block;width:220px">Descargar PDF</button>
      <button type="button" style="display:block;width:220px">Imprimir</button></div></header>
    <nav class="cfgpago-tabs" aria-label="Configuración">${PESTANAS}</nav>
  </main>
</div></body></html>`;

test.beforeEach(async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.setContent(PAGINA);
});

const estilo = (page, selector, propiedad) =>
    page.locator(selector).evaluate((e, p) => getComputedStyle(e).getPropertyValue(p), propiedad);

test('el encabezado de la aplicación conserva sus reglas', async ({ page }) => {
    expect(await estilo(page, '#app', 'min-height')).toBe('64px');
    expect(await estilo(page, '#app-acciones', 'flex-shrink')).toBe('0');
    expect(await estilo(page, '#app button', 'display')).toMatch(/flex/);
});

test('un encabezado de página no hereda las reglas y no desborda', async ({ page }) => {
    expect(await estilo(page, '#pagina', 'min-height')).not.toBe('64px');
    expect(await estilo(page, '#pagina-acciones', 'flex-shrink')).toBe('1');
    expect(await estilo(page, '#pagina button >> nth=0', 'display')).toBe('block');
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
});

test('las pestañas de Configuración ocupan una sola fila en móvil', async ({ page }) => {
    const medidas = await page.locator('.cfgpago-tabs').evaluate((n) => ({
        alto: n.getBoundingClientRect().height, desplaza: n.scrollWidth > n.clientWidth,
    }));
    expect(medidas.alto).toBeLessThan(72);
    expect(medidas.desplaza).toBe(true);
});
