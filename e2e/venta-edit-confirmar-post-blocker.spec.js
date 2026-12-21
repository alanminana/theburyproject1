// @ts-check
/**
 * Regresión BLOCKER staging 2026-09-23: `accionConfirmacion` no viajaba en el envío final de Venta/Edit y el servidor caía en
 * «sólo guardar»: ninguna venta podía confirmarse, facturarse ni descontar stock desde el formulario.
 *
 * Causa: venta-create.js deshabilitaba todos los button[type="submit"] dentro de su propio handler de "submit", incluido el
 * que lo había disparado (event.submitter), y el navegador lo excluye del form-data al serializar. Desde entonces el botón
 * que envía nunca se deshabilita. Se verifica el cuerpo real del POST y lo que hace el servidor con él.
 */
const { test, expect } = require('playwright/test');
const { crearVenta, abrirVenta, CTA_PRIMARIO_VISIBLE } = require('./helpers');

test.use({ storageState: 'e2e/.auth/user.json' });

async function abrirPresupuesto(page) {
    const id = await crearVenta(page);
    test.skip(!id, 'El entorno no expone cliente o producto con stock para QA.');
    await abrirVenta(page, String(id));
    return String(id);
}

/** «Facturar ahora» viene marcado; estos casos son los de confirmar o guardar SIN facturar. */
async function noFacturar(page) {
    const facturar = page.locator('#chk-facturar');
    if (await facturar.count()) await facturar.uncheck();
}

/** Toca `boton`, espera la redirección al detalle y devuelve los envíos a /Venta/Edit/{id}. */
async function enviar(page, id, tocar) {
    /** @type {URLSearchParams[]} */
    const envios = [];
    page.on('request', (req) => {
        if (req.url().includes(`/Venta/Edit/${id}`) && req.method() === 'POST') envios.push(new URLSearchParams(req.postData() || ''));
    });
    await tocar();
    await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 20_000 });
    return envios;
}

test('«Confirmar y cobrar» envía accionConfirmacion y la venta queda confirmada', async ({ page }) => {
    const id = await abrirPresupuesto(page);
    await noFacturar(page);

    const envios = await enviar(page, id, () => page.locator(CTA_PRIMARIO_VISIBLE).click());
    expect(envios.map((e) => e.getAll('accionConfirmacion'))).toEqual([['confirmar']]);
    await expect(page.locator('main')).toContainText('Confirmada');

    // Una venta confirmada ya no se edita: no hay forma de volver a confirmarla ni de descontar stock dos veces por acá.
    await page.goto(`/Venta/Edit/${id}`, { waitUntil: 'domcontentloaded' });
    await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 10_000 });
});

test('dos clics seguidos en «Confirmar y cobrar» hacen un solo envío', async ({ page }) => {
    const id = await abrirPresupuesto(page);
    await noFacturar(page);

    const envios = await enviar(page, id, () => page.locator(CTA_PRIMARIO_VISIBLE).dblclick());
    expect(envios).toHaveLength(1);
});

test('«Guardar sin confirmar» guarda y la venta sigue sin confirmar', async ({ page }) => {
    const id = await abrirPresupuesto(page);

    const envios = await enviar(page, id, () => page.locator('#btn-guardar-sin-confirmar').click());
    expect(envios.map((e) => e.getAll('accionConfirmacion'))).toEqual([['guardar']]);

    await abrirVenta(page, id); // sigue siendo editable
    await expect(page.locator('#btn-confirmar')).toBeVisible();
});
