// @ts-check
/**
 * A5 — Configurar el crédito de una venta: la cantidad de cuotas es entera.
 *
 * Antes, con «9,5» cuotas se simulaba (y se mostraba) el plan de 9; al salir del campo, si 9 no estaba habilitada, el valor
 * saltaba en silencio a la cantidad de un plan cercano. El servidor rechaza un número de cuotas no entero al confirmar. Ahora
 * lo que no es entero queda inválido con un aviso, no se simula ni se acerca a un plan, y «Confirmar crédito» queda
 * deshabilitado hasta corregirlo.
 *
 * Sin app ni base: el campo de cuotas y los avisos del plan salen de la vista real (ConfigurarVenta_tw.cshtml); el JS real
 * (shared-ui.js, credito-module.js, configurar-venta-credito.js) corre bajo CSP estricta y /Credito/SimularPlanVenta se
 * responde con page.route (cada pedido se registra). Un navegador por idioma: <input type=number> toma los separadores del
 * idioma de Chromium, no del «locale» de Playwright.
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/credito-cuotas-enteras.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');
const { proxy } = require('../playwright.sin-internet.js');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const VISTA = leer('Views/Credito/ConfigurarVenta_tw.cshtml');

const MSG = 'La cantidad de cuotas debe ser un número entero.';

/** Primer fragmento de la vista que va de `desde` hasta `hasta` (inclusive). */
function fragmento(desde, hasta) {
    const inicio = VISTA.search(desde);
    const fin = VISTA.indexOf(hasta, inicio);
    if (inicio < 0 || fin < 0) throw new Error(`No se encontró el fragmento ${desde} en ConfigurarVenta_tw.cshtml`);
    return VISTA.slice(inicio, fin + hasta.length);
}

// Etiqueta y campo de cuotas tal cual la vista (type=number sin step: vale el 1 del navegador), con los valores de Razor resueltos.
const CAMPO_CUOTAS = (fragmento(/<label asp-for="CantidadCuotas"/, '</label>') + '\n' + fragmento(/<input asp-for="CantidadCuotas"/, '/>'))
    .replace(/asp-for="CantidadCuotas"\s*/g, '')
    .replace('<input ', '<input name="CantidadCuotas" value="12" ')
    .replace('min="@Model.CuotasMinPermitidas"', 'min="3"')
    .replace('max="@Model.CuotasMaxPermitidas"', 'max="12"')
    .replace(/\s*disabled="@Model\.SinPlanesCompatibles"/, '');
const AVISOS_PLAN = fragmento(/<div id="plan-simulando"/, '</div>') + '\n' + fragmento(/<div id="plan-error"/, '</div>');

// Planes habilitados para la venta: 3, 6, 9 y 12 cuotas (la lista la arma el servidor en cliente-config).
const CLIENTE_CONFIG = { cuotasHabilitadas: [3, 6, 9, 12].map((cantidadCuotas) => ({ cantidadCuotas, tasaMensual: 5 })) };

const SIM = (cuotas) => ({
    cuotaEstimada: 1000, tasaAplicada: 5, interesTotal: 100, totalVenta: 10000, anticipo: 0, montoFinanciado: 10000,
    gastosAdministrativos: 0, totalAPagar: 10100, fuentePorcentaje: 'Plan', semaforoEstado: 'sinDatos', cuotasSinRecargo: [],
    cuotas: Array.from({ length: cuotas }, (_, i) => ({ numeroCuota: i + 1, capital: 900, interes: 100, gastos: 0, total: 1000 })),
});

const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<style>.hidden{display:none}</style></head><body>
<form action="/Credito/ConfigurarVenta" method="post" id="form-configurar-credito">
  <div data-credito-config>
    <input type="hidden" id="hdn-monto-venta" name="Monto" value="10000">
    <input type="hidden" id="hdn-monto-financiado" name="MontoFinanciado" value="10000">
    <input type="hidden" id="hdn-venta-id" name="VentaId" value="1">
    <input id="txt-anticipo" name="Anticipo" type="number" step="0.01" min="0" value="0" aria-label="Anticipo">
    <span id="txt-monto-financiado"></span>
    ${CAMPO_CUOTAS}
    <span id="cuotas-rango-info"></span>
    <input id="txt-tasa" readonly aria-label="Porcentaje">
    <input id="txt-gastos" name="GastosAdministrativos" type="number" step="0.01" min="0" value="0" aria-label="Gastos">
    <input id="txt-fecha-primera-cuota" name="FechaPrimeraCuota" type="date" value="2030-01-15" aria-label="Primera cuota">
    <div id="plan-cuota-detalle">Cuota</div><span id="plan-cuota-estimada"></span><span id="plan-cuotas-label"></span>
    <span id="plan-tasa"></span><span id="plan-interes"></span><span id="plan-capital"></span><span id="plan-gastos"></span>
    <span id="plan-total"></span><div id="plan-fecha-container" class="hidden"><span id="plan-fecha-pago"></span></div>
    ${AVISOS_PLAN}
    <button type="submit" id="btn-confirmar-credito">Confirmar crédito</button>
  </div>
