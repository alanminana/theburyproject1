// @ts-check
/**
 * Usuarios (UI4): contratos entre los parciales de Views/Usuarios y el JS de Seguridad que los abre: ids que el JS necesita, doble envío, validación previa sin POST y cancelación.
 * Sin app ni base: JS real sobre el markup de las vistas, con las expresiones Razor reemplazadas.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js usuarios-ui4
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** Reemplazo mínimo de Razor: conserva el markup (ids, data-*, estructura) y descarta la lógica de servidor. */
function render(rel) {
    return leer(rel)
        .replace(/^﻿/, '')
        .replace(/@\*[\s\S]*?\*@/g, '')
        .replace(/^@(model|inject|using).*$/gm, '')
        .replace(/@\{[\s\S]*?\n\}/g, '')
        .replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="x">')
        .replace(/^\s*(@(if|foreach)\b.*|else|\{|\})\s*$/gm, '')
        .replace(/data-required-length="[^"]*"/, 'data-required-length="6"')
        .replace(/data-require-(uppercase|lowercase|digit)="[^"]*"/g, 'data-require-$1="true"')
        .replace(/data-require-symbol="[^"]*"/, 'data-require-symbol="false"')
        .replace(/<a\b([^>]*?)asp-controller="(\w+)" asp-action="(\w+)"/g, '<a$1href="/$2/$3"')
        .replace(/asp-controller="(\w+)" asp-action="(\w+)"/g, 'action="/$1/$2"')
        .replace(/<form asp-action="(\w+)"/g, '<form action="/Usuarios/$1"')
        .replace(/(<label\b[^>]*?)\sasp-for="(\w+)"/g, '$1 for="$2"')
        .replace(/<(input|textarea|select)\b([^>]*?)\sasp-for="(\w+)"([^>]*?)>/g, (_m, tag, antes, campo, despues) => {
            const atributos = antes + despues;
            const id = /\sid="/.test(atributos) ? '' : ` id="${campo}"`;
            const nombre = /\sname="/.test(atributos) ? '' : ` name="${campo}"`;
            return `<${tag}${id}${nombre}${antes}${despues}>`;
        })
        .replace(/asp-[\w-]+="[^"]*"/g, '')
        .replace(/(min|max|pattern|title|minlength)="[^"]*@[^"]*"/g, '')
        .replace(/@\([^)]*\)/g, '')
        .replace(/@Model(\.\w+)+(\(\))*/g, 'qa');
}

/** Monta el contenedor como en Seguridad y responde los POST con una demora controlada. */
async function montar(page, { parcial, abrir, respuesta = { success: false, errors: ['Rechazo de prueba'] } }) {
    const posts = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    const pagina = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,">
<style>.hidden{display:none}.opacity-0{opacity:1}</style></head><body>
<button type="button" class="${abrir}" data-seguridad-user-id="u1">Abrir</button>
<div id="createUserContainer"></div><div id="changePassContainer"></div><div id="blockUserContainer"></div><div id="unlockUserContainer"></div>
<script src="/js/seguridad-module.js"></script><script src="/js/seguridad-index.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.startsWith('/js/')) {
            return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + url.pathname) });
        }
        if (route.request().method() === 'POST') {
            posts.push(url.pathname);
            await new Promise((r) => setTimeout(r, 400));
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify(respuesta) });
        }
        if (url.pathname.startsWith('/Usuarios/')) {
            return route.fulfill({ contentType: 'text/html', body: render(parcial) });
        }
        return route.fulfill({ contentType: 'text/html', body: pagina });
    });
    await page.goto(`${ORIGIN}/`);
    await page.click(`.${abrir}`);
    return { posts, errores };
}

const CREAR = 'Views/Usuarios/_CreateModal_tw.cshtml';
const BLOQUEAR = 'Views/Usuarios/_BloquearUsuarioModal_tw.cshtml';
const CLAVE = 'Views/Usuarios/_CambiarPasswordModal_tw.cshtml';
const DESBLOQUEAR = 'Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml';

