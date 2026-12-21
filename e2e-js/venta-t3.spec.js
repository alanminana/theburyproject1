// @ts-check
/**
 * Decisiones y pantallas secundarias de Venta (Cancelar, Cambiar el envío, Eliminar, Facturar, Confirmación): contratos de envío.
 *
 * Sin app ni base: el markup de cada formulario se extrae de la vista real y corre con el JS real
 * (venta-submit-guard.js, details-venta.js, shared-ui.js) bajo CSP estricta. Cada POST se cuenta con
 * page.route y se responde 204: el documento no cambia, igual que mientras el servidor no respondió.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js venta-t3
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/**
 * Formulario completo de la vista, sin lo propio de Razor (ids, name, value, required y data-* se conservan). `valores` pone los del
 * modelo que la prueba necesita leer; el resto queda en «1».
 */
function formulario(vista, inicio, accion, valores = {}) {
    const texto = Object.entries(valores).reduce((t, [expresion, valor]) => t.replaceAll(expresion, valor), leer(`Views/Venta/${vista}`));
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

/** El formulario dentro de su diálogo nativo, abierto al cargar como con ?accion=. */
const enDialogo = (form) => `<dialog id="dialogo" data-dialogo-al-cargar aria-label="Decisión">${form}</dialog>`;

test.describe('Cancelar venta', () => {
    const CUERPO = enDialogo(formulario('_VentaDecisionModal.cshtml', /<form asp-action="@Model.Action"/, '/Venta/Cancelar/1', {
        '@Model.Name': 'cancelar-venta',
        '@(Model.Action.ToLowerInvariant())': 'cancelar',
        '@Model.ConfirmText': 'Cancelar venta',
    }));

    test('sin motivo o sin la confirmación expresa no se envía', async ({ page }) => {
        const { envios, errores } = await montar(page, CUERPO, ['shared-ui.js']);
        const boton = page.getByRole('button', { name: 'Cancelar venta' });

        await boton.click();
        await page.fill('#motivo-cancelar-venta', 'Desistió');
        await boton.click();
        await asentar(page);

        expect(envios).toHaveLength(0);
        await expect(boton).toBeEnabled();
        expect(errores).toEqual([]);
    });

    test('confirmada, el doble clic envía un solo POST con el motivo', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['shared-ui.js']);
        await page.fill('#motivo-cancelar-venta', 'Desistió');
        await page.check('#cancelar-confirmo');

        await dobleClic(page.getByRole('button', { name: 'Cancelar venta' }));
        await asentar(page);

        expect(envios).toHaveLength(1);
        expect(new URLSearchParams(envios[0].datos).get('motivo')).toBe('Desistió');
    });

    test('«Volver» cierra el diálogo sin enviar nada', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['shared-ui.js']);
        await expect(page.locator('#dialogo')).toBeVisible();

        await page.getByRole('button', { name: 'Volver' }).click();
        await asentar(page);

        await expect(page.locator('#dialogo')).toBeHidden();
        expect(envios).toHaveLength(0);
    });
});

test.describe('Cambiar el estado del envío', () => {
    // Los estados posibles los da el servidor; acá, los tres casos que cambian lo que se pide.
    const CUERPO = enDialogo(formulario('Details_tw.cshtml', /<form asp-action="CambiarEstadoEnvio"/, '/Venta/CambiarEstadoEnvio')
        .replace(/<option[\s\S]*?<\/option>/, '<option value="4">Entregado</option><option value="5">Fallido</option><option value="7">Reprogramado</option>'));
    const ESTADO = '#envio-nuevo-estado';

    test('cada estado pide solo lo suyo y no envía lo que quedó escondido', async ({ page }) => {
        const { envios, errores } = await montar(page, CUERPO, ['shared-ui.js', 'details-venta.js']);
        const boton = page.getByRole('button', { name: 'Guardar estado' });
        const fecha = page.locator('#envio-fecha-programada');
        const motivo = page.locator('#envio-motivo');
        await fecha.evaluate((campo) => campo.removeAttribute('min'));

        await expect(fecha).toBeHidden();
        await expect(motivo).toBeHidden();

        // Fallido: el motivo es obligatorio.
        await page.selectOption(ESTADO, '5');
        await expect(motivo).toBeVisible();
        await expect(fecha).toBeHidden();
        await boton.click();
        await asentar(page);
        expect(envios).toHaveLength(0);
        await motivo.fill('No había nadie');

        // Reprogramado: la fecha es obligatoria y el motivo pasa a opcional.
        await page.selectOption(ESTADO, '7');
        await motivo.fill('');
        await boton.click();
        await asentar(page);
        expect(envios).toHaveLength(0);
        await fecha.fill('2027-01-15');
        await motivo.fill('Pidió otro día');

        // Entregado: ya no van ni la fecha ni el motivo cargados antes.
        await page.selectOption(ESTADO, '4');
        await expect(fecha).toBeHidden();
        await expect(motivo).toBeHidden();
        await dobleClic(boton);
        await asentar(page);

        expect(envios).toHaveLength(1);
        const datos = new URLSearchParams(envios[0].datos);
        expect(datos.get('estado')).toBe('4');
        expect(datos.get('motivo')).toBe('');
        expect(datos.get('fechaProgramada')).toBe('');
        expect(errores).toEqual([]);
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
        const { envios, errores } = await montar(page, CUERPO, ['shared-ui.js']);
        const boton = page.locator('[data-facturar-submit]');

        await dobleClic(boton);
        await asentar(page);

        expect(envios).toHaveLength(1);
        await expect(boton).toBeDisabled();
        await expect(page.locator('[data-facturar-form]')).toHaveAttribute('aria-busy', 'true');
        expect(errores).toEqual([]);
    });

    test('si la validación cancela el envío, el botón sigue activo y permite reintentar', async ({ page }) => {
        const { envios } = await montar(page, CUERPO, ['shared-ui.js']);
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
        const { envios } = await montar(page, CUERPO, ['shared-ui.js']);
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
