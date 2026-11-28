/*
 * Modo dolarizado: todo formulario que se envía declara con qué cotización aplicada se mostraron sus importes.
 * El evento «formdata» cubre el envío nativo y los envíos por AJAX armados con new FormData(formulario).
 * El servidor rechaza un precio en pesos sin este dato o con uno anterior; acá no se valida nada.
 */
(function () {
    'use strict';

    const meta = document.querySelector('meta[name="token-monetario"]');
    if (!meta) return;

    document.addEventListener('formdata', function (evento) {
        // Los filtros (GET) no guardan nada y el dato terminaría en la URL.
        if ((evento.target.getAttribute('method') || '').toLowerCase() === 'get') return;
        if (!evento.formData.has('TokenMonetario')) {
            evento.formData.set('TokenMonetario', meta.content);
        }
    }, true);
})();
