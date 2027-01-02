/* credito-index.js — Credito/Index: las vistas «Cartera» y «En mora», las tarjetas plegables de cada cliente y el pago de varias cuotas.
   La búsqueda en vivo (erp-listado.js) reemplaza la región #creditos-resultados: los paneles y las tarjetas se buscan cada vez, los
   eventos van al documento y, con «listado:resultados», se ponen al día las cantidades de las pestañas y se descarta lo elegido. */

document.addEventListener('DOMContentLoaded', function () {
    var creditoModule = window.TheBury && window.TheBury.CreditoModule;
    var tabButtons = Array.from(document.querySelectorAll('[data-credito-tab]'));
    var tabActiva = 'creditos';
    var clientePanel = document.querySelector('[data-credito-cliente-panel]');
    var clientePanelContent = document.querySelector('[data-credito-cliente-panel-content]');
    var lastClientePanelTrigger = null;
    var selectedCuotasByCliente = new Map();
    // PUN-ML9-E: composición real (capital/punitorio aplicado/recargo/total) — nunca se calcula en
    // JS ni se lee de Cuota.MontoPunitorio; siempre viene de POST /Credito/PreviewPagoMultiple.
    var previewStateByCliente = new Map();
    var isPagoMultipleSubmitting = false;
    var isPagoMultipleLocked = false;
    var panelFetchController = null;
    var previewFetchController = null;
    var previewDebounceTimer = null;
    var currencyFormatter = new Intl.NumberFormat('es-AR', {
        style: 'currency',
        currency: 'ARS',
        minimumFractionDigits: 2
    });

    function setTabButtonState(button, isActive) {
        button.setAttribute('aria-selected', isActive ? 'true' : 'false');
        button.classList.toggle('border-primary', isActive);
        button.classList.toggle('text-primary', isActive);
        button.classList.toggle('bg-primary/10', isActive);
        button.classList.toggle('border-transparent', !isActive);
        button.classList.toggle('text-slate-400', !isActive);
    }

    function activateTab(target) {
        tabActiva = target;
        tabButtons.forEach(function (button) {
            setTabButtonState(button, button.getAttribute('data-credito-tab') === target);
        });

        var creditosPanel = document.getElementById('tab-creditos');
        var morasPanel = document.getElementById('tab-moras');

        if (creditosPanel) {
            creditosPanel.classList.toggle('hidden', target !== 'creditos');
            creditosPanel.classList.toggle('is-active', target === 'creditos');
        }

        if (morasPanel) {
            morasPanel.classList.toggle('hidden', target !== 'moras');
            morasPanel.classList.toggle('is-active', target === 'moras');
        }

        if (creditoModule && typeof creditoModule.refreshScrollAffordance === 'function') {
            creditoModule.refreshScrollAffordance(document);
            window.setTimeout(function () {
                creditoModule.refreshScrollAffordance(document);
            }, 120);
        }
    }

    function formatCurrency(value) {
        return currencyFormatter.format(value || 0);
    }

    function setText(root, selector, value) {
        if (!root) {
            return;
        }

        var element = root.querySelector(selector);
        if (element) {
            element.textContent = value;
        }
    }

    function getScopeKey(scope) {
        return scope ? (scope.getAttribute('data-credito-cliente-id') || '__default') : '__default';
    }

    function getSelectedCuotas(scope) {
        var key = getScopeKey(scope);
        if (!selectedCuotasByCliente.has(key)) {
            selectedCuotasByCliente.set(key, new Map());
        }

        return selectedCuotasByCliente.get(key);
    }

    function clearAllCuotaSelections() {
        selectedCuotasByCliente.clear();
        previewStateByCliente.clear();
    }

    function isInsideClienteSurface(target) {
        return !!(target && target.closest('[data-credito-cliente-panel], [data-credito-cliente-panel-content]'));
    }

    function getPanelScope(element) {
        return element ? element.closest('[data-credito-cliente-panel-content]') : clientePanelContent;
    }

    function getAntiForgeryToken() {
        var tokenInput = document.querySelector('[data-credito-antiforgery] input[name="__RequestVerificationToken"]')
            || document.querySelector('input[name="__RequestVerificationToken"]');
        return tokenInput ? tokenInput.value : '';
    }

    function getSelectedMedioPago(scope) {
        var root = scope || clientePanelContent;
        var medioPago = root ? root.querySelector('[data-credito-medio-pago]') : null;
        return medioPago ? medioPago.value.trim() : '';
    }

    function setPagoStatus(scope, type, message) {
        var root = scope || clientePanelContent;
        var status = root ? root.querySelector('[data-credito-pago-status]') : null;
        if (!status) {
            return;
        }

        status.textContent = message || '';
        status.classList.toggle('hidden', !message);
        status.classList.toggle('text-emerald-400', type === 'success');
        status.classList.toggle('text-red-400', type === 'error');
        status.classList.toggle('text-amber-400', type !== 'success' && type !== 'error');
    }

    function setPagoPendienteVisible(scope, isVisible) {
        setPagoStatus(scope, 'warning', isVisible ? 'Pago múltiple pendiente de backend' : '');
    }

    function readCuotaSelection(input) {
        return {
            id: input.getAttribute('data-cuota-id'),
            creditoId: input.getAttribute('data-credito-id'),
            // RowVersion capturado en el listado; se refresca con cada preview exitoso (más
            // reciente) para que la confirmación siempre envíe el valor más actualizado que se vio.
            rowVersion: input.getAttribute('data-cuota-rowversion') || ''
        };
    }

    function applyCuotaSelectedState(input, isSelected) {
        input.checked = isSelected;

        var row = input.closest('[data-credito-cliente-cuota]');
        if (row) {
            row.classList.toggle('bg-primary/5', isSelected);
        }
    }

    function restoreVisibleCuotas(scope) {
        var root = scope || clientePanelContent;
        if (!root) {
            return;
        }

        root.querySelectorAll('[data-credito-cuota-selector]').forEach(function (input) {
            if (input.disabled) {
                return;
            }

            applyCuotaSelectedState(input, getSelectedCuotas(root).has(input.getAttribute('data-cuota-id')));
        });
    }

    function getPreviewState(scope) {
        var key = getScopeKey(scope);
        if (!previewStateByCliente.has(key)) {
            previewStateByCliente.set(key, { signature: null, data: null, status: 'idle' });
        }

        return previewStateByCliente.get(key);
    }

    function buildSelectionSignature(scope) {
        var ids = getSelectedCuotaIds(scope).slice().sort(function (a, b) { return a - b; });
        return JSON.stringify({ ids: ids, medioPago: getSelectedMedioPago(scope) });
    }

    function placeholderPunitorioCell(cell) {
        cell.textContent = '';
        var span = document.createElement('span');
        span.className = 'muted-2';
        span.textContent = 'Al seleccionar';
        cell.appendChild(span);
    }

    function limpiarCeldasPunitorio(root) {
        root.querySelectorAll('[data-credito-cuota-punitorio-cell]').forEach(placeholderPunitorioCell);
    }

    // PUN-ML9-E: única fuente de "punitorio aplicado pendiente" por cuota — nunca
    // Cuota.MontoPunitorio. También refresca el RowVersion trackeado de cada cuota seleccionada
    // con el valor más reciente visto por el servidor, para que la confirmación no envíe uno
    // desactualizado.
    function aplicarDatosPreview(root, data) {
        var cuotasPorId = {};
        (data.cuotas || []).forEach(function (c) {
            cuotasPorId[String(c.cuotaId)] = c;
        });

        root.querySelectorAll('[data-credito-cuota-punitorio-cell]').forEach(function (cell) {
            var item = cuotasPorId[cell.getAttribute('data-cuota-id')];
            if (item) {
                cell.textContent = formatCurrency(item.punitorioAplicadoPendiente);
            } else {
                placeholderPunitorioCell(cell);
            }
        });

        var seleccionadas = getSelectedCuotas(root);
        (data.cuotas || []).forEach(function (c) {
            var seleccionada = seleccionadas.get(String(c.cuotaId));
            if (seleccionada && c.cuotaRowVersionBase64) {
                seleccionada.rowVersion = c.cuotaRowVersionBase64;
            }
        });
    }

    function updatePagoResumen(scope) {
        var root = scope || clientePanelContent;
        if (!root) {
            return;
        }

        var selectedItems = Array.from(getSelectedCuotas(root).values());
        var creditos = new Set();
        selectedItems.forEach(function (item) {
            if (item.creditoId) {
                creditos.add(item.creditoId);
            }
        });

        setText(root, '[data-credito-resumen-cuotas]', String(selectedItems.length));
        setText(root, '[data-credito-resumen-creditos]', String(creditos.size));

        var preview = getPreviewState(root);
        var signature = buildSelectionSignature(root);
        var previewVigente = selectedItems.length > 0 && preview.status === 'valid' && preview.signature === signature;

        if (previewVigente && preview.data) {
            setText(root, '[data-credito-resumen-subtotal]', formatCurrency(preview.data.capitalTotal));
            setText(root, '[data-credito-resumen-mora]', formatCurrency(preview.data.punitorioTotal));
            setText(root, '[data-credito-resumen-recargo-label]', preview.data.etiquetaAjusteMedioPago || 'Recargo / descuento del medio');
            setText(root, '[data-credito-resumen-recargo]', formatCurrency(preview.data.recargoTotal));
            setText(root, '[data-credito-resumen-total]', formatCurrency(preview.data.totalCaja));
            aplicarDatosPreview(root, preview.data);
        } else if (selectedItems.length === 0) {
            setText(root, '[data-credito-resumen-subtotal]', formatCurrency(0));
            setText(root, '[data-credito-resumen-mora]', formatCurrency(0));
            setText(root, '[data-credito-resumen-recargo-label]', 'Recargo / descuento del medio');
            setText(root, '[data-credito-resumen-recargo]', formatCurrency(0));
            setText(root, '[data-credito-resumen-total]', formatCurrency(0));
            limpiarCeldasPunitorio(root);
        }

        var registerButton = root.querySelector('[data-credito-registrar-pago-multiple]');
        if (registerButton) {
            registerButton.disabled = isPagoMultipleSubmitting || isPagoMultipleLocked ||
                selectedItems.length === 0 || !previewVigente;
        }

        if (selectedItems.length === 0) {
            setPagoPendienteVisible(root, false);
        }
    }

    function invalidatePreview(scope) {
        var state = getPreviewState(scope);
        state.status = getSelectedCuotaIds(scope).length === 0 ? 'idle' : 'loading';
        state.signature = null;
    }

    function programarPreviewMultiple(scope) {
        var root = scope || clientePanelContent;
        window.clearTimeout(previewDebounceTimer);
        if (!root || getSelectedCuotaIds(root).length === 0) {
            return;
        }

        previewDebounceTimer = window.setTimeout(function () {
            solicitarPreviewMultiple(root);
        }, 300);
    }

    async function solicitarPreviewMultiple(scope) {
        var root = scope || clientePanelContent;
        if (!root) {
            return;
        }

        var clienteId = Number.parseInt(root.getAttribute('data-credito-cliente-id'), 10);
        var cuotaIds = getSelectedCuotaIds(root);
        var medioPago = getSelectedMedioPago(root);
        var button = root.querySelector('[data-credito-registrar-pago-multiple]');
        var endpoint = button ? button.getAttribute('data-credito-preview-url') : null;

        if (!clienteId || cuotaIds.length === 0 || !medioPago || !endpoint) {
            return;
        }

        var signature = buildSelectionSignature(root);
        var state = getPreviewState(root);
        state.status = 'loading';
        state.signature = null;
        updatePagoResumen(root);
        setPagoStatus(root, 'warning', 'Calculando el total real (capital + punitorio aplicado)…');

        if (previewFetchController) {
            previewFetchController.abort();
        }
        previewFetchController = new AbortController();

        try {
            var response = await fetch(endpoint, {
                method: 'POST',
                credentials: 'same-origin',
                headers: {
                    'Accept': 'application/json',
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getAntiForgeryToken()
                },
                body: JSON.stringify({ clienteId: clienteId, cuotaIds: cuotaIds, medioPago: medioPago }),
                signal: previewFetchController.signal
            });

            var payload = null;
            try {
                payload = await response.json();
            } catch (_) {
                payload = null;
            }

            // La selección o el medio pudieron cambiar mientras esperábamos: una respuesta que ya
            // no corresponde a la selección actual se descarta en vez de aplicarse.
            if (buildSelectionSignature(root) !== signature) {
                return;
            }

            if (!response.ok || !payload || payload.success === false) {
                state.status = 'error';
                state.signature = null;
                setPagoStatus(root, 'error', getResponseErrors(payload).join(' '));
                updatePagoResumen(root);
                return;
            }

            state.status = 'valid';
            state.signature = signature;
            state.data = payload.data;
            setPagoStatus(root, '', '');
            updatePagoResumen(root);
        } catch (error) {
            if (error.name === 'AbortError') {
                return;
            }

            state.status = 'error';
            state.signature = null;
            setPagoStatus(root, 'error', 'No se pudo calcular el total. Intentá nuevamente.');
            updatePagoResumen(root);
        } finally {
            previewFetchController = null;
        }
    }

    function handleCuotaSelection(input) {
        if (!input || input.disabled) {
            return;
        }

        var scope = getPanelScope(input);
        var item = readCuotaSelection(input);
        if (!item.id) {
            return;
        }

        if (input.checked) {
            getSelectedCuotas(scope).set(item.id, item);
        } else {
            getSelectedCuotas(scope).delete(item.id);
        }

        applyCuotaSelectedState(input, input.checked);
        setPagoPendienteVisible(scope, false);
        invalidatePreview(scope);
        updatePagoResumen(scope);
        programarPreviewMultiple(scope);
    }

    function handleMedioPagoChange(scope) {
        invalidatePreview(scope);
        updatePagoResumen(scope);
        programarPreviewMultiple(scope);
    }

    function closeClientePanel() {
        if (!clientePanel || clientePanel.classList.contains('hidden')) {
            return;
        }

        if (isPagoMultipleLocked) {
            return;
        }

        if (panelFetchController) {
            panelFetchController.abort();
            panelFetchController = null;
        }

        clientePanel.classList.add('hidden');
        clientePanel.classList.remove('open');
        clientePanel.setAttribute('aria-hidden', 'true');
        document.body.classList.remove('overflow-hidden');

        if (clientePanelContent) {
            clientePanelContent.innerHTML = '';
            clientePanelContent.removeAttribute('data-credito-cliente-id');
        }

        clearAllCuotaSelections();
        isPagoMultipleSubmitting = false;
        isPagoMultipleLocked = false;

        if (clientePanel) {
            clientePanel.removeAttribute('data-credito-panel-locked');
        }

        if (lastClientePanelTrigger) {
            lastClientePanelTrigger.focus();
            lastClientePanelTrigger = null;
        }
    }

    function syncCreditoToggleAria(scope) {
        var root = scope || document;
        root.querySelectorAll('[data-credito-credit-toggle]').forEach(function (button) {
            button.setAttribute(
                'aria-expanded',
                button.getAttribute('data-credito-credit-expanded') === 'true' ? 'true' : 'false'
            );
        });
    }

    function toggleCreditoCuotas(button) {
        var creditBlock = button ? button.closest('[data-credito-cliente-credit]') : null;
        if (!creditBlock) {
            return;
        }

        var container = creditBlock.querySelector('[data-credito-cuotas-container]');
        var template = creditBlock.querySelector('template[data-credito-cuotas-template]');
        var label = button.querySelector('[data-credito-credit-toggle-label]');
        var icon = button.querySelector('[data-credito-credit-toggle-icon]');
        var isExpanded = button.getAttribute('data-credito-credit-expanded') === 'true';

        if (!container || !template) {
            return;
        }

        if (isExpanded) {
            container.innerHTML = '';
            container.classList.add('hidden');
            creditBlock.classList.remove('is-open');
            button.setAttribute('data-credito-credit-expanded', 'false');
            button.setAttribute('aria-expanded', 'false');
            if (label) label.textContent = 'Ver cuotas';
            if (icon) icon.textContent = 'expand_more';
            window.setTimeout(function () {
                syncCreditoToggleAria(creditBlock);
            }, 0);
            return;
        }

        if (!container.hasChildNodes()) {
            container.appendChild(template.content.cloneNode(true));
            restoreVisibleCuotas(container);
        }

        container.classList.remove('hidden');
        creditBlock.classList.add('is-open');
        button.setAttribute('data-credito-credit-expanded', 'true');
        button.setAttribute('aria-expanded', 'true');
        if (label) label.textContent = 'Ocultar cuotas';
        if (icon) icon.textContent = 'expand_less';
        updatePagoResumen(getPanelScope(button));
        window.setTimeout(function () {
            syncCreditoToggleAria(creditBlock);
        }, 0);
    }

    function getSelectedCuotaIds(scope) {
        return Array.from(getSelectedCuotas(scope).keys())
            .map(function (id) { return Number.parseInt(id, 10); })
            .filter(function (id) { return Number.isInteger(id) && id > 0; });
    }

    function setRegisterButtonSubmitting(scope, isSubmitting) {
        var root = scope || clientePanelContent;
        var button = root ? root.querySelector('[data-credito-registrar-pago-multiple]') : null;
        var label = button ? button.querySelector('[data-credito-registrar-pago-label]') : null;
        var icon = button ? button.querySelector('[data-credito-registrar-pago-icon]') : null;

        isPagoMultipleSubmitting = isSubmitting;

        if (label) {
            label.textContent = isSubmitting ? 'Registrando...' : 'Registrar pago';
        }

        if (icon) {
            icon.textContent = isSubmitting ? 'progress_activity' : 'payments';
        }

        updatePagoResumen(root);
    }

    function setRegisterButtonResult(scope, labelText, iconText) {
        var root = scope || clientePanelContent;
        var button = root ? root.querySelector('[data-credito-registrar-pago-multiple]') : null;
        var label = button ? button.querySelector('[data-credito-registrar-pago-label]') : null;
        var icon = button ? button.querySelector('[data-credito-registrar-pago-icon]') : null;

        if (label) {
            label.textContent = labelText;
        }

        if (icon) {
            icon.textContent = iconText;
        }
    }

    function setPanelLocked(scope, isLocked) {
        var root = scope || clientePanelContent;

        isPagoMultipleLocked = isLocked;

        if (clientePanel) {
            if (isLocked) {
                clientePanel.setAttribute('data-credito-panel-locked', 'true');
            } else {
                clientePanel.removeAttribute('data-credito-panel-locked');
            }
        }

        if (!root) {
            return;
        }

        root.setAttribute('aria-busy', isLocked ? 'true' : 'false');
        root.querySelectorAll('button, input, select, textarea').forEach(function (control) {
            if (isLocked) {
                if (!control.hasAttribute('data-credito-locked-was-disabled')) {
                    control.setAttribute('data-credito-locked-was-disabled', control.disabled ? 'true' : 'false');
                }

                control.disabled = true;
                return;
            }

            var wasDisabled = control.getAttribute('data-credito-locked-was-disabled');
            if (wasDisabled !== null) {
                control.disabled = wasDisabled === 'true';
                control.removeAttribute('data-credito-locked-was-disabled');
            }
        });
    }

    function clearCuotaSelection(scope) {
        var root = scope || clientePanelContent;
        if (!root) {
            clearAllCuotaSelections();
            return;
        }

        root.querySelectorAll('[data-credito-cuota-selector]').forEach(function (input) {
            applyCuotaSelectedState(input, false);
        });

        getSelectedCuotas(root).clear();
        previewStateByCliente.delete(getScopeKey(root));
        updatePagoResumen(root);
    }

    function markPaidCuotas(scope, cuotaIds) {
        var root = scope || clientePanelContent;
        var paidIds = new Set((cuotaIds || []).map(function (id) { return String(id); }));
        if (!root || paidIds.size === 0) {
            return;
        }

        root.querySelectorAll('[data-credito-cuota-selector]').forEach(function (input) {
            if (!paidIds.has(input.getAttribute('data-cuota-id'))) {
                return;
            }

            applyCuotaSelectedState(input, false);
            input.disabled = true;

            var row = input.closest('[data-credito-cliente-cuota]');
            if (row) {
                row.classList.add('opacity-60');
                row.classList.remove('hover:bg-slate-800/40');
            }
        });
    }

    function getResponseErrors(payload) {
        if (!payload) {
            return ['No se pudo confirmar el resultado. Recargá la cartera para ver el estado actual.'];
        }

        if (Array.isArray(payload.errors)) {
            return payload.errors;
        }

        if (Array.isArray(payload.Errors)) {
            return payload.Errors;
        }

        if (payload.error) {
            return [payload.error];
        }

        if (payload.message) {
            return [payload.message];
        }

        if (payload.title) {
            return [payload.title];
        }

        return ['No se pudo registrar el pago múltiple.'];
    }

    function getResultCuotaIds(payload, fallbackIds) {
        var data = payload ? (payload.data || payload.Data) : null;
        var cuotaIds = data ? (data.cuotaIds || data.CuotaIds) : null;
        return Array.isArray(cuotaIds) && cuotaIds.length > 0 ? cuotaIds : fallbackIds;
    }

    function isStalePagoError(message) {
        var normalized = (message || '').toLowerCase();
        return normalized.indexOf('ya está pagada') >= 0
            || normalized.indexOf('ya esta pagada') >= 0
            || normalized.indexOf('modificada') >= 0
            || normalized.indexOf('modificadas') >= 0
            || normalized.indexOf('concurrencia') >= 0
            || normalized.indexOf('no se encontraron cuotas') >= 0
            || normalized.indexOf('no tiene saldo pendiente') >= 0
            || normalized.indexOf('está cancelada') >= 0
            || normalized.indexOf('esta cancelada') >= 0
            || normalized.indexOf('versión de la cuota') >= 0
            || normalized.indexOf('version de la cuota') >= 0
            || normalized.indexOf('cambió desde') >= 0
            || normalized.indexOf('cambio desde') >= 0;
    }

    function buildRowVersionsPorCuota(scope, cuotaIds) {
        var seleccionadas = getSelectedCuotas(scope);
        var mapa = {};
        cuotaIds.forEach(function (id) {
            var item = seleccionadas.get(String(id));
            if (item && item.rowVersion) {
                mapa[id] = item.rowVersion;
            }
        });

        return mapa;
    }

    async function submitPagoMultiple(button) {
        if (isPagoMultipleSubmitting || isPagoMultipleLocked) {
            return;
        }

        var scope = getPanelScope(button);
        var clienteId = scope ? Number.parseInt(scope.getAttribute('data-credito-cliente-id'), 10) : 0;
        var cuotaIds = getSelectedCuotaIds(scope);
        var medioPago = getSelectedMedioPago(scope);

        if (!clienteId || cuotaIds.length === 0) {
            setPagoStatus(scope, 'error', 'Seleccioná al menos una cuota válida.');
            clearCuotaSelection(scope);
            return;
        }

        if (!medioPago) {
            setPagoStatus(scope, 'error', 'Seleccioná un medio de pago válido.');
            return;
        }

        // El botón ya se deshabilita sin preview vigente (ver updatePagoResumen), pero se
        // revalida acá por si el estado cambió entre el render y el click.
        var preview = getPreviewState(scope);
        var signature = buildSelectionSignature(scope);
        if (preview.status !== 'valid' || preview.signature !== signature) {
            setPagoStatus(scope, 'error', 'Esperá a que se calcule el total antes de confirmar.');
            return;
        }

        var rowVersionsPorCuota = buildRowVersionsPorCuota(scope, cuotaIds);
        if (Object.keys(rowVersionsPorCuota).length !== cuotaIds.length) {
            setPagoStatus(scope, 'error', 'Falta la versión de alguna cuota. Recargá la cartera e intentá nuevamente.');
            return;
        }

        var token = getAntiForgeryToken();
        if (!token) {
            setPagoStatus(scope, 'error', 'No se pudo validar la solicitud. Recargá la página e intentá nuevamente.');
            return;
        }

        var endpoint = button.getAttribute('data-credito-pago-url') || '/Credito/RegistrarPagoMultiple';

        setRegisterButtonSubmitting(scope, true);
        setPagoStatus(scope, 'warning', 'Registrando pago...');

        try {
            var response = await fetch(endpoint, {
                method: 'POST',
                credentials: 'same-origin',
                headers: {
                    'Accept': 'application/json',
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({
                    clienteId: clienteId,
                    cuotaIds: cuotaIds,
                    rowVersionsPorCuota: rowVersionsPorCuota,
                    medioPago: medioPago,
                    observaciones: null
                })
            });

            var payload = null;
            try {
                payload = await response.json();
            } catch (_) {
                payload = null;
            }

            if (!response.ok || !payload || payload.success === false || payload.Success === false) {
                throw new Error(getResponseErrors(payload).join(' '));
            }

            markPaidCuotas(scope, getResultCuotaIds(payload, cuotaIds));
            getSelectedCuotas(scope).clear();
            updatePagoResumen(scope);
            setRegisterButtonResult(scope, 'Registrado', 'check_circle');
            setPanelLocked(scope, true);
            setPagoStatus(scope, 'success', 'Pago registrado correctamente. Actualizando cartera...');

            // El recibo se abre solo: el servidor avisa con X-Documentos-Abrir y documentos-abrir.js lo muestra.

            window.setTimeout(function () {
                window.location.reload();
            }, 900);
        } catch (error) {
            var message = error && error.message ? error.message : 'No se pudo registrar el pago múltiple.';
            clearCuotaSelection(scope);
            setRegisterButtonSubmitting(scope, false);

            if (isStalePagoError(message)) {
                setPanelLocked(scope, true);
                setPagoStatus(scope, 'error', message + ' Recargando cartera para evitar un nuevo intento con datos desactualizados...');
                window.setTimeout(function () {
                    window.location.reload();
                }, 2400);
                return;
            }

            setPagoStatus(scope, 'error', message);
        }
    }

    tabButtons.forEach(function (button) {
        button.addEventListener('click', function () {
            activateTab(button.getAttribute('data-credito-tab'));
        });
    });

    // ── Tarjeta plegable de cada cliente (antes, un script en la vista) ──
    function normalizar(value) {
        return (value || '')
            .toString()
            .toLowerCase()
            .normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function setClienteAbierto(card, open) {
        if (!card) {
            return;
        }

        card.classList.toggle('is-open', open);

        var toggle = card.querySelector('[data-credito-user-toggle]');
        if (toggle) {
            toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
        }
    }

    function abrirClientePorId(clienteId) {
        var card = document.querySelector('[data-credito-cliente-id="' + clienteId + '"]');
        setClienteAbierto(card, true);
        return card;
    }

    // El parcial del panel trae su propio encabezado (nombre y documento); dentro de la tarjeta ya los muestra la cabecera.
    function ocultarEncabezadosRepetidos() {
        document.querySelectorAll('[data-credito-user-body]').forEach(function (body) {
            if (body.dataset.headerChecked === 'true') {
                return;
            }

            body.dataset.headerChecked = 'true';

            var name = normalizar(body.dataset.clienteNombre);
            var documentNumber = normalizar(body.dataset.clienteDocumento);
            var candidates = Array.from(body.querySelectorAll(
                '.drawer-head, header, [class*="cliente-head"], [class*="cliente-header"], [class*="client-head"], [class*="client-header"], [class*="panel-head"], [class*="panel-header"], [class*="card-head"], [class*="card-header"]'
            ));

            var match = candidates
                .map(function (element) {
                    return { element: element, text: normalizar(element.textContent) };
                })
                .filter(function (candidate) {
                    if (!candidate.text || candidate.text.length > 320) {
                        return false;
                    }

                    var containsName = !name || candidate.text.includes(name);
                    var containsDocument = !documentNumber || candidate.text.includes(documentNumber);

                    return containsName && containsDocument;
                })
                .sort(function (a, b) { return a.text.length - b.text.length; })[0];

            if (match) {
                match.element.classList.add('credito-user-partial-header-hidden');
            }
        });
    }

    // Resultados nuevos de la búsqueda: las cantidades de las pestañas salen de la región y lo elegido para pagar se descarta.
    document.addEventListener('listado:resultados', function () {
        var region = document.getElementById('creditos-resultados');
        if (!region) {
            return;
        }

        clientePanelContent = document.querySelector('[data-credito-cliente-panel-content]');
        clearAllCuotaSelections();
        window.clearTimeout(previewDebounceTimer);
        if (previewFetchController) {
            previewFetchController.abort();
            previewFetchController = null;
        }

        document.querySelectorAll('[data-credito-conteo]').forEach(function (conteo) {
            var valor = conteo.getAttribute('data-credito-conteo') === 'moras'
                ? region.getAttribute('data-conteo-moras')
                : region.getAttribute('data-conteo-creditos');
            conteo.textContent = valor || '0';
        });

        ocultarEncabezadosRepetidos();
        activateTab(tabActiva);
    });

    document.addEventListener('click', function (event) {
        if (isPagoMultipleLocked && isInsideClienteSurface(event.target)) {
            event.preventDefault();
            event.stopPropagation();
            return;
        }

        var userToggle = event.target.closest('[data-credito-user-toggle]');
        if (userToggle) {
            var userCard = userToggle.closest('.credito-user-collapsible');
            setClienteAbierto(userCard, !!userCard && !userCard.classList.contains('is-open'));
            return;
        }

        var tabTargetTrigger = event.target.closest('[data-credito-tab-target]');
        if (tabTargetTrigger) {
            event.preventDefault();
            activateTab(tabTargetTrigger.getAttribute('data-credito-tab-target'));
            var scrollClienteId = tabTargetTrigger.getAttribute('data-credito-scroll-cliente');
            if (scrollClienteId) {
                abrirClientePorId(scrollClienteId);
                window.requestAnimationFrame(function () {
                    var target = document.getElementById('credito-cliente-' + scrollClienteId);
                    if (target) {
                        target.scrollIntoView({ block: 'start', behavior: 'smooth' });
                        if (typeof target.focus === 'function') {
                            target.focus({ preventScroll: true });
                        }
                    }
                });
            }
            return;
        }

        var clienteToggle = event.target.closest('[data-credito-cliente-toggle]');
        if (clienteToggle) {
            event.preventDefault();
            var clienteCard = clienteToggle.closest('.cli-card');
            if (clienteCard) {
                clienteCard.classList.toggle('is-open');
            }
            return;
        }

        var closeTrigger = event.target.closest('[data-credito-cliente-panel-close]');
        if (closeTrigger) {
            event.preventDefault();
            closeClientePanel();
            return;
        }

        var cuotasTrigger = event.target.closest('[data-credito-credit-toggle]');
        if (cuotasTrigger) {
            event.preventDefault();
            toggleCreditoCuotas(cuotasTrigger);
            return;
        }

        var registerTrigger = event.target.closest('[data-credito-registrar-pago-multiple]');
        if (registerTrigger) {
            event.preventDefault();
            if (registerTrigger.disabled) {
                return;
            }

            submitPagoMultiple(registerTrigger);
        }
    });

    document.addEventListener('change', function (event) {
        if (isPagoMultipleLocked && isInsideClienteSurface(event.target)) {
            event.preventDefault();
            event.stopPropagation();
            return;
        }

        var cuotaSelector = event.target.closest('[data-credito-cuota-selector]');
        if (cuotaSelector) {
            handleCuotaSelection(cuotaSelector);
            return;
        }

        var medioPagoSelector = event.target.closest('[data-credito-medio-pago]');
        if (medioPagoSelector) {
            handleMedioPagoChange(getPanelScope(medioPagoSelector));
        }
    });

    document.addEventListener('keydown', function (event) {
        // Durante un recorrido de ayuda (erp-recorrido.js), Esc cierra el recorrido y deja el panel abierto.
        if (event.key === 'Escape' && !isPagoMultipleLocked && !document.documentElement.hasAttribute('data-erp-recorrido')) {
            closeClientePanel();
        }
    });

    if (creditoModule && typeof creditoModule.initSharedUi === 'function') {
        creditoModule.initSharedUi();
    }
    activateTab('creditos');
    ocultarEncabezadosRepetidos();

    // #credito-cliente-N (desde otra pantalla) abre la tarjeta de ese cliente.
    var hashMatch = (window.location.hash || '').match(/^#credito-cliente-(\d+)$/);
    if (hashMatch) {
        abrirClientePorId(hashMatch[1]);
    }
});
