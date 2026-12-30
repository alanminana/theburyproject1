(() => {
    'use strict';

    window.TheBury = window.TheBury || {};
    if (window.TheBury.SeguridadModule) return;

    const theBury = window.TheBury;

    function fallbackNormalizeText(value) {
        return String(value || '').trim().toLowerCase();
    }

    function createState() {
        return {
            activeModalClose: null,
            scrollControllers: []
        };
    }

    function initSharedUi() {
        theBury.autoDismissToasts?.();
        initTabsScroll();
        initFiltersToggle();
    }

    function normalizeText(value) {
        return typeof theBury.normalizeText === 'function'
            ? theBury.normalizeText(value)
            : fallbackNormalizeText(value);
    }

    function getCurrentUrl() {
        return `${location.pathname}${location.search}`;
    }

    function getById(id) {
        return document.getElementById(id);
    }

    function setBodyScrollLock(locked) {
        document.documentElement.classList.toggle('overflow-hidden', locked);
        document.body.classList.toggle('overflow-hidden', locked);
    }

    // Sin confirmador (shared-ui.js sin cargar) falla acá y no se ejecuta nada.
    function confirmAction(message, callback) {
        theBury.confirmAction(message, callback);
    }

    function resolveReturnUrl(form, result, fallbackUrl) {
        return result?.redirectUrl
            || form?.querySelector('[name="returnUrl"]')?.value
            || fallbackUrl
            || getCurrentUrl();
    }

    function navigateTo(url, fallbackUrl) {
        location.assign(url || fallbackUrl || getCurrentUrl());
    }

    function initScrollAffordance(state, options = {}) {
        const selector = options.selector || '[data-oc-scroll]';
        const boundAttr = options.boundAttr || 'seguridadScrollBound';

        document.querySelectorAll(selector).forEach(root => {
            if (root.dataset[boundAttr] === 'true') return;
            const controller = theBury.initHorizontalScrollAffordance?.(root);
            if (controller) {
                root.dataset[boundAttr] = 'true';
                state.scrollControllers.push(controller);
            }
        });
    }

    function refreshScrollAffordance(state) {
        state.scrollControllers.forEach(controller => controller.update?.());
    }

    function applyResponsiveFooterLayout(footer, buttons = [], options = {}) {
        if (!footer) return;

        const mobile = window.matchMedia('(max-width: 639px)').matches;
        const mobileDirection = options.mobileDirection || 'column';
        const desktopDirection = options.desktopDirection || 'row';
        const mobileJustify = options.mobileJustify || 'flex-start';
        const desktopJustify = options.desktopJustify || 'flex-end';
        const mobileAlign = options.mobileAlign || 'stretch';
        const desktopAlign = options.desktopAlign || 'center';

        footer.style.display = 'flex';
        footer.style.gap = footer.style.gap || '0.75rem';
        footer.style.flexDirection = mobile ? mobileDirection : desktopDirection;
        footer.style.alignItems = mobile ? mobileAlign : desktopAlign;
        footer.style.justifyContent = mobile ? mobileJustify : desktopJustify;

        buttons.filter(Boolean).forEach(button => {
            button.style.width = mobile ? '100%' : 'auto';
            button.style.justifyContent = 'center';
        });
    }

    const ENFOCABLES = 'a[href], button, input:not([type="hidden"]), select, textarea, [tabindex]:not([tabindex="-1"])';

    function enfocables(card) {
        return Array.from(card.querySelectorAll(ENFOCABLES))
            .filter(el => !el.disabled && el.getClientRects().length > 0);
    }

    // Solo para las tarjetas marcadas con data-modal-foco (modales de Usuarios): foco inicial, Tab contenido
    // y retorno al disparador. Devuelve la función que lo deshace.
    function manejarFoco(card, disparador) {
        const enCampo = enfocables(card).find(el => el.matches('input:not([type="checkbox"]), select, textarea'));
        (enCampo || enfocables(card)[0])?.focus();

        const contener = event => {
            if (event.key !== 'Tab') return;
            // Un diálogo abierto encima (confirmador) o el globo de un recorrido de ayuda (erp-recorrido.js) manejan su propio foco.
            if (event.defaultPrevented) return;
            if (event.target instanceof Element && event.target.closest('dialog[open], .driver-popover')) return;
            const items = enfocables(card);
            if (!items.length) return;
            const primero = items[0];
            const ultimo = items[items.length - 1];
            const fuera = !card.contains(document.activeElement);
            if (event.shiftKey && (fuera || document.activeElement === primero)) {
                event.preventDefault();
                ultimo.focus();
            } else if (!event.shiftKey && (fuera || document.activeElement === ultimo)) {
                event.preventDefault();
                primero.focus();
            }
        };
        document.addEventListener('keydown', contener);

        return {
            soltar: () => document.removeEventListener('keydown', contener),
            devolver: () => { if (disparador?.isConnected) disparador.focus(); }
        };
    }

    function bindModalFrame(state, { container, backdrop, card, closeButtons = [], onClosed, disparador = document.activeElement }) {
        if (!container || !backdrop || !card) return null;
        if (typeof state.activeModalClose === 'function') state.activeModalClose();

        let closed = false;
        let foco = null;
        const stopPropagation = event => event.stopPropagation();
        const handleClose = () => close();

        function cleanup() {
            closeButtons.filter(Boolean).forEach(button => button.removeEventListener('click', handleClose));
            backdrop.removeEventListener('click', handleClose);
            card.removeEventListener('click', stopPropagation);
        }

        function close() {
            if (closed) return;
            closed = true;
            cleanup();
            foco?.soltar();
            if (state.activeModalClose === close) state.activeModalClose = null;
            backdrop.classList.replace('opacity-100', 'opacity-0');
            card.classList.replace('scale-100', 'scale-95');
            card.classList.replace('opacity-100', 'opacity-0');
            setTimeout(() => {
                setBodyScrollLock(false);
                onClosed?.();
                foco?.devolver();
            }, 300);
        }

        closeButtons.filter(Boolean).forEach(button => button.addEventListener('click', handleClose));
        backdrop.addEventListener('click', handleClose);
        card.addEventListener('click', stopPropagation);
        state.activeModalClose = close;
        setBodyScrollLock(true);
        if (card.hasAttribute('data-modal-foco')) foco = manejarFoco(card, disparador);
        requestAnimationFrame(() => {
            backdrop.classList.replace('opacity-0', 'opacity-100');
            card.classList.replace('scale-95', 'scale-100');
            card.classList.replace('opacity-0', 'opacity-100');
        });

        return { close };
    }

    function bindEscapeToState(state) {
        if (state.escapeBound) return;
        state.escapeBound = true;
        document.addEventListener('keydown', event => {
            // Durante un recorrido de ayuda, Esc cierra el recorrido y la ventana queda abierta con lo escrito (erp-recorrido.js).
            if (event.key === 'Escape' && typeof state.activeModalClose === 'function' && !document.documentElement.hasAttribute('data-erp-recorrido')) {
                state.activeModalClose();
            }
        });
    }

    function openInjectedModal(state, {
        url,
        container,
        backdropId,
        cardId,
        closeButtonId,
        cancelButtonId,
        onOpen,
        onClosed,
        onError
    }) {
        if (!container) return;

        // Se toma antes del fetch: al llegar la respuesta el foco puede haber cambiado.
        const disparador = document.activeElement;

        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(response => {
                if (!response.ok) throw new Error(response.status);
                return response.text();
            })
            .then(html => {
                container.innerHTML = html;
                const modal = bindModalFrame(state, {
                    container,
                    backdrop: document.getElementById(backdropId),
                    card: document.getElementById(cardId),
                    disparador,
                    closeButtons: [
                        document.getElementById(closeButtonId),
                        document.getElementById(cancelButtonId)
                    ],
                    onClosed: () => {
                        container.innerHTML = '';
                        onClosed?.();
                    }
                });

                if (modal) {
                    onOpen?.(modal);
                }
            })
            .catch(error => {
                onError?.(error);
            });
    }

    // Pestañas: en pantallas chicas la barra scrollea; la pestaña activa se centra y los bordes con
    // pestañas ocultas se atenúan (data-fade-*).
    function initTabsScroll() {
        document.querySelectorAll('.seg-tabs').forEach(nav => {
            if (nav.dataset.segTabsBound === 'true') return;
            nav.dataset.segTabsBound = 'true';

            const updateFades = () => {
                const max = nav.scrollWidth - nav.clientWidth;
                nav.dataset.fadeLeft = nav.scrollLeft > 1 ? 'true' : 'false';
                nav.dataset.fadeRight = max > 1 && nav.scrollLeft < max - 1 ? 'true' : 'false';
            };

            const active = nav.querySelector('[aria-current="page"]');
            if (active) {
                nav.scrollLeft = Math.max(0, active.offsetLeft - (nav.clientWidth - active.offsetWidth) / 2);
            }

            nav.addEventListener('scroll', updateFades, { passive: true });
            window.addEventListener('resize', updateFades);
            updateFades();
        });
    }

    // Filtros secundarios de la barra de herramientas: en pantallas chicas se abren con el botón "Filtros"
    // (en desktop están siempre visibles y el botón está oculto por CSS).
    function initFiltersToggle() {
        document.querySelectorAll('[data-seg-filters-toggle]').forEach(button => {
            if (button.dataset.segFiltersBound === 'true') return;
            const panel = document.getElementById(button.dataset.segFiltersToggle);
            if (!panel) return;
            button.dataset.segFiltersBound = 'true';
            button.addEventListener('click', () => {
                const open = panel.dataset.open !== 'true';
                panel.dataset.open = open ? 'true' : 'false';
                button.setAttribute('aria-expanded', open ? 'true' : 'false');
            });
        });
    }

    // Muestra en el botón "Filtros" cuántos filtros secundarios están activos (visible solo si hay alguno).
    function updateFiltersBadge(panelId, count) {
        const badge = document.querySelector(`[data-seg-filters-toggle="${panelId}"] [data-seg-filters-count]`);
        if (!badge) return;
        badge.textContent = String(count);
        badge.dataset.active = count > 0 ? 'true' : 'false';
    }

    function getDatasetValue(element, keys) {
        if (!element) return '';
        for (const key of keys) {
            const value = element.dataset?.[key];
            if (value !== undefined && value !== null && value !== '') {
                return value;
            }
        }
        return '';
    }

    // Envío AJAX genérico para formularios de modal: fetch + FormData -> JSON,
    // con manejo uniforme de error/loading/éxito. `validate` es opcional (client-side,
    // corre antes del fetch); `onSuccess(result, form)` decide qué hacer al confirmar.
    function bindAjaxModal({
        formId,
        errorBoxId,
        errorListId,
        submitButtonId,
        loadingHtml,
        defaultErrorMessage = 'No se pudo completar la operación.',
        validate,
        onSuccess
    }) {
        const form = document.getElementById(formId);
        if (!form) return null;

        const errorBox = errorBoxId ? document.getElementById(errorBoxId) : null;
        const errorList = errorListId ? document.getElementById(errorListId) : null;
        const submitButton = submitButtonId ? document.getElementById(submitButtonId) : null;
        const defaultSubmitHtml = submitButton?.innerHTML || '';

        const hideErrors = () => {
            if (errorBox) errorBox.classList.add('hidden');
            if (errorList) errorList.innerHTML = '';
        };

        const showErrors = messages => {
            if (!errorBox || !errorList) return;
            // textContent: los motivos de rechazo incluyen nombres de rol enviados por el cliente.
            errorList.replaceChildren(...messages.map(message => {
                const paragraph = document.createElement('p');
                paragraph.textContent = message;
                return paragraph;
            }));
            errorBox.classList.remove('hidden');
            // El cuerpo del modal puede estar desplazado (p. ej. al marcar un rol al final de la lista):
            // sin esto el rechazo queda fuera de la vista y parece que no pasó nada.
            errorBox.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
        };

        const resetSubmitButton = () => {
            if (!submitButton) return;
            submitButton.disabled = false;
            submitButton.innerHTML = defaultSubmitHtml;
        };

        form.addEventListener('submit', event => {
            event.preventDefault();
            hideErrors();

            if (typeof validate === 'function') {
                const validationErrors = validate() || [];
                if (validationErrors.length) {
                    showErrors(validationErrors);
                    return;
                }
            }

            if (submitButton && loadingHtml) {
                submitButton.disabled = true;
                submitButton.innerHTML = loadingHtml;
            }

            fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            })
                .then(response => {
                    // Sin permiso para la acción, el filtro redirige a AccessDenied (HTML), no devuelve JSON.
                    if (response.redirected && /AccessDenied/i.test(response.url)) {
                        throw new Error('forbidden');
                    }
                    return response.json();
                })
                .then(result => {
                    if (result.success) {
                        onSuccess?.(result, form);
                        return;
                    }
                    showErrors(result.errors || [defaultErrorMessage]);
                    resetSubmitButton();
                })
                .catch(error => {
                    showErrors([error?.message === 'forbidden'
                        ? 'No tenés permiso para realizar esta acción.'
                        : 'Error de conexión. Intentá de nuevo.']);
                    resetSubmitButton();
                });
        });

        return { form, hideErrors, showErrors };
    }

    const SeguridadModule = {
        createState,
        initSharedUi,
        normalizeText,
        getCurrentUrl,
        getById,
        setBodyScrollLock,
        confirmAction,
        resolveReturnUrl,
        navigateTo,
        initScrollAffordance,
        refreshScrollAffordance,
        applyResponsiveFooterLayout,
        bindModalFrame,
        bindEscapeToState,
        openInjectedModal,
        bindAjaxModal,
        updateFiltersBadge,
        getReturnUrl(element) {
            return getDatasetValue(element, ['seguridadReturnUrl', 'returnUrl']);
        },
        getUserId(element) {
            return getDatasetValue(element, ['seguridadUserId', 'userId']);
        },
        getRoleId(element) {
            return getDatasetValue(element, ['seguridadRoleId', 'roleId']);
        },
        getRoleName(element) {
            return getDatasetValue(element, ['seguridadRoleName', 'roleName']);
        },
        getHasUsers(element) {
            return getDatasetValue(element, ['seguridadHasUsers', 'hasUsers']) === 'true';
        },
        getBulkAction(element) {
            return getDatasetValue(element, ['seguridadBulkAction', 'bulkAction']);
        },
        getBulkModal(element) {
            return getDatasetValue(element, ['seguridadBulkModal', 'bulkModal']);
        }
    };

    theBury.SeguridadModule = SeguridadModule;
})();
