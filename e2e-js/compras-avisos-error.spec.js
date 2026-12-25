// @ts-check
/**
 * H-07 (propuesta de Proveedores, Órdenes de compra, CxP y Tesorería, 2026-12-25): en Proveedores y Órdenes de compra los
 * errores se borraban solos a los 4-5 s porque los scripts del módulo llamaban a TheBury.autoDismissToasts (shared-ui.js),
 * que descarta todos los avisos de la página. Ahora, con un error (o una advertencia) a la vista, esos scripts no lo llaman;
 * el aviso de éxito se sigue retirando solo.
 *
 * Sin app ni base: el markup de los avisos sale de las vistas reales y el JS es el real, con el reloj simulado.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js compras-avisos-error
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const leer = (rel) => fs.readFileSync(path.join(RAIZ, rel), 'utf8');

/** Bloque `@if (TempData["<clave>"] ...) { ... }` de la vista, con el mensaje en lugar de la expresión Razor. */
function aviso(vista, clave, mensaje) {
    const texto = leer(vista);
    const inicio = texto.search(new RegExp(`@if \\(TempData\\["${clave}"\\]`));
    if (inicio < 0) throw new Error(`No se encontró el aviso ${clave} en ${vista}`);
    const abre = texto.indexOf('<div', inicio);
    const cierra = texto.indexOf('</div>', abre) + '</div>'.length;
    return texto.slice(abre, cierra).replace(/@TempData\["\w+"\]|@successMsg|@errorMsg/g, mensaje);
}

async function montar(page, cuerpo, scripts) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.clock.install();
    const tags = scripts.map((s) => `<script src="/${s}"></script>`).join('');
    await page.route(`${ORIGIN}/**`, (route) => {
        const ruta = new URL(route.request().url()).pathname;
        if (ruta === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8',
                body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>${cuerpo}${tags}</body></html>`,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; img-src data:" },
            });
        }
        return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: leer(`wwwroot/js${ruta}`) });
    });
    await page.goto(`${ORIGIN}/`);
    return errores;
}

const PAGINAS = [
    {
        nombre: 'Órdenes de compra, listado',
        vista: 'Views/OrdenCompra/Index_tw.cshtml',
        scripts: ['shared-ui.js', 'ordencompra-index.js'],
        persistentes: ['Error'],
    },
    {
        nombre: 'Órdenes de compra, ficha',
        vista: 'Views/OrdenCompra/Details_tw.cshtml',
        scripts: ['shared-ui.js', 'ordencompra-details.js'],
        persistentes: ['Error'],
    },
    {
        nombre: 'Proveedores, listado',
        vista: 'Views/Proveedor/Index_tw.cshtml',
        scripts: ['shared-ui.js', 'proveedor-module.js', 'proveedor-index.js'],
        persistentes: ['Error', 'Warning'],
    },
];

for (const { nombre, vista, scripts, persistentes } of PAGINAS) {
    for (const clave of persistentes) {
        test(`${nombre}: el aviso ${clave} no se borra solo`, async ({ page }) => {
            const mensaje = `Mensaje de ${clave} para leer con calma`;
            const errores = await montar(page, aviso(vista, clave, mensaje), scripts);
            await expect(page.getByText(mensaje)).toBeVisible();
            await page.clock.runFor(15_000);
            await expect(page.getByText(mensaje)).toBeVisible();
            expect(errores).toEqual([]);
        });
    }

    test(`${nombre}: el aviso de éxito se sigue retirando solo`, async ({ page }) => {
        const mensaje = 'Guardado correctamente';
        const errores = await montar(page, aviso(vista, 'Success', mensaje), scripts);
        await expect(page.getByText(mensaje)).toBeVisible();
        await page.clock.runFor(7_000);
        await expect(page.getByText(mensaje)).toHaveCount(0);
        expect(errores).toEqual([]);
    });
}
