/*
 * planilla-archivo.js — el campo de archivo de los pasos de una planilla (_PlanillaPasos.cshtml) dice su error junto al campo.
 *
 * Al subir sin elegir el archivo, el navegador frena el envío (el campo es required) y en lugar de su globo muestra
 * «Elegí el archivo de la planilla.» en el párrafo de error del campo (data-planilla-archivo-error = su id), lo marca con
 * aria-invalid, lo suma a aria-describedby y lleva el foco al campo para que el lector de pantalla lo lea. Al elegir un
 * archivo, el error se borra. El servidor vuelve a controlar que haya archivo (sin JavaScript, llega en el mismo párrafo).
 */
(function () {
    'use strict';

    if (window.__planillaArchivo) { return; }
    window.__planillaArchivo = true;

    var SEL = 'input[type="file"][data-planilla-archivo-error]';

    function vincular(campo, error, mostrar) {
        var ids = (campo.getAttribute('aria-describedby') || '').split(/\s+/)
            .filter(function (id) { return id && id !== error.id; });
        if (mostrar) { ids.push(error.id); }
        if (ids.length) { campo.setAttribute('aria-describedby', ids.join(' ')); }
        else { campo.removeAttribute('aria-describedby'); }
    }

    function marcar(campo, mensaje) {
        var error = document.getElementById(campo.getAttribute('data-planilla-archivo-error'));
        if (!error) { return; }
        error.textContent = mensaje;
        campo.setAttribute('aria-invalid', mensaje ? 'true' : 'false');
        vincular(campo, error, !!mensaje);
    }

    // "invalid" no burbujea: se captura en el documento. Cancelarlo saca el globo del navegador; el envío sigue frenado.
    document.addEventListener('invalid', function (e) {
        var campo = e.target;
        if (!(campo instanceof HTMLInputElement) || !campo.matches(SEL)) { return; }
        e.preventDefault();
        marcar(campo, campo.getAttribute('data-planilla-archivo-mensaje') || campo.validationMessage);
        campo.focus();
    }, true);

    document.addEventListener('change', function (e) {
        var campo = e.target;
        if (!(campo instanceof HTMLInputElement) || !campo.matches(SEL)) { return; }
        if (campo.files && campo.files.length > 0) { marcar(campo, ''); }
    });
})();
