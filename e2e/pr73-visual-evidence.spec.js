// @ts-check
/**
 * Evidencia visual de «Nueva venta», «Completar venta» y su crédito (PR #73).
 *
 * Genera capturas reales de Chromium en 1366x768, 1920x1080 y 390x844 en qa-evidence/pr73-visual/ (el
 * workflow las publica como artefacto "pr73-visual-evidence", sin subir PNG al repositorio) y un
 * manifest.json que relaciona cada captura con su escenario. Datos sintéticos del seed efímero de CI.
 *
 * Navega solo con controles visibles (irAlPaso). Un escenario que no puede
 * ejecutarse por falta de datos/permisos se registra como "no-ejecutable" con su motivo (nunca como aprobado);
 * un error inesperado se registra y hace fallar el test al final.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');
const { crearVenta, abrirVenta, irAlPaso } = require('./helpers');

test.use({ storageState: 'e2e/.auth/user.json' });
test.setTimeout(240_000);

const OUT = path.join('qa-evidence', 'pr73-visual');
const VIEWPORTS = [
    { name: '1366x768', width: 1366, height: 768 },
    { name: '1920x1080', width: 1920, height: 1080 },
    { name: '390x844', width: 390, height: 844 },
];

const NO_VIABLE = {
    resultado: 2, colorBadge: 'danger', textoEstado: 'No viable para credito',
    limiteCredito: 0, creditoUtilizado: 0, cupoDisponible: 0, documentacionCompleta: false,
    documentosFaltantes: ['DNI'], documentosVencidos: [], tieneMora: false, diasMora: 0, montoMora: 0,
    motivos: [{ categoria: 1, titulo: 'Documentacion', descripcion: 'Faltan documentos: DNI', esBloqueante: true }],
};

for (const v of VIEWPORTS) {
    test(`evidencia visual de la venta ${v.name}`, async ({ page }) => {
        fs.mkdirSync(OUT, { recursive: true });
        /** @type {any[]} */
        const manifest = [];
        let errores = 0;

        const snap = async (id, pantalla, estado, descripcion, fullPage = false) => {
            const archivo = `${pantalla}__${estado}__${v.name}.png`;
            await page.screenshot({ path: path.join(OUT, archivo), fullPage });
            manifest.push({ id, pantalla, estado, viewport: v.name, archivo, descripcion, resultado: 'capturada' });
        };
        const noEjecutable = (id, pantalla, estado, motivo) =>
            manifest.push({ id, pantalla, estado, viewport: v.name, archivo: null, resultado: 'no-ejecutable', motivo });
        const escenario = async (id, pantalla, estado, fn) => {
            try { await fn(); } catch (e) {
                errores++;
                manifest.push({ id, pantalla, estado, viewport: v.name, archivo: null, resultado: 'error', motivo: String(e).slice(0, 400) });
            }
        };

        await page.setViewportSize({ width: v.width, height: v.height });

        // ---------------- Nueva venta ----------------
        await page.goto('/Venta/Create', { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#venta-create-page [data-cotizacion-simulador]')).toBeVisible({ timeout: 15_000 });

        await escenario('C1', 'create', 'vacia', async () => {
            await expect(page.getByRole('button', { name: 'Cobrar ahora' })).toBeInViewport();
            await snap('C1', 'create', 'vacia', 'Nueva venta sin productos: buscadores, entrega y la barra con «Cobrar ahora».');
        });
        await escenario('C2', 'create', 'cobrar-sin-productos', async () => {
            await page.getByRole('button', { name: 'Cobrar ahora' }).click();
            await expect(page.locator('#cotizacion-producto-buscar')).toBeFocused();
            await expect(page.locator('#cotizacion-producto-buscar')).toHaveAccessibleDescription(/Agregá un producto/);
            await snap('C2', 'create', 'cobrar-sin-productos', 'Cobrar sin productos: el aviso se ve en cada campo que falta y el foco va al primero.');
        });

        // ---------------- Completar venta ----------------
        const id = await crearVenta(page);
        const url = `/Venta/Edit/${id}`;
        if (!id) {
            noEjecutable('E1', 'edit', 'todos', 'El seed efímero no expone un cliente y un producto con stock.');
            noEjecutable('K1', 'credito', 'todos', 'Sin una venta para completar.');
        } else {
            await abrirVenta(page, id, 'productos');

            await escenario('E1', 'edit', 'productos', async () => {
                await expect(page.locator('[data-wizard-back]')).toBeHidden();
                await snap('E1', 'edit', 'productos', 'Paso 1, productos y cliente: sin «Volver» al ser el primero.');
            });
            await escenario('E2', 'edit', 'pago', async () => {
                await irAlPaso(page, 'pago');
                await expect(page.locator('[data-wizard-back]')).toBeVisible();
                await snap('E2', 'edit', 'pago', 'Paso 2, forma de pago, con «Volver» y «Continuar».');
            });
            await escenario('E3', 'edit', 'entrega', async () => {
                await irAlPaso(page, 'entrega');
                await snap('E3', 'edit', 'entrega', 'Paso 3, entrega.');
            });
            await escenario('E4', 'edit', 'revisar', async () => {
                await irAlPaso(page, 'revisar');
                await expect(page.locator('#btn-confirmar')).toBeInViewport();
                await snap('E4', 'edit', 'revisar', 'Paso 4, revisar y confirmar: resumen, factura y la acción principal.');
                await snap('E4b', 'edit', 'revisar-pagina-completa', 'Paso 4, página completa.', true);
            });

            // ---------------- Crédito (Edit con Crédito Personal preseleccionado, prevalidación simulada) ----------------
            await escenario('K0', 'credito', 'preparacion', async () => {
                await page.route(new RegExp(`${url}(\\?|$)`), async (route, request) => {
                    if (request.method() !== 'GET') { await route.continue(); return; }
                    const response = await route.fetch();
                    let body = await response.text();
                    body = body.replace(/<select id="select-tipo-pago"[\s\S]*?<\/select>/, (b) =>
                        b.replace(/\sselected="selected"/g, '').replace('<option value="5"', '<option value="5" selected="selected"'));
                    await route.fulfill({ response, body });
                });
                await page.route('**/api/ventas/PrevalidarCredito*', (r) => r.fulfill({ contentType: 'application/json', body: JSON.stringify(NO_VIABLE) }));
                await abrirVenta(page, id, 'pago');
            });
            await escenario('K1', 'credito', 'configuracion', async () => {
                await expect(page.locator('#step-panel-credito')).toBeVisible();
                await expect(page.locator('#panel-documentacion-faltante')).toBeVisible({ timeout: 10_000 });
                await snap('K1', 'credito', 'configuracion', 'Crédito del cliente debajo de la forma de pago (revisión simulada «no viable»).');
                await snap('K1b', 'credito', 'configuracion-pagina-completa', 'Forma de pago con crédito, página completa.', true);
            });
            await escenario('K2', 'credito', 'modal-documentacion', async () => {
                const abrir = page.locator('#btn-cargar-documentacion');
                if (!(await abrir.isVisible().catch(() => false))) {
                    noEjecutable('K2', 'credito', 'modal-documentacion', 'El botón «Resolver» de documentación no está visible en este escenario.');
                    return;
                }
                await abrir.click();
                await page.waitForTimeout(800);
                await snap('K2', 'credito', 'modal-documentacion', 'Modal de documentación abierto desde «Resolver».');
                await page.keyboard.press('Escape');
                await page.waitForTimeout(300);
            });
        }

        fs.writeFileSync(path.join(OUT, `manifest-${v.name}.json`), JSON.stringify(manifest, null, 2));
        expect(errores, `escenarios con error: ${JSON.stringify(manifest.filter((m) => m.resultado === 'error'))}`).toBe(0);
    });
}