for (const [nombre, parcial, abrir, titulo] of [
    ['crear', CREAR, 'btn-open-create-user', 'createUserTitle'],
    ['bloquear', BLOQUEAR, 'btn-block-user', 'blockUserTitle'],
    ['contraseña', CLAVE, 'btn-change-pass', 'changePassTitle'],
    ['desbloquear', DESBLOQUEAR, 'btn-unlock-user', 'unlockUserTitle'],
]) {
    test(`modal ${nombre}: es un diálogo con nombre, etiquetas asociadas y se cierra sin enviar`, async ({ page }) => {
        const { posts, errores } = await montar(page, { parcial, abrir });
        const dialogo = page.getByRole('dialog');
        await expect(dialogo).toBeVisible();
        await expect(dialogo).toHaveAttribute('aria-modal', 'true');
        await expect(dialogo).toHaveAttribute('aria-labelledby', titulo);
        const sinNombre = await dialogo.locator('input:not([type=hidden]), textarea, select, button').evaluateAll((els) => els
            .filter((el) => !(el.getAttribute('aria-label') || /** @type {HTMLInputElement} */ (el).labels?.length
                || (el.tagName === 'BUTTON' && el.textContent?.trim())))
            .map((el) => el.outerHTML.slice(0, 80)));
        expect(sinNombre).toEqual([]);
        await page.keyboard.press('Escape');
        await expect(page.getByRole('dialog')).toHaveCount(0);
        expect(posts).toEqual([]);
        expect(errores).toEqual([]);
    });
}

test('crear: doble clic con respuesta demorada envía un solo POST, anuncia el rechazo y rehabilita', async ({ page }) => {
    const { posts } = await montar(page, { parcial: CREAR, abrir: 'btn-open-create-user' });
    await page.fill('#formCreateUser [name=UserName]', 'qa.nuevo');
    await page.fill('#formCreateUser [name=Email]', 'qa@qa.local');
    await page.fill('#formCreateUser [name=Password]', 'QaSint123');
    await page.fill('#formCreateUser [name=ConfirmPassword]', 'QaSint123');
    await page.locator('#submitCreateUser').dblclick();
    await expect(page.locator('#createUserErrors[role=alert]')).toContainText('Rechazo de prueba');
    await expect(page.locator('#submitCreateUser')).toBeEnabled();
    expect(posts).toEqual(['/Usuarios/Create']);
});

test('bloquear: sin motivo no hay POST; con motivo, doble clic envía uno solo', async ({ page }) => {
    const { posts } = await montar(page, { parcial: BLOQUEAR, abrir: 'btn-block-user' });
    await page.click('#submitBlockUser');
    await expect(page.locator('#blockUserErrorList')).toContainText('El motivo de bloqueo es requerido.');
    expect(posts).toEqual([]);
    await page.fill('#formBlockUser [name=MotivoBloqueo]', 'Prueba sintética');
    await expect(page.locator('#blockUserErrors')).toBeHidden();
    await page.locator('#submitBlockUser').dblclick();
    await expect(page.locator('#blockUserErrorList')).toContainText('Rechazo de prueba');
    expect(posts).toEqual(['/Usuarios/Bloquear']);
});

// DEF-011: el desbloqueo pide motivo, como el bloqueo.
test('desbloquear: sin motivo no hay POST; con motivo, doble clic envía uno solo', async ({ page }) => {
    const { posts } = await montar(page, { parcial: DESBLOQUEAR, abrir: 'btn-unlock-user' });
    await expect(page.getByLabel('Motivo del desbloqueo')).toHaveAttribute('maxlength', '250');
    await page.getByLabel('Motivo del desbloqueo').fill('   ');
    await page.click('#submitUnlockUser');
    await expect(page.locator('#unlockUserErrors[role=alert]')).toContainText('El motivo del desbloqueo es requerido.');
    expect(posts).toEqual([]);
    await page.getByLabel('Motivo del desbloqueo').fill('Prueba sintética');
    await expect(page.locator('#unlockUserErrors')).toBeHidden();
    await page.locator('#submitUnlockUser').dblclick();
    await expect(page.locator('#unlockUserErrorList')).toContainText('Rechazo de prueba');
    await expect(page.locator('#submitUnlockUser')).toBeEnabled();
    expect(posts).toEqual(['/Usuarios/Desbloquear']);
});

