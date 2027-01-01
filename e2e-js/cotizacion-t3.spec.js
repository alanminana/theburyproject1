// @ts-check
/**
 * Cotización · Detalles — contratos de interacción del diálogo de conversión y de la cancelación.
 *
 * Sin app ni base: markup real de Detalles_tw.cshtml (los dos <dialog>) más el JS real, en una
 * página sintética con CSP estricta; las respuestas y los envíos se controlan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js cotizacion-t3
 * Otros motores:  agregar --browser=firefox  o  --browser=webkit
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');
const { proxy } = require('../playwright.sin-internet.js');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8').replace(/\r\n/g, '\n');

const VISTA = leer('Views/Cotizacion/Detalles_tw.cshtml');
const DIALOGO = /<dialog id="cotizacion-conversion-modal"[\s\S]*?<\/dialog>/.exec(VISTA)?.[0] ?? '';
const CANCELACION = (/<dialog id="cotizacion-cancelar-panel"[\s\S]*?<\/dialog>/.exec(VISTA)?.[0] ?? '')
    .replace('@Html.AntiForgeryToken()', '').replace(/data-cancelar-url="@Url[^>]*>/, 'data-cancelar-url="/api/cancelar">');

const PREVIEW = {
    convertible: true, errores: [], advertencias: [], clienteFaltante: false, totalCotizado: 1500.5, totalACobrar: 1500.5,
    detalles: [{ nombreProducto: 'Producto A', cantidad: 1, precioCambio: false, productoActivo: true, precioCotizado: 1500.5, precioActual: 1500.5, diferenciaUnitaria: 0, diferenciaTotal: 0 }],
};
/** Dos productos y cambió el precio de uno: el servidor lo advierte y exige confirmarlo. */
const PRECIO_CAMBIADO = {
    ...PREVIEW, totalCotizado: 5000, totalACobrar: 5500, advertencias: ['Uno o más precios cambiaron.'],
    detalles: [
        { nombreProducto: 'Producto A', cantidad: 2, precioCambio: true, precioCotizado: 1500, precioActual: 1600, diferenciaUnitaria: 100, diferenciaTotal: 200 },
        { nombreProducto: 'Producto B', cantidad: 1, precioCambio: false, precioCotizado: 2000, precioActual: 2000, diferenciaUnitaria: 0, diferenciaTotal: 0 },
    ],
};

/** Puerta para retener una respuesta hasta que el test la libere. */
function puerta() {
    let abrir;
    const esperar = new Promise((resolve) => { abrir = resolve; });
    return { esperar, abrir };
}

async function montar(page, opciones = {}) {
    const envios = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errores.push(m.text()); });

    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title><link rel="icon" href="data:,">
<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/cotizacion-pantallas.css"></head><body>
<section data-cotizacion-conversion data-preview-url="/api/preview" data-convertir-url="/api/convertir" data-clientes-url="/api/clientes">
  <button id="cotizacion-btn-convertir" type="button">Pasar a venta</button>
</section>
<button type="button" popovertarget="cotizacion-mas">Más acciones</button>
<div id="cotizacion-mas" popover="auto"><button type="button" data-dialogo-abrir="cotizacion-cancelar-panel">Cancelar cotización</button></div>
${CANCELACION}${DIALOGO}
<script src="/js/shared-ui.js"></script><script src="/js/configurar-faltante.js"></script>
<script src="/js/cotizacion-conversion.js"></script><script src="/js/cotizacion-cancelar.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        if (url.pathname === '/api/clientes') return route.fulfill({ json: [{ id: 7, display: 'Gómez, María' }] });
        envios.push(url.pathname);
        const responder = opciones[url.pathname];
        if (responder) return route.fulfill(await responder(envios.filter((x) => x === url.pathname).length, route.request().postDataJSON()));
        return route.fulfill({ json: PREVIEW });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores, contar: (ruta) => envios.filter((x) => x === ruta).length };
}

const dialogo = (page) => page.locator('#cotizacion-conversion-modal');
const abrir = (page) => page.locator('#cotizacion-btn-convertir');
const confirmar = (page) => page.locator('#cotizacion-btn-confirmar-conversion');
const contenido = (page) => page.locator('#cotizacion-conversion-contenido');

test('el markup real se extrae completo de la vista', () => {
    expect(DIALOGO).toContain('cotizacion-btn-confirmar-conversion');
    expect(CANCELACION).toContain('cotizacion-cancelar-form');
    expect(DIALOGO + CANCELACION).not.toContain('@');
});

