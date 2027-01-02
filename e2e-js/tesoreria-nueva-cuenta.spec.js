// @ts-check
/**
 * «+ Crear otra cuenta» (S-03, P-08): desde el pago o el adelanto se crea una cuenta de pago (origen de fondos) en un diálogo, sin
 * salir, y queda elegida. El diálogo llega en un <template> y se copia al final de <body> (el botón está dentro del formulario del
 * pago); lo abre y lo cierra shared-ui.js. El código se sugiere a partir del nombre hasta que la persona lo escribe. Al guardar:
 * la cuenta se agrega arriba del select, queda elegida, el select avisa con change, el diálogo se cierra, el foco vuelve al select y
 * se anuncia; sin el select (no había cuentas), va a la pantalla por GET (o recarga, si no la tiene). Un rechazo muestra cada error junto a su campo y todos arriba.
 *
 * Tanda 7 de Proveedores: el mismo diálogo da de alta («Nueva cuenta») y edita («Editar») en la ventana «Cuentas de pago» de «Pagos
 * hechos», y ahí se envía como una página (sin X-Requested-With). Al editar, el código guardado no se pisa con el sugerido y cancelar
 * vuelve a los datos guardados; un rechazo del servidor reabre la lista y, encima, el diálogo con el error (el foco en el resumen).
 *
 * Sin app ni base: shared-ui.js, tesoreria-nueva-cuenta.js y el CSS reales (tailwind, paleta, tema, componentes y erp-legible) sobre
 * una página con el marcado que dibuja Views/Tesoreria/_NuevoOrigenDialogo.cshtml (TesoreriaGuardarDialogoHttpTests fija ese
 * marcado del lado del servidor); POST /Tesoreria/Guardar responde con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js tesoreria-nueva-cuenta
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');

/** El HTML que dibuja el parcial para quien tiene tesoreria.view y tesoreria.configure (mismos atributos y textos). */
function parcial(selectId, { sinCuentas = false, volver = '' } = {}) {
    const id = `tes-nueva-cuenta-${selectId}`;
    const tipos = [[1, 'Efectivo'], [2, 'Cuenta bancaria'], [3, 'Otro']].map(([valor, nombre]) => `
                <label class="erp-opcion">
                    <input type="radio" id="${id}-tipo-${valor}" name="Tipo" value="${valor}"${valor === 3 ? ' checked="checked"' : ''} />
                    ${nombre}
                </label>`).join('');
    return `
<div data-tes-nueva-cuenta="${selectId}" data-tes-nueva-cuenta-volver="${volver}">
    <button type="button" class="${sinCuentas ? 'btn-erp-primary' : 'btn-erp-secondary btn-erp-sm'}" data-dialogo-abrir="${id}">
        <span class="material-symbols-outlined" aria-hidden="true">add</span>
        ${sinCuentas ? 'Crear una cuenta' : 'Crear otra cuenta'}
    </button>
    <div role="status" data-tes-nueva-cuenta-aviso></div>
    <template data-tes-nueva-cuenta-plantilla>
        <dialog id="${id}" class="erp-dialogo erp-legible" aria-labelledby="${id}-titulo">
            <form action="/Tesoreria/Guardar" method="post" novalidate autocomplete="off" data-tes-nueva-cuenta-form>
                <input name="__RequestVerificationToken" type="hidden" value="token-de-prueba" />
                <input type="hidden" name="Activo" value="true" />
                <h2 id="${id}-titulo" class="erp-dialogo__titulo">Crear una cuenta de pago</h2>
                <div class="erp-dialogo__cuerpo" data-tes-nueva-cuenta-cuerpo>
                    <p>De dónde sale el dinero: efectivo administrativo, una cuenta bancaria… Queda guardada en las cuentas de pago y elegida acá. No es una caja de ventas.</p>
                    <div class="erp-campo">
                        <label for="${id}-nombre">Nombre</label>
                        <input id="${id}-nombre" name="Nombre" type="text" maxlength="100" required autofocus class="input-erp"
                               aria-describedby="${id}-nombre-ayuda ${id}-nombre-error" data-tes-nueva-cuenta-nombre />
                        <p id="${id}-nombre-ayuda" class="erp-campo__ayuda">Como aparece al registrar un pago. Por ejemplo: Banco Nación cuenta corriente.</p>
                        <p id="${id}-nombre-error" class="erp-campo__error"></p>
                    </div>
                    <fieldset class="erp-campo" aria-describedby="${id}-tipo-error">
                        <legend class="erp-campo__etiqueta mb-2">Tipo</legend>
                        <div class="flex flex-wrap gap-x-6">${tipos}
                        </div>
                        <p id="${id}-tipo-error" class="erp-campo__error"></p>
                    </fieldset>
                    <div class="erp-campo">
                        <label for="${id}-codigo">Código</label>
                        <input id="${id}-codigo" name="Codigo" type="text" maxlength="30" required autocapitalize="characters" spellcheck="false" class="input-erp"
                               aria-describedby="${id}-codigo-ayuda ${id}-codigo-error" data-tes-nueva-cuenta-codigo />
                        <p id="${id}-codigo-ayuda" class="erp-campo__ayuda">Se completa solo con el nombre y lo podés cambiar. Una abreviatura que no repita otra cuenta: letras, números, guion o guion bajo, sin espacios.</p>
                        <p id="${id}-codigo-error" class="erp-campo__error"></p>
                    </div>
                </div>
                <div class="erp-dialogo__pie">
                    <button type="button" class="btn-erp-secondary" data-dialogo-cerrar>Cancelar</button>
                    <button type="submit" class="btn-erp-primary" data-tes-nueva-cuenta-guardar>
                        <span class="material-symbols-outlined" aria-hidden="true">save</span>
                        <span data-tes-nueva-cuenta-guardar-texto>Guardar</span>
                    </button>
                </div>
            </form>
        </dialog>
    </template>
</div>
<script src="/js/tesoreria-nueva-cuenta.js?v=prueba" defer></script>`;
}

