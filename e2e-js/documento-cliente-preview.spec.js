// @ts-check
/**
 * DEF-09: vista previa de un documento de cliente. Diálogo real de DocumentoCliente/Details_tw con documentos-preview.js y
 * documento-cliente-preview.js, bajo las directivas de la CSP del sistema que intervienen. Que el servidor decida el tipo por
 * extensión y firma se prueba en DocumentoClienteVistaPreviaHttpTests.cs.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const ORIGIN = 'http://vista.test';
const URL_VISTA = '/DocumentoCliente/VistaPrevia/5';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');
const VISTA = leer('Views/DocumentoCliente/Details_tw.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
const CSP = "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; frame-src 'self' blob:; object-src 'none'";
const PDF = { contentType: 'application/pdf', body: '%PDF-1.4\n%%EOF' };
const PNG = {
    contentType: 'image/png',
    body: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64'),
};
const ATAQUE = { contentType: 'text/html', body: '<script src="/js/ataque.js"></script>' };

/** Botón y diálogo de la vista, resueltos como los entrega el servidor para un PDF o para una imagen. */
function marcado(esImagen) {
    const boton = /<button\b(?:(?!<button\b)[\s\S])*?data-documento-vista-previa=[\s\S]*?<\/button>/.exec(VISTA)?.[0] ?? '';
    const dialogo = /<dialog id="doc-preview-modal"[\s\S]*?<\/dialog>/.exec(VISTA)?.[0] ?? '';
    return (boton + dialogo)
        .replace(/@if \(vistaEsImagen\)\s*\{([\s\S]*?)\n\s*\}\s*else\s*\{([\s\S]*?)\n\s*\}/, esImagen ? '$1' : '$2')
        .replace(/@Url\.Action\("VistaPrevia", [^)]*\)/, URL_VISTA)
        .replace(/@tituloVista/g, 'DNI de Ana')
        .replace('asp-action="Descargar" asp-route-id="@Model.Id"', 'href="/DocumentoCliente/Descargar/5"');
}

async function montar(page, { esImagen = false, respuesta = /** @type {any} */ (PDF), visorPdf = true } = {}) {
    const cuerpo = marcado(esImagen);
    expect(cuerpo).not.toMatch(/@\w/); // ningún Razor sin resolver
    const pedidos = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.addInitScript((activo) => {
        Object.defineProperty(Navigator.prototype, 'pdfViewerEnabled', { configurable: true, get: () => activo });
        document.addEventListener('securitypolicyviolation', (e) => { throw new Error(`CSP ${e.violatedDirective} ${e.blockedURI}`); });
    }, visorPdf);
    const css = ['tailwind.css', 'documentocliente-module.css', 'documentos-module.css'].map((c) => `<link rel="stylesheet" href="/css/${c}">`).join('');
    await page.route(`${ORIGIN}/**`, async (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', headers: { 'content-security-policy': CSP },
                body: `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">${css}</head>
<body>${cuerpo}<script src="/js/documentos-preview.js"></script><script src="/js/documento-cliente-preview.js"></script></body></html>`,
            });
        }
        if (pathname === URL_VISTA) {
            pedidos.push(route.request().resourceType());
            return respuesta === 'corte' ? route.abort() : route.fulfill(respuesta);
        }
        if (pathname === '/js/ataque.js') return route.fulfill({ contentType: 'text/javascript', body: 'top.ataque = true;' });
        return route.fulfill({ contentType: pathname.endsWith('.css') ? 'text/css' : 'text/javascript', body: leer(`wwwroot${pathname}`) });
    });
    await page.goto(`${ORIGIN}/`);
    await page.getByRole('button', { name: 'Ver documento' }).press('Enter');
    const dialogo = page.getByRole('dialog', { name: 'DNI de Ana' });
    await expect(dialogo).toBeVisible();
    // La alternativa está siempre, se vea o no el documento.
    await expect(dialogo.getByRole('link', { name: 'Descargar' })).toHaveAttribute('href', '/DocumentoCliente/Descargar/5');
    await expect(dialogo.getByRole('button', { name: 'Cerrar' })).toBeFocused();
    return { dialogo, pedidos, errores };
}

