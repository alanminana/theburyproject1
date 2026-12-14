// @ts-check
/**
 * Seguridad/Usuarios — las acciones en lote alcanzan solo a las cuentas marcadas que el filtro deja a la vista.
 *
 * Sin app ni base: la barra de lote y su formulario salen de _SeguridadUsuariosTab.cshtml y corren con shared-ui.js,
 * seguridad-module.js y seguridad-index.js reales; las filas son sintéticas.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js usuarios-lote-filtrado
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/^﻿/, '');

const VISTA = leer('Views/Shared/_SeguridadUsuariosTab.cshtml');
const BARRA = VISTA.match(/<div id="bulkBar"[\s\S]*?<\/form>/)[0]
    .replace('asp-controller="Usuarios" asp-action="BulkAction"', 'action="/Usuarios/BulkAction"')
    .replace('@Html.AntiForgeryToken()', '')
    .replace('"@currentUrl"', '"/Seguridad"') + '</div></div>';
const CONFIRMADOR = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const ESTADO = VISTA.match(/<select id="filterEstado"[\s\S]*?<\/select>/)[0];
/** El filtro de estado como lo escribe la vista: con la dirección del listado completo solo si faltan las inactivas. */
const filtroEstado = (conInactivas) => ESTADO.replace(/data-url-inactivos="@\(.*\)"/, conInactivas ? '' : 'data-url-inactivos="/?tab=usuarios&mostrarInactivos=True"');

const fila = (id, nombre, rol, estado = 'activo') => `<tr class="usuario-row" data-name="${nombre}" data-search="${nombre}" data-role-values="${rol}" data-estado="${estado}">
<td><input type="checkbox" class="row-check" value="${id}" aria-label="${nombre}">${nombre}</td></tr>`;

const pagina = (conInactivas) => `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"><style>.hidden{display:none}@media(max-width:500px){#usuariosFilters:not([data-open=true]){display:none}}</style></head><body>
<input id="searchUsuarios" type="search"><select id="filterRol"><option value="">Todos</option><option>Cajero</option><option>Gerente</option></select>
<button type="button" data-seg-filters-toggle="usuariosFilters" aria-expanded="false">Filtros</button><div id="usuariosFilters">${filtroEstado(conInactivas)}</div>${BARRA}<input type="checkbox" id="selectAll" aria-label="Todos">
<table><tbody id="usuariosTableBody">${fila('u3', 'carla', 'Gerente')}${fila('u2', 'beto', 'Cajero')}${fila('u1', 'ana', 'Gerente')}${conInactivas ? fila('u4', 'delia', 'Gerente', 'inactivo') + fila('u5', 'eva', 'Cajero', 'inactivo') : ''}</tbody></table>
${CONFIRMADOR}<script src="/js/shared-ui.js"></script><script src="/js/seguridad-module.js"></script><script src="/js/seguridad-index.js"></script></body></html>`;

/** Abre el listado y devuelve los cuerpos de los POST en lote. */
async function abrir(page) {
    const envios = [];
    await page.route(`${ORIGIN}/**`, (route) => {
        const req = route.request();
        const { pathname, searchParams } = new URL(req.url());
        if (req.method() === 'POST') envios.push(Object.fromEntries(new URLSearchParams(req.postData() || '')));
        return pathname.startsWith('/js/')
            ? route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + pathname) })
            : route.fulfill({ contentType: 'text/html', body: pagina(searchParams.get('mostrarInactivos') === 'True') });
    });
    await page.goto(`${ORIGIN}/`);
    return envios;
}

test('una cuenta marcada que el filtro oculta queda fuera de la acción en lote', async ({ page }) => {
    const envios = await abrir(page);
    const ids = page.locator('#bulkIds');
    const barra = page.locator('#bulkBar');

    await page.check('.row-check[value=u1]');
    await expect(ids).toHaveValue('u1');

    // La única marcada queda oculta: no hay nada para enviar.
    await page.selectOption('#filterRol', 'Cajero');
    await expect(page.locator('.usuario-row:visible')).toHaveText(['beto']);
    await expect(ids).toHaveValue('');
    await expect(barra).toBeHidden();

    // Se suma una visible: el contador, la confirmación y el envío hablan de una sola cuenta.
    await page.check('.row-check[value=u2]');
    await expect(page.locator('#selectedCount')).toHaveText('1');
    await barra.getByRole('button', { name: 'Desactivar' }).click();
    const confirmador = page.locator('#confirmModal');
    await expect(confirmador).toContainText('¿Desactivar 1 usuario?');
    await confirmador.getByRole('button', { name: 'Confirmar' }).click();
    await expect.poll(() => envios).toHaveLength(1);
    expect(envios[0]).toMatchObject({ accion: 'desactivar', ids: 'u2' });
});

// Al volver con Atrás el navegador repone los controles después del script y empareja las casillas por posición: con las filas ya
// ordenadas, la marca caía en otra cuenta y la lista se veía completa con el filtro puesto.
test('al volver con Atrás el filtro se respeta y ninguna cuenta queda marcada', async ({ page }) => {
    await abrir(page);
    const visibles = page.locator('.usuario-row:visible');
    await page.selectOption('#filterRol', 'Gerente');
    await expect(visibles).toHaveText(['ana', 'carla']);
    await page.check('.row-check[value=u3]');

    await page.goto(`${ORIGIN}/otra`);
    await page.goBack();

    const rol = await page.locator('#filterRol').inputValue();
    await expect(visibles).toHaveText(rol ? ['ana', 'carla'] : ['ana', 'beto', 'carla']);
    await expect(page.locator('.row-check:checked')).toHaveCount(0);
    await expect(page.locator('#bulkIds')).toHaveValue('');
    await expect(page.locator('#bulkBar')).toBeHidden();
});

// El listado llega sin las cuentas inactivas: elegir «Inactivo» dejaba «Sin resultados» aunque las hubiera.
test('filtrar por «Inactivo» trae las cuentas inactivas y conserva los demás filtros y el foco', async ({ page }) => {
    await abrir(page);
    const visibles = page.locator('.usuario-row:visible');
    await page.selectOption('#filterRol', 'Gerente');
    await page.locator('#filterEstado').focus();
    await page.selectOption('#filterEstado', 'inactivo');

    await expect(visibles).toHaveText(['delia']);
    await expect(page.locator('#filterEstado')).toHaveValue('inactivo');
    await expect(page.locator('#filterEstado')).toBeFocused();
    await expect(page.locator('#filterRol')).toHaveValue('Gerente');

    // Con el listado completo ya cargado, cambiar de estado vuelve a ser un filtro en la página.
    await page.selectOption('#filterEstado', 'activo');
    await expect(visibles).toHaveText(['ana', 'carla']);
    await page.selectOption('#filterEstado', 'inactivo');
    await expect(visibles).toHaveText(['delia']);

    // En teléfono los filtros están plegados: después de pedir las inactivas siguen abiertos y con el foco.
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto(`${ORIGIN}/`);
    await page.getByRole('button', { name: 'Filtros' }).click();
    await page.selectOption('#filterEstado', 'inactivo');
    await expect(visibles).toHaveText(['delia', 'eva']);
    await expect(page.locator('#filterEstado')).toBeFocused();
    await expect(page.getByRole('button', { name: 'Filtros' })).toHaveAttribute('aria-expanded', 'true');
});
