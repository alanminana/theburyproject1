// @ts-check
/**
 * GLOB-03B — bajas/desbloqueos migrados a data-confirm y "eliminar rol" en JS con requestSubmit.
 *
 * Sin app ni base: csp-actions.js, shared-ui.js, el partial del modal y los módulos reales en una página sintética con
 * CSP estricta; los envíos se cuentan con page.route. El contrato de las vistas reales se verifica leyéndolas.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js glob03b-handlers
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');

const MODULOS = ['seguridad-module.js', 'seguridad-roles.js', 'proveedor-module.js', 'documento-module.js'];

const form = (id, accion, attrs) => `<form id="${id}" method="post" action="/${accion}" data-prevent-double-submit ${attrs}>
  <input type="hidden" name="id" value="7"><input type="hidden" name="returnUrl" value="/volver">
  <button type="submit">${id}</button></form>`;

const CUERPO = [
    form('desbloquear', 'Usuarios/Desbloquear', 'data-confirm="¿Desbloquear a ana?" data-confirm-tone="primary"'),
    form('desactivar', 'Seguridad/ToggleRolActivo', 'class="js-deactivate-role-form" data-confirm="¿Desactivar el rol Caja? Lo tienen asignado 2 usuarios." data-confirm-tone="primary"'),
    form('proveedor', 'Proveedor/Delete/7', 'data-proveedor-delete-form data-confirm="¿Estás seguro de eliminar &quot;ACME&quot;? Esta acción no se puede deshacer."'),
    form('documento', 'DocumentoCliente/Delete/7', 'data-documento-delete-form data-confirm-message="Se borra el documento «DNI» de Prueba, Ana, con su archivo. No se puede deshacer: para recuperarlo hay que volver a subirlo." data-confirm-title="Eliminar el documento" data-confirm-label="Sí, eliminar el documento" data-confirm-tone="danger"'),
    form('rol', 'Seguridad/DeleteRol', 'class="js-delete-role-form" data-seguridad-role-name="Caja" data-seguridad-has-users="false"'),
    form('rolConUsuarios', 'Seguridad/DeleteRol', 'class="js-delete-role-form" data-seguridad-role-name="Ventas" data-seguridad-has-users="true"'),
    '<div id="rolesActionFeedback" class="hidden"></div>',
].join('\n');

const PAGINA_JS = `
window.envios = [];
document.addEventListener('submit', function (e) { window.envios.push({ id: e.target.getAttribute('id'), cancelado: e.defaultPrevented }); });
window.TheBury.ProveedorModule.initIndex();
window.TheBury.DocumentoClienteModule.initIndex();`;

async function montar(page, { confirmador = true } = {}) {
    const posts = [];
    const errores = [];
    const nativos = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('dialog', async (d) => { nativos.push(d.message()); await d.dismiss(); });
    const scripts = ['csp-actions.js', ...(confirmador ? ['shared-ui.js'] : []), ...MODULOS];
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/tailwind.css"></head><body>
${CUERPO}${PARTIAL}${scripts.map((s) => `<script src="/${s}"></script>`).join('')}<script src="/pagina.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/tailwind.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/tailwind.css') });
        if (url.pathname === '/pagina.js') {
            return route.fulfill({ contentType: 'text/javascript', body: confirmador ? PAGINA_JS : '' });
        }
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        posts.push({ ruta: url.pathname, datos: req.postData() });
        // 204: el navegador no cambia de documento, así se puede seguir observando la página.
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { posts, errores, nativos };
}

const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const boton = (page, id) => page.locator(`#${id} button[type=submit]`);
const asentar = (page) => page.waitForTimeout(250);

for (const [id, ruta, tono, mensaje] of [
    ['desbloquear', '/Usuarios/Desbloquear', 'primary', '¿Desbloquear a ana?'],
    ['desactivar', '/Seguridad/ToggleRolActivo', 'primary', '¿Desactivar el rol Caja? Lo tienen asignado 2 usuarios.'],
    ['proveedor', '/Proveedor/Delete/7', 'danger', '¿Estás seguro de eliminar "ACME"? Esta acción no se puede deshacer.'],
    ['documento', '/DocumentoCliente/Delete/7', 'danger', 'Se borra el documento «DNI» de Prueba, Ana, con su archivo. No se puede deshacer: para recuperarlo hay que volver a subirlo.'],
    ['rol', '/Seguridad/DeleteRol', 'danger', '¿Eliminar el rol Caja? Esta acción no se puede deshacer.'],
]) {
    test(`${id}: cancelar no envía; aceptar envía una sola vez y los listeners de submit corren`, async ({ page }) => {
        const { posts, errores, nativos } = await montar(page);
        await boton(page, id).click();
        await expect(page.locator('#confirmModalBody')).toHaveText(mensaje);
        await expect(aceptar(page)).toHaveClass(tono === 'primary' ? /btn-erp-primary/ : /btn-erp-danger--lleno/);
        await page.keyboard.press('Escape');
        await expect(dialogo(page)).toBeHidden();
        await asentar(page);
        expect(posts).toEqual([]);

        await boton(page, id).click(); // cancelar no deja el botón bloqueado
        await aceptar(page).click();
        await expect.poll(() => posts.length).toBe(1);
        await asentar(page);
        expect(posts).toEqual([{ ruta, datos: 'id=7&returnUrl=%2Fvolver' }]);
        // El envío confirmado llega sin cancelar al resto de los listeners (form.submit() no los dispararía).
        const vistos = await page.evaluate(() => /** @type {any} */ (window).envios);
        expect(vistos.filter((v) => !v.cancelado)).toEqual([{ id, cancelado: false }]);
        await expect(page.locator(`#${id}`)).toHaveAttribute('aria-busy', 'true'); // anti doble envío
        expect(nativos).toEqual([]);
        expect(errores).toEqual([]);
    });
}

