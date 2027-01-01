// @ts-check
/**
 * Interacciones de Reportes (tanda visual 4): atajos de período, rango de fechas invertido, doble envío,
 * detalle de comisiones y rankings.
 *
 * Sin app ni base: el JS real (csp-actions.js, shared-ui.js, reportes-ui.js) sobre una página sintética. Los
 * bloques estáticos (atajos y aviso de rango) se toman de la vista real para que el contrato no se separe.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const raiz = path.join(__dirname, '..');
const leer = (ruta) => fs.readFileSync(path.join(raiz, ruta), 'utf8');
const ORIGEN = 'http://reportes.test';

const VENTAS = leer('Views/Reporte/Ventas_tw.cshtml');
const COMISIONES = leer('Views/Reporte/ComisionesVendedores_tw.cshtml');

const ERROR_RANGO = VENTAS.match(/<p id="rep-error-rango"[^>]*><\/p>/)[0];
const ATAJOS = VENTAS.slice(VENTAS.indexOf('<div class="rep-atajos"'), VENTAS.indexOf('<div class="rep-filtros__botones"'));

const PAGINA = `<!doctype html><html lang="es"><body><div class="rep-page">
<form method="post" action="/generar" data-rep-filtros data-prevent-double-submit>
  <label>Desde <input type="date" name="FechaDesde" value="2026-01-05"></label>
  <label>Hasta <input type="date" name="FechaHasta" value="2026-01-20"></label>
  ${ERROR_RANGO}
  ${ATAJOS}
  <button type="submit">Generar reporte</button>
</form>
<table><tbody>
  <tr data-action="call" data-fn="toggleVendorDetail" data-args='["detalle-0","$el"]' class="rep-fila-vendedor">
    <td><button type="button" aria-expanded="false" aria-controls="detalle-0" aria-label="Ver ventas de vendedor">
      <span data-toggle-icon="detalle-0">expand_more</span></button></td>
    <td>vendedor</td>
  </tr>
  <tr id="detalle-0" hidden><td colspan="2">detalle</td></tr>
</tbody></table>
<button type="button" data-rank-toggle="productos" data-rank-target="a" aria-pressed="true">Más vendidos</button>
<button type="button" data-rank-toggle="productos" data-rank-target="b" aria-pressed="false">Menos vendidos</button>
<ol data-rank-list="productos" data-rank-key="a"><li>A</li></ol>
<ol data-rank-list="productos" data-rank-key="b" hidden><li>B</li></ol>
</div></body></html>`;

/** Monta la página y devuelve el contador de envíos; la respuesta queda retenida hasta llamar a `liberar`. */
async function montar(page, ahora = '2026-03-15T15:00:00Z') {
    const envios = [];
    let liberar = () => {};
    const retenido = new Promise((resolve) => { liberar = () => resolve(undefined); });
    await page.clock.setFixedTime(new Date(ahora));
    await page.route(`${ORIGEN}/**`, async (route) => {
        if (route.request().method() === 'POST') {
            envios.push(route.request().postData());
            await retenido;
            return route.fulfill({ status: 204 });
        }
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: PAGINA });
    });
    await page.goto(`${ORIGEN}/`);
    for (const js of ['csp-actions.js', 'shared-ui.js', 'reportes-ui.js']) {
        await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js', js) });
    }
    return { envios, liberar };
}

const fechas = (page) => page.evaluate(() =>
    Array.from(document.querySelectorAll('input[type="date"]')).map((i) => /** @type {HTMLInputElement} */ (i).value));

test('los atajos completan el período y marcan el elegido, sin enviar', async ({ page }) => {
    const { envios } = await montar(page);
    const casos = [
        ['Hoy', ['2026-03-15', '2026-03-15']],
        ['Este mes', ['2026-03-01', '2026-03-15']],
        ['Mes anterior', ['2026-02-01', '2026-02-28']],
        ['Este año', ['2026-01-01', '2026-03-15']],
    ];
    for (const [nombre, esperado] of casos) {
        const boton = page.getByRole('button', { name: String(nombre), exact: true });
        await boton.click();
        expect(await fechas(page)).toEqual(esperado);
        await expect(boton).toHaveAttribute('aria-pressed', 'true');
        await expect(page.locator('[data-rep-periodo][aria-pressed="true"]')).toHaveCount(1);
    }
    expect(envios).toHaveLength(0);
});

test('los atajos usan el día de Argentina y cruzan el año', async ({ page }) => {
    // 2026-01-01 01:00 UTC todavía es 31/12/2025 en Argentina.
    await montar(page, '2026-01-01T01:00:00Z');
    await page.getByRole('button', { name: 'Hoy', exact: true }).click();
    expect(await fechas(page)).toEqual(['2025-12-31', '2025-12-31']);
    await page.getByRole('button', { name: 'Mes anterior' }).click();
    expect(await fechas(page)).toEqual(['2025-11-01', '2025-11-30']);
});

