/* credito-pagar-cuota.js — La aritmética del cobro pertenece al servidor. */

document.addEventListener('DOMContentLoaded', function () {
    'use strict';

    var creditoModule = (window.TheBury && window.TheBury.CreditoModule) || {};
    var root = document.querySelector('[data-credito-pago]');
    if (!root) return;

    var form = root.querySelector('[data-credito-pago-form]');
    var monto = root.querySelector('[data-pago-monto]');
    var medio = root.querySelector('[data-pago-medio]');
    var pagarTotal = root.querySelector('[data-pago-total]');
    var confirmar = root.querySelector('[data-pago-confirmar]');
    var estado = root.querySelector('[data-pago-preview-status]');
    var rowVersion = root.querySelector('[data-pago-rowversion]');
    var conflicto = root.querySelector('[data-pago-conflicto]');
    if (!form || !monto || !medio || !confirmar || !estado) return;

    var endpoint = form.getAttribute('data-pago-preview-url');
    var previewValida = form.getAttribute('data-preview-valid') === 'true';
    var resultadoPresente = form.getAttribute('data-result-present') === 'true';
    var solicitudActual = null;
    var temporizador = null;
    var enviando = false;
    var dinero = new Intl.NumberFormat('es-AR', {
        style: 'currency',
        currency: 'ARS',
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });

    function escribirCampo(nombre, valor, formatearDinero) {
        var elemento = root.querySelector('[data-preview-field="' + nombre + '"]');
        if (!elemento) return;
        elemento.textContent = formatearDinero ? dinero.format(valor) : valor;
    }

    // Delegado a CreditoModule.formatearFechaIso (credito-module.js), compartido con
    // credito-adelanto.js.
    function formatearFechaIso(valor) {
        return typeof creditoModule.formatearFechaIso === 'function'
            ? creditoModule.formatearFechaIso(valor)
            : valor;
    }

    function actualizarConfirmacion() {
        confirmar.disabled = resultadoPresente || enviando || !previewValida;
    }

    function invalidarPreview(mensaje) {
        previewValida = false;
        form.setAttribute('data-preview-valid', 'false');
        estado.textContent = mensaje || 'Previsualización pendiente.';
        actualizarConfirmacion();
    }

    // Delegado a CreditoModule.mensajeError (credito-module.js), compartido con
    // credito-adelanto.js.
    function mensajeError(payload, fallback) {
        return typeof creditoModule.mensajeError === 'function'
            ? creditoModule.mensajeError(payload, fallback)
            : fallback;
    }

    function aplicarPreview(payload) {
        escribirCampo('importeIngresado', payload.importeIngresado, true);
        escribirCampo('aplicadoPunitorio', payload.aplicadoPunitorio, true);
        escribirCampo('aplicadoCapital', payload.aplicadoCapital, true);
        escribirCampo('excedente', payload.excedente, true);
        escribirCampo('etiquetaAjusteMedioPago', payload.etiquetaAjusteMedioPago, false);
        escribirCampo('recargoMedioPago', payload.recargoMedioPago, true);
        escribirCampo('totalCaja', payload.totalCaja, true);
        escribirCampo('punitorioRestante', payload.punitorioRestante, true);
        escribirCampo('capitalRestante', payload.capitalRestante, true);
        escribirCampo('estadoEstimadoTexto', payload.estadoEstimadoTexto, false);
        escribirCampo('fechaComercial', formatearFechaIso(payload.fechaComercial), false);

        // Fase 4.3: cuota en dólares. Los importes en dólares y la cotización los calcula el servidor; acá solo se presentan.
        if (payload.dolares) {
            var usd = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
            var d = payload.dolares;
            var idCotizacion = root.querySelector('[data-dolares-cotizacion-id]');
            if (idCotizacion && d.tipoCambioId) idCotizacion.value = d.tipoCambioId;
            escribirCampo('usdTipoCambio', '$ ' + new Intl.NumberFormat('es-AR', { minimumFractionDigits: 4, maximumFractionDigits: 4 }).format(d.tipoCambio), false);
            escribirCampo('usdAcreditados', 'US$ ' + usd.format(d.usdAcreditados), false);
            escribirCampo('usdPesosAplicados', d.pesosAplicados, true);
            escribirCampo('usdPesosNoAplicados', d.pesosNoAplicados, true);
            escribirCampo('usdSaldoRestante', 'US$ ' + usd.format(d.saldoUsdRestante), false);
            // 4.7: desglose informado antes de confirmar.
            escribirCampo('usdDesglose', 'US$\u00a0' + usd.format(d.usdAPunitorio || 0) + ' · US$\u00a0' + usd.format(d.usdACuota || 0), false);
            escribirCampo('usdAjuste', d.ajusteMedioPago || 0, true);
            escribirCampo('usdTotalACobrar', d.totalACobrar || 0, true);
            escribirCampo('usdDiferencia', d.diferenciaCambio || 0, true);
        }

        if (rowVersion && payload.cuotaRowVersionBase64) {
            rowVersion.value = payload.cuotaRowVersionBase64;
        }

        previewValida = true;
        form.setAttribute('data-preview-valid', 'true');
        estado.textContent = 'Previsualización calculada por el servidor.';
        actualizarConfirmacion();
    }

    function mostrarConflicto(admite) {
        var total = pagarTotal ? pagarTotal.getAttribute('data-total-cobrable') : '';
        var importe = monto.value.trim();
        var parte = function (nombre) { return conflicto.querySelector('[data-pago-conflicto-' + nombre + ']'); };
        parte('importe').textContent = '$ ' + importe;
        parte('total').textContent = admite && total ? dinero.format(Number(total)) : 'No disponible';
        parte('supera').hidden = !(admite && total && Number(importe.replace(',', '.')) > Number(total));
        parte('admite').hidden = !admite;
        parte('no-admite').hidden = admite;
        conflicto.hidden = false;
        conflicto.scrollIntoView({ block: 'nearest' });
    }

    // DEF-26: la vista previa rechazó la versión de la cuota. Se vuelven a leer sus datos (GET, sin reenviar nada) y se
    // reemplaza solo lo informativo: lo que completó el operador queda como está.
    async function actualizarCuota(signal) {
        var seccion = root.querySelector('[data-pago-datos]');
        if (!seccion || !rowVersion || !conflicto) return false;

        var respuesta = await fetch(form.getAttribute('action'), { credentials: 'same-origin', signal: signal });
        if (!respuesta.ok || respuesta.redirected) return false;
        // Contenido de <template>: queda inerte, así los <style> de la pantalla no chocan con la CSP (DOMParser sí los evalúa).
        var plantilla = document.createElement('template');
        plantilla.innerHTML = await respuesta.text();
        var documento = plantilla.content;
        var seccionNueva = documento.querySelector('[data-pago-datos]');
        var versionNueva = documento.querySelector('[data-pago-rowversion]');
        // Misma versión: el rechazo es por otra causa y vale el mensaje del servidor.
        if (signal.aborted || !seccionNueva || !versionNueva || !versionNueva.value || versionNueva.value === rowVersion.value) return false;

        rowVersion.value = versionNueva.value;
        var admite = seccionNueva.getAttribute('data-puede-confirmar') === 'true';
        seccion.replaceWith(document.importNode(seccionNueva, true));
        root.querySelectorAll('[data-preview-field]').forEach(function (campo) {
            if (campo.getAttribute('data-preview-field') !== 'etiquetaAjusteMedioPago') campo.textContent = '—';
        });
        if (pagarTotal) {
            var totalNuevo = documento.querySelector('[data-pago-total]');
            pagarTotal.setAttribute('data-total-cobrable', totalNuevo ? totalNuevo.getAttribute('data-total-cobrable') : '');
            pagarTotal.disabled = !totalNuevo || !admite;
        }
        mostrarConflicto(admite);
        return true;
    }

    async function solicitarPreview() {
        if (!endpoint || !monto.value.trim() || !medio.value) {
            invalidarPreview('Completá el importe y el medio de pago.');
            return;
        }

        if (solicitudActual) solicitudActual.abort();
        var propia = new AbortController();
        solicitudActual = propia;
        estado.textContent = 'Calculando previsualización…';

        try {
            var response = await fetch(endpoint, {
                method: 'POST',
                body: new FormData(form),
                credentials: 'same-origin',
                headers: { 'X-Requested-With': 'XMLHttpRequest' },
                signal: propia.signal
            });
            var payload = await response.json().catch(function () { return null; });
            // Los datos cambiaron mientras se calculaba: esta respuesta ya no describe lo que se va a enviar.
            if (propia.signal.aborted) return;
            if (!response.ok) {
                if (response.status === 409 && await actualizarCuota(propia.signal)) {
                    invalidarPreview('Los datos de la cuota se actualizaron. Revisalos y volvé a previsualizar.');
                    return;
                }
                if (propia.signal.aborted) return;
                invalidarPreview(mensajeError(payload,
                    response.status === 409
                        ? 'La cuota cambió. Recargá la pantalla antes de continuar.'
                        : 'No se pudo calcular la previsualización.'));
                return;
            }
            aplicarPreview(payload);
        } catch (error) {
            if (error.name !== 'AbortError') {
                invalidarPreview('No se pudo conectar para calcular la previsualización.');
            }
        } finally {
            if (solicitudActual === propia) solicitudActual = null;
        }
    }

    function programarPreview() {
        if (solicitudActual) solicitudActual.abort();
        invalidarPreview('Previsualización pendiente…');
        window.clearTimeout(temporizador);
        temporizador = window.setTimeout(solicitarPreview, 350);
    }

    monto.addEventListener('input', programarPreview);
    monto.addEventListener('blur', function () {
        window.clearTimeout(temporizador);
        solicitarPreview();
    });
    medio.addEventListener('change', solicitarPreview);

    if (pagarTotal) {
        pagarTotal.addEventListener('click', function () {
            monto.value = pagarTotal.getAttribute('data-total-cobrable') || '';
            monto.focus();
            solicitarPreview();
        });
    }

    form.addEventListener('submit', function (event) {
        if (enviando || !previewValida) {
            event.preventDefault();
            estado.textContent = enviando
                ? 'El pago ya se está enviando.'
                : 'Esperá una previsualización válida antes de confirmar.';
            return;
        }
        // Se bloquea en el acto; si otro handler del mismo submit (jQuery Validate) cancela el envío, se libera.
        enviando = true;
        confirmar.disabled = true;
        confirmar.setAttribute('aria-disabled', 'true');
        estado.textContent = 'Registrando pago…';
        window.setTimeout(function () {
            if (!event.defaultPrevented) return;
            enviando = false;
            confirmar.removeAttribute('aria-disabled');
            estado.textContent = 'Revisá los datos marcados antes de confirmar.';
            actualizarConfirmacion();
        }, 0);
    });

    var revisar = root.querySelector('[data-pago-revisar]');
    if (revisar) {
        revisar.addEventListener('click', async function () {
            await solicitarPreview();
            // En pantallas angostas la previsualización queda debajo del formulario.
            estado.scrollIntoView({ block: 'nearest' });
        });
    }

    actualizarConfirmacion();

    if (conflicto && !conflicto.hidden) conflicto.focus();

    var primerError = root.querySelector('.field-validation-error, .validation-summary-errors');
    if (primerError) primerError.focus({ preventScroll: false });
});
