// Configuración: el aviso superior sigue al interruptor de publicación real.
(function () {
    'use strict';
    var toggle = document.querySelector('[data-ml-permitir]');
    var card = document.querySelector('[data-ml-publish-card]');
    if (!toggle || !card) return;
    var state = card.querySelector('[data-ml-publish-state]');
    function sync() { if (state) state.textContent = toggle.checked ? 'Permitida' : 'Bloqueada'; }
    toggle.addEventListener('change', sync);
    window.addEventListener('pageshow', sync);
    sync();
})();
