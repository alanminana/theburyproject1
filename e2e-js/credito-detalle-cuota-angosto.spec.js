// @ts-check
/**
 * P-3 — «Detalle por cuota» en un contenedor angosto.
 *
 * En el resumen lateral de la configuración del crédito (unos 275 px a 1366 de pantalla) la tabla de cuotas se desplazaba
 * horizontalmente: con un plan en dólares que financia gastos son cinco columnas de importes, y aun en pesos la columna Total
 * quedaba detrás del desplazamiento. Ahora, con el contenedor angosto, Capital, Recargo y Gastos pasan a una línea bajo el total
 * de cada cuota (container query de credito-module.css); con espacio, la tabla sigue con todas sus columnas.
 * El desglose del asistente no tenía el encabezado de gastos: la fila quedaba con una celda más que la cabecera.
 *
 * Sin app ni base: la tabla sale de cada vista real (ConfigurarVenta_tw.cshtml y _ConfigurarVentaEmbebida.cshtml), con
 * credito-module.css real; el JS real corre bajo CSP estricta y /Credito/SimularPlanVenta se responde con page.route.
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/credito-detalle-cuota-angosto.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** La tabla «Detalle por cuota» tal cual la vista: desde su contenedor desplazable hasta el cierre de la tabla. */
function tablaDe(vista) {
    const texto = leer(vista);
    const inicio = texto.search(/<div class="tbl-wrap"[^>]*aria-label="Detalle por cuota"/);
    const fin = texto.indexOf('</table>', inicio);
    if (inicio < 0 || fin < 0) throw new Error(`No se encontró la tabla de cuotas en ${vista}`);
    return texto.slice(inicio, fin + '</table>'.length).replace(/@\*[\s\S]*?\*@/g, '') + '</div>';
}

const VISTAS = {
    'pantalla de crédito': tablaDe('Views/Credito/ConfigurarVenta_tw.cshtml'),
    'desglose del asistente': tablaDe('Views/Credito/_ConfigurarVentaEmbebida.cshtml'),
};

// Plan en dólares que financia gastos (el caso de P-3), 6 cuotas, la primera sin recargo. Importes de una venta grande.
const SIM = {
    moneda: 'USD', cuotaEstimada: 41666.67, tasaAplicada: 20, interesTotal: 40000, totalVenta: 200000, anticipo: 0, montoFinanciado: 200000,
    gastosAdministrativos: 3600, gastosFinanciados: true, totalAPagar: 243600, fuentePorcentaje: 'Plan', semaforoEstado: 'sinDatos',
    cuotasSinRecargo: [1],
    cuotas: Array.from({ length: 6 }, (_, i) => ({ numeroCuota: i + 1, capital: 33333.33, interes: i === 0 ? 0 : 8000, gastos: 600, total: i === 0 ? 33933.33 : 41933.33 })),
};

const pagina = (tabla, ancho) => `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<link rel="stylesheet" href="/credito-module.css"><style>.hidden{display:none}body{margin:0;font:14px/1.4 system-ui,sans-serif}</style></head><body>
<form action="/Credito/ConfigurarVenta" method="post" id="form-configurar-credito">
  <div data-credito-config>
    <input type="hidden" id="hdn-monto-venta" name="Monto" value="200000">
    <input type="hidden" id="hdn-monto-financiado" name="MontoFinanciado" value="200000">
    <input type="hidden" id="hdn-venta-id" name="VentaId" value="1">
    <input id="txt-anticipo" name="Anticipo" type="number" step="0.01" min="0" value="0" aria-label="Anticipo">
    <span id="txt-monto-financiado"></span>
    <input id="txt-cuotas" name="CantidadCuotas" type="number" min="1" max="12" value="6" aria-label="Cantidad de cuotas">
    <span id="cuotas-rango-info"></span>
    <input id="txt-tasa" readonly aria-label="Porcentaje">
    <input id="txt-gastos" name="GastosAdministrativos" type="number" step="0.01" min="0" value="3600" aria-label="Gastos">
    <input id="txt-fecha-primera-cuota" name="FechaPrimeraCuota" type="date" value="2030-01-15" aria-label="Primera cuota">
    <div id="plan-cuota-detalle">Cuota</div><span id="plan-cuota-estimada"></span><span id="plan-cuotas-label"></span>
    <span id="plan-tasa"></span><span id="plan-interes"></span><span id="plan-capital"></span><span id="plan-gastos"></span>
    <span id="plan-total"></span><div id="plan-fecha-container" class="hidden"><span id="plan-fecha-pago"></span></div>
    <div id="plan-simulando" class="hidden"></div><div id="plan-error" class="hidden"></div>
    <div id="contenedor" style="width:${ancho}px"><div class="sec-sub">Detalle por cuota<span data-plan-cuotas-moneda></span></div>${tabla}</div>
    <button type="submit" id="btn-confirmar-credito">Confirmar crédito</button>
  </div>
</form>
<script id="cliente-config-data" data-credito-json="cliente-config" type="application/json">${JSON.stringify({ cuotasHabilitadas: [{ cantidadCuotas: 6, tasaMensual: 3 }] })}</script>
${['shared-ui.js', 'input-rules.js', 'credito-module.js', 'configurar-venta-credito.js'].map((s) => `<script src="/${s}"></script>`).join('')}
</body></html>`;

