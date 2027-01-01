// Reglas de entrada comunes (Argentina): filtran lo que el usuario puede tipear.
// Solo ayudan a la UX: la autoridad es la validacion del servidor (Validation/ArgentinaValidationAttributes.cs).
// Uso: data-rule="nombre" | "lugar" (como nombre pero admite digitos y los signos ( ) , ° de la lista oficial: "9 de Julio",
// "1° de Mayo", "Villa San Martín (Est. Loreto)") | "dni" | "documento" | "telefono" | "monto" | "none" en el input.
// Teléfono del cliente (área y número en campos aparte): "codigo-area" y "telefono-cliente" quitan solo los espacios y los
// guiones, al tipear y al pegar; no cortan dígitos ni completan ceros, y lo que no es un número lo avisa telefono-cliente.js.
// nombre acepta data-max-words (default 3) y data-max-word (letras por palabra, default 10);
// documento sigue al select data-tipo="#Selector": la opción elegida trae su regla (data-ident-numerico, data-ident-max,
// data-ident-ejemplo; ver Views/Shared/_TipoDocumentoOpciones.cshtml). Numérico: solo dígitos hasta el máximo; si no,
// letras y dígitos en mayúsculas. Sin esos datos vale como DNI si el tipo es DNI o está vacío y no filtra si es otro.
// Con data-ident-pattern el campo además recibe el pattern del tipo (validación propia de la página) y, si no tiene ayuda,
// data-msg-formato con la regla; con data-ident-ayuda="<id>" ese texto de ayuda muestra la regla del tipo elegido.
// Los montos tambien se detectan por nombre de campo (precio, costo, monto, sueldo, anticipo, importe,
// gastos); data-rule="none" los excluye. data-rule="monto-libre" (number) interpreta los separadores igual que monto, pero
// sin tope ni restricción de signo: límites de crédito, ganancia en pesos y la cantidad de un ajuste de stock (el servidor
// también la rechaza si es ambigua). Listeners delegados: funciona en modales y parciales AJAX.
// Un monto ambiguo o a medio escribir no se envía: se frena el submit del formulario y el click de los botones con
// data-exige-montos="<selector del campo o de la zona>" (pantallas que leen el valor por JS sin enviar un formulario).
// Todo type="number" (cantidades, porcentajes, enteros) conserva además la coma decimal que el navegador en inglés
// descarta: "9,5" es 9.5 en cualquier idioma, sin aviso de ambigüedad ni topes. data-rule="none" también los excluye.
// Pegado o arrastrado con miles y decimales ("1.500,50", "1.500.000") vale lo mismo que en el servidor; si no se entiende
// ("1.50.0,5") el campo queda como estaba y se avisa.
(function () {
    'use strict';

    var MONTO_MAX = 20000000;
    var NOMBRE_MAX_PALABRA = 10;
    var NOMBRE_MAX_PALABRAS = 3;
    var DNI_MAX = 8;
    var TEL_MAX = 20;

    var MONTO_NAME = /(precio|costo|monto|sueldo|anticipo|importe|gastos)/i;

    // Tope de un importe: el de la regla compartida o el que declara el campo con data-monto-max (el del servidor, por
    // ejemplo en Cuentas por pagar). Pasarlo no vuelve atrás en silencio: se avisa junto al campo.
    function topeDe(el) {
        var tope = el ? parseFloat(el.getAttribute('data-monto-max')) : NaN;
        return tope > 0 ? tope : MONTO_MAX;
    }

    function textoTope(el) {
        return 'El importe máximo es $ ' + new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(topeDe(el)) + '.';
    }
    var NO_MONTO_NAME = /(porcentaje|tasa|descuento|margen|recargo|cuota|cantidad|stock|puntaje|limite|filtro|buscar)/i;

    function ruleOf(el) {
        if (!el || el.tagName !== 'INPUT') return null;
        var explicit = el.getAttribute('data-rule');
        if (explicit) return explicit === 'none' ? null : explicit;
        var type = (el.type || 'text').toLowerCase();
        if (type !== 'text' && type !== 'number' && type !== 'tel') return null;
        var name = (el.name || el.id || Object.keys(el.dataset).join(' ')) + '';
        if (name && MONTO_NAME.test(name) && !NO_MONTO_NAME.test(name) && el.getAttribute('data-money') !== 'off') {
            return 'monto';
        }
        return null;
    }

    function sanitizeNombre(value, maxWords, maxWord, conDigitos) {
        var v = String(value || '')
            .replace(conDigitos ? /[^\p{L}\p{M}\d\s'’.,()°\-]/gu : /[^\p{L}\p{M}\s'’.\-]/gu, '')
            .replace(conDigitos ? /^[\s'’.,()°\-]+/ : /^[\s'’.\-]+/, '')
            .replace(/\s{2,}/g, ' ');
        // Un tramo = letras seguidas (y digitos si se admiten); se recorta cada uno al maximo de letras por palabra.
        v = v.replace(conDigitos ? /[\p{L}\p{M}\d]+/gu : /[\p{L}\p{M}]+/gu, function (t) { return limitarLetras(t, maxWord); });
        var parts = v.split(' ');
        if (parts.length > maxWords) {
            // Un unico espacio final se tolera (el usuario esta por escribir); lo que siga se descarta.
            var soloEspacio = parts.length === maxWords + 1 && parts[maxWords] === '';
            if (!soloEspacio) v = parts.slice(0, maxWords).join(' ') + ' ';
        }
        return v;
    }

    function limitarLetras(token, max) {
        var count = 0, out = '';
        for (var i = 0; i < token.length; i++) {
            if (/[\p{M}\d]/u.test(token[i])) { out += token[i]; continue; }
            if (count >= max) break;
            count++;
            out += token[i];
        }
        return out;
    }

    function sanitizeTelefono(value) {
        return String(value || '').replace(/[^\d\s+().\-]/g, '').slice(0, TEL_MAX);
    }

    function sinSeparadores(value) {
        return String(value || '').replace(/[\s-]/g, '');
    }

    function sanitizeDni(value) {
        return String(value || '').replace(/\D/g, '').slice(0, DNI_MAX);
    }

    // Regla del tipo de documento elegido en el select data-tipo; null = no se filtra.
    function reglaDocumento(el) {
        var sel = el.getAttribute('data-tipo');
        var select = sel ? document.querySelector(sel) : null;
        var opcion = select && select.options ? select.options[select.selectedIndex] : null;
        var datos = opcion ? opcion.dataset : null;
        if (datos && datos.identNumerico) {
            return {
                numerico: datos.identNumerico === 'true',
                max: parseInt(datos.identMax, 10) || 20,
                ejemplo: datos.identEjemplo || '',
                patron: datos.identPatron || '',
                texto: (datos.identAbrev || 'El documento') + ': ' + (datos.identRegla || '') + '.'
            };
        }
        var tipo = String((sel ? (select || {}).value : 'DNI') || 'DNI').trim().toUpperCase();
        return tipo === '' || tipo === 'DNI' ? { numerico: true, max: DNI_MAX, ejemplo: '', patron: '', texto: '' } : null;
    }

    function sanitizeDocumento(value, regla) {
        var v = String(value || '');
        v = regla.numerico ? v.replace(/\D/g, '') : v.toUpperCase().replace(/[^A-Z0-9]/g, '');
        return v.slice(0, regla.max);
    }

    // maxlength, teclado y ejemplo según el tipo elegido: se recalculan al enfocar y al cambiar el tipo.
    function atributosDocumento(el) {
        var regla = reglaDocumento(el);
        // Es un identificador, no texto: sin corrector ni autocorrección.
        el.setAttribute('spellcheck', 'false');
        el.setAttribute('autocorrect', 'off');
        if (!regla) return;
        el.setAttribute('maxlength', String(regla.max));
        // Ayuda visible con la regla del tipo (data-ident-ayuda = id del texto), además del ejemplo del placeholder.
        var ayuda = el.getAttribute('data-ident-ayuda');
        var nodoAyuda = ayuda ? document.getElementById(ayuda) : null;
        if (nodoAyuda && regla.texto) nodoAyuda.textContent = regla.texto;
        el.setAttribute('inputmode', regla.numerico ? 'numeric' : 'text');
        el.setAttribute('autocapitalize', regla.numerico ? 'off' : 'characters');
        if (regla.ejemplo && el.hasAttribute('placeholder')) el.setAttribute('placeholder', 'Ej. ' + regla.ejemplo);
        if (el.hasAttribute('data-ident-pattern') && regla.patron) {
            el.setAttribute('pattern', regla.patron);
            // Con la regla ya escrita en la ayuda, el mensaje de formato de la página no la repite.
            if (!nodoAyuda) el.setAttribute('data-msg-formato', regla.texto);
        }
    }

    // Texto: digitos y un unico separador decimal (, o .), hasta 2 decimales, tope MONTO_MAX.
    // Valor numérico de un monto escrito en formato es-AR o anglosajón, o NaN. Con ambos separadores el último es el
    // decimal; con un solo tipo repetido es de miles ("1.234.567"); con uno solo y tres dígitos detrás ("1.500") es
    // ambiguo y se lee como miles (el mayor valor posible): el servidor lo rechaza con un mensaje claro (FIN-S-017).
    function montoANumero(v) {
        var tienePunto = v.indexOf('.') !== -1, tieneComa = v.indexOf(',') !== -1;
        var n;
        if (tienePunto && tieneComa) {
            var decimal = v.lastIndexOf(',') > v.lastIndexOf('.') ? ',' : '.';
            var miles = decimal === ',' ? /\./g : /,/g;
            n = v.replace(miles, '').replace(decimal, '.');
        } else if (tienePunto || tieneComa) {
            var sep = tienePunto ? '.' : ',';
            var partes = v.split(sep);
            var unico = partes.length === 2;
            var comoMiles = !unico || partes[1].length === 3;
            n = comoMiles ? partes.join('') : partes[0] + '.' + partes[1];
        } else {
            n = v;
        }
        return parseFloat(n);
    }

    // Antes el primer separador era siempre el decimal y se recortaba a 2 cifras: escribir "250.000" (miles con punto)
    // dejaba "250.00", un monto mil veces menor sin aviso. Ahora se conservan los separadores de miles y sólo se
    // recortan los decimales cuando de verdad lo son (un único separador con 1, 2 o más de 3 dígitos detrás, o la coma/
    // punto final cuando hay ambos tipos).
    function sanitizeMontoTexto(value, previo, tope) {
        var v = String(value || '').replace(/[^\d.,]/g, '');
        // Formato anglosajón con ambos separadores ("250,000.00"): el servidor lo lee con el MISMO contrato (el último es
        // el decimal), pero se lleva a es-AR acá para que lo escrito y lo guardado coincidan a simple vista.
        if (v.indexOf('.') !== -1 && v.indexOf(',') !== -1 && v.lastIndexOf('.') > v.lastIndexOf(',')) {
            v = v.replace(/,/g, '').replace('.', ',');
        }
        var ultimo = Math.max(v.lastIndexOf('.'), v.lastIndexOf(','));
        if (ultimo !== -1) {
            var cola = v.slice(ultimo + 1);
            var tienePunto = v.indexOf('.') !== -1, tieneComa = v.indexOf(',') !== -1;
            var sepUnico = !(tienePunto && tieneComa) && (v.match(/[.,]/g) || []).length === 1;
            var decimalSeguro = (tienePunto && tieneComa) || (sepUnico && cola.length !== 3);
            if (decimalSeguro && cola.length > 2) v = v.slice(0, ultimo + 1) + cola.slice(0, 2);
        }
        if (montoANumero(v) > (tope || MONTO_MAX)) return previo || '';
        return v;
    }

    // ── Montos en <input type="number"> ──
    // El navegador entrega un número, no lo tecleado: en "1.500.000" Chromium y WebKit ignoran el segundo punto (queda
    // 1.5) y en Firefox "9,500" llega como 9.5. Por eso se lleva aparte el texto tecleado (_irTexto) y se lee con el mismo
    // contrato que el servidor (DecimalParsingHelper): lo inequívoco se convierte ("9.500,50" es 9500.50) y lo ambiguo o
    // incompleto se deja a la vista, se avisa al salir del campo y no se envía. Nunca se recorta en silencio.
    var GECKO = !!(window.CSS && CSS.supports && CSS.supports('-moz-appearance', 'none'));
    var AMBIGUO = /^-?[1-9]\d{0,2}[.,]\d{3}$/;
    var MILES = /^-?[1-9]\d{0,2}([.,])\d{3}(?:\1\d{3})*$/;
    var MILES_Y_DECIMALES = /^(-?[1-9]\d{0,2}([.,])\d{3}(?:\2\d{3})*)(?!\2)[.,](\d*)$/;
    var avisos = 0;

    function esMontoNumber(el) {
        return !!el && el.type === 'number' && /^monto/.test(ruleOf(el) || '');
    }

    // Cantidades, porcentajes y enteros también pierden la coma decimal con el navegador en inglés.
    function admiteComa(el) {
        return !!el && el.type === 'number' && !el.readOnly && el.getAttribute('data-rule') !== 'none';
    }

    // Conserva el signo: sin él, "-9.500,50" dejaría de ser negativo.
    function soloDigitos(texto) {
        return texto.replace(/(?!^-)\D/g, '');
    }

    // Dos decimales, salvo que el campo declare un step más fino (precios en dólares).
    function decimalesDe(el) {
        var fraccion = (el.getAttribute('step') || '').split('.')[1];
        return Math.max(2, fraccion ? fraccion.length : 0);
    }

    // valor: lo que va en el.value; mal: no se puede guardar como está escrito.
    function leerMonto(texto, decimales) {
        var separadores = (texto.match(/[.,]/g) || []).length;
        if (!separadores) return { valor: texto, mal: false };
        if (separadores === 1) {
            var partes = texto.split(/[.,]/);
            var exceso = partes[1].slice(decimales);
            return {
                valor: partes[1] ? partes[0] + '.' + partes[1] : partes[0],
                mal: AMBIGUO.test(texto) || (exceso !== '' && (Number(partes[0]) > 0 || Number(exceso) > 0))
            };
        }
        var conDecimales = MILES_Y_DECIMALES.exec(texto);
        if (conDecimales) {
            return {
                valor: soloDigitos(conDecimales[1]) + (conDecimales[3] ? '.' + conDecimales[3] : ''),
                mal: conDecimales[3].length > decimales
            };
        }
        return { valor: soloDigitos(texto), mal: !MILES.test(texto) };
    }

    // Cantidad pegada o arrastrada con dos o más separadores: con los dos, el último es el decimal ("1.500,50" y "1,500.50"
    // son 1500.50); uno solo repetido en grupos de tres es de miles ("1.500.000"). Sin tope de decimales: la precisión la
    // valida el paso del campo o el servidor. null: no se entiende.
    function leerCantidad(texto) {
        var conDecimales = MILES_Y_DECIMALES.exec(texto);
        if (conDecimales) return soloDigitos(conDecimales[1]) + (conDecimales[3] ? '.' + conDecimales[3] : '');
        return MILES.test(texto) ? soloDigitos(texto) : null;
    }

    // El campo queda como estaba: se avisa hasta que se escriba otra cosa.
    function rechazarCantidad(el, texto) {
        el._irMal = true;
        el._irTexto = texto;
        el._irRechazado = true;
        avisar(el);
    }

    // ¿El texto reconstruido es lo que el navegador dice tener? Firefox normaliza la coma decimal ("9,500" es 9.5).
    function coincide(texto, valor, decimales) {
        var leido = leerMonto(texto, decimales).valor;
        return leido === valor ||
            (GECKO && texto.indexOf(',') !== -1 && Number(valor) !== 0 && Number(leido) === Number(valor));
    }

    // Aplica la tecla al texto anterior buscando la posición que da el valor del navegador (en number no se puede leer el
    // cursor). Si ninguna coincide vale lo que informa el navegador.
    function reconstruir(antes, e, valor, decimales) {
        var i, candidato;
        var dato = reponiendoComa ? ',' : e.data;
        if (e.inputType === 'insertText' && /^[\d.,]$/.test(dato || '')) {
            if (valor === '' && /[.,]/.test(dato)) return antes + dato;
            for (i = antes.length; i >= 0; i--) {
                candidato = antes.slice(0, i) + dato + antes.slice(i);
                if (coincide(candidato, valor, decimales)) return candidato;
            }
        } else if (/^deleteContent(Back|For)ward$/.test(e.inputType || '') && (antes.match(/[.,]/g) || []).length < 2) {
            for (i = antes.length - 1; i >= 0; i--) {
                candidato = antes.slice(0, i) + antes.slice(i + 1);
                if (coincide(candidato, valor, decimales)) return candidato;
            }
        }
        return valor;
    }

    function textoDe(el) {
        return el._irTexto != null && el.value === el._irPrev ? el._irTexto : el.value;
    }

    // El navegador no dispara "change" por un valor puesto desde acá: se recuerda para dispararlo al salir del campo.
    function ponerValor(el, valor) {
        if (el.value === valor) return;
        el.value = valor;
        el._irCambio = true;
    }

    function escribirMonto(el, texto) {
        ponerValor(el, leerMonto(texto, decimalesDe(el)).valor);
        el._irEscrito = texto;
        el.dispatchEvent(new Event('input', { bubbles: true }));
    }

    function onInputMontoNumber(el, e) {
        var decimales = decimalesDe(el);
        var previo = el._irPrev != null ? el._irPrev : '';
        var propio = el._irEscrito;
        var antes = el._irDecimal || el._irTexto == null ? previo : el._irTexto;
        var texto = propio != null ? propio : (e.isTrusted ? reconstruir(antes, e, el.value, decimales) : el.value);
        el._irEscrito = null;

        var n = parseFloat(el.value);
        var partes = texto.split(/[.,]/);
        var sobran = e.isTrusted && /^insert/.test(e.inputType || '') && partes.length === 2 &&
            partes[1].length > Math.max(3, decimales);
        var sobreTope = ruleOf(el) === 'monto' && n > topeDe(el);
        if (sobran || sobreTope || (ruleOf(el) === 'monto' && n < 0)) {
            ponerValor(el, previo);
            texto = propio != null ? previo : antes;
        }
        el._irTope = sobreTope;
        el._irTexto = texto;
        // "9.500," deja 9500 a la vista: el próximo dígito ya es decimal.
        el._irDecimal = propio != null && /[.,]$/.test(texto) && !leerMonto(texto, decimales).mal;
        // Un valor puesto por un programa es un número, no un texto con separadores: no puede ser ambiguo.
        el._irMal = (e.isTrusted || propio != null) && leerMonto(texto, decimales).mal;
        if (el._irTope && !el._irMal) avisar(el);
        else if (!el._irMal) quitarAviso(el);
        else if (el._irAviso) avisar(el);
    }

    // Un segundo separador confirma que el primero era de miles; después de "9.500," el dígito que sigue es decimal.
    function teclaMonto(e, tecla) {
        var el = e.target;
        if (!/^[\d.,]$/.test(tecla || '') || !esMontoNumber(el) || el.readOnly) return;
        var texto = textoDe(el);
        var miles = MILES.exec(texto);
        if (/\d/.test(tecla) ? !(el._irDecimal && el.value === el._irPrev) : !miles) return;
        e.preventDefault();
        escribirMonto(el, /\d/.test(tecla) || tecla === miles[1] ? texto + tecla : soloDigitos(texto) + tecla);
    }

    // Con el navegador en inglés Chromium y WebKit descartan la coma sin decirlo: "9500,50" quedaría en 950050 y "-3,5" en
    // -35. Antes de la tecla siguiente se escribe en el mismo lugar un punto, que sí aceptan; como texto tecleado sigue siendo
    // coma. Lo inserta el navegador donde está el cursor: sirve con signo, en el medio y sobre lo seleccionado.
    var comaSinEntrar = null;
    var reponiendoComa = false;
    function reponerComa() {
        var el = comaSinEntrar;
        comaSinEntrar = null;
        if (!el || document.activeElement !== el) return;
        reponiendoComa = true;
        document.execCommand('insertText', false, '.');
        reponiendoComa = false;
    }

    // Hacen falta los dos: los teclados de Android no informan la tecla en keydown y WebKit avisa con data vacío que
    // descarta un separador.
    var ultimaTecla = '';
    document.addEventListener('keydown', function (e) {
        reponerComa();
        ultimaTecla = e.key;
        if (!e.ctrlKey && !e.metaKey && !e.altKey) teclaMonto(e, e.key);
    }, true);
    document.addEventListener('beforeinput', function (e) {
        var el = e.target;
        if (e.inputType !== 'insertText' || reponiendoComa) return;
        reponerComa();
        teclaMonto(e, e.data);
        var descartada = e.data === '' && ultimaTecla === ',';
        if ((e.data === ',' || descartada) && !e.defaultPrevented && admiteComa(el)) {
            comaSinEntrar = el;
            window.setTimeout(reponerComa, 0);
        }
    }, true);
    // Con data vacío la coma no entró: WebKit, o Chromium cuando la tecla reemplazó lo seleccionado.
    document.addEventListener('input', function (e) {
        if (e.data !== '') comaSinEntrar = null;
        var el = e.target;
        if (el && el._irRechazado) {
            el._irRechazado = false;
            el._irMal = false;
            el._irTexto = null;
            quitarAviso(el);
        }
    }, true);

    // Pegado desde una planilla o un comprobante ("$ 9.500,50"): el navegador perdería los separadores.
    document.addEventListener('paste', function (e) {
        var el = e.target;
        if (!admiteComa(el) || !e.clipboardData) return;
        var texto = e.clipboardData.getData('text');
        if (!esMontoNumber(el)) {
            if (/^[^.,]*,[^.,]*$/.test(texto)) {
                e.preventDefault();
                // Firefox ya entiende la coma: con el punto "1,500" quedaría escrito 1.500 y no 1.5.
                texto = texto.trim();
                document.execCommand('insertText', false, GECKO ? texto : texto.replace(',', '.'));
                return;
            }
            // "1.500,50": Chromium y WebKit en inglés dejarían 1.5005 y Firefox lo vaciaría.
            texto = texto.trim();
            if ((texto.match(/[.,]/g) || []).length < 2) return;
            e.preventDefault();
            var cantidad = leerCantidad(texto);
            if (cantidad == null) rechazarCantidad(el, texto);
            else document.execCommand('insertText', false, cantidad);
            return;
        }
        texto = texto.replace(/\s|ARS|USD|U\$S|US\$|\$/gi, '');
        if (!/^-?\d[\d.,]*$/.test(texto) || !/[.,]/.test(texto)) return;
        e.preventDefault();
        escribirMonto(el, texto);
    }, true);

    // Texto arrastrado a una cantidad: el navegador lo trata como el pegado ("1.500,50" quedaría 1.5005). Reemplaza el valor.
    // Un importe no pasa por acá: lo arrastrado se lee y se avisa como lo tecleado.
    document.addEventListener('drop', function (e) {
        var el = e.target;
        if (!admiteComa(el) || esMontoNumber(el) || !e.dataTransfer) return;
        var texto = (e.dataTransfer.getData('text') || '').trim();
        var separadores = (texto.match(/[.,]/g) || []).length;
        if (!separadores || (separadores === 1 && texto.indexOf(',') === -1)) return;
        e.preventDefault();
        el.focus();
        // Una coma sola necesita al menos un dígito: "," o "-," dejarían el campo vacío.
        var cantidad = separadores === 1 ? (/^-?(\d+,\d*|,\d+)$/.test(texto) ? texto.replace(',', '.') : null) : leerCantidad(texto);
        if (cantidad == null) {
            rechazarCantidad(el, texto);
            return;
        }
        ponerValor(el, cantidad);
        el.dispatchEvent(new Event('input', { bubbles: true }));
    }, true);

    function sinCorregir(el) {
        return esMontoNumber(el) && !el.disabled && !el.readOnly &&
            ((el._irMal && el.value === el._irPrev) || el.validity.badInput);
    }

    // Para las pantallas que redibujan sus campos: el que está sin corregir se conserva (ver el carrito del Cotizador).
    window.montoSinCorregir = sinCorregir;

    function visible(el) {
        return el.getClientRects().length > 0;
    }

    function pendiente(el) {
        return sinCorregir(el) && visible(el);
    }

    // Dentro de un plegable cerrado el navegador puede informar medidas aunque no se vea.
    function pendienteALaVista(el) {
        return visible(el) && !el.closest('details:not([open])');
    }

    // El importe sin corregir puede haber quedado oculto, él o lo que lo contiene (pestaña, plegable): se abre para mostrar el aviso.
    function traerALaVista(el) {
        for (var plegable; (plegable = el.closest('details:not([open])'));) plegable.open = true;
        for (var zona = el; zona && !visible(zona); zona = zona.parentElement) {
            var boton = zona.id && document.querySelector('button[aria-controls="' + zona.id + '"], button[data-target="' + zona.id + '"]');
            if (boton) boton.click();
        }
    }

    function mensajeMonto(el) {
        if (el._irTope && !el._irMal) return textoTope(el);
        var texto = el._irMal ? el._irTexto : '';
        if (AMBIGUO.test(texto)) {
            var partes = texto.split(/[.,]/);
            var decimal = decimalesDe(el) > 2 ? partes[1] + '0' : partes[1].slice(0, 2);
            return '"' + texto + '" es ambiguo: escribí ' + partes.join('') + ' si son miles, o ' + partes[0] + ',' + decimal + ' si son decimales.';
        }
        var que = /cantidad/i.test(el.name) ? 'cantidad' : esMontoNumber(el) ? 'importe' : 'número';
        return (texto ? '"' + texto + '" no se entiende como ' + que + '. ' : '') +
            'Escribí ' + (que === 'cantidad' ? 'la ' : 'el ') + que + ' sin separador de miles, por ejemplo 1500 o 1500,50.';
    }

    function describir(el, id, agregar) {
        var ids = (el.getAttribute('aria-describedby') || '').split(/\s+/).filter(function (x) { return x && x !== id; });
        if (agregar) ids.push(id);
        if (ids.length) el.setAttribute('aria-describedby', ids.join(' '));
        else el.removeAttribute('aria-describedby');
    }

    function avisar(el) {
        var aviso = el._irAviso;
        if (!aviso) {
            aviso = el._irAviso = document.createElement('span');
            aviso.id = 'monto-aviso-' + (++avisos);
            // A la escala de las ayudas y en el rojo de 7:1 (antes, 13 px en un rojo de 4,5:1).
            aviso.className = 'block erp-campo__error';
            aviso.setAttribute('role', 'alert');
            // Debajo del campo: se sale de los envoltorios que sólo le agregan el símbolo ($, US$).
            var caja = el;
            while (caja.parentElement && caja.parentElement.matches('.relative, .field-money, .cfg-afijo, .suffix, .flex:not(.flex-col):not(label)') &&
                caja.parentElement.querySelectorAll('input:not([type="hidden"]), select, textarea').length === 1) caja = caja.parentElement;
            caja.insertAdjacentElement('afterend', aviso);
        }
        var mensaje = mensajeMonto(el);
        if (aviso.textContent !== mensaje) aviso.textContent = mensaje;
        // border-red-500 además de aria-invalid: jQuery Validate reescribe aria-invalid con sus propias reglas. Lo que
        // pasa el tope no queda escrito (el campo conserva su valor válido): se avisa, pero el campo no queda inválido.
        var invalido = !!el._irMal;
        el.classList.toggle('border-red-500', invalido);
        if (invalido) el.setAttribute('aria-invalid', 'true');
        else el.removeAttribute('aria-invalid');
        describir(el, aviso.id, true);
    }

    // Si el campo pierde el foco porque se está pulsando un botón, el aviso espera a que termine el clic: al aparecer
    // correría el botón y el clic se perdería.
    var pulsando = false;
    document.addEventListener('mousedown', function () { pulsando = true; }, true);
    document.addEventListener('mouseup', function () { pulsando = false; }, true);

    function avisarAlSalir(el) {
        if (!pendiente(el)) return;
        if (!pulsando) { avisar(el); return; }
        document.addEventListener('mouseup', function () {
            window.setTimeout(function () { if (pendiente(el)) avisar(el); }, 0);
        }, { capture: true, once: true });
    }

    function quitarAviso(el) {
        if (!el._irAviso) return;
        describir(el, el._irAviso.id, false);
        el._irAviso.remove();
        el._irAviso = null;
        el._irTope = false;
        el.classList.remove('border-red-500');
        el.removeAttribute('aria-invalid');
    }

    // ¿Queda algún importe sin corregir? Los avisa y lleva el foco al primero.
    function reclamar(campos) {
        var sinVer = Array.prototype.filter.call(campos, sinCorregir);
        if (sinVer.length && !sinVer.some(pendienteALaVista)) traerALaVista(sinVer[0]);
        var malos = sinVer.filter(visible);
        if (!malos.length) return false;
        malos.forEach(avisar);
        malos[0].focus();
        // El aviso va debajo del campo: que también quede a la vista (una barra fija al pie lo puede tapar).
        if (malos[0]._irAviso) malos[0]._irAviso.scrollIntoView({ block: 'nearest' });
        return true;
    }

    // Para las pantallas que guardan por JS desde más de un control: se llama justo antes de enviar.
    window.reclamarMontosSinCorregir = function (zona) { return reclamar(zona.querySelectorAll('input')); };

    function frenar(e, campos) {
        if (!reclamar(campos)) return;
        e.preventDefault();
        e.stopImmediatePropagation();
    }

    // En window y en captura: antes que las confirmaciones, el anti doble envío y los envíos por fetch de cada pantalla.
    window.addEventListener('submit', function (e) {
        if (!(e.submitter && e.submitter.formNoValidate)) frenar(e, e.target.elements);
    }, true);
    window.addEventListener('click', function (e) {
        var boton = e.target.closest && e.target.closest('[data-exige-montos], button, input');
        if (!boton) return;
        // El botón de envío también se mira acá: si la validación del navegador corta antes, no hay submit y, con el campo
        // en otra pestaña, no se ve por qué.
        if (boton.type === 'submit' && boton.form && !boton.formNoValidate) { frenar(e, boton.form.elements); return; }
        var zona = boton.hasAttribute('data-exige-montos') && document.querySelector(boton.getAttribute('data-exige-montos'));
        if (zona) frenar(e, zona.matches('input') ? [zona] : zona.querySelectorAll('input'));
    }, true);

    document.addEventListener('reset', function (e) {
        Array.prototype.forEach.call(e.target.elements, function (el) {
            el._irMal = false;
            quitarAviso(el);
        });
    }, true);

    function apply(el, value) {
        if (el.value === value) return;
        var pos = null;
        try { pos = el.selectionStart; } catch (e) { pos = null; }
        var diff = el.value.length - value.length;
        el.value = value;
        if (pos != null) {
            try { el.setSelectionRange(Math.max(0, pos - diff), Math.max(0, pos - diff)); } catch (e) { /* tipo sin seleccion */ }
        }
    }

    function onInput(e) {
        var el = e.target;
        var rule = ruleOf(el);
        if (!rule) return;

        if (rule === 'nombre' || rule === 'lugar') {
            var words = parseInt(el.getAttribute('data-max-words'), 10) || NOMBRE_MAX_PALABRAS;
            var maxWord = parseInt(el.getAttribute('data-max-word'), 10) || NOMBRE_MAX_PALABRA;
            apply(el, sanitizeNombre(el.value, words, maxWord, rule === 'lugar'));
        } else if (rule === 'dni') {
            apply(el, sanitizeDni(el.value));
        } else if (rule === 'documento') {
            var regla = reglaDocumento(el);
            if (regla) apply(el, sanitizeDocumento(el.value, regla));
        } else if (rule === 'telefono') {
            apply(el, sanitizeTelefono(el.value));
        } else if (rule === 'codigo-area' || rule === 'telefono-cliente') {
            apply(el, sinSeparadores(el.value));
        } else if (/^monto/.test(rule)) {
            if (el.type === 'number') {
                onInputMontoNumber(el, e);
            } else {
                var limpio = sanitizeMontoTexto(el.value, el._irPrev, topeDe(el));
                var pasoTope = rule === 'monto' && limpio !== el.value && montoANumero(el.value.replace(/[^\d.,]/g, '')) > topeDe(el);
                apply(el, limpio);
                el._irTope = pasoTope;
                if (pasoTope) avisar(el);
                else if (el._irAviso && !el._irMal) quitarAviso(el);
            }
            el._irPrev = el.value;
        }
    }

    // Atributos estaticos utiles (maxlength, inputmode, min/max) al enfocar: cubre inputs dinamicos.
    function onFocusIn(e) {
        var el = e.target;
        var rule = ruleOf(el);
        // El tipo de documento puede cambiar entre un foco y otro: sus atributos se recalculan siempre.
        if (rule === 'documento') atributosDocumento(el);
        if (!rule || el._irReady) return;
        el._irReady = true;
        if (rule === 'nombre' || rule === 'lugar') {
            el.setAttribute('autocapitalize', 'words');
        } else if (rule === 'dni') {
            el.setAttribute('maxlength', String(DNI_MAX));
            el.setAttribute('inputmode', 'numeric');
        } else if (rule === 'telefono') {
            el.setAttribute('maxlength', String(TEL_MAX));
            el.setAttribute('inputmode', 'tel');
        } else if (rule === 'codigo-area' || rule === 'telefono-cliente') {
            // Sin maxlength: el navegador cortaría lo pegado sin avisar. El largo lo avisa la validación.
            el.setAttribute('inputmode', 'numeric');
        } else if (rule === 'monto') {
            el.setAttribute('inputmode', 'decimal');
            if (el.type === 'number') {
                // Un tope menor declarado por la pantalla (el saldo, por ejemplo) se respeta.
                var tope = topeDe(el);
                if (!(parseFloat(el.getAttribute('max')) <= tope)) el.setAttribute('max', String(tope));
                if (el.getAttribute('min') == null) el.setAttribute('min', '0');
            }
        }
        el._irPrev = el.value;
    }

    // En montos numericos no tienen sentido el signo ni la notacion cientifica.
    document.addEventListener('keydown', function (e) {
        var el = e.target;
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        if (ruleOf(el) === 'monto' && el.type === 'number' && /^[-+eE]$/.test(e.key)) e.preventDefault();
    }, true);

    document.addEventListener('change', function (e) {
        if (e.isTrusted) e.target._irCambio = false;
        // Al cambiar el tipo de documento, el número que lo sigue toma la regla del tipo nuevo (sin tocar lo escrito:
        // lo que no cumpla lo marca el servidor o se corrige al seguir escribiendo).
        var select = e.target;
        if (!select || select.tagName !== 'SELECT' || !select.id) return;
        document.querySelectorAll('input[data-rule="documento"][data-tipo]').forEach(function (el) {
            if (document.querySelector(el.getAttribute('data-tipo')) === select) atributosDocumento(el);
        });
    }, true);

    // «Descartar» (type="reset") vuelve el tipo al guardado sin disparar change: la regla se recalcula después del reset.
    document.addEventListener('reset', function (e) {
        var form = e.target;
        if (!form || !form.querySelectorAll) return;
        setTimeout(function () {
            form.querySelectorAll('input[data-rule="documento"][data-tipo]').forEach(atributosDocumento);
        }, 0);
    }, true);

    // Al salir del campo se avisa el monto que no se puede guardar y se quitan espacios sobrantes en los nombres.
    document.addEventListener('focusout', function (e) {
        var el = e.target;
        var r = ruleOf(el);
        avisarAlSalir(el);
        if (el._irCambio) {
            el._irCambio = false;
            el.dispatchEvent(new Event('change', { bubbles: true }));
        }
        if ((r === 'nombre' || r === 'lugar') && el.value !== el.value.trim()) {
            el.value = el.value.trim();
            el.dispatchEvent(new Event('change', { bubbles: true }));
        }
    }, true);

    document.addEventListener('input', onInput, true);
    document.addEventListener('focusin', onFocusIn, true);
})();
