// @ts-check
/**
 * Buscador de proveedor (S-04): reemplaza al desplegable con todos. Sugiere mientras se escribe (nombre, CUIT o contacto),
 * marca los inactivos y a los que tienen el producto, y al elegir deja el id en el campo oculto que se envía. Escribir de
 * nuevo olvida lo elegido, y un texto sin proveedor elegido no se envía: lo dice el campo.
 *
 * Sin app ni base: shared-ui.js, erp-sugerencias.js, proveedor-buscador.js y shared-components.css reales sobre un formulario
 * con el marcado de Shared/_BuscadorProveedor.cshtml; /api/proveedores/buscar responde con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js proveedor-buscador
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const LISTA = [
    { id: 3, nombre: 'Abastecedora Demo Norte S.A.', cuit: '30-71234567-1', contacto: 'Marta Gómez', activo: true, tieneProducto: true },
    { id: 7, nombre: 'Abastecedora del Sur', cuit: '30-70000001-9', contacto: null, activo: false, tieneProducto: false },
    { id: 9, nombre: 'Distribuidora Centro', cuit: '20-11111111-2', contacto: 'Abel Ruiz', activo: true, tieneProducto: false },
];

/**
 * @param {import('playwright/test').Page} page
 * @param {{ soloActivos?: boolean, producto?: string, elegido?: { id: number, nombre: string } }} [opciones]
 */
