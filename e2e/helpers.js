// @ts-check
const { expect } = require('playwright/test');
const { randomUUID } = require('crypto');
/**
 * Helpers compartidos de la suite E2E de Ventas.
 *
 * Una venta nueva se arma en el cotizador (/Venta/Create). El formulario de cuatro pasos (_VentaWizardForm.cshtml,
 * venta-page-wizard.js, venta-create.js) se abre sobre una venta ya guardada, en /Venta/Edit/{id}: crearVenta() la crea
 * por la API y abrirVenta() la abre en el paso pedido.
 */

/** Valores enteros del enum TipoPago (deben coincidir con TipoPago.cs) */
const TIPO_PAGO = {
    Efectivo:        '0',
    Transferencia:   '1',
    TarjetaDebito:   '2',
    TarjetaCredito:  '3',
    Cheque:          '4',
    CreditoPersonal: '5',
    MercadoPago:     '6',
    CuentaCorriente: '7',
    Tarjeta:         '8',
};

/** Labels que la UI muestra en el badge del ítem */
const TIPO_PAGO_BADGE = {
    '0': 'Efectivo',
    '1': 'Transferencia',
    '2': 'Débito',
    '3': 'Crédito',
    '4': 'Cheque',
    '5': 'Créd. Personal',
    '6': 'Mercado Pago',
    '7': 'Cta. Cte.',
    '8': 'Tarjeta',
};

/**
 * Busca y selecciona el primer cliente que coincida con el término.
 * Requiere al menos 2 caracteres para disparar el autocomplete.
 * @param {import('playwright/test').Page} page
 * @param {string} term - Término de búsqueda (mín. 2 chars)
 * @returns {Promise<string|null>} Nombre del cliente seleccionado, o null si no hay resultados
 */
async function searchAndSelectClient(page, term = 'an') {
    await irAlPaso(page, 'productos');
    // Con un cliente ya elegido el buscador está oculto: se toca «Cambiar cliente».
    const cambiar = page.locator('#btn-limpiar-cliente');
    if (await cambiar.isVisible()) await cambiar.click();

    const input = page.locator('#input-buscar-cliente');
    await input.fill(term);

    // Debounce del JS es 300ms; esperar un poco más para la respuesta de red
    await page.waitForTimeout(700);

    const dropdown = page.locator('#dropdown-clientes');
    const visible = await dropdown.isVisible({ timeout: 5_000 }).catch(() => false);
    if (!visible) return null;

    const firstItem = dropdown.locator('[data-id]').first();
    const itemVisible = await firstItem.isVisible({ timeout: 3_000 }).catch(() => false);
    if (!itemVisible) return null;

    const nombre = await firstItem.locator('.venta-buscador__nombre').textContent();
    await firstItem.click();

    // Esperar que el panel de info del cliente sea visible
    await page.locator('#info-cliente').waitFor({ state: 'visible', timeout: 5_000 });

    return nombre?.trim() ?? null;
}

/**
 * Activa el filtro de solo-con-stock antes de buscar, para evitar
 * agregar productos sin stock que bloquean el formulario.
 * @param {import('playwright/test').Page} page
 */
async function activarFiltroStock(page) {
    await irAlPaso(page, 'productos');
    const checkbox = page.locator('#filtro-solo-stock');
    if (await checkbox.isChecked()) return; // viene marcado
    await page.locator('details', { has: checkbox }).evaluate((d) => { d.setAttribute('open', ''); });
    await checkbox.check();
    await page.waitForTimeout(200);
}

/**
 * Busca y agrega el primer producto disponible al carrito.
 * Devuelve el ID del producto agregado o null si no hay resultados.
 * @param {import('playwright/test').Page} page
 * @param {string} term - Término de búsqueda (mín. 2 chars)
 * @returns {Promise<{id:string, nombre:string}|null>}
 */
async function addProduct(page, term) {
    await irAlPaso(page, 'productos');

    const inputBuscar = page.locator('#input-buscar-producto');
    await inputBuscar.fill(term);
    await page.waitForTimeout(700);

    const dropdown = page.locator('#dropdown-productos');
    const visible = await dropdown.isVisible({ timeout: 5_000 }).catch(() => false);
    if (!visible) return null;

    const firstItem = dropdown.locator('[data-id]').first();
    const itemVisible = await firstItem.isVisible({ timeout: 3_000 }).catch(() => false);
    if (!itemVisible) return null;

    const productId = await firstItem.getAttribute('data-id');
    const nombre = (await firstItem.locator('.venta-buscador__nombre').textContent())?.trim() ?? '';

    await firstItem.click();
    await page.locator('#panel-agregar-producto').waitFor({ state: 'visible', timeout: 3_000 });

    // Cantidad = 1 (ya tiene valor por defecto, pero lo asignamos explícitamente)
    await page.fill('#txt-cantidad', '1');

    await page.click('#btn-agregar-producto');

    // Esperar que el panel se oculte (producto agregado exitosamente)
    await page.locator('#panel-agregar-producto').waitFor({ state: 'hidden', timeout: 3_000 })
        .catch(() => null);

    return { id: productId ?? '', nombre };
}