test('diálogo modal: foco dentro, Esc cierra y devuelve el foco al disparador', async ({ page }) => {
    const { errores } = await montar(page);
    await expect(dialogo(page)).toBeHidden();
    await abrir(page).focus();
    await page.keyboard.press('Enter');
    await expect(contenido(page)).toBeVisible();
    expect(await dialogo(page).evaluate((d) => d.matches(':modal') && d.contains(document.activeElement))).toBe(true);
    // Nada cambió: no se pide elegir precios ni confirmar nada.
    await expect(page.locator('#cotizacion-sin-cambios')).toBeVisible();
    await expect(page.locator('#cotizacion-precio-politica')).toBeHidden();
    await expect(page.locator('#cotizacion-check-advertencias')).toBeHidden();
    await expect(confirmar(page)).toBeEnabled();
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await expect(abrir(page)).toBeFocused();
    expect(errores).toEqual([]);
});

test('conversión lenta: un solo POST y no se puede cerrar ni reenviar mientras está en vuelo', async ({ page }) => {
    const respuesta = puerta();
    const { contar, errores } = await montar(page, {
        '/api/convertir': async () => { await respuesta.esperar; return { status: 400, json: { errores: ['Sin stock'] } }; },
    });
    await abrir(page).click();
    await confirmar(page).dblclick();
    await expect(page.locator('#cotizacion-modal-cancelar')).toBeDisabled();
    await page.keyboard.press('Escape');
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeVisible();
    respuesta.abrir();
    await expect(page.locator('#cotizacion-conversion-errores')).toContainText('Sin stock');
    await expect(confirmar(page)).toBeEnabled();
    await expect(page.locator('#cotizacion-modal-cancelar')).toBeEnabled();
    expect(contar('/api/convertir')).toBe(1);
    expect(errores).toEqual([]);
});

test('cerrar durante el cálculo: la respuesta vieja no rellena el diálogo reabierto', async ({ page }) => {
    const primera = puerta();
    const segunda = puerta();
    const { contar } = await montar(page, {
        '/api/preview': async (n) => {
            await (n === 1 ? primera : segunda).esperar;
            return { json: { ...PREVIEW, totalACobrar: n === 1 ? 111 : 222 } };
        },
    });
    await abrir(page).click();
    await page.keyboard.press('Escape');
    await abrir(page).click();
    primera.abrir();
    await page.waitForTimeout(150);
    await expect(contenido(page)).toBeHidden();
    segunda.abrir();
    await expect(page.locator('#cotizacion-total-cotizado')).toContainText('222');
    expect(contar('/api/preview')).toBe(2);
});

test('precio cambiado: muestra solo lo que cambió, pide revisarlo y envía la decisión', async ({ page }) => {
    const pedidos = [];
    await montar(page, {
        '/api/preview': async () => ({ json: PRECIO_CAMBIADO }),
        '/api/convertir': async (_, cuerpo) => { pedidos.push(cuerpo); return { status: 400, json: { errores: ['Sin stock'] } }; },
    });
    await abrir(page).click();
    await expect(page.locator('#cotizacion-total-cotizado')).toHaveText(/5\.500,00/); // el total a cobrar, con el envío
    const filas = page.locator('#cotizacion-detalles-preview-panel tbody tr');
    await expect(filas).toHaveCount(1);
    await expect(filas).toContainText('Producto A');
    await expect(filas).toContainText('200,00');
    await expect(page.locator('#cotizacion-precio-cotizado')).toBeChecked();
    await expect(confirmar(page)).toBeDisabled();
    await expect(page.locator('#cotizacion-conversion-falta')).toHaveText('Falta marcar que lo revisaste.');
    await page.locator('#cotizacion-precio-actual').check();
    await page.locator('#cotizacion-check-advertencias').check();
    await confirmar(page).click();
    await expect(page.locator('#cotizacion-conversion-errores')).toBeFocused();
    expect(pedidos).toEqual([{ usarPrecioCotizado: false, referenciaVista: '', confirmarAdvertencias: true, clienteIdOverride: null, observacionesAdicionales: null, cotizacionPactoMostradaId: null }]);
});

test('cotización en dólares: el total manda en dólares y el dólar nuevo se reconfirma', async ({ page }) => {
    const pedidos = [];
    await montar(page, {
        '/api/preview': async () => ({
            json: {
                ...PRECIO_CAMBIADO, monedaComercial: 1, totalPactadoUsd: 3.8, cotizacionPresupuesto: 1450, referenciaMonetaria: 'ref-9',
                detalles: [{ ...PRECIO_CAMBIADO.detalles[0], precioCotizadoUsd: 1.03, precioActualUsd: 1.1, diferenciaUnitariaUsd: 0.07, diferenciaTotalUsd: 0.14, requiereUnidadFisica: true }],
            },
        }),
        '/api/convertir': async (_, cuerpo) => { pedidos.push(cuerpo); return { status: 400, json: { errores: ['El dólar cambió: ahora son $ 5.700,00.'], cotizacionDolarCambio: true, cotizacionVigenteId: 12 } }; },
    });
    await abrir(page).click();
    await expect(page.locator('#cotizacion-total-cotizado')).toHaveText(/^US\$\s3,80$/);
    await expect(page.locator('#cotizacion-total-cotizado-pesos')).toContainText('1.450,00');
    await expect(page.locator('#cotizacion-detalles-preview-panel')).toContainText(/US\$\s1,10/);
    await expect(page.locator('#cotizacion-detalles-preview-panel')).toContainText('elegir la unidad de: Producto A');
    await page.locator('#cotizacion-check-advertencias').check();
    await confirmar(page).click();
    await expect(page.locator('#cotizacion-conversion-errores')).toContainText('volvé a tocar «Pasar a venta»');
    await confirmar(page).click();
    await expect.poll(() => pedidos.length).toBe(2);
    expect(pedidos.map((p) => p.cotizacionPactoMostradaId)).toEqual([null, 12]);
    expect(pedidos[0].referenciaVista).toBe('ref-9');
});

