/* Configuración › Dólar: solo presentación. Qué se guarda y quién puede hacerlo lo decide el servidor.
   - Ajustes: guardar con otra fuente del dólar pide confirmar qué cambia. El texto de cada fuente lo escribe el servidor en su
     <option data-confirmar-fuente>; acá solo se pasa al data-confirm del formulario, que csp-actions.js lee al enviar. Con la
     fuente guardada no se pregunta.
   - Dólar de hoy: «Cargar a mano» del encabezado llega con ?cargar=1 y la ventana abierta. Al cerrarla se saca el parámetro de la
     dirección, para que recargar o volver a la página no la abra otra vez. */
(function () {
    'use strict';

    document.querySelectorAll('select[data-fuente-guardada]').forEach(function (select) {
        var form = select.form;
        if (!form) return;
        function marcar() {
            var opcion = select.options[select.selectedIndex];
            var aviso = opcion ? opcion.getAttribute('data-confirmar-fuente') : null;
            if (aviso) form.setAttribute('data-confirm', aviso);
            else form.removeAttribute('data-confirm');
        }
        select.addEventListener('change', marcar);
        // Vuelve con errores del servidor: lo elegido puede ser ya otra fuente.
        marcar();
    });

    var manual = document.getElementById('dolar-manual');
    if (manual) {
        manual.addEventListener('close', function () {
            var url = new URL(window.location.href);
            if (!url.searchParams.has('cargar')) return;
            url.searchParams.delete('cargar');
            window.history.replaceState(window.history.state, '', url);
        });
    }
})();
