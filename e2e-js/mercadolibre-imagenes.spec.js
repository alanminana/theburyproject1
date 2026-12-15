// @ts-check
/**
 * Mercado Libre, imágenes (cierre 2026-12-15):
 *  - B2: con la CSP real en Enforce (leída de Security/Csp.cs), una foto de https://http2.mlstatic.com se ve sin violaciones; cualquier otro
 *    host, la misma foto por http y otro subdominio de mlstatic siguen bloqueados y muestran «Sin vista previa».
 *  - B3: una imagen más pesada que el tope que publica el servidor (data-max-bytes) no se envía y el aviso dice cuánto pesa y cuál es el
 *    máximo; si igual llega al servidor, se muestra su mensaje. Borrador y publicación.
 *
 * Sin app ni base: JS real en una página sintética; las fotos y las subidas se responden con page.route (no se sale a internet).
 *
 * Ejecutar:  node node_modules\playwright\cli.js test -c playwright.js-harness.config.js e2e-js/mercadolibre-imagenes.spec.js
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');
const GIF = Buffer.from('R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw==', 'base64');
const NONCE = 'bm9uY2UtZGUtcHJ1ZWJh';
const MB = 1024 * 1024;

/** La política que emite CspPolicy.Construir con las opciones por defecto, armada con los literales del código real. */
function politicaReal() {
    const cs = leer('Security/Csp.cs');
    const cuerpo = cs.slice(cs.indexOf('public static string Construir('), cs.indexOf('return sb.ToString();'));
    const partes = [...cuerpo.matchAll(/sb\.Append\((?:opciones\.EstrictoAtributosScript \? )?\$?"([^"]*)"/g)].map((m) => m[1]);
    const politica = partes.join('').replace(/\{nonce\}/g, NONCE).replace('{RutaReporte}', '/csp-report').trim();
    expect(politica, 'no se pudo leer la política de Security/Csp.cs').toMatch(/^default-src 'self'; .*; img-src [^;]+; .*report-uri \/csp-report$/);
    expect(politica).not.toContain('{');
    return politica;
}

async function montar(page, cuerpo, scripts, { csp = politicaReal(), subir } = {}) {
    const fotos = [];
    const subidas = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource|Content Security Policy/.test(m.text())) errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    await page.addInitScript(() => {
        const w = /** @type {any} */ (window);
        w.violaciones = [];
        document.addEventListener('securitypolicyviolation', (e) => w.violaciones.push(`${e.effectiveDirective} ${e.disposition} ${e.blockedURI}`));
    });
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head><body>
${cuerpo}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    // Todo pedido pasa por acá: si una foto llega a este punto, la CSP la dejó pasar.
    await page.context().route('**/*', async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.origin === ORIGIN && url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.origin === ORIGIN && url.pathname === '/pagina') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html, headers: { 'content-security-policy': csp } });
        if (url.origin === ORIGIN && url.pathname === '/csp-report') return route.fulfill({ status: 204 });
        if (url.origin === ORIGIN && url.pathname === '/subir') {
            const bytes = req.postDataBuffer()?.length ?? 0;
            subidas.push(bytes);
            return subir ? subir(route, bytes) : route.fulfill({ contentType: 'application/json', body: JSON.stringify({ ok: true, url: `${ORIGIN}/uploads/foto-${subidas.length}.gif` }) });
        }
        fotos.push(req.url());
        return route.fulfill({ contentType: 'image/gif', body: GIF, headers: { 'cache-control': 'no-store' } });
    });
    await page.goto(`${ORIGIN}/pagina`);
    const violaciones = () => page.evaluate(() => /** @type {any} */ (window).violaciones.slice());
    return { fotos, subidas, errores, violaciones };
}

// ----------------------------------------------------------------- B2

const ML = 'https://http2.mlstatic.com/D_NQ_NP_1-O.jpg';
const BLOQUEADAS = ['https://otro-cdn.example/D_1.jpg', 'http://http2.mlstatic.com/D_NQ_NP_2-O.jpg', 'https://mla-s1-p.mlstatic.com/D_3.jpg'];

test('B2: con la CSP real, la foto de http2.mlstatic.com por https se ve sin violaciones y las demás siguen bloqueadas', async ({ page }) => {
    const slots = [ML, ...BLOQUEADAS].map((u, i) => `<div class="imgslot filled"><img id="f${i}" src="${u}" alt="Imagen"></div>`).join('');
    const { fotos, errores, violaciones } = await montar(page, `<div class="imgslots">${slots}</div>
<textarea data-ml-img-input aria-label="URLs de imágenes"></textarea><div data-ml-img-preview></div>`, ['mercadolibre1-module.js', 'mercadolibre-borrador.js']);

    await expect(page.locator('.imgslot.no-preview')).toHaveCount(3);
    const mlSlot = page.locator('.imgslot').first();
    await expect(mlSlot).not.toHaveClass(/no-preview/);
    await expect(page.locator('#f0')).toBeVisible();
    expect(await page.locator('#f0').evaluate((i) => /** @type {HTMLImageElement} */ (i).naturalWidth)).toBeGreaterThan(0);
    for (const i of [1, 2, 3]) await expect(page.locator('.imgslot').nth(i).getByText('Sin vista previa')).toBeVisible();

    // El borrador editable arma la miniatura con la URL que se escribe: la de Mercado Libre carga, la de otro origen avisa.
    await page.getByLabel('URLs de imágenes').fill(`https://http2.mlstatic.com/D_NQ_NP_4-O.jpg\n${BLOQUEADAS[0]}`);
    const miniaturas = page.locator('.ml-img-thumb');
    await expect(miniaturas).toHaveCount(2);
    await expect(miniaturas.nth(1)).toHaveText(/Sin vista previa/);
    await expect(miniaturas.first().locator('img')).toBeVisible();
    await expect.poll(() => miniaturas.first().locator('img').evaluate((i) => /** @type {HTMLImageElement} */ (i).naturalWidth)).toBeGreaterThan(0);

    // Solo las fotos de Mercado Libre por https llegaron a la red; las bloqueadas se frenaron antes de salir.
    expect(fotos.sort()).toEqual([ML, 'https://http2.mlstatic.com/D_NQ_NP_4-O.jpg']);
    const v = await violaciones();
    expect(v.filter((x) => x.includes('https://http2.mlstatic.com'))).toEqual([]);
    for (const u of BLOQUEADAS) expect(v, u).toContain(`img-src enforce ${u}`);
    expect(errores).toEqual([]);
});

