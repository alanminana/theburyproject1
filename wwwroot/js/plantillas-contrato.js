/* ============================================================
   Plantillas de contrato — Crear/Editar (progressive enhancement)
   El formulario funciona sin este JS: secciones a la vista, validación
   server + jQuery unobtrusive, paleta como referencia de variables.
   Acá se agregan: insertar variable en cursor, preview en vivo,
   buscar y copiar variables. Los cambios sin guardar y «Descartar»
   son de configuracion-general.js (avisa con «cfg:restablecido»).
   ============================================================ */
(function () {
  "use strict";

  // WebKit, al enfocar, desplaza lo justo y deja el texto del error debajo del borde: se centra el campo.
  function mostrarRechazo(el) {
    if (!el) return;
    el.focus();
    el.scrollIntoView({ block: "center" });
  }
  // Rechazo en el navegador: jquery-validate enfoca el campo, pero puede quedar tapado por el encabezado fijo.
  function alRechazarEnvio(f) {
    f.addEventListener("submit", function (e) {
      setTimeout(function () {
        if (e.defaultPrevented) mostrarRechazo(f.querySelector(".input-validation-error"));
      }, 0);
    });
  }

  var module = document.querySelector(".pl-module");
  var form = document.getElementById("pl-form");
  if (!module) return;
  if (!form) {
    // Configuración de contrato: si el servidor rechazó el guardado, el foco va al primer campo con error o, si es general, al aviso.
    var rechazo = module.querySelector("form .input-validation-error") || module.querySelector("form .alert-erp-error");
    mostrarRechazo(rechazo);
    module.querySelectorAll("form").forEach(function (f) { alRechazarEnvio(f); });
    return; // el resto es sólo de CreateEdit
  }

  module.classList.add("pl-has-js");

  /* ---------- editores ---------- */
  var editors = {};
  document.querySelectorAll("[data-editor]").forEach(function (ta) {
    editors[ta.getAttribute("data-editor")] = ta;
  });
  var activeName = "TextoContrato";
  var activeEditor = editors.TextoContrato || null;

  Object.keys(editors).forEach(function (name) {
    var ta = editors[name];
    // La vista previa muestra el documento que se está escribiendo.
    ta.addEventListener("focus", function () {
      activeName = name;
      activeEditor = ta;
      setPreviewTab(name === "TextoPagare" ? "pagare" : "contrato");
    });
    ta.addEventListener("input", function () { updateCount(name); renderPreview(); });
  });

  /* ---------- sample data ---------- */
  var SAMPLE = {};
  try {
    var raw = document.getElementById("pl-sample-data");
    if (raw) SAMPLE = JSON.parse(raw.textContent);
  } catch (e) { SAMPLE = {}; }

  /* ---------- preview tabs ---------- */
  var previewTab = "contrato";
  var pTabs = Array.prototype.slice.call(document.querySelectorAll(".pl-paper-tab"));
  function setPreviewTab(name) {
    previewTab = name;
    pTabs.forEach(function (t) { t.setAttribute("aria-pressed", String(t.getAttribute("data-ptab") === name)); });
    renderPreview();
  }
  pTabs.forEach(function (t) {
    t.addEventListener("click", function () { setPreviewTab(t.getAttribute("data-ptab")); });
  });
  var fillChk = document.getElementById("pl-prev-fill");
  if (fillChk) fillChk.addEventListener("change", renderPreview);

  /* El vendedor de la vista previa es el de la plantilla: lo escrito en «Datos del vendedor» reemplaza al ejemplo. */
  var VENDEDOR = { NombreVendedor: "VENDEDOR_NOMBRE", DomicilioVendedor: "VENDEDOR_DOMICILIO", DniVendedor: "VENDEDOR_DNI", CuitVendedor: "VENDEDOR_CUIT" };
  Object.keys(VENDEDOR).forEach(function (campo) {
    var input = document.getElementById(campo);
    if (input) input.addEventListener("input", renderPreview);
  });
  function valorEjemplo(key) {
    var campo = Object.keys(VENDEDOR).filter(function (c) { return VENDEDOR[c] === key; })[0];
    var input = campo && document.getElementById(campo);
    return input && input.value.trim() ? input.value.trim() : SAMPLE[key];
  }

  /* ---------- contador de caracteres ---------- */
  function updateCount(name) {
    var el = document.querySelector('[data-count="' + name + '"]');
    var ta = editors[name];
    if (el && ta) el.textContent = ta.value.length + " caracteres";
  }

  /* ---------- insertar token en cursor ---------- */
  function insertToken(token, targetName) {
    // Va al editor indicado o, si no, al último usado; al enfocarlo queda a la vista.
    var ta = editors[targetName || activeName] || activeEditor || editors.TextoContrato;
    if (!ta) return;
    var start = typeof ta.selectionStart === "number" ? ta.selectionStart : ta.value.length;
    var end = typeof ta.selectionEnd === "number" ? ta.selectionEnd : ta.value.length;
    ta.value = ta.value.slice(0, start) + token + ta.value.slice(end);
    var pos = start + token.length;
    ta.focus();
    try { ta.setSelectionRange(pos, pos); } catch (e) { /* noop */ }
    // Como si se hubiera tecleado: cuenta, vista previa y aviso de cambios sin guardar.
    ta.dispatchEvent(new Event("input", { bubbles: true }));
  }

  // botones "Insertar:" de cada editor
  document.querySelectorAll(".pl-ins-btn[data-insert]").forEach(function (b) {
    b.addEventListener("click", function () {
      insertToken(b.getAttribute("data-insert"), b.getAttribute("data-target"));
    });
  });

  /* ---------- paleta: insertar + copiar ---------- */
  document.querySelectorAll(".pl-var-item[data-token]").forEach(function (item) {
    item.addEventListener("click", function () {
      var token = item.getAttribute("data-token");
      insertToken(token, null);
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(token).catch(function () {});
      }
      toast("Insertada y copiada: " + token);
    });
  });

  /* ---------- buscar variables ---------- */
  var search = document.getElementById("pl-var-search");
  var varCount = document.getElementById("pl-var-count");
  var varEmpty = document.getElementById("pl-var-empty");
  function filtrar() {
    var q = (search.value || "").trim().toLowerCase();
    var shown = 0;
    document.querySelectorAll(".pl-var-group").forEach(function (group) {
      var gShown = 0;
      group.querySelectorAll(".pl-var-item").forEach(function (it) {
        var hay = (it.getAttribute("data-search") || "").toLowerCase();
        var hit = !q || hay.indexOf(q) !== -1;
        it.style.display = hit ? "" : "none";
        it.classList.toggle("is-hit", !!q && hit);
        if (hit) { gShown++; shown++; }
      });
      group.style.display = gShown ? "" : "none";
    });
    if (varCount) varCount.textContent = shown;
    if (varEmpty) varEmpty.hidden = shown > 0;
  }
  if (search) {
    // El buscador está dentro del formulario: Enter no debe guardar la plantilla.
    search.addEventListener("keydown", function (e) {
      if (e.key === "Enter") e.preventDefault();
    });
    search.addEventListener("input", filtrar);
  }

  /* ---------- preview en vivo ----------
     Seguridad: todo el texto del editor se escapa con esc() antes de
     inyectarse; sólo se envuelven en <span> los tokens {{[A-Z0-9_]+}}.
     No hay paso de HTML crudo del usuario al DOM. */
  var paperBody = document.getElementById("pl-paper-body");
  var TOKEN_RE = /\{\{([A-Z0-9_]+)\}\}/g;

  function esc(s) {
    return String(s).replace(/[&<>"]/g, function (c) {
      return ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c];
    });
  }

  function renderPreview() {
    if (!paperBody) return;
    var ta = editors[previewTab === "pagare" ? "TextoPagare" : "TextoContrato"];
    var text = ta ? ta.value : "";
    if (!text.trim()) {
      paperBody.className = "pl-paper is-empty";
      paperBody.textContent = "La vista previa del documento aparece acá a medida que escribís, con las variables resaltadas.";
      return;
    }
    var fill = !fillChk || fillChk.checked;
    var html = esc(text).replace(TOKEN_RE, function (m, key) {
      if (Object.prototype.hasOwnProperty.call(SAMPLE, key)) {
        return '<span class="tok">' + (fill ? esc(valorEjemplo(key)) : esc(m)) + "</span>";
      }
      return '<span class="tok-miss">' + esc(m) + "</span>";
    });
    paperBody.className = "pl-paper";
    paperBody.innerHTML = html;
  }

  /* ---------- toast ---------- */
  var toastEl = document.getElementById("pl-toast");
  var toastMsg = document.getElementById("pl-toast-msg");
  var toastTimer;
  function toast(msg) {
    if (!toastEl) return;
    if (toastMsg) toastMsg.textContent = msg;
    toastEl.classList.add("is-open");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { toastEl.classList.remove("is-open"); }, 2000);
  }

  // Tras submit (validación cliente) el campo con el primer error queda a la vista.
  alRechazarEnvio(form);

  // «Descartar» devolvió los textos y el buscador a lo guardado: se vuelven a contar y a dibujar.
  form.addEventListener("cfg:restablecido", function () {
    Object.keys(editors).forEach(updateCount);
    if (search) filtrar();
    renderPreview();
  });

  /* ---------- init ---------- */
  Object.keys(editors).forEach(updateCount);
  // si el server re-renderizó con errores, el primer campo con error queda enfocado y a la vista
  mostrarRechazo(form.querySelector(".input-validation-error"));
  renderPreview();
})();
