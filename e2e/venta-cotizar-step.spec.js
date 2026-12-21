// @ts-check
/**
 * «Nueva venta» (Venta/Create) es una sola pantalla: el cotizador (Views/Cotizacion/_CotizadorForm.cshtml), sin pasos ni un segundo
 * formulario que repita la carga. Termina en «Cobrar ahora», «Completar después» o «Guardar cotización».
 *
 * Venta/Edit conserva su formulario y no muestra el cotizador.
 */
const { test, expect } = require('playwright/test');
const { irAlPaso } = require('./helpers');

test.use({ storageState: 'e2e/.auth/user.json' });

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

async function gotoCreate(page) {
    await page.goto('/Venta/Create', { waitUntil: 'domcontentloaded' });
    await expect(page).not.toHaveURL(/Identity\/Account\/Login/);
    await expect(page.locator('#venta-create-page [data-cotizacion-simulador]')).toBeVisible({ timeout: 15_000 });
}

/** Elige el primer resultado de uno de los dos buscadores. Devuelve false si el entorno no tiene ninguno. */
async function elegirPrimero(page, buscador, lista) {
    for (const term of ['an', 'el', 'or', 'ar', 'al']) {
        await page.locator(buscador).fill(term);
        const opcion = page.locator(lista).getByRole('option', { disabled: false }).first();
        if (await opcion.waitFor({ state: 'visible', timeout: 4_000 }).then(() => true, () => false)) {
            await opcion.click();
            return true;
        }
    }
    return false;
}

async function agregarProducto(page) {
    test.skip(!await elegirPrimero(page, '#cotizacion-producto-buscar', '#cotizacion-productos-dropdown'),
        'El entorno no expone un producto de QA para cotizar.');
    await expect(page.locator('#cotizacion-productos-tbody .cart-row')).toHaveCount(1);
}

/** El cálculo es automático: terminó cuando la barra deja de estar ocupada y muestra un importe. */
async function esperarTotal(page) {
    await expect(page.locator('#cotizacion-totales-bar')).not.toHaveAttribute('aria-busy', 'true', { timeout: 20_000 });
    await expect(page.locator('#cotizacion-seleccion-total-a-cobrar')).toContainText(/\d/, { timeout: 20_000 });
}

const barra = (page) => page.locator('#venta-create-page .erp-barra-accion');

