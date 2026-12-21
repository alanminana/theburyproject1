// @ts-check
/**
 * PUN-ML8 — UI administrativa de ConfiguracionPunitorio (sección «Recargo por atraso», #s7 de
 * /ConfiguracionPago/CreditoPersonal). Se cambia en un diálogo (#m-punitorio) con su propio formulario.
 *
 * Requiere la app corriendo (dotnet run) y $env:E2E_USER / $env:E2E_PASS con acceso
 * a configuracion.view + configuracion.viewpunitorio + configuracion.managepunitorio +
 * configuracion.retroactivepunitorio (SuperAdmin los tiene todos automáticamente).
 *
 * La matriz de denegación por permiso específico (sin viewpunitorio / sin managepunitorio /
 * sin retroactivepunitorio) está cubierta exhaustivamente por HTTP real en
 * TheBuryProyect.Tests/Integration/ConfiguracionPunitorioHttpTests.cs — acá solo se
 * verifica, en el navegador real, que la sección no aparece si la sesión activa no tiene
 * "configuracion.viewpunitorio" (best-effort: si la sesión de QA sí lo tiene, el test se
 * salta explícitamente en vez de fallar).
 */
const { test, expect } = require('playwright/test');

const CREDITO_PERSONAL_URL = '/ConfiguracionPago/CreditoPersonal';

const VIEWPORTS = [
    { name: '360x740', width: 360, height: 740 },
    { name: '768x1024', width: 768, height: 1024 },
    { name: '1366x768', width: 1366, height: 768 },
];

test.use({ storageState: 'e2e/.auth/user.json' });

async function gotoPunitorios(page) {
    await page.goto(`${CREDITO_PERSONAL_URL}#s7`, { waitUntil: 'domcontentloaded' });
    await expect(page).not.toHaveURL(/Identity\/Account\/Login/);
}

/** Abre el diálogo «Cambiar el recargo por atraso» y devuelve su formulario. */
async function abrirCambio(page) {
    await page.locator('#s7 [data-dialogo-abrir="m-punitorio"]').click();
    const form = page.locator('#punitorio-form');
    await expect(form).toBeVisible();
    return form;
}

async function completar(page, { vigencia, porcentaje, periodo, gracia, motivo }) {
    await page.locator('#pun-vigente-desde').fill(vigencia);
    await page.locator('#pun-porcentaje').fill(porcentaje);
    await page.locator('#pun-periodo').fill(periodo);
    await page.locator('#pun-gracia').fill(gracia);
    if (motivo !== undefined) await page.locator('#pun-motivo').fill(motivo);
}

const guardar = (form) => form.locator('button[type="submit"]').click();

function trackFallos(page) {
    const consoleErrors = [];
    const failedResponses = [];
    page.on('console', (msg) => { if (msg.type() === 'error') consoleErrors.push(msg.text()); });
    page.on('response', (res) => {
        if (res.status() >= 500) failedResponses.push(`${res.status()} ${res.url()}`);
    });
    return { consoleErrors, failedResponses };
}

function assertSinFallos(fallos) {
    expect(fallos.consoleErrors, `errores de consola: ${fallos.consoleErrors.join(' | ')}`).toHaveLength(0);
    expect(fallos.failedResponses, `HTTP 5xx: ${fallos.failedResponses.join(' | ')}`).toHaveLength(0);
}

/**
 * Fecha comercial (yyyy-MM-dd) desplazada `offsetDias` respecto de HOY COMERCIAL de la app (UTC-3, `IRelojComercial.HoyComercial`).
 * No usar la fecha UTC: entre 00:00 y 03:00 UTC el día UTC ya cambió pero el comercial no, y "ayer UTC" dejaba de ser retroactivo.
 */
function fechaComercial(offsetDias) {
    const d = new Date(Date.now() - 3 * 60 * 60 * 1000);
    d.setUTCDate(d.getUTCDate() + offsetDias);
    return d.toISOString().slice(0, 10);
}

/** Fecha futura única por test (yyyy-MM-dd), lejos de cualquier otra corrida para no chocar con el invariante monotónico append-only. */
function vigenciaFutura(offsetDias) {
    const d = new Date();
    d.setUTCFullYear(d.getUTCFullYear() + 2); // +2 años: fuera del rango que puedan usar otras suites/corridas
    d.setUTCDate(d.getUTCDate() + offsetDias);
    return d.toISOString().slice(0, 10);
}

