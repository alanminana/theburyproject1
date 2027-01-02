// @ts-check
/**
 * D-03 / AC-03-9: cuentas por pagar como libro administrativo, recorrido completo por la UI real:
 * factura del proveedor -> pago parcial -> nota de credito aplicada -> saldo final (+ vencimiento y antiguedad,
 * anulacion de pago con restitucion de saldo, y estado de cuenta).
 *
 * El spec crea su propio proveedor (CreateAjax con un CUIT valido y unico) para no depender de datos sembrados
 * ni omitirse: no modifica datos existentes. El tramo "orden de compra -> factura" se prueba por HTTP
 * (CuentaPorPagarHttpTests.Recorrido_*) porque el dataset E2E no incluye ordenes de compra.
 *
 * Variables: E2E_USER / E2E_PASS (via e2e/global-setup.js); el usuario necesita los permisos cuentasporpagar.* (Administrador los tiene).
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

function trackFailures(page) {
    const consoleErrors = [];
    const serverErrors = [];
    page.on('console', message => {
        if (message.type() !== 'error') return;
        const url = message.location().url || '';
        if (url.includes('fonts.g')) return; // Google Fonts bloqueado a proposito
        consoleErrors.push(message.text());
    });
    page.on('response', response => {
        if (response.status() >= 500) serverErrors.push(`${response.status()} ${response.url()}`);
    });
    return { consoleErrors, serverErrors };
}

function expectNoFailures(failures) {
    expect(failures.consoleErrors, `errores de consola: ${failures.consoleErrors.join(' | ')}`).toHaveLength(0);
    expect(failures.serverErrors, `HTTP 5xx: ${failures.serverErrors.join(' | ')}`).toHaveLength(0);
}

/** Evita desborde horizontal de pagina (una tabla puede hacer scroll interno, la pagina no). */
async function expectSinDesbordeHorizontal(page) {
    const desborde = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(desborde, 'la pagina no debe tener scroll horizontal').toBeLessThanOrEqual(1);
}

/** Envia el formulario y espera la respuesta del POST: evita leer el aviso de error de la pagina anterior. */
async function enviar(page, nombreBoton) {
    await Promise.all([
        page.waitForResponse(r => r.request().method() === 'POST'),
        page.getByRole('button', { name: nombreBoton }).click(),
    ]);
}

async function registrarComprobante(page, proveedorId, { tipo, numero, emision, vencimiento, neto, iva, total }) {
    await page.goto(`/CuentaPorPagar/Crear?proveedorId=${proveedorId}&tipo=${tipo}`, { waitUntil: 'domcontentloaded' });
    await page.locator('#NumeroComprobante').fill(numero);
    await page.locator('#FechaEmision').fill(emision);
    if (vencimiento) await page.locator('#FechaVencimiento').fill(vencimiento);
    await page.locator('#ImporteNeto').fill(neto);
    await page.locator('#ImporteIva').fill(iva);
    // D9: el total no se escribe; es neto + IVA, a la vista y en el campo oculto que viaja al servidor.
    await expect(page.locator('#ImporteTotal')).toHaveValue(total);
    await page.getByRole('button', { name: 'Registrar comprobante' }).click();
    // Tanda 5: una nota de crédito, si el proveedor tiene facturas con saldo, lleva directo a usarla; lo demás, al detalle.
    await expect(page).toHaveURL(/\/CuentaPorPagar\/(Detalle|ImputarNotaCredito)\/\d+/);
    await expect(page.getByText(/^Registraste la (factura|nota de débito|nota de crédito) /)).toBeVisible();
    return Number(page.url().match(/(?:Detalle|ImputarNotaCredito)\/(\d+)/)[1]);
}

/** D-03 Tesoreria: todo pago o adelanto nuevo exige una cuenta de pago activa; se crea una propia de la corrida, en la ventana de
 *  «Pagos hechos» (tanda 7: /Tesoreria/Crear ya no es una página, redirige a esa ventana). */
async function crearOrigen(page, sufijo) {
    await page.goto('/Tesoreria?cuentas=nueva', { waitUntil: 'domcontentloaded' });
    const ventana = page.getByRole('dialog', { name: 'Nueva cuenta de pago' });
    await expect(ventana).toBeVisible();
    await ventana.getByLabel('Nombre', { exact: true }).fill(`Origen E2E ${sufijo}`);
    await ventana.getByLabel('Código', { exact: true }).fill(`E2E-${sufijo}`);
    await ventana.getByRole('radio', { name: 'Cuenta bancaria' }).check();
    await ventana.getByRole('button', { name: 'Guardar' }).click();
    await expect(page).toHaveURL(/cuentas=lista/);
    await expect(page.getByText('Cuenta de pago creada.').first()).toBeVisible();
    return `Origen E2E ${sufijo}`;
}

