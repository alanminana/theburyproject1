/* Configuración → Ventas y cobros (Medios de pago, Envíos y armados, Rentabilidad). Solo presentación: valida el servidor.
   Lo común (cambios sin guardar, mensajes junto al campo) está en configuracion-general.js. */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

    // ── Rentabilidad: escala de clasificación ──
    var escala = document.querySelector('[data-cfg-escala]');
    var formato = new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 });
    function dibujarEscala() {
        if (!escala) return;
        var bajo = document.querySelector('[data-cfg-bajo]').valueAsNumber;
        var alto = document.querySelector('[data-cfg-alto]').valueAsNumber;
        var aviso = document.querySelector('[data-cfg-escala-aviso]');
        var completo = !isNaN(bajo) && !isNaN(alto) && bajo >= 0 && bajo <= 100 && alto >= 0 && alto <= 100;
        var ordenado = completo && bajo < alto;
        aviso.hidden = !completo || ordenado;
        // Con un rango inválido la leyenda diría algo imposible: se oculta hasta corregirlo.
        document.querySelector('[data-cfg-leyenda]').hidden = completo && !ordenado;
        if (!ordenado) return;

        function tramo(nombre, x, ancho) {
            var rect = escala.querySelector('[data-cfg-tramo="' + nombre + '"]');
            rect.setAttribute('x', x);
            rect.setAttribute('width', ancho);
        }
        tramo('bajo', 0, bajo);
        tramo('medio', bajo, alto - bajo);
        tramo('alto', alto, 100 - alto);
        $$('[data-cfg-valor-bajo]').forEach(function (el) { el.textContent = formato.format(bajo) + ' %'; });
        $$('[data-cfg-valor-alto]').forEach(function (el) { el.textContent = formato.format(alto) + ' %'; });
    }

    ['input', 'change', 'cfg:restablecido'].forEach(function (evento) { document.addEventListener(evento, dibujarEscala); });
    dibujarEscala();
})();

/* Medios de pago: un diálogo por entidad (medio, tarjeta y plan), que se carga con data-medios-datos del botón que lo abre
   (Helpers/MediosPagoUi.cs). Cada apertura vuelve a cargarlo: lo que se canceló no queda escrito. */