/**
 * Agrega dos productos diferentes al carrito.
 * Si el segundo término devuelve el mismo producto que el primero, intenta
 * con una variante del término. Devuelve los dos productos o null si no
 * hay suficientes productos distintos.
 * @param {import('playwright/test').Page} page
 * @returns {Promise<[{id:string, nombre:string}, {id:string, nombre:string}]|null>}
 */
async function addTwoDistinctProducts(page) {
    const terminos = ['an', 'el', 'or', 'is', 'ar', 'ro', 'al'];

    const prod1 = await addProduct(page, terminos[0]);
    if (!prod1) return null;

    // Buscar un segundo producto diferente
    for (let i = 1; i < terminos.length; i++) {
        await page.waitForTimeout(300);
        const inputBuscar = page.locator('#input-buscar-producto');
        await inputBuscar.fill(terminos[i]);
        await page.waitForTimeout(700);

        const dropdown = page.locator('#dropdown-productos');
        const visible = await dropdown.isVisible({ timeout: 3_000 }).catch(() => false);
        if (!visible) continue;

        const items = dropdown.locator('[data-id]');
        const count = await items.count();

        for (let j = 0; j < count; j++) {
            const item = items.nth(j);
            const candidateId = await item.getAttribute('data-id');
            if (candidateId && candidateId !== prod1.id) {
                const nombre = (await item.locator('.venta-buscador__nombre').textContent())?.trim() ?? '';
                await item.click();
                await page.locator('#panel-agregar-producto').waitFor({ state: 'visible', timeout: 3_000 });
                await page.fill('#txt-cantidad', '1');
                await page.click('#btn-agregar-producto');
                await page.locator('#panel-agregar-producto').waitFor({ state: 'hidden', timeout: 3_000 })
                    .catch(() => null);
                return [prod1, { id: candidateId, nombre }];
            }
        }
    }

    return null;
}

/**
 * Espera a que el diagnostico de condiciones de pago complete su ciclo.
 * El JS usa un debounce de 250ms + llamada a la API.
 * @param {import('playwright/test').Page} page
 */
async function waitForDiagnostico(page) {
    await page.waitForTimeout(1_200);
}

/**
 * Abre el modal de pago por ítem para el ítem en la posición indicada (0-based).
 * @param {import('playwright/test').Page} page
 * @param {number} itemIndex
 */
async function openPagoItemModal(page, itemIndex) {
    const btn = page.locator('.btn-configurar-pago-item').nth(itemIndex);
    await btn.scrollIntoViewIfNeeded();
    await btn.click();
    await page.locator('#modal-pago-item').waitFor({ state: 'visible', timeout: 5_000 });
}

/**
 * Configura el tipo de pago y opcionalmente un plan en el modal de pago por ítem.
 * Guarda y cierra el modal.
 * @param {import('playwright/test').Page} page
 * @param {string} tipoPagoValue - Valor entero como string (ej. '3' para TarjetaCredito)
 * @param {boolean} intentarSeleccionarPlan - Si true, selecciona el primer plan disponible
 * @returns {Promise<boolean>} true si se seleccionó un plan
 */
async function configurePagoItem(page, tipoPagoValue, intentarSeleccionarPlan = true) {
    await page.selectOption('#select-tipo-pago-item', tipoPagoValue);
    await page.waitForTimeout(350);

    let planSeleccionado = false;
    if (intentarSeleccionarPlan) {
        const planBtns = page.locator('.plan-pago-item-btn');
        const planCount = await planBtns.count();
        if (planCount > 0) {
            await planBtns.first().click();
            planSeleccionado = true;
        }
    }

    await page.click('#btn-guardar-pago-item');
    await page.locator('#modal-pago-item').waitFor({ state: 'hidden', timeout: 3_000 });

    return planSeleccionado;
}

/**
 * Establece el tipo de pago global en #select-tipo-pago y espera el diagnóstico.
 * @param {import('playwright/test').Page} page
 * @param {string} tipoPagoValue
 */
async function setGlobalTipoPago(page, tipoPagoValue) {
    // Asume que «Forma de pago» ya está abierto: no navega por su cuenta.
    await page.selectOption('#select-tipo-pago', tipoPagoValue);
    await waitForDiagnostico(page);
}

