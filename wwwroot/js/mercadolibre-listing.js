// Detalle de publicación: subida de imágenes de reemplazo.
(function () {
    var form = document.querySelector('[data-ml-listing-img]');
    if (!form) return;
    var fileInput = form.querySelector('[data-ml-listing-file]');
    var urls = form.querySelector('[data-ml-listing-urls]');
    var status = form.querySelector('[data-ml-listing-status]');
    var urlSubir = form.getAttribute('data-url-subir');
    var token = form.querySelector('input[name="__RequestVerificationToken"]');
    // Tope que publica el servidor (MercadoLibreController.TamanoMaximoImagenMlBytes): una imagen de más no se envía.
    var maxBytes = Number(form.getAttribute('data-max-bytes')) || 0;
    // Mismo texto que el servidor: MB redondeados hacia arriba a un decimal («7,2 MB»).
    function mb(bytes) { return (Math.ceil(bytes * 10 / 1048576) / 10).toLocaleString('es-AR'); }
    function addUrl(u) { var a = urls.value.split(/\r?\n/).map(function (s) { return s.trim(); }).filter(Boolean); if (a.indexOf(u) === -1) a.push(u); urls.value = a.join('\n'); }
    async function subir(file) { var fd = new FormData(); fd.append('archivo', file); if (token) fd.append('__RequestVerificationToken', token.value); var resp = await fetch(urlSubir, { method: 'POST', body: fd, headers: { 'X-Requested-With': 'XMLHttpRequest' } }); return resp.json(); }
    fileInput.addEventListener('change', async function () {
        var files = Array.prototype.slice.call(fileInput.files || []); if (!files.length) return;
        fileInput.disabled = true; var aplicar = form.querySelector('button[type="submit"]'); if (aplicar) aplicar.disabled = true; var ok = 0, errores = [];
        for (var i = 0; i < files.length; i++) {
            var nombre = files[i].name || 'archivo';
            status.textContent = 'Subiendo ' + (i + 1) + '/' + files.length + '...';
            if (maxBytes && files[i].size > maxBytes) { errores.push(nombre + ': pesa ' + mb(files[i].size) + ' MB; el máximo es ' + mb(maxBytes) + ' MB.'); continue; }
            try { var r = await subir(files[i]); if (r && r.ok && r.url) { addUrl(r.url); ok++; } else { errores.push(nombre + ': ' + ((r && r.error) || 'error')); } } catch (e) { errores.push(nombre + ': no se pudo subir'); }
        }
        // El motivo de cada error queda a la vista (antes solo se contaban): el aviso dice qué archivo y por qué.
        status.textContent = ok + ' subida(s)' + (errores.length ? ', ' + errores.length + ' con error. ' + errores.join(' · ') : '.'); fileInput.value = ''; fileInput.disabled = false; if (aplicar) aplicar.disabled = false;
    });
})();
