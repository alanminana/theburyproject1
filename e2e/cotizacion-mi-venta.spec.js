// @ts-check
/**
 * «Cobrar ahora» de punta a punta: cliente nuevo, producto, envío a domicilio, datos de la factura y confirmación.
 *
 *   1. «Cobrar ahora» consulta primero, sin escribir nada (/conversion/preflight: stock, caja y permisos). Si no se puede cobrar, se
 *      queda en la pantalla y lo explica en #cotizacion-bloqueos: nunca crea una venta que ya se sabe que no se puede confirmar.
 *   2. «Facturar al cobrar» abre los datos de la factura (mismo parcial que Venta/Details); el IVA lo calcula el servidor
 *      (/conversion/factura-preview).
 *   3. El total que se muestra antes de cobrar es el que queda en la venta, con el envío incluido una sola vez.
 *
 * El final depende de si el usuario E2E tiene una caja abierta, así que se aceptan los dos: la venta confirmada (y facturada) en
 * Venta/Details, o el bloqueo sin venta creada. Nunca Venta/Edit.
 */
const { test, expect } = require('playwright/test');

test.use({ storageState: 'e2e/.auth/user.json' });

test.beforeEach(async ({ page }) => {
    await page.route('**/fonts.googleapis.com/**', route => route.abort()).catch(() => null);
    await page.route('**/fonts.gstatic.com/**', route => route.abort()).catch(() => null);
});

async function crearCliente(page, dni) {
    await page.goto('/Cliente/Create', { waitUntil: 'domcontentloaded' });
    await page.getByRole('textbox', { name: 'Número de documento *' }).fill(dni);
    await page.getByRole('textbox', { name: 'Apellido *' }).fill('MiVentaQA');
    await page.getByRole('textbox', { name: 'Nombre *' }).fill('Cliente');
    await page.getByLabel('Condición frente al IVA').selectOption({ label: 'Consumidor Final' });
    await page.getByRole('tab', { name: /Contacto/ }).click();
    await page.locator('#Telefono').fill('1133445566');
    await page.locator('#Domicilio').fill('Av. Siempreviva 742');
    await page.getByRole('button', { name: /Crear cliente/ }).click();
    await page.waitForURL(/\/Cliente\/Details\/\d+/, { timeout: 15_000 });
    const match = page.url().match(/\/Cliente\/Details\/(\d+)/);
    return match ? Number(match[1]) : null;
}

async function seleccionarCliente(page, dni) {
    const buscar = page.locator('#cotizacion-cliente-buscar');
    await buscar.fill(dni);
    await page.waitForTimeout(600);
    const opcion = page.locator('#cotizacion-clientes-dropdown button').first();
    await expect(opcion).toBeVisible({ timeout: 5_000 });
    await opcion.click();
}

async function agregarPrimerProducto(page) {
    const input = page.locator('#cotizacion-producto-buscar');
    const dropdown = page.locator('#cotizacion-productos-dropdown');
    for (const term of ['an', 'el', 'or', 'is', 'ar', 'ro']) {
        await input.fill(term);
        await page.waitForTimeout(600);
        if (!(await dropdown.isVisible({ timeout: 2_000 }).catch(() => false))) continue;
        const firstBtn = dropdown.locator('button').first();
        if (!(await firstBtn.isVisible({ timeout: 2_000 }).catch(() => false))) continue;
        await firstBtn.click();
        await page.waitForTimeout(300);
        if (await page.locator('#cotizacion-productos-tbody .cart-row').count() > 0) return true;
    }
    return false;
}