/** Como Pagar: el select y el parcial dentro del formulario del pago. Sin cuentas activas: el estado vacío, fuera de todo formulario. */
function pagina({ sinCuentas = false, duplicado = false, volver = '' } = {}) {
    const contenido = sinCuentas
        ? `<section class="erp-seccion erp-vacio">
               <p class="erp-vacio__titulo">No hay orígenes de fondos activos.</p>
               ${parcial('OrigenFondosId', { sinCuentas: true, volver })}
           </section>`
        : `<form id="pago" method="post" action="/CuentaPorPagar/Pagar">
               <div class="erp-campo">
                   <label for="OrigenFondosId">Cuenta de donde sale</label>
                   <select id="OrigenFondosId" name="OrigenFondosId" required class="select-erp">
                       <option value="">Elegí una cuenta…</option>
                       <option value="1">Caja administrativa</option>
                       <option value="2">Banco Provincia</option>
                   </select>
                   ${parcial('OrigenFondosId')}
                   ${duplicado ? parcial('OrigenFondosId') : ''}
               </div>
               <input id="Referencia" name="Referencia" type="text" class="input-erp" />
               <button type="submit">Registrar pago</button>
           </form>`;
    return `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/palette.css"><link rel="stylesheet" href="/css/theme-ml.css">
<link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/erp-legible.css"></head>
<body class="bg-slate-950 text-slate-100"><main id="main-content" class="erp-legible">${contenido}</main>
<script src="/js/shared-ui.js"></script>
<script>
  window.__elegidas = [];
  document.getElementById('OrigenFondosId')?.addEventListener('change', (e) => window.__elegidas.push(e.target.value));
</script></body></html>`;
}

/**
 * Lo que dibuja el parcial en la ventana «Cuentas de pago» de «Pagos hechos» (Model.EnLaLista): alta sin cuenta, edición con ella.
 * @param {{ cuenta?: { id: number, nombre: string, codigo: string, tipo: number, movimientos: number },
 *           alCargar?: boolean, rechazo?: { nombre: string, codigo: string, error: string, tipo?: number, activo?: boolean } }} [opciones]
 */
