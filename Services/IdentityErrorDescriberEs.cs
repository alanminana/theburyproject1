using Microsoft.AspNetCore.Identity;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Textos en español de los errores de Identity. Sin esto, <c>UserManager</c> y <c>RoleManager</c> devuelven descripciones en
    /// inglés («Optimistic concurrency failure, object has been modified.») que Usuarios, Seguridad y la auditoría muestran tal cual.
    /// Cada error conserva su <see cref="IdentityError.Code"/>: el código sigue diferenciando los casos (p. ej. ConcurrencyFailure).
    /// Los requisitos de contraseña usan los mismos textos que la validación previa de <c>UsuariosController</c>.
    /// </summary>
    public sealed class IdentityErrorDescriberEs : IdentityErrorDescriber
    {
        private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

        public override IdentityError DefaultError() =>
            Error(nameof(DefaultError), "Ocurrió un error inesperado. Intentá de nuevo.");

        public override IdentityError ConcurrencyFailure() =>
            Error(nameof(ConcurrencyFailure),
                "No se guardó el cambio: otra operación modificó el mismo registro al mismo tiempo. Recargá la página y revisá los datos antes de reintentar.");

        public override IdentityError PasswordMismatch() =>
            Error(nameof(PasswordMismatch), "La contraseña es incorrecta.");

        public override IdentityError InvalidToken() =>
            Error(nameof(InvalidToken), "El código de verificación no es válido o ya venció.");

        public override IdentityError RecoveryCodeRedemptionFailed() =>
            Error(nameof(RecoveryCodeRedemptionFailed), "El código de recuperación no es válido.");

        public override IdentityError LoginAlreadyAssociated() =>
            Error(nameof(LoginAlreadyAssociated), "Ese inicio de sesión ya está asociado a otro usuario.");

        public override IdentityError InvalidUserName(string? userName) =>
            Error(nameof(InvalidUserName), $"El nombre de usuario «{userName}» tiene caracteres no permitidos.");

        public override IdentityError InvalidEmail(string? email) =>
            Error(nameof(InvalidEmail), $"El email «{email}» no es válido.");

        public override IdentityError DuplicateUserName(string userName) =>
            Error(nameof(DuplicateUserName), $"Ya existe un usuario con el nombre «{userName}».");

        public override IdentityError DuplicateEmail(string email) =>
            Error(nameof(DuplicateEmail), $"Ya existe un usuario con el email «{email}».");

        public override IdentityError InvalidRoleName(string? role) =>
            Error(nameof(InvalidRoleName), $"El nombre de rol «{role}» no es válido.");

        public override IdentityError DuplicateRoleName(string role) =>
            Error(nameof(DuplicateRoleName), $"Ya existe un rol con el nombre «{role}».");

        public override IdentityError UserAlreadyHasPassword() =>
            Error(nameof(UserAlreadyHasPassword), "El usuario ya tiene una contraseña.");

        public override IdentityError UserLockoutNotEnabled() =>
            Error(nameof(UserLockoutNotEnabled), "El bloqueo no está habilitado para este usuario.");

        public override IdentityError UserAlreadyInRole(string role) =>
            Error(nameof(UserAlreadyInRole), $"El usuario ya tiene el rol «{role}».");

        public override IdentityError UserNotInRole(string role) =>
            Error(nameof(UserNotInRole), $"El usuario no tiene el rol «{role}».");

        public override IdentityError PasswordTooShort(int length) =>
            Error(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");

        public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
            Error(nameof(PasswordRequiresUniqueChars), $"La contraseña debe tener al menos {uniqueChars} caracteres distintos.");

        public override IdentityError PasswordRequiresNonAlphanumeric() =>
            Error(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe incluir al menos un símbolo.");

        public override IdentityError PasswordRequiresDigit() =>
            Error(nameof(PasswordRequiresDigit), "La contraseña debe incluir al menos un número.");

        public override IdentityError PasswordRequiresLower() =>
            Error(nameof(PasswordRequiresLower), "La contraseña debe incluir al menos una letra minúscula.");

        public override IdentityError PasswordRequiresUpper() =>
            Error(nameof(PasswordRequiresUpper), "La contraseña debe incluir al menos una letra mayúscula.");
    }
}