</form>
<script id="cliente-config-data" data-credito-json="cliente-config" type="application/json">${JSON.stringify(CLIENTE_CONFIG)}</script>
${['shared-ui.js', 'input-rules.js', 'credito-module.js', 'configurar-venta-credito.js'].map((s) => `<script src="/${s}"></script>`).join('')}
</body></html>`;

async function montar(page) {
    const simuladas = [];
    const envios = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: PAGINA,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname === '/Credito/SimularPlanVenta') {
            const cuotas = url.searchParams.get('cuotas');
            simuladas.push(cuotas);
            return route.fulfill({ json: SIM(Number(cuotas)) });
        }
        envios.push({ metodo: req.method(), ruta: url.pathname });
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);

    const cuotas = page.getByLabel('Cantidad de cuotas', { exact: true });
    const confirmar = page.locator('#btn-confirmar-credito');
    // La simulación inicial (12 cuotas) se resuelve antes: de acá en adelante solo cuenta lo tecleado.
    await expect.poll(() => simuladas).toEqual(['12']);
    await expect(confirmar).toBeEnabled();
    simuladas.length = 0;

    const teclear = async (texto) => {
        await cuotas.click();
        await page.keyboard.press('ControlOrMeta+a');
        await page.keyboard.type(texto);
    };
    // Más que la espera de la simulación (400 ms): si algo se fuera a simular, ya se pidió.
    const asentar = () => page.waitForTimeout(700);
    const validationMessage = () => cuotas.evaluate((el) => /** @type {HTMLInputElement} */ (el).validationMessage);
    return { simuladas, envios, errores, cuotas, confirmar, teclear, asentar, validationMessage };
}

// Lo que cada idioma escribe como decimal. En inglés «9,5» no es un decimal: Chromium lee la coma como separador de miles (95).
const CASOS = { 'es-AR': { decimales: ['9,5', '9.5'], sinPlan: '10,5' }, 'en-US': { decimales: ['9.5'], sinPlan: '10.5' } };

for (const [idioma, { decimales, sinPlan }] of Object.entries(CASOS)) {
    test.describe(`cuotas con el navegador en ${idioma}`, () => {
        let navegador, page;
        test.beforeEach(async ({ playwright, browserName }) => {
            navegador = await playwright[browserName].launch(browserName === 'chromium'
                ? { proxy, args: [`--lang=${idioma}`], env: { ...process.env, LANGUAGE: idioma } } : { proxy });
            page = await navegador.newPage({ locale: idioma });
        });
        test.afterEach(() => navegador.close());

        for (const texto of decimales) {
            test(`«${texto}» cuotas no simula el plan truncado: queda inválida, con aviso y sin confirmar`, async () => {
                const { simuladas, envios, errores, cuotas, confirmar, teclear, asentar, validationMessage } = await montar(page);
                await teclear(texto);
                await asentar();

                // No se pidió ni se muestra un plan de 9 cuotas; el campo conserva lo escrito.
                expect(simuladas).not.toContain('9');
                expect(Number(await cuotas.inputValue())).toBe(9.5);
                await expect(page.locator('#plan-cuotas-label')).not.toHaveText('9');
                await expect(page.locator('#plan-error')).toBeVisible();
                await expect(page.locator('#plan-error')).toHaveText(MSG);
                await expect(cuotas).toHaveAttribute('aria-invalid', 'true');
                await expect(cuotas).toHaveAccessibleDescription(MSG);
                await expect(cuotas).toBeFocused(); // el aviso no le saca el foco al operador
                expect(await validationMessage()).toBe(MSG);
                await expect(confirmar).toBeDisabled();

                // Al salir del campo tampoco se ajusta a un plan ni se simula; Enter no envía.
                await page.keyboard.press('Tab');
                await asentar();
                expect(Number(await cuotas.inputValue())).toBe(9.5);
                await cuotas.press('Enter');
                await asentar();
                expect(simuladas).toEqual([]);
                expect(envios).toEqual([]);
                await expect(confirmar).toBeDisabled();

                // Corregido, se simula lo que se ve y se puede confirmar.
                await teclear('6');
                await expect.poll(() => simuladas).toEqual(['6']);
                await expect(page.locator('#plan-error')).toBeHidden();
                await expect(cuotas).not.toHaveAttribute('aria-invalid', 'true');
                expect(await validationMessage()).toBe('');
                await expect(page.locator('#plan-cuotas-label')).toHaveText('6');
                await expect(confirmar).toBeEnabled();
                expect(errores).toEqual([]);
            });
        }

        test(`«${sinPlan}» cuotas no salta en silencio al plan habilitado más cercano`, async () => {
            const { simuladas, cuotas, confirmar, teclear, asentar } = await montar(page);
            await teclear(sinPlan);
            await page.keyboard.press('Tab');
            await asentar();

            expect(Number(await cuotas.inputValue())).toBe(10.5);
            expect(simuladas).toEqual([]);
            await expect(page.locator('#plan-error')).toHaveText(MSG);
            await expect(confirmar).toBeDisabled();
        });
    });
}