function parcialLista({ cuenta, alCargar = false, rechazo } = {}) {
    const id = cuenta ? `tes-editar-cuenta-${cuenta.id}` : 'tes-nueva-cuenta';
    const volver = '/Tesoreria?desde=2026-11-01&amp;hasta=2026-11-30&amp;cuentas=lista';
    const datos = rechazo || cuenta || { nombre: '', codigo: '', tipo: 3 };
    const tipo = (rechazo && rechazo.tipo) || (cuenta ? cuenta.tipo : 3);
    const tipos = [[1, 'Efectivo'], [2, 'Cuenta bancaria'], [3, 'Otro']].map(([valor, nombre]) => `
                <label class="erp-opcion">
                    <input type="radio" id="${id}-tipo-${valor}" name="Tipo" value="${valor}"${valor === tipo ? ' checked="checked"' : ''} />
                    ${nombre}
                </label>`).join('');
    const boton = cuenta
        ? `<button type="button" class="btn-erp-secondary btn-erp-sm" data-dialogo-abrir="${id}" data-ayuda-ancla="tesoreria-editar">Editar<span class="sr-only"> ${cuenta.nombre}</span></button>`
        : `<button type="button" class="btn-erp-primary btn-erp-sm" data-dialogo-abrir="${id}" data-ayuda-ancla="tesoreria-nuevo">
        <span class="material-symbols-outlined" aria-hidden="true">add</span>
        Nueva cuenta
    </button>`;
    const resumen = rechazo ? `
                    <div class="alert-erp alert-erp-error items-start" tabindex="-1" autofocus data-tes-nueva-cuenta-resumen>
                        <span class="material-symbols-outlined" aria-hidden="true">error</span>
                        <div>
                            <p class="font-semibold">Hay un dato para revisar:</p>
                            <ul class="mt-1 list-disc space-y-1 pl-5"><li><a class="erp-enlace" href="#${id}-codigo">${rechazo.error}</a></li></ul>
                        </div>
                    </div>` : '';
    // Un rechazo de una edición trae lo guardado aparte (Model.Datos y la cuenta): «Cancelar» vuelve a eso.
    const guardado = cuenta && rechazo
        ? `<script type="application/json" data-tes-guardado>{"nombre":"${cuenta.nombre}","codigo":"${cuenta.codigo}","tipo":${cuenta.tipo},"orden":0,"descripcion":"","activo":true}</script>` : '';
    const ocultos = cuenta
        ? `<input type="hidden" name="Id" value="${cuenta.id}" /><input type="hidden" name="RowVersion" value="AAAAAAAAB9E=" />${guardado}`
        : '<input type="hidden" name="Activo" value="true" />';
    const historia = cuenta && cuenta.movimientos > 0
        ? `<p class="erp-campo__ayuda" id="${id}-aviso-historia">Esta cuenta ya se usó en ${cuenta.movimientos} pagos o adelantos.</p>` : '';
    const activa = cuenta ? `
                    <div data-ayuda-ancla="tesoreria-activo">
                        <label class="erp-opcion" for="${id}-activo">
                            <input id="${id}-activo" name="Activo" type="checkbox" value="true"${rechazo && rechazo.activo === false ? '' : ' checked="checked"'} />
                            Activa: se ofrece para nuevos pagos y adelantos
                        </label>
                        <input type="hidden" name="Activo" value="false" />
                    </div>` : '';
    return `
<div data-tes-nueva-cuenta="" data-tes-nueva-cuenta-volver="${volver}">
    ${boton}
    <template data-tes-nueva-cuenta-plantilla>
        <dialog id="${id}" class="erp-dialogo erp-legible" aria-labelledby="${id}-titulo" data-tes-nueva-cuenta-pagina${alCargar ? ' data-tes-nueva-cuenta-al-cargar' : ''}>
            <form action="/Tesoreria/Guardar" method="post" novalidate autocomplete="off" data-tes-nueva-cuenta-form>
                <input name="__RequestVerificationToken" type="hidden" value="token-de-prueba" />
                <input type="hidden" name="returnUrl" value="${volver}" />
                ${ocultos}
                <div class="erp-dialogo__cabecera">
                    <h2 id="${id}-titulo" class="erp-dialogo__titulo">${cuenta ? 'Editar la cuenta de pago' : 'Nueva cuenta de pago'}</h2>
                    <button type="button" class="btn-erp-icon" data-dialogo-cerrar aria-label="Cerrar"><span class="material-symbols-outlined" aria-hidden="true">close</span></button>
                </div>
                <div class="erp-dialogo__cuerpo" data-tes-nueva-cuenta-cuerpo>${resumen}${historia}
                    <div class="grid gap-4" data-ayuda-ancla="tesoreria-datos">
                        <div class="erp-campo">
                            <label for="${id}-nombre">Nombre</label>
                            <input id="${id}-nombre" name="Nombre" type="text" maxlength="100" required autofocus class="input-erp" value="${datos.nombre}"
                                   aria-describedby="${id}-nombre-error" data-tes-nueva-cuenta-nombre />
                            <p id="${id}-nombre-error" class="erp-campo__error"></p>
                        </div>
                        <fieldset class="erp-campo" aria-describedby="${id}-tipo-error">
                            <legend class="erp-campo__etiqueta mb-2">Tipo</legend>
                            <div class="flex flex-wrap gap-x-6">${tipos}
                            </div>
                            <p id="${id}-tipo-error" class="erp-campo__error"></p>
                        </fieldset>
                        <div class="erp-campo">
                            <label for="${id}-codigo">Código</label>
                            <input id="${id}-codigo" name="Codigo" type="text" maxlength="30" required class="input-erp" value="${datos.codigo}"${rechazo ? ' aria-invalid="true"' : ''}
                                   aria-describedby="${id}-codigo-error" data-tes-nueva-cuenta-codigo />
                            <p id="${id}-codigo-error" class="erp-campo__error">${rechazo ? rechazo.error : ''}</p>
                        </div>${activa}
                    </div>
                </div>
                <div class="erp-dialogo__pie" data-ayuda-ancla="tesoreria-guardar">
                    <button type="button" class="btn-erp-secondary" data-dialogo-cerrar>Cancelar</button>
                    <button type="submit" class="btn-erp-primary" data-tes-nueva-cuenta-guardar>
                        <span class="material-symbols-outlined" aria-hidden="true">save</span>
                        <span data-tes-nueva-cuenta-guardar-texto>Guardar</span>
                    </button>
                </div>
            </form>
        </dialog>
    </template>
</div>
<script src="/js/tesoreria-nueva-cuenta.js?v=prueba" defer></script>`;
}

const BANCO = { id: 3, nombre: 'Banco Nación', codigo: 'BNA', tipo: 2, movimientos: 2 };

