// @ts-check
/**
 * DEF-04 / DEF-23 — reglas de layout.css acotadas al encabezado de la aplicación y pestañas de Configuración
 * todas a la vista en pantallas angostas.
 *
 * Sin app ni base: carga las hojas reales en una página sintética.
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const ESTILO_PESTANAS = ['palette', 'theme-ml', 'modulo-tabs', 'erp-legible', 'configuracion-general'].map((h) => leer(`wwwroot/css/${h}.css`)).join('');
const PESTANAS = ['Ventas y cobros', 'Dólar', 'Créditos y mora', 'Datos y documentos'].map((t, i) =>
    `<a href="#" class="modulo-tab"${i === 2 ? ' aria-current="page"' : ''}>${t}</a>`).join('');

const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<style>${leer('wwwroot/css/layout.css')}${ESTILO_PESTANAS} *{box-sizing:border-box} body{margin:0}</style></head><body>
<div id="erp-columna">
  <header id="app"><div>Título</div><div id="app-acciones"><button type="button">Menú</button></div></header>
  <main>
    <header id="pagina"><h1>Página</h1><div id="pagina-acciones" style="display:flex;flex-wrap:wrap">
      <button type="button" style="display:block;width:220px">Descargar PDF</button>
      <button type="button" style="display:block;width:220px">Imprimir</button></div></header>
    <div class="cfg-page"><div class="modulo-barra"><nav class="modulo-tabs" aria-label="Configuración">${PESTANAS}</nav></div></div>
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

test('los cuatro grupos de Configuración se ven enteros en móvil, sin desplazar la barra', async ({ page }) => {
    const medidas = await page.locator('.modulo-tabs').evaluate((n) => ({
        desplaza: n.scrollWidth > n.clientWidth,
        filas: new Set(Array.from(n.children, (t) => Math.round(t.getBoundingClientRect().top))).size,
        chicos: Array.from(n.children).filter((t) => t.getBoundingClientRect().height < 44 || parseFloat(getComputedStyle(t).fontSize) < 16).length,
    }));
    expect(medidas).toEqual({ desplaza: false, filas: 2, chicos: 0 });
});

test('las pestañas miden lo mismo antes y después de que llegue la fuente de iconos', async ({ page }) => {
    // Sin la fuente, el nombre del icono se ve como texto: si ensancha la fila, modulo-tabs.js centra la pestaña equivocada.
    await page.locator('.modulo-tab').evaluateAll((tabs) => tabs.forEach((t) =>
        t.insertAdjacentHTML('afterbegin', '<span class="material-symbols-outlined" aria-hidden="true">running_with_errors</span>')));
    const iconos = await page.locator('.modulo-tab .material-symbols-outlined').evaluateAll((es) =>
        es.map((e) => Math.round(e.getBoundingClientRect().width - parseFloat(getComputedStyle(e).fontSize))));
    expect(iconos).toEqual(Array(4).fill(0));
});

const FILA_PRODUCTO = `<tr><td class="inv-col-check"><input type="checkbox" class="inv-check" aria-label="Seleccionar"></td>
<th scope="row" class="inv-cell-producto"><div class="inv-producto"><button type="button" class="inv-icon-btn inv-star" aria-label="Destacar"></button>
<div class="inv-producto__texto"><p class="inv-producto__nombre"><a href="#">Producto de prueba</a></p><p class="inv-producto__meta">COD-1 · Marca · Categoría</p></div></div></th>
<td data-label="Stock"><span class="inv-pill">12345 disponibles</span></td>
<td data-label="Precio vigente" class="inv-col-num"><p class="inv-importe">$ 12.345.678,90</p><p class="inv-sub" data-ref-usd>Ref. US$ 12.345.678,90</p>
<p class="inv-sub">Lista mayorista · base $ 12.345.678,90 · 100,0%</p></td>
<td data-label="Comisión" class="inv-col-num"><button type="button" class="inv-quiet-btn">100,00%</button></td>
<td class="inv-col-actions"><div class="inv-row-actions"><button type="button" class="inv-icon-btn" aria-label="Editar"><span class="sr-only">Editar</span></button></div></td></tr>`;

for (const ancho of [320, 390]) {
    test(`Inventario a ${ancho} px: los importes de ocho cifras entran enteros en la tarjeta`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: 800 });
        await page.setContent(`<!doctype html><html lang="es"><head><meta name="viewport" content="width=device-width, initial-scale=1">
            <style>${leer('wwwroot/css/tailwind.css')}${leer('wwwroot/css/inventario-pantallas.css')}</style></head>
            <body style="margin:0;font-family:Arial,sans-serif"><main style="padding:16px"><div class="inv-table-wrap"><table class="inv-table inv-table--productos"><thead><tr><th>Producto</th></tr></thead>
            <tbody>${FILA_PRODUCTO}</tbody></table></div></main></body></html>`);

        const medidas = await page.locator('.inv-importe, [data-ref-usd], .inv-quiet-btn').evaluateAll((es) => es.map((e) => {
            const texto = document.createRange();
            texto.selectNodeContents(e);
            const celda = /** @type {Element} */ (e.closest('td')).getBoundingClientRect();
            return { lineas: texto.getClientRects().length, sale: Math.max(0, Math.round(texto.getBoundingClientRect().right - celda.right)) };
        }));
        expect(medidas).toEqual(Array(3).fill({ lineas: 1, sale: 0 }));

        const precio = await page.locator('[data-label="Precio vigente"]').boundingBox();
        const comision = await page.locator('[data-label="Comisión"]').boundingBox();
        const seTocan = precio.x < comision.x + comision.width && comision.x < precio.x + precio.width
            && precio.y < comision.y + comision.height && comision.y < precio.y + precio.height;
        expect(seTocan).toBe(false);
    });
}