async function montar(page, tabla, ancho) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/credito-module.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/credito-module.css') });
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: pagina(tabla, ancho),
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname === '/Credito/SimularPlanVenta') return route.fulfill({ json: SIM });
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    await expect(page.locator('#plan-cuotas-tabla-body tr')).toHaveCount(6);
    return errores;
}

/** Encabezados y celdas visibles de cada fila, desplazamiento del contenedor y textos del desglose visible. */
const leerTabla = (page) => page.evaluate(() => {
    const t = /** @type {HTMLTableElement} */ (document.querySelector('#plan-cuotas-tabla'));
    const w = /** @type {HTMLElement} */ (t.closest('.tbl-wrap'));
    const visible = (el) => el.getClientRects().length > 0;
    return {
        desborde: w.scrollWidth - w.clientWidth,
        encabezados: [...t.tHead.rows[0].cells].filter(visible).map((c) => c.textContent.trim()),
        celdasPorFila: [...t.tBodies[0].rows].map((r) => [...r.cells].filter(visible).length),
        desgloses: [...t.querySelectorAll('.cuota-desglose')].filter(visible).map((d) => d.textContent.replace(/\s+/g, ' ').trim()),
    };
});

for (const [nombre, tabla] of Object.entries(VISTAS)) {
    test.describe(`Detalle por cuota, ${nombre}`, () => {
        test.use({ viewport: { width: 1366, height: 768 } });

        test('en unos 275 px (resumen lateral a 1366) no se desplaza: Capital, Recargo y Gastos pasan bajo el total', async ({ page }) => {
            const errores = await montar(page, tabla, 275);
            const t = await leerTabla(page);
            expect(t.desborde, 'la tabla no debe desplazarse horizontalmente').toBeLessThanOrEqual(0);
            expect(t.encabezados).toEqual(['N°', 'Total']);
            expect(t.celdasPorFila).toEqual(Array(6).fill(2));
            expect(t.desgloses).toHaveLength(6);
            expect(t.desgloses[0]).toBe('Capital 33.333,33 Recargo 0,00 Sin recargo Gastos 600,00');
            expect(t.desgloses[1]).toBe('Capital 33.333,33 Recargo 8.000,00 Gastos 600,00');
            await expect(page.locator('[data-plan-cuotas-moneda]')).toHaveText(' · importes en US$');
            expect(errores).toEqual([]);
        });

        test('con espacio la tabla conserva sus cinco columnas, alineadas con la cabecera, y sin desglose repetido', async ({ page }) => {
            const errores = await montar(page, tabla, 900);
            const t = await leerTabla(page);
            expect(t.desborde).toBeLessThanOrEqual(0);
            expect(t.encabezados).toEqual(['N°', 'Capital', 'Recargo', 'Gastos', 'Total']);
            expect(t.celdasPorFila).toEqual(Array(6).fill(5));
            expect(t.desgloses).toEqual([]);
            expect(errores).toEqual([]);
        });
    });
}
