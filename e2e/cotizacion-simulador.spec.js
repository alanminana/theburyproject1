// @ts-check
/**
 * COTIZ-QA — cotizador (/Cotizacion; «Nueva venta» usa la misma pantalla).
 *
 *   T1. Pantalla inicial
 *   T2. Agregar un producto calcula solo y llena las formas de pago
 *   T3. Elegir otra forma de pago cambia el total a cobrar
 *   T4. 390 px — sin scroll horizontal
 *   T5. «Ver más planes» despliega y pliega los planes de una forma de pago
 *   T6. Descuento por producto
 *   T7/T8. Guardar la cotización (con descuento por producto y general)
 *   T9. 390 px — orden de las zonas, acciones siempre a la vista y formas de pago sin desborde
 *
 * Prerrequisitos:
 *   - App corriendo en E2E_BASE_URL (default: http://localhost:5187)
 *   - E2E_USER y E2E_PASS configurados (ver global-setup.js)
 *   - Al menos 1 producto en la DB
 */

const { test, expect } = require('playwright/test');
const path = require('path');
const fs = require('fs');

const AUTH_FILE = path.join(__dirname, '.auth', 'user.json');
const EVIDENCE_DIR = path.join(process.cwd(), 'qa-evidence', 'cotiz-qa');

fs.mkdirSync(EVIDENCE_DIR, { recursive: true });

// C-03 (2026-11-11): T5 (@config-aislada) necesita un medio con varios planes. En CI lo prepara ConfiguracionAisladaE2ESeedRunner.Activar
// (planes de tarjeta de crédito) solo durante ese paso del workflow; con E2E_CONFIG_AISLADA=1 la falta de ese medio es un FALLO, no una omisión.
const MODO_CONFIG_AISLADA = process.env.E2E_CONFIG_AISLADA === '1';

const VIEWPORT_DESKTOP = { width: 1366, height: 768 };
const VIEWPORT_MOBILE  = { width: 390,  height: 844 };

// Términos para buscar productos (mismo criterio que helpers.js de venta)
const TERMINOS_BUSQUEDA = ['an', 'el', 'or', 'is', 'ar', 'ro', 'al'];

// ── Helpers ─────────────────────────────────────────────────────────────────

/**
 * Navega a /Cotizacion y espera que el simulador esté listo.
 * @param {import('playwright/test').Page} page
 */
async function gotoCotizacion(page) {
    await page.goto('/Cotizacion', { waitUntil: 'domcontentloaded', timeout: 20_000 });
    await page.evaluate(() => document.fonts?.ready).catch(() => null);
    await expect(page.locator('#cotizacion-simular')).toBeAttached({ timeout: 10_000 });
}

/**
 * Busca y agrega el primer producto disponible al simulador.
 * Retorna true si se agrega al menos un producto (card .cart-row).
 * @param {import('playwright/test').Page} page
 * @returns {Promise<boolean>}
 */
async function agregarProductoSimulador(page) {
    const input    = page.locator('#cotizacion-producto-buscar');
    const dropdown = page.locator('#cotizacion-productos-dropdown');
    const tbody    = page.locator('#cotizacion-productos-tbody');

    for (const term of TERMINOS_BUSQUEDA) {
        await input.fill(term);
        await page.waitForTimeout(600); // debounce 220ms + margen de red

        const visible = await dropdown.isVisible({ timeout: 3_000 }).catch(() => false);
        if (!visible) continue;

        const firstBtn = dropdown.locator('button').first();
        const hasBtn = await firstBtn.isVisible({ timeout: 2_000 }).catch(() => false);
        if (!hasBtn) continue;

        await firstBtn.click();

        await page.waitForTimeout(300);

        const rowCount = await tbody.locator('.cart-row').count();
        if (rowCount > 0) return true;
    }
    return false;
}

/**
 * El cálculo es automático: terminó cuando la tabla está a la vista y dejó de marcarse como ocupada.
 * @param {import('playwright/test').Page} page
 */
