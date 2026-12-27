namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Los registros marcados en un listado viajan en un solo campo, separados por comas («ids=12,40,51»): así no chocan con el
    /// límite de campos de un formulario ni con el largo de una dirección. Este lector los valida igual para todos los listados.
    /// </summary>
    public static class IdsMarcados
    {
        /// <summary>Cuántos se procesan de una vez en una acción que cambia datos (desactivar, reactivar, dar de baja).</summary>
        public const int MaximoAccion = 500;

        /// <summary>
        /// Los ids distintos, en el orden en que llegaron. Error en palabras si no hay ninguno, si alguno no es un número positivo o si
        /// pasan de <paramref name="maximo"/>.
        /// </summary>
        public static (IReadOnlyList<int> Ids, string? Error) Leer(string? texto, int maximo)
        {
            var partes = (texto ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (partes.Length == 0)
                return ([], "No hay nada marcado.");
            if (partes.Length > maximo)
                return ([], $"Hay {partes.Length:N0} marcados y se pueden procesar hasta {maximo:N0} de una vez: quitá marcas y repetilo por partes.");

            var ids = new List<int>(partes.Length);
            var vistos = new HashSet<int>();
            foreach (var parte in partes)
            {
                if (!int.TryParse(parte, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
                    || id <= 0)
                    return ([], "La lista de marcados no es válida: volvé a marcarlos.");
                if (vistos.Add(id))
                    ids.Add(id);
            }
            return (ids, null);
        }
    }
}