async function montar(page, { soloActivos = false, producto = '', elegido } = {}) {
    const consultas = [];
    const envios = [];
    await page.route(`${ORIGIN}/**`, async (route) => {
        const { pathname, searchParams } = new URL(route.request().url());
        if (route.request().method() === 'POST') { envios.push(route.request().postData()); return route.fulfill({ body: 'enviado' }); }
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: fs.readFileSync(path.join(__dirname, '..', 'wwwroot', pathname), 'utf8') });
        if (pathname === '/api/proveedores/buscar') {
            const q = (searchParams.get('q') || '').toLowerCase();
            consultas.push(Object.fromEntries(searchParams));
            const digitos = q.replace(/\D/g, '');
            const json = LISTA.filter((p) => (searchParams.get('soloActivos') !== 'true' || p.activo)
                && (p.nombre.toLowerCase().includes(q) || (p.contacto || '').toLowerCase().includes(q)
                    || (digitos.length > 1 && p.cuit.replace(/\D/g, '').includes(digitos))));
            return route.fulfill({ json }).catch(() => { /* el pedido se canceló */ });
        }
        // Como el parcial (_BuscadorProveedor): data-proveedor-solo-activos va siempre, con "true" o "false".
        const formulario = `<form id="form" method="post" action="/CuentaPorPagar/Pagar" data-erp-errores novalidate>
<div class="erp-campo">
<label for="ProveedorId-buscar">Proveedor</label>
<input id="ProveedorId-buscar" type="text" class="input-erp" autocomplete="off" required
       data-proveedor-buscador data-proveedor-destino="#ProveedorId" data-proveedor-solo-activos="${soloActivos ? 'true' : 'false'}"
       ${producto ? `data-proveedor-producto="${producto}"` : ''} value="${elegido ? elegido.nombre : ''}">
<input type="hidden" id="ProveedorId" name="ProveedorId" value="${elegido ? elegido.id : ''}">
</div>
<button type="submit">Guardar</button></form>`;
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,">
<link rel="stylesheet" href="/css/shared-components.css"><style>body{margin:0;padding:16px}</style></head><body>
${formulario}
<script src="/js/shared-ui.js"></script><script src="/js/erp-errores.js"></script><script src="/js/erp-sugerencias.js"></script><script src="/js/proveedor-buscador.js"></script>
<script>
window.__cambios = [];
document.addEventListener('change', (e) => window.__cambios.push(e.target.id + '=' + e.target.value));
</script></body></html>` });
    });
    await page.goto(`${ORIGIN}/`);
    return { consultas, envios };
}

// Es combobox recién al recibir el foco (erp-sugerencias.js lo prepara entonces): se lo busca por su rótulo.
const campo = (page) => page.getByLabel('Proveedor', { exact: true });
const oculto = (page) => page.locator('#ProveedorId');
const lista = (page) => page.getByRole('listbox', { name: 'Sugerencias de proveedor' });
const opciones = (page) => lista(page).getByRole('option');

test('sugiere por nombre y contacto, con el CUIT, el contacto y los inactivos marcados', async ({ page }) => {
    const { consultas } = await montar(page);
    await campo(page).pressSequentially('abas');

    await expect(opciones(page)).toHaveCount(2);
    await expect(opciones(page).nth(0)).toHaveText(/Abastecedora Demo Norte S\.A\.\s*CUIT 30-71234567-1 · Marta Gómez · Tiene este producto/);
    await expect(opciones(page).nth(1)).toHaveText(/Abastecedora del Sur\s*CUIT 30-70000001-9 · Inactivo/);
    expect(consultas.at(-1)).toMatchObject({ q: 'abas', take: '10' });
    expect(consultas.at(-1)).not.toHaveProperty('soloActivos');

    await campo(page).fill('');
    await campo(page).pressSequentially('ruiz');
    await expect(opciones(page)).toHaveCount(1);
    await expect(opciones(page).first()).toHaveText(/Distribuidora Centro/);
});

test('busca el CUIT con guiones y pasa el producto y solo activos cuando el formulario los pide', async ({ page }) => {
    const { consultas } = await montar(page, { soloActivos: true, producto: '12' });
    await campo(page).pressSequentially('30-7000');

    // El vacío va fuera de la lista (la lista sin opciones queda oculta), en la misma capa.
    await expect(page.locator('.erp-sugerencias__vacio')).toHaveText('No hay proveedores con ese nombre, CUIT o contacto.');
    await expect(page.locator('.erp-sugerencias__vacio')).toBeVisible();
    expect(consultas.at(-1)).toMatchObject({ q: '30-7000', soloActivos: 'true', productoId: '12' });
});

test('flechas y Enter eligen: el texto queda con el nombre, el oculto con el id, y no envía', async ({ page }) => {
    const { envios } = await montar(page);
    await campo(page).pressSequentially('distri');
    await expect(opciones(page)).toHaveCount(1);

    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('Enter');

    await expect(campo(page)).toHaveValue('Distribuidora Centro');
    await expect(oculto(page)).toHaveValue('9');
    await expect(lista(page)).toBeHidden();
    expect(await page.evaluate(() => window.__cambios)).toEqual(['ProveedorId=9', 'ProveedorId-buscar=Distribuidora Centro']);
    await page.waitForTimeout(200);
    expect(envios).toHaveLength(0);

    await page.keyboard.press('Enter');
    await expect.poll(() => envios.length).toBe(1);
    expect(envios[0]).toBe('ProveedorId=9');
});

test('escribir de nuevo olvida lo elegido, y un texto sin elegir no se envía y lo dice', async ({ page }) => {
    const { envios } = await montar(page, { elegido: { id: 3, nombre: 'Abastecedora Demo Norte S.A.' } });
    await campo(page).press('End');
    await campo(page).pressSequentially('x');

    await expect(oculto(page)).toHaveValue('');
    expect(await page.evaluate(() => window.__cambios)).toContain('ProveedorId=');

    await page.getByRole('button', { name: 'Guardar' }).click();
    await page.waitForTimeout(200);
    expect(envios).toHaveLength(0);
    await expect(page.getByText(/Elegí el proveedor de la lista/).first()).toBeVisible();
    await expect(campo(page)).toHaveAttribute('aria-invalid', 'true');
});

test('un clic elige sin sacar el foco, y Escape cierra solo la lista', async ({ page }) => {
    await montar(page);
    await campo(page).pressSequentially('abas');
    await expect(opciones(page)).toHaveCount(2);
    await page.keyboard.press('Escape');
    await expect(lista(page)).toBeHidden();
    await expect(campo(page)).toHaveValue('abas');

    await page.keyboard.press('ArrowDown');
    await lista(page).getByRole('option', { name: /Demo Norte/ }).click();
    await expect(oculto(page)).toHaveValue('3');
    await expect(campo(page)).toBeFocused();
});
