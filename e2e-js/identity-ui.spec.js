// @ts-check
/**
 * Identity (Login, Términos, Lockout y Mi perfil): el foco con teclado se ve en todos los controles y, tras un teléfono
 * inválido, la pantalla vuelve con el foco en el campo. Sin app ni base: markup de las vistas con el CSS real.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js identity-ui
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const CUENTA = 'Areas/Identity/Pages/Account/';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');

/** Reemplazo mínimo de Razor: conserva ids, clases y estructura; `verdaderas` son las condiciones que valen true. */
const render = (markup, verdaderas = []) => markup
    .replace(/\sautofocus="@(\w+)"/g, (_m, v) => (verdaderas.includes(v) ? ' autofocus' : ''))
    .replace(/\saria-invalid="@\((\w+) \? "true" : null\)"/g, (_m, v) => (verdaderas.includes(v) ? ' aria-invalid="true"' : ''))
    .replace(/\saria-describedby="@\([^\n]*\)"/g, '')
    .replace(/<(input|label|span)\b([^>]*?)\sasp-(?:for|validation-for)="(?:\w+\.)?(\w+)"/g, (_m, tag, antes, campo) =>
        tag === 'input' ? `<input${antes} id="Input_${campo}"` : `<${tag}${antes}`)
    .replace(/\sasp-page="[^"]*"/g, ' href="/Login"')
    .replace(/\sasp-[\w-]+="[^"]*"/g, '')
    .replace(/@\([^)]*\)|@Model(\.\w+)+/g, 'qa');

/** Formularios del login, en el orden de la vista: aceptación de términos, «desafiar» e inicio de sesión. */
const formularios = () => leer(CUENTA + 'Login.cshtml').match(/<form method="post"[\s\S]*?<\/form>/g) || [];
const textoLegal = () => (leer(CUENTA + 'Login.cshtml').match(/<div class="id-terms[\s\S]*?<\/div>/) || [''])[0];

async function abrir(page, cuerpo, hojas, clase = 'id-page') {
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        return pathname.startsWith('/css/')
            ? route.fulfill({ contentType: 'text/css', body: leer('wwwroot' + pathname) })
            : route.fulfill({
                contentType: 'text/html',
                body: `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><link rel="icon" href="data:,">
${hojas.map((h) => `<link rel="stylesheet" href="/css/${h}">`).join('')}</head><body class="${clase}"><main>${cuerpo}</main></body></html>`,
            });
    });
    await page.goto(`${ORIGIN}/`);
}

/** Controles que, enfocados con teclado, se ven igual que sin foco. Una sombra permanente no cuenta como foco. */
async function sinFocoVisible(page, selector) {
    const ver = (e) => { const c = getComputedStyle(e); return `${c.outlineStyle === 'none' ? '-' : c.outlineStyle + c.outlineWidth}|${c.boxShadow}`; };
    const controles = page.locator(selector);
    const total = await controles.count();
    expect(total).toBeGreaterThan(0);
    await page.addStyleTag({ content: '*{transition:none!important}' });
    await page.keyboard.press('Tab');
    const iguales = [];
    for (let i = 0; i < total; i++) {
        const c = controles.nth(i);
        await c.evaluate((e) => e.blur());
        const antes = await c.evaluate(ver);
        await c.focus();
        if (antes === await c.evaluate(ver)) iguales.push(await c.evaluate((e) => e.id || (e.textContent || '').trim()));
    }
    return iguales;
}

const CSS_IDENTITY = ['tailwind.css', 'palette.css', 'standalone-tokens.css'];
const CONTROLES = 'input:not([type=hidden]), button, a[href], [tabindex="0"]';

for (const [nombre, cuerpo] of /** @type {[string, () => string][]} */ ([
    ['inicio de sesión', () => formularios()[2]],
    ['aceptación de términos', () => textoLegal() + formularios()[0] + formularios()[1]],
    ['acceso bloqueado', () => (leer(CUENTA + 'Lockout.cshtml').match(/<main[\s\S]*<\/main>/) || [''])[0]],
])) {
    test(`${nombre}: el foco con teclado se ve en todos los controles, incluido el botón principal`, async ({ page }) => {
        await abrir(page, render(cuerpo()), CSS_IDENTITY);
        await expect(page.locator('.id-submit')).toHaveCount(1);
        expect(await sinFocoVisible(page, CONTROLES)).toEqual([]);

        const boton = page.locator('.id-submit');
        await boton.focus();
        await expect(boton).toHaveCSS('outline-style', 'solid');
        await expect(boton).toHaveCSS('outline-width', '2px');
    });
}

const perfil = () => (leer(CUENTA + 'Manage/Index.cshtml').match(/<form id="profile-form"[\s\S]*?<\/form>/) || [''])[0];

test('mi perfil: el usuario (solo lectura) también muestra el foco con teclado', async ({ page }) => {
    await abrir(page, render(perfil()), ['tailwind.css', 'palette.css', 'shared-components.css'], '');
    expect(await sinFocoVisible(page, '#Username, #Input_PhoneNumber, #update-profile-button')).toEqual([]);
});

test('mi perfil: con el teléfono rechazado el foco vuelve al campo; sin error no se mueve', async ({ page }) => {
    await abrir(page, render(perfil(), ['telefonoInvalido']), ['tailwind.css'], '');
    await expect(page.locator('#Input_PhoneNumber')).toBeFocused();
    await expect(page.locator('#Input_PhoneNumber')).toHaveAttribute('aria-invalid', 'true');

    await page.unrouteAll();
    await abrir(page, render(perfil()), ['tailwind.css'], '');
    await expect(page.locator('#Input_PhoneNumber')).toBeVisible();
    await expect(page.locator('#Input_PhoneNumber')).not.toBeFocused();
});

test('términos rechazados: a 320 px el campo inválido y su mensaje quedan a la vista', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 640 });
    const cuerpo = render(textoLegal() + formularios()[0], ['nombreInvalido', 'terminosInvalido'])
        .replace(/(id="err-nombre"[^>]*>)/, '$1Debés escribir tu nombre completo (mínimo 3 caracteres) para confirmar la aceptación.');
    // El relleno reproduce la altura de la cabecera con el logo, que deja el campo en el borde inferior.
    await abrir(page, `<div style="height:280px"></div>${cuerpo}<div style="height:200px"></div>`, CSS_IDENTITY);
    await page.evaluate(() => scrollTo(0, 0));
    await page.addScriptTag({ content: leer('wwwroot/js/identity-login.js') });

    await expect(page.locator('#Input_NombreCompleto')).toBeFocused();
    await expect(page.locator('#Input_NombreCompleto')).toBeInViewport({ ratio: 1 });
    await expect(page.locator('#err-nombre')).toBeInViewport({ ratio: 1 });
});
