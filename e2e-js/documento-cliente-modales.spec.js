// @ts-check
/**
 * Diálogos de DocumentoCliente: JS real (documento-*.js + confirmador global) sobre marcado sintético con los mismos
 * ids y data-* que las vistas. El último test fija ese contrato leyendo las vistas.
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const ORIGIN = 'http://documento.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
const SCRIPTS = ['csp-actions.js', 'shared-ui.js', 'documento-module.js', 'documento-index.js', 'documento-upload-modal.js'];
const opciones = '<option value=""></option><option value="1">Uno</option><option value="2">Dos</option>';

const CUERPO = `
<table><tbody><tr data-documento-abrir-cliente="1"><td id="celda">Ana</td>
  <td><button type="button" data-documento-abrir-cliente="1">Ver documentos</button></td></tr></tbody></table>
<button type="button" data-documento-open-upload>Subir</button>
<dialog id="modal-cliente-1" class="documento-dialog documento-dialog--ancho" aria-label="Documentos de Ana">
  <div class="documento-dialog__panel">
    <button type="button" data-documento-cerrar autofocus>Cerrar</button>
    <button type="button" data-documento-replace data-documento-replace-id="7" data-documento-replace-nombre="dni.pdf"
            data-documento-replace-cliente="1" data-documento-replace-tipo="2">Reemplazar</button>
    <form method="post" action="/DocumentoCliente/Delete/7" data-confirm-message="¿Eliminar?" data-prevent-double-submit>
      <button type="submit">Eliminar</button></form>
  </div>
</dialog>
<dialog id="modal-upload-documento" class="documento-dialog" aria-labelledby="modal-upload-titulo">
  <div class="documento-dialog__panel">
    <span id="modal-upload-titulo-breadcrumb"></span><h2 id="modal-upload-titulo">Subir</h2>
    <button type="button" data-documento-cerrar>Cerrar carga</button>
    <form method="post" action="/DocumentoCliente/Upload" enctype="multipart/form-data" id="form-upload-modal" data-prevent-double-submit>
      <input type="hidden" id="modal-upload-replaceId" name="DocumentoAReemplazarId">
      <input type="hidden" id="modal-upload-reemplazar" name="ReemplazarExistente">
      <div id="modal-upload-validation" class="hidden"><p id="modal-upload-validation-text"></p></div>
      <div id="modal-upload-reemplazo-aviso" class="hidden"><strong id="modal-upload-reemplazo-nombre"></strong></div>
      <select name="ClienteId" id="modal-upload-clienteId" aria-label="Cliente" autofocus>${opciones}</select>
      <select name="TipoDocumento" id="modal-upload-tipoDocumento" aria-label="Tipo">${opciones}</select>
      <div id="modal-dropZone" class="documento-dropzone"><input type="file" name="Archivo" id="modal-archivoInput" aria-label="Archivo">
        <div id="modal-dropZoneContent">Elegir</div>
        <div id="modal-filePreview" class="hidden"><p id="modal-fileName"></p><p id="modal-fileSize"></p></div></div>
      <button type="submit" id="btn-submit-upload-modal"><span id="btn-submit-upload-label">Subir</span></button>
    </form>
  </div>
</dialog>`;

async function montar(page, cuerpo = CUERPO, scripts = SCRIPTS) {
    const posts = [];
    const datos = [];
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/css/tailwind.css"><link rel="stylesheet" href="/css/documentocliente-module.css"></head>
<body>${cuerpo}${PARTIAL}${scripts.map((s) => `<script src="/js/${s}"></script>`).join('')}</body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const { pathname } = new URL(req.url());
        if (req.method() === 'POST') {
            posts.push(pathname);
            datos.push(Object.fromEntries(new URLSearchParams(req.postData() || '')));
            // 204 demorado: el documento no cambia y se puede insistir mientras "responde".
            await new Promise((resolve) => setTimeout(resolve, 600));
            return route.fulfill({ status: 204 });
        }
        if (pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        return route.fulfill({
            contentType: pathname.endsWith('.css') ? 'text/css' : 'text/javascript', body: leer(`wwwroot${pathname}`),
        });
    });
    await page.goto(`${ORIGIN}/`);
    return { posts, datos, errores };
}

const cliente = (page) => page.locator('#modal-cliente-1');
const carga = (page) => page.locator('#modal-upload-documento');
const ver = (page) => page.getByRole('button', { name: 'Ver documentos' });
const archivo = (bytes) => ({ name: 'a.pdf', mimeType: 'application/pdf', buffer: Buffer.alloc(bytes) });

test('abrir con teclado mete el foco en el diálogo y Esc lo devuelve', async ({ page }) => {
    const { errores } = await montar(page);
    await ver(page).press('Enter');
    await expect(cliente(page)).toBeVisible();
    await expect(cliente(page).getByRole('button', { name: 'Cerrar' })).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(cliente(page)).toBeHidden();
    await expect(ver(page)).toBeFocused();
    expect(errores).toEqual([]);
});

test('la fila abre con el mouse, el doble click no lo cierra y el fondo sí', async ({ page }) => {
    await montar(page);
    await page.locator('#celda').dblclick();
    await expect(cliente(page)).toBeVisible();
    await page.mouse.click(5, 5);
    await expect(cliente(page)).toBeHidden();
    await expect(ver(page)).toBeFocused();
});

test('reemplazar precarga cliente y tipo; Esc cierra solo la carga', async ({ page }) => {
    await montar(page);
    await ver(page).press('Enter');
    const reemplazar = cliente(page).getByRole('button', { name: 'Reemplazar' });
    await reemplazar.press('Enter');
    await expect(carga(page)).toBeVisible();
    await expect(page.locator('#modal-upload-clienteId')).toHaveValue('1');
    await expect(page.locator('#modal-upload-tipoDocumento')).toHaveValue('2');
    await expect(page.locator('#modal-upload-reemplazar')).toHaveValue('true');
    // Cliente fijo y foco en lo que falta elegir.
    await expect(page.locator('#modal-upload-clienteId option[value="2"]')).toBeDisabled();
    await expect(page.locator('#modal-archivoInput')).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(carga(page)).toBeHidden();
    await expect(cliente(page)).toBeVisible();
    await expect(reemplazar).toBeFocused();
    // Una carga nueva posterior no hereda el cliente del reemplazo.
    await page.keyboard.press('Escape');
    await page.getByRole('button', { name: 'Subir', exact: true }).first().click();
    await expect(page.locator('#modal-upload-clienteId')).toHaveValue('');
});

test('el confirmador global queda encima: cancelar no envía y aceptar envía una vez', async ({ page }) => {
    const { posts } = await montar(page);
    await ver(page).press('Enter');
    const eliminar = cliente(page).getByRole('button', { name: 'Eliminar' });
    await eliminar.press('Enter'); // WebKit no enfoca botones con el mouse
    await expect(page.locator('#confirmModal')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.locator('#confirmModal')).toBeHidden();
    await expect(cliente(page)).toBeVisible();
    expect(posts).toEqual([]);
    await expect(eliminar).toBeEnabled();
    await expect(eliminar).toBeFocused();

    await eliminar.click();
    await page.locator('#confirmModalAction').click();
    await expect.poll(() => posts).toEqual(['/DocumentoCliente/Delete/7']);
});

test('carga: datos faltantes, archivo vacío o mayor a 5 MB no se envían', async ({ page }) => {
    const { posts } = await montar(page);
    await page.getByRole('button', { name: 'Subir', exact: true }).first().click();
    const enviar = page.locator('#btn-submit-upload-modal');
    const aviso = page.locator('#modal-upload-validation-text');
    await enviar.click();
    await expect(aviso).toContainText('El cliente es obligatorio');
    await expect(page.locator('#modal-upload-clienteId')).toBeFocused();

    await page.selectOption('#modal-upload-clienteId', '1');
    await page.selectOption('#modal-upload-tipoDocumento', '1');
    // El último caso es lo que entra al arrastrar: saltea el accept del input.
    for (const [bytes, texto, nombre] of /** @type {const} */ ([[0, 'vacío', 'a.pdf'], [5 * 1024 * 1024 + 1, '5 MB', 'a.pdf'], [10, 'Formato no permitido', 'a.exe']])) {
        await page.setInputFiles('#modal-archivoInput', { ...archivo(bytes), name: nombre });
        await enviar.click();
        await expect(aviso).toContainText(texto);
        await expect(page.locator('#modal-archivoInput')).toHaveAttribute('aria-invalid', 'true');
    }
    expect(posts).toEqual([]);
});