/** Como «Pagos hechos»: «Más › Cuentas de pago» abre la ventana con «Nueva cuenta» y una fila con «Editar» (Views/Tesoreria/Index_tw). */
function paginaCuentas({ abierta = false, nuevaAlCargar = false, editarAlCargar = false, rechazoNueva, rechazoEditar } = {}) {
    return `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/palette.css"><link rel="stylesheet" href="/css/theme-ml.css">
<link rel="stylesheet" href="/css/shared-components.css"><link rel="stylesheet" href="/css/erp-legible.css"></head>
<body class="bg-slate-950 text-slate-100"><main id="main-content" class="erp-legible">
<button type="button" id="tes-mas-boton">Más</button>
<button type="button" data-dialogo-abrir="tes-cuentas">Cuentas de pago</button>
</main>
<dialog id="tes-cuentas" class="erp-dialogo erp-legible tes-cuentas" aria-labelledby="tes-cuentas-titulo" data-dialogo-volver="tes-mas-boton"${abierta ? ' data-dialogo-al-cargar=""' : ''}>
    <div class="erp-dialogo__cabecera"><h2 id="tes-cuentas-titulo" class="erp-dialogo__titulo">Cuentas de pago</h2></div>
    <div class="erp-dialogo__cuerpo">
        <div class="tes-cuentas__nueva">${parcialLista({ alCargar: nuevaAlCargar || !!rechazoNueva, rechazo: rechazoNueva })}</div>
        <table class="erp-tabla"><tbody><tr><td>Banco Nación</td><td class="erp-listado__acciones">${parcialLista({ cuenta: BANCO, alCargar: editarAlCargar || !!rechazoEditar, rechazo: rechazoEditar })}</td></tr></tbody></table>
    </div>
    <div class="erp-dialogo__pie"><button type="button" class="btn-erp-secondary" data-dialogo-cerrar>Cerrar</button></div>
</dialog>
<script src="/js/shared-ui.js"></script></body></html>`;
}

/** «Cuentas de pago» servida con page.route: POST /Tesoreria/Guardar como página (sin JSON) vuelve a la lista. */
async function montarCuentas(page, opciones = {}) {
    const guardados = [];
    await page.route(`${ORIGIN}/**`, async (route) => {
        const pedido = route.request();
        const { pathname } = new URL(pedido.url());
        if (pathname.startsWith('/js/') || pathname.startsWith('/css/')) {
            return route.fulfill({ contentType: pathname.endsWith('.js') ? 'text/javascript' : 'text/css', body: leer(`wwwroot${pathname}`) });
        }
        if (pathname === '/Tesoreria/Guardar' && pedido.method() === 'POST') {
            guardados.push({ cuerpo: new URLSearchParams(pedido.postData() || ''), encabezados: pedido.headers() });
            return route.fulfill({ contentType: 'text/html; charset=utf-8', body: '<!doctype html><html lang="es"><body><p>Cuenta de pago creada.</p></body></html>' })
                .catch(() => { /* la prueba terminó antes */ });
        }
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: paginaCuentas(opciones) });
    });
    await page.goto(`${ORIGIN}/`);
    return { guardados };
}

/**
 * @param {import('playwright/test').Page} page
 * @param {{ sinCuentas?: boolean, duplicado?: boolean, volver?: string,
 *           responder?: (envio: { cuerpo: URLSearchParams, encabezados: Record<string, string> }) => Promise<any> | any }} [opciones]
 */
async function montar(page, { sinCuentas = false, duplicado = false, volver = '', responder } = {}) {
    const guardados = [];
    const pagos = [];
    const cargas = { cuenta: 0, idas: /** @type {string[]} */ ([]) };
    await page.route(`${ORIGIN}/**`, async (route) => {
        const pedido = route.request();
        const { pathname } = new URL(pedido.url());
        if (pathname.startsWith('/js/') || pathname.startsWith('/css/')) {
            return route.fulfill({ contentType: pathname.endsWith('.js') ? 'text/javascript' : 'text/css', body: leer(`wwwroot${pathname}`) });
        }
        if (pathname === '/Tesoreria/Guardar' && pedido.method() === 'POST') {
            const envio = { cuerpo: new URLSearchParams(pedido.postData() || ''), encabezados: pedido.headers() };
            guardados.push(envio);
            const respuesta = responder ? await responder(envio) : { json: { success: true, id: 77, nombre: envio.cuerpo.get('Nombre') } };
            return route.fulfill(respuesta).catch(() => { /* la página se recargó antes */ });
        }
        if (pathname === '/CuentaPorPagar/Pagar' && pedido.method() === 'POST') { pagos.push(pedido.postData()); return route.fulfill({ body: 'pago enviado' }); }
        cargas.cuenta++;
        if (pathname !== '/') { cargas.idas.push(`${pedido.method()} ${pathname}${new URL(pedido.url()).search}`); }
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: pagina({ sinCuentas, duplicado, volver }) });
    });
    await page.goto(`${ORIGIN}/`);
    return { guardados, pagos, cargas };
}

const boton = (page) => page.getByRole('button', { name: 'Crear otra cuenta' });
const dialogo = (page) => page.getByRole('dialog', { name: 'Crear una cuenta de pago' });
const nombre = (page) => dialogo(page).getByLabel('Nombre');
const codigo = (page) => dialogo(page).getByLabel('Código');
const crear = (page) => dialogo(page).getByRole('button', { name: 'Guardar' });
const select = (page) => page.locator('#OrigenFondosId');

async function abrir(page) {
    await boton(page).click();
    await expect(dialogo(page)).toBeVisible();
}

