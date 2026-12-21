// @ts-check
/** Auditoría E2E focalizada del formulario de la venta (/Venta/Edit/{id}), sobre ventas creadas por la API. */
const { test, expect } = require('playwright/test');
const path = require('path');
const fs = require('fs');
const {
    crearVenta, abrirVenta, searchAndSelectClient, addProduct, addTwoDistinctProducts,
    setGlobalTipoPago, TIPO_PAGO, CTA_PRIMARIO_VISIBLE, irAlPaso, ORDEN_PASOS,
} = require('./helpers');

test.use({ storageState: 'e2e/.auth/user.json' });

const evidenceDir = path.join('qa-evidence', 'e2e', 'venta-functional-audit');
const matrix = [
    ['360x800', 360, 800], ['390x844', 390, 844], ['768x1024', 768, 1024],
    ['1080x720', 1080, 720], ['1280x720', 1280, 720], ['1366x768', 1366, 768],
    ['1600x900', 1600, 900], ['1920x1080', 1920, 1080], ['1920x1200', 1920, 1200],
];
const findings = [];

function ensureEvidence() { fs.mkdirSync(evidenceDir, { recursive: true }); }
async function capture(page, name) {
    ensureEvidence();
    const safe = name.replace(/[^a-z0-9_-]+/gi, '-').toLowerCase();
    const file = path.join(evidenceDir, `${safe}.png`);
    await page.screenshot({ path: file, fullPage: true });
    return file;
}
async function issue(page, title, severity, probableFile, detail) {
    const screenshot = await capture(page, `failure-${findings.length + 1}-${title}`);
    findings.push({ title, severity, probableFile, detail, screenshot });
}
async function observe(page, tag) {
    const result = await page.evaluate(() => ({
        overflow: document.documentElement.scrollWidth > document.documentElement.clientWidth + 1,
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
        active: document.activeElement?.id || document.activeElement?.getAttribute('aria-label') || document.activeElement?.tagName,
        duplicateConfirm: document.querySelectorAll('#btn-confirmar').length,
        sticky: [...document.querySelectorAll('*')].filter((el) => {
            const style = getComputedStyle(el);
            return (style.position === 'sticky' || style.position === 'fixed') && style.display !== 'none' && style.visibility !== 'hidden';
        }).map((el) => ({ id: el.id, cls: el.className?.toString().slice(0, 120), rect: el.getBoundingClientRect().toJSON() })),
    }));
    if (result.overflow) await issue(page, `overflow-${tag}`, 'Alta', 'wwwroot/css/venta-page-wizard.css', `scrollWidth ${result.scrollWidth} > viewport ${result.clientWidth}`);
    if (result.duplicateConfirm !== 1) await issue(page, `duplicated-confirm-${tag}`, 'Media', 'Views/Venta/_VentaWizardForm.cshtml', `#btn-confirmar aparece ${result.duplicateConfirm} veces.`);
    return result;
}
async function ventaNueva(page) {
    const id = await crearVenta(page);
    test.skip(!id, 'El entorno no expone cliente o producto con stock para QA.');
    return String(id);
}
/** Errores de consola y respuestas fallidas de la página, sin el ícono del sitio. */
function vigilar(page) {
    const consola = [];
    const respuestas = [];
    page.on('console', (msg) => { if (msg.type() === 'error') consola.push(msg.text()); });
    page.on('response', (res) => { if (res.status() >= 400 && !/favicon/i.test(res.url())) respuestas.push(`${res.status()} ${res.url()}`); });
    return { consola, respuestas };
}

test.afterAll(() => {
    ensureEvidence();
    fs.writeFileSync(path.join(evidenceDir, 'findings.json'), JSON.stringify(findings, null, 2));
});

