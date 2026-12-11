// Selector de producto ERP (datalist) para vincular publicaciones y crear borradores.
// Datos: <script type="application/json" data-ml-productos>. Formulario: [data-ml-producto-form].
(function () {
    'use strict';
    var datos = document.querySelector('script[data-ml-productos]');
    if (!datos) return;
    var productos = JSON.parse(datos.textContent || '[]');
    var datalist = document.getElementById('ml-productos-datalist');
    var porTexto = new Map();
    productos.forEach(function (p) {
        var texto = p.codigo + ' - ' + p.nombre;
        porTexto.set(texto, p.id);
        if (!datalist) return;
        var option = document.createElement('option');
        option.value = texto;
        datalist.appendChild(option);
    });
    document.querySelectorAll('[data-ml-producto-form]').forEach(function (form) {
        var picker = form.querySelector('.ml-producto-picker');
        var hidden = form.querySelector('.ml-producto-id');
        var submit = form.querySelector('button[type="submit"]');
        var aviso = form.querySelector('[data-ml-producto-aviso]');
        if (!picker || !hidden || !submit) return;
        function sync() {
            var id = porTexto.get(picker.value);
            hidden.value = id || '';
            submit.disabled = !id;
            if (aviso) aviso.hidden = !!id || picker.value === '';
        }
        picker.addEventListener('input', sync);
        form.addEventListener('submit', function (e) { if (!hidden.value) e.preventDefault(); });
        // El navegador puede restaurar el texto sin disparar input (volver atrás).
        window.addEventListener('pageshow', sync);
        sync();
    });
})();