test('abre con el foco en el nombre; Esc y «Cancelar» cierran, conservan lo escrito y el foco vuelve al botón', async ({ page }) => {
    const { guardados, pagos } = await montar(page);
    // El formulario del diálogo no queda dentro del del pago: sus campos no viajan con el pago.
    expect(await page.evaluate(() => Array.from(document.getElementById('pago').elements).map((e) => e.getAttribute('name')).filter(Boolean)))
        .toEqual(['OrigenFondosId', 'Referencia']);
    expect(await page.evaluate(() => document.querySelector('dialog').parentElement === document.body)).toBe(true);
    await expect(dialogo(page)).toBeHidden();

    await abrir(page);
    await expect(nombre(page)).toBeFocused();
    await nombre(page).fill('Caja chica');
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeHidden();
    await expect(boton(page)).toBeFocused();

    await abrir(page);
    await expect(nombre(page)).toHaveValue('Caja chica');
    await expect(codigo(page)).toHaveValue('CAJA-CHICA');
    await dialogo(page).getByRole('button', { name: 'Cancelar' }).click();
    await expect(dialogo(page)).toBeHidden();
    await expect(boton(page)).toBeFocused();
    expect(guardados).toHaveLength(0);
    expect(pagos).toHaveLength(0);
});

test('sugiere el código a partir del nombre y deja de pisarlo cuando lo escribís (si lo borrás, vuelve a sugerir)', async ({ page }) => {
    await montar(page);
    await abrir(page);

    await nombre(page).pressSequentially('Banco Nación cuenta corriente');
    await expect(codigo(page)).toHaveValue('BANCO-NACION-CUENTA-CORRIENTE');
    // Hasta 30: se corta entre palabras. Sin acentos, signos ni espacios en los bordes.
    await nombre(page).fill('Banco de la Nación Argentina cuenta corriente');
    await expect(codigo(page)).toHaveValue('BANCO-DE-LA-NACION-ARGENTINA');
    await nombre(page).fill('  ¡Ñandú & Cía.!  ');
    await expect(codigo(page)).toHaveValue('NANDU-CIA');

    await codigo(page).fill('BNA-CC');
    await nombre(page).fill('Banco Nación, otra');
    await expect(codigo(page)).toHaveValue('BNA-CC');

    await codigo(page).fill('');
    await nombre(page).fill('Banco Nación, otra 2');
    await expect(codigo(page)).toHaveValue('BANCO-NACION-OTRA-2');
});

test('guardar: la cuenta queda arriba y elegida, avisa con change, cierra, vuelve al select y lo anuncia', async ({ page }) => {
    let soltar = () => {};
    const respuesta = new Promise((r) => { soltar = r; });
    const { guardados, pagos } = await montar(page, {
        responder: async () => { await respuesta; return { json: { success: true, id: 77, nombre: 'Banco Nación' } }; },
    });
    await abrir(page);
    await nombre(page).fill('Banco Nación');
    await dialogo(page).getByLabel('Cuenta bancaria').check();
    await codigo(page).press('Enter');

    // Mientras guarda: el botón ocupado, sin un segundo envío y sin cerrarse.
    await expect(dialogo(page).getByRole('button', { name: 'Guardando…' })).toBeDisabled();
    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('[data-tes-nueva-cuenta-form]')).requestSubmit());
    await page.keyboard.press('Escape');
    await expect(dialogo(page)).toBeVisible();
    expect(guardados).toHaveLength(1);
    const { cuerpo, encabezados } = guardados[0];
    expect(encabezados['x-requested-with']).toBe('XMLHttpRequest');
    expect(Object.fromEntries(cuerpo)).toEqual({
        __RequestVerificationToken: 'token-de-prueba', Activo: 'true', Nombre: 'Banco Nación', Tipo: '2', Codigo: 'BANCO-NACION',
    });

    soltar();
    await expect(dialogo(page)).toBeHidden();
    await expect(select(page)).toHaveValue('77');
    expect(await select(page).locator('option').allTextContents())
        .toEqual(['Elegí una cuenta…', 'Banco Nación', 'Caja administrativa', 'Banco Provincia']);
    expect(await page.evaluate(() => window.__elegidas)).toEqual(['77']);
    await expect(select(page)).toBeFocused();
    await expect(page.getByRole('status')).toHaveText('Creaste la cuenta Banco Nación; quedó elegida.');
    expect(pagos).toHaveLength(0);

    // La próxima vez empieza vacía, con el tipo de siempre.
    await abrir(page);
    await expect(nombre(page)).toHaveValue('');
    await expect(codigo(page)).toHaveValue('');
    await expect(dialogo(page).getByLabel('Otro')).toBeChecked();
    await expect(crear(page)).toBeEnabled();
});

