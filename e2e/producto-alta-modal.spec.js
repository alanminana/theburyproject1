// @ts-check
/**
 * Alta de producto desde el modal del Catálogo, contra la app real (P0-1, auditoría de frontend 2026-12-18):
 *   - el modal calcula el costo real (compra con IVA + envío + percepciones + otros gastos) y el servidor guarda ese costo;
 *   - el aviso de éxito aparece en la región compartida de avisos (P0-4);
 *   - editar después solo la descripción conserva el costo guardado (el defecto original lo dejaba en 0).
 *
 * El spec crea su propia categoría y marca (AJAX del catálogo) y un producto con código único: no modifica datos existentes.
 * El envío solo se carga si el usuario puede editarlo (permiso «Editar costo de envío»); si no, se espera 0.
 *
 * Variables: E2E_USER / E2E_PASS (vía e2e/global-setup.js); el usuario necesita productos.create/edit y categorias/marcas.create.
 * E2E_SHOTS_DIR (opcional): carpeta donde guardar capturas.
 */
const { test, expect } = require('playwright/test');
const path = require('path');
const fs = require('fs');

test.use({ storageState: 'e2e/.auth/user.json' });

test.beforeEach(async ({ page }) => {
    await page.route('**/fonts.googleapis.com/**', route =>
        route.fulfill({ status: 200, contentType: 'text/css', body: '' }));
    await page.route('**/fonts.gstatic.com/**', route =>
        route.fulfill({ status: 204, body: '' }));
});

const SUFIJO = Date.now().toString(36).toUpperCase().slice(-6);
const SHOTS = process.env.E2E_SHOTS_DIR;

