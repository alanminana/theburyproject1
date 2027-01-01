// Buscador de localidad con la lista oficial (Georef, guardada en la base del ERP): sugiere mientras se escribe y, al
// elegir, completa la provincia. Es una sugerencia: se puede dejar escrita otra localidad.
//   <input data-localidad data-localidad-provincia="#Provincia" autocomplete="off">
// data-localidad-provincia (opcional) es el campo de provincia, buscado primero en el mismo formulario: con un valor, las
// sugerencias son de esa provincia, y al elegir una localidad de otra, se cambia.
// La lista, el teclado y la espera son los de erp-sugerencias.js (se carga antes). Al elegir se lanza change (no input) en
// los dos campos. El servidor sigue validando lo que se guarda.
(function () {
    'use strict';

    var RUTA = '/api/localidades/buscar';
    var CANTIDAD = 10;

    function provinciaDe(input) {
        var selector = input.getAttribute('data-localidad-provincia');
        if (!selector) return null;
        try {
            var ambito = input.form || input.closest('dialog, [role="dialog"]');
            return (ambito && ambito.querySelector(selector)) || document.querySelector(selector);
        } catch (e) {
            return null;
        }
    }

    if (!window.TheBury || !TheBury.sugerencias) return;

    TheBury.sugerencias.registrar({
        selector: 'input[data-localidad]',
        etiqueta: 'localidad',
        vacio: 'No está en la lista oficial. Podés dejarla así.',
        avisoVacio: 'No está en la lista oficial.',
        url: function (texto, input) {
            var provincia = provinciaDe(input);
            return RUTA + '?q=' + encodeURIComponent(texto) + '&take=' + CANTIDAD
                + (provincia && provincia.value ? '&provincia=' + encodeURIComponent(provincia.value) : '');
        },
        // Sin la lista descargada el campo es texto libre: no se dice «no está en la lista».
        leer: function (datos, encabezados) {
            var sinLista = encabezados.get('X-Lista-Oficial') === 'sin-descargar';
            return { opciones: datos, cerrar: sinLista && datos.length === 0 };
        },
        nombre: function (d) { return d.nombre; },
        dato: function (d) {
            return [d.departamento, d.provincia].filter(function (x) { return typeof x === 'string' && x; }).join(' · ');
        },
        elegir: function (input, dato) {
            input.value = dato.nombre;
            input.dispatchEvent(new Event('change', { bubbles: true }));

            var provincia = provinciaDe(input);
            if (provincia && dato.provincia && provincia.value !== dato.provincia) {
                if (provincia instanceof HTMLSelectElement && TheBury.asegurarOpcion) {
                    TheBury.asegurarOpcion(provincia, dato.provincia);
                }
                provincia.value = dato.provincia;
                provincia.dispatchEvent(new Event('change', { bubbles: true }));
            }
            return 'Elegida: ' + dato.nombre + (dato.provincia ? ', ' + dato.provincia : '') + '.';
        }
    });
})();