test('carga válida con respuesta demorada: un solo POST', async ({ page }) => {
    const { posts, errores } = await montar(page);
    await page.getByRole('button', { name: 'Subir', exact: true }).first().click();
    await page.selectOption('#modal-upload-clienteId', '1');
    await page.selectOption('#modal-upload-tipoDocumento', '1');
    await page.setInputFiles('#modal-archivoInput', archivo(10));
    const enviar = page.locator('#btn-submit-upload-modal');
    await enviar.click({ noWaitAfter: true });
    await expect(enviar).toBeDisabled();
    await enviar.click({ force: true, noWaitAfter: true });
    await page.keyboard.press('Enter');
    await expect(page.locator('#btn-submit-upload-label')).toHaveText('Subiendo...');
    await page.waitForTimeout(800);
    expect(posts).toEqual(['/DocumentoCliente/Upload']);
    expect(errores).toEqual([]);
});

// El evento sintético no dispara el cierre nativo: es el caso de WebKit con un <select> enfocado.
test('Esc cierra el diálogo del módulo aunque el navegador no dispare cancel', async ({ page }) => {
    await montar(page);
    await page.getByRole('button', { name: 'Subir', exact: true }).first().click();
    await expect(page.locator('#modal-upload-clienteId')).toBeFocused();
    await page.locator('#modal-upload-clienteId').dispatchEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    await expect(carga(page)).toBeHidden();
});

