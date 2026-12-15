// Borrador de publicación: modo simulación/real, campos con error e imágenes.
(function () {
    var flow = document.getElementById('ml-publish-flow');
    if (!flow) return;
    var real = flow.querySelector('[data-ml-real]');
    var btn = document.getElementById('ml-publish-btn');
    var btnText = flow.querySelector('[data-ml-btn-text]');
    var btnIcon = flow.querySelector('[data-ml-btn-icon]');
    var status = flow.querySelector('[data-ml-status]');
    var hint = flow.querySelector('[data-ml-hint]');
    var block = document.querySelector('[data-ml-block]');
    var form = document.getElementById('ml-publish-form');
    var permitir = flow.getAttribute('data-permitir') === '1';
    var cuenta = flow.getAttribute('data-cuenta') === '1';
    var validado = flow.getAttribute('data-validado') === '1';
    function setBlock(msg) { if (!block) return; if (msg) { block.textContent = msg; block.hidden = false; } else { block.textContent = ''; block.hidden = true; } }
    function apply() {
        var quiereReal = real && real.checked;
        // El texto de la confirmación (data-confirm, csp-actions.js) sigue al check de publicación real.
        if (form) form.setAttribute('data-confirm', quiereReal ? '¿Publicar este borrador REALMENTE en Mercado Libre?' : '¿Simular este borrador localmente? No llama a Mercado Libre.');
        if (!btn || !validado) return;
        if (!quiereReal) {
            if (btnText) btnText.textContent = 'Simular publicación';
            if (btnIcon) btnIcon.textContent = 'science';
            if (status) status.textContent = 'Listo para simular. No se enviará nada a Mercado Libre.';
            btn.disabled = false; setBlock(''); return;
        }
        if (!permitir) { if (btnText) btnText.textContent = 'Publicar en Mercado Libre'; if (btnIcon) btnIcon.textContent = 'public'; btn.disabled = true; if (status) status.textContent = 'Publicación real bloqueada.'; setBlock('La publicación real está deshabilitada en Configuración.'); return; }
        if (!cuenta) { if (btnText) btnText.textContent = 'Publicar en Mercado Libre'; if (btnIcon) btnIcon.textContent = 'public'; btn.disabled = true; if (status) status.textContent = 'Falta cuenta conectada.'; setBlock('Conectá una cuenta de Mercado Libre para publicar de verdad.'); return; }
        if (btnText) btnText.textContent = 'Publicar en Mercado Libre'; if (btnIcon) btnIcon.textContent = 'publish'; btn.disabled = false; if (status) status.textContent = 'Publicación real: se enviará a Mercado Libre tras confirmar.'; setBlock('');
    }
    if (real) real.addEventListener('change', apply);
    apply();
    // El navegador puede restaurar el check sin disparar change (volver atrás, recarga).
    window.addEventListener('pageshow', apply);
})();
(function () {
    var summary = document.querySelector('[data-ml-campos-error]');
    if (!summary) return;
    (summary.getAttribute('data-ml-campos-error') || '').split(',').map(function (t) { return t.trim(); }).filter(Boolean).forEach(function (token) {
        var field = document.querySelector('[data-ml-field="' + token + '"]'); if (field) field.classList.add('ml-field-error');
    });
})();
(function () {
    var input = document.querySelector('[data-ml-img-input]');
    if (!input) return;
    var contenedor = document.getElementById('ml-imagenes');
    var preview = document.querySelector('[data-ml-img-preview]');
    var note = document.querySelector('[data-ml-img-note]');
    var noteText = document.querySelector('[data-ml-img-note-text]');
    var listingType = document.querySelector('[data-ml-listing-type]');
    var fileInput = document.querySelector('[data-ml-img-file]');
    var status = document.querySelector('[data-ml-img-status]');
    var urlSubir = contenedor ? contenedor.getAttribute('data-url-subir') : null;
    var borradorId = contenedor ? contenedor.getAttribute('data-borrador-id') : null;
    // Tope que publica el servidor (MercadoLibreController.TamanoMaximoImagenMlBytes): una imagen de más no se envía.
    var maxBytes = contenedor ? Number(contenedor.getAttribute('data-max-bytes')) || 0 : 0;
    // Mismo texto que el servidor: MB redondeados hacia arriba a un decimal («7,2 MB»).
    function mb(bytes) { return (Math.ceil(bytes * 10 / 1048576) / 10).toLocaleString('es-AR'); }
    var tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
    var pendiente;
    function parseUrls() { return (input.value || '').split(/\r?\n/).map(function (s) { return s.trim(); }).filter(Boolean); }
    function setUrls(urls) { input.value = urls.join('\n'); render(); }
    function addUrl(u) { var urls = parseUrls(); if (urls.indexOf(u) === -1) { urls.push(u); setUrls(urls); } }
    function removeUrl(u) { setUrls(parseUrls().filter(function (x) { return x !== u; })); }
    function esValida(u) { return /^https?:\/\//i.test(u); }
    function miniatura(u) {
        var wrap = document.createElement('div'); wrap.className = 'ml-img-thumb'; wrap.title = u;
        var img = document.createElement('img'); img.src = u; img.alt = 'Imagen'; img.loading = 'lazy';
        var btn = document.createElement('button'); btn.type = 'button'; btn.className = 'ml-img-remove'; btn.setAttribute('aria-label', 'Quitar imagen'); btn.textContent = '×';
        btn.addEventListener('click', function () { removeUrl(u); });
        wrap.appendChild(img); wrap.appendChild(btn);
        return wrap;
    }
    function render() {
        clearTimeout(pendiente);
        var urls = parseUrls();
        if (preview) {
            // Una <img> nueva es un pedido nuevo: se conservan las miniaturas de las URL que siguen y solo se crean las que faltan.
            var previas = Array.from(preview.children);
            var siguen = urls.filter(esValida).map(function (u) {
                var k = previas.findIndex(function (m) { return m.title === u; });
                return k === -1 ? miniatura(u) : previas.splice(k, 1)[0];
            });
            previas.forEach(function (m) { m.remove(); });
            siguen.forEach(function (m, i) { if (preview.children[i] !== m) preview.insertBefore(m, preview.children[i] || null); });
            preview.hidden = preview.children.length === 0;
        }
        var invalidas = urls.filter(function (u) { return !esValida(u); });
        var esFree = listingType && (listingType.value || '').toLowerCase() === 'free';
        var msg = '';
        if (invalidas.length > 0) { msg = invalidas.length + ' URL inválida(s): usá http o https completas.'; }
        else if (esFree && urls.length === 0) { msg = 'Mercado Libre exige imágenes para publicación gratuita [free].'; }
        if (note && noteText) { if (msg) { noteText.textContent = msg; note.hidden = false; } else { noteText.textContent = ''; note.hidden = true; } }
    }
    async function subir(file) {
        var fd = new FormData(); fd.append('id', borradorId || ''); fd.append('archivo', file);
        if (tokenEl) fd.append('__RequestVerificationToken', tokenEl.value);
        var resp = await fetch(urlSubir, { method: 'POST', body: fd, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!resp.ok) throw new Error('HTTP ' + resp.status);
        return await resp.json();
    }
    async function onFiles(files) {
        if (!urlSubir || !files || !files.length) return;
        var total = files.length, ok = 0, errores = [];
        if (fileInput) fileInput.disabled = true;
        var guardar = input.form ? input.form.querySelector('button[type="submit"]') : null;
        if (guardar) guardar.disabled = true;
        for (var i = 0; i < files.length; i++) {
            if (status) status.textContent = 'Subiendo ' + (i + 1) + ' de ' + total + '…';
            if (maxBytes && files[i].size > maxBytes) { errores.push((files[i].name || 'archivo') + ': pesa ' + mb(files[i].size) + ' MB; el máximo es ' + mb(maxBytes) + ' MB.'); continue; }
            try { var r = await subir(files[i]); if (r && r.ok && r.url) { addUrl(r.url); ok++; } else { errores.push((files[i].name || 'archivo') + ': ' + ((r && r.error) || 'error')); } }
            catch (e) { errores.push((files[i].name || 'archivo') + ': no se pudo subir'); }
        }
        if (fileInput) { fileInput.disabled = false; fileInput.value = ''; }
        if (guardar) guardar.disabled = false;
        if (errores.length) { if (status) status.textContent = ok + ' subida(s), ' + errores.length + ' con error.'; if (note && noteText) { noteText.textContent = errores.join(' · '); note.hidden = false; } }
        else if (status) { status.textContent = ok + ' imagen(es) agregada(s).'; }
    }
    if (fileInput) fileInput.addEventListener('change', function () { onFiles(this.files); });
    // Se espera una pausa: cada tecla de una URL a medio escribir sería un pedido a una dirección distinta. Al salir del campo, en el acto.
    input.addEventListener('input', function () { clearTimeout(pendiente); pendiente = setTimeout(render, 400); });
    input.addEventListener('change', render);
    if (listingType) listingType.addEventListener('change', render);
    render();
})();
