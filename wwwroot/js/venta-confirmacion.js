// Fase 4.9 (circuito de permisos): pantalla de confirmación de solo lectura (Venta/Confirmacion).
// Solo muestra el bloque «Moneda de cobro» de una venta en efectivo con su total (y el total pactado en US$, si la venta es en dólares);
// el servidor vuelve a exigir todo al confirmar.
(function () {
    'use strict';

    const contenedor = document.querySelector('[data-confirmacion-moneda-cobro]');
    const root = contenedor?.querySelector('[data-moneda-cobro]');
    if (!root || !window.MonedaCobro) return;

    if (contenedor.dataset.totalUsd) root.dataset.totalUsd = contenedor.dataset.totalUsd;
    window.MonedaCobro.configurar(root, { total: Number.parseFloat(contenedor.dataset.total), esEfectivo: true });
})();
