// @ts-check
/**
 * B-1 (P-40): un pago escrito una vez se registra una vez. Recorrido real de los cuatro formularios de dinero de Cuentas por
 * pagar (Registrar pago en sus dos modos, «Pagar facturas» y «Adelantar dinero», y «Usar» el saldo a favor de un anticipo o de una
 * nota de crédito): se registra, se vuelve con «Atrás» y se vuelve a enviar. Los nombres de los casos son los de antes de la
 * tanda 3 de Proveedores.
 *
 * Al volver, el formulario tiene que quedar de una de estas dos formas, y ninguna duplica:
 *  - pedido de nuevo (lo habitual: la página no se guarda en el historial): clave nueva, SIN los importes de antes
 *    (autocomplete="off" en el formulario; al usar un saldo a favor, con una aplicación reciente no se sugiere nada) y con el
 *    aviso de lo registrado hace poco ([data-cxp-reciente]); enviarlo así no manda nada, porque faltan los importes;
 *  - entero desde el historial (bfcache): la clave de antes con sus importes; el servidor reconoce la clave y lleva a lo ya
 *    registrado sin duplicar.
 * Lo que nunca puede pasar: importes de antes con una clave nueva. Al final se cuenta que haya un solo registro.
 *
 * El spec crea su propio proveedor, origen de fondos y comprobantes (como cuentas-por-pagar-flujo.spec.js): no toca datos
 * existentes. Variables: E2E_BASE_URL, E2E_USER / E2E_PASS (via e2e/global-setup.js); el usuario necesita los permisos
 * cuentasporpagar.* (Administrador los tiene).
 */
const { test, expect } = require('playwright/test');

test.use({ storageState: 'e2e/.auth/user.json' });

test.beforeEach(async ({ page }) => {
    await page.route('**/fonts.googleapis.com/**', route =>
        route.fulfill({ status: 200, contentType: 'text/css', body: '' }));
    await page.route('**/fonts.gstatic.com/**', route =>
        route.fulfill({ status: 204, body: '' }));
});

/** CUIT de 11 digitos con digito verificador correcto, distinto en cada corrida. */
function cuitUnico() {
    const pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
    for (let intento = 0; intento < 50; intento++) {
        const base = '30' + String(Math.floor(Math.random() * 1e8)).padStart(8, '0');
        const suma = base.split('').reduce((acc, d, i) => acc + Number(d) * pesos[i], 0);
        let dv = 11 - (suma % 11);
        if (dv === 11) dv = 0;
        if (dv === 10) continue;
        return base + dv;
    }
    throw new Error('No se pudo generar un CUIT valido.');
}

const sufijoUnico = () => `${Date.now().toString().slice(-6)}${Math.floor(Math.random() * 90 + 10)}`;

async function crearProveedor(page, razonSocial) {
    await page.goto('/CuentaPorPagar', { waitUntil: 'domcontentloaded' });
    const token = await page.locator('meta[name="csrf-token"]').getAttribute('content');
    const resp = await page.request.post('/Proveedor/CreateAjax', {
        headers: { RequestVerificationToken: token || '' },
        form: { Cuit: cuitUnico(), RazonSocial: razonSocial, Activo: 'true' },
    });
    expect(resp.ok(), `CreateAjax respondio ${resp.status()}`).toBeTruthy();
    const json = await resp.json();
    expect(json.success, JSON.stringify(json)).toBeTruthy();
    return json.entity.id;
}

/** Todo pago o adelanto exige una cuenta de pago activa; se crea una propia de la corrida, en la ventana de «Pagos hechos» (tanda 7). */
async function crearOrigen(page, sufijo) {
    await page.goto('/Tesoreria?cuentas=nueva', { waitUntil: 'domcontentloaded' });
    const ventana = page.getByRole('dialog', { name: 'Nueva cuenta de pago' });
    await expect(ventana).toBeVisible();
    await ventana.getByLabel('Nombre', { exact: true }).fill(`Origen E2E atras ${sufijo}`);
    await ventana.getByLabel('Código', { exact: true }).fill(`E2E-AR-${sufijo}`);
    await ventana.getByRole('radio', { name: 'Cuenta bancaria' }).check();
    await ventana.getByRole('button', { name: 'Guardar' }).click();
    await expect(page).toHaveURL(/cuentas=lista/);
    await expect(page.getByText('Cuenta de pago creada.').first()).toBeVisible();
    return `Origen E2E atras ${sufijo}`;
}

