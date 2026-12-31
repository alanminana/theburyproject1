// @ts-check
/**
 * Mora/FichaCliente — confirmación al activar, cancelar, marcar incumplido y registrar un pago de acuerdo, y al marcar
 * incumplida una promesa de pago.
 * Mora/ConfiguracionExpandida — mensajes junto al campo y opciones que dependen de otra.
 *
 * Sin app ni base: los <form> salen de Views/Mora/FichaCliente.cshtml (las expresiones Razor se reemplazan por valores
 * de muestra) y corren con el csp-actions.js, shared-ui.js y _ConfirmModal reales; los envíos se cuentan con page.route.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js mora-confirmaciones
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const leer = (rel) => fs.readFileSync(path.join(__dirname, '..', rel), 'utf8');
const PARTIAL = leer('Views/Shared/_ConfirmModal.cshtml').replace(/@\*[\s\S]*?\*@/g, '');
const VISTA = leer('Views/Mora/FichaCliente.cshtml');

const FORMULARIOS = VISTA.match(/<form\b[\s\S]*?<\/form>/g) || [];
const formulario = (marca) => {
    const hallados = FORMULARIOS.filter((f) => f.includes(marca));
    if (hallados.length !== 1) throw new Error(`Se esperaba un único formulario con "${marca}" y hay ${hallados.length}`);
    return hallados[0];
};

/** Resuelve el Razor de un formulario de acuerdo para el estado dado. */
function renderizar(razor, estado) {
    const valores = {
        'ac.AcuerdoId': '7',
        'p.AlertaId': '11',
        'p.MontoPrometido.ToString("C2")': '$ 5.000,00',
        'Model.ClienteId': '3',
        'ac.ProximoPagoPaso': '1',
        'ac.NumeroAcuerdo': 'ACU-1',
        'ac.MontoTotal.ToString("C2")': '$ 9.000,00',
        'ac.ProximoPagoConcepto': 'Cuota 1 del acuerdo',
        'ac.ProximoPagoPendiente.ToString("C2")': '$ 1.500,00',
        '((int)EstadoAcuerdo.Activo)': '2',
        '((int)EstadoAcuerdo.Cancelado)': '5',
        '((int)EstadoAcuerdo.Incumplido)': '4',
    };
    let html = razor
        .replace(/data-confirm="@\(ac\.Estado == EstadoAcuerdo\.Activo\s*\?\s*\$"([^"]*)"\s*:\s*\$"([^"]*)"\)"/,
            (_, activo, borrador) => `data-confirm="${(estado === 'Activo' ? activo : borrador).replace(/\{([^}]+)\}/g, '@$1')}"`)
        .replace(/asp-controller="Mora" asp-action="(\w+)" asp-route-returnUrl="@volverUrl"/g, 'action="/Mora/$1"')
        .replace('@Html.AntiForgeryToken()', '');
    for (const [expresion, valor] of Object.entries(valores).sort((a, b) => b[0].length - a[0].length)) {
        html = html.split(`@${expresion}`).join(valor);
    }
    const sinResolver = html.match(/@[A-Za-z(][^\s"<]*/);
    if (sinResolver) throw new Error(`Razor sin resolver en el formulario: ${sinResolver[0]}`);
    return html;
}

async function montar(page, razor, estado) {
    const envios = [];
    const errores = [];
    page.on('console', (m) => { if (m.type() === 'error') errores.push(m.text()); });
    page.on('pageerror', (e) => errores.push(e.message));
    const html = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><title>harness</title>
<link rel="icon" href="data:,"><link rel="stylesheet" href="/tailwind.css"></head><body class="bg-slate-950 text-slate-100">
${renderizar(razor, estado)}${PARTIAL}<script src="/csp-actions.js"></script><script src="/shared-ui.js"></script></body></html>`;

    await page.route(`${ORIGIN}/**`, async (route) => {
        const req = route.request();
        const url = new URL(req.url());
        if (url.pathname === '/tailwind.css') return route.fulfill({ contentType: 'text/css', body: leer('wwwroot/css/tailwind.css') });
        if (url.pathname.endsWith('.js')) return route.fulfill({ contentType: 'text/javascript', body: leer(`wwwroot/js${url.pathname}`) });
        if (url.pathname === '/') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8', body: html,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; style-src 'self' 'unsafe-inline'; img-src data:" },
            });
        }
        envios.push({ ruta: url.pathname, campos: Object.fromEntries(new URLSearchParams(req.postData() || '')) });
        // 204: el navegador no cambia de documento, así se puede seguir observando la página.
        return route.fulfill({ status: 204 });
    });
    await page.goto(`${ORIGIN}/`);
    return { envios, errores };
}

const dialogo = (page) => page.locator('#confirmModal');
const aceptar = (page) => page.locator('#confirmModalAction');
const asentar = (page) => page.waitForTimeout(250);

const CASOS = [
    {
        nombre: 'cancelar un acuerdo activo', marca: 'data-mora-acuerdo-cancelar', estado: 'Activo',
        boton: 'Cancelar', titulo: 'Cancelar acuerdo', rotulo: 'Sí, cancelar acuerdo', motivo: true,
        texto: '¿Cancelar el acuerdo ACU-1? No se puede reactivar. Las cuotas que cubre vuelven a cobrarse por el circuito normal y los pagos ya registrados no se anulan.',
        envio: { ruta: '/Mora/CambiarEstadoAcuerdo', campos: { acuerdoId: '7', clienteId: '3', estado: '5', motivo: 'Pedido del cliente' } },
    },
    {
        nombre: 'cancelar un borrador', marca: 'data-mora-acuerdo-cancelar', estado: 'Borrador',
        boton: 'Cancelar', titulo: 'Cancelar acuerdo', rotulo: 'Sí, cancelar acuerdo', motivo: true,
        texto: '¿Cancelar el borrador del acuerdo ACU-1? Después de cancelarlo no se puede activar.',
        envio: { ruta: '/Mora/CambiarEstadoAcuerdo', campos: { acuerdoId: '7', clienteId: '3', estado: '5', motivo: 'Pedido del cliente' } },
    },
    {
        nombre: 'marcar incumplido', marca: 'data-mora-acuerdo-incumplir', estado: 'Activo',
        boton: 'Marcar incumplido', titulo: 'Marcar acuerdo incumplido', rotulo: 'Marcar incumplido', motivo: true,
        texto: '¿Marcar como incumplido el acuerdo ACU-1? No se puede reactivar. Las cuotas que cubre vuelven a cobrarse por el circuito normal y los pagos ya registrados no se anulan.',
        envio: { ruta: '/Mora/CambiarEstadoAcuerdo', campos: { acuerdoId: '7', clienteId: '3', estado: '4', motivo: 'Pedido del cliente' } },
    },
    {
        nombre: 'registrar un pago', marca: 'data-mora-acuerdo-pago', estado: 'Activo',
        boton: 'Registrar pago', titulo: 'Registrar pago del acuerdo', rotulo: 'Registrar pago', motivo: false,
        texto: '¿Registrar este pago del acuerdo ACU-1? Cuota 1 del acuerdo, pendiente $ 1.500,00. El cobro se asienta en tu caja abierta con el medio de pago elegido (con su recargo o descuento, si tiene) y no hay una opción para anularlo.',
        // DEC-001 (2026-12-25): registrar un pago no es destructivo; la confirmación usa el tono principal.
        tono: 'primary',
        envio: { ruta: '/Mora/RegistrarPagoAcuerdo', campos: { acuerdoId: '7', clienteId: '3', pasoEsperado: '1', medioPago: 'Transferencia', comprobante: 'TR-99' } },
    },
    {
        // DEC-002 (2026-12-25): activar fija la deuda del acuerdo y no vuelve a borrador, así que pregunta antes.
        nombre: 'activar un borrador', marca: 'data-mora-acuerdo-activar', estado: 'Borrador',
        boton: 'Activar', titulo: 'Activar acuerdo', rotulo: 'Activar acuerdo', motivo: false, sinMedio: true, tono: 'primary',
        texto: '¿Activar el acuerdo ACU-1 por $ 9.000,00? Desde ahora la deuda que cubre queda fijada en el acuerdo y se cobra según su calendario. No vuelve a borrador: si algo cambia, habrá que cancelarlo y crear otro.',
        envio: { ruta: '/Mora/CambiarEstadoAcuerdo', campos: { acuerdoId: '7', clienteId: '3', estado: '2' } },
    },
    {
        // Rediseño de Clientes, tanda 1 (P-27): la promesa se borra de la alerta y no se puede deshacer, así que el tono es el de peligro.
        nombre: 'marcar una promesa incumplida', marca: 'data-mora-promesa-incumplida', estado: 'Activo',
        boton: 'Marcar incumplida', titulo: 'Marcar la promesa como incumplida', rotulo: 'Sí, marcar incumplida', motivo: false, sinMedio: true,
        texto: 'La promesa de $ 5.000,00 se quita de la alerta, que vuelve a gestión y sube de prioridad si todavía no era crítica. No se puede deshacer: si el cliente se vuelve a comprometer, registrá una promesa nueva.',
        envio: { ruta: '/Mora/MarcarPromesaIncumplida', campos: { alertaId: '11', clienteId: '3', observaciones: '' } },
    },
];

async function completar(page, caso) {
    if (caso.motivo) await page.locator('input[name="motivo"]').fill('Pedido del cliente');
    else if (caso.sinMedio) return;
    else {
        await page.locator('select[name="medioPago"]').selectOption('Transferencia');
        await page.locator('input[name="comprobante"]').fill('TR-99');
    }
}

for (const caso of CASOS) {
    test(`${caso.nombre}: pregunta antes, Escape no envía y aceptar envía una sola vez`, async ({ page }) => {
        const { envios, errores } = await montar(page, formulario(caso.marca), caso.estado);
        await completar(page, caso);
        const boton = page.getByRole('button', { name: caso.boton, exact: true });

        await boton.click();
        await expect(page.locator('#confirmModalLabel')).toHaveText(caso.titulo);
        await expect(page.locator('#confirmModalBody')).toHaveText(caso.texto);
        await expect(aceptar(page)).toHaveText(caso.rotulo);
        await expect(aceptar(page)).toHaveClass(caso.tono === 'primary' ? /btn-erp-primary/ : /btn-erp-danger--lleno/);
        await page.keyboard.press('Escape');
        await expect(dialogo(page)).toBeHidden();
        await expect(boton).toBeFocused();
        await asentar(page);
        expect(envios).toEqual([]);

        await boton.click();
        await aceptar(page).click();
        await expect.poll(() => envios.length).toBe(1);
        await asentar(page);
        expect(envios).toEqual([caso.envio]);
        expect(errores).toEqual([]);
    });
}

for (const caso of CASOS.filter((c) => c.motivo)) {
    test(`${caso.nombre}: sin motivo no pregunta ni envía`, async ({ page }) => {
        const { envios } = await montar(page, formulario(caso.marca), caso.estado);
        await page.getByRole('button', { name: caso.boton, exact: true }).click();
        await asentar(page);
        await expect(dialogo(page)).toBeHidden();
        await expect(page.locator('input[name="motivo"]')).toBeFocused();
        expect(envios).toEqual([]);
    });
}

test('registrar un pago: un segundo envío antes de la respuesta no registra dos veces', async ({ page }) => {
    const caso = CASOS.find((c) => c.marca === 'data-mora-acuerdo-pago');
    const { envios } = await montar(page, formulario(caso.marca), caso.estado);
    await completar(page, caso);
    await page.getByRole('button', { name: caso.boton, exact: true }).click();
    await aceptar(page).click();
    await expect.poll(() => envios.length).toBe(1);
    await expect(page.getByRole('button', { name: caso.boton, exact: true })).toBeDisabled();

    await page.evaluate(() => /** @type {HTMLFormElement} */ (document.querySelector('[data-mora-acuerdo-pago]')).requestSubmit());
    if (await dialogo(page).isVisible()) await aceptar(page).click();
    await asentar(page);
    expect(envios.length).toBe(1);
});

// Backlog residual (DEF-05): `.input-erp` fija 44px de alto y recortaba los textarea de la ficha.
test('los textarea de la ficha respetan sus filas y no quedan recortados', async ({ page }) => {
    const areas = VISTA.match(/<textarea\b[^>]*input-erp[^>]*><\/textarea>/g) || [];
    expect(areas).toHaveLength(3);
    await page.setContent(`<!doctype html><body>${areas.join('')}</body>`);
    for (const hoja of ['tailwind.css', 'shared-components.css', 'mora-clientes.css']) {
        await page.addStyleTag({ path: path.join(__dirname, '..', 'wwwroot', 'css', hoja) });
    }
    const medidas = await page.locator('textarea').evaluateAll((lista) => lista.map((t) => {
        const area = /** @type {HTMLTextAreaElement} */ (t);
        area.value = 'uno\ndos';
        return { alto: area.getBoundingClientRect().height, sobrante: area.scrollHeight - area.clientHeight };
    }));
    for (const { alto, sobrante } of medidas) {
        expect(alto).toBeGreaterThanOrEqual(70);
        expect(sobrante).toBeLessThanOrEqual(0);
    }
});

/** El formulario real de Configuración → Mora, sin app: los bloques Razor condicionales (rechazo del servidor, enlaces por permiso) no se dibujan. */
function formularioConfiguracion(valores) {
    const vista = leer('Views/Mora/ConfiguracionExpandida.cshtml');
    return vista.slice(vista.indexOf('<form'), vista.indexOf('</form>') + 7)
        .replace(/@if \(.*\)\s*\{[\s\S]*?\n\s*\}/g, '')
        .replace(/<partial name="[^"]*_BarraGuardado[^>]*\/>/, leer('Views/ConfiguracionCliente/_BarraGuardado.cshtml').replace(/^@model.*|@\*[\s\S]*?\*@/gm, '').replace('@Model', 'Guardar cambios'))
        .replace(/<partial[^>]*\/>/g, '')
        .replace(/<form [^>]*>/, '<form action="/guardar" method="post" class="cfg-formulario" data-cfg-form data-cfg-rechazado="no">')
        .replace(/<label asp-for="(\w+)"/g, '<label for="$1"')
        .replace(/<span asp-validation-for="(\w+)" class="/g, '<span class="field-validation-valid ')
        .replace(/<input ([^>]*)asp-for="(\w+)"/g, (_, antes, campo) => `<input ${antes}id="${campo}" name="${campo}" ${valores[campo] === true ? 'checked' : `value="${valores[campo] ?? ''}"`}`);
}

// I-18: sin errores no se ve ningún mensaje; con un valor fuera de rango el motivo va junto al campo, no se envía y lo escrito queda.
test('Configuración de mora: el resumen de validación solo se ve cuando hay errores', async ({ page }) => {
    let envios = 0;
    await page.route(`${ORIGIN}/**`, (route) => {
        if (route.request().method() === 'POST') envios += 1;
        const css = ['palette', 'erp-legible', 'configuracion-general', 'configuracion-creditos'].map((n) => leer(`wwwroot/css/${n}.css`)).join('\n');
        const form = formularioConfiguracion({ DiasGracia: '3', DiasGraciaIncumplimientoAcuerdo: '3', HoraEjecucionDiaria: '08:00', ProcesoAutomaticoActivo: true });
        return route.fulfill({
            contentType: 'text/html; charset=utf-8',
            body: `<!doctype html><html lang="es"><head><style>${css}</style></head><body><div class="erp-legible cfg-page">${form}</div>
                <script>${leer('wwwroot/js/configuracion-general.js')}</script><script>${leer('wwwroot/js/credito-personal-config.js')}</script></body></html>`,
        });
    });
    await page.goto(`${ORIGIN}/mora`);
    const mensajes = page.locator('.erp-campo__error').filter({ visible: true });
    await expect(mensajes).toHaveCount(0);

    // Lo que depende de una opción apagada no se ve, pero sigue en el formulario: apagarla no borra lo guardado.
    await expect(page.locator('#HoraEjecucionDiaria')).toBeVisible();
    await expect(page.locator('#ImpactarScorePorMora')).toBeHidden();
    await page.getByRole('switch', { name: 'Además de avisar, actualizar cuotas y puntajes' }).check();
    await expect(page.getByRole('checkbox', { name: 'Recalcular el puntaje de los clientes en mora' })).toBeVisible();

    const dias = page.getByRole('spinbutton', { name: 'Contar una cuota en mora después de' });
    await dias.fill('95');
    await page.getByRole('button', { name: 'Guardar cambios' }).click();
    await expect(mensajes).toHaveText(['El máximo es 90 días.']);
    await expect(dias).toBeFocused();
    await expect(dias).toHaveValue('95');
    expect(envios).toBe(0);

    await dias.fill('5');
    await expect(mensajes).toHaveCount(0);
    await expect(page.locator('[data-cfg-estado]')).toHaveText('Hay cambios sin guardar');
    await page.getByRole('button', { name: 'Guardar cambios' }).click();
    await expect.poll(() => envios).toBe(1);
});