function trackFailures(page) {
    const consoleErrors = [];
    const serverErrors = [];
    page.on('console', message => {
        if (message.type() !== 'error') return;
        const url = message.location().url || '';
        if (url.includes('fonts.g')) return;
        consoleErrors.push(message.text());
    });
    page.on('response', response => {
        if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`);
    });
    return { consoleErrors, serverErrors };
}

function expectNoFailures(failures) {
    const reales = failures.consoleErrors.filter(m => !/Failed to load resource/.test(m));
    expect(reales, `errores de consola: ${reales.join(' | ')}`).toHaveLength(0);
    expect(failures.serverErrors, `HTTP 5xx: ${failures.serverErrors.join(' | ')}`).toHaveLength(0);
}

async function captura(page, nombre) {
    if (!SHOTS) return;
    fs.mkdirSync(SHOTS, { recursive: true });
    await page.screenshot({ path: path.join(SHOTS, `${nombre}.png`) });
}

async function postJson(page, url, form) {
    await page.goto('/Catalogo', { waitUntil: 'domcontentloaded' });
    const token = await page.locator('meta[name="csrf-token"]').getAttribute('content');
    const resp = await page.request.post(url, { headers: { RequestVerificationToken: token || '' }, form });
    expect(resp.ok(), `${url} respondio ${resp.status()}`).toBeTruthy();
    const json = await resp.json();
    expect(json.success, `${url}: ${JSON.stringify(json)}`).toBeTruthy();
    return json.entity;
}

/** Producto tal como lo guardó el servidor (mismo endpoint que usa el modal de edición). */
async function productoGuardado(page, id) {
    const resp = await page.request.get(`/Producto/GetJson/${id}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
    expect(resp.ok(), `GetJson respondio ${resp.status()}`).toBeTruthy();
    return resp.json();
}

/** Elige una opción del autocompletado (categoría o marca) por su id. */
async function elegir(page, campo, nombre, id) {
    await page.locator(`#ac-${campo}-input`).fill(nombre);
    await page.locator(`#ac-${campo}-dropdown button[data-ac-value="${id}"]`).click();
    await expect(page.locator(campo === 'categoria' ? '#modal-categoriaId' : '#modal-marcaId')).toHaveValue(String(id));
}

test.describe.serial('Alta de producto desde el modal del Catálogo (P0-1)', () => {
    const codigo = `ALT${SUFIJO}`;
    const nombre = `Producto alta modal ${SUFIJO}`;
    let categoria;
    let marca;
    let productoId = 0;
    let costoEsperado = 0;

    test('prepara categoría y marca propias', async ({ page }) => {
        categoria = await postJson(page, '/Categoria/CreateAjax', { Codigo: `CAA${SUFIJO}`, Nombre: `Categoria alta ${SUFIJO}`, Activo: 'true' });
        marca = await postJson(page, '/Marca/CreateAjax', { Codigo: `MAA${SUFIJO}`, Nombre: `Marca alta ${SUFIJO}`, Activo: 'true' });
        expect(categoria.id).toBeGreaterThan(0);
        expect(marca.id).toBeGreaterThan(0);
    });

    test('el modal crea el producto y el servidor guarda el costo real calculado', async ({ page }) => {
        const failures = trackFailures(page);
        await page.goto('/Catalogo', { waitUntil: 'domcontentloaded' });

        await page.locator('#btn-crear-producto').click();
        const modal = page.locator('#modal-nuevo-producto');
        await expect(modal).toHaveJSProperty('open', true);

        await page.locator('#prod-create-Codigo').fill(codigo);
        await page.locator('#prod-create-Nombre').fill(nombre);
        await elegir(page, 'categoria', `Categoria alta ${SUFIJO}`, categoria.id);
        await elegir(page, 'marca', `Marca alta ${SUFIJO}`, marca.id);

        // Formulario de una sola columna (S-07): el costo está a la vista y el envío, las percepciones y los otros costos,
        // en la sección plegable «Costos adicionales e IVA».
        await page.locator('#modal-precioCompra').fill('1210');
        await page.locator('#form-nuevo-producto details[data-prod-seccion="costos"] > summary').click();
        const envioEditable = !(await page.locator('#modal-costoEnvio').evaluate(el => /** @type {HTMLInputElement} */ (el).readOnly));
        const envio = envioEditable ? 100 : 0;
        if (envioEditable) await page.locator('#modal-costoEnvio').fill(String(envio));
        await page.locator('#modal-percepcionesCompra').fill('50');
        await page.locator('#modal-otrosCostosCompra').fill('30');
        await page.locator('#modal-precioFinal').fill('2000');
        costoEsperado = 1210 + envio + 50 + 30;

        // El formulario ya muestra el costo real que se va a guardar.
        await expect.poll(() => page.locator('#modal-precioCompraRealFinal').inputValue().then(Number)).toBe(costoEsperado);
        await captura(page, 'producto-alta-modal-precios');

        const [resp] = await Promise.all([
            page.waitForResponse(r => r.url().includes('/Producto/CreateAjax') && r.request().method() === 'POST'),
            page.locator('#btn-guardar-producto').click(),
        ]);
        const json = await resp.json();
        expect(json.success, `CreateAjax: ${JSON.stringify(json)}`).toBe(true);
        productoId = json.entity.id;
        expect(productoId).toBeGreaterThan(0);

        await expect(modal).toHaveJSProperty('open', false);
        await expect(page.locator('#avisos-flotantes .toast-msg', { hasText: 'Producto creado exitosamente.' })).toBeVisible();

        const guardado = await productoGuardado(page, productoId);
        expect(guardado.codigo).toBe(codigo);
        expect(guardado.precioCompra).toBe(costoEsperado);
        expect(guardado.costoEnvio).toBe(envio);
        expect(guardado.percepcionesCompra).toBe(50);
        expect(guardado.otrosCostosCompra).toBe(30);
        expect(guardado.precioVenta).toBe(2000);
        expectNoFailures(failures);
    });

    test('editar solo la descripción conserva el costo guardado', async ({ page }) => {
        const failures = trackFailures(page);
        await page.goto(`/Catalogo?searchTerm=${encodeURIComponent(codigo)}`, { waitUntil: 'domcontentloaded' });

        await page.locator(`[data-prod-edit-id="${productoId}"]`).first().click();
        await expect(page.locator('#modal-editar-producto')).toHaveJSProperty('open', true);
        await expect.poll(() => page.locator('#prod-edit-precioCompraRealFinal').inputValue().then(Number)).toBe(costoEsperado);

        // Formulario único (S-07): la descripción está en la sección plegable «Características».
        await page.locator('#form-editar-producto details[data-prod-seccion="caracteristicas"] > summary').click();
        await page.locator('#prod-edit-descripcion').fill(`Descripcion editada ${SUFIJO}`);
        const [resp] = await Promise.all([
            page.waitForResponse(r => r.url().includes(`/Producto/EditAjax/${productoId}`) && r.request().method() === 'POST'),
            page.locator('#btn-guardar-producto-edit').click(),
        ]);
        const json = await resp.json();
        expect(json.success, `EditAjax: ${JSON.stringify(json)}`).toBe(true);

        const guardado = await productoGuardado(page, productoId);
        expect(guardado.descripcion).toBe(`Descripcion editada ${SUFIJO}`);
        expect(guardado.precioCompra).toBe(costoEsperado);
        expect(guardado.precioVenta).toBe(2000);
        expectNoFailures(failures);
    });
});