async function esperarCalculo(page) {
    const resultados = page.locator('#cotizacion-resultados');
    await expect(resultados).toBeVisible({ timeout: 15_000 });
    await expect(resultados).not.toHaveAttribute('aria-busy', 'true', { timeout: 15_000 });
    await expect(page.locator('#cotizacion-resultados-tbody tr').first()).toBeVisible({ timeout: 5_000 });
}

/**
 * Guarda y espera el aviso, que ofrece abrir la cotización.
 * @param {import('playwright/test').Page} page
 */
async function guardarCotizacion(page) {
    await page.getByRole('button', { name: 'Guardar cotización' }).click();
    await expect(page.locator('#cotizacion-feedback')).toContainText(/Cotización .+ guardada/, { timeout: 20_000 });
    await expect(page.getByRole('link', { name: 'Ver cotización' })).toHaveAttribute('href', /\/Cotizacion\/Detalles\/\d+/);
}

/**
 * Verifica ausencia de scroll horizontal de página con margen de 2px.
 * @param {import('playwright/test').Page} page
 * @returns {Promise<boolean>}
 */
async function noHorizontalOverflow(page) {
    return page.evaluate(() =>
        document.documentElement.scrollWidth <= window.innerWidth + 2
    );
}

// ── Suite ────────────────────────────────────────────────────────────────────

