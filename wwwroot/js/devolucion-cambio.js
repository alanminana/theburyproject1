/**
 * devolucion-cambio.js — Qué se lleva el cliente en un cambio por otro producto (diálogo de completar una devolución).
 * Busca con el mismo buscador de Nueva venta y pide la unidad si el producto tiene. La diferencia de precio la calcula el servidor (la misma
 * cuenta que al completar): acá solo se pide y se pinta. El servidor vuelve a validar todo.
 */
(function () {
    'use strict';

    const raiz = document.querySelector('[data-cambio-entrega]');
    if (!raiz) return;

    const esc = TheBury.escapeHtml;
    const renglones = Array.from(raiz.querySelectorAll('[data-cambio-renglon]'));

    async function pedir(url) {
        const respuesta = await fetch(url);
        if (!respuesta.ok) throw new Error(`HTTP ${respuesta.status}`);
        return respuesta.json();
    }

    /** «Hoy $ 1.234,00» con el precio de una venta nueva que trae el buscador; nada si no lo trae. */
    const hoy = precio => (Number(precio) > 0 ? ` · Hoy ${TheBury.formatCurrency(precio)}` : '');

    // ------------------------------------------------------------------ Diferencia de precio
    const diferencia = raiz.querySelector('[data-cambio-diferencia]');
    let esperaDiferencia;
    let pedidoDiferencia = 0;

    /** Lo cargado cambió: lo que se mostró ya no vale hasta que llegue la cuenta nueva (sin ella, el servidor pide confirmar de nuevo). */
    function pedirDiferencia() {
        if (!diferencia) return;
        pedidoDiferencia++; // la respuesta que esté en camino ya no corresponde a lo cargado
        diferencia.querySelector('[data-cambio-centavos]').value = '';
        clearTimeout(esperaDiferencia);
        esperaDiferencia = setTimeout(actualizarDiferencia, 300);
    }

    async function actualizarDiferencia() {
        const propio = ++pedidoDiferencia;
        const cargado = new URLSearchParams();
        renglones.forEach((renglon, i) => {
            cargado.append(`seLleva[${i}].Codigo`, renglon.querySelector('input[name$=".Codigo"]').value.trim());
            cargado.append(`seLleva[${i}].Cantidad`, renglon.querySelector('[data-cambio-cantidad]').value);
        });
        try {
            const cuenta = await pedir(`${diferencia.dataset.cambioDiferencia}?${cargado}`);
            if (propio === pedidoDiferencia) pintarDiferencia(cuenta);
        } catch {
            // Sin la cuenta nueva queda la anterior a la vista; el importe vacío hace que el servidor pida revisarla.
        }
    }

    /** Un grupo de opciones que no corresponde no se ve ni se envía. */
    function mostrarGrupo(grupo, visible) {
        grupo.hidden = !visible;
        grupo.disabled = !visible;
    }

    function pintarDiferencia(cuenta) {
        const resumen = diferencia.querySelector('[data-cambio-resumen]');
        resumen.querySelector('dl').replaceWith(TheBury.cuentaEnRenglones(cuenta.cuenta));
        const bloqueo = resumen.querySelector('[data-cambio-bloqueo]');
        bloqueo.hidden = !cuenta.bloqueo;
        bloqueo.querySelector('[data-cambio-bloqueo-texto]').textContent = cuenta.bloqueo || '';
        diferencia.querySelector('[data-cambio-centavos]').value = cuenta.centavos ?? '';

        const devuelve = cuenta.saldo > 0;
        mostrarGrupo(diferencia.querySelector('[data-cambio-medio]'), cuenta.aCobrar > 0);
        mostrarGrupo(diferencia.querySelector('[data-cambio-saldo]'), devuelve);
        const reembolso = diferencia.querySelector('[data-cambio-reembolso]');
        reembolso.disabled = !cuenta.reembolsoPosible;
        if (reembolso.disabled) reembolso.checked = false;
        // Si la venta no pasó por caja, la nota de crédito es la única forma: queda elegida.
        if (devuelve && !cuenta.admiteReembolso) diferencia.querySelector('input[name="diferencia.Saldo"]:not([data-cambio-reembolso])').checked = true;
        diferencia.querySelector('[data-cambio-reembolso-ayuda]').textContent = cuenta.ayudaReembolso;

        const caja = diferencia.querySelector('[data-cambio-caja]');
        caja.hidden = !cuenta.avisoCaja;
        caja.querySelector('[data-cambio-caja-texto]').textContent = cuenta.avisoCaja || '';
        diferencia.querySelector('[data-cambio-fiscal]').hidden = !(cuenta.aCobrar > 0 || devuelve);
    }

    renglones.forEach((renglon, indice) => {
        const buscar = renglon.querySelector('[role="combobox"]');
        const lista = renglon.querySelector('[role="listbox"]');
        const ayuda = renglon.querySelector('[data-cambio-ayuda]');
        const cantidad = renglon.querySelector('[data-cambio-cantidad]');
        const unidades = renglon.querySelector('[data-cambio-unidades]');
        // El campo «cuál se lleva» del producto elegido; null si no tiene unidades con número.
        let modelo = unidades.querySelector('[data-cambio-unidad]')?.cloneNode(true) || null;
        let productos = [];
        let espera;
        let pedido = 0;

        // Una elección por cada uno que se lleva; al cambiar la cantidad, lo ya elegido queda.
        function ajustarUnidades() {
            const tope = Number(cantidad.max) || 1;
            const cuantas = modelo ? Math.min(Math.max(Math.trunc(Number(cantidad.value)) || 0, 0), tope) : 0;
            while (unidades.children.length > cuantas) unidades.lastElementChild.remove();
            while (unidades.children.length < cuantas) {
                const campo = modelo.cloneNode(true);
                campo.querySelector('select').value = '';
                unidades.append(campo);
            }
            Array.from(unidades.children).forEach((campo, i) => {
                const etiqueta = campo.querySelector('label');
                etiqueta.htmlFor = campo.querySelector('select').id = `cambio-${indice}-unidad-${i}`;
                etiqueta.textContent = 'Unidad: cuál se lleva' + (cuantas > 1 ? ` (${i + 1} de ${cuantas})` : '');
            });
        }

        function crearModelo(disponibles, conSinNumero) {
            const campo = document.createElement('div');
            campo.className = 'erp-campo';
            campo.innerHTML = `
                <label></label>
                <select name="seLleva[${indice}].Unidades" required class="select-erp">
                    <option value="">Elegí la unidad</option>
                    ${disponibles.map(u => `<option value="${esc(u.id)}">Unidad ${esc(u.codigoInternoUnidad)}${u.numeroSerie ? ` · Serie ${esc(u.numeroSerie)}` : ''}</option>`).join('')}
                    ${conSinNumero ? '<option value="0">Una sin número</option>' : ''}
                </select>`;
            return campo;
        }

        cantidad.addEventListener('input', () => {
            ajustarUnidades();
            pedirDiferencia();
        });
        const codigo = renglon.querySelector('input[name$=".Codigo"]');
        codigo.addEventListener('input', pedirDiferencia);
        // Completar no se deshace: Enter en el código (también el que manda un lector) nunca envía el formulario.
        codigo.addEventListener('keydown', evento => {
            if (evento.key !== 'Enter' || evento.isComposing) return;
            evento.preventDefault();
            if (!buscar) cantidad.focus();
            else if (lista.hidden) buscarAhora();
        });
        if (!buscar) return;

        function cerrar() {
            lista.hidden = true;
            buscar.setAttribute('aria-expanded', 'false');
            buscar.removeAttribute('aria-activedescendant');
        }

        function mostrar(html) {
            lista.innerHTML = html;
            lista.hidden = false;
            buscar.setAttribute('aria-expanded', 'true');
            buscar.removeAttribute('aria-activedescendant');
        }

        function resaltar(posicion) {
            Array.from(lista.children).forEach((opcion, i) => {
                opcion.setAttribute('aria-selected', String(i === posicion));
                if (i !== posicion) return;
                buscar.setAttribute('aria-activedescendant', opcion.id);
                opcion.scrollIntoView({ block: 'nearest' });
            });
        }

        async function elegir(producto) {
            const propio = ++pedido;
            cerrar();
            buscar.value = producto.codigo;
            ayuda.textContent = `${producto.nombre} · Hay ${producto.stockActual} en stock${hoy(producto.precioVenta)}`;
            cantidad.max = Math.floor(producto.stockActual);
            if (!cantidad.value) cantidad.value = 1;
            pedirDiferencia();
            if (!producto.unidadesEnStock) return;

            try {
                const disponibles = await pedir(`/api/productos/${producto.id}/unidades-disponibles`);
                if (propio !== pedido) return;
                modelo = crearModelo(disponibles, !producto.requiereNumeroSerie && producto.stockSinIdentificar > 0);
                ajustarUnidades();
            } catch {
                if (propio === pedido) ayuda.textContent = 'No se pudieron cargar las unidades de este producto. Buscalo de nuevo.';
            }
        }

        /** Sin esperar la pausa de escritura; si el código coincide justo con un producto, queda elegido y se ve cuál es. */
        async function buscarAhora() {
            const texto = buscar.value.trim();
            if (texto.length < 2) return;
            clearTimeout(espera);
            const propio = ++pedido;
            await buscarProductos(texto, propio);
            const exacto = propio === pedido && productos.find(p => String(p.codigo).toLowerCase() === texto.toLowerCase());
            if (exacto) elegir(exacto);
        }

        async function buscarProductos(texto, propio) {
            try {
                const encontrados = await pedir(`/api/ventas/BuscarProductos?${new URLSearchParams({ term: texto, take: 20, soloConStock: true })}`);
                if (propio !== pedido) return;
                productos = encontrados;
                mostrar(productos.map((p, i) => `
                    <div class="devolucion-cambio__opcion" role="option" id="cambio-${indice}-opcion-${i}" aria-selected="false" data-posicion="${i}">
                        <strong>${esc(p.nombre)}</strong>
                        <span>Código ${esc(p.codigo)} · Hay ${esc(p.stockActual)} en stock${esc(hoy(p.precioVenta))}</span>
                    </div>`).join('') || '<p>No encontramos ese producto con stock.</p>');
            } catch {
                if (propio !== pedido) return;
                productos = [];
                mostrar('<p>No se pudo buscar. Escribí de nuevo para reintentar.</p>');
            }
        }

        buscar.addEventListener('input', () => {
            // Lo escrito ya no es el producto elegido.
            const propio = ++pedido;
            modelo = null;
            ajustarUnidades();
            cantidad.removeAttribute('max');
            ayuda.textContent = ayuda.dataset.cambioAyuda;
            cerrar();
            clearTimeout(espera);
            const texto = buscar.value.trim();
            if (texto.length >= 2) espera = setTimeout(() => buscarProductos(texto, propio), 300);
        });

        buscar.addEventListener('keydown', evento => {
            if (evento.isComposing || lista.hidden) return;
            const actual = productos.findIndex((_, i) => lista.children[i].getAttribute('aria-selected') === 'true');
            if (evento.key === 'ArrowDown') resaltar(Math.min(actual + 1, productos.length - 1));
            else if (evento.key === 'ArrowUp') resaltar(Math.max(actual - 1, 0));
            else if (evento.key === 'Escape') cerrar();
            else if (evento.key !== 'Enter') return;
            else if (productos.length) elegir(productos[Math.max(actual, 0)]);
            // Con la lista abierta, Enter no envía el formulario y Escape no cierra el diálogo.
            evento.preventDefault();
        });

        // Tocar la lista no le saca el foco al campo: si lo perdiera, la lista se cerraría antes del clic.
        lista.addEventListener('mousedown', evento => evento.preventDefault());
        lista.addEventListener('click', evento => {
            const opcion = evento.target.closest('[data-posicion]');
            if (opcion) elegir(productos[Number(opcion.dataset.posicion)]);
        });
        buscar.addEventListener('blur', cerrar);
    });

    const agregar = raiz.querySelector('[data-cambio-agregar]');
    const siguiente = () => renglones.find(renglon => renglon.hidden);
    agregar.hidden = !siguiente();
    agregar.addEventListener('click', () => {
        const renglon = siguiente();
        renglon.hidden = false;
        renglon.querySelector('input').focus();
        agregar.hidden = !siguiente();
    });
})();
