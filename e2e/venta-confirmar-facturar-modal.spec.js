// @ts-check
/**
 * «Facturar ahora» en «Revisar y confirmar»: el tipo de factura se elige en la página y «Confirmar y cobrar» confirma y
 * factura con un solo envío. Hasta diciembre de 2026 el tipo se pedía en un modal, y ese modal quedó inutilizable una vez
 * (staging, 2026-09-23): venta-create.js deshabilitaba también el botón que enviaba y su accionConfirmacion no viajaba. Se
 * protege lo mismo: el botón sigue habilitado y la acción y el tipo elegido llegan al servidor.
 */
const { test, expect } = require('playwright/test');
const { crearVenta, abrirVenta, CTA_PRIMARIO_VISIBLE } = require('./helpers');

test.use({ storageState: 'e2e/.auth/user.json' });

async function abrirParaConfirmar(page) {
    const id = await crearVenta(page);
    test.skip(!id, 'El entorno no expone cliente o producto con stock para QA.');
    await abrirVenta(page, String(id));
    await expect(page.locator('[data-paso="revisar"]')).toBeVisible(); // completa: abre directo en el último paso
    const facturar = page.locator('#chk-facturar');
    test.skip(await facturar.count() === 0, 'Sin permiso ventas.invoice en este entorno: la opción de facturar no se muestra.');
    return { id: String(id), facturar };
}

test('«Facturar ahora» viene marcado y el tipo de factura se elige en la página, sin diálogo', async ({ page }) => {
    const { facturar } = await abrirParaConfirmar(page);

    await expect(facturar).toBeChecked();
    await expect(page.getByLabel('Tipo de factura')).toHaveValue('B');
    await expect(page.locator('#modal-confirmar-facturar')).toHaveCount(0);

    await facturar.uncheck();
    await expect(page.getByLabel('Tipo de factura')).toBeHidden();
    await expect(page.locator('#rev-facturar-despues')).toBeVisible();
    await facturar.check();
    await expect(page.getByLabel('Tipo de factura')).toBeVisible();
    await expect(page.locator(CTA_PRIMARIO_VISIBLE)).toBeEnabled();
});

test('confirmar con «Facturar ahora» envía accionConfirmacion=confirmar-facturar con el tipo elegido y factura la venta', async ({ page }) => {
    const { id } = await abrirParaConfirmar(page);
    await page.getByLabel('Tipo de factura').selectOption({ label: 'C' });
    const tipoElegido = await page.getByLabel('Tipo de factura').inputValue();

    const envio = page.waitForRequest((req) => req.url().includes(`/Venta/Edit/${id}`) && req.method() === 'POST');
    await page.locator(CTA_PRIMARIO_VISIBLE).click();
    const datos = new URLSearchParams((await envio).postData() || '');
    expect(datos.getAll('accionConfirmacion')).toEqual(['confirmar-facturar']);
    expect(datos.getAll('tipoFactura')).toEqual([tipoElegido]);

    await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 20_000 });
    await expect(page.locator('main')).toContainText('Facturada');
});