// ----------------------------------------------------------------- B3

const png = (name, bytes) => ({ name, mimeType: 'image/png', buffer: Buffer.alloc(bytes) });
const KESTREL = 6 * MB; // [RequestSizeLimit] del servidor: por encima corta la conexión sin contestar.
const servidor = (route, bytes) => (bytes > KESTREL
    ? route.abort('connectionreset')
    : route.fulfill({ contentType: 'application/json', body: JSON.stringify({ ok: true, url: `${ORIGIN}/uploads/subida-${bytes}.gif` }) }));

const BORRADOR = (tope) => `<form method="post" action="/guardar">
<div id="ml-imagenes" data-url-subir="/subir" data-borrador-id="1"${tope ? ` data-max-bytes="${tope}"` : ''}>
  <input type="file" data-ml-img-file aria-label="Seleccionar imágenes" multiple>
  <span data-ml-img-status aria-live="polite"></span>
  <div data-ml-img-preview hidden></div>
  <textarea data-ml-img-input aria-label="URLs de imágenes"></textarea>
  <p data-ml-img-note hidden><span data-ml-img-note-text></span></p>
</div>
<button type="submit">Guardar borrador</button></form>`;

const LISTING = (tope) => `<form method="post" action="/imagenes" data-ml-listing-img data-url-subir="/subir"${tope ? ` data-max-bytes="${tope}"` : ''}>
  <input type="file" data-ml-listing-file aria-label="Subir imágenes" multiple>
  <span data-ml-listing-status aria-live="polite"></span>
  <textarea data-ml-listing-urls aria-label="URLs"></textarea>
  <button type="submit">Aplicar fotos</button>
</form>`;

const POLITICA_SIMPLE = "default-src 'self'; img-src 'self' data: blob:";

test('B3 borrador: la imagen de más no se envía y el aviso dice cuánto pesa y cuál es el máximo; el resto se sube', async ({ page }) => {
    const { subidas, errores } = await montar(page, BORRADOR(5 * MB), ['mercadolibre-borrador.js'], { csp: POLITICA_SIMPLE, subir: servidor });

    await page.getByLabel('Seleccionar imágenes').setInputFiles([png('chica.png', 2048), png('grande.png', 7549747), png('justa.png', 5 * MB)]);

    await expect(page.locator('[data-ml-img-status]')).toHaveText('2 subida(s), 1 con error.');
    await expect(page.locator('[data-ml-img-note-text]')).toHaveText('grande.png: pesa 7,2 MB; el máximo es 5 MB.');
    expect(subidas.length).toBe(2);
    expect(subidas.every((b) => b < 6 * MB)).toBe(true);
    expect((await page.getByLabel('URLs de imágenes').inputValue()).split('\n')).toHaveLength(2);
    await expect(page.getByRole('button', { name: 'Guardar borrador' })).toBeEnabled();
    expect(errores).toEqual([]);
});

test('B3 publicación: la imagen de más no se envía y el estado dice cuánto pesa y cuál es el máximo', async ({ page }) => {
    const { subidas, errores } = await montar(page, LISTING(5 * MB), ['mercadolibre-listing.js'], { csp: POLITICA_SIMPLE, subir: servidor });

    await page.getByLabel('Subir imágenes').setInputFiles([png('grande.png', 7549747)]);

    await expect(page.locator('[data-ml-listing-status]')).toHaveText('0 subida(s), 1 con error. grande.png: pesa 7,2 MB; el máximo es 5 MB.');
    expect(subidas).toEqual([]);
    await expect(page.getByLabel('URLs')).toHaveValue('');
    await expect(page.getByRole('button', { name: 'Aplicar fotos' })).toBeEnabled();
    expect(errores).toEqual([]);
});

test('B3: si la imagen igual llega al servidor, se muestra su mensaje con el tamaño (borrador y publicación)', async ({ page }) => {
    // Sin data-max-bytes (por ejemplo, una vista vieja en caché) el control del navegador no corre y decide el servidor.
    const rechazo = (route) => route.fulfill({ contentType: 'application/json', body: JSON.stringify({ ok: false, error: 'La imagen pesa 5,5 MB; el máximo es 5 MB.' }) });
    const { subidas } = await montar(page, BORRADOR(0) + LISTING(0), ['mercadolibre-borrador.js', 'mercadolibre-listing.js'], { csp: POLITICA_SIMPLE, subir: rechazo });

    await page.getByLabel('Seleccionar imágenes').setInputFiles([png('mediana.png', 5767168)]);
    await expect(page.locator('[data-ml-img-note-text]')).toHaveText('mediana.png: La imagen pesa 5,5 MB; el máximo es 5 MB.');

    await page.getByLabel('Subir imágenes').setInputFiles([png('mediana.png', 5767168)]);
    await expect(page.locator('[data-ml-listing-status]')).toHaveText('0 subida(s), 1 con error. mediana.png: La imagen pesa 5,5 MB; el máximo es 5 MB.');
    expect(subidas.length).toBe(2);
});