test.describe('Punitorios por mora — acceso y estado vigente', () => {
    test('usuario con permiso abre la seccion y ve el estado vigente', async ({ page }) => {
        const fallos = trackFallos(page);
        await gotoPunitorios(page);

        const seccion = page.locator('#s7');
        const tieneAcceso = await seccion.count();
        test.skip(!tieneAcceso, 'La sesion de QA (E2E_USER) no tiene configuracion.viewpunitorio.');

        // El enlace a #s7 la abre; lo que rige se lee en su renglón y adentro, siempre en texto.
        await expect(seccion).toHaveAttribute('open', '');
        await expect(seccion.locator('summary').first()).toContainText('Recargo por atraso');
        await expect(seccion.locator('summary .erp-seccion__resumen')).toHaveText(/Sin configurar: no se cobra|No se cobra|Sin recargo|%\s*cada \d+ días?, desde el (primer día|día \d+)/);
        await expect(seccion.locator('.cfg-reglas li').first()).toBeVisible();
        // Prorrateo diario es una regla fija contada como texto, nunca un input.
        await expect(page.locator('input[name*="ProrrateoDiario"]')).toHaveCount(0);

        assertSinFallos(fallos);
    });

    test('sin permiso especifico de punitorios, la pestana no se renderiza', async ({ page }) => {
        await gotoPunitorios(page);
        const tieneAcceso = await page.locator('#s7').count();
        test.skip(!!tieneAcceso, 'La sesion de QA (E2E_USER) SI tiene configuracion.viewpunitorio — ' +
            'la matriz de denegacion completa vive en ConfiguracionPunitorioHttpTests.cs (xUnit).');

        await expect(page.locator('#punitorio-form')).toHaveCount(0);
    });

    test('no hay formularios anidados ni ids duplicados por la seccion nueva', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#s7').count()), 'La sesion de QA no tiene configuracion.viewpunitorio.');

        const dom = await page.evaluate(() => {
            const ids = [...document.querySelectorAll('[id]')].map((e) => e.id);
            return {
                nestedForms: document.querySelectorAll('form form').length,
                duplicatedIds: [...new Set(ids.filter((v, i) => ids.indexOf(v) !== i))],
                formsEnPagina: document.querySelectorAll('form').length,
            };
        });

        expect(dom.nestedForms).toBe(0);
        expect(dom.duplicatedIds).toEqual([]);
        // credito-config-form + punitorio-form (como minimo).
        expect(dom.formsEnPagina).toBeGreaterThanOrEqual(2);
    });
});