test('contraseña: débil no envía; mostrar/ocultar y coincidencia funcionan; válida envía un solo POST', async ({ page }) => {
    const { posts } = await montar(page, { parcial: CLAVE, abrir: 'btn-change-pass' });
    const nueva = page.getByLabel('Nueva contraseña', { exact: true });
    await nueva.fill('abc');
    await page.getByLabel('Confirmar nueva contraseña', { exact: true }).fill('abc'); // con required vacío no hay submit
    await page.click('#submitChangePass');
    await expect(page.locator('#changePassErrorList')).toContainText('al menos 6 caracteres');
    expect(posts).toEqual([]);

    await page.locator('[data-target=newPasswordInput]').click();
    await expect(nueva).toHaveAttribute('type', 'text');
    await nueva.fill('QaSint123');
    await page.getByLabel('Confirmar nueva contraseña', { exact: true }).fill('QaSint123');
    await expect(page.locator('#matchIndicator')).toContainText('Las contraseñas coinciden');
    await page.locator('#submitChangePass').dblclick();
    await expect(page.locator('#changePassErrorList')).toContainText('Rechazo de prueba');
    expect(posts).toEqual(['/Usuarios/CambiarPassword']);
});

test('baja lógica: doble clic envía un solo POST y Cancelar no envía', async ({ page }) => {
    const posts = [];
    const vista = render('Views/Usuarios/Delete_tw.cshtml');
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.startsWith('/js/')) {
            return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + url.pathname) });
        }
        if (route.request().method() === 'POST') {
            posts.push(url.pathname);
            await new Promise((r) => setTimeout(r, 600));
            return route.fulfill({ contentType: 'text/html', body: '<p id="listo">ok</p>' });
        }
        return route.fulfill({
            contentType: 'text/html',
            body: `<!doctype html><meta charset="utf-8"><link rel="icon" href="data:,">${vista}<script src="/js/shared-ui.js"></script>`,
        });
    });
    await page.goto(`${ORIGIN}/`);
    await page.getByRole('link', { name: 'Cancelar' }).last().click() // la rama sin returnUrl es la que queda con ruta;
    expect(posts).toEqual([]);

    await page.goto(`${ORIGIN}/`);
    await page.getByRole('button', { name: 'Confirmar baja lógica' }).dblclick();
    await expect(page.locator('#listo')).toBeVisible();
    expect(posts).toHaveLength(1);
});

// Foco de los modales (seguridad-module.js, tarjetas con data-modal-foco).
for (const [nombre, parcial, abrir, tarjeta] of [
    ['crear', CREAR, 'btn-open-create-user', '#createUserCard'],
    ['bloquear', BLOQUEAR, 'btn-block-user', '#blockUserCard'],
    ['contraseña', CLAVE, 'btn-change-pass', '#changePassCard'],
    ['desbloquear', DESBLOQUEAR, 'btn-unlock-user', '#unlockUserCard'],
]) {
    test(`foco ${nombre}: empieza en el primer campo, Tab no sale del diálogo y Escape lo devuelve`, async ({ page }) => {
        await montar(page, { parcial, abrir });
        await expect(page.getByRole('dialog')).toBeVisible();
        const campo = page.locator(`${tarjeta} :is(input:not([type=hidden]), select, textarea)`).first();
        await expect(campo).toBeFocused();

        const dentro = () => page.evaluate((sel) => !!document.activeElement?.closest(sel), tarjeta);
        const total = await page.locator(`${tarjeta} :is(a[href], button, input:not([type=hidden]), select, textarea)`).count();
        for (const tecla of ['Tab', 'Shift+Tab']) {
            for (let i = 0; i <= total; i++) {
                await page.keyboard.press(tecla);
                expect(await dentro(), `${tecla} #${i}`).toBe(true);
            }
        }

        await page.keyboard.press('Escape');
        await expect(page.getByRole('dialog')).toHaveCount(0);
        await expect(page.locator(`.${abrir}`)).toBeFocused();

        // Safari no enfoca el botón al hacer clic (element.click() tampoco): el foco tiene que volver igual.
        await page.locator(`.${abrir}`).evaluate((boton) => { boton.blur(); boton.click(); });
        await expect(campo).toBeFocused();
        await page.keyboard.press('Escape');
        await expect(page.getByRole('dialog')).toHaveCount(0);
        await expect(page.locator(`.${abrir}`)).toBeFocused();
    });
}

test('foco: cerrar con el botón devuelve el foco y Tab queda libre después', async ({ page }) => {
    await montar(page, { parcial: BLOQUEAR, abrir: 'btn-block-user' });
    await page.click('#cancelBlockUser');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.locator('.btn-block-user')).toBeFocused();
    expect(await page.evaluate(() => {
        const e = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
        document.dispatchEvent(e);
        return e.defaultPrevented;
    })).toBe(false);
});

