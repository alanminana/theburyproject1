/**
 * caja-index.js — Módulo de Cajas Index
 * Toast auto-dismiss, el filtro «Mostrar» de «Tus cajas» y el panel Crear / Editar caja
 */
(() => {
    'use strict';

    const container = document.getElementById('modalCajaContainer');
    const feedbackSlot = document.getElementById('caja-index-feedback-slot');
    const lgMedia = window.matchMedia('(min-width: 1024px)');

    TheBury.autoDismissToasts();
    initFiltro();

    // ── Helpers ──
    // «Tus cajas»: «Mostrar» (en «Más filtros») filtra en el navegador por data-state. Por defecto, las activas (disponibles y en
    // uso); «Archivadas» muestra solo las archivadas. El conteo dice qué se ve y el filtro elegido es un botón que lo quita.
    function initFiltro() {
        const select = document.querySelector('[data-caja-filtro]');
        if (!select) return;
        const popover = document.getElementById('caja-filtros');
        const conteo = document.querySelector('[data-caja-conteo]');
        const quitar = document.querySelector('[data-caja-filtro-quitar]');
        const nombre = quitar?.querySelector('[data-caja-filtro-nombre]');
        const vacio = document.querySelector('[data-caja-sin-filas]');
        const sufijos = { all: ['caja activa', 'cajas activas'], disp: ['caja disponible', 'cajas disponibles'],
            uso: ['caja en uso', 'cajas en uso'], arch: ['caja archivada', 'cajas archivadas'] };

        function aplicar(valor) {
            let visibles = 0;
            document.querySelectorAll('#cajas-activas-tbody tr, #cajas-inactivas-tbody tr').forEach((fila) => {
                const ver = valor === 'all' ? fila.dataset.state !== 'arch' : fila.dataset.state === valor;
                fila.hidden = !ver;
                if (ver) visibles++;
            });
            const sufijo = (sufijos[valor] || sufijos.all)[visibles === 1 ? 0 : 1];
            if (conteo) {
                const cifra = document.createElement('strong');
                cifra.textContent = String(visibles);
                conteo.replaceChildren(cifra, document.createTextNode(' ' + sufijo));
            }
            if (quitar && nombre) {
                const opcion = select.querySelector(`option[value="${valor}"]`);
                nombre.textContent = opcion?.dataset.texto || '';
                quitar.setAttribute('aria-label', `Quitar el filtro ${nombre.textContent.toLowerCase()}: volver a las cajas activas`);
                quitar.hidden = valor === 'all';
            }
            if (vacio) vacio.hidden = visibles > 0;
        }

        document.querySelector('[data-caja-filtro-aplicar]')?.addEventListener('click', () => {
            aplicar(select.value);
            if (popover?.matches(':popover-open')) popover.hidePopover();
        });
        // El botón que se toca desaparece: el foco pasa a «Más filtros».
        quitar?.addEventListener('click', () => {
            select.value = 'all';
            aplicar('all');
            document.querySelector('[popovertarget="caja-filtros"]')?.focus();
        });
        // La página llega con las activas a la vista (el servidor esconde las archivadas): el navegador no debe recordar otra opción.
        select.value = 'all';
    }

    function showPageFeedback(message, type) {
        if (!feedbackSlot || !message) return;

        const typeMap = {
            error:   { cls: 'alert-erp-error',   icon: 'error',        role: 'alert'  },
            warning: { cls: 'alert-erp-warning',  icon: 'warning',      role: 'alert'  },
            success: { cls: 'alert-erp-success',  icon: 'check_circle', role: 'status' }
        };
        const v = typeMap[type] || typeMap.error;
        const toast = document.createElement('div');
        toast.className = `toast-msg alert-erp ${v.cls}`;
        toast.setAttribute('role', v.role);
        const iconSpan = document.createElement('span');
        iconSpan.className = 'material-symbols-outlined';
        iconSpan.textContent = v.icon;
        toast.appendChild(iconSpan);
        toast.appendChild(document.createTextNode(message));

        feedbackSlot.replaceChildren(toast);
        TheBury.autoDismissToasts();
    }

    function showLoading() {
        if (!container) return;
        if (lgMedia.matches) {
            container.innerHTML =
                '<div class="lg:h-full">' +
                '<div class="sticky top-0 max-h-[calc(100vh-4rem)] w-[28rem] bg-white dark:bg-slate-900 rounded-2xl border border-slate-200 dark:border-slate-800 shadow-2xl flex flex-col items-center justify-center gap-3 min-h-[12rem]">' +
                '  <span class="material-symbols-outlined text-primary text-3xl animate-spin">progress_activity</span>' +
                '  <p class="text-sm text-slate-500">Cargando...</p>' +
                '</div></div>';
        } else {
            container.innerHTML =
                '<div class="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm">' +
                '  <div class="bg-white dark:bg-slate-900 rounded-2xl p-8 flex flex-col items-center gap-3 shadow-2xl">' +
                '    <span class="material-symbols-outlined text-primary text-3xl animate-spin">progress_activity</span>' +
                '    <p class="text-sm text-slate-500">Cargando...</p>' +
                '  </div></div>';
        }
    }

    function clearModalErrors() {
        const errBox = container?.querySelector('#modal-caja-errors');
        if (!errBox) return;
        errBox.classList.add('hidden');
        errBox.textContent = '';
    }

    function setModalErrors(messages) {
        const errBox = container?.querySelector('#modal-caja-errors');
        if (!errBox) return;

        const safeMessages = (messages || []).filter(Boolean);
        if (!safeMessages.length) {
            errBox.classList.add('hidden');
            errBox.textContent = '';
            return;
        }

        errBox.innerHTML = safeMessages.map((message) => `<p>${escapeHtml(message)}</p>`).join('');
        errBox.classList.remove('hidden');
    }

    function animateDrawerIn() {
        const panel = container.querySelector('#modal-caja-panel');
        const backdrop = container.querySelector('#modal-caja-backdrop');
        if (!panel) return;

        if (lgMedia.matches) return;

        requestAnimationFrame(() => {
            if (backdrop) {
                backdrop.classList.remove('hidden');
                requestAnimationFrame(() => backdrop.classList.add('opacity-100'));
            }
            panel.classList.remove('translate-x-full');
        });
    }

    function animateDrawerOut(callback) {
        if (lgMedia.matches) { callback?.(); return; }

        const panel = container.querySelector('#modal-caja-panel');
        const backdrop = container.querySelector('#modal-caja-backdrop');
        if (!panel) { callback?.(); return; }

        if (backdrop) backdrop.classList.remove('opacity-100');
        panel.classList.add('translate-x-full');
        panel.addEventListener('transitionend', () => callback?.(), { once: true });
    }

    function closeModal() {
        if (!container) return;
        animateDrawerOut(() => { container.innerHTML = ''; });
    }

    function handleModalFetchError(message, err) {
        if (container) {
            container.innerHTML = '';
        }
        if (err) {
            console.error(message, err);
        }
        showPageFeedback('No se pudo cargar el formulario. Intente nuevamente.', 'error');
    }

    function loadModal(url) {
        if (!container) return;

        showLoading();
        fetch(url, { credentials: 'same-origin' })
            .then((res) => {
                if (!res.ok) {
                    throw new Error('HTTP ' + res.status);
                }
                return res.text();
            })
            .then((html) => {
                container.innerHTML = html;
                bindFormAndBackdrop();
                container.querySelector('input[name="Codigo"]')?.focus();
            })
            .catch((err) => handleModalFetchError(`Modal load error: ${url}`, err));
    }

    // Tras guardar se recarga en vez de parchar el DOM: las filas/tarjetas armadas en el cliente no
    // traían "Eliminar" ni el RowVersion vigente, y los contadores (KPIs, cantidades de «Mostrar» y el conteo)
    // quedaban desactualizados hasta el próximo F5.
    function onCajaGuardada(entity, form) {
        if (!entity) return;

        const isEdit = form && form.querySelector('[name="Id"]') && form.querySelector('[name="Id"]').value !== '0';
        showPageFeedback((isEdit ? 'Caja actualizada: ' : 'Caja creada: ') + entity.nombre, 'success');
        setTimeout(() => location.reload(), 800);
    }

    function bindFormAndBackdrop() {
        const form = container.querySelector('#formCaja');
        const backdrop = container.querySelector('#modal-caja-backdrop');
        if (!form) return;

        animateDrawerIn();

        // Cerrar al click en backdrop (mobile)
        if (backdrop) {
            backdrop.addEventListener('click', () => closeModal());
        }

        // Interceptar submit
        form.addEventListener('submit', async (e) => {
            e.preventDefault();
            const btn = container.querySelector('#btnGuardarCaja');
            clearModalErrors();
            if (btn) { btn.disabled = true; btn.classList.add('opacity-60'); }

            try {
                const formData = new FormData(form);
                // Checkbox "Activa": si no está checked, enviar false explícitamente
                if (!form.querySelector('[name="Activa"]').checked) {
                    formData.set('Activa', 'false');
                }

                const res = await fetch(form.action, {
                    method: 'POST',
                    body: formData,
                    headers: { 'X-Requested-With': 'XMLHttpRequest' },
                    credentials: 'same-origin'
                });
                const data = await res.json();

                if (data.ok) {
                    closeModal();
                    onCajaGuardada(data.entity, form);
                } else if (data.errors && data.errors.length) {
                    setModalErrors(data.errors);
                } else {
                    setModalErrors(['No se pudo completar la operación.']);
                }
            } catch (err) {
                setModalErrors(['Error de conexión. Intente nuevamente.']);
            } finally {
                if (btn) { btn.disabled = false; btn.classList.remove('opacity-60'); }
            }
        });
    }

    function escapeHtml(str) {
        const div = document.createElement('div');
        div.textContent = str;
        return div.innerHTML;
    }

    document.addEventListener('click', (e) => {
        const createTrigger = e.target.closest('[data-caja-open-create]');
        if (createTrigger) {
            e.preventDefault();
            loadModal('/Caja/CreatePartial');
            return;
        }

        const editTrigger = e.target.closest('[data-caja-open-edit]');
        if (editTrigger) {
            e.preventDefault();
            const id = editTrigger.dataset.cajaId;
            if (!id) {
                showPageFeedback('No se pudo identificar la caja seleccionada.', 'error');
                return;
            }
            loadModal('/Caja/EditPartial/' + encodeURIComponent(id));
            return;
        }

        const closeTrigger = e.target.closest('[data-caja-close-modal]');
        if (closeTrigger && container?.contains(closeTrigger)) {
            e.preventDefault();
            closeModal();
        }
    });

    // Cerrar con Escape
    document.addEventListener('keydown', (e) => {
        // Durante un recorrido de ayuda, Esc cierra el recorrido y deja el panel con lo escrito.
        if (document.documentElement.hasAttribute('data-erp-recorrido')) return;
        if (e.key === 'Escape' && container?.querySelector('#modal-caja')) {
            closeModal();
        }
    });
})();