test('entre 900 y 1279 las tablas plana y del diálogo no desplazan en horizontal', async ({ page }) => {
    await montar(page);
    const celdas = ['Documento', 'Archivo', 'Fecha carga', 'Vencimiento', 'Estado', 'Acciones']
        .map((t) => `<td class="px-4 py-3" data-label="${t}"><span style="white-space:nowrap">Recibo de Sueldo 01/01</span></td>`).join('');
    await page.evaluate((fila) => {
        document.body.insertAdjacentHTML('afterbegin', `<div class="documento-page">${['flat', 'modal'].map((v) =>
            `<div class="caja" style="width:692px;overflow-x:auto"><table class="documento-responsive-table documento-responsive-table--${v} documento-responsive-table--cards w-full"><tbody><tr>${fila}</tr></tbody></table></div>`).join('')}</div>`);
    }, celdas);
    for (const width of [900, 1024, 1279]) {
        await page.setViewportSize({ width, height: 800 });
        const sobra = await page.locator('.caja').evaluateAll((cajas) => cajas.map((c) => c.scrollWidth - c.clientWidth));
        expect(sobra, `a ${width}px`).toEqual([0, 0]);
    }
});

test('las vistas usan <dialog> nativo, sin scripts inline y con anti doble envío en cada POST', () => {
    const vistas = ['Index_tw', 'Details_tw', 'Upload_tw', '_DocumentoFila'].map((v) => leer(`Views/DocumentoCliente/${v}.cshtml`));
    for (const html of vistas) {
        expect(html).not.toMatch(/role="dialog"|aria-modal|<script>/);
        const posts = html.match(/<form[^>]*method="post"[^>]*>/g) || [];
        for (const form of posts) expect(form).toContain('data-prevent-double-submit');
    }
    expect(vistas[0]).toContain('<dialog id="modal-cliente-@grupo.ClienteId"');
    expect(vistas[0]).toContain('<dialog id="modal-upload-documento"');
    // P-27: verificar pide confirmación en el detalle y en la fila (listado y diálogo por cliente), con tono primary.
    for (const html of [vistas[1], vistas[3]]) {
        expect(html).toMatch(/<form asp-action="Verificar"[^>]*data-confirm="@Model\.AvisoAlVerificar"\s+data-confirm-title="Verificar el documento"\s+data-confirm-label="Sí, verificar el documento"\s+data-confirm-tone="primary"\s+data-prevent-double-submit>/);
    }
    // Si se llegó desde una venta, el «‹ Volver a …» común del listado (ViewData["Volver"], Shared/_Volver) vuelve a ella.
    expect(vistas[0]).toMatch(/Url\.Action\("Details", "Venta", new \{ id = returnToVentaId \}\)!?, "Volver a la venta"\)/);
    expect(vistas[0]).toContain('<partial name="_Volver" />');
});