// NOTA DE ORDEN: "retroactividad" corre ANTES que "crear nueva version"/"error server-side
// visible" a propósito. El invariante append-only exige que cada version nueva sea posterior
// a TODAS las existentes; "crear nueva version" siembra fechas muy futuras (vigenciaFutura,
// +2 años) mientras que "retroactividad" necesita fechas cercanas a hoy (ayer/anteayer). Si
// las fechas futuras se crean primero, ninguna fecha "de ayer" puede satisfacer el invariante
// después (no puede ser >max(2028) y <hoy(2026) a la vez) y el campo la rechaza por su mínimo,
// no por lo que el test intenta validar. Mantener este bloque antes de "crear nueva version".
test.describe('Punitorios por mora — retroactividad', () => {
    test('vigencia retroactiva exige motivo y confirmacion explicita en un modal accesible', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio.');

        const form = await abrirCambio(page);
        await completar(page, { vigencia: fechaComercial(-1), porcentaje: '3', periodo: '10', gracia: '2' });
        // Sin motivo todavía: el envío no debe pedir la confirmación ni salir; el campo dice qué falta.
        await guardar(form);

        const modal = page.locator('#confirmModal');
        await expect(modal).toBeHidden();
        await expect(page.locator('#pun-motivo-error')).toHaveText(/motivo/i);
        await expect(page.locator('#pun-motivo')).toBeFocused();
        await expect(page).toHaveURL(/CreditoPersonal#s7/);

        await page.locator('#pun-motivo').fill('Correccion retroactiva E2E');
        await guardar(form);

        // <dialog> nativo con showModal(): modal, con nombre y con el foco adentro.
        await expect(modal).toBeVisible();
        await expect(page.getByRole('dialog', { name: 'Usar una fecha pasada' })).toBeVisible();
        expect(await modal.evaluate((d) => d.matches(':modal'))).toBeTruthy();
        const focusablesEnModal = await modal.locator('button:visible').count();
        expect(focusablesEnModal).toBeGreaterThan(0);
        for (let i = 0; i < focusablesEnModal + 2; i++) {
            await page.keyboard.press('Tab');
            // Con un <dialog> modal el foco nunca llega al resto de la página (puede pasar por la barra del navegador).
            const fueraDelModal = await page.evaluate(() => {
                const activo = document.activeElement;
                return activo !== document.body && !document.getElementById('confirmModal').contains(activo);
            });
            expect(fueraDelModal).toBeFalsy();
        }

        // Escape cierra solo la confirmación: el diálogo con lo escrito sigue abierto.
        await page.keyboard.press('Escape');
        await expect(modal).toBeHidden();
        await expect(form).toBeVisible();
        await expect(page.locator('#pun-motivo')).toHaveValue('Correccion retroactiva E2E');
    });

    test('confirmar en el modal envia el formulario retroactivo', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio o configuracion.retroactivepunitorio.');

        const form = await abrirCambio(page);
        await completar(page, { vigencia: fechaComercial(-2), porcentaje: '4', periodo: '12', gracia: '3', motivo: `E2E retroactiva confirmada ${Date.now()}` });
        await guardar(form);

        const modal = page.locator('#confirmModal');
        await expect(modal).toBeVisible();
        const envio = page.waitForResponse((r) => r.request().method() === 'POST' && /CrearVersionPunitorio/.test(r.url()));
        await modal.getByRole('button', { name: 'Guardar el recargo' }).click();

        // Si el usuario de QA no tiene "retroactivepunitorio", el servidor lo rechaza igual
        // (ModelState) y la pagina se re-renderiza en s7 con el error visible — no es un 500.
        expect((await envio).status()).toBeLessThan(500);
        await expect(page.locator('#s7')).toBeVisible();
    });
});

