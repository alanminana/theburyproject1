// Login (Areas/Identity): mostrar u ocultar la contraseña y foco inicial.
(function () {
    'use strict';
    const boton = document.getElementById('btn-toggle-pwd');
    const clave = document.getElementById('input-password');
    const ojo = document.getElementById('pwd-eye');
    boton?.addEventListener('click', () => {
        const oculta = clave.type === 'password';
        clave.type = oculta ? 'text' : 'password';
        ojo.textContent = oculta ? 'visibility_off' : 'visibility';
        boton.setAttribute('aria-label', oculta ? 'Ocultar contraseña' : 'Mostrar contraseña');
    });

    // Foco inicial: primer campo inválido; tras credenciales incorrectas, la contraseña (el usuario se
    // conserva). En carga limpia sólo con puntero fino, para no abrir el teclado en mobile.
    const invalido = document.querySelector('[aria-invalid="true"]');
    let destino = invalido || (document.getElementById('login-error') ? clave : null);
    if (!destino && window.matchMedia('(pointer: fine)').matches) {
        destino = document.getElementById('Input_UserName') || document.getElementById('Input_NombreCompleto');
    }
    destino?.focus();
    // focus() desplaza lo mínimo: en un teléfono el campo quedaba en el borde y su mensaje, afuera.
    invalido?.scrollIntoView({ block: 'center' });
})();