// Rechazar desde la fila: botón de _DocumentoFila y diálogo de Index_tw, los dos reales.
const BOTON_RECHAZAR = /<button\b(?:(?!<button\b)[\s\S])*?data-documento-rechazar=[\s\S]*?<\/button>/.exec(leer('Views/DocumentoCliente/_DocumentoFila.cshtml'))?.[0] ?? '';
const DIALOGO_RECHAZO = (/<dialog id="modal-rechazar-documento"[\s\S]*?<\/dialog>/.exec(leer('Views/DocumentoCliente/Index_tw.cshtml'))?.[0] ?? '')
    .replace('asp-action="Rechazar"', 'action="/DocumentoCliente/Rechazar"');
const botonRechazar = (id, nombre) => BOTON_RECHAZAR
    .replace(/@Url\.Action\("Rechazar", new \{[^}]*\}\)/, `/DocumentoCliente/Rechazar/${id}?returnUrl=%2F`)
    .replace('"@Model.TipoDocumentoNombre (@Model.NombreArchivo)"', `"${nombre}"`).replace('@Model.TipoDocumentoNombre"', `${nombre}"`);

test('rechazar desde la fila: motivo obligatorio, una sola vez y sobre el documento elegido', async ({ page }) => {
    expect(BOTON_RECHAZAR).not.toBe('');
    expect(DIALOGO_RECHAZO).not.toBe('');
    const { posts, datos, errores } = await montar(page, CUERPO.replace('autofocus>Cerrar</button>',
        `autofocus>Cerrar</button>${botonRechazar(7, 'DNI (dni.pdf)')}${botonRechazar(8, 'Recibo <b>(r.jpg)')}`) + DIALOGO_RECHAZO);
    const rechazo = page.getByRole('dialog', { name: 'Rechazar documento' });
    const motivo = rechazo.getByLabel('Motivo del rechazo');
    const enviar = rechazo.getByRole('button', { name: 'Rechazar', exact: true });
    await ver(page).press('Enter');
    const fila = (nombre) => cliente(page).getByRole('button', { name: `Rechazar ${nombre}` });

    // Cada salida cierra solo el rechazo, devuelve el foco y no deja el motivo para el próximo documento.
    for (const salir of [() => page.keyboard.press('Escape'), () => rechazo.getByRole('button', { name: 'Cancelar' }).press('Enter'),
        () => rechazo.getByRole('button', { name: 'Cerrar' }).press('Enter')]) {
        await fila('DNI').press('Enter');
        await expect(motivo).toBeFocused();
        await expect(motivo).toHaveValue('');
        await motivo.fill('motivo descartado');
        await salir();
        await expect(rechazo).toBeHidden();
        await expect(cliente(page)).toBeVisible();
        await expect(fila('DNI')).toBeFocused();
    }

    await fila('Recibo').press('Enter');
    await expect(rechazo).toContainText('Se va a rechazar: Recibo <b>(r.jpg)');
    await enviar.click();
    await motivo.fill('   '); // "required" lo acepta
    await enviar.click();
    await expect(motivo).toHaveJSProperty('validity.valid', false);
    expect(posts).toEqual([]);
    await motivo.fill('Foto ilegible');
    await enviar.dblclick({ noWaitAfter: true });
    await page.waitForTimeout(800);
    expect(posts).toEqual(['/DocumentoCliente/Rechazar/8']);
    expect(datos).toEqual([{ motivo: 'Foto ilegible' }]);
    expect(errores).toEqual([]);
});