test('un rechazo muestra cada error junto a su campo y todos arriba, con el foco en el resumen', async ({ page }) => {
    const { guardados } = await montar(page, {
        responder: () => ({
            json: {
                success: false,
                errors: {
                    Codigo: ['Ya existe una cuenta de pago con el código BNA.'],
                    '': ['Otro usuario modificó esta cuenta de pago. Recargá la pantalla e intentá nuevamente.'],
                },
            },
        }),
    });
    await abrir(page);
    await nombre(page).fill('Banco Nación');
    await codigo(page).fill('BNA');
    await crear(page).click();

    const resumen = dialogo(page).locator('[data-tes-nueva-cuenta-resumen]');
    await expect(resumen).toBeFocused();
    await expect(resumen).toContainText('Hay 2 datos para revisar:');
    await expect(resumen.getByRole('listitem')).toHaveText([
        'Ya existe una cuenta de pago con el código BNA.',
        'Otro usuario modificó esta cuenta de pago. Recargá la pantalla e intentá nuevamente.',
    ]);
    await expect(codigo(page)).toHaveAttribute('aria-invalid', 'true');
    await expect(codigo(page)).toHaveAccessibleDescription(/Ya existe una cuenta de pago con el código BNA\./);
    await expect(nombre(page)).not.toHaveAttribute('aria-invalid', 'true');
    await expect(dialogo(page)).toBeVisible();
    await expect(select(page)).toHaveValue('');
    await expect(crear(page)).toBeEnabled();

    // El enlace lleva al campo; al corregirlo, su error deja de mostrarse.
    await resumen.getByRole('link', { name: 'Ya existe una cuenta de pago con el código BNA.' }).click();
    await expect(codigo(page)).toBeFocused();
    await codigo(page).fill('BNA-2');
    await expect(codigo(page)).not.toHaveAttribute('aria-invalid', 'true');
    await expect(dialogo(page).locator('#tes-nueva-cuenta-OrigenFondosId-codigo-error')).toHaveText('');
    expect(guardados).toHaveLength(1);
});

test('antes de enviar avisa lo que falta, sin ir al servidor', async ({ page }) => {
    const { guardados } = await montar(page);
    await abrir(page);
    await crear(page).click();

    const resumen = dialogo(page).locator('[data-tes-nueva-cuenta-resumen]');
    await expect(resumen).toBeFocused();
    await expect(resumen.getByRole('listitem')).toHaveText(['Nombre: completalo.', 'Código: completalo.']);
    await expect(nombre(page)).toHaveAttribute('aria-invalid', 'true');
    await expect(codigo(page)).toHaveAttribute('aria-invalid', 'true');
    await expect(dialogo(page).locator('#tes-nueva-cuenta-OrigenFondosId-nombre-error')).toHaveText('Completalo.');

    // Escribir el nombre completa el código: los dos dejan de marcarse.
    await nombre(page).fill('Caja');
    await expect(nombre(page)).not.toHaveAttribute('aria-invalid', 'true');
    await expect(codigo(page)).not.toHaveAttribute('aria-invalid', 'true');
    expect(guardados).toHaveLength(0);
});

test('si la respuesta no es del diálogo, lo dice: sin permiso, sesión vencida o sin conexión', async ({ page }) => {
    const casos = [
        [{ status: 403, body: '' }, 'No tenés permiso para esta acción.'],
        [{ status: 200, contentType: 'text/html', body: '<html>Iniciar sesión</html>' }, 'Tu sesión venció. Recargá la página e iniciá sesión de nuevo.'],
    ];
    let actual = 0;
    const { guardados } = await montar(page, { responder: () => casos[actual][0] });
    await abrir(page);
    await nombre(page).fill('Caja');
    const resumen = dialogo(page).locator('[data-tes-nueva-cuenta-resumen]');
    for (actual = 0; actual < casos.length; actual++) {
        await crear(page).click();
        await expect(resumen.getByRole('listitem')).toHaveText([casos[actual][1]]);
    }

    await page.unroute(`${ORIGIN}/**`);
    await page.route(`${ORIGIN}/Tesoreria/Guardar`, (route) => route.abort('internetdisconnected'));
    await crear(page).click();
    await expect(resumen.getByRole('listitem')).toHaveText(['No se pudo conectar con el servidor. Revisá tu conexión e intentá de nuevo.']);
    await expect(crear(page)).toBeEnabled();
    expect(guardados).toHaveLength(casos.length);
});

test('sin el select (no había cuentas activas), al guardar recarga la página', async ({ page }) => {
    const { guardados, cargas } = await montar(page, { sinCuentas: true });
    expect(cargas.cuenta).toBe(1);
    await page.getByRole('button', { name: 'Crear una cuenta' }).click();
    await nombre(page).fill('Caja administrativa');
    await crear(page).click();

    await expect.poll(() => cargas.cuenta).toBe(2);
    expect(guardados).toHaveLength(1);
});

test('sin el select y con la dirección de la pantalla: va ahí por GET, así un pago rechazado no se reenvía al recargar', async ({ page }) => {
    const { guardados, cargas } = await montar(page, { sinCuentas: true, volver: '/CuentaPorPagar/Pagar?proveedorId=3&returnUrl=%2FProveedor' });
    await page.getByRole('button', { name: 'Crear una cuenta' }).click();
    await nombre(page).fill('Caja administrativa');
    await crear(page).click();

    await expect.poll(() => cargas.idas).toEqual(['GET /CuentaPorPagar/Pagar?proveedorId=3&returnUrl=%2FProveedor']);
    expect(guardados).toHaveLength(1);
});

test('sin el select y con una dirección de otro sitio: no la sigue y recarga', async ({ page }) => {
    const { cargas } = await montar(page, { sinCuentas: true, volver: 'https://otro.example/CuentaPorPagar/Pagar' });
    await page.getByRole('button', { name: 'Crear una cuenta' }).click();
    await nombre(page).fill('Caja administrativa');
    await crear(page).click();

    await expect.poll(() => cargas.cuenta).toBe(2);
    expect(cargas.idas).toEqual([]);
    expect(page.url()).toBe(`${ORIGIN}/`);
});

