/**
 * venta-devolucion-modal.js — panel para registrar una devolución desde una venta (_VentaDevolucionModal.cshtml).
 * Lo abre cualquier [data-open-devolucion-modal] con data-venta-id. El foco, Escape y la vuelta al botón los resuelve <dialog>; cerrar no
 * borra lo cargado: si se abre de nuevo la misma venta, sigue ahí con los importes al día.
 */
(() => {
    'use strict';

    const panel = document.getElementById('modal-devolucion-venta');
    if (!panel) return;

    const { formatCurrency: pesos, escapeHtml: escapar } = window.TheBury;
    const el = (id) => document.getElementById(id);
    const form = el('form-devolucion-venta');
    const errorBox = el('devolucion-modal-error');
    const cargando = el('devolucion-modal-loading');
    const cuerpo = el('devolucion-modal-body');
    const exito = el('devolucion-modal-exito');
    const lista = el('devolucion-items-body');
    const motivo = el('devolucion-motivo');
    const descripcion = el('devolucion-descripcion');
    const registrar = el('btn-submit-devolucion');
    const ver = el('devolucion-ver');
    const estados = JSON.parse(panel.dataset.estadosProducto || '[]');
    const notaCredito = form.querySelector('input[name="TipoResolucion"][value="0"]');
    const reembolso = form.querySelector('input[name="TipoResolucion"][value="1"]');
    const explicacionReembolso = reembolso.closest('label').querySelector('[data-explicacion]');
    const textoReembolso = explicacionReembolso.textContent;

    let venta = null;
    let pedido = 0;
    let enviando = false;

    // ------------------------------------------------------------ Avisos y errores
    function avisar(mensaje) {
        errorBox.textContent = mensaje;
        errorBox.hidden = false;
        // El contenido se recorre por dentro: sin esto el aviso quedaría fuera de la vista.
        errorBox.scrollIntoView({ block: 'nearest' });
    }

    function limpiarAviso() {
        errorBox.textContent = '';
        errorBox.hidden = true;
    }

    /** Error junto al campo; sin mensaje, lo quita. Devuelve true si el campo está bien. */
    function marcar(control, error, mensaje) {
        control.dataset.ayuda ??= control.getAttribute('aria-describedby') || '';
        error.textContent = mensaje;
        control.toggleAttribute('aria-invalid', false);
        if (mensaje) control.setAttribute('aria-invalid', 'true');
        const descripciones = [mensaje ? error.id : '', control.dataset.ayuda].filter(Boolean).join(' ');
        if (descripciones) control.setAttribute('aria-describedby', descripciones);
        else control.removeAttribute('aria-describedby');
        return !mensaje;
    }

    // ------------------------------------------------------------ Productos e importes
    const filas = () => [...lista.children].map((fila) => ({
        fila,
        item: venta.items[Number(fila.dataset.index)],
        casilla: fila.querySelector('.devolucion-item-check'),
        cantidad: fila.querySelector('.devolucion-item-cantidad'),
        estado: fila.querySelector('.devolucion-item-estado'),
        importe: fila.querySelector('.devolucion-item-importe')
    }));

    // P-02: mismo criterio que DevolucionService.SubtotalDevolucion: la devolución que agota las unidades reintegra el remanente
    // (lo cobrado menos lo ya devuelto); si no, precio unitario reintegrable x cantidad con tope en el remanente. El servidor VERIFICA
    // el importe enviado (ImporteEsperado) y rechaza la confirmación si cambió (otra devolución concurrente).
    function importeDeItem(item, cantidad) {
        if (!(cantidad > 0)) return 0;
        const remanente = Number(item.remanente || 0);
        if (cantidad === Number(item.cantidadDisponible)) return remanente;
        return Math.min(Math.round(cantidad * Number(item.precioUnitario) * 100) / 100, remanente);
    }

    const cantidadValida = ({ item, cantidad }) =>
        /^\d+$/.test(cantidad.value.trim()) && Number(cantidad.value) >= 1 && Number(cantidad.value) <= item.cantidadDisponible;

    /** Lo que ayuda a elegir: cuánto se devuelve por unidad y, si la venta traía varias, cuántas quedan. */
    function detalleDe(item) {
        if (item.cantidadDisponible < 1) return 'Ya está en otra devolución.';
        if (item.cantidadVendida === 1) return pesos(item.precioUnitario);
        const quedan = item.cantidadDisponible === 1 ? 'queda 1' : `quedan ${item.cantidadDisponible}`;
        return `${pesos(item.precioUnitario)} cada uno · ${quedan} por devolver`;
    }

    function dibujar(items, previo) {
        lista.innerHTML = items.map((item, i) => {
            const nombre = escapar(item.productoNombre);
            return `
            <li class="devolucion-item" data-index="${i}">
                <input type="hidden" name="Items[${i}].ProductoId" value="${item.productoId}" />
                <input type="hidden" name="Items[${i}].ProductoNombre" value="${nombre}" />
                <input type="hidden" name="Items[${i}].ProductoCodigo" value="${escapar(item.productoCodigo)}" />
                <input type="hidden" name="Items[${i}].CantidadDisponible" value="${item.cantidadDisponible}" />
                <input type="hidden" name="Items[${i}].PrecioUnitario" value="${item.precioUnitario}" />
                <input type="hidden" class="devolucion-item-importe" name="Items[${i}].ImporteEsperadoCentavos" value="" />
                <label class="erp-opcion devolucion-opcion">
                    <input type="checkbox" id="devolucion-item-${i}" class="devolucion-item-check" name="Items[${i}].Seleccionado" value="true" ${item.cantidadDisponible < 1 ? 'disabled' : ''} />
                    <span><strong>${nombre}</strong><span class="erp-campo__ayuda">${escapar(detalleDe(item))}</span></span>
                </label>
                <input type="hidden" name="Items[${i}].Seleccionado" value="false" />
                <div class="devolucion-item__datos" hidden>
                    <div class="erp-campo devolucion-item__cantidad" ${item.cantidadDisponible === 1 ? 'hidden' : ''}>
                        <label for="devolucion-cantidad-${i}">Cantidad</label>
                        <input type="number" inputmode="numeric" id="devolucion-cantidad-${i}" class="devolucion-item-cantidad input-erp" name="Items[${i}].CantidadDevolver"
                               min="1" max="${item.cantidadDisponible}" value="1" aria-label="Cantidad a devolver de ${nombre}" disabled />
                        <p id="devolucion-cantidad-${i}-error" class="erp-campo__error"></p>
                    </div>
                    <div class="erp-campo">
                        <label for="devolucion-estado-${i}">Cómo vuelve</label>
                        <select id="devolucion-estado-${i}" class="devolucion-item-estado select-erp" name="Items[${i}].EstadoProducto"
                                aria-label="Cómo vuelve ${nombre}" aria-describedby="devolucion-estado-${i}-destino" disabled>
                            <option value="">Elegí cómo vuelve</option>
                            ${estados.map((e) => `<option value="${e.value}">${escapar(e.label)}</option>`).join('')}
                        </select>
                        <p id="devolucion-estado-${i}-destino" class="erp-campo__ayuda" aria-live="polite"></p>
                        <p id="devolucion-estado-${i}-error" class="erp-campo__error"></p>
                    </div>
                </div>
            </li>`;
        }).join('');

        const disponibles = items.filter((item) => item.cantidadDisponible > 0).length;
        for (const f of filas()) {
            if (f.casilla.disabled) continue;
            const antes = previo?.get(f.item.productoId);
            // Un solo producto para devolver: ya viene elegido.
            f.casilla.checked = antes ? antes.elegido : disponibles === 1;
            if (antes) {
                f.cantidad.value = Math.min(Number(antes.cantidad) || 1, f.item.cantidadDisponible);
                f.estado.value = antes.estado;
            }
            alternar(f);
        }
    }

    function alternar({ fila, casilla, cantidad, estado }) {
        cantidad.disabled = estado.disabled = !casilla.checked;
        fila.querySelector('.devolucion-item__datos').hidden = !casilla.checked;
        el(`${estado.id}-destino`).textContent = estados.find((e) => String(e.value) === estado.value)?.destino ?? '';
    }

    function calcular() {
        let total = 0;
        let precioLista = 0;
        let descuentos = 0;
        let ajuste = 0;
        for (const f of filas()) {
            const cuenta = f.casilla.checked && cantidadValida(f);
            const cantidad = cuenta ? Number(f.cantidad.value) : 0;
            const importe = importeDeItem(f.item, cantidad);
            f.importe.value = cuenta ? String(Math.round(importe * 100)) : '';
            if (!cuenta) continue;
            const parte = f.item.cantidadVendida > 0 ? cantidad / f.item.cantidadVendida : 0;
            total += importe;
            precioLista += f.item.valorLista * parte;
            descuentos += f.item.descuentos * parte;
            ajuste += f.item.ajusteMedioPago * parte;
        }
        el('devolucion-total-seleccionado').textContent = pesos(total);

        const redondeo = total - (precioLista - descuentos + ajuste);
        const hay = (valor) => Math.abs(valor) >= 0.005;
        const renglon = (id, valor, visible = true) => {
            el(id).hidden = !visible;
            el(id).querySelector('[data-valor]').textContent = (valor < 0 ? '− ' : '') + pesos(Math.abs(valor));
        };
        // Sin descuentos ni recargos, el importe es el precio: no hay nada que explicar.
        el('devolucion-desglose').hidden = !(total > 0) || !(hay(descuentos) || hay(ajuste) || hay(redondeo));
        renglon('devolucion-desglose-lista', precioLista);
        renglon('devolucion-desglose-descuentos', -descuentos, hay(descuentos));
        el('devolucion-desglose-ajuste').querySelector('[data-label]').textContent = `${ajuste < 0 ? 'Descuento' : 'Recargo'} por la forma de pago`;
        renglon('devolucion-desglose-ajuste', ajuste, hay(ajuste));
        renglon('devolucion-desglose-redondeo', redondeo, hay(redondeo));
        renglon('devolucion-desglose-total', total);
    }

    // ------------------------------------------------------------ Validación (el servidor vuelve a validar todo)
    // Cada una marca su campo y devuelve el control con error, o null.
    const validar = {
        items() {
            const todas = filas();
            const primera = todas.find((f) => !f.casilla.disabled)?.casilla;
            const mensaje = todas.some((f) => f.casilla.checked) ? '' : 'Elegí qué producto devuelve.';
            return !primera || marcar(primera, el('devolucion-items-error'), mensaje) ? null : primera;
        },
        cantidad(f) {
            const mensaje = !f.casilla.checked || cantidadValida(f) ? '' : `Poné un número entre 1 y ${f.item.cantidadDisponible}.`;
            return marcar(f.cantidad, el(`${f.cantidad.id}-error`), mensaje) ? null : f.cantidad;
        },
        estado(f) {
            const mensaje = !f.casilla.checked || f.estado.value ? '' : 'Elegí cómo vuelve el producto.';
            return marcar(f.estado, el(`${f.estado.id}-error`), mensaje) ? null : f.estado;
        },
        motivo() {
            return marcar(motivo, el('devolucion-motivo-error'), motivo.value ? '' : 'Elegí un motivo.') ? null : motivo;
        },
        descripcion() {
            const faltan = 20 - descripcion.value.trim().length;
            const mensaje = faltan <= 0 ? '' : faltan === 20 ? 'Contá qué pasó.' : `Contá un poco más: ${faltan === 1 ? 'falta 1 letra' : `faltan ${faltan} letras`}.`;
            return marcar(descripcion, el('devolucion-descripcion-error'), mensaje) ? null : descripcion;
        }
    };

    const primerError = () => [
        validar.items(),
        ...filas().flatMap((f) => [validar.cantidad(f), validar.estado(f)]),
        validar.motivo(),
        validar.descripcion()
    ].find(Boolean);

    // ------------------------------------------------------------ Abrir y cargar
    /** cargando | cuerpo | bloqueada (solo el aviso) | exito */
    function mostrar(parte) {
        cargando.hidden = parte !== 'cargando';
        cuerpo.hidden = parte !== 'cuerpo';
        exito.hidden = parte !== 'exito';
        registrar.hidden = parte === 'exito' || parte === 'bloqueada';
        registrar.disabled = parte !== 'cuerpo';
        ver.hidden = parte !== 'exito';
        el('devolucion-total').hidden = parte !== 'cuerpo';
        panel.querySelector('[data-dialogo-cerrar]').textContent = parte === 'exito' ? 'Cerrar' : 'Volver';
    }

    /** Trae la venta con lo que hoy se puede devolver. Conserva lo ya cargado si es la misma venta. */
    async function cargar(ventaId) {
        const turno = ++pedido;
        const misma = String(venta?.id) === String(ventaId);
        const previo = misma
            ? new Map(filas().map((f) => [f.item.productoId, { elegido: f.casilla.checked, cantidad: f.cantidad.value, estado: f.estado.value }]))
            : null;

        const respuesta = await fetch(`${panel.dataset.contextUrl}?ventaId=${encodeURIComponent(ventaId)}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        const datos = await respuesta.json().catch(() => null);
        if (turno !== pedido) return;
        if (!respuesta.ok || !datos?.success) throw new Error(datos?.message || 'No se pudo cargar la venta. Volvé a intentar.');

        venta = datos.venta;
        if (!misma) {
            form.reset();
            [[motivo, 'devolucion-motivo-error'], [descripcion, 'devolucion-descripcion-error']].forEach(([control, error]) => marcar(control, el(error), ''));
            el('devolucion-items-error').textContent = '';
        }
        el('devolucion-venta-id').value = venta.id;
        el('devolucion-cliente-id').value = venta.clienteId;
        el('devolucion-venta-resumen').textContent = `Venta ${venta.numero} · ${venta.clienteNombre} · ${venta.fechaVenta}`;
        reembolso.disabled = !venta.permiteImpactoCaja;
        if (reembolso.disabled && reembolso.checked) notaCredito.checked = true;
        explicacionReembolso.textContent = !venta.permiteImpactoCaja ? venta.mensajeCaja
            : venta.cobradaEnDolares ? 'Se le devuelven los dólares que pagó. Salen de la caja al completar la devolución.' : textoReembolso;
        dibujar(venta.items || [], previo);
        calcular();
        if (venta.motivoBloqueo) avisar(venta.motivoBloqueo);
        mostrar(venta.motivoBloqueo ? 'bloqueada' : 'cuerpo');
    }

    function abrir(ventaId) {
        limpiarAviso();
        if (String(venta?.id) !== String(ventaId)) el('devolucion-venta-resumen').textContent = '';
        mostrar('cargando');
        if (!panel.open) panel.showModal();
        cargar(ventaId).catch((error) => {
            venta = null;
            lista.replaceChildren();
            avisar(error.message);
            mostrar('bloqueada');
        });
    }

    // ------------------------------------------------------------ Registrar
    async function enviar(evento) {
        evento.preventDefault();
        if (enviando || registrar.disabled) return;
        limpiarAviso();
        const conError = primerError();
        if (conError) {
            conError.focus();
            return;
        }

        enviando = true;
        registrar.disabled = true;
        registrar.textContent = 'Registrando…';
        try {
            const respuesta = await fetch(panel.dataset.submitUrl, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            const datos = await respuesta.json().catch(() => null);
            if (!respuesta.ok || !datos?.success) {
                // Pudo cambiar lo que queda por devolver: se vuelve a traer y lo cargado sigue en pantalla.
                await cargar(venta.id).catch(() => {});
                avisar(datos?.message || 'No se pudo registrar la devolución. Revisá los datos y volvé a intentar.');
                return;
            }
            el('devolucion-exito-texto').textContent = `Devolución ${datos.numeroDevolucion} registrada`;
            ver.href = datos.url;
            venta = null;
            lista.replaceChildren();
            form.reset();
            mostrar('exito');
            ver.focus();
        } catch {
            avisar('No hay conexión con el sistema. Antes de volver a registrar, fijate en Devoluciones si ya quedó cargada.');
        } finally {
            enviando = false;
            registrar.textContent = 'Registrar devolución';
            registrar.disabled = cuerpo.hidden;
        }
    }

    // ------------------------------------------------------------ Eventos
    document.addEventListener('click', (evento) => {
        const disparador = evento.target.closest('[data-open-devolucion-modal]');
        const ventaId = disparador?.dataset.ventaId || disparador?.dataset.devolucionVentaId;
        if (!ventaId) return;
        evento.preventDefault();
        abrir(ventaId);
    });

    lista.addEventListener('change', ({ target }) => {
        const f = filas().find(({ fila }) => fila.contains(target));
        alternar(f);
        calcular();
        if (target === f.estado) {
            validar.estado(f);
        } else if (target === f.cantidad) {
            validar.cantidad(f);
        } else {
            validar.items();
            if (!f.casilla.checked) {
                validar.cantidad(f);
                validar.estado(f);
            }
        }
    });
    lista.addEventListener('input', ({ target }) => {
        if (target.matches('.devolucion-item-cantidad')) calcular();
    });
    motivo.addEventListener('change', validar.motivo);
    descripcion.addEventListener('change', validar.descripcion);
    descripcion.addEventListener('input', () => { if (descripcion.hasAttribute('aria-invalid')) validar.descripcion(); });
    form.addEventListener('submit', enviar);
})();
