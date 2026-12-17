// @ts-check
/**
 * Configurar el crédito de una venta: la simulación del plan (/Credito/SimularPlanVenta) que falla, no responde o llega
 * fuera de orden.
 *
 * Antes, un 400 (o un 500, o la red caída) mostraba el error pero dejaba el saldo a financiar en «Calculando…» para siempre,
 * con el plan anterior a la vista; un pedido sin respuesta no terminaba nunca, y un error que llegaba tarde podía pisar el
 * plan de la simulación vigente. Ahora el resumen queda en «—», el error se ve, Confirmar queda deshabilitado, el pedido
 * tiene tiempo límite, una simulación nueva cancela la anterior y ninguna respuesta obsoleta cambia lo que se ve.
 *
 * Sin app ni base: el JS real (shared-ui.js, input-rules.js, credito-module.js, configurar-venta-credito.js) corre bajo CSP
 * estricta con los avisos del plan de la vista real (ConfigurarVenta_tw.cshtml); cada simulación se responde con page.route.
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/credito-simulacion-errores.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const VISTA = leer('Views/Credito/ConfigurarVenta_tw.cshtml');
const TIMEOUT_MS = 800;

/** Primer fragmento de la vista que va de `desde` hasta `hasta` (inclusive). */
function fragmento(desde, hasta) {
    const inicio = VISTA.search(desde);
    const fin = VISTA.indexOf(hasta, inicio);
    if (inicio < 0 || fin < 0) throw new Error(`No se encontró el fragmento ${desde} en ConfigurarVenta_tw.cshtml`);
    return VISTA.slice(inicio, fin + hasta.length);
}

// Etiqueta y campo de cuotas tal cual la vista, con los valores de Razor resueltos (mismo recorte que credito-cuotas-enteras.spec.js).
const CAMPO_CUOTAS = (fragmento(/<label asp-for="CantidadCuotas"/, '</label>') + '\n' + fragmento(/<input asp-for="CantidadCuotas"/, '/>'))
    .replace(/asp-for="CantidadCuotas"\s*/g, '')
    .replace('<input ', '<input name="CantidadCuotas" value="12" ')
    .replace('min="@Model.CuotasMinPermitidas"', 'min="3"')
    .replace('max="@Model.CuotasMaxPermitidas"', 'max="12"')
    .replace(/\s*disabled="@Model\.SinPlanesCompatibles"/, '');
const AVISOS_PLAN = fragmento(/<div id="plan-simulando"/, '</div>') + '\n' + fragmento(/<div id="plan-error"/, '</div>');
const CLIENTE_CONFIG = { cuotasHabilitadas: [3, 6, 9, 12].map((cantidadCuotas) => ({ cantidadCuotas, tasaMensual: 5 })) };

// La cuota estimada identifica la simulación: 1.000 + cantidad de cuotas (12 → $ 1.012,00; 9 → $ 1.009,00).
const SIM = (cuotas) => ({
    cuotaEstimada: 1000 + cuotas, tasaAplicada: 5, interesTotal: 100, totalVenta: 10000, anticipo: 0, montoFinanciado: 10000,
    gastosAdministrativos: 0, totalAPagar: 10100, fuentePorcentaje: 'Plan', semaforoEstado: 'sinDatos', cuotasSinRecargo: [],
    cuotas: Array.from({ length: cuotas }, (_, i) => ({ numeroCuota: i + 1, capital: 900, interes: 100, gastos: 0, total: 1000 + cuotas })),
});

const PAGINA = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<style>.hidden{display:none}</style></head><body>
<form action="/Credito/ConfigurarVenta" method="post" id="form-configurar-credito">
  <div data-credito-config data-simulacion-timeout-ms="${TIMEOUT_MS}">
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

/**
 * Monta la página. Cada simulación después de la inicial la responde la próxima función de `respuestas`
 * (si no hay, éxito inmediato). Devuelve los pedidos y los que el navegador canceló.
 */
