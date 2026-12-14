// @ts-check
/**
 * Contratos de crédito: interacciones de Plantillas de contrato y del panel "Generar contrato".
 * Sin app ni base: carga el JS real sobre una página mínima con los mismos ids y data-*; el servidor se
 * simula con page.route. No reemplaza el QA visual de las vistas.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const JS_DIR = process.env.JS_DIR || path.join(__dirname, '..', 'wwwroot/js');
const leer = (ruta) => fs.readFileSync(path.join(__dirname, '..', ruta), 'utf8').replace(/\r\n/g, '\n');
const CSS = () => ['wwwroot/css/palette.css', 'wwwroot/css/plantillas-contrato.css'].map(leer).join('\n');
/** Tramo real de una vista, de `desde` (incluido) a `hasta` (excluido), sin los comentarios de Razor. */
function tramo(ruta, desde, hasta) {
    const vista = leer(ruta).replace(/@\*[\s\S]*?\*@/g, '');
    const i = vista.indexOf(desde);
    const f = vista.indexOf(hasta, i);
    if (i < 0 || f < 0) throw new Error(`${ruta}: no se encontró «${i < 0 ? desde : hasta}»`);
    return vista.slice(i, f);
}
const ORIGEN = 'http://contratos.test';

async function montar(page, cuerpo, script) {
    await page.route(`${ORIGEN}/**`, (r) => r.fulfill({
        contentType: 'text/html; charset=utf-8',
        body: `<!doctype html><html lang="es"><head><style>.hidden{display:none}</style></head><body>${cuerpo}</body></html>`,
    }));
    await page.goto(`${ORIGEN}/pantalla`);
    await page.addScriptTag({ path: path.join(JS_DIR, script) });
}

