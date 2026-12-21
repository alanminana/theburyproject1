// @ts-check
/** Completar o editar una venta: los cuatro pasos entran en cada ancho y se recorren con el teclado. */
const { test, expect } = require('playwright/test');
const { crearVenta, abrirVenta, irAlPaso, ORDEN_PASOS, CTA_PRIMARIO_VISIBLE } = require('./helpers');

const VIEWPORTS = [
    { name: '360x800', width: 360, height: 800 },
    { name: '390x844', width: 390, height: 844 },
    { name: '768x1024', width: 768, height: 1024 },
    { name: '1080x720', width: 1080, height: 720 },
    { name: '1280x720', width: 1280, height: 720 },
    { name: '1366x768', width: 1366, height: 768 },
    { name: '1600x900', width: 1600, height: 900 },
    { name: '1920x1080', width: 1920, height: 1080 },
    { name: '1920x1200', width: 1920, height: 1200 },
];

test.use({ storageState: 'e2e/.auth/user.json' });

/** Una sola venta para todo el archivo: ningún caso la guarda. @type {string|null|undefined} */
let ventaId;

test.describe('Completar o editar una venta: accesibilidad y anchos', () => {
    test.beforeEach(async ({ page }) => {
        if (ventaId === undefined) ventaId = await crearVenta(page);
        test.skip(!ventaId, 'El entorno no expone cliente o producto con stock para QA.');
    });

    for (const viewport of VIEWPORTS) {
        test(`los cuatro pasos entran sin desborde en ${viewport.name}`, async ({ page }) => {
            await page.setViewportSize({ width: viewport.width, height: viewport.height });
            await abrirVenta(page, String(ventaId), 'productos');

            for (const paso of ORDEN_PASOS) {
                await irAlPaso(page, paso);
                // La acción principal, el total y el indicador se ven siempre, sin desplazar la página.
                const principal = page.locator(CTA_PRIMARIO_VISIBLE);
                await expect(principal, `una sola acción principal en ${paso}`).toHaveCount(1);
                await expect(principal).toBeInViewport({ ratio: 1 });
                await expect(page.locator('#venta-resumen-total')).toBeInViewport({ ratio: 1 });
                await expect(page.locator('[data-step][aria-current="step"]')).toHaveAttribute('data-step', paso);

                const desborde = await page.evaluate(() => {
                    const main = /** @type {HTMLElement} */ (document.getElementById('main-content'));
                    return Math.max(document.documentElement.scrollWidth - window.innerWidth, main.scrollWidth - main.clientWidth);
                });
                expect(desborde, `desborde horizontal en ${paso}`).toBeLessThanOrEqual(1);
            }
        });
    }

    test('el indicador marca el paso abierto y la documentación del crédito es un diálogo con nombre', async ({ page }) => {
        await abrirVenta(page, String(ventaId), 'pago');
        await expect(page.locator('[data-step][aria-current="step"]')).toHaveCount(1);
        await expect(page.getByRole('navigation', { name: 'Pasos de la venta' }).getByRole('button')).toHaveCount(4);
        const documentacion = page.locator('dialog#modal-documentacion');
        await expect(documentacion).toHaveAttribute('aria-labelledby', 'modal-documentacion-titulo');
        await expect(page.locator('#modal-documentacion-titulo')).toHaveCount(1);
    });

    test('«Continuar» y «Volver» recorren los pasos con el teclado y el foco va al título de cada uno', async ({ page }) => {
        await abrirVenta(page, String(ventaId), 'productos');
        const tituloEnfocado = (/** @type {string} */ paso) => expect(page.locator(`#paso-${paso}-titulo`)).toBeFocused();

        for (const paso of ORDEN_PASOS.slice(1)) {
            await page.getByRole('button', { name: 'Continuar', exact: true }).focus();
            await page.keyboard.press('Enter');
            await expect(page.locator(`[data-paso="${paso}"]`)).toBeVisible();
            await tituloEnfocado(paso);
        }
        for (const paso of ORDEN_PASOS.slice(0, -1).reverse()) {
            await page.getByRole('button', { name: 'Volver', exact: true }).focus();
            await page.keyboard.press('Enter');
            await expect(page.locator(`[data-paso="${paso}"]`)).toBeVisible();
            await tituloEnfocado(paso);
        }
        await expect(page.getByRole('button', { name: 'Volver', exact: true })).toBeHidden();
    });

    test('Enter en un campo no cambia de paso ni envía la venta', async ({ page }) => {
        const envios = [];
        page.on('request', (r) => { if (r.method() === 'POST' && /\/Venta\/Edit\//.test(r.url())) envios.push(r.url()); });
        for (const [paso, campo] of [['productos', '#FechaVenta'], ['revisar', '#chk-facturar']]) {
            await abrirVenta(page, String(ventaId), paso);
            if (!(await page.locator(campo).count())) continue; // sin permiso de facturar no hay casilla
            await page.locator(campo).focus();
            await page.keyboard.press('Enter');
            await expect(page.locator(`[data-paso="${paso}"]`)).toBeVisible();
        }
        expect(envios).toEqual([]);
    });
});
