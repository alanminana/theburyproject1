/* Diferencias de cambio: aviso y degradados del desplazamiento horizontal de la tabla (helper compartido). */
(function () {
    'use strict';
    var root = document.querySelector('[data-dif-scroll]');
    if (root && window.TheBury && typeof window.TheBury.initHorizontalScrollAffordance === 'function') {
        window.TheBury.initHorizontalScrollAffordance(root);
    }
})();
