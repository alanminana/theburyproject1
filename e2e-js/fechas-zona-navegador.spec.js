// @ts-check
/**
 * Fechas con el navegador fuera de la hora argentina (PC en UTC o en otro país): el «hoy» de data-fecha (fecha-defaults.js) y la
 * validación del fin de un bloqueo (seguridad-index.js) usan la hora comercial argentina, la misma que usa el servidor. Antes tomaban la
 * zona del navegador: a las 22:30 de Argentina «hoy» ya era mañana y un bloqueo hasta dentro de 5 minutos se rechazaba como pasado.
 * Sin app ni base: JS real sobre el markup de la vista, con las expresiones Razor reemplazadas (mismo criterio que usuarios-ui4).
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js fechas-zona-navegador
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

// 15/12/2026 a las 22:30 en Argentina = 16/12 01:30 UTC = 16/12 02:30 en Madrid.
const NOCHE = new Date('2026-12-16T01:30:00Z');

/** Reemplazo mínimo de Razor del modal de bloqueo: conserva ids, name, data-* y estructura; quita min/max calculados por el servidor. */
function renderBloqueo() {
    return leer('Views/Usuarios/_BloquearUsuarioModal_tw.cshtml')
        .replace(/^﻿/, '')
        .replace(/@\*[\s\S]*?\*@/g, '')
        .replace(/^@(model|inject|using).*$/gm, '')
        .replace(/@\{[\s\S]*?\n\}/g, '')
        .replace(/@Html\.AntiForgeryToken\(\)/g, '<input type="hidden" name="__RequestVerificationToken" value="x">')
        .replace(/asp-controller="(\w+)" asp-action="(\w+)"/g, 'action="/$1/$2"')
        .replace(/(<label\b[^>]*?)\sasp-for="(\w+)"/g, '$1 for="$2"')
        .replace(/<(input|textarea|select)\b([^>]*?)\sasp-for="(\w+)"([^>]*?)>/g,
            (_m, tag, antes, campo, despues) => `<${tag} id="${campo}" name="${campo}"${antes}${despues}>`)
        .replace(/asp-[\w-]+="[^"]*"/g, '')
        .replace(/(min|max)="[^"]*@[^"]*"/g, '')
        .replace(/@\([^)]*\)/g, '')
        .replace(/@Model(\.\w+)+(\(\))*/g, 'qa');
}

const PAGINA_CAMPOS = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>
<input id="hoy" type="date" data-fecha="hoy">
<input id="hoy-local" type="datetime-local" data-fecha="hoy">
<input id="futura" type="date" data-fecha="futura">
<input id="historica" type="date" data-fecha="hoy" value="2026-12-01">
<script src="/js/fecha-defaults.js"></script></body></html>`;

const PAGINA_SEGURIDAD = `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,">
<style>.hidden{display:none}.opacity-0{opacity:1}</style></head><body>
<button type="button" class="btn-block-user" data-seguridad-user-id="u1">Bloquear</button>
<div id="createUserContainer"></div><div id="changePassContainer"></div><div id="blockUserContainer"></div>
<script src="/js/fecha-defaults.js"></script><script src="/js/seguridad-module.js"></script><script src="/js/seguridad-index.js"></script></body></html>`;

async function servir(page, pagina) {
    const posts = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.startsWith('/js/')) return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot' + url.pathname) });
        if (route.request().method() === 'POST') {
            // seguridad-module envía FormData (multipart); se acepta también urlencoded.
            const cuerpo = route.request().postData() || '';
            const multipart = /name="BloqueadoHasta"\r?\n\r?\n([^\r\n]*)/.exec(cuerpo);
            posts.push({ ruta: url.pathname, hasta: multipart ? multipart[1] : new URLSearchParams(cuerpo).get('BloqueadoHasta') });
            return route.fulfill({ contentType: 'application/json', body: JSON.stringify({ success: false, errors: ['Rechazo de prueba'] }) });
        }
        if (url.pathname.startsWith('/Usuarios/')) return route.fulfill({ contentType: 'text/html', body: renderBloqueo() });
        return route.fulfill({ contentType: 'text/html', body: pagina });
    });
    return { posts, errores };
}

for (const timezoneId of ['America/Argentina/Buenos_Aires', 'UTC', 'Europe/Madrid']) {
    test.describe(`con el navegador en ${timezoneId}`, () => {
        test.use({ timezoneId });

        test('data-fecha completa y limita con el día comercial argentino', async ({ page }) => {
            await page.clock.setFixedTime(NOCHE);
            const { errores } = await servir(page, PAGINA_CAMPOS);
            await page.goto(`${ORIGIN}/`);

            await expect(page.locator('#hoy')).toHaveValue('2026-12-15');
            await expect(page.locator('#hoy')).toHaveAttribute('min', '2026-12-15');
            await expect(page.locator('#hoy-local')).toHaveValue('2026-12-15T22:30');
            await expect(page.locator('#futura')).toHaveAttribute('min', '2026-12-15');
            await expect(page.locator('#historica')).toHaveValue('2026-12-01');
            await expect(page.locator('#historica')).not.toHaveAttribute('min', /./);

            // Un campo que llega después (modal inyectado) recibe la misma fecha.
            await page.evaluate(() => {
                const i = document.createElement('input');
                i.type = 'date'; i.id = 'tardio'; i.setAttribute('data-fecha', 'hoy');
                document.body.appendChild(i);
            });
            await expect(page.locator('#tardio')).toHaveValue('2026-12-15');
            expect(errores).toEqual([]);
        });

        test('bloqueo: unos minutos después de la hora comercial se envía; una hora ya pasada no', async ({ page }) => {
            await page.clock.setFixedTime(NOCHE);
            const { posts, errores } = await servir(page, PAGINA_SEGURIDAD);
            await page.goto(`${ORIGIN}/`);
            await page.click('.btn-block-user');
            await page.fill('#formBlockUser [name=MotivoBloqueo]', 'Prueba sintética');
            const hasta = page.locator('#formBlockUser [name=BloqueadoHasta]');

            // El mínimo que pone data-fecha="futura" es el día comercial (antes, en UTC o Madrid, era el 16 y el navegador frenaba el envío).
            await expect(hasta).toHaveAttribute('min', '2026-12-15T00:00');

            // 22:25 de Argentina ya pasó: no se envía.
            await hasta.fill('2026-12-15T22:25');
            await page.click('#submitBlockUser');
            await expect(page.locator('#blockUserErrorList')).toContainText('La fecha de bloqueo debe ser posterior a la fecha actual.');
            expect(posts).toEqual([]);

            // 22:35 de Argentina (cinco minutos después) se envía tal cual: el servidor la toma como hora comercial.
            await hasta.fill('2026-12-15T22:35');
            await page.click('#submitBlockUser');
            await expect(page.locator('#blockUserErrorList')).toContainText('Rechazo de prueba');
            expect(posts).toEqual([{ ruta: '/Usuarios/Bloquear', hasta: '2026-12-15T22:35' }]);

            // Pasada la medianoche argentina también (en Madrid ya es de día, en UTC son las 03:10).
            await hasta.fill('2026-12-16T00:10');
            await page.click('#submitBlockUser');
            await expect.poll(() => posts.length).toBe(2);
            expect(posts[1]).toEqual({ ruta: '/Usuarios/Bloquear', hasta: '2026-12-16T00:10' });
            expect(errores).toEqual([]);
        });
    });
}