/**
 * Verifica que el btn-confirmar no esté deshabilitado.
 * Si está bloqueado por el diagnóstico, cambia a Efectivo y reintenta.
 * @param {import('playwright/test').Page} page
 * @returns {Promise<boolean>} true si quedó habilitado
 */
async function ensureConfirmarHabilitado(page) {
    // Asume que «Revisar y confirmar» ya está abierto.
    const btn = page.locator('#btn-confirmar');

    const disabled = await btn.isDisabled();
    if (disabled) {
        await irAlPaso(page, 'pago');
        await setGlobalTipoPago(page, TIPO_PAGO.Efectivo);
        await irAlPaso(page, 'revisar');
        return !(await btn.isDisabled());
    }
    return true;
}

/**
 * Si el usuario tiene rol admin/gerente, el servidor requiere VendedorUserId.
 * Selecciona la primera opción válida del select si está presente y vacío.
 * @param {import('playwright/test').Page} page
 */
async function ensureVendedorSeleccionado(page) {
    // Mismo supuesto que ensureConfirmarHabilitado: «Revisar y confirmar» ya está abierto.
    const select = page.locator('#VendedorUserId');
    const visible = await select.isVisible().catch(() => false);
    if (!visible) return;
    const current = await select.inputValue().catch(() => '');
    if (current) return;
    await select.selectOption({ index: 1 });
}

/** Pasos de una venta, en orden. */
const ORDEN_PASOS = ['productos', 'pago', 'entrega', 'revisar'];

/** Nombres anteriores de los pasos: cada uno es hoy un bloque dentro de un paso. */
const PASO_DEL_BLOQUE = { cotizar: 'productos', cliente: 'productos', credito: 'pago', envio: 'entrega', revision: 'revisar' };

/** «Continuar» en los tres primeros pasos y la acción de «Revisar y confirmar» en el último: siempre hay una sola a la vista. */
const CTA_PRIMARIO_VISIBLE = '[data-wizard-next]:visible, #btn-confirmar:visible';

/**
 * Paso que está a la vista.
 * @param {import('playwright/test').Page} page
 * @returns {Promise<string|null>}
 */
async function pasoActual(page) {
    for (const paso of ORDEN_PASOS) {
        if (await page.locator(`[data-paso="${paso}"]`).isVisible()) return paso;
    }
    return null;
}

/**
 * Cierra con "Más tarde" el aviso "Actualizar datos del cliente" si está abierto: aparece cuando los datos del
 * cliente tienen varios días y, al ser un <dialog> modal, tapa los botones del wizard. Depende de la fecha de
 * actualización del cliente (dato), no del flujo bajo prueba.
 * @param {import('playwright/test').Page} page
 */
async function cerrarAvisoDatosClienteSiAbierto(page) {
    const modal = page.locator('#cliente-actualizar-datos-modal[open]');
    if (await modal.isVisible().catch(() => false)) {
        await modal.locator('[data-cad-later]').click();
        await expect(modal).toBeHidden();
    }
}

/**
 * Va a `destino` con «Continuar» y «Volver», como el operador. Cada paso exige lo suyo (cliente, productos, forma de pago,
 * cuotas del crédito): si el avance está frenado, falla con el aviso que se ve en la pantalla. Acepta también los nombres
 * anteriores (PASO_DEL_BLOQUE).
 * @param {import('playwright/test').Page} page
 * @param {string} destino
 */
async function irAlPaso(page, destino) {
    const paso = PASO_DEL_BLOQUE[destino] ?? destino;
    const destinoIdx = ORDEN_PASOS.indexOf(paso);
    if (destinoIdx < 0) throw new Error(`irAlPaso('${destino}'): ese paso no existe.`);
    for (let intento = 0; intento <= ORDEN_PASOS.length; intento++) {
        await cerrarAvisoDatosClienteSiAbierto(page);
        const actual = await pasoActual(page);
        if (actual === paso) return;
        if (!actual) throw new Error(`irAlPaso('${destino}'): esta pantalla no tiene los pasos de una venta. Se abren en /Venta/Edit/{id} (ver crearVenta y abrirVenta).`);

        const boton = destinoIdx > ORDEN_PASOS.indexOf(actual) ? '[data-wizard-next]' : '[data-wizard-back]';
        await page.locator(boton).click();

        const cambio = await expect.poll(() => pasoActual(page), { timeout: 5_000 }).not.toBe(actual).then(() => true, () => false);
        if (!cambio) {
            const aviso = (await page.locator('#wizard-feedback:visible').textContent({ timeout: 1_000 }).catch(() => ''))?.trim();
            throw new Error(`irAlPaso('${destino}'): no salió de '${actual}'. ${aviso ? `Aviso: "${aviso}"` : 'Sin aviso visible.'}`);
        }
    }
    throw new Error(`irAlPaso('${destino}'): no se alcanzó el paso.`);
}

