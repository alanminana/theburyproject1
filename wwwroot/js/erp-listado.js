/**
 * erp-listado.js — búsqueda de un listado: filtra mientras se escribe, sin recargar ni perder el foco.
 * <form method="get" data-listado="id de la región"> con un <input type="search">. La región trae filtros rápidos, tabla y páginas; se
 * pide la misma dirección con parcial=true, que responde solo esa región, y se reemplaza. Después avisa con «listado:resultados». Sin JavaScript el formulario funciona igual con «Buscar».
 * El conteo de la región (su role="status") lo anuncia una región de estado que queda fuera de lo que se reemplaza: una región
 * viva que llega nueva, ya con su texto, no siempre se lee.
 */
(() => {
    'use strict';

    const form = document.querySelector('form[data-listado]');
    const buscar = form?.querySelector('input[type="search"]');
    if (!buscar) return;

    const region = form.dataset.listado;
    let espera;
    let pedido;

    const anuncio = document.createElement('p');
    anuncio.className = 'sr-only';
    anuncio.setAttribute('role', 'status');
    anuncio.dataset.listadoAnuncio = '';
    form.append(anuncio);

    // El conteo queda a la vista en la región; quien lo anuncia es la región de estado del formulario.
    function conteo(zona) {
        const estados = zona ? [...zona.querySelectorAll('[role="status"]')] : [];
        estados.forEach((el) => { el.removeAttribute('role'); el.dataset.listadoConteo = ''; });
        const primero = zona?.querySelector('[data-listado-conteo]');
        if (!primero) return '';
        const copia = primero.cloneNode(true);
        copia.querySelectorAll('a, button').forEach((el) => el.remove());
        return copia.textContent.replace(/\s+/g, ' ').trim();
    }

    conteo(document.getElementById(region));

    function anunciar(texto) {
        // Vaciar antes: el mismo texto dos veces seguidas también se lee.
        anuncio.textContent = '';
        if (texto) requestAnimationFrame(() => { anuncio.textContent = texto; });
    }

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
            const texto = conteo(nueva);
            actual.replaceWith(document.adoptNode(nueva));
            window.TheBury?.iniciarTarjetas?.(nueva);
            anunciar(texto);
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
