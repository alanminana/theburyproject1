// Fase 4.8, lote 3: vista previa del equivalente en pesos y del vuelto al recibir dólares billete. Solo informa: el servidor
// recalcula y valida todo (cotización, pendiente, vuelto máximo y pesos disponibles).
(function () {
    'use strict';
    const form = document.querySelector('form[data-recepcion-dolares]');
    if (!form) return;
    const input = form.querySelector('input[name="MontoUsd"]');
    const salida = form.querySelector('[data-recepcion-calculo]');
    if (!input || !salida) return;

    const tc = Number(form.dataset.tipoCambio);
    const pendiente = Number(form.dataset.pendiente);
    const vueltoMaximo = Number(form.dataset.vueltoMaximo);
    const pesos = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const redondear = (n) => Math.round(n * 100) / 100;
    const textoInicial = salida.textContent;

    function actualizar() {
        const usd = Number(input.value);
        if (!input.value || !(usd > 0) || !(tc > 0)) {
            salida.textContent = textoInicial;
            salida.removeAttribute('data-excede');
            return;
        }
        const equivalente = redondear(usd * tc);
        const vuelto = Math.max(0, redondear(equivalente - pendiente));
        const resta = Math.max(0, redondear(pendiente - equivalente));
        let texto = `Equivale a $ ${pesos.format(equivalente)}. `;
        if (vuelto > 0) texto += `Vuelto en pesos: $ ${pesos.format(vuelto)}.`;
        else if (resta > 0) texto += `Falta cobrar $ ${pesos.format(resta)} en pesos.`;
        else texto += 'Sin vuelto.';
        const excede = vuelto >= vueltoMaximo;
        if (excede) texto += ' El vuelto supera el máximo permitido: recibí menos dólares.';
        salida.textContent = texto;
        salida.toggleAttribute('data-excede', excede);
    }

    input.addEventListener('input', actualizar);
    actualizar();
})();