test('el rango invertido no se envía ni deja el botón bloqueado', async ({ page }) => {
    const { envios, liberar } = await montar(page);
    const desde = page.getByLabel('Desde');
    const enviar = page.getByRole('button', { name: 'Generar reporte' });
    await desde.fill('2026-02-01');
    await enviar.click();

    await expect(page.getByRole('alert')).toHaveText('La fecha desde no puede ser posterior a la fecha hasta.');
    await expect(desde).toHaveAttribute('aria-invalid', 'true');
    await expect(desde).toBeFocused();
    await expect(enviar).toBeEnabled();
    expect(envios).toHaveLength(0);

    await desde.fill('2026-01-10');
    await expect(page.locator('[data-rep-error-rango]')).toBeHidden();
    await expect(desde).not.toHaveAttribute('aria-invalid', 'true');
    await enviar.click({ noWaitAfter: true });
    await expect.poll(() => envios.length).toBe(1);
    liberar();
});

test('un doble envío con respuesta lenta genera una sola solicitud', async ({ page }) => {
    const { envios, liberar } = await montar(page);
    await page.evaluate(() => {
        // La respuesta lenta queda en un iframe: el documento del formulario sigue consultable.
        const marco = document.createElement('iframe');
        marco.name = 'respuesta';
        document.body.appendChild(marco);
        const form = /** @type {HTMLFormElement} */ (document.querySelector('form'));
        form.target = 'respuesta';
        form.requestSubmit();
        form.requestSubmit();
    });
    await expect(page.getByRole('button', { name: 'Generar reporte' })).toBeDisabled();
    await expect.poll(() => envios.length).toBe(1);
    liberar();
});

test('el detalle del vendedor se abre por teclado y por la fila, y anuncia su estado', async ({ page }) => {
    // La vista conserva el contrato que usa la página sintética.
    expect(COMISIONES).toContain(`data-action="call" data-fn="toggleVendorDetail" data-args='["@detailId","$el"]'`);
    expect(COMISIONES).toContain('aria-controls="@detailId"');

    await montar(page);
    const boton = page.getByRole('button', { name: 'Ver ventas de vendedor' });
    const detalle = page.locator('#detalle-0');
    await boton.focus();
    await page.keyboard.press('Enter');
    await expect(detalle).toBeVisible();
    await expect(boton).toHaveAttribute('aria-expanded', 'true');
    await expect(page.locator('[data-toggle-icon]')).toHaveText('expand_less');

    await page.getByRole('cell', { name: 'vendedor', exact: true }).click();
    await expect(detalle).toBeHidden();
    await expect(boton).toHaveAttribute('aria-expanded', 'false');
});

test('los rankings alternan la lista visible', async ({ page }) => {
    await montar(page);
    await page.getByRole('button', { name: 'Menos vendidos' }).click();
    await expect(page.locator('[data-rank-key="b"]')).toBeVisible();
    await expect(page.locator('[data-rank-key="a"]')).toBeHidden();
    await expect(page.getByRole('button', { name: 'Menos vendidos' })).toHaveAttribute('aria-pressed', 'true');
    await expect(page.getByRole('button', { name: 'Más vendidos' })).toHaveAttribute('aria-pressed', 'false');
});

// La regla que apila las filas alcanzaba también al encabezado de la tabla de detalle y lo mostraba entero arriba de las tarjetas.
test('en teléfono el detalle del vendedor no repite los encabezados de la tabla', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 800 });
    await page.setContent(`<table data-erp-cards class="rep-tabla"><thead><tr><th>Vendedor</th></tr></thead><tbody>
<tr><th scope="row">Ana</th></tr>
<tr><td><table data-erp-cards class="rep-tabla rep-tabla--detalle"><thead><tr><th>N° venta</th><th>Total</th></tr></thead>
<tbody><tr><td data-label="N° venta">V-1</td><td data-label="Total">$ 10</td></tr></tbody></table></td></tr></tbody></table>`);
    for (const css of ['erp-table-cards.css', 'reportes-ui.css']) await page.addStyleTag({ path: path.join(raiz, 'wwwroot/css', css) });
    // Las tarjetas las decide erp-table-cards.js (data-erp-tarjetas): en teléfono, siempre.
    await page.addScriptTag({ path: path.join(raiz, 'wwwroot/js/erp-table-cards.js') });

    await expect(page.getByText('V-1')).toBeVisible();
    await expect(page.locator('thead th:visible')).toHaveCount(0);
});
