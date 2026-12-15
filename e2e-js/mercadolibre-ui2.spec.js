// @ts-check
/**
 * Mercado Libre (UI 2): contratos de interacción de los scripts del módulo — selector de producto, sync/desvincular
 * sin doble envío, pestañas, paneles plegables y subida de imágenes — y reglas de las vistas.
 *
 * Sin app ni base: JS y partial reales en una página sintética con CSP estricta; los envíos se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js mercadolibre-ui2
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const leer = (rel) => fs.readFileSync(path.join(RAIZ, rel), 'utf8').replace(/\r\n/g, '\n');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

async function montar(page, cuerpo, scripts, { demora = 0, respuesta } = {}) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"></head><body>${cuerpo}${PARTIAL}${['csp-actions.js', 'shared-ui.js', ...scripts].map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/pagina') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ ruta: url.pathname, datos: req.postData() });
        if (demora) await new Promise((r) => setTimeout(r, demora));
        return route.fulfill(respuesta ?? { status: 204 });
    });
    await page.goto(`${ORIGIN}/pagina`);
    return { envios, errores };
}

const PICKER = `
<form method="post" action="/vincular" data-prevent-double-submit data-ml-producto-form>
  <input type="hidden" name="listingId" value="7">
  <input type="hidden" name="productoId" value="" class="ml-producto-id">
  <input type="text" class="ml-producto-picker" list="ml-productos-datalist" aria-label="Producto">
  <button type="submit" disabled>Vincular</button>
  <span data-ml-producto-aviso hidden>Elegí un producto de la lista.</span>
</form>
<datalist id="ml-productos-datalist"></datalist>
<script type="application/json" data-ml-productos>[{"id":12,"codigo":"ML-001","nombre":"Heladera \\u003Cb\\u003E"}]</script>`;

test('selector de producto: solo habilita con un producto de la lista y envía una vez', async ({ page }) => {
    const { envios, errores } = await montar(page, PICKER, ['mercadolibre-producto-picker.js'], { demora: 600 });
    const boton = page.getByRole('button', { name: 'Vincular' });
    const aviso = page.locator('[data-ml-producto-aviso]');

    await expect(page.locator('#ml-productos-datalist option')).toHaveCount(1);
    await expect(boton).toBeDisabled();
    await expect(aviso).toBeHidden();
    await page.getByLabel('Producto').fill('helad');
    await expect(aviso).toBeVisible();
    await page.getByLabel('Producto').press('Enter');
    await page.getByLabel('Producto').fill('ML-001 - Heladera <b>');
    await expect(aviso).toBeHidden();

    await boton.dblclick();
    await page.waitForTimeout(900);
    expect(envios).toEqual([{ ruta: '/vincular', datos: 'listingId=7&productoId=12' }]);
    expect(errores).toEqual([]);
});

const LISTADO = `
<form id="ml-sync-form" method="post" action="/preview" data-prevent-double-submit></form>
<button id="syncPrev" type="submit" form="ml-sync-form" disabled>Previsualizar (<span id="selCnt">0</span>)</button>
<table><thead><tr><th><input type="checkbox" id="ckAll" aria-label="Todas"></th></tr></thead><tbody>
  <tr><td><input type="checkbox" class="rowck" name="listingIds" value="1" form="ml-sync-form" aria-label="Uno"></td>
      <td><button type="button" data-action="submit-closest-form" data-closest="tr" data-form=".ml-unlink-form">Desvincular</button>
          <form class="ml-unlink-form" method="post" action="/desvincular" data-prevent-double-submit data-confirm="¿Desvincular?" style="display:none"><input type="hidden" name="listingId" value="1"></form></td></tr>
  <tr><td><input type="checkbox" class="rowck" name="listingIds" value="2" form="ml-sync-form" aria-label="Dos"></td><td></td></tr>
</tbody></table>`;

test('publicaciones: la selección habilita el sync y el doble clic manda un solo POST', async ({ page }) => {
    const { envios, errores } = await montar(page, LISTADO, ['mercadolibre1-module.js'], { demora: 600 });
    const sync = page.locator('#syncPrev');

    await expect(sync).toBeDisabled();
    await page.getByLabel('Uno').check();
    await expect(page.locator('#selCnt')).toHaveText('1');
    expect(await page.locator('#ckAll').evaluate((c) => /** @type {HTMLInputElement} */ (c).indeterminate)).toBe(true);
    await page.getByLabel('Todas').check();
    await expect(page.locator('#selCnt')).toHaveText('2');

    await sync.dblclick();
    await page.waitForTimeout(900);
    expect(envios).toEqual([{ ruta: '/preview', datos: 'listingIds=1&listingIds=2' }]);
    expect(errores).toEqual([]);
});