async function montar(page) {
    /** @type {Array<(route: import('playwright/test').Route, cuotas: number) => Promise<void>>} */
    const respuestas = [];
    const pedidos = [];
    const cancelados = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });
    page.on('requestfailed', (r) => { if (r.url().includes('/Credito/SimularPlanVenta')) cancelados.push(new URL(r.url()).searchParams.get('cuotas')); });
    let inicial = true;
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: PAGINA,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname === '/Credito/SimularPlanVenta') {
            const cuotas = Number(url.searchParams.get('cuotas'));
            pedidos.push(cuotas);
            const responder = inicial ? null : respuestas.shift();
            inicial = false;
            return responder ? responder(route, cuotas) : route.fulfill({ json: SIM(cuotas) });
        }
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);

    const ui = {
        cuotas: page.getByLabel('Cantidad de cuotas', { exact: true }),
        confirmar: page.locator('#btn-confirmar-credito'),
        saldo: page.locator('#txt-monto-financiado'),
        cuota: page.locator('#plan-cuota-estimada'),
        total: page.locator('#plan-total'),
        error: page.locator('#plan-error'),
        simulando: page.locator('#plan-simulando'),
    };
    // La simulación inicial (12 cuotas) se resuelve con éxito: hay un plan a la vista antes de cada caso.
    await expect(ui.cuota).toContainText('1.012');
    await expect(ui.confirmar).toBeEnabled();
    // Escribe la cantidad y sale del campo, como el operador: el «change» del campo y el «input» se agendan en una sola simulación.
    // (Si el foco quedara en el campo, el error de la simulación lo mueve al aviso y ese «change» agenda otra con los mismos valores.)
    const teclear = async (texto) => {
        await ui.cuotas.click();
        await page.keyboard.press('ControlOrMeta+a');
        await page.keyboard.type(texto);
        await page.keyboard.press('Tab');
    };
    return { respuestas, pedidos, cancelados, errores, teclear, ...ui };
}

/** Sin plan calculado: ni «Calculando…» ni el plan anterior; error visible y Confirmar deshabilitado. */
async function esperarPlanNoDisponible(ui, mensaje) {
    await expect(ui.error).toBeVisible();
    await expect(ui.error).toContainText(mensaje);
    await expect(ui.saldo).toHaveText('—');
    await expect(ui.cuota).toHaveText('—');
    await expect(ui.total).toHaveText('—');
    await expect(ui.simulando).toBeHidden();
    await expect(ui.confirmar).toBeDisabled();
}

/** Un pedido retenido que se libera después: si el navegador ya lo canceló, fulfill falla y no importa. */
function retener() {
    let liberar;
    const liberado = new Promise((r) => { liberar = r; });
    /** @type {(route: import('playwright/test').Route, cuotas: number) => Promise<void>} */
    const responder = async (route, cuotas) => {
        const respuesta = await liberado;
        await route.fulfill(typeof respuesta === 'function' ? respuesta(cuotas) : respuesta).catch(() => {});
    };
    return { responder, liberar };
}

