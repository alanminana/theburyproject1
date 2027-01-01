/* erp-errores.js — resumen de errores en el navegador (H-09; compartido desde P-47, antes cuenta-por-pagar-errores.js): al enviar
   un formulario [data-erp-errores] con datos que el navegador ya sabe incompletos o fuera de rango (required, min, max, step),
   muestra TODOS juntos arriba del formulario, con un enlace a cada campo, en lugar de detenerse en el primero. Usa solo las
   restricciones que ya tiene cada campo y los avisos que pongan los scripts del formulario en el evento erp:validar:
   NO decide nada; el servidor vuelve a validar todo. Sin JavaScript el formulario se envía igual y los errores los muestra el servidor con
   el mismo resumen (Views/Shared/_ErroresFormulario). Lo usan Cuentas por pagar y Tesorería.
   El resumen recibe el foco y por eso no es una región role="alert": el lector de pantalla lo leería dos veces
   (Modern Web Guidance, accessible-error-announcement). */
(function () {
    'use strict';

    function texto(el) { return (el && el.textContent || '').replace(/\s+/g, ' ').trim(); }

    // El nombre que la persona ve: su etiqueta, la leyenda del grupo o el nombre accesible del campo.
    function nombreDe(campo) {
        if (campo.type === 'radio') {
            var grupo = campo.closest('fieldset');
            var leyenda = grupo && grupo.querySelector('legend');
            if (leyenda) return texto(leyenda);
        }
        if (campo.labels && campo.labels.length) return texto(campo.labels[0]);
        return campo.getAttribute('aria-label') || campo.name;
    }

    function pesos(valor) {
        var n = parseFloat(valor);
        return isFinite(n) && window.TheBury && TheBury.formatCurrency ? TheBury.formatCurrency(n) : valor;
    }

    // Los importes son los campos numéricos con centavos (step 0,01); los demás números (orden, cantidades) van tal cual.
    function limite(campo, valor) {
        return campo.type === 'number' && campo.step === '0.01' ? pesos(valor) : valor;
    }

    function motivo(campo) {
        var v = campo.validity;
        if (v.valueMissing) return campo.tagName === 'SELECT' || campo.type === 'radio' ? 'elegí una opción.' : 'completalo.';
        if (v.badInput) return 'escribí un número.';
        if (v.rangeOverflow) return 'no puede superar ' + limite(campo, campo.max) + '.';
        if (v.rangeUnderflow) return 'tiene que ser de al menos ' + limite(campo, campo.min) + '.';
        if (v.stepMismatch) return 'usá hasta dos decimales.';
        if (v.tooLong) return 'es demasiado largo.';
        return 'revisalo.';
    }

    function iniciar(form) {
        form.noValidate = true; // los avisos los muestra este script, todos juntos
        var resumen = null;

        function quitarResumen() {
            if (resumen) { resumen.remove(); resumen = null; }
        }

        function marcar(campo, invalido) {
            if (invalido) campo.setAttribute('aria-invalid', 'true');
            else campo.removeAttribute('aria-invalid');
        }

        function mostrar(invalidos) {
            quitarResumen();
            resumen = document.createElement('div');
            resumen.className = 'alert-erp alert-erp-error items-start mb-4';
            resumen.setAttribute('tabindex', '-1');
            resumen.setAttribute('data-erp-resumen-errores', '');
            var icono = document.createElement('span');
            icono.className = 'material-symbols-outlined';
            icono.setAttribute('aria-hidden', 'true');
            icono.textContent = 'error';
            var cuerpo = document.createElement('div');
            var titulo = document.createElement('p');
            titulo.className = 'font-semibold';
            titulo.textContent = invalidos.length === 1 ? 'Hay un dato para revisar:' : 'Hay ' + invalidos.length + ' datos para revisar:';
            var lista = document.createElement('ul');
            lista.className = 'mt-1 list-disc space-y-1 pl-5';
            invalidos.forEach(function (campo) {
                var item = document.createElement('li');
                var enlace = document.createElement('a');
                enlace.className = 'erp-enlace';
                enlace.href = '#' + campo.id;
                // Un aviso propio del formulario (erp:validar) ya dice qué falta; los del navegador llevan el nombre del campo.
                enlace.textContent = campo.validity.customError ? campo.validationMessage : nombreDe(campo) + ': ' + motivo(campo);
                enlace.addEventListener('click', function (e) {
                    e.preventDefault();
                    var plegado = campo.closest('details:not([open])');
                    if (plegado) plegado.open = true;
                    campo.focus();
                });
                item.appendChild(enlace);
                lista.appendChild(item);
            });
            cuerpo.appendChild(titulo);
            cuerpo.appendChild(lista);
            resumen.appendChild(icono);
            resumen.appendChild(cuerpo);
            form.prepend(resumen);
            resumen.focus();
        }

        form.addEventListener('submit', function (e) {
            form.dispatchEvent(new CustomEvent('erp:validar'));
            var vistos = {};
            var invalidos = Array.prototype.filter.call(form.elements, function (campo) {
                if (!campo.willValidate || campo.type === 'hidden') return false;
                var invalido = !campo.checkValidity();
                marcar(campo, invalido);
                if (!invalido || !campo.id) return false;
                // Un grupo de opciones cuenta una sola vez.
                if (campo.type === 'radio') {
                    if (vistos[campo.name]) return false;
                    vistos[campo.name] = true;
                }
                return true;
            });
            if (!invalidos.length) { quitarResumen(); return; }
            e.preventDefault();
            mostrar(invalidos);
        });

        // Al corregir un campo deja de marcarse como inválido; el resumen se rehace en el próximo envío.
        function revisar(e) {
            var campo = e.target;
            if (!campo || !campo.hasAttribute || !campo.hasAttribute('aria-invalid')) return;
            if (campo.checkValidity()) marcar(campo, false);
        }
        form.addEventListener('input', revisar);
        form.addEventListener('change', revisar);
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('form[data-erp-errores]'), iniciar);
    });
})();
