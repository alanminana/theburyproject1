// @ts-check
/**
 * Validación en el navegador: biblioteca, valores por defecto y ajustes propios, en el orden real de _ValidationScriptsPartial.
 * Sin app ni base: una página mínima con los atributos que genera ASP.NET.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const RAIZ = path.join(__dirname, '..');
const PARCIAL = fs.readFileSync(path.join(RAIZ, 'Views/Shared/_ValidationScriptsPartial.cshtml'), 'utf8');
const SCRIPTS = [...PARCIAL.matchAll(/src="~\/([^"]+)"/g)].map((m) => m[1]);

async function montar(page, cuerpo) {
    await page.setContent(`<!doctype html><html lang="es"><body>${cuerpo}</body></html>`);
    for (const js of ['lib/jquery/dist/jquery.min.js', ...SCRIPTS]) await page.addScriptTag({ path: path.join(RAIZ, 'wwwroot', js) });
    await page.evaluate(() => {
        // @ts-ignore
        window.enviados = 0;
        document.querySelector('form').addEventListener('submit', (e) => { if (!e.defaultPrevented) { e.preventDefault(); /** @type {any} */ (window).enviados++; } });
    });
}
const enviados = (page) => page.evaluate(() => /** @type {any} */ (window).enviados);

test('un mensaje de error con HTML se muestra como texto', async ({ page }) => {
    await montar(page, `<form id="f" action="/nada" method="post"><input name="Nombre" data-val="true" data-val-required="Falta &lt;img src=x onerror=&quot;window.inyectado=1&quot;&gt; el nombre">
        <span data-valmsg-for="Nombre" data-valmsg-replace="true"></span><button>Guardar</button></form>`);

    await page.getByRole('button', { name: 'Guardar' }).click();

    await expect(page.locator('[data-valmsg-for=Nombre]')).toHaveText('Falta <img src=x onerror="window.inyectado=1"> el nombre');
    await expect(page.locator('img')).toHaveCount(0);
    expect(await page.evaluate(() => /** @type {any} */ (window).inyectado)).toBeUndefined();
    expect(await enviados(page)).toBe(0);
});

test('un campo de afuera del formulario (form="…") no frena el envío sin explicación: lo valida el servidor', async ({ page }) => {
    await montar(page, `<form id="f" action="/nada" method="post"><input name="Nombre" value="ok" data-val="true" data-val-required="Falta el nombre">
        <span data-valmsg-for="Nombre" data-valmsg-replace="true"></span></form>
        <input name="nuevoPerfilMinCuotas" type="number" min="1" value="0" form="f"><button form="f">Crear perfil</button>`);

    await page.getByRole('button', { name: 'Crear perfil' }).click();

    expect(await enviados(page)).toBe(1);
});

test('se conservan el formato argentino, el paso decimal y los mensajes en español', async ({ page }) => {
    await montar(page, `<form id="f" action="/nada" method="post">
        <input name="Monto" data-val="true" data-val-number="Monto inválido" data-val-range="Entre 1 y 2000" data-val-range-min="1" data-val-range-max="2000"><span data-valmsg-for="Monto" data-valmsg-replace="true"></span>
        <input name="Tasa" type="number" step="0.01" min="0" value="10.0000" data-val="true"><span data-valmsg-for="Tasa" data-valmsg-replace="true"></span>
        <button>Guardar</button></form>`);
    const monto = page.locator('[name=Monto]');
    const guardar = page.getByRole('button', { name: 'Guardar' });

    await monto.fill('1.234,56');
    await guardar.click();
    expect(await enviados(page)).toBe(1);

    await monto.fill('2.001,00');
    await page.locator('[name=Tasa]').fill('-1');
    await guardar.click();
    await expect(page.locator('[data-valmsg-for=Monto]')).toHaveText('Entre 1 y 2000');
    await expect(page.locator('[data-valmsg-for=Tasa]')).toHaveText('Ingresá un valor mayor o igual a 0.');
    expect(await enviados(page)).toBe(1);
});
