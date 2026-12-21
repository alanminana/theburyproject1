/**
 * venta-index.js — listado de ventas.
 * Busca mientras se escribe, sin recargar ni perder el foco, y explica por qué «Nueva venta» está bloqueada.
 * Sin JavaScript el formulario funciona igual con «Buscar».
 */
(() => {
    'use strict';

    window.VentaModule?.initSharedUi?.();

    document.querySelectorAll('[data-action="nueva-venta-bloqueada"]').forEach((boton) => {
        boton.addEventListener('click', () => {
            const aviso = document.getElementById('panel-caja-cerrada');
            if (!aviso) return;
            aviso.scrollIntoView({ block: 'center' });
            (aviso.querySelector('a') || aviso).focus({ preventScroll: true });
        });
    });

    const form = document.getElementById('form-filtros');
    const buscar = document.getElementById('venta-buscar');
    if (!form || !buscar) return;

    let espera;
    let pedido;

    async function actualizar() {
        pedido?.abort();
        pedido = new AbortController();
        const datos = [...new FormData(form)].filter(([, valor]) => valor !== '');
        const consulta = new URLSearchParams(datos);
        const actual = document.getElementById('ventas-resultados');
        actual.setAttribute('aria-busy', 'true');
        try {
            const respuesta = await fetch(`${form.action}?${consulta}&parcial=true`, { signal: pedido.signal });
            const pagina = new DOMParser().parseFromString(await respuesta.text(), 'text/html');
            const nueva = pagina.getElementById('ventas-resultados');
            // Sesión vencida o error: que lo muestre la navegación normal.
            if (!respuesta.ok || !nueva) { form.requestSubmit(); return; }
            actual.replaceWith(document.adoptNode(nueva));
            window.TheBury?.iniciarTarjetas?.(nueva);
            history.replaceState(null, '', `${form.action}?${consulta}`);
            document.dispatchEvent(new CustomEvent('ventas:resultados'));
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
