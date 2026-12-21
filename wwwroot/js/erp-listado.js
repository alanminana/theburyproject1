/**
 * erp-listado.js — búsqueda de un listado: filtra mientras se escribe, sin recargar ni perder el foco.
 * <form method="get" data-listado="id de la región"> con un <input type="search">. La región trae filtros rápidos, tabla y páginas; se
 * pide la misma dirección con parcial=true, que responde solo esa región, y se reemplaza. Después avisa con «listado:resultados». Sin JavaScript el formulario funciona igual con «Buscar».
 */
(() => {
    'use strict';

    const form = document.querySelector('form[data-listado]');
    const buscar = form?.querySelector('input[type="search"]');
    if (!buscar) return;

    const region = form.dataset.listado;
    let espera;
    let pedido;

    async function actualizar() {
        pedido?.abort();
        pedido = new AbortController();
        const datos = [...new FormData(form)].filter(([, valor]) => valor !== '');
        const consulta = new URLSearchParams(datos);
        const actual = document.getElementById(region);
        actual.setAttribute('aria-busy', 'true');
        try {
            const respuesta = await fetch(`${form.action}?${consulta}&parcial=true`, { signal: pedido.signal });
            const pagina = new DOMParser().parseFromString(await respuesta.text(), 'text/html');
            const nueva = pagina.getElementById(region);
            // Sesión vencida o error: que lo muestre la navegación normal.
            if (!respuesta.ok || !nueva) { form.requestSubmit(); return; }
            actual.replaceWith(document.adoptNode(nueva));
            window.TheBury?.iniciarTarjetas?.(nueva);
            history.replaceState(null, '', `${form.action}?${consulta}`);
            document.dispatchEvent(new CustomEvent('listado:resultados'));
        } catch (error) {
            if (error.name !== 'AbortError') form.requestSubmit();
        }
    }

    buscar.addEventListener('input', () => {
        clearTimeout(espera);
        espera = setTimeout(actualizar, 450);
    });
    form.addEventListener('submit', () => {
        clearTimeout(espera);
        pedido?.abort();
    });
})();