async function registrarComprobante(page, proveedorId, { tipo, numero, neto }) {
    await page.goto(`/CuentaPorPagar/Crear?proveedorId=${proveedorId}&tipo=${tipo}`, { waitUntil: 'domcontentloaded' });
    await page.locator('#NumeroComprobante').fill(numero);
    await page.locator('#FechaEmision').fill('2020-01-10');
    await page.locator('#ImporteNeto').fill(neto);
    await page.locator('#ImporteIva').fill('0');
    await page.getByRole('button', { name: 'Registrar comprobante' }).click();
    // Tanda 5: una nota de crédito con facturas con saldo sigue en «Usar en facturas» (ImputarNotaCredito/{id}, el id de la nota).
    await expect(page).toHaveURL(/\/CuentaPorPagar\/(Detalle|ImputarNotaCredito)\/\d+/);
    await expect(page.getByText(/^Registraste la (factura|nota de débito|nota de crédito) /)).toBeVisible();
    return Number(page.url().match(/(?:Detalle|ImputarNotaCredito)\/(\d+)/)[1]);
}

function trackFailures(page) {
    const consoleErrors = [];
    const serverErrors = [];
    const posts = [];
    page.on('console', message => {
        if (message.type() !== 'error') return;
        const url = message.location().url || '';
        if (url.includes('fonts.g')) return; // Google Fonts bloqueado a proposito
        consoleErrors.push(message.text());
    });
    page.on('request', request => {
        if (request.method() === 'POST' && request.url().includes('/CuentaPorPagar/')) posts.push(request.url());
    });
    page.on('response', response => {
        if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`);
    });
    return { consoleErrors, serverErrors, posts };
}

function expectNoFailures(failures) {
    expect(failures.consoleErrors, `errores de consola: ${failures.consoleErrors.join(' | ')}`).toHaveLength(0);
    expect(failures.serverErrors, `HTTP 5xx: ${failures.serverErrors.join(' | ')}`).toHaveLength(0);
}

/**
 * Vuelve con «Atrás» al formulario recién enviado, comprueba en qué estado quedó y lo envía otra vez.
 * - importes vacíos: tiene que mostrar el aviso de lo registrado hace poco, y el envío no manda nada;
 * - importes cargados: solo vale con la clave de antes, y el servidor lleva a lo ya registrado sin duplicar.
 */
async function volverYReenviar(page, failures, { formulario, clave, claveAnterior, importes, boton, aviso, yaRegistrado }) {
    await page.goBack({ waitUntil: 'domcontentloaded' });
    await expect(page).toHaveURL(formulario);
    const form = page.locator('form[method="post"][autocomplete="off"]').filter({ has: page.locator(clave) });
    await expect(form).toHaveCount(1);
    const valores = await page.locator(importes).evaluateAll(campos => campos.map(c => /** @type {HTMLInputElement} */ (c).value));
    const conImportes = valores.some(v => v !== '');
    const claveActual = await page.locator(clave).inputValue();

    if (!conImportes) {
        // Pedido de nuevo: aviso a la vista y un envío sin importes que no sale del navegador.
        await expect(page.locator('#cxp-reciente')).toBeVisible();
        await expect(page.locator('#cxp-reciente')).toContainText(aviso);
        const antes = failures.posts.length;
        await page.getByRole('button', { name: boton }).click();
        await expect(page.locator('[data-erp-resumen-errores]')).toBeVisible();
        await expect(page).toHaveURL(formulario);
        expect(failures.posts.length, 'sin importes no se envía nada').toBe(antes);
        return 'pedido de nuevo';
    }

    // Entero desde el historial: los importes de antes solo pueden volver con la clave de antes.
    expect(claveActual, 'importes de antes con una clave nueva duplicarían el registro').toBe(claveAnterior);
    await page.getByRole('button', { name: boton }).click();
    await expect(page).toHaveURL(yaRegistrado);
    await expect(page.getByText(/ya estaba registrad[oa]; no se duplicó/)).toBeVisible();
    return 'desde el historial';
}

test.describe('Cuentas por pagar - volver con «Atrás» y reenviar no duplica (B-1, P-40)', () => {
    test('Registrar pago', async ({ page }) => {
        test.setTimeout(90_000);
        const failures = trackFailures(page);
        const sufijo = sufijoUnico();
        const proveedorId = await crearProveedor(page, `E2E Atras pago ${sufijo}`);
        const origen = await crearOrigen(page, `P${sufijo}`);
        const facturaId = await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero: `A-ARP-${sufijo}`, neto: '1000' });

        const formulario = new RegExp(`/CuentaPorPagar/Pagar\\?proveedorId=${proveedorId}$`);
        await page.goto(`/CuentaPorPagar/Pagar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#cxp-reciente')).toHaveCount(0);
        const claveAnterior = await page.locator('input[name="ClaveIdempotencia"]').inputValue();
        // Pago parcial: después del pago la factura sigue con saldo y el formulario se vuelve a ofrecer.
        await page.getByLabel(/Importe a imputar al comprobante/).fill('300');
        await page.locator('#OrigenFondosId').selectOption({ label: origen });
        await page.getByRole('radio', { name: 'Efectivo' }).check();
        await page.getByRole('button', { name: 'Registrar pago' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Pago\/\d+/);
        await expect(page.getByText(/^Registraste el pago de /)).toBeVisible();
        const pagoId = Number(page.url().match(/Pago\/(\d+)/)[1]);

        await volverYReenviar(page, failures, {
            formulario, clave: 'input[name="ClaveIdempotencia"]', claveAnterior,
            importes: '[data-cxp-imputar]', boton: 'Registrar pago', aviso: 'ver el pago',
            yaRegistrado: new RegExp(`/CuentaPorPagar/Pago/${pagoId}$`),
        });

        await page.goto(`/CuentaPorPagar/Detalle/${facturaId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByRole('region', { name: 'Pagos imputados al comprobante' }).locator('tbody tr')).toHaveCount(1);
        await expect(page.getByText(/700,00/).first()).toBeVisible(); // 1.000 - 300: un solo pago
        expectNoFailures(failures);
    });

    test('Registrar anticipo', async ({ page }) => {
        test.setTimeout(90_000);
        const failures = trackFailures(page);
        const sufijo = sufijoUnico();
        const proveedorId = await crearProveedor(page, `E2E Atras anticipo ${sufijo}`);
        const origen = await crearOrigen(page, `A${sufijo}`);

        const formulario = new RegExp(`/CuentaPorPagar/Anticipar\\?proveedorId=${proveedorId}$`);
        await page.goto(`/CuentaPorPagar/Anticipar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#cxp-reciente')).toHaveCount(0);
        const claveAnterior = await page.locator('input[name="ClaveIdempotencia"]').inputValue();
        await page.locator('#OrigenFondosId').selectOption({ label: origen });
        await page.locator('#Monto').fill('600');
        await page.getByRole('button', { name: 'Registrar adelanto' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Anticipo\/\d+/);
        await expect(page.getByText(/^Registraste el adelanto de /)).toBeVisible();
        const anticipoId = Number(page.url().match(/Anticipo\/(\d+)/)[1]);

        await volverYReenviar(page, failures, {
            formulario, clave: 'input[name="ClaveIdempotencia"]', claveAnterior,
            importes: '#Monto', boton: 'Registrar adelanto', aviso: 'ver el adelanto',
            yaRegistrado: new RegExp(`/CuentaPorPagar/Anticipo/${anticipoId}$`),
        });

        // Tanda 7: el adelanto con saldo está en «A favor sin usar», elija el período que elija.
        await page.goto(`/CuentaPorPagar/EstadoCuenta?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByRole('region', { name: 'Lo que tenés a favor sin usar' }).locator('tbody tr')).toHaveCount(1);
        expectNoFailures(failures);
    });

    test('Aplicar anticipo', async ({ page }) => {
        test.setTimeout(120_000);
        const failures = trackFailures(page);
        const sufijo = sufijoUnico();
        const proveedorId = await crearProveedor(page, `E2E Atras aplicar ${sufijo}`);
        const origen = await crearOrigen(page, `X${sufijo}`);
        const numero = `A-ARX-${sufijo}`;
        await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero, neto: '1000' });

        await page.goto(`/CuentaPorPagar/Anticipar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await page.locator('#OrigenFondosId').selectOption({ label: origen });
        await page.locator('#Monto').fill('600');
        await page.getByRole('button', { name: 'Registrar adelanto' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Anticipo\/\d+/);
        const anticipoId = Number(page.url().match(/Anticipo\/(\d+)/)[1]);

        // Se aplica una parte (en lugar de la sugerencia, los 600): al anticipo le queda saldo y el formulario se vuelve a ofrecer.
        const formulario = new RegExp(`/CuentaPorPagar/AplicarAnticipo/${anticipoId}$`);
        await page.goto(`/CuentaPorPagar/AplicarAnticipo/${anticipoId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#cxp-reciente')).toHaveCount(0);
        const claveAnterior = await page.locator('input[name="claveIdempotencia"]').inputValue();
        await page.locator('input[name$=".Monto"]').first().fill('200');
        await page.getByRole('button', { name: /^Usar/ }).click();
        await expect(page.getByText(/^Usaste el adelanto de /)).toBeVisible();

        await volverYReenviar(page, failures, {
            formulario, clave: 'input[name="claveIdempotencia"]', claveAnterior,
            importes: '[data-cxp-imputar]', boton: /^Usar/, aviso: `a la factura ${numero}`,
            yaRegistrado: new RegExp(`/CuentaPorPagar/Anticipo/${anticipoId}$`),
        });

        await page.goto(`/CuentaPorPagar/Anticipo/${anticipoId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByRole('region', { name: 'Aplicaciones del adelanto' }).locator('tbody tr')).toHaveCount(1);
        expectNoFailures(failures);
    });

    test('Aplicar nota de crédito', async ({ page }) => {
        test.setTimeout(90_000);
        const failures = trackFailures(page);
        const sufijo = sufijoUnico();
        const proveedorId = await crearProveedor(page, `E2E Atras nota ${sufijo}`);
        const numero = `A-ARN-${sufijo}`;
        await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero, neto: '1000' });
        const ncId = await registrarComprobante(page, proveedorId, { tipo: 'NotaCredito', numero: `NC-ARN-${sufijo}`, neto: '300' });

        // Se aplica una parte (en lugar de la sugerencia, los 300): a la nota le queda saldo y el formulario se vuelve a ofrecer.
        const formulario = new RegExp(`/CuentaPorPagar/ImputarNotaCredito/${ncId}$`);
        await page.goto(`/CuentaPorPagar/ImputarNotaCredito/${ncId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('#cxp-reciente')).toHaveCount(0);
        const claveAnterior = await page.locator('input[name="claveIdempotencia"]').inputValue();
        await page.getByLabel(/Importe a aplicar a la factura/).fill('100');
        await page.getByRole('button', { name: /^Usar/ }).click();
        await expect(page.getByText(/^Usaste la nota de crédito /)).toBeVisible();

        await volverYReenviar(page, failures, {
            formulario, clave: 'input[name="claveIdempotencia"]', claveAnterior,
            importes: '[data-cxp-imputar]', boton: /^Usar/, aviso: `a la factura ${numero}`,
            yaRegistrado: new RegExp(`/CuentaPorPagar/Detalle/${ncId}$`),
        });

        await page.goto(`/CuentaPorPagar/Detalle/${ncId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByRole('region', { name: 'Aplicaciones de notas de crédito' }).locator('tbody tr')).toHaveCount(1);
        expectNoFailures(failures);
    });
});
