(function () {
    'use strict';

    const form = document.querySelector('[data-facturar-form]');
    const submit = document.querySelector('[data-facturar-submit]');
    if (!form || !submit) return;

    const textoOriginal = submit.innerHTML;
    let enCurso = false;

    form.addEventListener('submit', function (e) {
        // Segundo envío (doble clic o doble Enter) antes de que el botón llegue a bloquearse: se descarta.
        if (enCurso) {
            e.preventDefault();
            return;
        }

        // La validación del navegador (jquery-validate) puede cancelar el envío después de este handler:
        // se espera a que termine el despacho del evento y solo entonces se bloquea el botón. Si el envío
        // quedó cancelado, el botón sigue activo para corregir el campo y reintentar.
        if (e.defaultPrevented) return;
        enCurso = true;
        setTimeout(function () {
            if (e.defaultPrevented) {
                enCurso = false;
                return;
            }
            submit.disabled = true;
            submit.setAttribute('aria-busy', 'true');
            submit.innerHTML = '<span class="material-symbols-outlined animate-spin" aria-hidden="true">progress_activity</span> Emitiendo factura...';
        }, 0);
    });

    // Volver con "atrás" puede restaurar la página desde bfcache con el botón bloqueado.
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        enCurso = false;
        submit.disabled = false;
        submit.removeAttribute('aria-busy');
        submit.innerHTML = textoOriginal;
    });
})();
