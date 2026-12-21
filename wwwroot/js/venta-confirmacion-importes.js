/**
 * venta-confirmacion-importes.js (D-06)
 * Muestra los precios que tenía la venta (guardados o en pantalla) frente a los vigentes. No calcula nada: la comparación y su
 * huella vienen del servidor. Aceptar solo escribe la huella en el formulario; el guardado sigue siendo el de siempre
 * y el servidor vuelve a comparar, así que si los importes cambian otra vez, se vuelve a preguntar.
 */
(function () {
    'use strict';

    const dialog = document.getElementById('venta-importes-dialog');
    const campo = document.getElementById('venta-confirmacion-importes');
    if (!dialog || !campo) return;

    const estado = document.getElementById('venta-importes-estado');
    const filas = dialog.querySelector('[data-importes-filas]');
    const moneda = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS' });
    const conSigno = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', signDisplay: 'exceptZero' });

    /** Importe nuevo y, debajo, cuánto cambió respecto del guardado. */
    function celdaNueva(nuevo, diferencia) {
        const el = celda('td', moneda.format(nuevo), 'erp-tabla__num');
        el.append(celda('small', conSigno.format(diferencia)));
        return el;
    }

    function celda(etiqueta, texto, clase) {
        const el = document.createElement(etiqueta);
        el.textContent = texto;
        if (clase) el.className = clase;
        return el;
    }

    function pintar(comparacion) {
        filas.replaceChildren(...comparacion.cambios.map((cambio) => {
            const fila = document.createElement('tr');
            const concepto = celda('th', cambio.concepto);
            concepto.scope = 'row';
            concepto.append(celda('small', cambio.detalle));
            fila.append(
                concepto,
                celda('td', moneda.format(cambio.anterior), 'erp-tabla__num'),
                celdaNueva(cambio.nuevo, cambio.diferencia));
            return fila;
        }));
        // Una venta que todavía no se guardó no tiene un total anterior.
        const sinTotalAnterior = comparacion.totalAnterior === null || comparacion.totalAnterior === undefined;
        dialog.querySelector('[data-importes-total-anterior]').textContent =
            sinTotalAnterior ? '—' : moneda.format(comparacion.totalAnterior);
        const totalNuevo = dialog.querySelector('[data-importes-total-nuevo]');
        totalNuevo.textContent = moneda.format(comparacion.totalNuevo);
        if (!sinTotalAnterior) totalNuevo.append(celda('small', conSigno.format(comparacion.diferencia)));
    }

    /** Resuelve true solo si se eligió aceptar. Esc y "No guardar todavía" resuelven false. */
    function pedir(comparacion) {
        campo.value = '';
        pintar(comparacion);
        dialog.returnValue = '';
        dialog.showModal();
        return new Promise((resolve) => {
            dialog.addEventListener('close', () => {
                const acepto = dialog.returnValue === 'aceptar';
                dialog.returnValue = '';
                if (acepto) {
                    campo.value = comparacion.huella;
                    // venta-create.js lleva los precios aceptados al detalle: el total a la vista tiene que ser el que se va a cobrar.
                    document.dispatchEvent(new CustomEvent('venta:importes-aceptados', { detail: comparacion }));
                }
                resolve(acepto);
            }, { once: true });
        });
    }

    window.TheBury = window.TheBury || {};
    window.TheBury.confirmarImportes = pedir;

    // Guardado por envío de formulario: el servidor rechazó y volvió a mostrar la venta con la comparación.
    if (dialog.dataset.comparacion) {
        pedir(JSON.parse(dialog.dataset.comparacion)).then((acepto) => {
            if (!estado) return;
            estado.textContent = acepto
                ? 'Aceptaste los importes nuevos. Falta guardar: tocá de nuevo el botón.'
                : 'No se guardó nada: faltó aceptar los importes nuevos.';
            estado.classList.remove('hidden');
            estado.focus();
        });
    }
})();
