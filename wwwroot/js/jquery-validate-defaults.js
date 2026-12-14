// Valores por defecto de jQuery Validate para todo el sistema. Se carga antes de jquery.validate.unobtrusive, que crea los validadores.
(function ($) {
    'use strict';
    if (!$ || !$.validator) return;
    $.validator.setDefaults({
        // Sin esto la biblioteca inserta los mensajes como HTML. Los del sistema son texto: un valor ingresado que termine dentro de uno
        // no puede interpretarse como marcado.
        escapeHtml: true,
        // ":hidden" es el valor original. "[form]": desde 1.20 también valida los campos de afuera del formulario (los diálogos de
        // Crédito personal), pero unobtrusive busca el lugar del mensaje solo adentro: frenaría el envío sin decir por qué.
        ignore: ':hidden, [form]'
    });
})(window.jQuery);