/**
 * Guarda una venta en Presupuesto por la misma API que usa el formulario (/Venta/CreateAjax), con el primer cliente y los
 * primeros productos con stock que devuelven los buscadores. Devuelve null si el entorno no tiene esos datos.
 * @param {import('playwright/test').Page} page
 * @param {{ cliente?: string, producto?: string, productos?: number, cantidad?: number, descuento?: number, tipoPago?: string }} [opciones]
 * @returns {Promise<string|null>} Id de la venta
 */
async function crearVenta(page, { cliente = 'an', producto = 'an', productos = 1, cantidad = 1, descuento = 0, tipoPago = TIPO_PAGO.Efectivo } = {}) {
    // Cualquier pantalla autenticada trae el token antifalsificación.
    const inicio = await (await page.request.get('/Venta')).text();
    const token = inicio.match(/<meta name="csrf-token" content="([^"]+)"/)?.[1];
    if (!token) throw new Error('crearVenta: la pantalla de Ventas no trajo el token antifalsificación.');

    const buscar = async (/** @type {string} */ url) => {
        const resp = await page.request.get(url);
        expect(resp.ok(), `${url} respondió ${resp.status()}`).toBeTruthy();
        return resp.json();
    };
    const [clienteElegido] = await buscar(`/api/ventas/BuscarClientes?term=${encodeURIComponent(cliente)}`);
    /** @type {any[]} */
    const elegidos = [];
    for (const termino of [producto, 'el', 'or', 'is', 'ar', 'ro', 'al']) {
        for (const p of await buscar(`/api/ventas/BuscarProductos?term=${encodeURIComponent(termino)}&soloConStock=true`)) {
            // Uno con unidades identificadas exige elegir cuál se lleva: no sirve para una venta de paso.
            if (elegidos.length < productos && !p.requiereNumeroSerie && !elegidos.some((e) => e.id === p.id)) elegidos.push(p);
        }
        if (elegidos.length === productos) break;
    }
    if (!clienteElegido || elegidos.length < productos) return null;

    /** @type {Record<string, string>} */
    const form = {
        ClienteId: String(clienteElegido.id),
        FechaVenta: new Date().toLocaleDateString('en-CA', { timeZone: 'America/Argentina/Buenos_Aires' }),
        Estado: 'Presupuesto', TipoPago: tipoPago, TieneEnvio: 'false', IdempotencyKey: randomUUID(),
    };
    elegidos.forEach((p, i) => {
        form[`Detalles[${i}].ProductoId`] = String(p.id);
        form[`Detalles[${i}].Cantidad`] = String(cantidad);
        form[`Detalles[${i}].PrecioUnitario`] = String(p.precioVenta);
        form[`Detalles[${i}].Descuento`] = String(descuento);
    });
    const resp = await page.request.post('/Venta/CreateAjax', { form, headers: { RequestVerificationToken: token } });
    const cuerpo = await resp.json();
    if (!cuerpo.success) throw new Error(`crearVenta: ${resp.status()} ${JSON.stringify(cuerpo).slice(0, 400)}`);
    // Con crédito personal responde ventaId; en las demás formas de pago, la dirección del detalle.
    return String(cuerpo.ventaId ?? cuerpo.redirectUrl.match(/\/Details\/(\d+)/)?.[1]);
}

/**
 * Abre la venta para completarla. Sin `paso`, se abre en el primero que falte o en «Revisar y confirmar».
 * @param {import('playwright/test').Page} page
 * @param {string|number} id
 * @param {string} [paso]
 */
async function abrirVenta(page, id, paso) {
    await page.goto(`/Venta/Edit/${id}${paso ? `?paso=${PASO_DEL_BLOQUE[paso] ?? paso}` : ''}`, { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#venta-form')).toBeVisible({ timeout: 15_000 });
    await cerrarAvisoDatosClienteSiAbierto(page);
}

module.exports = {
    crearVenta,
    abrirVenta,
    cerrarAvisoDatosClienteSiAbierto,
    CTA_PRIMARIO_VISIBLE,
    ORDEN_PASOS,
    pasoActual,
    irAlPaso,
    TIPO_PAGO,
    TIPO_PAGO_BADGE,
    searchAndSelectClient,
    activarFiltroStock,
    addProduct,
    addTwoDistinctProducts,
    waitForDiagnostico,
    openPagoItemModal,
    configurePagoItem,
    setGlobalTipoPago,
    ensureConfirmarHabilitado,
    ensureVendedorSeleccionado,
};