// Ficha del cliente: modal y formulario reales de Cliente/Details_tw con cliente-details.js.
const FICHA = leer('Views/Cliente/Details_tw.cshtml');
const MODAL_RECHAZO = /<div id="rejectDocModal"[\s\S]*?(?=<div id="uploadDocModal")/.exec(FICHA)?.[0] ?? '';
const FORM_RECHAZO = (/<form [^>]*data-cliente-reject-form>[\s\S]*?<\/form>/.exec(FICHA)?.[0] ?? '').replace('@Html.AntiForgeryToken()', '');
const filaRechazo = (id) => FORM_RECHAZO.replace(/asp-controller="DocumentoCliente".*? method=/, `action="/DocumentoCliente/Rechazar/${id}" aria-label="doc ${id}" method=`);
const montarFicha = (page) => montar(page, `${filaRechazo(7)}${filaRechazo(8)}${MODAL_RECHAZO}`, ['csp-actions.js', 'shared-ui.js', 'modal-form-base.js', 'cliente-details.js']);

test('ficha del cliente: «Confirmar rechazo» envía una sola vez el documento elegido, con su motivo', async ({ page }) => {
    expect(MODAL_RECHAZO).toContain('rejectDocModalConfirmBtn');
    const { posts, datos, errores } = await montarFicha(page);
    const rechazar = (id) => page.getByRole('form', { name: `doc ${id}` }).getByRole('button');
    const modal = page.locator('#rejectDocModal');
    const confirmar = page.locator('#rejectDocModalConfirmBtn');

    // Abrir y cancelar con cada salida no envía, y no deja pendiente el documento equivocado.
    for (const salir of [() => page.keyboard.press('Escape'), () => page.locator('#rejectDocModalCancelBtn').click()]) {
        await rechazar(7).click();
        await expect(page.locator('#rejectDocMotivo')).toBeFocused();
        await page.locator('#rejectDocMotivo').fill('motivo descartado');
        await salir();
        await expect(modal).toBeHidden();
    }

    await rechazar(8).click();
    await confirmar.click();
    await expect(page.locator('#rejectDocMotivoError')).toBeVisible();
    expect(posts).toEqual([]);
    await page.locator('#rejectDocMotivo').fill('  Foto ilegible  ');
    await confirmar.dblclick({ noWaitAfter: true });
    await expect(modal).toBeHidden();
    await page.waitForTimeout(800);
    expect(posts).toEqual(['/DocumentoCliente/Rechazar/8']);
    expect(datos).toEqual([{ motivo: 'Foto ilegible' }]);
    expect(errores).toEqual([]);
});

// DEF-003 / N-30 del requerimiento maestro (2026-12-25): el panel de rechazo no es un <dialog>; TheBury.capaModal
// (modal-form-base.js) deja inerte el resto y devuelve el foco al botón que lo abrió.
test('ficha del cliente: el rechazo deja inerte el fondo y al cerrarlo el foco vuelve al botón que lo abrió', async ({ page }) => {
    const { posts, errores } = await montarFicha(page);
    // Por CSS y no por rol: lo inerte sale del árbol de accesibilidad.
    const fila = (id) => page.locator(`form[aria-label="doc ${id}"]`);
    const salidas = [
        () => page.keyboard.press('Escape'),
        () => page.locator('#rejectDocModalCancelBtn').click(),
        () => page.locator('#rejectDocModalClose').click(),
    ];
    for (const salir of salidas) {
        await fila(8).locator('button').click();
        await expect(page.locator('#rejectDocMotivo')).toBeFocused();
        await expect(fila(7)).toHaveJSProperty('inert', true);
        await expect(fila(8)).toHaveJSProperty('inert', true);
        await salir();
        await expect(page.locator('#rejectDocModal')).toBeHidden();
        await expect(fila(8).locator('button')).toBeFocused();
        await expect(fila(7)).toHaveJSProperty('inert', false);
        await expect(fila(8)).toHaveJSProperty('inert', false);
    }
    expect(posts).toEqual([]);
    expect(errores).toEqual([]);
});