test.describe('Nueva venta — una sola pantalla', () => {
    test('muestra solo el cotizador, con «Cobrar ahora» como única acción principal', async ({ page }) => {
        await gotoCreate(page);

        await expect(page.getByRole('heading', { level: 1, name: 'Nueva venta' })).toBeAttached();
        for (const retirado of ['#venta-form', '[role="tablist"]', '[data-wizard-primary]', '#step-panel-cliente', '#btn-confirmar']) {
            await expect(page.locator(`#venta-create-page ${retirado}`)).toHaveCount(0);
        }

        await expect(page.locator('#venta-create-page .btn-erp-primary:visible')).toHaveCount(1);
        await expect(barra(page).getByRole('button', { name: 'Cobrar ahora' })).toBeVisible();
        await expect(barra(page).getByRole('button', { name: 'Completar después' })).toBeVisible();
        await expect(page.getByRole('button', { name: 'Guardar cotización' })).toBeVisible();
    });

    test('lo que falta se dice junto a su control, recibe el foco y no se guarda nada', async ({ page }) => {
        const guardados = [];
        page.on('request', (r) => { if (/\/api\/cotizacion\/(guardar|\d+\/conversion)/.test(r.url())) guardados.push(r.url()); });
        await gotoCreate(page);

        const producto = page.locator('#cotizacion-producto-buscar');
        await barra(page).getByRole('button', { name: 'Cobrar ahora' }).click();
        await expect(producto).toBeFocused();
        await expect(producto).toHaveAttribute('aria-invalid', 'true');
        await expect(producto).toHaveAccessibleDescription('Agregá un producto.');

        // Con productos y sin cliente registrado, «Completar después» no abre una venta vacía: pide el cliente.
        await agregarProducto(page);
        await esperarTotal(page);
        const cliente = page.locator('#cotizacion-cliente-buscar');
        await barra(page).getByRole('button', { name: 'Completar después' }).click();
        await expect(cliente).toBeFocused();
        await expect(cliente).toHaveAccessibleDescription('Elegí un cliente registrado.');
        await expect(page).toHaveURL(/\/Venta\/Create/);
        expect(guardados).toEqual([]);
    });

    test('calcula solo al agregar un producto y el total es el de la forma de pago elegida', async ({ page }) => {
        const consoleErrors = [];
        const failedResponses = [];
        page.on('console', (msg) => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
        page.on('response', (res) => {
            if (res.status() >= 400 && !/favicon/i.test(res.url())) failedResponses.push(`${res.status()} ${res.url()}`);
        });
        await gotoCreate(page);
        await agregarProducto(page);
        await esperarTotal(page);

        const elegida = page.locator('#cotizacion-resultados-tbody tr.selected');
        await expect(elegida).toHaveCount(1);
        const total = (await page.locator('#cotizacion-seleccion-total-a-cobrar').innerText()).trim();
        await expect(elegida.locator('.rt-total .total-display')).toHaveText(total);
        await expect(page).toHaveURL(/\/Venta\/Create/);

        expect(consoleErrors, `errores de consola: ${consoleErrors.join(' | ')}`).toHaveLength(0);
        expect(failedResponses, `requests fallidos: ${failedResponses.join(' | ')}`).toHaveLength(0);
    });

    test('con envío, el total a cobrar es el que calculó el servidor: no suma el envío dos veces', async ({ page }) => {
        await gotoCreate(page);
        await agregarProducto(page);
        await esperarTotal(page);
        const envio = page.locator('#cotizacion-tiene-envio');
        test.skip(await envio.isDisabled(), 'El entorno no tiene precios de envío activos.');

        await envio.check();
        const calculo = page.waitForResponse((r) => r.url().includes('/api/cotizacion/simular') && r.request().postDataJSON()?.tipoEnvio != null);
        const tipo = page.locator('#cotizacion-envio-tipo');
        await tipo.selectOption({ index: 1 });
        // El servidor cobra el envío que ofrece la lista. Sin precio cargado (CI) vale $ 0: la suma doble con un precio la cubre el arnés
        // (e2e-js/cotizacion-residual.spec.js, «el total a cobrar es el del servidor»).
        const ofrecido = (await tipo.locator('option').nth(1).innerText()).split('·').pop();
        const respuesta = await (await calculo).json();
        expect(respuesta.importeEnvio).toBe(Number(ofrecido.replace(/[^\d,]/g, '').replace(',', '.')));
        await esperarTotal(page);

        const key = await page.locator('#cotizacion-resultados-tbody tr.selected').getAttribute('data-cotizacion-row-key');
        expect(key).toBeTruthy();
        const texto = await page.locator('#cotizacion-seleccion-total-a-cobrar').innerText();
        const visible = Number(texto.replace(/[^\d,]/g, '').replace(',', '.'));
        const totales = respuesta.opcionesPago.flatMap((o) => o.planes.map((p) => Number(p.total)));
        expect(totales).toContain(visible);
        expect(visible).toBe(Math.min(...totales));
    });

    test('«Completar después» deja la venta sin confirmar y abre su pago', async ({ page }) => {
        await gotoCreate(page);
        test.skip(!await elegirPrimero(page, '#cotizacion-cliente-buscar', '#cotizacion-clientes-dropdown'), 'El entorno no tiene clientes registrados.');
        await expect(page.locator('#cotizacion-cliente-seleccionado')).toBeVisible();
        await agregarProducto(page);
        await esperarTotal(page);

        await barra(page).getByRole('button', { name: 'Completar después' }).click();
        await page.waitForURL(/\/Venta\/Edit\/\d+\?paso=pago/, { timeout: 20_000 });
        await expect(page.locator('#venta-form')).toBeVisible({ timeout: 15_000 });
    });

    test('no hay formularios alrededor del cotizador, ids repetidos ni etiquetas sueltas', async ({ page }) => {
        await gotoCreate(page);

        const dom = await page.evaluate(() => {
            const ids = [...document.querySelectorAll('[id]')].map((e) => e.id);
            const root = /** @type {HTMLElement} */ (document.querySelector('[data-cotizacion-simulador]'));
            return {
                formularios: root.closest('form') ? 1 : root.querySelectorAll('form').length,
                duplicatedIds: [...new Set(ids.filter((v, i) => ids.indexOf(v) !== i))],
                tokens: document.querySelectorAll('#venta-create-page input[name="__RequestVerificationToken"]').length,
                etiquetasSinControl: [...root.querySelectorAll('label[for]')].map((l) => l.getAttribute('for')).filter((id) => !ids.includes(String(id))),
                scriptsSimulador: document.querySelectorAll('script[src*="cotizacion-simulador"]').length,
            };
        });

        expect(dom).toEqual({ formularios: 0, duplicatedIds: [], tokens: 1, etiquetasSinControl: [], scriptsSimulador: 2 });
    });

    for (const viewport of VIEWPORTS) {
        test(`entra sin desborde y con el total a la vista en ${viewport.name}`, async ({ page }) => {
            await page.setViewportSize({ width: viewport.width, height: viewport.height });
            await gotoCreate(page);

            const desborde = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
            expect(desborde, 'desborde horizontal de la página').toBeLessThanOrEqual(1);
            // La barra queda fija: el total y «Cobrar ahora» se ven sin desplazarse.
            await expect(page.locator('#cotizacion-continuar')).toBeInViewport({ ratio: 1 });
            await expect(barra(page).getByText('Total a cobrar')).toBeInViewport();
        });
    }
});

test.describe('Venta/Edit — sin cotizador', () => {
    test('Edit no muestra el cotizador y conserva la venta cargada', async ({ page }) => {
        // El listado no publica enlaces a Edit (sólo estados editables lo permiten),
        // así que se sondea sin mutar datos: el primer id cuyo GET devuelva 200.
        await page.goto('/Venta/Index', { waitUntil: 'domcontentloaded' });
        const editableId = await page.evaluate(async () => {
            const ids = [...new Set([...document.querySelectorAll('a[href*="/Venta/Details/"]')]
                .map((a) => a.getAttribute('href')?.match(/\/Details\/(\d+)/)?.[1])
                .filter(Boolean))].slice(0, 15);
            for (const id of ids) {
                const res = await fetch(`/Venta/Edit/${id}`, { redirect: 'manual' });
                if (res.status === 200) return id;
            }
            return null;
        });
        test.skip(!editableId, 'No hay venta en estado editable en el entorno de QA.');

        await page.goto(`/Venta/Edit/${editableId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#venta-form')).toBeVisible({ timeout: 15_000 });
        await expect(page.locator('[data-cotizacion-simulador]')).toHaveCount(0);

        await expect(page.locator('#hdn-cliente-id')).not.toHaveValue('');
        await irAlPaso(page, 'productos');
        expect(await page.locator('#tbody-detalles tr').count()).toBeGreaterThanOrEqual(1);

        // H11: "Guardar sin confirmar" sólo guarda en Revisión; fuera de ahí el submit del formulario avanza, así que no se muestra.
        await expect(page.locator('#btn-guardar-sin-confirmar')).toBeHidden();
        await irAlPaso(page, 'revision');
        await expect(page.locator('#btn-guardar-sin-confirmar')).toBeVisible();
    });
});
