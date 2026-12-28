// Paso «Entrega» de Completar o editar una venta: «Retira en el local» o «Envío a domicilio». Muestra los datos de entrega solo
// con envío y los precarga con los del cliente elegido (editables después). No calcula totales: el tipo de envío
// (Ciudad/Rural) fija el precio global y venta-create.js lo suma al total desde el backend.
(function () {
    'use strict';

    const root = document.querySelector('[data-venta-pasos]');
    if (!root) return;

    const $ = (sel) => root.querySelector(sel);

    const chkTieneEnvio = $('#chk-tiene-envio');
    const bloqueDatos = $('#envio-datos');
    const btnUsarCliente = $('#btn-envio-usar-cliente');
    if (!chkTieneEnvio || !bloqueDatos) return;

    const campos = {
        destinatario: $('#envio-destinatario'),
        telefono: $('#envio-telefono'),
        domicilio: $('#envio-domicilio'),
        localidad: $('#envio-localidad'),
        provincia: $('#envio-provincia'),
        codigoPostal: $('#envio-cp'),
        transportista: $('#envio-transportista'),
        tipoEnvio: $('#envio-tipo'),
        fechaProgramada: $('#envio-fecha'),
        observaciones: $('#envio-observaciones')
    };

    // Último cliente elegido en vivo (evento disparado por venta-create.js al
    // seleccionar de #dropdown-clientes). Si todavía no hubo selección en esta carga
    // de página (p. ej. Edit, donde el cliente ya venía seteado desde el servidor),
    // se usa window.ventaInicial.cliente como fallback.
    let ultimoClienteSeleccionado = null;
    document.addEventListener('venta:cliente-seleccionado', function (e) {
        ultimoClienteSeleccionado = e.detail || null;
    });

    function campoVacio(input) {
        return !input || !input.value || !input.value.trim();
    }

    function todosLosCamposVacios() {
        return campoVacio(campos.destinatario) && campoVacio(campos.domicilio);
    }

    function precargarDesdeCliente(cliente, forzar) {
        if (!cliente) return;

        if (forzar || campoVacio(campos.destinatario)) {
            const nombreCompleto = [cliente.apellido, cliente.nombre].filter(Boolean).join(', ')
                || cliente.nombre || cliente.display || '';
            if (campos.destinatario) campos.destinatario.value = nombreCompleto;
        }
        if ((forzar || campoVacio(campos.telefono)) && cliente.telefono) {
            campos.telefono.value = cliente.telefono;
        }
        if ((forzar || campoVacio(campos.domicilio)) && cliente.domicilio) {
            campos.domicilio.value = cliente.domicilio;
        }
        if ((forzar || campoVacio(campos.localidad)) && cliente.localidad) {
            campos.localidad.value = cliente.localidad;
        }
        if ((forzar || campoVacio(campos.provincia)) && cliente.provincia) {
            asignarProvincia(cliente.provincia);
        }
        if ((forzar || campoVacio(campos.codigoPostal)) && cliente.codigoPostal) {
            campos.codigoPostal.value = cliente.codigoPostal;
        }
    }

    // La provincia es una lista oficial: una guardada que no está en la lista se agrega como opción en lugar de perderse.
    function asignarProvincia(valor) {
        if (!campos.provincia) return;
        window.TheBury?.asegurarOpcion?.(campos.provincia, valor);
        campos.provincia.value = valor;
    }

    function clienteDisponible() {
        if (ultimoClienteSeleccionado) return ultimoClienteSeleccionado;
        if (window.ventaInicial && window.ventaInicial.cliente && window.ventaInicial.cliente.id) {
            return window.ventaInicial.cliente;
        }
        return null;
    }

    function actualizarVisibilidad(inicial) {
        const activo = !!chkTieneEnvio.checked;
        bloqueDatos.classList.toggle('hidden', !activo);
        bloqueDatos.hidden = !activo;

        if (activo && todosLosCamposVacios()) {
            precargarDesdeCliente(clienteDisponible(), false);
        }

        // inicial = hidratación al cargar la página (no es un cambio del operador).
        document.dispatchEvent(new CustomEvent('venta:envio-toggle', { detail: { activo, inicial: inicial === true } }));
    }

    // Son dos opciones de un mismo grupo: al elegir «Retira en el local» el cambio llega por la otra.
    root.querySelectorAll('input[name="TieneEnvio"]').forEach((opcion) => opcion.addEventListener('change', () => actualizarVisibilidad(false)));

    btnUsarCliente?.addEventListener('click', function () {
        precargarDesdeCliente(clienteDisponible(), true);
        // Avisa el cambio: borra los errores de esos campos y actualiza el resumen.
        [campos.destinatario, campos.domicilio].forEach((campo) => campo?.dispatchEvent(new Event('change', { bubbles: true })));
    });

    // Hidrata los datos ya persistidos (Edit, o Create con envío ya adjuntado desde
    // una cotización convertida) — sólo valores, el checked/hidden ya vino del server.
    if (window.ventaInicial && window.ventaInicial.envio) {
        const e = window.ventaInicial.envio;
        if (campos.destinatario) campos.destinatario.value = e.destinatario || '';
        if (campos.telefono) campos.telefono.value = e.telefono || '';
        if (campos.domicilio) campos.domicilio.value = e.domicilio || '';
        if (campos.localidad) campos.localidad.value = e.localidad || '';
        asignarProvincia(e.provincia || '');
        if (campos.codigoPostal) campos.codigoPostal.value = e.codigoPostal || '';
        if (campos.transportista) campos.transportista.value = e.transportista || '';
        if (campos.tipoEnvio && e.tipoEnvio != null) campos.tipoEnvio.value = String(e.tipoEnvio);
        if (campos.fechaProgramada) campos.fechaProgramada.value = e.fechaProgramada || '';
        if (campos.observaciones) campos.observaciones.value = e.observaciones || '';
    }

    actualizarVisibilidad(true);
})();
