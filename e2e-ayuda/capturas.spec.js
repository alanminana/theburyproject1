// @ts-check
/**
 * Capturas reales del centro de ayuda. Cada entrada de CAPTURAS corresponde a una CapturaAyuda del catálogo
 * (Helpers/Ayuda/CatalogoAyuda.cs): AyudaCatalogoTests falla si falta un archivo o si queda uno huérfano.
 * El manifiesto guarda, por captura, las vistas de origen y su hash: scripts/ayuda/capturas-desactualizadas.mjs avisa
 * cuando una vista cambió después de la captura. Solo datos sintéticos (playwright.ayuda.config.js).
 */
const { test, expect } = require('playwright/test');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const RAIZ = path.resolve(__dirname, '..');
const SALIDA = path.join(RAIZ, 'wwwroot', 'ayuda', 'capturas');
const VIEWPORTS = [
    { sufijo: '1366', width: 1366, height: 768 },
    { sufijo: '390', width: 390, height: 844 },
];

/**
 * Fechas y horas cambian entre corridas: se tapan las visibles para que las capturas sean estables. data-ayuda-volatil marca otro dato variable.
 * La versión del ERP al pie del menú cambia con cada commit.
 */
const VOLATILES = 'time, [data-ayuda-volatil], [data-version-erp]';

const CAPTURAS = [
    {
        archivo: 'ventas/hacer-una-venta/asistente',
        url: '/Venta/Create',
        listo: '#cotizacion-producto-buscar',
        origen: ['Views/Venta/Create_tw.cshtml', 'Views/Venta/_VentaWizardForm.cshtml', 'Views/Cotizacion/_CotizadorForm.cshtml'],
    },
    {
        archivo: 'moneda/actualizar-cotizacion/pantalla',
        url: '/ConfiguracionMoneda',
        listo: '#vigente-titulo',
        origen: ['Views/ConfiguracionMoneda/_DolarHoy.cshtml', 'Views/Shared/Components/DolarCotizacion/Encabezado.cshtml'],
    },
    {
        archivo: 'proveedores/cargar-un-proveedor/listado',
        url: '/Proveedor',
        listo: '#filtro-buscar',
        origen: ['Views/Proveedor/Index_tw.cshtml', 'Views/Proveedor/_ProveedoresResultados.cshtml'],
    },
    {
        archivo: 'proveedores/orden-de-compra/listado',
        url: '/OrdenCompra',
        listo: '#oc-buscar',
        origen: ['Views/OrdenCompra/Index_tw.cshtml', 'Views/OrdenCompra/_OrdenesResultados.cshtml', 'Views/OrdenCompra/_OrdenCompraFila.cshtml'],
    },
    {
        archivo: 'inventario/buscar-un-producto/listado',
        url: '/Catalogo',
        listo: '[data-ayuda-ancla="inventario-tabla"]',
        origen: ['Views/Catalogo/Index_tw.cshtml', 'Views/Catalogo/_Productos.cshtml', 'Views/Catalogo/_ProductosResultados.cshtml'],
    },
    {
        archivo: 'inventario/alertas-de-stock/listado',
        url: '/Catalogo?tab=alertas',
        listo: '[data-ayuda-ancla="inventario-alertas"]',
        origen: ['Views/Catalogo/Index_tw.cshtml', 'Views/AlertaStock/_AlertaStockListadoPartial.cshtml'],
    },
    {
        archivo: 'inventario/ajustar-stock/movimientos',
        url: '/Catalogo?tab=movimientos',
        listo: '#filtro-producto-id',
        origen: ['Views/Catalogo/Index_tw.cshtml', 'Views/MovimientoStock/_MovimientoStockListadoPartial.cshtml'],
    },
    {
        archivo: 'seguridad/crear-usuario/listado',
        url: '/Seguridad?tab=usuarios',
        listo: '#searchUsuarios',
        origen: ['Views/Seguridad/Index.cshtml', 'Views/Shared/_SeguridadUsuariosTab.cshtml'],
    },
    {
        archivo: 'seguridad/crear-rol/listado',
        url: '/Seguridad?tab=roles',
        listo: '#searchRoles',
        origen: ['Views/Seguridad/Index.cshtml', 'Views/Shared/_SeguridadRolesTab.cshtml'],
    },
];

/** La URL como texto literal dentro de una expresión regular (la de Alertas lleva «?»). */
const literal = (texto) => texto.replace(/[.*+?^${}()|[\]\\/]/g, '\\$&');

const hash = (relativa) => crypto.createHash('sha256').update(fs.readFileSync(path.join(RAIZ, relativa))).digest('hex').slice(0, 16);

test('capturas del centro de ayuda', async ({ page }) => {
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(String(e)));

    const manifiesto = [];
    for (const captura of CAPTURAS) {
        for (const vp of VIEWPORTS) {
            await page.setViewportSize({ width: vp.width, height: vp.height });
            await page.goto(captura.url, { waitUntil: 'networkidle' });
            await expect(page, `${captura.url} redirigió: falta sesión o permiso`).toHaveURL(new RegExp(literal(captura.url), 'i'));
            await page.locator(captura.listo).waitFor({ state: 'visible' });
            await page.evaluate(() => document.fonts.ready);

            const destino = path.join(SALIDA, ...`${captura.archivo}-${vp.sufijo}.png`.split('/'));
            fs.mkdirSync(path.dirname(destino), { recursive: true });
            await page.screenshot({
                path: destino,
                animations: 'disabled',
                caret: 'hide',
                mask: [page.locator(VOLATILES).filter({ visible: true })],
                maskColor: '#334155',
            });
            manifiesto.push({
                archivo: `${captura.archivo}-${vp.sufijo}.png`,
                url: captura.url,
                viewport: `${vp.width}x${vp.height}`,
                origen: captura.origen.map((o) => ({ vista: o, hash: hash(o) })),
            });
        }
    }

    fs.writeFileSync(path.join(SALIDA, 'manifest.json'), JSON.stringify({ capturas: manifiesto }, null, 2) + '\n');
    expect(errores, 'errores de consola durante las capturas').toEqual([]);
});
