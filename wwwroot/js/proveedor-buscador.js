// Buscador de proveedor (S-04): en lugar de un desplegable con todos, se escribe parte del nombre, el CUIT (con o sin
// guiones) o el contacto y se elige de la lista. Lo dibuja Shared/_BuscadorProveedor.cshtml:
//   <input data-proveedor-buscador data-proveedor-destino="#ProveedorId" [data-proveedor-solo-activos="true"]
//          [data-proveedor-producto="12"] autocomplete="off">
//   <input type="hidden" id="ProveedorId" name="ProveedorId">
// data-proveedor-destino es el campo oculto que se envía con el id; data-proveedor-producto (opcional, lo puede cambiar el
// formulario) pone primero a los que tienen ese producto asociado; data-proveedor-solo-activos (presente y distinto de
// "false": el parcial lo escribe siempre, con "true" o "false") deja afuera a los inactivos, que si no salen marcados.
// Al elegir, el texto queda con el nombre y el oculto con el id, y se lanza change en los dos. Al escribir de nuevo, el
// oculto se vacía (con change): lo escrito ya no es el proveedor elegido. Un texto sin proveedor elegido es un error del
// campo (setCustomValidity), que el resumen de errores (erp-errores.js) y el navegador muestran al enviar; el servidor
// sigue validando el id. La lista, el teclado y la espera son los de erp-sugerencias.js (se carga antes).
(function () {
    'use strict';

    var RUTA = '/api/proveedores/buscar';
    var CANTIDAD = 10;
    var SIN_ELEGIR = 'Elegí el proveedor de la lista: escribí parte del nombre, el CUIT o el contacto.';

    function destinoDe(input) {
        var selector = input.getAttribute('data-proveedor-destino');
        if (!selector) return null;
        try {
            return (input.form && input.form.querySelector(selector)) || document.querySelector(selector);
        } catch (e) {
            return null;
        }
    }

    // Texto escrito sin un proveedor elegido: el campo no es válido (vacío lo decide required, si lo tiene).
    function revisar(input) {
        var destino = destinoDe(input);
        var falta = input.value.trim() !== '' && !(destino && destino.value);
        input.setCustomValidity(falta ? SIN_ELEGIR : '');
    }

    if (!window.TheBury || !TheBury.sugerencias) return;

    TheBury.sugerencias.registrar({
        selector: 'input[data-proveedor-buscador]',
        etiqueta: 'proveedor',
        vacio: 'No hay proveedores con ese nombre, CUIT o contacto.',
        url: function (texto, input) {
            var producto = input.getAttribute('data-proveedor-producto');
            var soloActivos = input.getAttribute('data-proveedor-solo-activos');
            return RUTA + '?q=' + encodeURIComponent(texto) + '&take=' + CANTIDAD
                + (soloActivos !== null && soloActivos !== 'false' ? '&soloActivos=true' : '')
                + (producto && /^\d+$/.test(producto) ? '&productoId=' + producto : '');
        },
        nombre: function (d) { return d.nombre; },
        dato: function (d) {
            return [
                d.cuit ? 'CUIT ' + d.cuit : '',
                d.contacto || '',
                d.tieneProducto ? 'Tiene este producto' : '',
                d.activo === false ? 'Inactivo' : ''
            ].filter(Boolean).join(' · ');
        },
        alEscribir: function (input) {
            var destino = destinoDe(input);
            if (destino && destino.value) {
                destino.value = '';
                destino.dispatchEvent(new Event('change', { bubbles: true }));
            }
            revisar(input);
        },
        elegir: function (input, dato) {
            var destino = destinoDe(input);
            input.value = dato.nombre;
            if (destino) {
                destino.value = String(dato.id);
                destino.dispatchEvent(new Event('change', { bubbles: true }));
            }
            revisar(input);
            input.dispatchEvent(new Event('change', { bubbles: true }));
            return 'Elegido: ' + dato.nombre + (dato.activo === false ? ', inactivo' : '') + '.';
        }
    });

    // Antes de enviar (erp-errores.js lanza erp:validar) y al cargar la página con un valor ya elegido o escrito.
    document.addEventListener('erp:validar', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        form.querySelectorAll('input[data-proveedor-buscador]').forEach(revisar);
    });
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (form instanceof HTMLFormElement) form.querySelectorAll('input[data-proveedor-buscador]').forEach(revisar);
    }, true);
})();