test('no convertible: se explica el motivo y no se pide ninguna decisión', async ({ page }) => {
    await montar(page, { '/api/preview': async () => ({ json: { ...PRECIO_CAMBIADO, convertible: false, errores: ['El producto «Mesa» ya no está activo.'] } }) });
    await abrir(page).click();
    await expect(page.locator('#cotizacion-conversion-errores')).toContainText('ya no está activo');
    await expect(contenido(page)).toBeHidden();
    await expect(confirmar(page)).toBeDisabled();
});

// B-9: sin cotización del dólar vigente el servidor manda `configurar` (solo a quien puede cargarlo): el enlace va debajo del motivo, en el
// mismo aviso, y vuelve a esta pantalla. Sin `configurar` el aviso queda como siempre.
test('presupuesto en dólares sin dólar de hoy: «Configurar el dólar de hoy» junto al motivo, en la vista previa y al convertir', async ({ page }) => {
    const MOTIVO = 'No hay una cotización del dólar vigente: el presupuesto en dólares no se puede convertir. Actualizá la cotización y volvé a intentar.';
    const configurar = { texto: 'Configurar el dólar de hoy', url: '/ConfiguracionMoneda?tab=hoy' };
    let conEnlace = true;
    const h = await montar(page, {
        '/api/preview': async (n) => ({
            json: n === 1
                ? { ...PREVIEW, convertible: false, errores: [MOTIVO], configurar }
                : { ...PREVIEW, configurar: null },
        }),
        '/api/convertir': async () => ({ status: 400, json: { errores: [MOTIVO], configurar: conEnlace ? configurar : null } }),
    });
    const aviso = page.locator('#cotizacion-conversion-errores');
    const enlace = aviso.getByRole('link', { name: 'Configurar el dólar de hoy' });

    await abrir(page).click();
    await expect(aviso).toContainText(MOTIVO);
    await expect(enlace).toHaveAttribute('href', '/ConfiguracionMoneda?tab=hoy&returnUrl=%2F');
    await expect(confirmar(page)).toBeDisabled();

    // Al cerrar y volver a abrir (ya con dólar) no queda el enlace viejo.
    await page.keyboard.press('Escape');
    await abrir(page).click();
    await expect(contenido(page)).toBeVisible();
    await expect(aviso).toBeHidden();
    await expect(aviso.locator('a')).toHaveCount(0);

    // El dólar se venció entre la vista previa y la conversión.
    await confirmar(page).click();
    await expect(aviso).toContainText(MOTIVO);
    await expect(enlace).toHaveCount(1);
    conEnlace = false;
    await confirmar(page).click();
    await expect.poll(() => h.contar('/api/convertir')).toBe(2);
    // locator('a') cuenta también lo oculto: pasa recién cuando la segunda respuesta sacó el enlace de la primera.
    await expect(aviso.locator('a')).toHaveCount(0);
    await expect(aviso).toBeVisible();
    await expect(aviso).toContainText(MOTIVO);
    expect(h.errores).toEqual([]);
});

test('cliente faltante: opciones por teclado y Esc cierra solo la lista', async ({ page }) => {
    await montar(page, { '/api/preview': async () => ({ json: { ...PREVIEW, clienteFaltante: true } }) });
    await abrir(page).click();
    await expect(confirmar(page)).toBeDisabled();
    const buscar = page.locator('#cotizacion-override-cliente-buscar');
    const opcion = page.locator('#cotizacion-override-clientes-dropdown button');
    await buscar.fill('gom');
    await expect(opcion).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(opcion).toBeHidden();
    await expect(dialogo(page)).toBeVisible();
    await buscar.fill('gome');
    await expect(opcion).toBeVisible();
    await opcion.focus();
    await page.keyboard.press('Enter');
    await expect(confirmar(page)).toBeEnabled();
});

test('falla del preview: se informa y queda la salida por Volver, sin poder confirmar', async ({ page }) => {
    await montar(page, { '/api/preview': async () => ({ status: 500, json: {} }) });
    await abrir(page).click();
    await expect(page.locator('#cotizacion-conversion-error-general')).toContainText('No pudimos revisar los precios y los productos');
    await expect(confirmar(page)).toBeDisabled();
    await page.locator('#cotizacion-modal-cancelar').click();
    await expect(dialogo(page)).toBeHidden();
});

