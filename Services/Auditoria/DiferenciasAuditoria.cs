using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TheBuryProject.Helpers;

namespace TheBuryProject.Services.Auditoria
{
    /// <summary>Cómo se muestra un valor en el detalle de la auditoría: como en las pantallas del ERP.</summary>
    public enum FormatoAuditoria
    {
        /// <summary>Texto entre «», número tal cual, una opción con su nombre visible.</summary>
        Texto,
        /// <summary>$ 1.234,56</summary>
        Pesos,
        /// <summary>12,5 %</summary>
        Porcentaje,
        /// <summary>Una proporción guardada como 0,08 que la pantalla muestra como 8 %.</summary>
        Proporcion,
        /// <summary>sí / no</summary>
        SiNo,
        /// <summary>08:30</summary>
        Hora,
    }

    /// <summary>
    /// Un dato que se audita: la propiedad de la entidad y el rótulo con que lo ve la persona en la pantalla (nunca el nombre de la
    /// propiedad). <paramref name="Vacio"/> es lo que se lee cuando no tiene valor («el general» para el recargo que hereda el
    /// general); <paramref name="Mostrar"/>, cómo se lee un valor que la pantalla nombra de otra forma (una opción sin nombre visible).
    /// </summary>
    public sealed record CampoAuditado(
        string Propiedad, string Rotulo, FormatoAuditoria Formato = FormatoAuditoria.Texto, string? Vacio = null, Func<object, string>? Mostrar = null)
    {
        public string Leer(object? valor) =>
            Mostrar != null && valor != null ? Mostrar(valor) : DiferenciasAuditoria.Formatear(valor, Formato, Vacio);
    }

    /// <summary>
    /// B-6 (R10): el valor de antes y el de después de un cambio de configuración, para el detalle del evento de auditoría
    /// («Recargo general: 4 % → 6 %; Gastos administrativos: $ 100,00 → $ 250,00»). Se arma antes del SaveChanges con lo que tiene
    /// el ChangeTracker: el valor guardado (original) y el que se va a guardar. Solo lo que cambió y tiene rótulo; las columnas
    /// técnicas (fechas y usuario de la última modificación, versión de fila) no se cuentan aunque se pidan. Devuelve null si no
    /// cambió nada: quien llama agrega el evento solo cuando hay algo que contar.
    /// </summary>
    public static class DiferenciasAuditoria
    {
        /// <summary>Largo de <c>SeguridadEventoAuditoria.Detalle</c>.</summary>
        public const int LargoMaximo = 1000;

        public const string SinValor = "—";

        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        /// <summary>Columnas que cambian solas en cada guardado: no son un cambio de la persona.</summary>
        private static readonly HashSet<string> ColumnasTecnicas = new(StringComparer.Ordinal)
        {
            "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy", "FechaActualizacion", "FechaUltimaModificacion", "FechaCreacion",
            "RowVersion", "UsuarioActualizacion", "UsuarioCreacion",
        };

        public static bool EsColumnaTecnica(string propiedad) => ColumnasTecnicas.Contains(propiedad);

        /// <summary>
        /// «Rótulo: antes → después» de los <paramref name="campos"/> que cambiaron en una entidad ya guardada, separados por «; ».
        /// null si no cambió ninguno, o si la entidad es nueva (para un alta, <see cref="Valores"/>).
        /// </summary>
        public static string? Cambios(EntityEntry entrada, IEnumerable<CampoAuditado> campos)
        {
            ArgumentNullException.ThrowIfNull(entrada);
            ArgumentNullException.ThrowIfNull(campos);
            if (entrada.State is EntityState.Added or EntityState.Detached or EntityState.Deleted)
                return null;

            return Unir(campos
                .Where(c => !EsColumnaTecnica(c.Propiedad))
                .Select(c =>
                {
                    var propiedad = entrada.Property(c.Propiedad);
                    return Cambio(c, propiedad.OriginalValue, propiedad.CurrentValue);
                }));
        }

        /// <summary>
        /// Como <see cref="Cambios(EntityEntry, IEnumerable{CampoAuditado})"/>, para una configuración que puede no tener fila todavía:
        /// si la fila es nueva, se compara con lo que regía sin ella (<paramref name="porDefecto"/>, la misma entidad recién creada).
        /// </summary>
        public static string? Cambios(EntityEntry entrada, IEnumerable<CampoAuditado> campos, object porDefecto)
        {
            ArgumentNullException.ThrowIfNull(entrada);
            ArgumentNullException.ThrowIfNull(porDefecto);
            if (entrada.State != EntityState.Added)
                return Cambios(entrada, campos);

            return Unir(campos
                .Where(c => !EsColumnaTecnica(c.Propiedad))
                .Select(c => Cambio(c, porDefecto.GetType().GetProperty(c.Propiedad)?.GetValue(porDefecto), entrada.Property(c.Propiedad).CurrentValue)));
        }