test('foco: un modal de Seguridad sin data-modal-foco conserva su comportamiento', async ({ page }) => {
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.startsWith('/js/')) {
            return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + url.pathname) });
        }
        return route.fulfill({
            contentType: 'text/html',
            body: '<!doctype html><meta charset="utf-8"><link rel="icon" href="data:,"><button id="abrir">Abrir</button>'
                + '<div id="c"><div id="b"></div><div id="k"><input id="campo"><button id="x">Cerrar</button></div></div>'
                + '<script src="/js/seguridad-module.js"></script>',
        });
    });
    await page.goto(`${ORIGIN}/`);
    await page.focus('#abrir');
    const tabRetenido = await page.evaluate(() => {
        const modulo = /** @type {any} */ (window).TheBury.SeguridadModule;
        const state = modulo.createState();
        modulo.bindEscapeToState(state);
        const por = (id) => document.getElementById(id);
        modulo.bindModalFrame(state, { container: por('c'), backdrop: por('b'), card: por('k'), closeButtons: [por('x')] });
        const e = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
        document.dispatchEvent(e);
        return e.defaultPrevented;
    });
    expect(tabRetenido).toBe(false);
    await expect(page.locator('#abrir')).toBeFocused();
});

// DEF-27: confirmar el email, bloquear o reactivar vuelven al detalle con el resultado, que ahí no se veía.
test('el detalle de usuario muestra los mismos cuatro avisos que el listado', () => {
    const avisos = (texto, patron) => Object.fromEntries([...texto.matchAll(patron)].map(([, clave, variante, rol]) => [clave, `${variante}/${rol}`]));
    const listado = avisos(leer('Views/Shared/_SeguridadUsuariosTab.cshtml'),
        /TempData\["(\w+)"\] != null\)[\s\S]*?toast-msg alert-erp alert-erp-(\w+)" role="(\w+)"/g);
    const vista = leer('Views/Usuarios/Details_tw.cshtml');
    const detalle = avisos(vista, /Clave: "(\w+)", Variante: "(\w+)".*?Rol: "(\w+)"/g);

    expect(listado).toEqual({ Success: 'success/status', Error: 'error/alert', Warning: 'warning/alert', Info: 'info/status' });
    expect(detalle).toEqual(listado);
    expect(vista).toContain('TempData[aviso.Clave] is { } mensaje');
    expect(vista).toContain('class="toast-msg alert-erp alert-erp-@aviso.Variante" role="@aviso.Rol"');
});

// Los filtros pasaban el evento como primer argumento de applyFilters (skipHide) y ninguna fila se ocultaba: «Seleccionar todos»
// alcanzaba a usuarios fuera del filtro.
test('filtrar usuarios oculta las demás filas y «Seleccionar todos» solo toma las visibles', async ({ page }) => {
    const fila = (id, nombre, rol) => `<tr class="usuario-row" data-search="${nombre}" data-role-values="${rol}"><td><input type="checkbox" class="row-check" value="${id}">${nombre}</td></tr>`;
    const pagina = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"><style>.hidden{display:none}</style></head><body>
<input id="searchUsuarios" type="search"><select id="filterRol"><option value="">Todos</option><option>Cajero</option></select>
<div id="bulkBar" class="hidden"><form id="bulkForm"><input type="hidden" id="bulkIds"></form></div><input type="checkbox" id="selectAll">
<table><tbody id="usuariosTableBody">${fila('u1', 'ana', 'Gerente')}${fila('u2', 'beto', 'Cajero')}${fila('u3', 'carla', 'Gerente')}</tbody></table>
<div id="emptyFilterState" class="hidden">Sin resultados</div>
<script src="/js/seguridad-module.js"></script><script src="/js/seguridad-index.js"></script></body></html>`;
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        return pathname.startsWith('/js/')
            ? route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + pathname) })
            : route.fulfill({ contentType: 'text/html', body: pagina });
    });
    await page.goto(`${ORIGIN}/`);
    const visibles = page.locator('.usuario-row:visible');
    await expect(visibles).toHaveCount(3);

    await page.fill('#searchUsuarios', 'zzzz');
    await expect(visibles).toHaveCount(0);
    await expect(page.locator('#emptyFilterState')).toBeVisible();

    await page.fill('#searchUsuarios', '');
    await page.selectOption('#filterRol', 'Cajero');
    await expect(visibles).toHaveText(['beto']);
    await page.check('#selectAll');
    await expect(page.locator('#bulkIds')).toHaveValue('u2');
});