test('cancelar cotización: motivo vacío marcado; con respuesta demorada un solo POST', async ({ page }) => {
    const respuesta = puerta();
    const motivos = [];
    const { contar, errores } = await montar(page, {
        '/api/cancelar': async (_, cuerpo) => { motivos.push(cuerpo); await respuesta.esperar; return { status: 400, json: { error: 'no se puede' } }; },
    });
    await page.getByRole('button', { name: 'Más acciones' }).click();
    await page.locator('[data-dialogo-abrir]').click();
    const motivo = page.locator('#cotizacion-cancelar-motivo');
    const boton = page.locator('#cotizacion-cancelar-btn');
    await expect(motivo).toBeFocused();
    await boton.click();
    await expect(motivo).toHaveAttribute('aria-invalid', 'true');
    await expect(page.locator('#cotizacion-cancelar-error')).toHaveText('Escribí por qué se cancela.');
    await motivo.fill('  desistió  ');
    await boton.dblclick();
    await expect(boton).toBeDisabled();
    await page.keyboard.press('Escape');
    await expect(page.locator('#cotizacion-cancelar-panel')).toBeVisible();
    respuesta.abrir();
    await expect(page.locator('#cotizacion-cancelar-error')).toHaveText('no se puede');
    await expect(boton).toBeEnabled();
    expect(contar('/api/cancelar')).toBe(1);
    expect(motivos).toEqual([{ motivo: 'desistió' }]);
    expect(errores).toEqual([]);
    await page.keyboard.press('Escape');
    await expect(page.getByRole('button', { name: 'Más acciones' })).toBeFocused(); // el botón que lo abrió quedó en el menú cerrado
});

// Cotizador: diálogo «Venta con crédito personal» (marcado real de _CotizadorForm) con cotizacion-simulador-ui.js.
const COTIZADOR = leer('Views/Cotizacion/_CotizadorForm.cshtml');
const MODAL_CREDITO = (/<div id="modal-confirmar-credito"[\s\S]*?(?=<!-- =+ MODAL: QUITAR PRODUCTO)/.exec(COTIZADOR)?.[0] ?? '')
    .replace(/@\*[\s\S]*?\*@/g, '').replace(/\s*else\s*\{[\s\S]*?<\/span>\s*\}/, '')
    .replace(/@if \(!puedeGenerarContrato\)\s*\{[\s\S]*?<\/p>\s*\}/, '').replace(/@if \(puedeGenerarContrato\)\s*\{([\s\S]*?<\/button>)\s*\}/, '$1')
    .replace(/hidden="@[^"]*"/g, '').replace(/min="@[^"]*" value="@[^"]*"/, 'value="2030-01-15"');