test('desvincular: cancelar no envía ni bloquea; confirmar envía una sola vez', async ({ page }) => {
    const { envios, errores } = await montar(page, LISTADO, ['mercadolibre1-module.js'], { demora: 600 });
    const boton = page.getByRole('button', { name: 'Desvincular' });
    const dialogo = page.locator('#confirmModal');

    await boton.click();
    await dialogo.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(dialogo).toBeHidden();
    expect(envios).toEqual([]);
    await expect(boton).toBeEnabled();

    await boton.click();
    await page.locator('#confirmModalAction').click();
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('.ml-unlink-form')).requestSubmit());
    await page.locator('#confirmModalAction').click();
    await page.waitForTimeout(900);
    expect(envios).toEqual([{ ruta: '/desvincular', datos: 'listingId=1' }]);
    expect(errores).toEqual([]);
});

const PESTANAS = `
<div id="liTabs" role="tablist" data-tabs-teclado>
  <button type="button" role="tab" class="subtab active" data-li="resumen" aria-selected="true">Resumen</button>
  <button type="button" role="tab" class="subtab" data-li="editar" aria-selected="false">Editar</button>
</div>
<div data-li-panel="resumen">Panel resumen</div>
<div data-li-panel="editar" class="hide"><div class="card"><div class="subsec">Datos</div><p>Cuerpo</p></div></div>`;

test('pestañas: teclado, estado ARIA y la pestaña elegida sobrevive a la recarga', async ({ page }) => {
    const { errores } = await montar(page, PESTANAS, ['mercadolibre1-module.js']);
    const editar = page.getByRole('tab', { name: 'Editar' });

    await page.getByRole('tab', { name: 'Resumen' }).focus();
    await page.keyboard.press('ArrowRight');
    await expect(editar).toBeFocused();
    await expect(editar).toHaveAttribute('aria-selected', 'true');
    await expect(page.locator('[data-li-panel="resumen"]')).toHaveClass(/hide/);

    const plegar = page.getByRole('button', { name: 'Datos' });
    await expect(plegar).toHaveAttribute('aria-expanded', 'true');
    await plegar.focus();
    await page.keyboard.press('Enter');
    await expect(plegar).toHaveAttribute('aria-expanded', 'false');
    await page.keyboard.press(' ');
    await expect(plegar).toHaveAttribute('aria-expanded', 'true');

    // El POST de una pestaña redirige a la misma ruta sin hash.
    await page.goto(`${ORIGIN}/pagina`);
    await expect(editar).toHaveAttribute('aria-selected', 'true');
    await expect(page.locator('[data-li-panel="editar"]')).not.toHaveClass(/hide/);
    expect(errores).toEqual([]);
});

const FOTOS = `
<form method="post" action="/imagenes" data-ml-listing-img data-url-subir="/subir">
  <input type="file" data-ml-listing-file aria-label="Subir imágenes" multiple>
  <span data-ml-listing-status></span>
  <textarea data-ml-listing-urls aria-label="URLs"></textarea>
  <button type="submit">Aplicar fotos</button>
</form>`;

