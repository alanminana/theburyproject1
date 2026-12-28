/**
 * producto-form-secciones.js
 * Secciones desplegables del formulario único de producto (_ProductoFormulario.cshtml), para el alta y la edición.
 * Reemplaza a las solapas (rediseño de Inventario, S-07): abre la sección de un campo con error, para que se vea y reciba
 * el foco, y la que pida quien abre el formulario. Las secciones son <details data-prod-seccion="…"> nativos.
 */
window.ProductoFormSecciones = (function () {
    'use strict';

    function wire(form) {
        if (!form) return null;

        function secciones() {
            return Array.prototype.slice.call(form.querySelectorAll('details[data-prod-seccion]'));
        }

        function abrir(nombre) {
            var seccion = form.querySelector('details[data-prod-seccion="' + nombre + '"]');
            if (seccion) seccion.open = true;
            return seccion;
        }

        // Campo por su name o por el data-valmsg-for de su mensaje (los nombres que devuelve el servidor).
        function mostrarCampo(nombre) {
            var selector = '[name="' + CSS.escape(nombre) + '"], [data-valmsg-for="' + CSS.escape(nombre) + '"]';
            var campo = form.querySelector(selector);
            var seccion = campo && campo.closest('details[data-prod-seccion]');
            if (seccion) seccion.open = true;
            return !!campo;
        }

        return {
            abrir: abrir,
            mostrarCampo: mostrarCampo,
            mostrarErrores: function (errores) { Object.keys(errores || {}).forEach(mostrarCampo); },
            reiniciar: function () { secciones().forEach(function (s) { s.open = false; }); }
        };
    }

    return { wire: wire };
})();