async function montarCredito(page) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname === '/ui.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/cotizacion-simulador-ui.js') });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><style>.hidden{display:none}</style></head><body>
<div data-cotizacion-simulador><button type="button" id="cotizacion-continuar">Cobrar ahora</button></div>${MODAL_CREDITO}
<dialog id="encima"><button type="button">Cancelar datos</button></dialog><script src="/ui.js"></script></body></html>` });
    });
    await page.goto(`${ORIGIN}/cotizador`);
    // Como cotizacion-simulador.js: «Continuar» abre y «Cancelar» cierra.
    await page.evaluate(() => {
        const w = /** @type {any} */ (window);
        document.getElementById('cotizacion-continuar')?.addEventListener('click', () => w.openModal('modal-confirmar-credito'));
        document.getElementById('cotizacion-credito-cancelar')?.addEventListener('click', () => w.closeModal('modal-confirmar-credito'));
    });
    await page.locator('#cotizacion-continuar').press('Enter');
    return { errores, modal: page.locator('#modal-confirmar-credito') };
}

test('crédito del cotizador: recibe el foco, Escape lo cierra y el foco vuelve al disparador', async ({ page }) => {
    expect(MODAL_CREDITO).not.toContain('@');
    const { errores, modal } = await montarCredito(page);
    await expect(modal).toBeVisible();
    await expect(page.locator('#cotizacion-credito-fecha')).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();
    await expect(page.locator('#cotizacion-continuar')).toBeFocused();
    expect(errores).toEqual([]);
});

test('crédito del cotizador: Escape no lo cierra mientras genera, confirma o hay un diálogo encima', async ({ page }) => {
    const { modal } = await montarCredito(page);
    // El bloqueo se apoya en que el cotizador deshabilita estos botones mientras trabaja.
    const simulador = leer('wwwroot/js/cotizacion-simulador.js');
    expect(simulador).toContain('els2.generar.disabled = true;');
    expect(simulador).toContain('els2.cancelar.disabled = true;');
    expect(simulador).toContain('creditoEls().confirmar.disabled = true;');
    for (const id of ['cotizacion-credito-generar', 'cotizacion-credito-confirmar']) {
        const ocupar = (si) => page.evaluate(([i, d]) => { /** @type {HTMLButtonElement} */ (document.getElementById(String(i))).disabled = !!d; }, [id, si]);
        await ocupar(true);
        await page.keyboard.press('Escape');
        await expect(modal).toBeVisible();
        await ocupar(false);
    }
    await page.evaluate(() => /** @type {HTMLDialogElement} */ (document.getElementById('encima')).showModal());
    await page.keyboard.press('Escape');
    await expect(page.locator('#encima')).toBeHidden();
    await expect(modal).toBeVisible();

    // Con el contrato generado se vuelve a abrir: la fecha queda fija y el foco pasa al contrato.
    await page.evaluate(() => {
        /** @type {HTMLInputElement} */ (document.getElementById('cotizacion-credito-fecha')).disabled = true;
        document.getElementById('cotizacion-credito-contrato-wrap')?.classList.remove('hidden');
        /** @type {any} */ (window).openModal('modal-confirmar-credito');
    });
    await expect(page.locator('#cotizacion-credito-ver-contrato')).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();
    await expect(page.locator('#cotizacion-continuar')).toBeFocused();
});

// I-13 en el carrito: el simulador real con sus productos. Las líneas se redibujan desde el estado, que guarda un número.
async function montarCarrito(page, producto = {}) {
    const errores = [];
    const guardadas = [];
    const simuladas = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot${pathname}`) });
        if (pathname.endsWith('.css')) return route.fulfill({ contentType: 'text/css', body: leer(`wwwroot${pathname}`) });
        if (pathname === '/Cotizacion/BuscarProductos') return route.fulfill({ json: [1, 2].map((id) => ({ id, nombre: `Producto ${id}`, codigo: `P${id}`, precioVenta: 90000, stockActual: 5, ...producto })) });
        if (pathname === '/api/productos/1/unidades-disponibles') return route.fulfill({ json: [{ id: 70, codigoInternoUnidad: 'U-70', numeroSerie: 'SN-70' }] });
        if (pathname === '/api/cotizacion/simular') simuladas.push(route.request().postDataJSON().productos[0].cantidad);
        if (pathname === '/api/cotizacion/simular') return route.fulfill({ json: { exitoso: true, subtotal: 180000, totalBase: 179998.5, productos: [], opcionesPago: [] } });
        if (pathname === '/api/cotizacion/guardar') guardadas.push(route.request().postDataJSON());
        if (pathname !== '/cotizador') return route.fulfill({ json: {} });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"><link rel="stylesheet" href="/css/cotizacion-simulador.css"><style>.hidden{display:none!important}#cotizacion-guardar{position:fixed;right:0;bottom:0}</style></head><body>
