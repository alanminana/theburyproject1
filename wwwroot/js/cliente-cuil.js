/* cliente-cuil.js - CUIL/CUIT del cliente según el tipo de documento (data-ident-cuil de la opción elegida,
   ver Views/Shared/_TipoDocumentoOpciones.cshtml):
   - "partes" (DNI, LE, LC): XX-número-X. El número central no se edita (se refleja desde el número de
     documento, con ceros adelante hasta 8) y el prefijo (2) y el verificador (1) son los únicos campos
     editables. Vacíos se guardan como 0 en el backend.
   - "numero" (CUIT, CUIL, CDI): es el mismo número de documento; solo se muestra un aviso.
   - "libre" (CI, Pasaporte, Documento extranjero): campo de 11 dígitos, opcional.
   Este script solo previsualiza/sincroniza; la autoridad del valor guardado es el servidor. */
(function () {
    'use strict';

    function onlyDigits(value, maxLength) {
        var digits = String(value || '').replace(/\D/g, '');
        return maxLength ? digits.slice(0, maxLength) : digits;
    }

    // Sin catálogo en la opción (o sin selector) vale como DNI, igual que en el servidor.
    function tipoActual(tipoInput) {
        var opcion = tipoInput && tipoInput.options ? tipoInput.options[tipoInput.selectedIndex] : null;
        var datos = opcion ? opcion.dataset : {};
        return {
            modo: datos.identCuil || (opcion && opcion.value && opcion.value.toUpperCase() !== 'DNI' ? 'libre' : 'partes'),
            minimo: parseInt(datos.identMin, 10) || 7,
            abrev: datos.identAbrev || 'DNI'
        };
    }

    function initForm(form) {
        if (!form || form.dataset.clienteCuilAutocomplete === 'true') return;

        var group = form.querySelector('[data-cuil-group]');
        var prefijoInput = form.querySelector('#CuilPrefijo');
        var verifInput = form.querySelector('#CuilVerificador');
        var dniMirror = form.querySelector('[data-cuil-dni]');
        var dniInput = form.querySelector('#NumeroDocumento');
        var tipoInput = form.querySelector('#TipoDocumento');
        var hint = form.querySelector('[data-cuil-hint]');
        var libreInput = form.querySelector('#CuilCuitLibre');
        var modos = form.querySelectorAll('[data-cuil-modo]');

        if (!group || !prefijoInput || !verifInput || !dniInput) return;

        form.dataset.clienteCuilAutocomplete = 'true';

        function restrict(input, maxLength) {
            var clean = onlyDigits(input.value, maxLength);
            if (input.value !== clean) input.value = clean;
        }

        function syncDni() {
            var tipo = tipoActual(tipoInput);
            modos.forEach(function (bloque) { bloque.hidden = bloque.getAttribute('data-cuil-modo') !== tipo.modo; });

            var dniDigits = onlyDigits(dniInput.value, 8);
            // Número de menos de 8 dígitos: en el CUIL va con ceros adelante.
            var completo = tipo.modo === 'partes' && dniDigits.length >= tipo.minimo;
            if (dniMirror) {
                dniMirror.value = completo ? ('00000000' + dniDigits).slice(-8) : dniDigits;
                dniMirror.placeholder = tipo.abrev;
            }

            var faltaDni = tipo.modo === 'partes' && !completo;
            if (hint) hint.hidden = !faltaDni;
            group.classList.toggle('cuil-group--sin-dni', faltaDni);
        }

        prefijoInput.addEventListener('input', function () { restrict(prefijoInput, 2); });
        verifInput.addEventListener('input', function () { restrict(verifInput, 1); });
        if (libreInput) libreInput.addEventListener('input', function () { restrict(libreInput, 11); });
        dniInput.addEventListener('input', syncDni);
        dniInput.addEventListener('change', syncDni);
        if (tipoInput) tipoInput.addEventListener('change', syncDni);

        // Defensa al enviar; el backend igual completa con 0 lo que falte.
        form.addEventListener('submit', function () {
            restrict(prefijoInput, 2);
            restrict(verifInput, 1);
            if (libreInput) restrict(libreInput, 11);
        });

        syncDni();
    }

    function init(root) {
        var scope = root || document;
        var forms = [];

        if (scope.matches && scope.matches('form')) {
            forms.push(scope);
        }

        if (scope.querySelectorAll) {
            scope.querySelectorAll('form').forEach(function (form) {
                forms.push(form);
            });
        }

        forms.forEach(initForm);
    }

    window.ClienteCuilAutocomplete = { init: init };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () {
            init(document);
        });
    } else {
        init(document);
    }
})();