test.describe('Cuentas por pagar - recorrido completo (AC-03-9)', () => {
    test('factura -> pago parcial -> nota de credito -> saldo final, con anulacion de pago y antiguedad', async ({ page }) => {
        test.setTimeout(120_000);
        const failures = trackFailures(page);
        const sufijo = Date.now().toString().slice(-7);
        const proveedorId = await crearProveedor(page, `E2E CxP ${sufijo}`);
        const origen = await crearOrigen(page, sufijo);

        // 1) Factura de $ 1.210,00 vencida hace mas de 60 dias (emision y vencimiento fijos en el pasado).
        const facturaId = await registrarComprobante(page, proveedorId, {
            tipo: 'Factura', numero: `A-E2E-${sufijo}`, emision: '2020-01-10', vencimiento: '2020-02-10',
            neto: '1000.00', iva: '210.00', total: '1210.00',
        });
        await expect(page.getByRole('heading', { level: 1 })).toContainText(`A-E2E-${sufijo}`);
        await expect(page.getByText('Sin pagar', { exact: true }).first()).toBeVisible();
        await expect(page.getByText(/1\.210,00/).first()).toBeVisible();

        // Unicidad: el mismo numero se rechaza con un mensaje claro y no duplica.
        await page.goto(`/CuentaPorPagar/Crear?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await page.locator('#NumeroComprobante').fill(`a-e2e-${sufijo}`);
        await page.locator('#FechaEmision').fill('2020-01-11');
        await page.locator('#ImporteNeto').fill('100');
        await page.locator('#ImporteIva').fill('0');
        await enviar(page, 'Registrar comprobante');
        await expect(page.locator('#cxp-error')).toContainText('Ya existe un comprobante');

        // Importes incoherentes (neto + IVA != total) se rechazan en el servidor. Con D9 la pantalla ya no lo permite: se
        // altera el total oculto a mano para probar que la regla sigue en el servidor.
        await page.locator('#NumeroComprobante').fill(`A-E2E-OTRA-${sufijo}`);
        await page.locator('#ImporteTotal').evaluate((campo) => { campo.value = '150'; });
        await enviar(page, 'Registrar comprobante');
        await expect(page.locator('#cxp-error')).toContainText('no coincide con el total');

        // 2) Pago parcial de $ 400,00. El monto del pago no se escribe: es la suma de lo imputado (H-02). Entrando desde la
        // factura, ya viene marcada «Pagar el saldo».
        await page.goto(`/CuentaPorPagar/Pagar?proveedorId=${proveedorId}&comprobanteId=${facturaId}`, { waitUntil: 'domcontentloaded' });
        const pagarSaldo = page.getByLabel(`Pagar el saldo de A-E2E-${sufijo}`);
        const importePago = page.getByLabel(/Importe a imputar al comprobante/);
        const totalPago = page.locator('[data-cxp-total]');
        await expect(pagarSaldo).toBeChecked();
        await expect(totalPago).toHaveText(/1\.210,00/);
        await expect(page.locator('#Monto')).toHaveValue('1210.00');
        await importePago.fill('400');
        await expect(pagarSaldo).not.toBeChecked();
        await expect(totalPago).toHaveText(/400,00/);
        await expect(page.locator('#Monto')).toHaveValue('400.00');

        // H-09: los datos que faltan se muestran todos juntos, con enlace a cada campo, sin enviar el formulario. Con una sola cuenta de
        // pago activa viene elegida (tanda 3): se la deja sin elegir para que falten las dos.
        const fechaPago = await page.locator('#Fecha').inputValue();
        await page.locator('#Fecha').fill('');
        await page.locator('#OrigenFondosId').selectOption('');
        await page.getByRole('button', { name: 'Registrar pago' }).click();
        const faltan = page.locator('[data-erp-resumen-errores]');
        await expect(faltan).toBeVisible();
        await expect(faltan.locator('li')).toHaveCount(2);
        await expect(faltan).toContainText('Fecha del pago');
        await expect(faltan).toContainText('Cuenta de donde sale');
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Pagar\?/);
        await page.locator('#Fecha').fill(fechaPago);
        await page.locator('#OrigenFondosId').selectOption({ label: origen });

        // El servidor rechaza imputar más que el saldo aunque se saltee el límite de la pantalla.
        await importePago.evaluate((campo) => campo.removeAttribute('max'));
        await importePago.fill('1300');
        await enviar(page, 'Registrar pago');
        await expect(page.locator('#cxp-error')).toContainText('supera su saldo pendiente');
        await importePago.fill('400');
        await page.locator('#Referencia').fill(`TRF-${sufijo}`);

        // La regla monto = suma imputada sigue en el servidor: un monto alterado a mano se rechaza y no registra nada.
        const formPago = page.locator('form[data-cxp-imputacion]');
        const campos = await formPago.evaluate((form) => Object.fromEntries(new FormData(/** @type {HTMLFormElement} */ (form))));
        expect(campos.Monto).toBe('400.00');
        const alterado = await page.request.post('/CuentaPorPagar/Pagar', { form: { ...campos, Monto: '450' } });
        expect(await alterado.text()).toContain('El pago debe imputarse por completo');

        await page.getByRole('button', { name: 'Registrar pago' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Pago\/\d+/);
        await expect(page.getByText(/^Registraste el pago de /)).toBeVisible();
        const pagoUrl = page.url();

        // Idempotencia: el mismo envío otra vez (misma ClaveIdempotencia) no duplica el pago; lleva al ya registrado.
        const repetido = await page.request.post('/CuentaPorPagar/Pagar', { form: campos });
        expect(repetido.url()).toBe(pagoUrl);
        // El HTML codifica los acentos de los textos dinámicos (duplic&#xF3;): se compara la parte sin acentos.
        expect(await repetido.text()).toContain('Ese pago ya estaba registrado; no se duplic');

        await page.goto(`/CuentaPorPagar/Detalle/${facturaId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText('Pago parcial').first()).toBeVisible();
        await expect(page.getByText(/810,00/).first()).toBeVisible();

        // 3) Nota de credito de $ 100,00 aplicada a la factura.
        const ncId = await registrarComprobante(page, proveedorId, {
            tipo: 'NotaCredito', numero: `NC-E2E-${sufijo}`, emision: '2020-03-01', vencimiento: '',
            neto: '100.00', iva: '0', total: '100.00',
        });
        await expect(page).toHaveURL(new RegExp(`/CuentaPorPagar/ImputarNotaCredito/${ncId}$`));
        await expect(page.getByText('Ahora podés usarla en sus facturas.')).toBeVisible();
        const importeNc = page.getByLabel(/Importe a aplicar a la factura/);
        // Sobreimputar a mano (810 contra una nota de 100): el servidor lo rechaza.
        await importeNc.fill('810');
        await enviar(page, /^Usar/);
        await expect(page.locator('#cxp-error')).toContainText('supera');
        // «Saldo» completa como máximo lo disponible en la nota, no los 810 de la factura.
        await importeNc.fill('');
        await page.getByRole('button', { name: /Completar con el saldo disponible de A-E2E/ }).click();
        await expect(importeNc).toHaveValue('100.00');
        await page.getByRole('button', { name: /^Usar/ }).click();
        await expect(page.getByText(/^Usaste la nota de crédito /)).toBeVisible();
        await expect(page.getByText('Aplicada', { exact: true }).first()).toBeVisible();
        // Sin saldo para aplicar, la URL directa explica el estado y no ofrece el formulario.
        await page.goto(`/CuentaPorPagar/ImputarNotaCredito/${ncId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toContainText('no tiene saldo sin aplicar');
        await expect(page.locator('[data-cxp-imputacion]')).toHaveCount(0);

        // 4) Saldo final de la factura: 1.210 - 400 - 100 = 710.
        await page.goto(`/CuentaPorPagar/Detalle/${facturaId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(/710,00/).first()).toBeVisible();
        await expect(page.getByText(/Vencido hace \d+ días/).first()).toBeVisible();

        // Estado de cuenta: saldo neto = 1.210 - 100 (NC) - 400 (pago) = 710 y movimientos presentes.
        await page.goto(`/CuentaPorPagar/EstadoCuenta?proveedorId=${proveedorId}&periodo=todo`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByRole('region', { name: 'Movimientos del estado de cuenta' })).toBeVisible();
        await expect(page.getByText(`Factura A-E2E-${sufijo}`).first()).toBeVisible();
        await expect(page.getByText(/Pago n\.º \d+/).first()).toBeVisible();
        await expect(page.locator('dl').getByText(/710,00/).first()).toBeVisible();

        // Antiguedad: el saldo de 710 esta en el tramo "Vencido +60 dias".
        await page.goto(`/CuentaPorPagar/Antiguedad?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        // Acotado al contenido: el panel de cotizaciones del encabezado también tiene una tabla.
        const fila = page.locator('#main-content tbody tr').first();
        await expect(fila).toContainText(`E2E CxP ${sufijo}`);
        await expect(fila).toContainText(/710,00/);
        await expect(page.locator('tfoot')).toContainText(/710,00/);

        // 5) Anulacion del pago: contra-registro, saldo restituido (710 + 400 = 1.110) y trazado.
        await page.goto(pagoUrl, { waitUntil: 'domcontentloaded' });
        await page.locator('summary', { hasText: 'Anular pago' }).click();
        await page.getByLabel('Motivo de la anulación').fill('Transferencia rechazada por el banco');
        await page.getByRole('button', { name: 'Confirmar anulación' }).click();
        await expect(page.getByText(/^Anulaste el pago de .*: los saldos fueron restituidos/)).toBeVisible();
        await expect(page.getByText(/Transferencia rechazada por el banco/)).toBeVisible();
        await page.goto(`/CuentaPorPagar/Detalle/${facturaId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(/1\.110,00/).first()).toBeVisible();
        await page.goto(`/CuentaPorPagar/EstadoCuenta?proveedorId=${proveedorId}&periodo=todo`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(/Anulación del pago/).first()).toBeVisible();

        // 6) Listado: el filtro por proveedor y "solo vencidos" encuentra la factura; ningun desborde de pagina.
        await page.goto(`/CuentaPorPagar?ProveedorId=${proveedorId}&SoloVencidos=true`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(`A-E2E-${sufijo}`).first()).toBeVisible();
        await expectSinDesbordeHorizontal(page);

        expectNoFailures(failures);
    });

    test('las pantallas no desbordan la pagina y el listado vacio explica el estado', async ({ page }) => {
        const failures = trackFailures(page);
        const sufijo = Date.now().toString().slice(-7);
        const proveedorId = await crearProveedor(page, `E2E CxP vacio ${sufijo}`);

        await page.goto(`/CuentaPorPagar?ProveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toBeVisible();
        await expectSinDesbordeHorizontal(page);

        await page.goto(`/CuentaPorPagar/Pagar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toContainText('no tiene comprobantes con saldo pendiente');
        await expectSinDesbordeHorizontal(page);

        await page.goto(`/CuentaPorPagar/EstadoCuenta?proveedorId=${proveedorId}&periodo=todo`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toBeVisible();
        await expectSinDesbordeHorizontal(page);

        await page.goto('/CuentaPorPagar/Antiguedad', { waitUntil: 'domcontentloaded' });
        await expectSinDesbordeHorizontal(page);
        expectNoFailures(failures);
    });
    test('un pago a varias facturas: el total es la suma de los saldos marcados', async ({ page }) => {
        test.setTimeout(90_000);
        const failures = trackFailures(page);
        const sufijo = Date.now().toString().slice(-7);
        const proveedorId = await crearProveedor(page, `E2E Pago varias ${sufijo}`);
        const origen = await crearOrigen(page, `V${sufijo}`);
        await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero: `A-PV1-${sufijo}`, emision: '2020-01-10', vencimiento: '2020-02-10', neto: '300.00', iva: '0.00', total: '300.00' });
        await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero: `A-PV2-${sufijo}`, emision: '2020-01-11', vencimiento: '2020-02-11', neto: '413.22', iva: '86.78', total: '500.00' });

        await page.goto(`/CuentaPorPagar/Pagar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-total]')).toHaveText(/0,00/);
        // Sin ninguna factura, no envía y lo dice.
        await page.locator('#OrigenFondosId').selectOption({ label: origen });
        await page.getByRole('button', { name: 'Registrar pago' }).click();
        await expect(page.locator('[data-erp-resumen-errores]')).toContainText('Elegí al menos una factura y cuánto le pagás.');

        await page.getByLabel(`Pagar el saldo de A-PV1-${sufijo}`).check();
        await page.getByLabel(`Pagar el saldo de A-PV2-${sufijo}`).check();
        await expect(page.locator('[data-cxp-total]')).toHaveText(/800,00/);
        await expect(page.locator('#Monto')).toHaveValue('800.00');
        await expect(page.locator('[data-cxp-diferencia]')).toContainText('Pagás 2 facturas.');
        await page.getByRole('radio', { name: 'Efectivo' }).check();
        await page.getByRole('button', { name: 'Registrar pago' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Pago\/\d+/);
        await expect(page.getByText(/^Registraste el pago de /)).toBeVisible();
        const imputaciones = page.getByRole('region', { name: 'Imputaciones del pago' });
        await expect(imputaciones).toContainText(`A-PV1-${sufijo}`);
        await expect(imputaciones).toContainText(`A-PV2-${sufijo}`);
        await expect(page.locator('dl').getByText(/800,00/).first()).toBeVisible();

        await page.goto(`/CuentaPorPagar/Pagar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toContainText('no tiene comprobantes con saldo pendiente');
        expectNoFailures(failures);
    });

    test('anticipo -> aplicacion a dos facturas -> reversion, sin tocar la Caja (D-03 Tesoreria)', async ({ page }) => {
        test.setTimeout(120_000);
        const failures = trackFailures(page);
        const sufijo = Date.now().toString().slice(-7);
        const proveedorId = await crearProveedor(page, `E2E Anticipo ${sufijo}`);
        const origen = await crearOrigen(page, sufijo);
        const f1 = await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero: `A-ANT1-${sufijo}`, emision: '2020-01-10', vencimiento: '2020-02-10', neto: '300.00', iva: '0.00', total: '300.00' });
        const f2 = await registrarComprobante(page, proveedorId, { tipo: 'Factura', numero: `A-ANT2-${sufijo}`, emision: '2020-01-11', vencimiento: '2020-02-11', neto: '500.00', iva: '0.00', total: '500.00' });

        // Anticipo de 600 desde el origen de Tesoreria (no desde la Caja de ventas).
        await page.goto(`/CuentaPorPagar/Anticipar?proveedorId=${proveedorId}`, { waitUntil: 'domcontentloaded' });
        await page.locator('#OrigenFondosId').selectOption({ label: origen });
        await page.locator('#Monto').fill('600');
        await page.getByRole('button', { name: 'Registrar adelanto' }).click();
        await expect(page).toHaveURL(/\/CuentaPorPagar\/Anticipo\/\d+/);
        await expect(page.getByText(/^Registraste el adelanto de /)).toBeVisible();
        const anticipoUrl = page.url();

        // Se reparte entre las dos facturas (la pantalla ya trae la sugerencia: 300 y 300); aplicar mas que el saldo a favor se rechaza.
        await page.getByRole('link', { name: /Usar en facturas/ }).click();
        const importes = page.locator('input[name$=".Monto"]');
        await importes.nth(0).fill('300');
        await importes.nth(1).fill('400');
        await page.getByRole('button', { name: /^Usar/ }).click();
        await expect(page.locator('#cxp-error, [role="alert"]').first()).toContainText('supera el saldo a favor');
        // «Saldo» sobre la segunda fila completa solo lo que deja libre la primera (600 - 300), no sus 500.
        await importes.nth(1).fill('');
        await page.getByRole('button', { name: `Completar con el saldo disponible de A-ANT2-${sufijo}` }).click();
        await expect(importes.nth(1)).toHaveValue('300.00');
        await page.getByRole('button', { name: /^Usar/ }).click();
        await expect(page.getByText(/^Usaste el adelanto de /)).toBeVisible();

        await page.goto(`/CuentaPorPagar/Detalle/${f1}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText('Pagada', { exact: true }).first()).toBeVisible();
        await page.goto(`/CuentaPorPagar/EstadoCuenta?proveedorId=${proveedorId}&periodo=todo`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(/Adelantos sin usar/i).first()).toBeVisible();

        // Reversion: se anulan las aplicaciones (los saldos vuelven) y luego el anticipo.
        await page.goto(anticipoUrl, { waitUntil: 'domcontentloaded' });
        for (let n = 0; n < 2; n++) {
            const detalle = page.locator('details', { hasText: 'Anular aplicación' }).first();
            await detalle.locator('summary').click();
            await detalle.locator('textarea').fill('mal aplicado');
            await detalle.getByRole('button', { name: 'Confirmar anulación' }).click();
            await expect(page.getByText(/^Anulaste la aplicación /)).toBeVisible();
        }
        const anular = page.locator('details', { hasText: 'Anular adelanto' }).last();
        await anular.locator('summary').click();
        await anular.locator('textarea').fill('carga duplicada');
        await anular.getByRole('button', { name: 'Confirmar anulación' }).click();
        await expect(page.getByText(/^Anulaste el adelanto de /)).toBeVisible();
        await page.goto(`${anticipoUrl.replace('/Anticipo/', '/AplicarAnticipo/')}`, { waitUntil: 'domcontentloaded' });
        await expect(page.locator('[data-cxp-vacio]')).toContainText('está anulado');
        await expect(page.locator('[data-cxp-imputacion]')).toHaveCount(0);
        await page.goto(`/CuentaPorPagar/Detalle/${f2}`, { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(/500,00/).first()).toBeVisible();

        // Tesoreria: el egreso anulado no cuenta.
        await page.goto('/Tesoreria', { waitUntil: 'domcontentloaded' });
        await expect(page.getByText(origen).first()).toBeVisible();
        expectNoFailures(failures);
    });
});