test('un PDF se muestra en el visor; Esc lo cierra, libera el archivo y devuelve el foco', async ({ page }) => {
    const { dialogo, errores } = await montar(page);
    const visor = dialogo.locator('iframe');
    await expect(visor).toBeVisible();
    await expect(visor).toHaveAttribute('src', /^blob:/);
    await expect(dialogo.getByRole('status')).toBeHidden();
    await expect(dialogo.getByRole('link', { name: 'Abrir en pestaña' })).toHaveAttribute('href', /^blob:/);
    await page.keyboard.press('Escape');
    await expect(dialogo).toBeHidden();
    await expect(page.locator('#doc-preview-modal iframe')).not.toHaveAttribute('src');
    await expect(page.getByRole('button', { name: 'Ver documento' })).toBeFocused();
    expect(errores).toEqual([]);
});

const SESION = /sesión venció o no tenés permiso/;
for (const [caso, respuesta, mensaje] of /** @type {[string, any, RegExp][]} */ ([
    ['415 del servidor', { status: 415, contentType: 'text/plain; charset=utf-8', body: 'El contenido del archivo no coincide con su formato.' }, /no coincide con su formato/],
    ['sin permiso', { status: 403, ...ATAQUE }, SESION],
    ['sesión vencida', { status: 401, ...ATAQUE }, SESION],
    ['HTML con 200', ATAQUE, /No se pudo mostrar el documento/],
    ['corte de red', 'corte', /No se pudo generar la vista previa/],
])) {
    test(`lo que no es un PDF no llega al visor: ${caso}`, async ({ page }) => {
        const { dialogo, errores } = await montar(page, { respuesta });
        await expect(dialogo.getByRole('status')).toContainText(mensaje);
        await expect(dialogo.locator('iframe')).toBeHidden();
        await expect(page.locator('#doc-preview-modal iframe')).not.toHaveAttribute('src');
        await expect(dialogo.getByRole('link', { name: 'Abrir en pestaña' })).toBeHidden();
        expect(await page.evaluate(() => 'ataque' in window)).toBe(false);
        expect(errores).toEqual([]);
    });
}

test('si el navegador no muestra PDF lo dice y no pide el archivo', async ({ page }) => {
    const { dialogo, pedidos } = await montar(page, { visorPdf: false });
    await expect(dialogo.getByRole('status')).toContainText('Este navegador no muestra PDF');
    await expect(dialogo.locator('iframe')).toBeHidden();
    expect(pedidos).toEqual([]);
});

test('una imagen se muestra entera en <img>, sin pasar por el iframe', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 700 });
    const { dialogo, pedidos, errores } = await montar(page, { esImagen: true, respuesta: PNG });
    const imagen = dialogo.getByRole('img', { name: 'DNI de Ana' });
    await expect(imagen).toBeVisible();
    await expect(imagen).toHaveCSS('object-fit', 'contain');
    const [marco, caja] = [await dialogo.boundingBox(), await imagen.boundingBox()];
    expect(caja.y + caja.height).toBeLessThanOrEqual(marco.y + marco.height);
    expect(caja.x + caja.width).toBeLessThanOrEqual(marco.x + marco.width);
    await expect(dialogo.getByRole('status')).toBeHidden();
    await expect(dialogo.getByRole('link', { name: 'Abrir en pestaña' })).toHaveAttribute('href', URL_VISTA);
    await expect(dialogo.locator('iframe')).toBeHidden();
    expect(pedidos).toEqual(['image']);
    await dialogo.getByRole('button', { name: 'Cerrar' }).click();
    await expect(dialogo).toBeHidden();
    expect(errores).toEqual([]);
});

test('una imagen rechazada por el servidor explica qué hacer y no deja una imagen rota', async ({ page }) => {
    const { dialogo, errores } = await montar(page, { esImagen: true, respuesta: ATAQUE });
    await expect(dialogo.getByRole('status')).toContainText('No se pudo mostrar la imagen');
    await expect(dialogo.locator('img')).toBeHidden();
    expect(await page.evaluate(() => 'ataque' in window)).toBe(false);
    expect(errores).toEqual([]);
});
