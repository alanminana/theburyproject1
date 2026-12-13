(function () {
    'use strict';

    const panel = document.querySelector('[data-contrato-panel]');
    if (!panel) return;

    const formGenerar = document.querySelector('[data-contrato-generar-form]');
    const formConfirmar = document.querySelector('[data-contrato-confirmar-form]');
    const btnGenerar = document.querySelector('[data-contrato-generar-btn]');
    const feedback = document.getElementById('contrato-feedback');

    const statePendiente = document.querySelector('[data-contrato-state-pendiente]');
    const stateGenerado = document.querySelector('[data-contrato-state-generado]');
    const titlePendiente = document.querySelector('[data-contrato-title-pendiente]');
    const titleGenerado = document.querySelector('[data-contrato-title-generado]');
    const verLink = document.querySelector('[data-contrato-ver-link]');

    const anuncio = document.querySelector('[data-contrato-anuncio]');
    const cerrar = document.querySelector('[data-contrato-cerrar]');

    // El panel tapa la pantalla: se abre como diálogo modal para que el fondo quede inerte, el foco no se
    // escape y Escape haga lo mismo que la X. No se cierra mientras se está generando.
    if (typeof panel.showModal === 'function') {
        panel.removeAttribute('open');
        panel.showModal();
        const salir = () => cerrar?.click();
        panel.addEventListener('cancel', (event) => {
            event.preventDefault();
            if (!btnGenerar?.disabled) salir();
        });
        // Un segundo Escape seguido cierra el diálogo aunque se cancele el primero: nunca dejar la página vacía.
        panel.addEventListener('close', () => {
            if (btnGenerar?.disabled) panel.showModal();
            else salir();
        });
    }

    function show(el) { el?.classList.remove('hidden'); }
    function hide(el) { el?.classList.add('hidden'); }

    function setFeedback(message) {
        if (!feedback) return;
        if (!message) {
            feedback.textContent = '';
            hide(feedback);
            return;
        }

        feedback.textContent = message;
        show(feedback);
    }

    function setGenerado(verUrl) {
        hide(statePendiente);
        show(stateGenerado);
        hide(titlePendiente);
        show(titleGenerado);
        hide(formGenerar);
        show(formConfirmar);
        setFeedback('');

        if (verUrl && verLink) {
            verLink.href = verUrl;
        }

        if (anuncio) anuncio.textContent = 'Contrato generado';
        verLink?.focus();
    }

    formGenerar?.addEventListener('submit', async function (event) {
        event.preventDefault();

        const originalHtml = btnGenerar ? btnGenerar.innerHTML : '';
        if (btnGenerar) {
            btnGenerar.disabled = true;
            btnGenerar.innerHTML = '<span class="material-symbols-outlined animate-spin text-[20px]" aria-hidden="true">progress_activity</span> Generando contrato...';
        }

        setFeedback('');
        formGenerar.setAttribute('aria-busy', 'true');

        try {
            const response = await fetch(formGenerar.action, {
                method: 'POST',
                body: new FormData(formGenerar),
                headers: { 'X-Requested-With': 'XMLHttpRequest' },
                credentials: 'same-origin'
            });

            // Sin permiso el servidor responde 403, a veces sin cuerpo: no es un problema de conexión.
            const data = response.status === 403
                ? await response.json().catch(() => ({ message: 'No tenés permiso para generar el contrato.' }))
                : await response.json();
            if (!response.ok || !data.success) {
                throw new Error(data.message || 'No se pudo generar el contrato.');
            }

            setGenerado(data.verUrl);

            if (data.verUrl && typeof window.open === 'function') {
                window.open(data.verUrl, '_blank', 'noopener');
            }
        } catch (error) {
            // Fallo de red o respuesta que no es JSON: el texto del navegador no le sirve al usuario.
            const esTecnico = error.name === 'TypeError' || error.name === 'SyntaxError'; // WebKit lanza un DOMException
            setFeedback((!esTecnico && error.message) || 'No se pudo generar el contrato. Verificá la conexión e intentá nuevamente.');
            feedback?.focus();
        } finally {
            formGenerar.removeAttribute('aria-busy');
            if (btnGenerar) {
                btnGenerar.disabled = false;
                btnGenerar.innerHTML = originalHtml;
            }
        }
    });
})();