test.describe('simulación del plan de crédito', () => {
    test('400 con mensaje: se ve el error del servidor y el resumen queda sin plan', async ({ page }) => {
        const ui = await montar(page);
        ui.respuestas.push((route) => route.fulfill({ status: 400, json: { error: 'El anticipo no puede superar el total de la venta.' } }));
        await ui.teclear('9');
        await esperarPlanNoDisponible(ui, 'El anticipo no puede superar el total de la venta.');
        expect(ui.errores).toEqual([]);
    });

    test('500 sin cuerpo: mensaje genérico y el resumen queda sin plan', async ({ page }) => {
        const ui = await montar(page);
        ui.respuestas.push((route) => route.fulfill({ status: 500, body: '' }));
        await ui.teclear('9');
        await esperarPlanNoDisponible(ui, 'No se pudo calcular el plan.');
        expect(ui.errores).toEqual([]);
    });

    test('la red falla: aviso de conexión y el resumen queda sin plan', async ({ page }) => {
        const ui = await montar(page);
        ui.respuestas.push((route) => route.abort('failed'));
        await ui.teclear('9');
        await esperarPlanNoDisponible(ui, 'No se pudo contactar al servidor');
    });

    test('el servidor no responde: al vencer el tiempo límite el plan queda en error, no «Calculando…»', async ({ page }) => {
        const ui = await montar(page);
        const colgado = retener();
        ui.respuestas.push(colgado.responder);
        await ui.teclear('9');
        await expect(ui.simulando).toBeVisible();
        await esperarPlanNoDisponible(ui, 'está tardando demasiado');
        expect(ui.cancelados).toContain('9');
        // Si la respuesta llegara después, ya no cambia nada.
        colgado.liberar({ json: SIM(9) });
        await page.waitForTimeout(300);
        await expect(ui.saldo).toHaveText('—');
        await expect(ui.error).toBeVisible();
    });

    test('una simulación nueva cancela la anterior y la respuesta vieja no pisa la vigente', async ({ page }) => {
        const ui = await montar(page);
        const lenta = retener();
        ui.respuestas.push(lenta.responder); // 6 cuotas: queda en vuelo
        await ui.teclear('6');
        await expect.poll(() => ui.pedidos).toEqual([12, 6]);
        await ui.teclear('9'); // la simulación de 9 cuotas responde enseguida
        await expect(ui.cuota).toContainText('1.009');
        await expect(ui.confirmar).toBeEnabled();
        expect(ui.cancelados).toContain('6');
        // Llega tarde la de 6 cuotas, con éxito o con error: lo vigente sigue siendo el plan de 9.
        lenta.liberar((cuotas) => ({ json: SIM(cuotas) }));
        await page.waitForTimeout(300);
        await expect(ui.cuota).toContainText('1.009');
        await expect(ui.error).toBeHidden();
        await expect(ui.confirmar).toBeEnabled();
    });

    test('una respuesta vieja que llega durante la espera de la nueva simulación no pinta su plan ni habilita Confirmar', async ({ page }) => {
        const ui = await montar(page);
        const lenta = retener();
        const nueva = retener();
        ui.respuestas.push(lenta.responder, nueva.responder); // 6 cuotas en vuelo; 9 cuotas retenida hasta el final
        await ui.teclear('6');
        await expect.poll(() => ui.pedidos).toEqual([12, 6]);
        await ui.teclear('9');
        // Dentro de los 400 ms de espera, antes de que salga el pedido de 9 cuotas, llega la respuesta de 6.
        lenta.liberar((cuotas) => ({ json: SIM(cuotas) }));
        await page.waitForTimeout(150);
        // Lecturas instantáneas, sin los reintentos de expect: lo que se prueba es justamente el estado intermedio.
        expect(await ui.confirmar.isDisabled()).toBe(true);
        expect(await ui.cuota.textContent()).not.toContain('1.006');
        expect(ui.cancelados).toContain('6');
        await expect.poll(() => ui.pedidos).toEqual([12, 6, 9]);
        expect(await ui.cuota.textContent()).not.toContain('1.006');
        expect(await ui.confirmar.isDisabled()).toBe(true);
        nueva.liberar((cuotas) => ({ json: SIM(cuotas) }));
        await expect(ui.cuota).toContainText('1.009');
        await expect(ui.confirmar).toBeEnabled();
        expect(ui.errores).toEqual([]);
    });

    test('un error que llega tarde no reemplaza el plan vigente', async ({ page }) => {
        const ui = await montar(page);
        const lenta = retener();
        ui.respuestas.push(lenta.responder);
        await ui.teclear('6');
        await expect.poll(() => ui.pedidos).toEqual([12, 6]);
        await ui.teclear('9');
        await expect(ui.cuota).toContainText('1.009');
        lenta.liberar({ status: 400, json: { error: 'Error obsoleto' } });
        await page.waitForTimeout(300);
        await expect(ui.error).toBeHidden();
        await expect(ui.saldo).not.toHaveText('—');
        await expect(ui.cuota).toContainText('1.009');
        await expect(ui.confirmar).toBeEnabled();
    });

    test('después de un error, una simulación correcta vuelve a mostrar el plan y habilita Confirmar', async ({ page }) => {
        const ui = await montar(page);
        ui.respuestas.push((route) => route.fulfill({ status: 400, json: { error: 'Valores inválidos.' } }));
        await ui.teclear('6');
        await esperarPlanNoDisponible(ui, 'Valores inválidos.');
        await ui.teclear('9');
        await expect(ui.error).toBeHidden();
        await expect(ui.cuota).toContainText('1.009');
        await expect(ui.saldo).not.toHaveText('—');
        await expect(ui.saldo).not.toHaveText('Calculando…');
        await expect(ui.confirmar).toBeEnabled();
    });
});