<div class="cotz-app" data-cotizacion-simulador data-puede-descuentos="true" data-puede-facturar="true"><label><input type="checkbox" id="cotizacion-facturar"> Facturar al confirmar</label>
<details><summary>Condiciones</summary><input data-rule="monto" id="cotizacion-anticipo" aria-label="Anticipo" type="number" min="0" step="0.01" value="0"></details><input id="cotizacion-servicios-json" type="hidden" value='[{"tipo":11,"nombre":"Armado N.º 1","precio":8500,"envio":false}]'>
<input id="cotizacion-producto-buscar"><div id="cotizacion-productos-dropdown" class="hidden"></div>
<div id="cotizacion-productos-tbody"></div><button type="button" id="cotizacion-quitar-confirm">Quitar</button><button type="button" id="cotizacion-guardar" data-exige-montos="[data-cotizacion-simulador]" disabled>Guardar cotización</button><button type="button" id="probar" data-exige-montos="[data-cotizacion-simulador]">Guardar</button></div>
<script src="/js/input-rules.js"></script><script src="/js/shared-ui.js"></script><script src="/js/cotizacion-simulador.js"></script></body></html>` });
    });
    await page.goto(`${ORIGIN}/cotizador`);
    await page.evaluate(() => {
        const w = /** @type {any} */ (window);
        w.guardados = 0;
        document.getElementById('probar')?.addEventListener('click', () => { w.guardados++; });
    });
    const agregar = async (n) => {
        await page.fill('#cotizacion-producto-buscar', `Producto ${n}`);
        await page.getByRole('option', { name: `Producto ${n}` }).click();
    };
    await agregar(1);
    const fila = (nombre) => page.locator('.cart-row').filter({ hasText: nombre });
    const importe = fila('Producto 1').getByLabel('Descuento importe producto');
    await fila('Producto 1').getByRole('button', { name: 'Descuento en pesos' }).click();
    await importe.click();
    await page.keyboard.type('1.500');
    return { errores, guardadas, simuladas, agregar, fila, importe, guardar: () => page.locator('#probar').click(), guardados: () => page.evaluate(() => /** @type {any} */ (window).guardados) };
}

test('cotizador: un descuento ambiguo sigue frenando el guardado después de redibujar el carrito', async ({ page }) => {
    const { errores, agregar, fila, importe, guardar, guardados } = await montarCarrito(page);
    const aviso = fila('Producto 1').getByRole('alert');
    const sigueAmbiguo = async () => {
        await guardar();
        await expect(aviso).toContainText('"1.500" es ambiguo');
        await expect(importe).toBeFocused();
        expect(await guardados()).toBe(0);
    };
    // Cada acción redibuja las líneas: otro producto, la cantidad, el armado y quitar una fila.
    await agregar(2);
    await sigueAmbiguo();
    for (const width of [390, 1440]) {
        await page.setViewportSize({ width, height: 900 });
        expect(await aviso.evaluate((a) => a.getBoundingClientRect().right <= /** @type {HTMLElement} */ (a.closest('.cart-row')).getBoundingClientRect().right), `aviso dentro de la tarjeta a ${width}`).toBe(true);
    }
    await fila('Producto 1').getByLabel('Cantidad').fill('3');
    await sigueAmbiguo();
    await fila('Producto 1').locator('[data-cotizacion-armado-index]').selectOption('11');
    await sigueAmbiguo();

    // Corregido, se guarda y el redibujado siguiente ya parte del importe nuevo.
    await importe.fill('1500');
    await expect(aviso).toHaveCount(0);
    await agregar(2);
    await expect(importe).toHaveValue('1500');
    await guardar();
    expect(await guardados()).toBe(1);
    expect(errores).toEqual([]);
});

test('cotizador: el descuento ambiguo sigue a su producto y no queda escondido detrás de «%»', async ({ page }) => {
    const { errores, agregar, fila, importe, guardar, guardados } = await montarCarrito(page);
    await agregar(2);
    // Con el selector en «%» el importe no se ve, pero igual se enviaría: al guardar vuelve a la vista.
    await fila('Producto 1').getByRole('button', { name: 'Descuento en porcentaje' }).click();
    await expect(importe).toBeHidden();
    await fila('Producto 2').getByLabel('Cantidad').fill('2');
    await expect(importe).toBeHidden();
    await guardar();
    await expect(importe).toBeVisible();
    await expect(importe).toBeFocused();
    expect(await guardados()).toBe(0);

    // Al quitar la otra línea el aviso no pasa a un producto ajeno; al quitar la propia, desaparece.
    await page.evaluate(() => { /** @type {any} */ (window).openModal = /** @type {any} */ (window).closeModal = () => {}; });
    await fila('Producto 1').getByRole('button', { name: 'Quitar' }).click();
    await page.locator('#cotizacion-quitar-confirm').click();
    await expect(page.locator('.cart-row')).toHaveCount(1);
    await expect(page.getByRole('alert')).toHaveCount(0);
    await guardar();
    expect(await guardados()).toBe(1);
    expect(errores).toEqual([]);
});

test('cotizador: «Facturar al confirmar» guarda por su cuenta y también se frena con un importe ambiguo', async ({ page }) => {
    const { errores, guardadas, fila, importe } = await montarCarrito(page);
    const facturar = page.getByRole('checkbox', { name: 'Facturar al confirmar' });
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled(); // la simulación automática terminó
    await facturar.click();
    await expect(fila('Producto 1').getByRole('alert')).toContainText('"1.500" es ambiguo');
    await expect(facturar).not.toBeChecked();

    // El anticipo está en un plegable que nace cerrado: se abre para mostrar el motivo.
    await importe.fill('1500');
    const anticipo = page.getByLabel('Anticipo');
    await page.getByText('Condiciones').click();
    await anticipo.click();
    await page.keyboard.press('ControlOrMeta+a');
    await page.keyboard.type('9.500');
    await page.getByText('Condiciones').click();
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled();
    await facturar.click();
    await expect(page.getByRole('alert')).toContainText('"9.500" es ambiguo');
    await expect(anticipo).toBeFocused();
    expect(guardadas).toEqual([]);

    await anticipo.fill('9500');
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled();
    await page.locator('#cotizacion-guardar').click();
    await expect.poll(() => guardadas.length).toBe(1);
    expect(guardadas[0].simulacion).toMatchObject({ anticipo: 9500, productos: [{ descuentoImporte: 1500 }] });
    expect(errores).toEqual([]);
});

test('cotizador: un producto con número de serie no se calcula hasta elegirlo, y se pide junto a su control', async ({ page }) => {
    const { errores, guardadas, simuladas, fila, importe } = await montarCarrito(page, { requiereNumeroSerie: true, unidadesEnStock: 1 });
    await importe.fill('');
    const serie = fila('Producto 1').getByLabel('Número de serie');
    await expect(serie).toBeEnabled();
    await page.locator('#cotizacion-guardar').click();
    await expect(serie).toBeFocused();
    await expect(serie).toHaveAttribute('aria-invalid', 'true');
    await expect(serie).toHaveAccessibleDescription('Elegí el número de serie.');
    // El servidor lo rechazaría: ni se le pregunta.
    expect(simuladas).toEqual([]);

    await serie.selectOption('70');
    await expect(serie).toHaveAccessibleDescription('');
    await page.locator('#cotizacion-guardar').click();
    await expect.poll(() => guardadas.length).toBe(1);
    expect(guardadas[0].simulacion.productos[0]).toMatchObject({ cantidad: 1, productoUnidadId: 70 });
    expect(errores).toEqual([]);
});

// La cantidad de la línea se redibujaba con cada tecla: se perdía el foco y "12" quedaba en 1; "9,5", en 9 sin aviso.
async function montarCantidad(page) {
    const carrito = await montarCarrito(page);
    await carrito.importe.fill('');
    const fila = carrito.fila('Producto 1');
    const cantidad = fila.getByLabel('Cantidad');
    const teclear = async (texto) => {
        await cantidad.click();
        await page.keyboard.press('ControlOrMeta+a');
        await page.keyboard.type(texto);
    };
    // Lo pendiente de simular se resuelve antes: de acá en adelante sólo cuentan las cantidades tecleadas.
    await expect.poll(() => carrito.simuladas.length).toBeGreaterThan(0);
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled();
    carrito.simuladas.length = 0;
    return { ...carrito, fila, cantidad, teclear, subtotal: fila.locator('.cart-row__subtotal .total-display') };
}

test('cotizador: una cantidad de varias cifras se teclea entera y actualiza la línea sin perder el foco', async ({ page }) => {
    const { errores, simuladas, fila, cantidad, teclear, subtotal } = await montarCantidad(page);
    await fila.locator('[data-cotizacion-armado-index]').selectOption('11');
    await teclear('12');
    await expect(cantidad).toHaveValue('12');
    await expect(cantidad).toBeFocused();
    await expect(subtotal).toContainText('1.080.000,00');
    await expect(fila.locator('.cart-row__armado-costo')).toContainText(/^12 × .*102\.000,00$/);
    await expect.poll(() => simuladas.at(-1)).toBe(12);

    // Salir del campo sin cambios no invalida lo ya simulado.
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled();
    await page.keyboard.press('Tab');
    await expect(page.locator('#cotizacion-guardar')).toBeEnabled();
    expect(errores).toEqual([]);
});

// Un navegador por idioma: Chromium toma los separadores de ahí y no del "locale" de Playwright.
for (const idioma of ['es-AR', 'en-US']) {
    test.describe(`cotizador con el navegador en ${idioma}`, () => {
        let navegador, page;
        test.beforeEach(async ({ playwright, browserName }) => {
            navegador = await playwright[browserName].launch(browserName === 'chromium'
                ? { proxy, args: [`--lang=${idioma}`], env: { ...process.env, LANGUAGE: idioma } } : { proxy });
            page = await navegador.newPage({ locale: idioma });
        });
        test.afterEach(() => navegador.close());

        test('"9,5" unidades se rechaza al salir y vuelve la cantidad anterior', async () => {
            const { errores, guardadas, simuladas, fila, cantidad, teclear, subtotal } = await montarCantidad(page);
            await teclear('2');
            await page.keyboard.press('Tab');
            await expect.poll(() => simuladas.at(-1)).toBe(2);
            simuladas.length = 0;

            // Mientras no es un entero no se reescribe el campo ni queda a la vista un importe de otra cantidad.
            await teclear('9,5');
            expect(Number(await cantidad.inputValue())).toBe(9.5);
            await expect(cantidad).toBeFocused();
            await expect(subtotal).toHaveText('—');

            // Guardar sin salir antes del campo no sigue con la cantidad anterior: vuelve a la que se rechazó.
            await page.locator('#cotizacion-guardar').click();
            await expect(cantidad).toBeFocused();

            await page.keyboard.press('Tab');
            await expect(fila.getByRole('alert')).toHaveText('Ingresá una cantidad entera mayor que cero.');
            await expect(cantidad).toHaveValue('2');
            await expect(cantidad).toHaveAccessibleDescription('Ingresá una cantidad entera mayor que cero.');
            await expect(subtotal).toContainText('180.000,00');
            await expect(fila.getByRole('button', { name: 'Sumar' })).toBeFocused();
            await expect.poll(() => simuladas).toEqual([2]);
            expect(guardadas).toEqual([]);

            await teclear('3');
            await expect(fila.getByRole('alert')).toHaveCount(0);
            await expect(subtotal).toContainText('270.000,00');
            expect(errores).toEqual([]);
        });
    });
}

// Los demás diálogos del cotizador comparten openModal/closeModal: se prueban con el de quitar producto (marcado real).
const REGION_ALICUOTAS = /<div class="overflow-x-auto"[^>]*>/.exec(leer('Views/Shared/_FacturaCamposEmision.cshtml'))?.[0] ?? '';
const MODAL_QUITAR = /<div id="modal-quitar-producto"[\s\S]*?(?=\n\s*<\/div>\s*$)/.exec(COTIZADOR)?.[0] ?? '';

test('diálogos del cotizador: el foco entra, Tab no sale y al cerrar vuelve al disparador o a lo que sigue', async ({ page }) => {
    expect(MODAL_QUITAR).toContain('cotizacion-quitar-confirm');
    expect(MODAL_QUITAR).not.toContain('@');
    await page.route(`${ORIGIN}/**`, (route) => {
        const { pathname } = new URL(route.request().url());
        if (pathname === '/ui.js') return route.fulfill({ contentType: 'text/javascript', body: leer('wwwroot/js/cotizacion-simulador-ui.js') });
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><style>.hidden{display:none}</style></head><body>
<div data-cotizacion-simulador><input id="cotizacion-producto-buscar"><button type="button" data-cotizacion-eliminar-index="0">Quitar A</button>
<button type="button" data-cotizacion-eliminar-index="1">Quitar B</button><button type="button" id="cotizacion-continuar">Cobrar ahora</button></div>${MODAL_QUITAR}
<div id="modal-confirmar-venta" class="hidden" role="dialog"><button type="button" id="cotizacion-confirmar-cancelar">Cancelar</button></div>
<div id="modal-facturar-config" class="hidden" role="dialog">${REGION_ALICUOTAS}IVA</div><select id="tipo-factura"><option>B</option></select><button type="button" id="cotizacion-facturar-guardar">Guardar configuración</button></div><a href="#fuera">Después</a><script src="/ui.js"></script></body></html>` });
    });
    await page.goto(`${ORIGIN}/cotizador`);
    // Como cotizacion-simulador.js: «Quitar» abre, confirmar saca la fila y cierra.
    await page.evaluate(() => {
        const w = /** @type {any} */ (window);
        document.querySelectorAll('[data-cotizacion-eliminar-index]').forEach((b) => b.addEventListener('click', () => { w.__fila = b; w.openModal('modal-quitar-producto'); }));
        document.getElementById('cotizacion-quitar-confirm')?.addEventListener('click', () => { w.__fila.remove(); w.closeModal('modal-quitar-producto'); });
    });
    const modal = page.locator('#modal-quitar-producto');
    const cancelar = modal.getByRole('button', { name: 'Dejarlo' });
    const confirmarQuitar = page.locator('#cotizacion-quitar-confirm');
    const quitar = (n) => page.getByRole('button', { name: `Quitar ${n}` });

    await quitar('A').press('Enter');
    await expect(cancelar).toBeFocused();
    await page.keyboard.press('Shift+Tab');
    await expect(confirmarQuitar).toBeFocused();
    await page.keyboard.press('Tab');
    await expect(cancelar).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();
    await expect(quitar('A')).toBeFocused();

    // Con un clic en el texto el foco queda fuera de los botones: Tab entra al diálogo, no a la página de atrás.
    await quitar('A').press('Enter');
    await page.evaluate(() => /** @type {HTMLElement} */ (document.activeElement).blur());
    await page.keyboard.press('Tab');
    await expect(cancelar).toBeFocused();

    // El botón que abrió se va con su producto: sigue el del próximo y, sin productos, el buscador.
    await confirmarQuitar.press('Enter');
    await expect(quitar('B')).toBeFocused();
    await quitar('B').press('Enter');
    await confirmarQuitar.press('Enter');
    await expect(page.locator('#cotizacion-producto-buscar')).toBeFocused();

    // «Cobrar ahora» se deshabilita durante la consulta previa: al abrir el diálogo ya no tiene el foco, pero ahí vuelve.
    await page.evaluate(() => { /** @type {HTMLElement} */ (document.activeElement).blur(); /** @type {any} */ (window).openModal('modal-confirmar-venta'); });
    await expect(page.locator('#cotizacion-confirmar-cancelar')).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(page.locator('#cotizacion-continuar')).toBeFocused();

    const alicuotas = page.getByRole('region', { name: 'Resumen por alícuota' });
    // «Facturar al confirmar»: la tabla de alícuotas está antes que los campos y se alcanza con Tab, pero no recibe el foco al abrir.
    await page.evaluate(() => /** @type {any} */ (window).openModal('modal-facturar-config'));
    await expect(page.locator('#tipo-factura')).toBeFocused();
    await page.keyboard.press('Shift+Tab');
    await expect(alicuotas).toBeFocused();
    await page.keyboard.press('Shift+Tab');
    await expect(page.locator('#cotizacion-facturar-guardar')).toBeFocused();
    await page.keyboard.press('Tab');
    await expect(alicuotas).toBeFocused();
});
