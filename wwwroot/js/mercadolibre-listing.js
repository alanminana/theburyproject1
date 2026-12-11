// Detalle de publicación: subida de imágenes de reemplazo.
(function () {
    var form = document.querySelector('[data-ml-listing-img]');
    if (!form) return;
    var fileInput = form.querySelector('[data-ml-listing-file]');
    var urls = form.querySelector('[data-ml-listing-urls]');
    var status = form.querySelector('[data-ml-listing-status]');
    var urlSubir = form.getAttribute('data-url-subir');
    var token = form.querySelector('input[name="__RequestVerificationToken"]');
    function addUrl(u) { var a = urls.value.split(/\r?\n/).map(function (s) { return s.trim(); }).filter(Boolean); if (a.indexOf(u) === -1) a.push(u); urls.value = a.join('\n'); }
    async function subir(file) { var fd = new FormData(); fd.append('archivo', file); if (token) fd.append('__RequestVerificationToken', token.value); var resp = await fetch(urlSubir, { method: 'POST', body: fd, headers: { 'X-Requested-With': 'XMLHttpRequest' } }); return resp.json(); }
    fileInput.addEventListener('change', async function () {
        var files = Array.prototype.slice.call(fileInput.files || []); if (!files.length) return;
        fileInput.disabled = true; var aplicar = form.querySelector('button[type="submit"]'); if (aplicar) aplicar.disabled = true; var ok = 0, err = 0;
        for (var i = 0; i < files.length; i++) { status.textContent = 'Subiendo ' + (i + 1) + '/' + files.length + '...'; try { var r = await subir(files[i]); if (r && r.ok && r.url) { addUrl(r.url); ok++; } else { err++; } } catch (e) { err++; } }
        status.textContent = ok + ' subida(s)' + (err ? ', ' + err + ' con error' : '') + '.'; fileInput.value = ''; fileInput.disabled = false; if (aplicar) aplicar.disabled = false;
    });
})();
