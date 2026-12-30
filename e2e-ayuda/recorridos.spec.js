// @ts-check
/**
 * Recorre de punta a punta cada recorrido guiado del centro de ayuda, en una instancia con datos SINTÉTICOS (playwright.ayuda.config.js).
 * Encuentra los recorridos en las páginas de guía (los botones «Mostrame cómo hacerlo» y «Recorrer la pantalla»), los empieza, toca lo
 * que cada paso «Tocar» señala, sigue con «Siguiente» y termina con «Terminar». No escribe ni elige nada, y nunca toca un botón que
 * guarde, confirme o borre: si un paso «Tocar» señala uno, lo informa y no lo toca.
 *
 *   npm run ayuda:recorridos                       (todos, a 1366 y a 390)
 *   $env:RECORRIDOS = "clave-1,clave-2"            (solo esos)
 *   $env:RECORRIDOS_SIN_DATOS = "clave-3"          (pueden terminar en «No encuentro…»: la base no tiene los datos que necesitan)
 *   $env:RECORRIDOS_FILTRO = "clave-4?Buscar=V-12;clave-5?search=DEV-3"
 *                                                  (la pantalla de inicio se abre ya filtrada: el runner no escribe en el buscador)
 * En una lista que deja elegir la fila (las marcadas con data-erp-recorrido-opcion), toca la primera; si el recorrido termina en «No
 * encuentro…», lo vuelve a empezar con la siguiente, hasta 4. El informe dice qué fila sirvió («eleccion»).
 *
 * Informe por ancho en qa-evidence/ayuda/recorridos-<ancho>.json ($env:RECORRIDOS_INFORME = "a" lo deja en recorridos-<ancho>-a.json, para
 * correr varios procesos a la vez contra la misma instancia, cada uno con su parte de RECORRIDOS y con --no-deps).
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const RAIZ = path.resolve(__dirname, '..');
const lista = (v) => (v || '').split(',').map((s) => s.trim()).filter(Boolean);
const SOLO = lista(process.env.RECORRIDOS);
const SIN_DATOS = new Set(lista(process.env.RECORRIDOS_SIN_DATOS));
const FILTRO = new Map((process.env.RECORRIDOS_FILTRO || '').split(';').map((s) => s.trim()).filter((s) => s.includes('?'))
    .map((s) => [s.slice(0, s.indexOf('?')), s.slice(s.indexOf('?') + 1)]));
const MAX_PASOS = 20;
/** Filas que prueba, como mucho, en una lista que deja elegir: cada intento recorre todo de nuevo. */
const MAX_OPCIONES = 4;

/** Lo que un paso «Tocar» nunca puede señalar: el botón que guarda, confirma o borra lo termina el usuario. */
const PELIGROSO = /^(guardar|confirmar|registrar|eliminar|anular|dar de baja|borrar|aceptar|emitir|facturar|crear|cerrar caja|enviar|aplicar|desactivar|bloquear|resetear|cobrar|pagar)\b/i;