test('Completar: faltantes, cliente, productos, descuento, pago, crédito, documentación y guardado', async ({ page }) => {
    const { consola, respuestas } = vigilar(page);
    const id = await ventaNueva(page);
    await abrirVenta(page, id, 'productos');

    // Sin cliente ni productos «Continuar» no avanza: marca cada campo y lo dice sobre los botones.
    await page.locator('#btn-limpiar-cliente').click();
    await page.locator('.btn-eliminar-detalle').click();
    await page.locator(CTA_PRIMARIO_VISIBLE).click();
    await expect(page.locator('[data-paso="productos"]')).toBeVisible();
    await expect(page.locator('#wizard-feedback')).toBeVisible();
    await expect(page.locator('#input-buscar-cliente')).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('#input-buscar-cliente')).toBeFocused();
    await expect(page.locator('#input-buscar-producto')).toHaveAttribute('aria-invalid', 'true');
    await capture(page, 'faltantes');

    expect(await searchAndSelectClient(page), 'cliente de QA').toBeTruthy();
    await expect(page.locator('#hdn-cliente-id')).not.toHaveValue('');
    await expect(page.locator('#info-cliente')).toBeVisible();

    const productos = await addTwoDistinctProducts(page);
    test.skip(!productos, 'El entorno no expone dos productos con stock para QA.');
    await expect(page.locator('#tbody-detalles tr')).toHaveCount(2);
    await expect(page.locator('#wizard-feedback')).toBeHidden(); // ya no falta nada

    const cantidad = page.locator('#tbody-detalles [data-quantity-input]').first();
    await cantidad.fill('2');
    await cantidad.press('Tab');
    await expect(cantidad).toHaveValue('2');
    await cantidad.fill('0');
    await cantidad.press('Tab');
    await expect(cantidad).toHaveValue('2');

    // Volver a agregar el mismo producto con descuento: el descuento llega al detalle y al total.
    await page.locator('#input-buscar-producto').fill(productos[0].nombre.slice(0, 12));
    await page.locator('#dropdown-productos [data-id]').first().click();
    await expect(page.locator('#panel-agregar-producto')).toBeVisible();
    await page.locator('#txt-cantidad').fill('2');
    await page.locator('#txt-descuento-item').fill('10');
    await page.locator('#btn-agregar-producto').click();
    await expect(page.locator('#tbody-detalles')).toContainText('10%');
    await expect(page.locator('#total-descuento')).not.toContainText('$0,00');

    const filas = await page.locator('#tbody-detalles tr').count();
    await page.locator('.btn-eliminar-detalle').last().click();
    await expect(page.locator('#tbody-detalles tr')).toHaveCount(filas - 1);

    await irAlPaso(page, 'pago');
    await setGlobalTipoPago(page, TIPO_PAGO.Efectivo);
    await expect(page.locator('#step-panel-credito')).toBeHidden();

    // Crédito personal se resuelve dentro de «Forma de pago»: al elegirlo se revisa solo.
    await page.route('**/api/ventas/PrevalidarCredito*', (route) => route.fulfill({
        contentType: 'application/json',
        body: JSON.stringify({
            resultado: 2, colorBadge: 'danger', textoEstado: 'Documentación pendiente',
            limiteCredito: 100000, creditoUtilizado: 0, cupoDisponible: 100000,
            documentacionCompleta: false, documentosFaltantes: ['DNI'], documentosVencidos: [], motivos: []
        })
    }));
    await page.locator('#select-tipo-pago').selectOption(TIPO_PAGO.CreditoPersonal);
    await expect(page.locator('#step-panel-credito')).toBeVisible();
    await expect(page.locator('#panel-resultado-verificacion')).toBeVisible();
    // Sin las cuotas no se avanza, y se dice qué falta.
    await page.locator(CTA_PRIMARIO_VISIBLE).click();
    await expect(page.locator('#wizard-feedback')).toContainText('cuotas');
    await expect(page.locator('[data-paso="pago"]')).toBeVisible();

    // Diálogo de documentación en celular y al 200 %: foco adentro, fondo inactivo, Escape cierra y el foco vuelve.
    await page.setViewportSize({ width: 390, height: 844 });
    await page.evaluate(() => { document.body.style.zoom = '2'; });
    const abrirDocumentacion = page.locator('#btn-cargar-documentacion');
    const dialogo = page.getByRole('dialog', { name: 'Cargar documentación' });
    await abrirDocumentacion.click();
    await expect(dialogo).toBeVisible();
    expect(await dialogo.evaluate((d) => d.matches(':modal') && d.contains(document.activeElement))).toBe(true);
    await expect(page.locator('#select-tipo-pago').click({ timeout: 500 })).rejects.toThrow();
    await page.keyboard.press('Escape');
    await expect(dialogo).toBeHidden();
    await expect(abrirDocumentacion).toBeFocused();
    await page.evaluate(() => { document.body.style.zoom = ''; });
    await page.setViewportSize({ width: 1366, height: 768 });
    await page.unroute('**/api/ventas/PrevalidarCredito*');

    await page.locator('#select-tipo-pago').selectOption(TIPO_PAGO.Efectivo);
    await expect(page.locator('#step-panel-credito')).toBeHidden();
    await observe(page, 'antes-de-guardar');

    await irAlPaso(page, 'revisar');
    // El total del resumen es el del servidor: el mismo que queda guardado.
    const total = ((await page.locator('#venta-resumen-total').textContent()) ?? '').replace(/\s/g, '');
    await page.locator('#btn-guardar-sin-confirmar').click();
    await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 20_000 });
    expect(((await page.locator('main').textContent()) ?? '').replace(/\s/g, '')).toContain(total);
    await capture(page, 'guardada');

    if (consola.length) await issue(page, 'completar-consola', 'Media', 'wwwroot/js/venta-create.js', consola.join('\n'));
    if (respuestas.length) await issue(page, 'completar-respuestas', 'Media', 'wwwroot/js/venta-create.js', respuestas.join('\n'));
    expect(consola).toEqual([]);
    expect(respuestas).toEqual([]);
});

