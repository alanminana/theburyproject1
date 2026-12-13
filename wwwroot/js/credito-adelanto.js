/* credito-adelanto.js — La aritmética del adelanto pertenece al servidor.
   El adelanto no tiene importe editable: siempre cancela el total autoritativo
   (capital pendiente + punitorio aplicado pendiente) que calcula el servidor. */

document.addEventListener('DOMContentLoaded', function () {
    'use strict';

    var creditoModule = (window.TheBury && window.TheBury.CreditoModule) || {};
    var root = document.querySelector('[data-credito-adelanto]');
    if (!root) return;

    var form = root.querySelector('[data-credito-adelanto-form]');
    var medio = root.querySelector('[data-adelanto-medio]');
    var confirmar = root.querySelector('[data-adelanto-confirmar]');
    var estado = root.querySelector('[data-adelanto-preview-status]');
    var rowVersion = root.querySelector('[data-adelanto-rowversion]');
    var conflicto = root.querySelector('[data-adelanto-conflicto]');
    if (!form || !medio || !confirmar || !estado) return;

    var endpoint = form.getAttribute('data-adelanto-preview-url');
    var previewValida = form.getAttribute('data-preview-valid') === 'true';
    var resultadoPresente = form.getAttribute('data-result-present') === 'true';
    var solicitudActual = null;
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
    // credito-pagar-cuota.js.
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
    // credito-pagar-cuota.js.
    function mensajeError(payload, fallback) {
        return typeof creditoModule.mensajeError === 'function'
            ? creditoModule.mensajeError(payload, fallback)
            : fallback;
    }

    function aplicarPreview(payload) {
        escribirCampo('aplicadoCapital', payload.aplicadoCapital, true);
        escribirCampo('aplicadoPunitorio', payload.aplicadoPunitorio, true);
        escribirCampo('etiquetaAjusteMedioPago', payload.etiquetaAjusteMedioPago, false);
        escribirCampo('recargoMedioPago', payload.recargoMedioPago, true);
        escribirCampo('totalCaja', payload.totalCaja, true);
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

    // DEF-26: la vista previa rechazó la versión de la cuota. Se vuelven a leer sus datos (GET, sin reenviar nada). La
    // cuota adelantable puede haber pasado a ser otra, así que también se actualiza su número.
    async function actualizarCuota(signal) {
        var seccion = root.querySelector('[data-adelanto-datos]');
        if (!seccion || !rowVersion || !conflicto) return false;

        var documento = await creditoModule.releerPantalla(form.getAttribute('action'), signal);
        if (!documento) return false;
        var seccionNueva = documento.querySelector('[data-adelanto-datos]');
        var versionNueva = documento.querySelector('[data-adelanto-rowversion]');
        // Misma versión: el rechazo es por otra causa y vale el mensaje del servidor.
        if (signal.aborted || !seccionNueva || !versionNueva || !versionNueva.value || versionNueva.value === rowVersion.value) return false;

        rowVersion.value = versionNueva.value;
        var admite = seccionNueva.getAttribute('data-puede-confirmar') === 'true';
        var numero = seccionNueva.getAttribute('data-cuota-numero');
        var total = seccionNueva.getAttribute('data-total-cobrable');
        seccion.replaceWith(document.importNode(seccionNueva, true));
        creditoModule.limpiarPreview(root);
        root.querySelectorAll('[data-adelanto-cuota-numero]').forEach(function (elemento) { elemento.textContent = numero; });
        conflicto.querySelector('[data-adelanto-conflicto-total]').textContent = total ? dinero.format(Number(total)) : 'No disponible';
        conflicto.querySelector('[data-adelanto-conflicto-admite]').hidden = !admite;
        conflicto.querySelector('[data-adelanto-conflicto-no-admite]').hidden = admite;
        conflicto.hidden = false;
        conflicto.scrollIntoView({ block: 'nearest' });
        return true;
    }

    async function solicitarPreview() {
        if (!endpoint || !medio.value) {
            invalidarPreview('Seleccioná un medio de pago.');
            return;
        }

        if (solicitudActual) solicitudActual.abort();
        var propia = new AbortController();
        solicitudActual = propia;
        // La vista previa del medio anterior deja de servir mientras se calcula la nueva.
        invalidarPreview('Calculando previsualización…');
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

    medio.addEventListener('change', solicitarPreview);

    form.addEventListener('submit', function (event) {
        if (enviando || !previewValida) {
            event.preventDefault();
            estado.textContent = enviando
                ? 'El adelanto ya se está enviando.'
                : 'Esperá una previsualización válida antes de confirmar.';
            return;
        }
        // Se bloquea en el acto; si otro handler del mismo submit (jQuery Validate) cancela el envío, se libera.
        enviando = true;
        confirmar.disabled = true;
        confirmar.setAttribute('aria-disabled', 'true');
        estado.textContent = 'Registrando adelanto…';
        window.setTimeout(function () {
            if (!event.defaultPrevented) return;
            enviando = false;
            confirmar.removeAttribute('aria-disabled');
            estado.textContent = 'Revisá los datos marcados antes de confirmar.';
            actualizarConfirmacion();
        }, 0);
    });

    actualizarConfirmacion();

    // El resultado ya viene calculado por el servidor en el GET inicial (mismo patrón que
    // credito-pagar-cuota.js): sólo se refetch al cambiar el medio de pago. Si no hay resultado
    // previo ni preview server-side, se pide una automáticamente al cargar la pantalla.
    // Tras un rechazo por cuota modificada no se previsualiza sola: la pide el operador una vez que revisó los datos.
    var conflictoPendiente = conflicto && !conflicto.hidden;
    if (!resultadoPresente && !previewValida && !conflictoPendiente) {
        solicitarPreview();
    }

    var revisar = root.querySelector('[data-adelanto-revisar]');
    if (revisar) {
        revisar.addEventListener('click', async function () {
            await solicitarPreview();
            // En pantallas angostas la previsualización queda debajo del formulario.
            estado.scrollIntoView({ block: 'nearest' });
        });
    }
    if (conflictoPendiente) conflicto.focus();

    var primerError = root.querySelector('.field-validation-error, .validation-summary-errors');
    if (primerError) primerError.focus({ preventScroll: false });
});
