// details-venta.js — detalle de una venta. Los diálogos y el menú son declarativos (shared-ui.js).
(function () {
    'use strict';

    // Envío: «Fallido» exige motivo y «Reprogramado» exige nueva fecha, con motivo opcional (VentaEnvioService.CambiarEstadoAsync).
    const ESTADO_ENVIO_FALLIDO = '5';
    const ESTADO_ENVIO_REPROGRAMADO = '7';
    const estado = document.getElementById('envio-nuevo-estado');

    if (estado) {
        const fechaBloque = document.getElementById('envio-fecha-bloque');
        const fecha = document.getElementById('envio-fecha-programada');
        const motivoBloque = document.getElementById('envio-motivo-bloque');
        const motivo = document.getElementById('envio-motivo');
        const motivoLabel = document.getElementById('envio-motivo-label');

        const actualizar = function () {
            const fallido = estado.value === ESTADO_ENVIO_FALLIDO;
            const reprogramado = estado.value === ESTADO_ENVIO_REPROGRAMADO;
            fechaBloque.hidden = !reprogramado;
            fecha.required = reprogramado;
            motivoBloque.hidden = !fallido && !reprogramado;
            motivo.required = fallido;
            motivoLabel.textContent = reprogramado ? motivoLabel.dataset.labelReprogramado : motivoLabel.dataset.labelFallido;
            // Lo que no corresponde al estado elegido no se envía.
            if (!reprogramado) fecha.value = '';
            if (motivoBloque.hidden) motivo.value = '';
        };

        estado.addEventListener('change', actualizar);
        actualizar();
    }

    // Al imprimir, las secciones cerradas salen completas.
    let abiertasParaImprimir = [];
    window.addEventListener('beforeprint', function () {
        abiertasParaImprimir = Array.from(document.querySelectorAll('#venta-details-page details:not([open])'));
        abiertasParaImprimir.forEach(function (seccion) { seccion.open = true; });
    });
    window.addEventListener('afterprint', function () {
        abiertasParaImprimir.forEach(function (seccion) { seccion.open = false; });
        abiertasParaImprimir = [];
    });
})();