(function () {
    'use strict';

    var pagina = document.querySelector('[data-medios]');
    if (!pagina) return;

    // ── Recargo, descuento o nada: el servidor recibe un solo número con signo ──
    var plan = document.getElementById('medios-dialogo-plan');
    var porcentaje = plan && plan.querySelector('#medios-plan-porcentaje');

    function sentido() {
        return (plan.querySelector('[data-medios-sentido]:checked') || {}).value;
    }

    // Se copia el texto tal como está escrito: acá no se calcula nada.
    function escribirAjuste() {
        var elegido = sentido();
        var sinAjuste = elegido === 'ninguno';
        plan.querySelector('[data-medios-porcentaje]').hidden = sinAjuste;
        porcentaje.disabled = sinAjuste;
        porcentaje.max = elegido === 'descuento' ? '99.9999' : '999.9999';
        porcentaje.dataset.msgMaximo = elegido === 'descuento' ? 'El descuento tiene que ser menor que 100 %.' : 'No puede superar 999,9999 %.';
        plan.querySelector('[data-medios-ajuste]').value = sinAjuste ? '0' : (elegido === 'descuento' ? '-' : '') + porcentaje.value;
    }

    function leerAjuste(valor) {
        var texto = String(valor || '0').trim();
        var numero = texto.replace(/^[-+]/, '').replace(',', '.');
        var elegido = Number(numero) === 0 ? 'ninguno' : texto.charAt(0) === '-' ? 'descuento' : 'recargo';
        plan.querySelector('[data-medios-sentido][value="' + elegido + '"]').checked = true;
        porcentaje.value = elegido === 'ninguno' ? '' : numero;
        escribirAjuste();
    }

    if (plan) {
        plan.addEventListener('input', escribirAjuste);
        plan.addEventListener('change', function (e) {
            escribirAjuste();
            if (e.target.matches('[data-medios-sentido]') && !porcentaje.disabled) porcentaje.focus();
        });
    }

    // ── Cargar y abrir ──
    function limpiarErrores(dialogo) {
        dialogo.querySelectorAll('[data-cfg-validar]').forEach(function (campo) {
            campo.removeAttribute('aria-invalid');
            document.getElementById(campo.id + '-error').textContent = '';
        });
    }

    function abrir(datos) {
        var dialogo = document.getElementById('medios-dialogo-' + datos.tipo);
        if (!dialogo) return;
        var form = dialogo.querySelector('[data-medios-form]');
        form.reset();
        limpiarErrores(dialogo);
        form.action = datos.accion;
        dialogo.querySelector('[data-medios-titulo]').textContent = datos.titulo;
        dialogo.querySelectorAll('details').forEach(function (d) { d.open = false; });

        Array.from(form.elements).forEach(function (campo) {
            if (campo.type === 'checkbox') campo.checked = /^true/.test(datos.valores[campo.name] || '');
            // El hidden «false» que acompaña a un checkbox queda como está.
            else if (campo.name in datos.valores && !form.querySelector('[type="checkbox"][name="' + campo.name + '"]')) campo.value = datos.valores[campo.name] || '';
        });
        if (dialogo === plan) leerAjuste(datos.valores.AjustePorcentaje);

        dialogo.querySelectorAll('[data-medios-solo-alta]').forEach(function (bloque) {
            bloque.hidden = !datos.alta;
            bloque.querySelectorAll('select').forEach(function (campo) { campo.disabled = !datos.alta; });
        });
        // Oculto, pero se envía: un medio que no cobra cuotas conserva el valor que tenía.
        dialogo.querySelectorAll('[data-medios-solo-cuotas]').forEach(function (bloque) { bloque.hidden = !datos.cuotasYMoras; });

        dialogo.querySelector('[data-medios-quitar]').hidden = !datos.quitar;
        dialogo.querySelector('[data-medios-form-quitar]').action = datos.quitar || '';
        if (dialogo.id === 'medios-dialogo-medio') prepararMedio(form, datos);

        dialogo.showModal();
        var aviso = dialogo.querySelector('[data-medios-error]');
        aviso.hidden = !datos.error;
        aviso.textContent = datos.error || '';
        enfocar(dialogo, form, datos);
    }

    // Al cambiar un plan se va directo al porcentaje, con el número seleccionado para escribir encima.
    function enfocar(dialogo, form, datos) {
        var campo = dialogo !== plan ? form.querySelector('select:enabled, input:not([type="hidden"])')
            : datos.alta && !form.elements.CantidadCuotas.value ? form.elements.CantidadCuotas
                : porcentaje.disabled ? plan.querySelector('[data-medios-sentido]:checked') : porcentaje;
        campo.focus();
        if (campo.matches('input:not([type="radio"])')) campo.select();
    }

    pagina.addEventListener('click', function (e) {
        var boton = e.target.closest('[data-medios-datos]');
        if (boton) abrir(JSON.parse(boton.dataset.mediosDatos));
    });

    // ── Medio: el nombre se propone según el tipo, y dejar de ofrecerlo pide confirmación ──
    var tipos = document.querySelector('[data-medios-tipo]');
    var propuesto = '';

    function proponerNombre(nombre) {
        if (nombre.value !== '' && nombre.value !== propuesto) return;
        propuesto = tipos.selectedOptions[0].dataset.nombre;
        nombre.value = propuesto;
    }

    function prepararMedio(form, datos) {
        form.dataset.estabaActivo = String(!datos.alta && /^true/.test(datos.valores.Activo || ''));
        confirmarDesactivar(form);
        propuesto = '';
        if (datos.alta && tipos && !datos.error) proponerNombre(form.elements.Nombre);
    }

    function confirmarDesactivar(form) {
        var desactiva = form.dataset.estabaActivo === 'true' && !form.querySelector('[data-medios-activo]').checked;
        if (!desactiva) {
            form.removeAttribute('data-confirm');
            return;
        }
        form.setAttribute('data-confirm-title', '¿Dejar de ofrecer este medio?');
        form.setAttribute('data-confirm-label', 'Dejar de ofrecer');
        form.setAttribute('data-confirm', 'No se va a poder elegir en las ventas nuevas. Las ventas ya hechas no cambian. Podés volver a activarlo cuando quieras.');
    }

    pagina.addEventListener('change', function (e) {
        if (e.target === tipos) proponerNombre(tipos.form.elements.Nombre);
        if (e.target.matches('[data-medios-activo]')) confirmarDesactivar(e.target.form);
    });

    // ── Lo que se desplegó sigue desplegado al guardar o al volver ──
    var ABIERTOS = 'medios-abiertos';
    var abiertos = JSON.parse(sessionStorage.getItem(ABIERTOS) || '{}');

    pagina.querySelectorAll('[data-medios-plegable]').forEach(function (grupo) {
        var clave = grupo.dataset.mediosPlegable;
        if (clave in abiertos) grupo.open = abiertos[clave];
        grupo.addEventListener('toggle', function () {
            abiertos[clave] = grupo.open;
            sessionStorage.setItem(ABIERTOS, JSON.stringify(abiertos));
        });
    });

    // ── Después de guardar: la lista queda donde estaba y se marca el renglón que cambió ──
    var CLAVE = 'medios-guardado';
    var principal = document.getElementById('main-content');

    function renglonDe(form) {
        if (form.dataset.mediosClave) return form.dataset.mediosClave;
        if (!form.matches('[data-medios-form]')) return '';
        var campos = form.elements;
        if (campos.NombreTarjeta) return 'tarjeta-' + campos.NombreTarjeta.value.trim();
        if (campos.CantidadCuotas) return 'plan-' + (campos.ConfiguracionTarjetaId.value || '0') + '-' + campos.CantidadCuotas.value;
        return 'medio';
    }

    function filaDe(clave) {
        return Array.from(pagina.querySelectorAll('[data-medios-fila]')).find(function (f) { return clave && f.dataset.mediosFila === clave; });
    }

    document.addEventListener('submit', function (e) {
        if (e.defaultPrevented || !pagina.contains(e.target)) return;
        var clave = renglonDe(e.target);
        var fila = filaDe(clave);
        sessionStorage.setItem(CLAVE, JSON.stringify({ fila: clave, alto: fila && fila.getBoundingClientRect().top, lista: principal.scrollTop }));
    });

    function volverALaLista() {
        var antes = JSON.parse(sessionStorage.getItem(CLAVE) || 'null');
        sessionStorage.removeItem(CLAVE);
        if (!antes) return false;
        var aviso = pagina.querySelector('.alert-erp-success');
        // Un rechazo sin diálogo se explica arriba de todo: ahí se queda.
        if (!aviso && !pagina.dataset.mediosReabrir) return true;
        var fila = aviso && filaDe(antes.fila);
        if (fila && fila.closest('details')) fila.closest('details').open = true;
        principal.scrollTop = antes.lista;
        if (!aviso) return true;
        // Lo que se quitó no tiene renglón que marcar: el aviso acompaña a la lista.
        if (!fila) {
            aviso.classList.add('medios-aviso');
            return true;
        }
        // El aviso de arriba empuja la lista: se compensa para que el renglón no se mueva de lugar.
        if (antes.alto) principal.scrollTop += fila.getBoundingClientRect().top - antes.alto;
        fila.classList.add('medios-guardado');
        var marca = document.createElement('span');
        marca.className = 'badge-erp badge-erp-success';
        marca.textContent = 'Guardado';
        fila.querySelector('[data-medios-marca]').append(' ', marca);
        fila.scrollIntoView({ block: 'nearest' });
        return true;
    }

    var volvio = volverALaLista();
    if (pagina.dataset.mediosReabrir) {
        abrir(JSON.parse(pagina.dataset.mediosReabrir));
    } else if (!volvio && /[?&]medioId=/.test(location.search)) {
        // En el teléfono la lista de medios queda arriba: al elegir uno se muestra su detalle.
        var detalle = pagina.querySelector('[data-medios-detalle]');
        if (detalle && detalle.getBoundingClientRect().top > window.innerHeight / 2) detalle.scrollIntoView();
    }
})();
