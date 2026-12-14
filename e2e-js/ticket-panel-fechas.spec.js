// @ts-check
/**
 * Panel lateral de incidentes: la API devuelve el instante UTC sin «Z». El panel lo muestra en hora comercial
 * argentina, igual que las vistas del servidor, sea cual sea la zona del navegador.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js ticket-panel-fechas
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const SCRIPT = fs.readFileSync(path.join(__dirname, '..', 'wwwroot/js/ticket-panel.js'), 'utf8');
const IDS_LISTA = ['lista-loading', 'lista-error', 'lista-empty', 'lista-more'];
const PAGINA = `<!doctype html><html lang="es"><body>
<aside id="ticket-panel" class="translate-x-full" inert><h2 id="tp-panel-title"></h2><button id="tp-back-btn">Volver</button><button id="tp-close-btn">Cerrar</button>
<div id="tp-view-lista">${IDS_LISTA.map((i) => `<div id="tp-${i}"></div>`).join('')}<ul id="tp-lista-items"></ul></div>
<div id="tp-view-detalle"><div id="tp-detalle-loading"></div><div id="tp-detalle-content"></div></div></aside>
<script>${SCRIPT}</script></body></html>`;

// 2026-11-11 01:30 UTC = 10/11 a las 22:30 en Argentina. «Ahora» son las 02:00 UTC: pasaron 30 minutos.
const ticket = (id, createdAt, extra = {}) => ({
    id, titulo: `Ticket ${id}`, descripcion: '', tipo: 0, estado: 2, createdBy: 'ana', createdAt,
    resolucion: 'Listo', resueltoPor: 'beto', fechaResolucion: '2026-11-11T01:45:00.1234567', checklistItems: [], adjuntos: [], ...extra,
});
const TICKETS = [
    ticket(1, '2026-11-11T01:30:00.1234567'),
    ticket(2, '2026-11-11T01:30:00Z'),            // si la API informa la zona, se respeta
    ticket(3, '2026-11-10T22:30:00-03:00'),
    ticket(4, '2026-09-11T01:30:00'),             // más de 30 días: fecha corta
];

for (const timezoneId of ['America/Argentina/Buenos_Aires', 'UTC', 'Asia/Tokyo']) {
    test.describe(`con el navegador en ${timezoneId}`, () => {
        test.use({ timezoneId });

        test('la lista y el detalle muestran la hora comercial argentina', async ({ page }) => {
            await page.clock.setFixedTime(new Date('2026-11-11T02:00:30Z'));
            await page.route(`${ORIGIN}/**`, (route) => {
                const { pathname } = new URL(route.request().url());
                if (pathname === '/') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: PAGINA });
                if (pathname === '/api/tickets') return route.fulfill({ json: { items: TICKETS, hasNextPage: false } });
                return route.fulfill({ json: TICKETS.find((t) => pathname === `/api/tickets/${t.id}`) });
            });
            await page.goto(`${ORIGIN}/`);
            await page.evaluate(() => /** @type {any} */ (window).TicketPanel.open());

            const antiguedad = page.locator('[data-tp-ticket] p + span');
            await expect(antiguedad).toHaveText(['30m', '30m', '30m', /^10\/0?9$/]);

            for (const id of [1, 2, 3]) {
                await page.evaluate((n) => /** @type {any} */ (window).TicketPanel.open(n), id);
                const detalle = page.locator('#tp-detalle-content');
                await expect(detalle).toContainText(`Ticket ${id}`);
                await expect(detalle).toContainText(/Por: ana\s*10\/11\/26, 22:30/);
                await expect(detalle).toContainText('Por: beto · 10/11/26, 22:45');
            }
        });
    });
}