test('con el parcial dos veces para el mismo select: un solo diálogo, y un envío por vez', async ({ page }) => {
    const { guardados } = await montar(page, { duplicado: true });
    expect(await page.locator('dialog').count()).toBe(1);

    await boton(page).nth(1).click();
    await expect(dialogo(page)).toBeVisible();
    await nombre(page).fill('Banco Ciudad');
    await crear(page).click();

    await expect(dialogo(page)).toBeHidden();
    await expect(select(page)).toHaveValue('77');
    expect(guardados).toHaveLength(1);
    expect(await select(page).locator('option', { hasText: 'Banco Ciudad' }).count()).toBe(1);
});

// ── Tanda 7: «Cuentas de pago» en «Pagos hechos» ────────────────────────────────────────────────────────────────────────────────

const lista = (page) => page.getByRole('dialog', { name: 'Cuentas de pago' });
const nuevaCuenta = (page) => page.getByRole('dialog', { name: 'Nueva cuenta de pago' });
const edicion = (page) => page.getByRole('dialog', { name: 'Editar la cuenta de pago' });

test('en «Cuentas de pago», «Nueva cuenta» se envía como una página, sin JSON, con la vuelta a la lista y un solo envío', async ({ page }) => {
    const { guardados } = await montarCuentas(page);
    await page.getByRole('button', { name: 'Cuentas de pago' }).click();
    await lista(page).getByRole('button', { name: 'Nueva cuenta' }).click();
    await expect(nuevaCuenta(page)).toBeVisible();
    await expect(nuevaCuenta(page).getByLabel('Nombre')).toBeFocused();

    // Sin datos no se envía: avisa lo que falta.
    await nuevaCuenta(page).getByRole('button', { name: 'Guardar' }).click();
    await expect(nuevaCuenta(page).locator('[data-tes-nueva-cuenta-resumen]').getByRole('listitem')).toHaveText(['Nombre: completalo.', 'Código: completalo.']);
    expect(guardados).toHaveLength(0);

    await nuevaCuenta(page).getByLabel('Nombre').fill('Caja chica');
    await expect(nuevaCuenta(page).getByLabel('Código')).toHaveValue('CAJA-CHICA');
    // Un segundo envío mientras el primero viaja no sale (el botón queda ocupado en el mismo evento): llega un solo POST.
    await page.evaluate(() => {
        const form = /** @type {HTMLFormElement} */ (document.querySelector('#tes-nueva-cuenta form'));
        form.addEventListener('submit', () => queueMicrotask(() => {
            form.requestSubmit();
        }), { once: true });
    });
    await nuevaCuenta(page).getByRole('button', { name: 'Guardar' }).click();
    await expect(page.getByText('Cuenta de pago creada.')).toBeVisible();

    expect(guardados).toHaveLength(1);
    const { cuerpo, encabezados } = guardados[0];
    expect(encabezados['x-requested-with']).toBeUndefined();
    expect(Object.fromEntries(cuerpo)).toEqual({
        __RequestVerificationToken: 'token-de-prueba', returnUrl: '/Tesoreria?desde=2026-11-01&hasta=2026-11-30&cuentas=lista', Activo: 'true',
        Nombre: 'Caja chica', Tipo: '3', Codigo: 'CAJA-CHICA',
    });
});

test('«Editar» abre encima de la lista con el código guardado, que el nombre no pisa; cancelar vuelve a lo guardado y a «Editar»', async ({ page }) => {
    const { guardados } = await montarCuentas(page, { abierta: true });
    await expect(lista(page)).toBeVisible();
    const editar = lista(page).getByRole('button', { name: 'Editar Banco Nación' });
    await editar.click();
    await expect(edicion(page)).toBeVisible();
    await expect(edicion(page).getByLabel('Nombre')).toBeFocused();
    await expect(edicion(page).getByText('Esta cuenta ya se usó en 2 pagos o adelantos.')).toBeVisible();

    await edicion(page).getByLabel('Nombre').fill('Banco Nación caja de ahorro');
    await expect(edicion(page).getByLabel('Código')).toHaveValue('BNA');
    await edicion(page).getByLabel('Activa').uncheck();
    await page.keyboard.press('Escape');
    await expect(edicion(page)).toBeHidden();
    await expect(lista(page)).toBeVisible();
    await expect(editar).toBeFocused();

    await editar.click();
    await expect(edicion(page).getByLabel('Nombre')).toHaveValue('Banco Nación');
    await expect(edicion(page).getByLabel('Activa')).toBeChecked();
    await edicion(page).getByLabel('Código').fill('');
    await edicion(page).getByLabel('Nombre').fill('Banco Nación cta cte');
    await expect(edicion(page).getByLabel('Código')).toHaveValue('BANCO-NACION-CTA-CTE'); // borrado, vuelve a sugerir
    await edicion(page).getByRole('button', { name: 'Cancelar' }).click();
    await expect(lista(page)).toBeVisible();
    await editar.click();
    await expect(edicion(page).getByLabel('Código')).toHaveValue('BNA');
    expect(guardados).toHaveLength(0);
});

