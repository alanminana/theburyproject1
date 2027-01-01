/**
 * configurar-faltante.js
 * «Configurar…» junto a un rechazo por configuración faltante que llega por fetch (B-9). El servidor manda
 * `configurar = { texto, url }` solo si el usuario tiene el permiso de escritura del destino (Helpers/DestinosConfiguracion.ParaJson);
 * acá se le suma la vuelta (`returnUrl`: la pantalla en la que está, o la que se indique) y se dibuja un <a> real. Texto y dirección
 * van por textContent y href: nada de innerHTML. Del lado servidor, el mismo enlace lo dibuja Shared/_ConfigurarFaltante.
 *
 *  - TheBury.enlaceConfigurar(configurar, volverA?) → <a class="erp-enlace" data-configurar-faltante> o null.
 *  - TheBury.mostrarConConfigurar(elemento, mensaje, configurar, volverA?) → pone el mensaje en el aviso y, si corresponde, el enlace
 *    a continuación (los dos en un mismo <span>: los avisos .alert-erp son flex).
 */
(function () {
    'use strict';

    const TheBury = window.TheBury = window.TheBury || {};

    TheBury.enlaceConfigurar = function (configurar, volverA) {
        if (!configurar || typeof configurar.url !== 'string' || typeof configurar.texto !== 'string') return null;
        let destino;
        try {
            destino = new URL(configurar.url, window.location.origin);
        } catch {
            return null;
        }
        // Solo direcciones del propio ERP; el servidor vuelve a validar returnUrl (solo local).
        if (destino.origin !== window.location.origin) return null;
        destino.searchParams.set('returnUrl', volverA || (window.location.pathname + window.location.search));

        const enlace = document.createElement('a');
        enlace.className = 'erp-enlace';
        enlace.href = destino.pathname + destino.search + destino.hash;
        enlace.dataset.configurarFaltante = '';
        enlace.textContent = configurar.texto;
        return enlace;
    };

    TheBury.mostrarConConfigurar = function (elemento, mensaje, configurar, volverA) {
        if (!elemento) return;
        const enlace = mensaje ? TheBury.enlaceConfigurar(configurar, volverA) : null;
        if (!enlace) {
            elemento.textContent = mensaje || '';
            return;
        }
        const cuerpo = document.createElement('span');
        cuerpo.append(mensaje, ' ', enlace);
        elemento.replaceChildren(cuerpo);
    };
})();