test('Editar: anchos y ampliación, cambio de producto y confirmación', async ({ page }) => {
    test.setTimeout(150_000);
    const { consola, respuestas } = vigilar(page);
    const id = await ventaNueva(page);

    // Los anchos van ANTES de confirmar: una venta confirmada ya no se edita.
    for (const [name, width, height] of matrix) {
        await page.setViewportSize({ width, height });
        await abrirVenta(page, id, ORDEN_PASOS[matrix.findIndex((m) => m[0] === name) % ORDEN_PASOS.length]);
        await observe(page, `edit-${name}`);
        await capture(page, `edit-${name}`);
        for (const zoom of [1.25, 1.5, 2]) {
            await page.evaluate((factor) => { document.body.style.zoom = String(factor); }, zoom);
            await observe(page, `edit-${name}-zoom-${zoom * 100}`);
            await page.evaluate(() => { document.body.style.zoom = ''; });
        }
    }
    await page.setViewportSize({ width: 1366, height: 768 });
    await abrirVenta(page, id, 'productos');
    await page.locator('.btn-eliminar-detalle').first().click();
    await expect(page.locator('#tbody-detalles tr')).toHaveCount(0);
    expect(await addProduct(page, 'an'), 'producto de QA con stock').toBeTruthy();
    await irAlPaso(page, 'pago');
    await setGlobalTipoPago(page, TIPO_PAGO.Efectivo);
    await irAlPaso(page, 'revisar');
    // Este recorrido confirma sin facturar.
    const facturar = page.locator('#chk-facturar');
    if (await facturar.count()) await facturar.uncheck();
    await page.locator(CTA_PRIMARIO_VISIBLE).click();
    await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 20_000 });
    await capture(page, 'edit-saved');

    if (consola.length) await issue(page, 'edit-consola', 'Media', 'wwwroot/js/venta-create.js', consola.join('\n'));
    if (respuestas.length) await issue(page, 'edit-respuestas', 'Media', 'wwwroot/js/venta-create.js', respuestas.join('\n'));
    expect(findings.filter((f) => /^(overflow|duplicated)/.test(f.title))).toEqual([]);
});

test('Un error al buscar clientes no traba la pantalla', async ({ page }) => {
    const id = await ventaNueva(page);
    await abrirVenta(page, id, 'productos');
    await page.route(/.*Buscar(Clientes|Productos).*/, (route) => route.fulfill({ status: 503, contentType: 'application/json', body: '{"error":"QA simulated outage"}' }));
    await page.locator('#btn-limpiar-cliente').click();
    await page.locator('#input-buscar-cliente').fill('an');
    await page.waitForTimeout(900);
    // Lo dice (si no, parecería que el cliente no existe) y se puede seguir escribiendo.
    await expect(page.locator('#dropdown-clientes')).toContainText('No se pudo buscar');
    await expect(page.locator('#input-buscar-cliente')).toBeEnabled();
    await expect(page.locator('#input-buscar-cliente')).toHaveValue('an');
    await capture(page, 'error-de-busqueda');
    await page.unrouteAll({ behavior: 'ignoreErrors' });
});