test('rol con usuarios: avisa sin preguntar ni enviar; desactivar limpia el aviso antes de preguntar', async ({ page }) => {
    const { posts, errores } = await montar(page);
    await boton(page, 'rolConUsuarios').click();
    await expect(page.locator('#rolesActionFeedback')).toHaveText('No se puede eliminar Ventas porque todavía tiene usuarios asignados.');
    await expect(dialogo(page)).toBeHidden();
    await boton(page, 'desactivar').click();
    await expect(page.locator('#rolesActionFeedback')).toHaveText('');
    await page.keyboard.press('Escape');
    await asentar(page);
    expect(posts).toEqual([]);
    expect(errores).toEqual([]);
});

test('sin confirmador global ningún flujo envía sin preguntar', async ({ page }) => {
    const { posts, nativos } = await montar(page, { confirmador: false });
    for (const id of ['desbloquear', 'desactivar', 'proveedor', 'documento', 'rol']) await boton(page, id).click();
    await asentar(page);
    expect(posts).toEqual([]); // declarativos: confirm() nativo rechazado; eliminar rol: no ejecuta
    expect(nativos).toHaveLength(4);
});

test('las vistas reales declaran la confirmación, el anti doble envío y el tono', () => {
    const roles = leer('Views/Shared/_SeguridadRolesTab.cshtml');
    expect(roles).toMatch(/data-confirm="@\(rol\.Activo \?[^\n]*CantidadUsuarios[^\n]*: null\)"\s+data-confirm-tone="primary"\s+data-prevent-double-submit/);
    expect(roles).toMatch(/data-seguridad-has-users="[^\n]*\s+data-prevent-double-submit>/);
    // DEF-011: el desbloqueo ya no es una confirmación declarativa: abre el modal que pide el motivo (anti doble envío por bindAjaxModal).
    const usuarios = leer('Views/Shared/_SeguridadUsuariosTab.cshtml');
    expect(usuarios).not.toMatch(/asp-action="Desbloquear"/);
    expect(usuarios).toMatch(/data-seguridad-user-id="@user\.Id" data-seguridad-return-url="@currentUrl"\s+class="btn-unlock-user row-action"/);
    expect(leer('Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml')).toMatch(/<textarea id="unlockMotivo" name="motivo"[^>]*maxlength=/);
    expect(leer('Views/Proveedor/_ProveedoresResultados.cshtml')).toMatch(
        /data-proveedor-delete-form[^\n]*data-confirm="[^\n]*@p\.RazonSocial[^\n]*data-prevent-double-submit/);
    // Eliminar un documento: título con la acción, la consecuencia (AvisoAlEliminar) y el verbo en el botón (STANDARD §8 bis).
    for (const [vista, cantidad] of /** @type {const} */ ([['Details_tw', 1], ['_DocumentoFila', 1]])) {
        const html = leer(`Views/DocumentoCliente/${vista}.cshtml`);
        expect(html.match(/data-confirm-message="@Model\.AvisoAlEliminar"\s+data-confirm-title="Eliminar el documento"\s+data-confirm-label="Sí, eliminar el documento"\s+data-confirm-tone="danger"\s+data-prevent-double-submit>/g)).toHaveLength(cantidad);
    }
    for (const js of MODULOS.concat('seguridad-index.js')) {
        if (js === 'documento-module.js') continue; // conserva form.submit() solo en "limpiar filtros"
        expect(leer(`wwwroot/js/${js}`), js).not.toMatch(/Form\.submit\(\)|form\.submit\(\)/);
    }
});
