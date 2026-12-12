// @ts-check
/**
 * Usuarios (UI4): contratos entre los parciales de Views/Usuarios y el JS de Seguridad que los abre (cerrado, no se
 * edita): ids que el JS necesita, doble envío, validación previa sin POST y cancelación.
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
<div id="createUserContainer"></div><div id="changePassContainer"></div><div id="blockUserContainer"></div>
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

for (const [nombre, parcial, abrir, titulo] of [
    ['crear', CREAR, 'btn-open-create-user', 'createUserTitle'],
    ['bloquear', BLOQUEAR, 'btn-block-user', 'blockUserTitle'],
    ['contraseña', CLAVE, 'btn-change-pass', 'changePassTitle'],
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
