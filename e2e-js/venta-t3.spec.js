// @ts-check
/**
 * Pantallas secundarias de Venta (Cancelar, Eliminar, Facturar, Confirmación): contratos de envío.
 *
 * Sin app ni base: el markup de cada formulario se extrae de la vista real y corre con el JS real
 * (venta-submit-guard.js, venta-facturar.js, shared-ui.js) bajo CSP estricta. Cada POST se cuenta con
 * page.route y se responde 204: el documento no cambia, igual que mientras el servidor no respondió.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js venta-t3
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** Formulario completo de la vista, sin lo propio de Razor (ids, name, value, required y data-* se conservan). */
function formulario(vista, inicio, accion) {
    const texto = leer(`Views/Venta/${vista}`);
    const desde = texto.search(inicio);
    const hasta = texto.indexOf('</form>', desde);
    if (desde < 0 || hasta < 0) throw new Error(`No se encontró el formulario en ${vista}`);
    return texto.slice(desde, hasta + '</form>'.length)
        .replace(/@\*[\s\S]*?\*@/g, '')
        .replace(/@Html\.AntiForgeryToken\(\)/g, '')
        .replace(/<partial [^>]*\/>/g, '')
        .replace(/<form asp-action="[^"]*"( asp-route-id="[^"]*")?/, `<form action="${accion}"`)
        .replace(/\sasp-[\w-]+="(?:@\([^)]*\)|[^"])*"/g, '')
        .replace(/@await Component\.InvokeAsync\([^\n]*/g, '')
        .replace(/^\s*(@?else if|@?if|@?foreach|else)\b[^\n<]*$/gm, '')
        .replace(/^\s*[{}]\s*$/gm, '')
        .replace(/<\/?text>/g, '')
        .replace(/@string\.Join\([\s\S]*?\)\)\)/g, 'Producto (x1)')
        .replace(/@\((?:[^()]|\([^()]*\))*\)/g, '1')
        .replace(/@[A-Za-z_][\w.]*(\((?:[^()]|\([^()]*\))*\))?/g, '1');
}

async function montar(page, cuerpo, scripts) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,"></head>
<body>${cuerpo}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; img-src data:" },
            });
        }
        envios.push({ metodo: req.method(), ruta: url.pathname, datos: req.postData() || '' });
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

const asentar = (page) => page.waitForTimeout(250);
/** Dos clics en la misma tarea: el segundo llega antes de cualquier respuesta. */
const dobleClic = (locator) => locator.evaluate((boton) => { boton.click(); boton.click(); });

test.describe('Cancelar venta', () => {
    const CUERPO = formulario('Cancelar_tw.cshtml', /<form asp-action="Cancelar"/, '/Venta/Cancelar/1');

    test('sin motivo o sin la confirmación expresa no se envía', async ({ page }) => {
        const { envios, errores } = await montar(page, CUERPO, ['venta-submit-guard.js']);
        const boton = page.getByRole('button', { name: /Confirmar cancelación/ });

        await boton.click();
        await page.fill('#motivo', 'Desistió');
        await boton.click();
        await asentar(page);

        expect(envios).toHaveLength(0);
        await expect(boton).not.toHaveAttribute('aria-busy', 'true');
        expect(errores).toEqual([]);
    });

    test('confirmada, el doble clic envía un solo POST con el motivo', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['venta-submit-guard.js']);
        await page.fill('#motivo', 'Desistió');
        await page.check('#cancelar-confirmo');

        await dobleClic(page.getByRole('button', { name: /Confirmar cancelación/ }));
        await asentar(page);

        expect(envios).toHaveLength(1);
        expect(new URLSearchParams(envios[0].datos).get('motivo')).toBe('Desistió');
    });
});

test('Eliminar venta: el doble clic envía un solo POST', async ({ page }) => {
    const cuerpo = formulario('Delete_tw.cshtml', /<form asp-action="Delete"/, '/Venta/Delete/1');
    const { envios, errores } = await montar(page, cuerpo, ['venta-submit-guard.js']);

    await dobleClic(page.getByRole('button', { name: /Confirmar eliminación/ }));
    await asentar(page);

    expect(envios).toHaveLength(1);
    expect(errores).toEqual([]);
});

test.describe('Emitir factura', () => {
    const CUERPO = formulario('Facturar_tw.cshtml', /<form asp-action="Facturar"/, '/Venta/Facturar/1');

    test('el doble clic envía un solo POST y el botón queda ocupado', async ({ page }) => {
        const { envios, errores } = await montar(page, CUERPO, ['venta-facturar.js']);
        const boton = page.locator('[data-facturar-submit]');

        await dobleClic(boton);
        await asentar(page);

        expect(envios).toHaveLength(1);
        await expect(boton).toBeDisabled();
        await expect(boton).toHaveAttribute('aria-busy', 'true');
        await expect(boton).toContainText('Emitiendo factura...');
        expect(errores).toEqual([]);
    });

    test('si la validación cancela el envío, el botón sigue activo y permite reintentar', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['venta-facturar.js']);
        const boton = page.locator('[data-facturar-submit]');
        // Igual que jquery-validate: un handler registrado después cancela el primer envío.
        await page.locator('[data-facturar-form]').evaluate((form) =>
            form.addEventListener('submit', (e) => e.preventDefault(), { once: true }));

        await boton.click();
        await asentar(page);
        expect(envios).toHaveLength(0);
        await expect(boton).toBeEnabled();

        await boton.click();
        await asentar(page);
        expect(envios).toHaveLength(1);
    });

    test('volver desde el historial (bfcache) desbloquea el botón', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['venta-facturar.js']);
        const boton = page.locator('[data-facturar-submit]');
        await boton.click();
        await expect(boton).toBeDisabled();

        await page.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));

        await expect(boton).toBeEnabled();
        await expect(boton).toContainText('Emitir factura');
        await boton.click();
        await asentar(page);
        expect(envios).toHaveLength(2);
    });
});

test.describe('Confirmar venta', () => {
    const CUERPO = formulario('Confirmacion_tw.cshtml', /<form asp-action="Confirmacion"/, '/Venta/Confirmacion/1')
        // La vista ofrece estas tres ramas excluyentes: se prueba la de «puede facturar».
        .replace(/<button type="submit" name="accionConfirmacion" value="confirmar" class="btn-erp-primary" id="btn-confirmar">[\s\S]*?<\/button>/, '');

    test('el envío implícito sigue siendo «sin facturar»: es el primer botón de envío del formulario', async ({ page }) => {
        await montar(page, CUERPO, []);

        const acciones = await page.locator('button[type="submit"]').evaluateAll((bs) => bs.map((b) => b.getAttribute('value')));

        expect(acciones).toEqual(['confirmar', 'confirmar-facturar']);
    });

    test('confirmar y facturar: doble clic = un POST con la acción elegida', async ({ page }) => {
        const { envios, errores } = await montar(page, CUERPO, ['shared-ui.js']);

        await dobleClic(page.locator('#btn-confirmar-facturar'));
        await asentar(page);

        expect(envios).toHaveLength(1);
        const datos = new URLSearchParams(envios[0].datos);
        expect(datos.get('accionConfirmacion')).toBe('confirmar-facturar');
        expect(datos.has('huella')).toBeTruthy();
        expect(datos.has('claveConfirmacion')).toBeTruthy();
        expect(errores).toEqual([]);
    });
});