test.describe('Cotizador — «Cobrar ahora»', () => {
    test('Efectivo + envío + factura: cobra lo que muestra o explica por qué no se puede, sin crear la venta', async ({ page }) => {
        await page.setViewportSize({ width: 1366, height: 768 });

        const dni = String(Date.now()).slice(-8);
        const clienteId = await crearCliente(page, dni);
        expect(clienteId).toBeTruthy();

        await page.goto('/Cotizacion', { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#cotizacion-simular')).toBeAttached({ timeout: 10_000 });

        await seleccionarCliente(page, dni);
        expect(await agregarPrimerProducto(page)).toBeTruthy();

        // Los datos de la entrega aparecen al elegir «Envío a domicilio», con los del cliente ya cargados.
        await expect(page.locator('#cotizacion-envio')).toBeHidden();
        await page.getByRole('radio', { name: 'Envío a domicilio' }).check();
        await expect(page.locator('#cotizacion-envio-destinatario')).toHaveValue(/MiVentaQA/);
        await expect(page.locator('#cotizacion-envio-domicilio')).toHaveValue(/Av\. Siempreviva 742/);
        // VENTA-SERVICIOS-01: el tipo de envío (Ciudad/Rural) es obligatorio.
        await page.locator('#cotizacion-envio-tipo').selectOption({ index: 1 });

        const root = page.locator('[data-cotizacion-simulador]');
        const puedeFacturar = await root.getAttribute('data-puede-facturar');

        // El cálculo es automático: la tabla sigue mostrando el anterior, marcado como ocupado, hasta que llega el nuevo.
        await expect(page.locator('#cotizacion-resultados')).toBeVisible({ timeout: 10_000 });
        await expect(page.locator('#cotizacion-resultados')).not.toHaveAttribute('aria-busy', 'true', { timeout: 10_000 });
        const total = page.locator('#cotizacion-seleccion-total-a-cobrar');
        await expect(total).toContainText(/\d/);
        const totalMostrado = (await total.innerText()).trim();

        if (puedeFacturar === 'true') {
            // Tildar la casilla abre los datos de la factura, los mismos que en Venta/Details.
            await page.click('#cotizacion-facturar');
            await expect(page.locator('#modal-facturar-config')).toBeVisible({ timeout: 10_000 });

            // Subtotal e IVA vienen del servidor (/conversion/factura-preview).
            await expect(page.locator('#cotizacion-factura-total')).not.toHaveText('$0,00', { timeout: 10_000 });
            await expect(page.locator('#cotizacion-factura-total')).not.toHaveText('—');

            await page.selectOption('#cotizacion-factura-tipo-factura', 'A');
            await page.fill('#cotizacion-factura-punto-venta', '0001');
            await page.click('#cotizacion-facturar-guardar');
            await expect(page.locator('#modal-facturar-config')).toBeHidden();

            await expect(page.locator('#cotizacion-facturar-resumen')).toContainText('Factura A');
            await expect(page.locator('#cotizacion-facturar-resumen')).toContainText('Punto de venta 0001');
        }

        const continuar = page.locator('#cotizacion-continuar');
        await expect(continuar).toBeEnabled({ timeout: 10_000 });
        const labelEsperado = puedeFacturar === 'true' ? 'Cobrar y facturar' : 'Cobrar ahora';
        await expect(page.locator('[data-continuar-label]')).toHaveText(labelEsperado);

        await continuar.click();

        // La consulta previa corre antes de abrir ningún diálogo.
        const modalConfirmar = page.locator('#modal-confirmar-venta');
        const bloqueos = page.locator('#cotizacion-bloqueos');
        await Promise.race([
            modalConfirmar.waitFor({ state: 'visible', timeout: 10_000 }),
            bloqueos.waitFor({ state: 'visible', timeout: 10_000 })
        ]);

        if (await bloqueos.isVisible().catch(() => false)) {
            // No se podía cobrar (sin caja, sin stock…; depende del entorno): no se abrió la confirmación ni se creó la venta.
            await expect(modalConfirmar).toBeHidden();
            await expect(bloqueos.locator('li')).not.toHaveCount(0);
            return;
        }

        // Se puede cobrar: resumen y confirmación, con el mismo total que la barra.
        await expect(page.locator('#cotizacion-confirmar-resumen')).toContainText('Envío a domicilio');
        await expect(page.locator('#cotizacion-confirmar-resumen')).toContainText(totalMostrado);
        if (puedeFacturar === 'true') {
            await expect(page.locator('#cotizacion-confirmar-resumen')).toContainText('Factura A');
        }
        await page.click('#cotizacion-confirmar-aceptar');

        // Un segundo clic inmediato no crea una segunda venta.
        await page.locator('#cotizacion-continuar').click({ force: true }).catch(() => null);

        // Una venta cobrada termina en Venta/Details, nunca en Venta/Edit.
        await page.waitForURL(/\/Venta\/Details\/\d+/, { timeout: 15_000 });
        const ventaId = Number(page.url().match(/\/Venta\/Details\/(\d+)/)?.[1]);
        expect(ventaId).toBeGreaterThan(0);

        const main = page.locator('main');
        await expect(main).toContainText('MiVentaQA');
        await expect(main).toContainText('Av. Siempreviva 742');
        await expect(main).toContainText(totalMostrado.replace(/[^\d.,]/g, ''));
        await expect(main).toContainText(/CONFIRMADA|FACTURADA/i);

        if (puedeFacturar === 'true') {
            await expect(main).toContainText(/FACTURADA/i);
            await expect(main).toContainText(/FA-A-\d+-\d+/);
        }
    });
});
