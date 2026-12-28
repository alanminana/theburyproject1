// Teléfono del cliente en dos campos: código de área y número (Helpers/TelefonoCliente.cs tiene las mismas cantidades).
// Solo ayuda en el navegador: el servidor no suma estas reglas, para que un dato viejo mal escrito se pueda seguir guardando
// y corregir (lo marca Calidad de datos). Por eso un valor que vino guardado y no se tocó no se controla.
//   Área: de 2 a 4 números; «000» si todavía no se sabe. Vacía está bien.
//   Número: de 6 a 10 números, sin el área y con el 15 si lo tiene. Los espacios y guiones los quita input-rules.js
//   (data-rule="telefono-cliente"); una letra no se borra sola: se avisa. Vacío está bien.
// Uso:
//   - jQuery Validate (formulario del cliente): data-val-codigoarea="" y data-val-telefonocliente="" en los campos.
//   - Otros formularios: TheBury.telefonoCliente.errores(areaInput, numeroInput) → lista de mensajes.
//   - Aviso de área pendiente: [data-area-pendiente="<id del área>"] se muestra mientras el área es 000.
(function () {
    'use strict';

    var AREA_MIN = 2, AREA_MAX = 4, NUMERO_MIN = 6, NUMERO_MAX = 10;
    var AREA_PROVISIONAL = '000';

    function sinSeparadores(valor) {
        return String(valor || '').replace(/[\s-]/g, '');
    }

    function errorArea(valor) {
        var a = sinSeparadores(valor);
        if (!a) return '';
        if (!/^\d+$/.test(a)) return 'El código de área va solo con números.';
        if (a.length < AREA_MIN || a.length > AREA_MAX) {
            return 'El código de área va con ' + AREA_MIN + ' a ' + AREA_MAX + ' números (000 si todavía no se sabe).';
        }
        return '';
    }

    function errorNumero(valor) {
        var n = sinSeparadores(valor);
        if (!n) return '';
        if (!/^\d+$/.test(n)) return 'El teléfono va solo con números, sin letras ni signos.';
        if (n.indexOf(AREA_PROVISIONAL) === 0) return 'El 000 va en el código de área, no en el teléfono.';
        if (n.length < NUMERO_MIN || n.length > NUMERO_MAX) {
            return 'El teléfono va con ' + NUMERO_MIN + ' a ' + NUMERO_MAX + ' números, sin el código de área.';
        }
        return '';
    }

    // Lo que vino guardado y no se cambió no frena el guardado.
    function sinTocar(el) {
        return !!el && el.value === el.defaultValue;
    }

    function errores(areaInput, numeroInput) {
        var lista = [];
        var ea = areaInput && !sinTocar(areaInput) ? errorArea(areaInput.value) : '';
        var en = numeroInput && !sinTocar(numeroInput) ? errorNumero(numeroInput.value) : '';
        if (ea) lista.push(ea);
        if (en) lista.push(en);
        return lista;
    }

    function actualizarAvisoPendiente(areaInput) {
        if (!areaInput || !areaInput.id) return;
        var raiz = areaInput.form || document;
        raiz.querySelectorAll('[data-area-pendiente="' + areaInput.id + '"]').forEach(function (aviso) {
            aviso.hidden = areaInput.value.trim() !== AREA_PROVISIONAL;
        });
    }

    function registrarEnJqueryValidate() {
        var $ = window.jQuery;
        if (!$ || !$.validator || $.validator.methods.codigoarea) return;

        $.validator.addMethod('codigoarea', function (value, element) {
            return this.optional(element) || sinTocar(element) || !errorArea(value);
        }, function (params, element) {
            return errorArea(element.value);
        });

        $.validator.addMethod('telefonocliente', function (value, element) {
            return this.optional(element) || sinTocar(element) || !errorNumero(value);
        }, function (params, element) {
            return errorNumero(element.value);
        });

        if ($.validator.unobtrusive) {
            $.validator.unobtrusive.adapters.addBool('codigoarea');
            $.validator.unobtrusive.adapters.addBool('telefonocliente');
        }
    }

    // Puede cargarse dos veces (formulario del cliente y modal «Completar datos» en la misma página, o antes que jQuery
    // Validate): lo común se define una sola vez y el registro en jQuery Validate se intenta en cada carga.
    registrarEnJqueryValidate();

    var TheBury = window.TheBury = window.TheBury || {};
    if (TheBury.telefonoCliente) return;

    TheBury.telefonoCliente = {
        errorArea: errorArea,
        errorNumero: errorNumero,
        errores: errores,
        actualizarAvisoPendiente: actualizarAvisoPendiente
    };

    document.addEventListener('input', function (e) {
        var el = e.target;
        if (el && el.matches && el.matches('input[data-rule="codigo-area"]')) actualizarAvisoPendiente(el);
    });

    document.addEventListener('reset', function (e) {
        var form = e.target;
        if (!form || !form.querySelectorAll) return;
        setTimeout(function () {
            form.querySelectorAll('input[data-rule="codigo-area"]').forEach(actualizarAvisoPendiente);
        }, 0);
    }, true);
})();