test('un rechazo del servidor abre el diálogo con lo escrito y el foco en el error; al cerrarlo, la lista con el foco en su botón', async ({ page }) => {
    await montarCuentas(page, {
        abierta: true, rechazoNueva: { nombre: 'Repetida', codigo: 'BNA', error: 'Ya existe una cuenta de pago con el código BNA.' },
    });
    await expect(nuevaCuenta(page)).toBeVisible();
    // La lista se abre al cerrarlo: abiertas las dos sin un gesto de la persona, un Esc cerraría las dos (CloseWatcher).
    await expect(lista(page)).toBeHidden();
    const resumen = nuevaCuenta(page).locator('[data-tes-nueva-cuenta-resumen]');
    await expect(resumen).toBeFocused();
    await expect(nuevaCuenta(page).getByLabel('Nombre')).toHaveValue('Repetida');
    await expect(nuevaCuenta(page).getByLabel('Código')).toHaveAccessibleDescription(/Ya existe una cuenta de pago con el código BNA\./);
    // El código que vino escrito es de la persona: el nombre no lo reemplaza.
    await nuevaCuenta(page).getByLabel('Nombre').fill('Repetida otra');
    await expect(nuevaCuenta(page).getByLabel('Código')).toHaveValue('BNA');
    // Un solo diálogo de cada uno, aunque el script llegue varias veces.
    expect(await page.locator('#tes-nueva-cuenta').count()).toBe(1);

    await page.keyboard.press('Escape');
    await expect(nuevaCuenta(page)).toBeHidden();
    await expect(lista(page)).toBeVisible();
    await expect(lista(page).getByRole('button', { name: 'Nueva cuenta' })).toBeFocused();
    // Volver a abrirlo desde la lista no la reabre al cerrar: queda la lista, con el foco en «Nueva cuenta».
    await lista(page).getByRole('button', { name: 'Nueva cuenta' }).click();
    await expect(nuevaCuenta(page)).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(nuevaCuenta(page)).toBeHidden();
    await expect(lista(page)).toBeVisible();
    await expect(lista(page).getByRole('button', { name: 'Nueva cuenta' })).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(lista(page)).toBeHidden();
});

test('«Editar» pedido por la dirección (la página de antes) abre solo la edición; al cancelar queda la lista con el foco en «Editar»', async ({ page }) => {
    await montarCuentas(page, { abierta: true, editarAlCargar: true });
    await expect(edicion(page)).toBeVisible();
    await expect(lista(page)).toBeHidden();
    await expect(edicion(page).getByLabel('Nombre')).toBeFocused();
    await edicion(page).getByRole('button', { name: 'Cancelar' }).click();
    await expect(lista(page)).toBeVisible();
    await expect(lista(page).getByRole('button', { name: 'Editar Banco Nación' })).toBeFocused();
});

// Tanda 7: un rechazo dibuja lo escrito como valor de cada campo, así que form.reset() volvía a lo rechazado. Lo guardado viene aparte.
test('un rechazo al editar: «Cancelar» vuelve a lo guardado, no a lo rechazado', async ({ page }) => {
    await montarCuentas(page, {
        abierta: true,
        rechazoEditar: { nombre: 'Banco otro', codigo: 'EFE', tipo: 3, activo: false, error: 'Ya existe una cuenta de pago con el código EFE.' },
    });
    await expect(edicion(page)).toBeVisible();
    await expect(edicion(page).getByLabel('Nombre')).toHaveValue('Banco otro');
    await expect(edicion(page).getByLabel('Activa')).not.toBeChecked();
    await edicion(page).getByRole('button', { name: 'Cancelar' }).click();
    await expect(lista(page)).toBeVisible();

    await lista(page).getByRole('button', { name: 'Editar Banco Nación' }).click();
    await expect(edicion(page).getByLabel('Nombre')).toHaveValue('Banco Nación');
    await expect(edicion(page).getByLabel('Código')).toHaveValue('BNA');
    await expect(edicion(page).getByLabel('Cuenta bancaria')).toBeChecked();
    await expect(edicion(page).getByLabel('Activa')).toBeChecked();
    await expect(edicion(page).locator('[data-tes-nueva-cuenta-resumen]')).toHaveCount(0);
    await expect(edicion(page).getByLabel('Código')).not.toHaveAttribute('aria-invalid', 'true');
    // Y un segundo «Cancelar» sigue en lo guardado.
    await edicion(page).getByLabel('Nombre').fill('Otra cosa');
    await page.keyboard.press('Escape');
    await lista(page).getByRole('button', { name: 'Editar Banco Nación' }).click();
    await expect(edicion(page).getByLabel('Nombre')).toHaveValue('Banco Nación');
});

// Abierta al cargar, la lista no tiene quién la abrió: al cerrarla, el foco va a «Más» y no al cuerpo de la página (shared-ui.js).
test('la lista abierta al cargar: al cerrarla, el foco va a «Más»', async ({ page }) => {
    await montarCuentas(page, { abierta: true });
    await expect(lista(page)).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(lista(page)).toBeHidden();
    await expect(page.locator('#tes-mas-boton')).toBeFocused();

    // Abierta por un botón, el navegador devuelve el foco a ese botón y el atributo no lo cambia.
    await page.getByRole('button', { name: 'Cuentas de pago' }).click();
    await expect(lista(page)).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByRole('button', { name: 'Cuentas de pago' })).toBeFocused();
});
