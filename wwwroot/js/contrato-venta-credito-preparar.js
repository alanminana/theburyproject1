/*
 * «Contrato del crédito» (Views/ContratoVentaCredito/Preparar.cshtml): genera el contrato sin recargar, abre el PDF y deja la
 * pantalla lista para confirmar. Sin JavaScript, el formulario se envía igual y la página vuelve con el contrato generado.
 */
(function () {
    'use strict';

    const formGenerar = document.querySelector('[data-contrato-generar-form]');
    if (!formGenerar) return;

    const btnGenerar = document.querySelector('[data-contrato-generar-btn]');
    const formConfirmar = document.querySelector('[data-contrato-confirmar-form]');
    const verLink = document.querySelector('[data-contrato-ver-link]');
    const feedback = document.getElementById('contrato-feedback');
    const anuncio = document.querySelector('[data-contrato-anuncio]');
    const contenidoBoton = Array.from(btnGenerar.childNodes);
    let generando = false;

    // B-9: si falta configurar algo y el usuario puede arreglarlo, el servidor manda `configurar` y el aviso suma «Configurar…».
    function setFeedback(message, configurar) {
        if (window.TheBury?.mostrarConConfigurar) window.TheBury.mostrarConConfigurar(feedback, message, configurar);
        else feedback.textContent = message;
        feedback.hidden = !message;
    }

    // [data-contrato-solo="pendiente|generado"]: lo que se ve en cada uno de los dos momentos.
    function setGenerado(verUrl) {
        document.querySelectorAll('[data-contrato-solo]').forEach(function (el) {
            el.hidden = el.dataset.contratoSolo !== 'generado';
        });
        formGenerar.classList.add('hidden');
        formConfirmar?.classList.remove('hidden');
        if (verUrl) verLink.href = verUrl;
        anuncio.textContent = 'Contrato generado';
        verLink.focus();
    }

    formGenerar.addEventListener('submit', async function (event) {
        event.preventDefault();
        if (generando) return;
        generando = true;
        btnGenerar.disabled = true;
        btnGenerar.textContent = 'Generando el contrato…';
        formGenerar.setAttribute('aria-busy', 'true');
        setFeedback('');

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
                const rechazo = new Error(data.message || 'No se pudo generar el contrato.');
                rechazo.configurar = data.configurar;
                throw rechazo;
            }

            setGenerado(data.verUrl);
            if (data.verUrl) window.open(data.verUrl, '_blank', 'noopener');
        } catch (error) {
            // Fallo de red o respuesta que no es JSON: el texto del navegador no le sirve al usuario.
            const esTecnico = error.name === 'TypeError' || error.name === 'SyntaxError'; // WebKit lanza un DOMException
            setFeedback((!esTecnico && error.message) || 'No se pudo generar el contrato. Verificá la conexión e intentá nuevamente.',
                esTecnico ? null : error.configurar);
            feedback.focus();
        } finally {
            generando = false;
            formGenerar.removeAttribute('aria-busy');
            btnGenerar.disabled = false;
            btnGenerar.replaceChildren(...contenidoBoton);
        }
    });
})();