test.describe('Estilos de contratos (marcado y CSS reales)', () => {
    const INDICE = 'Views/PlantillaContratoCredito/Index.cshtml';
    const conEstilos = (cuerpo) => `<style>${CSS()}</style><div class="pl-module">${cuerpo}</div>`;

    test('los controles nativos siguen el tema oscuro: calendario y foco de su botón visibles', async ({ page }) => {
        await page.setContent(conEstilos(tramo('Views/PlantillaContratoCredito/CreateEdit.cshtml', '<input asp-for="VigenteDesde"', '\n')));
        expect(await page.locator('input[type=date]').evaluate((e) => getComputedStyle(e).colorScheme)).toBe('dark');
    });

    test('«Datos de ejemplo» deja 24 px libres para tocarlo junto a las pestañas', async ({ page }) => {
        await page.setViewportSize({ width: 320, height: 640 });
        await page.setContent(conEstilos('<style>.size-3\\.5{width:14px;height:14px}*{box-sizing:border-box}input{margin:0}.pl-prev-fill{display:inline-flex}</style>'
            + tramo('Views/PlantillaContratoCredito/CreateEdit.cshtml', '<div class="pl-paper-tabs">', '<div class="pl-paper-scroll"')));
        // WCAG 2.5.8: un círculo de 24 px centrado en la casilla no toca el control vecino.
        const libre = await page.evaluate(() => {
            const casilla = document.getElementById('pl-prev-fill').getBoundingClientRect();
            const vecino = document.querySelector('[data-ptab="pagare"]').getBoundingClientRect();
            return casilla.left + casilla.width / 2 - vecino.right;
        });
        expect(libre).toBeGreaterThanOrEqual(12);
    });

    test('estado vacío: el «+» del botón tiene el color y el tamaño del botón, no los del dibujo', async ({ page }) => {
        const vacio = tramo(INDICE, '<div class="pl-empty">', '\n            </div>\n').replace(/@if \(puedeEditar\)\s*\{|^\s*\}\s*$/gm, '');
        await page.setContent(conEstilos(`<style>.btn-erp-primary{color:rgb(1, 2, 3)}.text-sm{font-size:14px}</style>${vacio}`));
        const icono = page.locator('.btn-erp-primary .material-symbols-outlined');
        await expect(icono).toHaveCSS('color', 'rgb(1, 2, 3)');
        await expect(icono).toHaveCSS('font-size', '14px');
        await expect(page.locator('.pl-empty > .material-symbols-outlined')).toHaveCSS('font-size', '48px');
    });

    test('quien solo consulta no recibe la orden de crear o activar una plantilla', () => {
        // Sin los tramos que dependen de puedeEditar, no tiene que quedar ningún imperativo.
        const paraTodos = leer(INDICE).replace(/@\(puedeEditar \? "[^"]*" : "([^"]*)"\)/g, '$1');
        expect(paraTodos).not.toMatch(/Creá |Activá |Aplicá /);
        expect(paraTodos.match(/quien tenga permiso para modificar la configuración/g)).toHaveLength(3);
    });

    test('la zona que se desplaza en «Generar contrato» se alcanza y se ve con el teclado', async ({ page }) => {
        const abre = tramo('Views/ContratoVentaCredito/Preparar.cshtml', '<div class="ct-scroll', '\n');
        await page.setContent(`<style>${CSS()}.ct-scroll{height:200px;overflow-y:auto}</style>
            <dialog class="ct-dialog"><p id="contrato-dialog-titulos">Generar contrato</p><button type="button">Cerrar</button>${abre}<p style="height:900px">texto</p></div></dialog>`);
        await page.evaluate(() => document.querySelector('dialog').showModal());
        const zona = page.getByRole('region', { name: 'Generar contrato' });
        await expect(zona).toHaveAttribute('tabindex', '0'); // Chromium y Firefox enfocan solos una zona con scroll; Safari no.
        await page.keyboard.press('Tab');
        await expect(zona).toBeFocused();
        await expect(zona).toHaveCSS('outline-style', 'solid');
        await page.keyboard.press('End');
        await expect.poll(() => zona.evaluate((e) => e.scrollTop)).toBeGreaterThan(0);
    });
});

test.describe('Configuración de contrato: guardado rechazado por el servidor', () => {
    const VISTA = 'Views/ConfiguracionContratoCredito/Index_tw.cshtml';
    const AVISO = tramo(VISTA, '<div class="alert-erp alert-erp-error"', '<span');
    const pagina = (invalido) => `<style>${CSS()}</style><div class="pl-module"><div style="height:1500px">encabezado</div><form>${AVISO}Revisá los datos</div>
        <input id="Nombre"><div style="height:1500px"></div><input id="VigenteHasta" class="${invalido ? 'input-validation-error' : ''}"><span class="pl-val" id="VigenteHasta-error" style="display:block">La fecha</span><div style="height:1500px"></div><input id="TextoPagare" class="${invalido ? 'input-validation-error' : ''}"></form></div>`;

    test('el foco va al primer campo con error y queda a la vista', async ({ page }) => {
        await montar(page, pagina(true), 'plantillas-contrato.js');
        await expect(page.locator('#VigenteHasta')).toBeFocused();
        await expect(page.locator('#VigenteHasta')).toBeInViewport({ ratio: 1 });
        await expect(page.locator('#VigenteHasta-error')).toBeInViewport({ ratio: 1 });
    });

    test('si el error es general, el foco va al aviso', async ({ page }) => {
        await montar(page, pagina(false), 'plantillas-contrato.js');
        await expect(page.getByRole('alert')).toBeFocused();
        await expect(page.getByRole('alert')).toBeInViewport();
    });

    test('la vista carga ese script y no muestra la fecha de alta que el envío no trae', () => {
        const vista = leer(VISTA);
        expect(vista).toContain('src="~/js/plantillas-contrato.js"');
        expect(vista).toMatch(/Model\.CreatedAt == default \? "Cambios sin guardar" : \$"Creada \{Model\.CreatedAt/);
    });
});

test.describe('Plantillas de contrato', () => {
    const PLANTILLA = `<div class="pl-module"><form id="pl-form" method="post" action="${ORIGEN}/guardar"><div id="pl-form-left">
        <button type="button" class="pl-tab" data-tab="general" id="pl-tab-general">General</button>
        <button type="button" class="pl-tab" data-tab="contrato" id="pl-tab-contrato">Contrato</button>
        <section class="pl-section" data-tab="general" id="pl-panel-general">general</section>
        <section class="pl-section" data-tab="contrato" id="pl-panel-contrato">
          <textarea id="TextoContrato" data-editor="TextoContrato"></textarea></section>
        <button type="submit">Guardar</button></div>
        <input type="search" id="pl-var-search"><span id="pl-var-count">1</span><p id="pl-var-empty" hidden>sin coincidencias</p>
        <div class="pl-var-group"><button type="button" class="pl-var-item" data-token="{{COMPRADOR_DNI}}" data-search="COMPRADOR_DNI">DNI</button></div>
      </form></div>
      <style>.pl-has-tabs .pl-section{display:none}.pl-has-tabs .pl-section.is-active{display:block}</style>`;

    test('Enter en el buscador no guarda la plantilla y avisa cuando no hay coincidencias', async ({ page }) => {
        await montar(page, PLANTILLA, 'plantillas-contrato.js');
        let envios = 0;
        page.on('request', (r) => { if (r.method() === 'POST') envios++; });
        await page.fill('#pl-var-search', 'zzz');
        await page.press('#pl-var-search', 'Enter');
        await expect(page.locator('#pl-var-empty')).toBeVisible();
        await page.waitForTimeout(200);
        expect(envios).toBe(0);
        await page.fill('#pl-var-search', 'dni');
        await expect(page.locator('#pl-var-empty')).toBeHidden();
    });

    test('insertar desde la paleta abre el editor donde quedó la variable', async ({ page }) => {
        await montar(page, PLANTILLA, 'plantillas-contrato.js');
        await expect(page.locator('#pl-panel-general')).toHaveAttribute('role', 'tabpanel');
        await page.click('.pl-var-item');
        await expect(page.locator('#pl-panel-contrato')).toBeVisible();
        await expect(page.locator('#TextoContrato')).toBeFocused();
        await expect(page.locator('#TextoContrato')).toHaveValue('{{COMPRADOR_DNI}}');
    });
});

test.describe('Generar contrato', () => {
    const PANEL = `<button id="fondo">fondo</button>
      <dialog open data-contrato-panel aria-label="Generar contrato">
        <a href="${ORIGEN}/venta" data-contrato-cerrar>Cerrar panel</a>
        <div id="contrato-feedback" class="hidden" role="alert" tabindex="-1"></div>
        <p role="status" data-contrato-anuncio></p>
        <a href="#" class="hidden" data-contrato-ver-link>Ver contrato</a>
        <form method="post" action="${ORIGEN}/generar" data-contrato-generar-form>
          <button type="submit" data-contrato-generar-btn>Generar</button></form>
      </dialog>`;

    test('se abre modal y Escape hace lo mismo que la X', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        expect(await page.locator('dialog').evaluate((d) => d.matches(':modal'))).toBe(true);
        await page.keyboard.press('Escape');
        await expect(page).toHaveURL(`${ORIGEN}/venta`);
    });

    test('mientras genera, Escape no abandona la pantalla; al terminar enfoca "Ver contrato"', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        let responder;
        const espera = new Promise((r) => { responder = r; });
        await page.route(`${ORIGEN}/generar`, async (r) => {
            await espera;
            await r.fulfill({ contentType: 'application/json', body: '{"success":true}' });
        });
        await page.evaluate(() => {
            window.open = () => null;
            document.querySelector('[data-contrato-ver-link]').classList.remove('hidden');
        });
        await page.click('[data-contrato-generar-btn]');
        await page.keyboard.press('Escape');
        await page.keyboard.press('Escape');
        await page.waitForTimeout(200);
        await expect(page).toHaveURL(`${ORIGEN}/pantalla`);
        await expect(page.locator('dialog')).toBeVisible();
        responder();
        await expect(page.locator('[data-contrato-ver-link]')).toBeFocused();
        await expect(page.locator('[data-contrato-anuncio]')).toHaveText('Contrato generado');
    });

    test('un 403 sin cuerpo se informa como falta de permiso, no como problema de conexión', async ({ page }) => {
        await montar(page, PANEL, 'contrato-venta-credito-preparar.js');
        await page.route(`${ORIGEN}/generar`, (r) => r.fulfill({ status: 403, body: '' }));
        await page.click('[data-contrato-generar-btn]');
        await expect(page.locator('#contrato-feedback')).toHaveText('No tenés permiso para generar el contrato.');
        await expect(page.locator('#contrato-feedback')).toBeFocused();
        await expect(page.locator('[data-contrato-generar-btn]')).toBeEnabled();
    });
});

