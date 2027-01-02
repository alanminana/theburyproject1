// @ts-check
/**
 * «+ Crear otra cuenta» (S-03, P-08): desde el pago o el adelanto se crea una cuenta de pago (origen de fondos) en un diálogo, sin
 * salir, y queda elegida. El diálogo llega en un <template> y se copia al final de <body> (el botón está dentro del formulario del
 * pago); lo abre y lo cierra shared-ui.js. El código se sugiere a partir del nombre hasta que la persona lo escribe. Al guardar:
 * la cuenta se agrega arriba del select, queda elegida, el select avisa con change, el diálogo se cierra, el foco vuelve al select y
 * se anuncia; sin el select (no había cuentas), va a la pantalla por GET (o recarga, si no la tiene). Un rechazo muestra cada error junto a su campo y todos arriba.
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
                    <p>De dónde sale el dinero: efectivo administrativo, una cuenta bancaria… Queda guardada en Tesorería y elegida acá. No es una caja de ventas.</p>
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
                   <label for="OrigenFondosId">Origen de los fondos</label>
                   <select id="OrigenFondosId" name="OrigenFondosId" required class="select-erp">
                       <option value="">Elegí un origen…</option>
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
        .toEqual(['Elegí un origen…', 'Banco Nación', 'Caja administrativa', 'Banco Provincia']);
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
                    Codigo: ['Ya existe un origen de fondos con el código BNA.'],
                    '': ['Otro usuario modificó este origen de fondos. Recargá la pantalla e intentá nuevamente.'],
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
        'Ya existe un origen de fondos con el código BNA.',
        'Otro usuario modificó este origen de fondos. Recargá la pantalla e intentá nuevamente.',
    ]);
    await expect(codigo(page)).toHaveAttribute('aria-invalid', 'true');
    await expect(codigo(page)).toHaveAccessibleDescription(/Ya existe un origen de fondos con el código BNA\./);
    await expect(nombre(page)).not.toHaveAttribute('aria-invalid', 'true');
    await expect(dialogo(page)).toBeVisible();
    await expect(select(page)).toHaveValue('');
    await expect(crear(page)).toBeEnabled();

    // El enlace lleva al campo; al corregirlo, su error deja de mostrarse.
    await resumen.getByRole('link', { name: 'Ya existe un origen de fondos con el código BNA.' }).click();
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
