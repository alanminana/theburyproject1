using System.Linq;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Arma y desarma el CUIL/CUIT del cliente en sus tres partes visibles: prefijo (2),
    /// DNI central (8, no editable) y dígito verificador (1). El DNI es la autoridad y
    /// proviene siempre del número de documento del cliente.
    /// Reglas de negocio acordadas: el CUIL se muestra parcialmente editable como XX-DNI-X;
    /// al guardar, el prefijo y el verificador vacíos se completan con 0. Si no hay un DNI
    /// de 8 dígitos, no se arma un CUIL (se devuelve null) para no persistir un valor inválido.
    /// </summary>
    public static class CuilHelper
    {
        private const char Cero = '0';

        private static string SoloDigitos(string? value) =>
            string.IsNullOrEmpty(value) ? string.Empty : new string(value.Where(char.IsDigit).ToArray());

        /// <summary>
        /// Arma el CUIL de 11 dígitos a partir de las partes editables y el número central (DNI, LE o LC).
        /// Prefijo/verificador vacíos (o parciales) se completan con 0. Devuelve null si el número no
        /// tiene entre <paramref name="minimoDigitos"/> y 8 dígitos (7 para el DNI, 1 para LE y LC), para
        /// no generar un CUIL inválido.
        /// </summary>
        public static string? Componer(string? prefijo, string? numeroDocumento, string? verificador, int minimoDigitos = 7)
        {
            var dni = SoloDigitos(numeroDocumento);
            if (dni.Length < Math.Max(1, minimoDigitos) || dni.Length > 8)
                return null;
            dni = dni.PadLeft(8, Cero); // número de menos de 8 dígitos: va con ceros adelante dentro del CUIL

            var pref = SoloDigitos(prefijo);
            pref = pref.Length >= 2 ? pref.Substring(0, 2) : pref.PadLeft(2, Cero);

            var ver = SoloDigitos(verificador);
            var verChar = ver.Length >= 1 ? ver[0] : Cero;

            return string.Concat(pref, dni, verChar);
        }

        /// <summary>
        /// Descompone un CUIL de 11 dígitos en (prefijo, verificador) para mostrar en el
        /// formulario. Si el valor no tiene 11 dígitos, devuelve (null, null): las partes se
        /// muestran vacías (placeholder) y el DNI se toma del cliente.
        /// </summary>
        public static (string? Prefijo, string? Verificador) Descomponer(string? cuilCuit)
        {
            var digits = SoloDigitos(cuilCuit);
            if (digits.Length != 11)
                return (null, null);

            return (digits.Substring(0, 2), digits.Substring(10, 1));
        }

        /// <summary>
        /// CUIL/CUIT con que se consulta al BCRA y se imprime al cliente: con CUIT, CUIL o CDI es el mismo número de
        /// documento (los clientes guardados antes de los tipos de documento lo tienen vacío en <c>CuilCuit</c>); con los
        /// demás tipos, el guardado.
        /// </summary>
        public static string? Efectivo(string? tipoDocumento, string? numeroDocumento, string? cuilGuardado)
        {
            if (TiposDocumentoIdentidad.ModoCuil(tipoDocumento) == ModoCuilDocumento.Numero && EstaCargado(numeroDocumento))
                return SoloDigitos(numeroDocumento);

            return EstaCargado(cuilGuardado) ? SoloDigitos(cuilGuardado) : null;
        }

        /// <summary>
        /// Si el CUIL/CUIT está cargado: 11 números que no empiezan con 0. El «00» + DNI + «0» con que el formulario guarda un CUIL
        /// sin cargar (prefijo y verificador vacíos) no cuenta: no se imprime, no se consulta al BCRA ni se compara.
        /// </summary>
        public static bool EstaCargado(string? cuil)
        {
            var digits = SoloDigitos(cuil);
            return digits.Length == 11 && digits[0] != Cero;
        }

        /// <summary>Número de documento (8 dígitos) dentro de un CUIL/CUIT de persona física (prefijos 20, 23, 24 y 27); null si no lo tiene.</summary>
        public static string? DocumentoContenido(string? cuil)
        {
            var digits = SoloDigitos(cuil);
            return EstaCargado(digits) && digits[..2] is "20" or "23" or "24" or "27" ? digits.Substring(2, 8) : null;
        }

        private static readonly string[] PrefijosDePersona = { "20", "23", "24", "27" };

        /// <summary>
        /// Los CUIL/CUIT de persona física (prefijos 20, 23, 24 y 27, cada uno con su único verificador válido) que contienen este
        /// número de documento de 8 dígitos: lo inverso de <see cref="DocumentoContenido"/>. Sirven para buscar por igualdad (con
        /// índice) en lugar de recortar el número guardado.
        /// </summary>
        public static IEnumerable<string> CuilesDePersona(string numeroDeOchoDigitos)
        {
            var numero = SoloDigitos(numeroDeOchoDigitos);
            if (numero.Length != 8)
                yield break;

            foreach (var prefijo in PrefijosDePersona)
            {
                var primerosDiez = prefijo + numero;
                yield return primerosDiez + TheBuryProject.Validation.CuilCuitArgentinoAttribute.CalcularVerificador(primerosDiez);
            }
        }
    }
}