test.describe('Punitorios por mora — crear nueva version', () => {
    test('crea una version futura activa y la refleja en el historial', async ({ page }) => {
        const fallos = trackFallos(page);
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio.');

        const motivo = `E2E futura ${Date.now()}`;
        const form = await abrirCambio(page);
        await completar(page, { vigencia: vigenciaFutura(1), porcentaje: '7.5', periodo: '15', gracia: '4', motivo });
        await guardar(form);

        await expect(page).toHaveURL(/CreditoPersonal#s7/);
        await expect(page.getByText('Se guardó el nuevo recargo por atraso.')).toBeVisible();
        // El motivo aparece dos veces cuando la version es futura: en «Próximo cambio» y en la
        // fila del historial. Se apunta a la fila (mismo patron que el resto de los tests de
        // esta seccion) para evitar violacion de modo estricto de Playwright por match ambiguo.
        await expect(page.locator('#s7 table tr', { hasText: motivo })).toBeVisible();

        assertSinFallos(fallos);
    });

    test('crea una version inactiva y el historial la marca como tal', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio.');

        const motivo = `E2E inactiva ${Date.now()}`;
        const form = await abrirCambio(page);
        await completar(page, { vigencia: vigenciaFutura(2), porcentaje: '5', periodo: '20', gracia: '5', motivo });
        // Sin recargo, los tres valores no se piden: se ocultan y se envían como estaban.
        await page.locator('#Punitorios_CrearForm_Activa').uncheck();
        await expect(page.locator('#pun-porcentaje')).toBeHidden();
        await guardar(form);

        await expect(page).toHaveURL(/CreditoPersonal#s7/);
        await expect(page.locator('#s7 table tr', { hasText: motivo })).toContainText(/no se cobra/i);
    });

    test('tasa 0% se crea y se muestra explicitamente como distinta de ausencia', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio.');

        const motivo = `E2E cero ${Date.now()}`;
        const form = await abrirCambio(page);
        await completar(page, { vigencia: vigenciaFutura(3), porcentaje: '0', periodo: '30', gracia: '0', motivo });
        await guardar(form);

        await expect(page).toHaveURL(/CreditoPersonal#s7/);
        const fila = page.locator('#s7 table tr', { hasText: motivo });
        await expect(fila).toBeVisible();
        await expect(fila.locator('[data-col="recargo"]')).toHaveText(/^\s*0\s%\s*$/);
        await expect(fila).not.toContainText(/no se cobra/i);
    });

    test('el historial no ofrece editar ni eliminar ninguna version', async ({ page }) => {
        await gotoPunitorios(page);
        const seccion = page.locator('#s7');
        test.skip(!(await seccion.count()), 'La sesion de QA no tiene configuracion.viewpunitorio.');

        const historial = seccion.locator('table');
        const filas = await historial.locator('tbody tr').count();
        test.skip(filas === 0, 'No hay historial de punitorios en este entorno de QA.');

        // Solo las filas: el encabezado lleva «Columnas», que cambia la vista y no la versión.
        await expect(historial.locator('tbody').getByRole('button')).toHaveCount(0);
        await expect(historial.locator('tbody').getByRole('link')).toHaveCount(0);
    });
});

test.describe('Punitorios por mora — error server-side visible', () => {
    test('una vigencia duplicada muestra el error y conserva el foco/valores', async ({ page }) => {
        await gotoPunitorios(page);
        test.skip(!(await page.locator('#punitorio-form').count()), 'La sesion de QA no tiene configuracion.managepunitorio.');

        const vigencia = vigenciaFutura(10);
        let form = await abrirCambio(page);
        await completar(page, { vigencia, porcentaje: '6', periodo: '20', gracia: '5', motivo: 'Primera version E2E duplicada' });
        await guardar(form);
        await expect(page.getByText('Se guardó el nuevo recargo por atraso.')).toBeVisible();

        // Reintenta la MISMA vigencia. El campo ya no la acepta (su mínimo es el día siguiente a la última):
        // se quita ese aviso para ejercitar el rechazo del servidor, que es el que decide.
        form = await abrirCambio(page);
        await page.locator('#pun-vigente-desde').evaluate((campo) => campo.removeAttribute('min'));
        await completar(page, { vigencia, porcentaje: '9', periodo: '20', gracia: '5', motivo: 'Segunda version E2E duplicada' });
        await guardar(form);

        // Un rechazo de ModelState re-renderiza la vista directamente en la URL de POST
        // (CrearVersionPunitorio), sin redirect — a diferencia del éxito, que sí redirige a
        // CreditoPersonal (ver arriba). No es un 500 ni una navegación rota: el diálogo vuelve
        // abierto, con su sección abierta detrás, el motivo del rechazo y lo escrito.
        await expect(page).toHaveURL(/CrearVersionPunitorio#s7/);
        await expect(page.locator('#s7')).toHaveAttribute('open', '');
        await expect(form).toBeVisible();
        await expect(form.getByText(/Ya hay un recargo que rige desde/i)).toBeVisible();
        await expect(page.locator('#pun-vigente-desde')).toHaveValue(vigencia);
        await expect(page.locator('#pun-porcentaje')).toHaveValue('9');
        await expect(page.locator('#pun-motivo')).toHaveValue('Segunda version E2E duplicada');
    });
});

test.describe('Punitorios por mora — responsive y zoom', () => {
    for (const viewport of VIEWPORTS) {
        test(`sin overflow horizontal en ${viewport.name}`, async ({ page }) => {
            await page.setViewportSize({ width: viewport.width, height: viewport.height });
            await gotoPunitorios(page);
            const seccion = page.locator('#s7');
            test.skip(!(await seccion.count()), 'La sesion de QA no tiene configuracion.viewpunitorio.');
            await expect(seccion).toBeVisible();

            const hasHorizontalOverflow = await page.evaluate(
                () => document.documentElement.scrollWidth > window.innerWidth
            );
            expect(hasHorizontalOverflow).toBeFalsy();
        });
    }

    test('zoom 200% no genera overflow horizontal', async ({ page }) => {
        await page.setViewportSize({ width: 1366, height: 768 });
        await gotoPunitorios(page);
        const seccion = page.locator('#s7');
        test.skip(!(await seccion.count()), 'La sesion de QA no tiene configuracion.viewpunitorio.');

        await page.evaluate(() => { document.documentElement.style.zoom = '200%'; });
        await expect(seccion).toBeVisible();

        const hasHorizontalOverflow = await page.evaluate(
            () => document.documentElement.scrollWidth > window.innerWidth
        );
        expect(hasHorizontalOverflow).toBeFalsy();
    });
});
