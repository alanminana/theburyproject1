/*
 * planillas-menu.js — «Importar / Exportar» de los listados (ViewComponent PlanillasMenu).
 *
 * Los enlaces que bajan una planilla llevan el filtro de la dirección del listado: data-planillas-filtro dice qué parámetros
 * entiende la planilla. Un listado que filtra sin recargar la página cambia la dirección y avisa (Catálogo › Productos:
 * inventario:resultados; Proveedores: listado:resultados): los enlaces toman el filtro nuevo, así lo que se baja es lo que se ve.
 * Lo propio de cada enlace (entidad, formato) se conserva. Abrir el menú y las ventanas lo resuelven shared-ui.js y el navegador.
 */
(function () {
    'use strict';

    if (window.__planillasMenu) { return; }
    window.__planillasMenu = true;

    function actualizar() {
        var direccion = new URLSearchParams(window.location.search);
        // Vacío: el listado no filtra (categorías y marcas); Razor escribe el atributo igual.
        document.querySelectorAll('a[data-planillas-filtro]:not([data-planillas-filtro=""])').forEach(function (enlace) {
            var permitidos = enlace.getAttribute('data-planillas-filtro').toLowerCase().split(' ');
            var destino = new URL(enlace.getAttribute('href'), window.location.href);
            var parametros = new URLSearchParams();
            destino.searchParams.forEach(function (valor, clave) {
                if (permitidos.indexOf(clave.toLowerCase()) < 0) { parametros.append(clave, valor); }
            });
            direccion.forEach(function (valor, clave) {
                if (permitidos.indexOf(clave.toLowerCase()) >= 0 && valor.trim() !== '') { parametros.set(clave, valor.trim()); }
            });
            var consulta = parametros.toString();
            enlace.setAttribute('href', destino.pathname + (consulta ? '?' + consulta : ''));
        });
    }

    document.addEventListener('inventario:resultados', actualizar);
    document.addEventListener('listado:resultados', actualizar);
})();