        /// <summary>
        /// «Rótulo: valor» de cada campo, para una entidad nueva. Los que no tienen valor se omiten, salvo que digan cómo se lee
        /// el vacío (el recargo que hereda el general).
        /// </summary>
        public static string? Valores(EntityEntry entrada, IEnumerable<CampoAuditado> campos)
        {
            ArgumentNullException.ThrowIfNull(entrada);
            ArgumentNullException.ThrowIfNull(campos);
            return Unir(campos
                .Where(c => !EsColumnaTecnica(c.Propiedad))
                .Select(c => (Campo: c, Valor: entrada.Property(c.Propiedad).CurrentValue))
                .Where(x => x.Campo.Vacio != null || !EsVacio(x.Valor))
                .Select(x => $"{x.Campo.Rotulo}: {x.Campo.Leer(x.Valor)}"));
        }

        /// <summary>«Rótulo: antes → después», o null si son iguales.</summary>
        public static string? Cambio(CampoAuditado campo, object? antes, object? despues)
            => Iguales(antes, despues) ? null : $"{campo.Rotulo}: {campo.Leer(antes)} → {campo.Leer(despues)}";

        /// <summary>«Rótulo: antes → después», o null si son iguales. Para un valor que no es una propiedad de la entidad.</summary>
        public static string? Cambio(string rotulo, object? antes, object? despues,
            FormatoAuditoria formato = FormatoAuditoria.Texto, string? vacio = null)
            => Cambio(new CampoAuditado(string.Empty, rotulo, formato, vacio), antes, despues);

        /// <summary>Las partes con texto, separadas por «; »; null si no hay ninguna.</summary>
        public static string? Unir(IEnumerable<string?> partes)
        {
            var lista = partes.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return lista.Count == 0 ? null : string.Join("; ", lista);
        }

        /// <summary>Los cambios de un renglón de una grilla: «Puntaje 3 (Límite: $ 1,00 → $ 2,00)»; null si no cambió.</summary>
        public static string? Renglon(string titulo, string? cambios) => cambios == null ? null : $"{titulo} ({cambios})";

        /// <summary>«Encabezado: cambios.», recortado al largo del detalle.</summary>
        public static string Detalle(string encabezado, string cambios) => Recortar($"{encabezado}: {cambios}.");

        public static string Recortar(string texto) => texto.Length <= LargoMaximo ? texto : texto[..(LargoMaximo - 1)] + "…";

        private static bool EsVacio([NotNullWhen(false)] object? valor) => valor == null || valor is string s && string.IsNullOrWhiteSpace(s);

        public static string Formatear(object? valor, FormatoAuditoria formato = FormatoAuditoria.Texto, string? vacio = null)
        {
            if (EsVacio(valor))
                return vacio ?? SinValor;

            return formato switch
            {
                FormatoAuditoria.Pesos when EsNumero(valor) => "$ " + Convert.ToDecimal(valor, Cultura).ToString("#,##0.00", Cultura),
                FormatoAuditoria.Porcentaje when EsNumero(valor) => Convert.ToDecimal(valor, Cultura).ToString("0.####", Cultura) + " %",
                FormatoAuditoria.Proporcion when EsNumero(valor) => (Convert.ToDecimal(valor, Cultura) * 100m).ToString("0.##", Cultura) + " %",
                FormatoAuditoria.SiNo when valor is bool b => b ? "sí" : "no",
                FormatoAuditoria.Hora when valor is TimeSpan t => t.ToString(@"hh\:mm", Cultura),
                _ => valor switch
                {
                    string texto => $"«{texto.Trim()}»",
                    bool b => b ? "sí" : "no",
                    Enum opcion => opcion.GetDisplayName(),
                    decimal d => d.ToString("0.####", Cultura),
                    double or float => Convert.ToDecimal(valor, Cultura).ToString("0.####", Cultura),
                    TimeSpan t => t.ToString(@"hh\:mm", Cultura),
                    IFormattable f => f.ToString(null, Cultura),
                    _ => valor.ToString() ?? SinValor,
                },
            };
        }

        /// <summary>Sin valor y texto vacío son lo mismo; los importes se comparan por valor (5 y 5,00 son iguales).</summary>
        private static bool Iguales(object? antes, object? despues)
        {
            static object? Normalizar(object? v) => v is string s ? (string.IsNullOrWhiteSpace(s) ? null : s.Trim()) : v;
            antes = Normalizar(antes);
            despues = Normalizar(despues);
            if (antes == null || despues == null)
                return antes == null && despues == null;
            if (EsNumero(antes) && EsNumero(despues))
                return Convert.ToDecimal(antes, Cultura) == Convert.ToDecimal(despues, Cultura);
            return antes.Equals(despues);
        }

        private static bool EsNumero(object valor) => valor is decimal or int or long or short or byte or double or float;
    }
}