test('las marcas de auditoría se muestran en hora comercial, no en UTC', () => {
    // CreatedAt y UpdatedAt se guardan en UTC: sin convertir, la edición figuraba 3 horas adelantada y de noche con otro día.
    for (const vista of ['ConfiguracionContratoCredito/Index_tw', 'PlantillaContratoCredito/Index']) {
        const usos = leer(`Views/${vista}.cshtml`).match(/\b(?:CreatedAt|UpdatedAt\.Value)\S*dd\/MM/g);
        expect(usos.length, vista).toBeGreaterThan(0);
        for (const uso of usos) expect(uso, vista).toContain('.AHoraComercial()');
    }
});

test('configuración de contrato: el aviso de guardado va antes del resumen, a la vista en un teléfono', () => {
    // Es un toast que se desvanece a los 5 s: debajo del resumen, a 320 px, el guardado no daba ninguna señal.
    const vista = leer('Views/ConfiguracionContratoCredito/Index_tw.cshtml');
    expect(vista.match(/toast-msg/g)).toHaveLength(1);
    expect(vista.indexOf('toast-msg')).toBeLessThan(vista.indexOf('<dl '));
});

for (const [pantalla, idForm] of [['plantilla', 'pl-form'], ['configuración de contrato', 'cc-form']]) {
    test(`${pantalla}: si el navegador rechaza el envío, el encabezado fijo no tapa el campo con error`, async ({ page }) => {
        await page.setViewportSize({ width: 390, height: 640 });
        await montar(page, `<header style="position:sticky;top:0;height:64px;background:#000">encabezado</header><div class="pl-module"><div style="height:300px">título</div>
            <form id="${idForm}"><div id="pl-form-left"><section class="pl-section" data-tab="general"><input id="Nombre" style="height:40px"><p id="motivo">El nombre es requerido</p></section></div>
            <div style="height:500px">otros campos</div><button type="submit">Guardar</button><div style="height:600px">vista previa</div></form></div>`, 'plantillas-contrato.js');
        // Lo que hace jquery-validate al rechazar: marca el campo, corta el envío y lo enfoca.
        await page.evaluate((id) => document.getElementById(id).addEventListener('submit', (e) => {
            e.preventDefault(); const n = document.getElementById('Nombre'); n.classList.add('input-validation-error'); n.focus();
        }), idForm);
        // El campo queda a medias debajo del encabezado, como al tocar «Guardar» al pie del formulario.
        await page.evaluate(() => scrollTo(0, document.getElementById('Nombre').getBoundingClientRect().top - 40));
        await page.evaluate((id) => document.getElementById(id).requestSubmit(), idForm);

        await expect(page.locator('#Nombre')).toBeFocused();
        await expect.poll(() => page.locator('#Nombre').evaluate((e) => e.getBoundingClientRect().top)).toBeGreaterThanOrEqual(64);
        await expect(page.locator('#motivo')).toBeInViewport({ ratio: 1 });
    });
}

test('al volver con el teclado, un control que apenas asoma se desplaza hasta quedar a la vista', async ({ page }) => {
    await page.setViewportSize({ width: 768, height: 640 });
    await page.setContent(`<style>${CSS()} body{margin:0} main{height:500px;margin-top:64px;overflow-y:auto}</style>
        <main><div class="pl-module"><div style="height:100px">ruta</div><button id="ruta" style="display:block;height:18px;padding:0">Crédito personal</button><div style="height:200px">título</div><button id="b">Todas las plantillas</button><div style="height:900px">formulario</div></div></main>`);
    const main = page.locator('main'); const ruta = page.locator('#ruta');
    // Del control anterior solo asoman 3 px por debajo del encabezado, como al recorrer la pantalla hacia atrás.
    await page.evaluate(() => { document.getElementById('b').focus(); document.querySelector('main').scrollTop = 115; });
    await page.keyboard.press('Shift+Tab');
    await expect(ruta).toBeFocused();
    const aire = async () => (await ruta.boundingBox()).y - (await main.boundingBox()).y;
    await expect.poll(aire).toBeGreaterThanOrEqual(16);
});
