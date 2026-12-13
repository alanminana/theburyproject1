/* Vista previa de un documento de cliente en DocumentoCliente/Details_tw, sobre el diálogo de documentos-preview.js (que
   maneja el cierre y muestra los PDF con window.docVistaPrevia). Acá se pide el archivo, se controla la respuesta y se
   muestran las imágenes. El tipo de cada archivo lo decide el servidor (DocumentoCliente/VistaPrevia). */
(function () {
    'use strict';

    var dlg = document.getElementById('doc-preview-modal');
    var boton = document.querySelector('[data-documento-vista-previa]');
    if (!dlg || !boton || typeof window.docVistaPrevia !== 'function') return;

    var url = boton.getAttribute('data-documento-vista-previa');
    var titulo = boton.getAttribute('data-documento-vista-previa-titulo');
    var imagen = dlg.querySelector('[data-documento-vista-imagen]');
    var estado = dlg.querySelector('[data-doc-modal-status]');
    var abrir = dlg.querySelector('[data-doc-modal-open]');

    // Al visor solo llega un PDF: otra respuesta (por ejemplo, la página a la que redirigió el servidor) no se muestra.
    function pedirPdf() {
        if (navigator.pdfViewerEnabled === false) {
            return Promise.reject(new Error('Este navegador no muestra PDF dentro de la página. Usá «Descargar» para verlo.'));
        }
        return fetch(url, { credentials: 'same-origin', headers: { 'X-Requested-With': 'XMLHttpRequest' } }).then(function (r) {
            if (r.status === 401 || r.status === 403) {
                throw new Error('No se pudo mostrar el documento: tu sesión venció o no tenés permiso. Actualizá la página.');
            }
            if (!r.ok) return r.text().then(function (m) { throw new Error(m); });
            return r.blob();
        }).then(function (blob) {
            if (blob.type !== 'application/pdf') throw new Error('No se pudo mostrar el documento. Usá «Descargar» para verlo.');
            return blob;
        });
    }

    function verImagen() {
        dlg.querySelector('[data-doc-modal-title]').textContent = titulo;
        mostrarEstado('Cargando…');
        imagen.src = url;
        dlg.showModal();
    }

    function mostrarEstado(texto, esError) {
        imagen.hidden = true;
        abrir.hidden = true;
        estado.hidden = false;
        estado.textContent = texto;
        estado.classList.toggle('doc-error', !!esError);
    }

    if (imagen) {
        imagen.addEventListener('load', function () {
            estado.hidden = true;
            imagen.hidden = false;
            abrir.href = url;
            abrir.hidden = false;
        });
        imagen.addEventListener('error', function () {
            mostrarEstado('No se pudo mostrar la imagen: el archivo no está disponible o no es una imagen válida. Usá «Descargar» o actualizá la página.', true);
        });
        dlg.addEventListener('close', function () { imagen.removeAttribute('src'); });
    }

    boton.addEventListener('click', function () {
        if (imagen) verImagen();
        else window.docVistaPrevia(titulo, pedirPdf());
    });
})();
