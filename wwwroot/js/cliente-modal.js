/* cliente-modal.js — Modal de alta / edición de clientes (slide-in panel)
 *
 * El alta (isWizardMode, marcado por el propio HTML con
 * data-cliente-wizard="create" en #cliente-modal-form) se comporta como un
 * wizard real de pasos: navegación Anterior/Siguiente, validación del paso
 * actual antes de avanzar, bloqueo de saltos a pasos futuros sin validar los
 * necesarios, y "Crear cliente" únicamente en el último paso.
 *
 * La edición conserva exactamente el comportamiento anterior (tabs libres,
 * un solo botón de guardar siempre visible) — initWizard() nunca se llama
 * para ese caso.
 *
 * Abrir, cerrar, foco, fondo inerte, cambios sin guardar, errores del
 * servidor por campo y envío: TheBury.formularioModal (modal-form-base.js),
 * la misma base que los drawers de Proveedor. Acá queda lo propio de Cliente:
 * el wizard, las solapas y la validación del navegador antes de enviar.
 */
(function () {
    'use strict';

    var modal, backdrop, loadingEl, contentEl, base;

    // Lo que el navegador controla antes de avanzar o de enviar: los obligatorios ([Required] del ViewModel) y el
    // teléfono (área y número, reglas de telefono-cliente.js). El resto lo valida el servidor.
    var CAMPOS_CONTROLADOS = '[data-val-required], [data-val-codigoarea], [data-val-telefonocliente]';

    /* ── helpers compartidos (alta y edición) ─────────────────────── */

    function toggleSection(name, forceOpen) {
        var content = document.getElementById('section-' + name);
        var chevron = document.getElementById('chevron-' + name);
        if (!content || !chevron) {
            activateTab(name);
            return;
        }
        var isOpen = !content.classList.contains('hidden');
        var shouldOpen = forceOpen !== undefined ? forceOpen : !isOpen;
        content.classList.toggle('hidden', !shouldOpen);
        chevron.classList.toggle('rotate-180', !shouldOpen);
    }

    // Navegación libre entre tabs — solo se usa en el modal de edición.
    function activateTab(name) {
        var tabId = name === 'credito' || name === 'crediticio' ? 't-credito' : 't-' + name;
        var tab = document.querySelector('#modal-cliente [data-cliente-tab="' + tabId + '"]');
        var panel = document.getElementById(tabId);
        if (!tab || !panel) return;

        document.querySelectorAll('#modal-cliente #form-tabs .tab').forEach(function (item) {
            item.setAttribute('aria-selected', item === tab ? 'true' : 'false');
        });

        document.querySelectorAll('#modal-cliente .tab-panel').forEach(function (item) {
            item.classList.toggle('is-active', item === panel);
        });
    }

    function updatePreview() {
        var apellido = document.getElementById('Apellido');
        var nombre = document.getElementById('Nombre');
        var documento = document.getElementById('NumeroDocumento');
        var ap = apellido ? apellido.value.trim() : '';
        var no = nombre ? nombre.value.trim() : '';
        var full = (ap || no) ? (ap + (ap && no ? ', ' : '') + no) : 'Nuevo cliente';
        var avatar = ((ap.charAt(0) || '') + (no.charAt(0) || '')).toUpperCase() || '+';
        var nameEl = document.getElementById('pv-name');
        var avatarEl = document.getElementById('pv-avatar');
        var docEl = document.getElementById('pv-doc');
        if (nameEl) nameEl.textContent = full;
        if (avatarEl) avatarEl.textContent = avatar;
        if (docEl && documento) docEl.textContent = documento.value.trim() || '-';
    }

    function validarMontos() {
        var minInput = document.getElementById('montoMinimo');
        var maxInput = document.getElementById('montoMaximo');
        var errorEl  = document.getElementById('montoError');
        if (!minInput || !maxInput || !errorEl) return true;
        var min = parseFloat(minInput.value);
        var max = parseFloat(maxInput.value);
        if (!isNaN(min) && !isNaN(max) && min > max) {
            errorEl.classList.remove('hidden');
            maxInput.classList.add('border-red-500');
            return false;
        }
        errorEl.classList.add('hidden');
        maxInput.classList.remove('border-red-500');
        return true;
    }

    /* ── edición: validación entre solapas ─────────────────────────
     * Misma lógica que cliente-form.js en las páginas Create/Edit: jQuery
     * Validation ignora los campos ocultos y las solapas inactivas lo están,
     * así que un obligatorio vacío en otra solapa no se veía. Solo aplica a
     * la edición; el wizard de alta valida por paso (initWizard). */
    function marcarSolapa(panel) {
        var tab = document.querySelector('#modal-cliente [data-cliente-tab="' + panel.id + '"]');
        if (!tab || tab.classList.contains('has-error')) return;
        tab.classList.add('has-error');
        var aviso = document.createElement('span');
        aviso.className = 'sr-only';
        aviso.setAttribute('data-tab-error-hint', '');
        aviso.textContent = ' (con errores)';
        tab.appendChild(aviso);
    }

    function iniciarValidacionEntreSolapas(form) {
        var jq = window.jQuery;
        if (!jq || !jq.validator || !jq.validator.unobtrusive) return;
        jq.validator.unobtrusive.parse(form);
        var validator = jq(form).data('validator');
        if (!validator) return;
        patchValidatorAria(form);
        // Solo [Required], igual que el wizard: los valores decimales llegan
        // con coma (es-AR) y la regla "number" de jQuery los rechazaría
        // (Sueldo, Monto máximo), bloqueando un guardado válido. El resto lo
        // sigue validando el servidor. El teléfono (área y número, telefono-cliente.js) también: es solo ayuda y no
        // controla lo que ya estaba guardado.
        validator.settings.ignore = 'input[type="hidden"], :not(' + CAMPOS_CONTROLADOS + ')';
        ignorarErroresDelServidor(validator);

        jq(form).on('invalid-form.validate', function (event, v) {
            v.errorList.forEach(function (item) {
                var panel = item.element.closest('.tab-panel');
                if (panel) marcarSolapa(panel);
            });
            var primero = v.errorList.length ? v.errorList[0].element : null;
            var panelPrimero = primero ? primero.closest('.tab-panel') : null;
            if (panelPrimero) {
                activateTab(panelPrimero.id.replace(/^t-/, ''));
                primero.focus();
            }
        });
    }

    function isWizardForm() {
        var form = document.getElementById('cliente-modal-form');
        return !!form && form.getAttribute('data-cliente-wizard') === 'create';
    }

    /* ── open / close ───────────────────────────────────────────── */

    function showLoading() {
        loadingEl.classList.remove('hidden');
        contentEl.classList.add('hidden');
        // El foco entra al panel mientras carga: el botón que lo abrió queda inerte.
        loadingEl.focus({ preventScroll: true });
    }

    function showContent() {
        loadingEl.classList.add('hidden');
        contentEl.classList.remove('hidden');
    }

    // Lo propio de cerrar en Cliente (la base oculta el panel, libera el fondo y
    // devuelve el foco): el formulario se descarta y vuelve el estado de carga.
    function resetContent() {
        contentEl.innerHTML = '';
        contentEl.classList.add('hidden');
        loadingEl.classList.remove('hidden');
    }

    /* ── load partial ──────────────────────────────────────────── */

    function loadPartial(url, disparador) {
        base.show(disparador);
        showLoading();

        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(function (res) {
                if (!res.ok) throw new Error('Error ' + res.status);
                return res.text();
            })
            .then(function (html) {
                contentEl.innerHTML = html;
                showContent();
                if (window.ClienteCuilAutocomplete) {
                    window.ClienteCuilAutocomplete.init(contentEl);
                }
                initFormHandlers();
                base.focusFirst();
                // La foto para "cambios sin guardar" se toma después de los ajustes
                // automáticos de los campos (fecha-defaults.js los aplica desde un
                // MutationObserver, en una microtarea anterior a esta) y antes de que
                // el usuario pueda escribir: abrir y cerrar sin tocar nada no pregunta.
                queueMicrotask(base.takeSnapshot);
            })
            .catch(function (err) {
                console.error('ClienteModal: error cargando formulario', err);
                base.hide();
            });
    }

    /* ── errores del servidor: mostrar la solapa o el paso del campo ── */

    function mostrarCamposConError(invalidos) {
        var form = document.getElementById('cliente-modal-form');
        if (!form) return;
        if (typeof form.wizardMostrarError === 'function') {
            form.wizardMostrarError(invalidos);
            return;
        }
        invalidos.forEach(function (input) {
            var panel = input.closest('.tab-panel');
            if (panel) marcarSolapa(panel);
        });
        var panelPrimero = invalidos[0].closest('.tab-panel');
        if (panelPrimero) activateTab(panelPrimero.id.replace(/^t-/, ''));
    }

    function limpiarSolapasConError(form) {
        form.querySelectorAll('.tab.has-error').forEach(function (t) {
            t.classList.remove('has-error');
            var h = t.querySelector('[data-tab-error-hint]');
            if (h) h.remove();
        });
    }

    // Validación del navegador antes de enviar (solo ayuda: el servidor revalida todo).
    function validarAntesDeEnviar() {
        var form = document.getElementById('cliente-modal-form');
        if (!form) return false;
        if (isWizardForm() && typeof form.wizardValidateAll === 'function') {
            return form.wizardValidateAll();
        }
        limpiarSolapasConError(form);
        if (!validarMontos()) {
            toggleSection('credito', true);
            return false;
        }
        var validator = window.jQuery && jQuery(form).data('validator');
        return !(validator && !jQuery(form).valid());
    }

    /* ── validación cliente-side: solo ayuda de UX ─────────────────
     * El servidor sigue siendo la autoridad final (CreateAjax/EditAjax
     * revalidan todo el ModelState). Los validadores de formato argentino
     * a medida del ViewModel no tienen adaptador client-side propio y por
     * lo tanto no generan atributos data-val-* de jQuery Validate, así que
     * acá solo se alcanza a comprobar [Required] (y el resto de reglas con
     * adaptador nativo) — el resto se sigue validando en el servidor, sin
     * reimplementar esas reglas de negocio en JS.
     */
    // Un campo con el error que devolvió el servidor ([data-error-servidor], modal-form-base.js) no lo valida jQuery Validate hasta que
    // la persona lo cambia: al salir del campo sin corregirlo, el error del servidor (que el cliente no conoce: formato del documento,
    // dígito verificador del CUIL…) se borraba y el paso quedaba «Completado».
    function ignorarErroresDelServidor(validator) {
        if (!validator) return;
        var ignore = validator.settings.ignore;
        validator.settings.ignore = ignore ? ignore + ', [data-error-servidor]' : '[data-error-servidor]';
    }

    function patchValidatorAria(form) {
        var validator = window.jQuery && jQuery(form).data('validator');
        if (!validator) return;

        var originalHighlight = validator.settings.highlight;
        validator.settings.highlight = function (element, errorClass, validClass) {
            if (originalHighlight) originalHighlight.call(this, element, errorClass, validClass);
            jQuery(element).attr('aria-invalid', 'true');
        };

        var originalUnhighlight = validator.settings.unhighlight;
        validator.settings.unhighlight = function (element, errorClass, validClass) {
            if (originalUnhighlight) originalUnhighlight.call(this, element, errorClass, validClass);
            jQuery(element).removeAttr('aria-invalid');
        };

        var originalErrorPlacement = validator.settings.errorPlacement;
        validator.settings.errorPlacement = function (error, element) {
            if (originalErrorPlacement) originalErrorPlacement.call(this, error, element);
            var id = element.attr('id');
            if (!id) return;
            error.attr('id', id + '-error');
            // Se suma a la ayuda que el campo ya tenía (p. ej. la regla del documento), no la reemplaza.
            var ids = (element.attr('aria-describedby') || '').split(/\s+/).filter(Boolean);
            if (ids.indexOf(id + '-error') === -1) ids.push(id + '-error');
            element.attr('aria-describedby', ids.join(' '));
        };
    }

    /* ── wizard real (solo alta) ───────────────────────────────── */

    function initWizard(form) {
        if (!window.jQuery) return; // sin jQuery Validate no hay wizard seguro: se degrada a envío directo

        var steps = Array.prototype.slice.call(form.querySelectorAll('#form-tabs [data-cliente-tab]'))
            .filter(function (btn) { return !btn.hidden; })
            .map(function (btn) {
                return { button: btn, panel: document.getElementById(btn.getAttribute('data-cliente-tab')) };
            })
            .filter(function (step) { return !!step.panel; });

        if (!steps.length) return;

        // Fuente única de la cantidad de pasos: se deriva de los botones
        // realmente presentes en el DOM, nunca de un número fijo. Si un
        // futuro lote oculta un paso (ej. Referencias), steps.length baja
        // solo y el resto de la lógica (Paso X de N, último paso, etc.) se
        // ajusta sin tocar código.
        var stepState = steps.map(function () { return 'pending'; });
        var current = 0;
        var maxReached = 0;

        var prevBtn = document.getElementById('cliente-wizard-prev');
        var nextBtn = document.getElementById('cliente-wizard-next');
        var submitBtn = document.getElementById('cliente-wizard-submit');
        var progressEl = form.querySelector('[data-wizard-progress]');

        /* ── stepper compacto de mobile (Lote 3) ──────────────────────
         * Solo visible <=640px (cliente-module.css oculta .wizard-steps
         * y muestra este bloque en ese rango). Ícono/nombre se toman en
         * vivo del propio botón de tab del paso actual — nunca se
         * duplica el dato en una segunda lista. */
        var compactIconEl = form.querySelector('[data-wizard-compact-icon]');
        var compactLabelEl = form.querySelector('[data-wizard-compact-label]');
        var compactFillEl = form.querySelector('[data-wizard-compact-fill]');

        function plainIconOf(step) {
            var icons = step.button.querySelectorAll('.material-symbols-outlined');
            for (var i = 0; i < icons.length; i++) {
                if (!icons[i].hasAttribute('data-step-icon')) return icons[i].textContent;
            }
            return '';
        }

        /* ── resumen lateral dinámico (Lote 2, punto 3) ───────────────
         * Reemplaza, solo en modo wizard, a la updatePreview() genérica de
         * abajo (que sigue intacta para edición: no se toca su registro ni
         * su comportamiento). Una única función central lee los valores
         * actuales de Nombre/Apellido/TipoDocumento/NumeroDocumento/
         * Telefono/Email y actualiza los nodos del resumen sin reconstruir
         * el panel — nunca inventa datos ni muestra placeholders como
         * reales.
         */
        var pvNameEl = form.querySelector('#pv-name');
        var pvAvatarEl = form.querySelector('#pv-avatar');
        var pvDocEl = form.querySelector('#pv-doc');
        var pvContactEl = form.querySelector('#pv-contact');
        var pvContactPhoneEl = form.querySelector('#pv-contact-phone');
        var pvContactEmailEl = form.querySelector('#pv-contact-email');

        function fieldValue(id) {
            var el = document.getElementById(id);
            return el ? el.value.trim() : '';
        }

        // Formato visual únicamente (agrupa dígitos de a 3 con puntos, ej.
        // "35996614" -> "35.996.614"): no existe un helper reutilizable de
        // esto en el resto del JS del módulo (cliente-cuil.js solo limpia
        // dígitos, no los agrupa) y nunca toca el value real del input.
        function formatDocumentoNumero(raw) {
            var digits = String(raw || '').replace(/\D/g, '');
            if (!digits) return '';
            return digits.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
        }

        function setContactLine(li, value) {
            if (!li) return;
            var valueEl = li.querySelector('[data-pv-contact-value]');
            if (valueEl) valueEl.textContent = value;
            li.hidden = !value;
        }

        // Tipo elegido: su abreviatura ("DNI", "Pasaporte") y si el número se agrupa con puntos (solo DNI, LE y LC,
        // data-ident-cuil="partes" en Views/Shared/_TipoDocumentoOpciones.cshtml). Sin esos datos, como hasta ahora.
        function tipoDocumentoElegido() {
            var select = document.getElementById('TipoDocumento');
            var opcion = select && select.options ? select.options[select.selectedIndex] : null;
            if (!opcion) return { texto: '', agrupa: true };
            return {
                texto: opcion.value ? (opcion.dataset.identAbrev || opcion.value) : '',
                agrupa: !opcion.dataset.identCuil || opcion.dataset.identCuil === 'partes'
            };
        }

        function updateClientSummary() {
            var nombre = fieldValue('Nombre');
            var apellido = fieldValue('Apellido');
            var tipoElegido = tipoDocumentoElegido();
            var tipoDoc = tipoElegido.texto;
            var numeroDoc = fieldValue('NumeroDocumento');
            // Mismo armado que Helpers/TelefonoCliente.Completo: «área número»; sin número, nada.
            var numeroTelefono = fieldValue('Telefono');
            var areaTelefono = fieldValue('CodigoArea');
            var telefono = numeroTelefono ? (areaTelefono ? areaTelefono + ' ' + numeroTelefono : numeroTelefono) : '';
            var email = fieldValue('Email');

            // Identidad: iniciales y nombre completo derivados solo de
            // valores reales cargados. Sin nombre ni apellido se conserva el
            // estado inicial servido por el servidor ("Nuevo cliente" / "-").
            var iniciales = '';
            var nombreCompleto = null;
            if (nombre && apellido) {
                iniciales = (nombre.charAt(0) + apellido.charAt(0)).toUpperCase();
                nombreCompleto = nombre + ' ' + apellido;
            } else if (nombre) {
                iniciales = nombre.charAt(0).toUpperCase();
                nombreCompleto = nombre;
            } else if (apellido) {
                iniciales = apellido.charAt(0).toUpperCase();
                nombreCompleto = apellido;
            }
            if (pvNameEl) pvNameEl.textContent = nombreCompleto || 'Nuevo cliente';
            if (pvAvatarEl) pvAvatarEl.textContent = iniciales;

            // Documento: "TIPO 00.000.000" solo cuando hay número real
            // cargado; nunca un placeholder en su lugar.
            if (pvDocEl) {
                var numeroFormateado = tipoElegido.agrupa ? formatDocumentoNumero(numeroDoc) : numeroDoc;
                pvDocEl.textContent = numeroFormateado
                    ? (tipoDoc ? tipoDoc + ' ' + numeroFormateado : numeroFormateado)
                    : '-';
            }

            // Contacto: bloque compacto, cada línea solo si tiene dato real;
            // el bloque entero queda oculto (sin reservar espacio) si ambos
            // están vacíos.
            setContactLine(pvContactPhoneEl, telefono);
            setContactLine(pvContactEmailEl, email);
            if (pvContactEl) pvContactEl.hidden = !telefono && !email;
        }

        ['Nombre', 'Apellido', 'NumeroDocumento', 'CodigoArea', 'Telefono', 'Email'].forEach(function (id) {
            var el = document.getElementById(id);
            if (el) el.addEventListener('input', updateClientSummary);
        });
        var tipoDocumentoSelect = document.getElementById('TipoDocumento');
        if (tipoDocumentoSelect) tipoDocumentoSelect.addEventListener('change', updateClientSummary);

        updateClientSummary();

        // Cónyuge condicional (Lote 2): usa los valores reales de
        // DropdownConstants.EstadosCiviles (Views/Cliente/_ClienteFormCampos.cshtml
        // los renderiza en #f-civil). No es un enum nuevo ni una regla de negocio
        // agregada — solo decide si el paso se saltea al navegar.
        var ESTADOS_CIVILES_SIN_CONYUGE = ['Soltero/a', 'Divorciado/a', 'Viudo/a'];
        var conyugeIndex = steps.findIndex(function (step) {
            return step.button.getAttribute('data-cliente-tab') === 't-conyuge';
        });

        function isConyugeApplicable() {
            if (conyugeIndex === -1) return true;
            var civil = document.getElementById('f-civil');
            var value = civil ? civil.value : '';
            return ESTADOS_CIVILES_SIN_CONYUGE.indexOf(value) === -1;
        }

        // No aplica" nunca se guarda como dato del cliente ni borra lo cargado:
        // solo cambia si el paso se muestra/salta al navegar.
        function isStepApplicable(idx) {
            return idx !== conyugeIndex || isConyugeApplicable();
        }

        // Próximo índice navegable en una dirección, saltando pasos "no aplica".
        function stepAfter(idx, dir) {
            var target = idx + dir;
            while (target >= 0 && target <= steps.length - 1 && !isStepApplicable(target)) {
                target += dir;
            }
            return target;
        }

        function requiredFieldsOf(idx) {
            return Array.prototype.slice.call(steps[idx].panel.querySelectorAll(CAMPOS_CONTROLADOS));
        }

        function validateStep(idx) {
            var fields = requiredFieldsOf(idx);
            if (!fields.length) return true;
            var validator = jQuery(form).data('validator');
            var ok = true;
            fields.forEach(function (field) {
                var fieldOk = validator ? !!validator.element(field) : !!field.value.trim();
                if (!fieldOk) ok = false;
            });
            return ok;
        }

        function firstInvalidFieldIn(idx) {
            var fields = requiredFieldsOf(idx);
            for (var i = 0; i < fields.length; i++) {
                if (fields[i].getAttribute('aria-invalid') === 'true' || fields[i].classList.contains('input-validation-error')) {
                    return fields[i];
                }
            }
            return fields[0] || null;
        }

        function iconFor(state) {
            switch (state) {
                case 'complete': return 'check_circle';
                case 'error': return 'error';
                case 'current': return 'radio_button_checked';
                case 'skip': return 'remove_circle';
                default: return 'radio_button_unchecked';
            }
        }

        function labelFor(state) {
            switch (state) {
                case 'complete': return 'Completado';
                case 'error': return 'Con errores';
                case 'current': return 'Paso actual';
                case 'skip': return 'No aplica';
                default: return 'Pendiente';
            }
        }

        function displayStateFor(i) {
            if (i === current) return stepState[i] === 'error' ? 'error' : 'current';
            if (!isStepApplicable(i)) return 'skip';
            return stepState[i];
        }

        // `options.skipFocus` evita robar el foco cuando el re-render lo dispara
        // un cambio de Estado civil (no una navegación real de paso) — si no,
        // cada vez que el usuario elige un Estado civil el foco saltaría del
        // <select> al panel activo.
        function render(focusEl, options) {
            options = options || {};
            steps.forEach(function (step, i) {
                var isCurrent = i === current;
                var state = displayStateFor(i);
                step.button.setAttribute('data-step-state', state);
                if (isCurrent) {
                    step.button.setAttribute('aria-current', 'step');
                } else {
                    step.button.removeAttribute('aria-current');
                }
                var icon = step.button.querySelector('[data-step-icon]');
                if (icon) icon.textContent = iconFor(state);
                var text = step.button.querySelector('[data-step-status-text]');
                if (text) text.textContent = labelFor(state);
                step.panel.classList.toggle('is-active', isCurrent);
            });

            // Mantiene visible el tab del paso actual dentro de la barra
            // scrolleable (Lote 3): sin esto, en anchos donde los 5 pasos no
            // entran completos (confirmado en vivo a 1024px y en mobile),
            // "Crédito" podía quedar totalmente fuera de vista y sin aviso al
            // llegar al último paso con Siguiente. No roba foco (block:
            // 'nearest' + la barra no scrollea verticalmente).
            if (steps[current] && typeof steps[current].button.scrollIntoView === 'function') {
                steps[current].button.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            }

            // Stepper compacto de mobile (Lote 3): mismo dato que el tab
            // activo, nunca una copia independiente.
            if (compactIconEl) compactIconEl.textContent = plainIconOf(steps[current]);
            if (compactLabelEl) compactLabelEl.textContent = steps[current].button.getAttribute('data-step-label') || '';
            if (compactFillEl) compactFillEl.style.transform = 'scaleX(' + ((current + 1) / steps.length).toFixed(4) + ')';

            if (prevBtn) prevBtn.classList.toggle('hidden', current === 0);
            if (nextBtn) nextBtn.classList.toggle('hidden', current === steps.length - 1);
            if (submitBtn) submitBtn.classList.toggle('hidden', current !== steps.length - 1);
            // "Paso X de N" se recalcula desde steps.length (los pasos realmente
            // presentes en el DOM), nunca de un número fijo — ver stepAfter().
            if (progressEl) progressEl.textContent = 'Paso ' + (current + 1) + ' de ' + steps.length;

            if (options.skipFocus) return;

            var body = form.querySelector('.drawer-body');
            if (body) body.scrollTop = 0;

            if (focusEl) {
                focusEl.focus();
            } else {
                steps[current].panel.setAttribute('tabindex', '-1');
                steps[current].panel.focus({ preventScroll: true });
            }
        }

        function goTo(target) {
            if (target < 0 || target > steps.length - 1 || target === current) return;

            // Un paso marcado con errores (del navegador o del servidor) deja de
            // estarlo al salir si ya se corrigió: obligatorios completos y ningún
            // campo todavía marcado.
            if (stepState[current] === 'error'
                && !steps[current].panel.querySelector('[aria-invalid="true"]') && validateStep(current)) {
                stepState[current] = 'complete';
            }

            // Pasos ya alcanzados (completos o el actual) se pueden reabrir
            // libremente, sin repetir validación.
            if (target <= maxReached) {
                current = target;
                render();
                return;
            }

            // Paso futuro nunca alcanzado: hay que validar en orden todos los
            // pasos intermedios antes de llegar. Si alguno falla, nos
            // quedamos ahí marcado en error — nunca se llega directo al
            // destino (ej. no se puede llegar a Crédito con Personales
            // inválido).
            var idx = current;
            while (idx < target) {
                if (!validateStep(idx)) {
                    stepState[idx] = 'error';
                    current = idx;
                    render(firstInvalidFieldIn(idx));
                    return;
                }
                stepState[idx] = 'complete';
                maxReached = Math.max(maxReached, idx + 1);
                idx++;
            }
            current = target;
            render();
        }

        steps.forEach(function (step, i) {
            // Click directo en una tab: se deja igual que antes (incluye poder
            // reabrir Cónyuge "no aplica" a mano; ver isStepApplicable). El
            // salteo automático es solo para Anterior/Siguiente.
            step.button.addEventListener('click', function () { goTo(i); });
        });
        if (prevBtn) prevBtn.addEventListener('click', function () { goTo(stepAfter(current, -1)); });
        if (nextBtn) nextBtn.addEventListener('click', function () { goTo(stepAfter(current, 1)); });

        // Cambiar el Estado civil no borra datos de Cónyuge ya cargados ni
        // dispara validación: solo actualiza qué paso queda navegable/"no
        // aplica" (Personales sigue siendo el paso actual en este momento).
        var civilSelect = document.getElementById('f-civil');
        if (civilSelect) {
            civilSelect.addEventListener('change', function () {
                render(null, { skipFocus: true });
            });
        }

        // Enter dentro de un campo de texto avanza al siguiente paso en vez
        // de intentar un submit nativo prematuro (el botón "Crear cliente"
        // sigue existiendo en el DOM, aunque oculto, como submit implícito).
        form.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter' || e.target.tagName !== 'INPUT') return;
            if (current === steps.length - 1) return; // último paso: Enter sí puede enviar
            e.preventDefault();
            goTo(stepAfter(current, 1));
        });

        // Validación final completa antes de crear: revalida TODOS los pasos
        // (no solo los ya marcados "complete" por maxReached), por si el
        // usuario volvió a un paso ya visitado y rompió un dato obligatorio
        // antes de saltar directo a un paso más adelante ya desbloqueado.
        form.wizardValidateAll = function () {
            for (var i = 0; i < steps.length; i++) {
                if (!validateStep(i)) {
                    stepState[i] = 'error';
                    current = i;
                    render(firstInvalidFieldIn(i));
                    return false;
                }
                stepState[i] = 'complete';
            }
            render();
            return true;
        };

        // Errores que devolvió el servidor (DEF-002): cada paso con un campo
        // marcado queda "Con errores" y se abre el del primero, con el foco ahí.
        form.wizardMostrarError = function (invalidos) {
            var primero = -1;
            invalidos.forEach(function (input) {
                var idx = steps.findIndex(function (step) { return step.panel.contains(input); });
                if (idx === -1) return;
                stepState[idx] = 'error';
                if (primero === -1) primero = idx;
            });
            if (primero === -1) return;
            current = primero;
            render(invalidos[0]);
        };

        render();
    }

    /* ── form handlers (re-init after each partial load) ────────── */

    function initFormHandlers() {
        var form = document.getElementById('cliente-modal-form');
        if (!form) return;

        var isWizardMode = form.getAttribute('data-cliente-wizard') === 'create';
        // El resumen dinámico propio del wizard (updateClientSummary, dentro
        // de initWizard) solo reemplaza a updatePreview() cuando el wizard
        // realmente se inicializa. Si falta jQuery Validate, initWizard() se
        // degrada (ver más abajo) y este fallback conserva exactamente el
        // comportamiento previo también en ese caso límite.
        var wizardReady = isWizardMode && !!(window.jQuery && jQuery.validator && jQuery.validator.unobtrusive);

        // La X del encabezado y Cancelar del pie (DEF-004: uno solo por formulario).
        ['modal-cliente-close', 'modal-cliente-cancel-bottom', 'cliente-wizard-cancel'].forEach(function (id) {
            var btn = document.getElementById(id);
            if (btn) btn.addEventListener('click', base.requestClose);
        });

        // updatePreview() es la vista previa genérica de edición (Apellido,
        // Nombre) — se preserva intacta para ese caso. El wizard de alta
        // tiene su propio resumen dinámico (updateClientSummary, con reglas
        // de iniciales/documento/contacto propias del punto 3 del Lote 2),
        // inicializado dentro de initWizard(); registrar también esta acá
        // duplicaría la lógica sobre los mismos nodos (#pv-name/#pv-avatar/
        // #pv-doc).
        if (!wizardReady) {
            ['Apellido', 'Nombre', 'NumeroDocumento'].forEach(function (id) {
                var el = document.getElementById(id);
                if (el) el.addEventListener('input', updatePreview);
            });
            updatePreview();
        }

        var minInput = document.getElementById('montoMinimo');
        var maxInput = document.getElementById('montoMaximo');
        if (minInput) minInput.addEventListener('input', validarMontos);
        if (maxInput) maxInput.addEventListener('input', validarMontos);

        if (wizardReady) {
            jQuery.validator.unobtrusive.parse(form);
            patchValidatorAria(form);
            ignorarErroresDelServidor(jQuery(form).data('validator'));
            initWizard(form);
        } else {
            // Edición (y cualquier fallback sin jQuery Validate disponible):
            // navegación libre entre tabs, como siempre.
            if (!isWizardMode) iniciarValidacionEntreSolapas(form);
            document.querySelectorAll('#modal-cliente [data-cliente-tab]').forEach(function (tab) {
                tab.addEventListener('click', function () {
                    activateTab(tab.getAttribute('data-cliente-tab').replace('t-', ''));
                });
            });
        }

        // Validar, enviar y mostrar la respuesta lo hace la base (base.submit):
        // un solo envío a la vez, errores por campo y recarga al guardar.
        form.addEventListener('submit', function (e) {
            e.preventDefault();
            base.submit();
        });
    }

    /* ── public API ─────────────────────────────────────────────── */

    // disparador: el botón que abre el formulario; al cerrar, el foco vuelve ahí.
    window.ClienteModal = {
        openCreate: function (disparador) {
            loadPartial('/Cliente/ModalCreate', disparador);
        },
        openEdit: function (id, disparador) {
            loadPartial('/Cliente/ModalEdit/' + id, disparador);
        },
        close: function () {
            if (base) base.hide();
        }
    };

    /* ── init (delegated events, backdrop) ──────────────────────── */

    function init() {
        modal     = document.getElementById('modal-cliente');
        backdrop  = document.getElementById('modal-cliente-backdrop');
        loadingEl = document.getElementById('modal-cliente-loading');
        contentEl = document.getElementById('modal-cliente-content');

        if (!modal) return;
        if (!window.TheBury || typeof window.TheBury.formularioModal !== 'function') {
            console.error('ClienteModal: falta modal-form-base.js (TheBury.formularioModal).');
            return;
        }

        base = window.TheBury.formularioModal({
            modalId: 'modal-cliente',
            formId: 'cliente-modal-form',
            summaryId: 'cliente-modal-validation',
            listId: 'cliente-modal-error-list',
            submitSelector: 'button[type="submit"]',
            invalidClass: 'input-validation-error',
            busyLabel: function () { return isWizardForm() ? 'Creando cliente…' : 'Guardando…'; },
            fallbackError: function () {
                return isWizardForm()
                    ? 'No pudimos crear el cliente. Revisá los datos e intentá nuevamente.'
                    : 'Error al guardar el cliente.';
            },
            // DEF-005: en alta y en edición se compara contra la foto tomada al abrir.
            discard: { message: 'Hay cambios sin guardar. ¿Descartarlos y cerrar?', title: 'Descartar cambios', confirmLabel: 'Descartar' },
            antesDeEnviar: validarAntesDeEnviar,
            mostrarCampos: mostrarCamposConError,
            alCerrar: resetContent
        });

        /* Accordion delegated (inside modal content). En modo wizard la
           navegación la maneja initWizard(): este handler solo aplica a la
           edición, para no pisar aria-current/data-step-state reescribiendo
           aria-selected en cada click dentro del panel activo. */
        modal.addEventListener('click', function (e) {
            var currentForm = document.getElementById('cliente-modal-form');
            if (currentForm && currentForm.getAttribute('data-cliente-wizard') === 'create') return;
            var btn = e.target.closest('[data-cliente-section]');
            if (!btn) return;
            toggleSection(btn.getAttribute('data-cliente-section'));
        });

        /* Click en el fondo: mismo pedido de cierre que Escape, la X y Cancelar
           (Escape y el Tab contenido los atiende la base). */
        backdrop.addEventListener('click', base.requestClose);

        /* Delegated open-create button */
        document.addEventListener('click', function (e) {
            var btn = e.target.closest('[data-cliente-modal-open]');
            if (!btn) return;
            var mode = btn.getAttribute('data-cliente-modal-open');
            if (mode === 'create') {
                window.ClienteModal.openCreate(btn);
            } else if (mode === 'edit') {
                var id = btn.getAttribute('data-cliente-id');
                if (id) window.ClienteModal.openEdit(id, btn);
            }
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