// Tanda de permisos de dólares (L4): con la columna «Equivalente US$», el equivalente comparte la fila del precio en la tarjeta.
const FILA_CON_EQUIVALENTE = FILA_PRODUCTO.replace('<td data-label="Comisión"',
    '<td data-label="Equivalente US$" class="inv-col-num inv-col-equivalente"><p class="inv-importe">US$ 8.724,68</p></td><td data-label="Comisión"');

for (const ancho of [320, 390, 600]) {
    test(`Inventario a ${ancho} px con equivalente US$: precio, equivalente y comisión no se pisan`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: 800 });
        await page.setContent(`<!doctype html><html lang="es"><head><meta name="viewport" content="width=device-width, initial-scale=1">
            <style>${leer('wwwroot/css/tailwind.css')}${leer('wwwroot/css/inventario-pantallas.css')}</style></head>
            <body style="margin:0;font-family:Arial,sans-serif"><main style="padding:16px"><div class="inv-table-wrap"><table class="inv-table inv-table--productos inv-table--con-equivalente"><thead><tr><th>Producto</th></tr></thead>
            <tbody>${FILA_CON_EQUIVALENTE}</tbody></table></div></main></body></html>`);

        const lineas = await page.locator('.inv-importe').evaluateAll((es) => es.map((e) => {
            const texto = document.createRange();
            texto.selectNodeContents(e);
            return texto.getClientRects().length;
        }));
        expect(lineas).toEqual([1, 1]);

        const cajas = await Promise.all(['Precio vigente', 'Equivalente US$', 'Comisión'].map((r) => page.locator(`[data-label="${r}"]`).boundingBox()));
        const seTocan = (a, b) => a.x < b.x + b.width && b.x < a.x + a.width && a.y < b.y + b.height && b.y < a.y + a.height;
        expect([seTocan(cajas[0], cajas[1]), seTocan(cajas[0], cajas[2]), seTocan(cajas[1], cajas[2])]).toEqual([false, false, false]);
        expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    });
}

test('Inventario: el texto para lectores de una tabla que se desplaza no ensancha la página', async ({ page }) => {
    await page.setViewportSize({ width: 800, height: 600 });
    await page.setContent(`<!doctype html><html lang="es"><head><style>${leer('wwwroot/css/tailwind.css')}${leer('wwwroot/css/inventario-pantallas.css')}</style></head>
        <body style="margin:0"><div id="main" style="overflow:auto;position:relative"><div class="inv-table-wrap"><table class="inv-table" style="min-width:1400px"><tbody><tr>
        <td>Producto</td><td style="text-align:right">$ 1,00<span class="sr-only">Detalle para lectores</span></td></tr></tbody></table></div></div></body></html>`);
    const main = await page.locator('#main').evaluate((e) => e.scrollWidth - e.clientWidth);
    expect(main).toBe(0);
});

test('la pestaña de módulo que recibe el foco del teclado se ve entera', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 800 });
    const enlaces = ['Resumen', 'Movimientos', 'Cuentas por pagar', 'Conciliación', 'Configuración'].map((t) => `<a class="modulo-tab" data-modulo-tab href="#">${t}</a>`).join('');
    await page.setContent(`<!doctype html><html lang="es"><head><meta name="viewport" content="width=device-width, initial-scale=1">
        <style>${leer('wwwroot/css/tailwind.css')}${leer('wwwroot/css/modulo-tabs.css')}</style></head><body style="margin:0;font-family:Arial,sans-serif">
        <nav data-modulo-tabs style="display:flex;overflow-x:auto;white-space:nowrap">${enlaces}</nav><script>${leer('wwwroot/js/modulo-tabs.js')}</script></body></html>`);
    for (let i = 0; i < 5; i++) {
        await page.keyboard.press('Tab');
        const cortado = await page.evaluate(() => {
            const pestaña = document.activeElement.getBoundingClientRect();
            const barra = document.querySelector('[data-modulo-tabs]').getBoundingClientRect();
            return Math.round(Math.max(0, barra.left - pestaña.left, pestaña.right - barra.right));
        });
        expect(cortado, `pestaña ${i + 1}`).toBe(0);
    }
});
