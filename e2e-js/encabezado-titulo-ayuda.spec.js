// @ts-check
/**
 * Encabezado de la aplicación — con «¿Cómo funciona?» a la vista, el título de la pantalla se sigue leyendo.
 * Por debajo de 1024 px el menú es un cajón y ese título es el único nombre del módulo.
 *
 * Sin app ni base: el <header> sale de _Layout.cshtml con todas las acciones permitidas y el CSS global real.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js encabezado-titulo-ayuda
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const archivo = (rel) => path.join(__dirname, '..', rel);
const LAYOUT = fs.readFileSync(archivo('Views/Shared/_Layout.cshtml'), 'utf8').replace(/\r\n/g, '\n');

const ENCABEZADO = LAYOUT.match(/<header class="h-16[\s\S]*?<\/header>/)[0]
    .replace(/@\*[\s\S]*?\*@/g, '')
    .replace(/@\{[\s\S]*?\n\s{20}\}/g, '')
    .replace(/^\s*(@await .*|@(if|foreach)\b.*|else|\{|\})\s*$/gm, '')
    .replace(/@ViewData\["Title"\]/, '<!--titulo-->')
    .replace(/@\(User\.Identity[^<]*/g, 'admin')
    .replace(/@roleDisplay/g, 'SuperAdmin')
    .replace(/(data-ayuda-encabezado) hidden/, '$1');
// Los CSS globales y el <body>, tal como los pide el layout; las fuentes del proyecto dan los anchos reales en cualquier sistema.
const ESTILOS = [...LAYOUT.replace(/@if \(esInventario\)\s*\{[\s\S]*?\n    \}/, '').matchAll(/<link rel="stylesheet" href="~(\/css\/[\w-]+\.css)"/g)]
    .map(([, ruta]) => `<link rel="stylesheet" href="${ruta}">`).join('');
const CUERPO = LAYOUT.match(/<body class="[^"@]*"/)[0];

const pagina = (titulo) => `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="icon" href="data:,">${ESTILOS}
<style>/* Desde 1024 px la barra lateral está fija y le quita su ancho al encabezado. */
@media (min-width:1024px){body{padding-left:var(--layout-sidebar-width)}}</style></head>
${CUERPO}>${ENCABEZADO.replace('<!--titulo-->', titulo)}</body></html>`;

for (const [ancho, titulo] of /** @type {[number, string][]} */ ([
    [320, 'Tesorería'], [768, 'Registrar anticipo a proveedor'], [1024, 'Registrar anticipo a proveedor'],
])) {
    test(`a ${ancho} px «${titulo}» entra entero junto a «¿Cómo funciona?»`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: 800 });
        await page.route(`${ORIGIN}/**`, (route) => {
            const { pathname } = new URL(route.request().url());
            return pathname === '/'
                ? route.fulfill({ contentType: 'text/html', body: pagina(titulo) })
                : route.fulfill({ path: archivo('wwwroot' + pathname) });
        });
        await page.goto(`${ORIGIN}/`);
        await page.evaluate(() => document.fonts.ready);
        await expect(page.getByRole('button', { name: '¿Cómo funciona?' })).toBeVisible();
        const medida = await page.locator('[data-page-title]').evaluate((e) => ({ visto: e.clientWidth, necesita: e.scrollWidth }));
        expect(medida.necesita).toBeLessThanOrEqual(medida.visto);
        expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(ancho);
    });
}
