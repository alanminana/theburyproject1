/*
 * Detalle de la cotización: diálogo «Cancelar la cotización» (H-20). El motivo es obligatorio y el diálogo ya es la confirmación.
 */
(function () {
    'use strict';
    var panel = document.getElementById('cotizacion-cancelar-panel');
    if (!panel) return;
    var form = document.getElementById('cotizacion-cancelar-form');
    var motivo = document.getElementById('cotizacion-cancelar-motivo');
    var boton = document.getElementById('cotizacion-cancelar-btn');
    var error = document.getElementById('cotizacion-cancelar-error');

    var enviando = false;

    function mostrarError(texto) {
        error.textContent = texto;
        error.classList.remove('hidden');
        motivo.focus();
    }

    function limpiarError() {
        error.classList.add('hidden');
        motivo.removeAttribute('aria-invalid');
    }

    function ocupado(valor) {
        enviando = valor;
        boton.disabled = valor;
        form.setAttribute('aria-busy', String(valor));
    }

    motivo.addEventListener('input', limpiarError);

    form.addEventListener('submit', function (e) {
        e.preventDefault();
        if (enviando) return;
        limpiarError();
        var texto = motivo.value.trim();
        if (!texto) {
            motivo.setAttribute('aria-invalid', 'true');
            mostrarError('Escribí por qué se cancela.');
            return;
        }
        cancelar(texto);
    });

    async function cancelar(texto) {
        ocupado(true);
        try {
            var token = form.querySelector('input[name="__RequestVerificationToken"]');
            var resp = await fetch(panel.dataset.cancelarUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token ? token.value : '' },
                body: JSON.stringify({ motivo: texto })
            });
            // Éxito: queda bloqueado hasta que la recarga muestre el nuevo estado.
            if (resp.ok) { window.location.reload(); return; }
            var data = null;
            try { data = await resp.json(); } catch (_) { }
            var errores = data && (data.errores || (data.error ? [data.error] : null));
            mostrarError(errores && errores.length ? errores.join(' ') : 'No se pudo cancelar la cotización. Volvé a intentarlo.');
        } catch (_) {
            mostrarError('No pudimos comunicarnos con el servidor. Fijate la conexión y volvé a intentarlo.');
        }
        ocupado(false);
    }

    // El botón que lo abrió está dentro de un menú que ya se cerró: el foco vuelve al botón del menú.
    panel.addEventListener('close', function () {
        document.querySelector('[popovertarget="cotizacion-mas"]')?.focus();
    });
    // Con el envío en curso no se cierra: no se sabría si quedó cancelada.
    panel.addEventListener('cancel', function (e) { if (enviando) e.preventDefault(); });
})();