test('fotos: mientras suben no se puede aplicar (no se pierden las URLs)', async ({ page }) => {
    const { envios, errores } = await montar(page, FOTOS, ['mercadolibre-listing.js'],
        { demora: 600, respuesta: { contentType: 'application/json', body: '{"ok":true,"url":"https://example.invalid/a.jpg"}' } });
    const boton = page.getByRole('button', { name: 'Aplicar fotos' });

    await page.getByLabel('Subir imágenes').setInputFiles({ name: 'a.png', mimeType: 'image/png', buffer: Buffer.from('x') });
    await expect(boton).toBeDisabled();
    await expect(boton).toBeEnabled();
    await expect(page.getByLabel('URLs')).toHaveValue('https://example.invalid/a.jpg');
    expect(envios.map((e) => e.ruta)).toEqual(['/subir']);
    expect(errores).toEqual([]);
});

test('vistas: todo POST bloquea el doble envío y no quedan scripts ejecutables en línea', () => {
    const carpeta = path.join(RAIZ, 'Views', 'MercadoLibre1');
    let posts = 0;
    for (const archivo of fs.readdirSync(carpeta)) {
        const html = leer(`Views/MercadoLibre1/${archivo}`);
        for (const etiqueta of html.match(/<form\b(?:"@\([^\n]*?\)"|"[^"]*"|[^>"])*>/g) ?? []) {
            if (!etiqueta.includes('method="post"')) continue;
            posts++;
            expect(etiqueta, archivo).toContain('data-prevent-double-submit');
        }
        for (const etiqueta of html.match(/<script\b[^>]*>/g) ?? []) {
            expect(etiqueta, archivo).toMatch(/ src="|type="application\/json"/);
        }
    }
    expect(posts).toBeGreaterThan(30);
});

test('miniaturas bloqueadas por la CSP muestran "Sin vista previa" en vez de imagen rota; la que carga se conserva', async ({ page }) => {
    // La página de prueba solo admite img-src data: y la foto de otro origen queda bloqueada (la CSP real suma solo https://http2.mlstatic.com; ver mercadolibre-imagenes).
    const cuerpo = `<div class="imgslots">
  <div class="imgslot filled"><img id="a" src="https://otro-cdn.example/D_NQ_NP_1.jpg" alt="Imagen"></div>
  <div class="imgslot filled"><img id="b" src="data:image/gif;base64,R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw==" alt="Imagen"></div></div>
<textarea data-ml-img-input aria-label="URL de imágenes">https://otro-cdn.example/D_NQ_NP_2.jpg</textarea><div data-ml-img-preview></div>`;
    const { errores } = await montar(page, cuerpo, ['mercadolibre1-module.js', 'mercadolibre-borrador.js']);
    const bloqueada = page.locator('.imgslot').first();
    await expect(bloqueada).toHaveClass(/no-preview/);
    await expect(bloqueada.getByText('Sin vista previa')).toBeVisible();
    await expect(page.locator('#a')).toBeHidden();
    await expect(page.locator('.imgslot').nth(1)).not.toHaveClass(/no-preview/);
    await expect(page.locator('#b')).toBeVisible();
    // El borrador editable arma sus miniaturas al escribir las URL: mismo aviso, y se puede quitar la imagen.
    await page.locator('[data-ml-img-input]').fill('https://otro-cdn.example/D_NQ_NP_2.jpg\nhttps://otro-cdn.example/D_NQ_NP_3.jpg');
    const miniaturas = page.locator('.ml-img-thumb');
    await expect(miniaturas).toHaveCount(2);
    await expect(miniaturas.getByText('Sin vista previa')).toHaveCount(2);
    await expect(miniaturas.locator('img').first()).toBeHidden();
    await miniaturas.first().getByRole('button', { name: 'Quitar imagen' }).click();
    await expect(miniaturas).toHaveCount(1);
    // Lo único que el navegador informa es la propia violación de CSP (esperada: la política NO se relaja).
    expect(errores.filter((e) => !/otro-cdn|Content Security Policy|img-src/i.test(e))).toEqual([]);
});