// Subir documento (pantalla completa): marcado real de Upload_tw tal como lo devuelve el servidor tras rechazar el archivo.
const SUBIR = leer('Views/DocumentoCliente/Upload_tw.cshtml').replace(/@\*[\s\S]*?\*@/g, '').replace(/\r\n/g, '\n');
const MENSAJE = 'El contenido del archivo no coincide con su extensión';
function campoArchivo() {
    const inicio = SUBIR.indexOf('<label for="archivoInput"');
    return SUBIR.slice(inicio, SUBIR.indexOf('<label asp-for="FechaVencimiento"', inicio)).replace(/\s*<\/div>\s*<div>\s*$/, '')
        .replace('asp-for="Archivo"', 'name="Archivo"')
        .replace('asp-validation-for="Archivo"', 'data-valmsg-for="Archivo"').replace(/(data-valmsg-for[^>]*class=")([^>]*>)/, `$1field-validation-error $2${MENSAJE}`)
        .replace(/="@archivoInvalido"/, '').replace(/@\(archivoInvalido \? "([^"]*)" : null\)/g, '$1');
}

test('subir documento: el error del servidor se ve una sola vez, con foco, y el del navegador lo reemplaza', async ({ page }) => {
    const { posts, errores } = await montar(page,
        `<form id="uploadForm" data-documento-upload-form method="post" action="/DocumentoCliente/Upload">${campoArchivo()}<button>Subir</button></form>`,
        ['csp-actions.js', 'shared-ui.js', 'documento-module.js', 'documento-upload.js']);
    const archivo = page.locator('#archivoInput');
    await expect(archivo).toBeFocused();
    await expect(archivo).toHaveAccessibleDescription(MENSAJE);
    await expect(archivo).toHaveAttribute('aria-invalid', 'true');
    const avisos = () => page.locator('#uploadForm .field-validation-error').filter({ visible: true }).allInnerTexts();
    expect(await avisos()).toEqual([MENSAJE]);
    // El aviso va antes de la zona: al enfocarla en un teléfono, lo que sigue queda fuera de la vista.
    expect(await page.evaluate(() => Boolean(document.getElementById('archivoInput-error')
        .compareDocumentPosition(document.getElementById('dropZone')) & Node.DOCUMENT_POSITION_FOLLOWING))).toBe(true);

    await archivo.setInputFiles({ name: 'nota.txt', mimeType: 'text/plain', buffer: Buffer.from('hola') });
    expect(await avisos()).toEqual(['Formato no permitido: usá PDF, JPG o PNG']);
    await archivo.setInputFiles({ name: 'dni.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4') });
    expect(await avisos()).toEqual([]);
    expect(posts).toEqual([]);
    expect(errores).toEqual([]);
});

test('subir documento: el mensaje de TempData no se repite si el formulario ya lo muestra', () => {
    // El controlador deja el mismo texto en TempData y en ModelState.
    expect(SUBIR.match(/TempData\["Error"\]/g)).toHaveLength(1);
    expect(SUBIR).toMatch(/avisoYaEnFormulario = ViewData\.ModelState\.Values\.SelectMany\(v => v\.Errors\)\.Any\(e => e\.ErrorMessage == avisoError\)/);
    expect(SUBIR).toMatch(/@if \(!string\.IsNullOrEmpty\(avisoError\) && !avisoYaEnFormulario\)\s*\{\s*<div class="toast-msg/);
    // El resumen del formulario no se cierra solo y recibe el foco al volver con un error general.
    expect(SUBIR).toMatch(/asp-validation-summary="ModelOnly" role="alert" tabindex="-1" autofocus="@resumenInvalido"/);
});

test('listado y detalle: los avisos van antes del contenido, a la vista en un teléfono', () => {
    // Se desvanecen a los 5 s (shared-ui.js): debajo de los filtros o del encabezado desaparecían sin que nadie los viera.
    for (const [vista, contenido] of [['Index_tw', '<form id="filterForm"'], ['Details_tw', '<section class="card-erp-panel-padded">']]) {
        const marcado = leer(`Views/DocumentoCliente/${vista}.cshtml`);
        const avisos = [...marcado.matchAll(/class="toast-msg/g)].map((m) => m.index);
        expect(avisos.length).toBeGreaterThanOrEqual(2);
        expect(marcado.indexOf(contenido)).toBeGreaterThan(Math.max(...avisos));
    }
});