test('cada recorrido del centro de ayuda llega a su último paso', async ({ page, baseURL }, testInfo) => {
    const host = new URL(baseURL || 'http://127.0.0.1').hostname;
    test.skip(!/^(localhost|127\.0\.0\.1|[a-z0-9-]+\.localhost)$/.test(host), 'Solo contra una instancia local con datos sintéticos');

    const errores = [];
    page.on('pageerror', (e) => errores.push(String(e)));

    // 1. Los recorridos: los enlaces con ?recorrido= de cada página de guía.
    await page.goto('/Ayuda', { waitUntil: 'networkidle' });
    const recorridos = await page.evaluate(async () => {
        const guias = [...new Set([...document.querySelectorAll('a[href^="/Ayuda/Guia/"]')].map((a) => a.getAttribute('href')))];
        const encontrados = new Map();
        for (const guia of guias) {
            const html = await (await fetch(guia, { credentials: 'same-origin' })).text();
            const doc = new DOMParser().parseFromString(html, 'text/html');
            for (const a of doc.querySelectorAll('a[href*="recorrido="]')) {
                const url = a.getAttribute('href');
                const clave = new URL(url, location.origin).searchParams.get('recorrido');
                if (clave && !encontrados.has(clave)) encontrados.set(clave, { clave, url, guia });
            }
        }
        return [...encontrados.values()];
    });
    const elegidos = SOLO.length ? recorridos.filter((r) => SOLO.includes(r.clave)) : recorridos;
    if (SOLO.length) {
        const faltan = SOLO.filter((c) => !recorridos.some((r) => r.clave === c));
        expect.soft(faltan, 'recorridos pedidos que ninguna guía ofrece a este usuario').toEqual([]);
    }
    expect(elegidos.length, 'no se encontró ningún recorrido: ¿falta sesión o permiso?').toBeGreaterThan(0);
    test.setTimeout(elegidos.length * 90_000 + 60_000);

    const globo = page.locator('.driver-popover');
    const informe = [];

    for (const r of elegidos) {
        await test.step(r.clave, async () => {
            const filtro = FILTRO.get(r.clave);
            const url = filtro ? `${r.url}${r.url.includes('?') ? '&' : '?'}${filtro}` : r.url;
            /** Un intento del recorrido. opcion: la fila que elige en la primera lista que deja elegir (0 = la primera). */
            const recorrer = async (opcion) => {
                const resultado = { clave: r.clave, url, guia: r.guia, pasos: [], estado: 'completo', detalle: '' };
                await page.goto(url, { waitUntil: 'networkidle' });

                // El de tarea empieza con «Empezar»; el de pantalla, con «Siguiente» desde su presentación.
                const empezar = globo.getByRole('button', { name: /^(Empezar|Siguiente)$/ });
                try {
                    await empezar.waitFor({ state: 'visible', timeout: 8_000 });
                } catch {
                    resultado.estado = 'sin-intro';
                    resultado.detalle = ((await globo.innerText().catch(() => '')) || 'sin globo').replace(/\s+/g, ' ').slice(0, 200);
                    return resultado;
                }
                let previo = await globo.locator('.driver-popover-title').innerText();
                await empezar.click();

                for (let i = 0; i < MAX_PASOS; i++) {
                    try {
                        await page.waitForFunction((p) => {
                            const pop = document.querySelector('.driver-popover');
                            const t = pop && pop.querySelector('.driver-popover-title');
                            // El aviso «No encuentro…» lleva el título del recorrido, que puede ser el mismo de la presentación.
                            return !!t && pop.getBoundingClientRect().width > 0 && t.textContent.trim() !== ''
                                && (t.textContent !== p || /No encuentro/.test(pop.textContent));
                        }, previo, { timeout: 12_000 });
                        // Mientras el motor espera el elemento del paso, el globo está ocupado (aria-busy): llega el elemento o el aviso de que falta.
                        await page.waitForFunction(() => {
                            const pop = document.querySelector('.driver-popover');
                            return !!pop && pop.getAttribute('aria-busy') !== 'true' && !pop.classList.contains('driver-popover-waiting');
                        }, null, { timeout: 12_000 });
                    } catch {
                        resultado.estado = 'sin-globo';
                        resultado.detalle = `después de «${previo}» no apareció el paso siguiente`;
                        break;
                    }
                    await page.waitForTimeout(300);
                    const titulo = (await globo.locator('.driver-popover-title').innerText().catch(() => '')).trim();
                    // Un paso «Tocar» lleva su texto en la instrucción; la descripción queda oculta, con el texto de relleno de Driver.js. Se lee
                    // lo que se ve.
                    const visible = async (selector) => {
                        const el = globo.locator(selector).first();
                        return (await el.isVisible().catch(() => false)) ? (await el.innerText({ timeout: 1_000 }).catch(() => '')).trim() : '';
                    };
                    const texto = (await visible('.driver-popover-instruction-text')) || (await visible('.driver-popover-description'));
                    const progreso = (await globo.locator('.driver-popover-progress-text').innerText().catch(() => '')).trim();
                    previo = titulo;

                    if (/No encuentro/i.test(titulo) || /No encuentro/i.test(texto)) {
                        resultado.estado = 'falta-elemento';
                        resultado.detalle = `${titulo}: ${texto}`.replace(/\s+/g, ' ').slice(0, 220);
                        break;
                    }
                    const tapado = await page.evaluate(() => {
                        const pop = document.querySelector('.driver-popover');
                        const rect = pop.getBoundingClientRect();
                        const e = document.elementFromPoint(rect.left + rect.width / 2, rect.top + Math.min(20, rect.height / 2));
                        return !(e && e.closest('.driver-popover'));
                    });
                    resultado.pasos.push(`${titulo} (${progreso})${tapado ? ' TAPADO' : ''}`);
                    if (tapado) resultado.detalle ||= `«${titulo}» queda tapado`;

                    const siguiente = globo.getByRole('button', { name: /^(Siguiente|Terminar|Listo)$/ });
                    if (await siguiente.count()) {
                        // «Si está cerrado, tocalo»: un bloque plegable señalado se abre, como haría la persona.
                        const plegado = page.locator('.driver-active-element:not(#driver-dummy-element)').first();
                        if (await plegado.evaluate((e) => e.matches('summary') && !e.parentElement.open).catch(() => false)) {
                            await plegado.click({ timeout: 5_000 }).catch(() => {});
                        }
                        const rotulo = (await siguiente.first().innerText()).trim();
                        // Un «Siguiente» apagado no corta toda la prueba: termina este recorrido con el motivo.
                        try {
                            await siguiente.first().click({ timeout: 8_000 });
                        } catch {
                            resultado.estado = 'sin-siguiente';
                            resultado.detalle = `«${titulo}»: «${rotulo}» no se pudo tocar`;
                            break;
                        }
                        if (/Terminar|Listo/.test(rotulo)) break;
                        continue;
                    }

                    // Paso «Tocar»: lo señalado, o el botón o enlace que el texto nombra («Tocá «X»») dentro de lo señalado.
                    const activo = page.locator('.driver-active-element:not(#driver-dummy-element)').first();
                    if (!(await activo.count())) {
                        resultado.estado = 'sin-elemento';
                        resultado.detalle = `«${titulo}» pide tocar algo que no está señalado`;
                        break;
                    }
                    // Una lista que deja elegir la fila: en la primera, la fila de este intento; en las siguientes, la primera.
                    const opciones = activo.locator('[data-erp-recorrido-opcion]');
                    const cuantas = await opciones.count();
                    let base = activo;
                    if (cuantas > 1) {
                        const k = resultado.opciones === undefined ? Math.min(opcion, cuantas - 1) : 0;
                        if (resultado.opciones === undefined) Object.assign(resultado, { opciones: cuantas, eleccion: `fila ${k + 1} de ${cuantas}` });
                        base = opciones.nth(k);
                    }
                    // «Tocá «X»» o «Tocá, en la lista, …, como «X»»: lo nombrado dentro de la misma oración.
                    const nombre = (texto.match(/Tocá[^«.]*«([^»]+)»/) || [])[1];
                    const dentro = nombre ? base.locator('a, button, summary, [role="tab"]').filter({ hasText: nombre }).first() : null;
                    const objetivo = dentro && (await dentro.count()) ? dentro : base;
                    const rotulo = ((await objetivo.innerText().catch(() => '')) || (await objetivo.getAttribute('aria-label')) || '').replace(/\s+/g, ' ').trim();
                    const esEnvio = await objetivo.evaluate((e) => e.matches('button[type="submit"], input[type="submit"], button:not([type])') && !!e.closest('form'));
                    if (PELIGROSO.test(rotulo.replace(/^[a-z_]+\s+/, '')) && esEnvio) {
                        resultado.estado = 'tocar-peligroso';
                        resultado.detalle = `«${titulo}» pide tocar «${rotulo}», que envía un formulario`;
                        break;
                    }
                    // Si no se ve o algo lo tapa (el globo, en una pantalla angosta), queda registrado y la corrida sigue con los demás.
                    if (!(await objetivo.isVisible().catch(() => false))) {
                        resultado.estado = 'oculto';
                        resultado.detalle = `«${titulo}»: «${rotulo}» no se ve`;
                        break;
                    }
                    // Una lista resaltada puede ser más alta que la pantalla y el globo queda sobre algunas filas: como haría la persona, la fila se
                    // sube hasta la parte de arriba antes de tocarla.
                    if (cuantas > 1) {
                        await base.evaluate((e) => { e.scrollIntoView({ block: 'start' }); window.scrollBy(0, -Math.round(window.innerHeight * 0.25)); }).catch(() => {});
                        await page.waitForTimeout(300);
                    }
                    // El motivo de Playwright (qué intercepta el toque, o que nunca quedó quieto) va al informe: sin él, «tapado» no se puede diagnosticar.
                    let motivo = '';
                    const tocado = await objetivo.click({ timeout: 5000 }).then(() => true, (e) => {
                        motivo = (String(e.message).split('\n').find((l) => /intercepts pointer events|not stable|not visible|detached/.test(l)) || '').trim();
                        return false;
                    });
                    if (!tocado) {
                        resultado.estado = 'tapado';
                        resultado.detalle = `«${titulo}»: «${rotulo}» no se pudo tocar (algo lo tapa)${motivo ? ': ' + motivo.slice(0, 160) : ''}`;
                        break;
                    }
                    await page.waitForLoadState('networkidle').catch(() => {});
                }

                if (resultado.estado === 'completo' && resultado.pasos.some((p) => p.endsWith('TAPADO'))) resultado.estado = 'tapado';
                return resultado;
            };
            // En una lista que deja elegir la fila, prueba la primera; si el recorrido termina en «No encuentro…», vuelve a empezar con la
            // siguiente, como le dice el aviso a la persona («volvé atrás y probá con otra»).
            let resultado = await recorrer(0);
            for (let opcion = 1; resultado.estado === 'falta-elemento' && opcion < Math.min(resultado.opciones || 0, MAX_OPCIONES); opcion++) {
                await page.evaluate(() => sessionStorage.clear());
                resultado = await recorrer(opcion);
            }
            informe.push(resultado);
            const aceptados = SIN_DATOS.has(r.clave) ? ['completo', 'falta-elemento'] : ['completo'];
            expect.soft(aceptados, `${r.clave}: ${resultado.estado} ${resultado.detalle}`).toContain(resultado.estado);
            // Sin restos: el siguiente recorrido empieza de cero (el paso guardado y lo que la pantalla guarda en la pestaña, como los clientes
            // marcados).
            await page.evaluate(() => sessionStorage.clear());
        });
    }

    // RECORRIDOS_INFORME separa el informe de cada proceso cuando se corren varios a la vez.
    const sufijo = process.env.RECORRIDOS_INFORME ? `-${process.env.RECORRIDOS_INFORME.replace(/[^a-z0-9-]/gi, '')}` : '';
    const salida = path.join(RAIZ, 'qa-evidence', 'ayuda', `recorridos-${page.viewportSize()?.width}${sufijo}.json`);
    fs.mkdirSync(path.dirname(salida), { recursive: true });
    fs.writeFileSync(salida, JSON.stringify(informe, null, 2) + '\n');
    const malos = informe.filter((x) => x.estado !== 'completo');
    testInfo.annotations.push({ type: 'resumen', description: `${informe.length - malos.length} de ${informe.length} completos; informe en ${salida}` });
    console.log(`\n${informe.length - malos.length} de ${informe.length} recorridos completos (${page.viewportSize()?.width} px)`);
    for (const m of malos) console.log(`  ${m.estado.padEnd(16)} ${m.clave}: ${m.detalle}`);
    expect.soft(errores, 'errores de JavaScript durante los recorridos').toEqual([]);
});
