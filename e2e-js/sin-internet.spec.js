// Las pruebas con navegador no pueden llegar a un servicio externo real (p. ej. Mercado Libre). El dominio .invalid no existe: si el bloqueo faltara,
// el error sería de nombre no resuelto y no de proxy, sin que la propia prueba salga a internet.
const fs = require('fs');
const http = require('http');
const path = require('path');
const { test, expect } = require('playwright/test');

const RAIZ = path.resolve(__dirname, '..');

test('un sitio externo se corta en el proxy cerrado y la app local se alcanza', async ({ page, context, browser }) => {
    const aislado = await browser.newContext();
    for (const p of [page, await context.newPage(), await aislado.newPage()]) {
        await expect(p.goto('https://mercadolibre.invalid/')).rejects.toThrow(/ERR_PROXY_CONNECTION_FAILED/);
    }
    await expect(page.request.get('https://mercadolibre.invalid/')).rejects.toThrow(/127\.0\.0\.1:9/);
    await aislado.close();

    const app = http.createServer((_, res) => res.end('local')).listen(0, '127.0.0.1');
    await new Promise((listo) => app.once('listening', listo));
    try {
        const url = `http://127.0.0.1:${app.address().port}/`;
        // Pestaña nueva: en `page` la navegación fallida todavía puede estar confirmando chrome-error://chromewebdata/
        // e interrumpir este goto (intermitente en CI).
        const local = await context.newPage();
        await local.goto(url);
        await expect(local.locator('body')).toHaveText('local');
        expect(await (await local.request.get(url)).text()).toBe('local');
    } finally {
        app.close();
    }
});

test('todas las configuraciones de Playwright del repositorio llevan el bloqueo', () => {
    const recorrer = (dir) => fs.readdirSync(path.join(RAIZ, dir), { withFileTypes: true }).flatMap((e) => {
        const ruta = path.posix.join(dir, e.name);
        return e.isDirectory() ? (e.name === 'node_modules' ? [] : recorrer(ruta)) : [ruta];
    });
    const configs = [...fs.readdirSync(RAIZ), ...recorrer('e2e-tx')].filter((f) => /playwright[^/]*\.config\.js$/.test(f));
    expect(configs.length).toBeGreaterThanOrEqual(10);
    for (const f of configs) {
        expect(require(path.join(RAIZ, f)).use.proxy, f).toEqual({ server: 'http://127.0.0.1:9', bypass: expect.stringContaining('127.0.0.1') });
    }
});