test.describe('Cotización simulador — COTIZ-QA', () => {
    test.use({ storageState: AUTH_FILE });

    test.beforeEach(async ({ page }) => {
        // Bloquear Google Fonts (igual que ui-4e-layout-visual.spec.js)
        await page.route('**/fonts.googleapis.com/**', route => route.abort()).catch(() => null);
        await page.route('**/fonts.gstatic.com/**', route => route.abort()).catch(() => null);
    });

    // ─── T1: Pantalla inicial ────────────────────────────────────────────────

    test('T1: Pantalla inicial — sin importes y con las acciones a la vista', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);

        await expect(page.locator('#cotizacion-resultados-tbody')).toBeAttached();
        await expect(page.locator('#cotizacion-resultados-vacio')).toBeVisible();
        await expect(page.locator('#cotizacion-resultados')).toBeHidden();
        await expect(page.locator('#cotizacion-seleccion-total-a-cobrar')).toHaveText('—');

        // Las acciones están habilitadas: sin productos, dicen qué falta y no guardan nada.
        await page.getByRole('button', { name: 'Guardar cotización' }).click();
        const buscador = page.locator('#cotizacion-producto-buscar');
        await expect(buscador).toBeFocused();
        await expect(buscador).toHaveAccessibleDescription('Agregá un producto.');
        await expect(page.locator('#cotizacion-feedback')).toBeHidden();

        expect(await noHorizontalOverflow(page)).toBeTruthy();
    });

    // ─── T2: Formas de pago ──────────────────────────────────────────────────

    test('T2: Agregar un producto calcula solo y llena las formas de pago', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');

        await esperarCalculo(page);
        await expect(page.locator('#cotizacion-resultados-vacio')).toBeHidden();
        await expect(page.getByRole('table', { name: 'Formas de pago' })).toBeVisible();
        await expect(page.locator('#cotizacion-resultados-tbody .badge-erp').filter({ hasText: 'Mejor precio' })).toHaveCount(1);
    });

    // ─── T3: Elegir ──────────────────────────────────────────────────────────

    test('T3: Elegir otra forma de pago cambia el total a cobrar', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');
        await esperarCalculo(page);

        const elegidas = page.locator('#cotizacion-resultados-tbody tr.selected');
        const total = page.locator('#cotizacion-seleccion-total-a-cobrar');
        const totalDeLaFila = () => elegidas.locator('.rt-total .total-display').innerText();
        test.skip(await page.locator('[data-cotizacion-elegir]').count() === 0, 'Sin opciones de pago con plan disponible');

        // La más barata queda elegida sola.
        await expect(elegidas).toHaveCount(1);
        await expect(total).toHaveText(await totalDeLaFila());

        const otra = page.locator('#cotizacion-resultados-tbody tr:not(.selected) [data-cotizacion-elegir]:visible').first();
        if (await otra.count() > 0) {
            await otra.focus();
            await page.keyboard.press('Enter');
            await expect(elegidas).toHaveCount(1);
            // El foco sigue en el botón, que ahora dice que está elegida.
            await expect(elegidas.locator('[data-cotizacion-elegir]')).toBeFocused();
            await expect(elegidas.locator('[data-cotizacion-elegir]')).toHaveAttribute('aria-pressed', 'true');
            await expect(total).toHaveText(await totalDeLaFila());
        }
    });

    // ─── T5: Más planes de una forma de pago ─────────────────────────────────

    test('T5: @config-aislada «Ver más planes» despliega y pliega los planes de una forma de pago', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');
        await esperarCalculo(page);

        const verPlanes = page.locator('[data-cotizacion-ver-planes]').first();
        const hayPlanes = await verPlanes.count() > 0;
        if (MODO_CONFIG_AISLADA) {
            expect(hayPlanes, 'Con E2E_CONFIG_AISLADA=1 el simulador debe mostrar un medio con varios planes (ConfiguracionAisladaE2ESeedRunner.Activar)').toBeTruthy();
        } else {
            test.skip(!hayPlanes, 'Ningún medio con múltiples planes en este entorno');
        }

        const gkey = await verPlanes.getAttribute('data-cotizacion-ver-planes');
        const planes = page.locator(`#cotizacion-resultados-tbody tr.detail[data-g="${gkey}"]`);
        expect(await planes.count()).toBeGreaterThan(0);

        // Nace plegado, salvo que el plan elegido sea uno de los de adentro.
        if (await verPlanes.getAttribute('aria-expanded') === 'true') await verPlanes.click();
        await expect(verPlanes).toHaveAttribute('aria-expanded', 'false');
        await expect(planes.first()).toBeHidden();

        await verPlanes.click();
        await expect(verPlanes).toHaveAttribute('aria-expanded', 'true');
        await expect(planes.first()).toBeVisible();
        await verPlanes.click();
        await expect(planes.first()).toBeHidden();
    });

    // ─── T6: Descuento por producto (COTIZ-1B) ───────────────────────────────

    test('T6: Descuento por producto — se carga en % o en $ y el servidor lo aplica', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');

        // Un solo campo a la vista con selector % / $: el otro queda oculto, sin perder lo cargado.
        const descPctInput     = page.locator('[data-cotizacion-desc-pct-index="0"]');
        const descImporteInput = page.locator('[data-cotizacion-desc-importe-index="0"]');
        await expect(descPctInput).toBeVisible({ timeout: 3_000 });
        await expect(descImporteInput).toBeHidden();
        await page.locator('[data-cotizacion-dto-modo="importe"][data-index="0"]').click();
        await expect(descImporteInput).toBeVisible({ timeout: 3_000 });
        await expect(descPctInput).toBeHidden();
        await page.locator('[data-cotizacion-dto-modo="pct"][data-index="0"]').click();
        await expect(descPctInput).toBeVisible({ timeout: 3_000 });

        await esperarCalculo(page);
        await expect(page.locator('#cotizacion-seg-descuento')).toBeHidden();
        await descPctInput.fill('10');
        await esperarCalculo(page);

        await page.getByText('Ver desglose').click();
        await expect(page.locator('#cotizacion-seg-descuento')).toBeVisible();
        await expect(page.locator('#cotizacion-descuento')).toHaveText(/−\$\s?[\d.]*[1-9]/);
    });

    // ─── T7: Guardar con descuento por producto (COTIZ-QA-2) ─────────────────

    test('T7: Guardar cotización (descuento por producto)', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');

        await page.locator('[data-cotizacion-desc-pct-index="0"]').fill('10');
        await esperarCalculo(page);
        await guardarCotizacion(page);
    });

    // ─── T8: Guardar con descuento general (COTIZ-QA-2) ──────────────────────

    test('T8: Guardar cotización (descuento general)', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_DESKTOP);
        await gotoCotizacion(page);
        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');

        const condiciones = page.locator('#cotizacion-condiciones');
        await condiciones.locator('summary').click();
        await page.locator('#cotizacion-descuento-gral-pct').fill('5');
        // Cerrado, «Más opciones» dice qué tiene cargado.
        await condiciones.locator('summary').click();
        await expect(condiciones.locator('summary')).toContainText('Descuento 5');
        await esperarCalculo(page);
        await guardarCotizacion(page);
    });

    // ─── T4: 390 px sin scroll horizontal ────────────────────────────────────

    test('T4: Mobile 390px — sin scroll horizontal de página', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_MOBILE);
        await gotoCotizacion(page);
        if (await agregarProductoSimulador(page)) await esperarCalculo(page);

        expect(await noHorizontalOverflow(page), 'Scroll horizontal de página detectado en mobile 390px').toBeTruthy();
    });

    // ─── T9: 390 px ──────────────────────────────────────────────────────────

    test('T9: Mobile 390px — orden de las zonas, acciones a la vista y formas de pago sin desborde', async ({ page }) => {
        await page.setViewportSize(VIEWPORT_MOBILE);
        await gotoCotizacion(page);

        // Productos → cliente y entrega → formas de pago, que es el orden de la venta y también el del DOM.
        const y = async (zona) => (await page.locator(`[data-zone="${zona}"]`).boundingBox())?.y ?? NaN;
        const productosY  = await y('productos');
        const configY     = await y('config');
        const resultadosY = await y('resultados');
        expect(productosY).toBeLessThan(configY);
        expect(configY).toBeLessThan(resultadosY);
        await expect(page.locator('#cotizacion-producto-buscar')).toBeVisible();
        await expect(page.locator('#cotizacion-cliente-buscar')).toBeVisible();

        const added = await agregarProductoSimulador(page);
        test.skip(!added, 'Sin productos disponibles en el entorno de prueba');
        const cantidad = page.locator('[data-cotizacion-cantidad-index="0"]');
        await cantidad.fill('2');

        // Seleccionar cliente (best-effort: puede no haber clientes cargados en el entorno de prueba, no bloquea el resto del test).
        await page.locator('#cotizacion-cliente-buscar').fill('an');
        await page.waitForTimeout(600);
        const clienteBtn = page.locator('#cotizacion-clientes-dropdown button').first();
        if (await clienteBtn.isVisible({ timeout: 2_000 }).catch(() => false)) {
            await clienteBtn.click();
            await expect(page.locator('#cotizacion-cliente-seleccionado')).toBeVisible();
        }
        await esperarCalculo(page);

        // La tabla se lee como tarjetas: ni la página ni ella se desplazan de costado.
        expect(await noHorizontalOverflow(page)).toBeTruthy();
        const tablaOverflow = await page.evaluate(() => {
            const el = document.getElementById('cotizacion-resultados');
            return el ? el.scrollWidth - el.clientWidth : 0;
        });
        expect(tablaOverflow).toBeLessThanOrEqual(2);

        // El total y las dos acciones quedan fijas abajo, en cualquier punto de la pantalla.
        for (const destino of ['#cotizacion-producto-buscar', '#cotizacion-medios']) {
            await page.locator(destino).scrollIntoViewIfNeeded();
            await expect(page.locator('#cotizacion-seleccion-total-a-cobrar')).toBeInViewport();
            await expect(page.locator('#cotizacion-continuar')).toBeInViewport({ ratio: 1 });
        }

        const elegir = page.locator('#cotizacion-resultados-tbody tr:not(.selected) [data-cotizacion-elegir]:visible').first();
        if (await elegir.count() > 0) {
            await elegir.click();
            await expect(page.locator('#modal-plan')).toBeHidden();
            await expect(page.locator('#cotizacion-resultados-tbody tr.selected')).toHaveCount(1);
            await expect(page.locator('#cotizacion-seleccion-resumen')).toContainText(/1 pago|cuotas de/);
        }

        await guardarCotizacion(page);
        expect(await noHorizontalOverflow(page)).toBeTruthy();
    });
});
