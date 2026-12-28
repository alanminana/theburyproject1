namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Las 24 provincias con su código INDEC y su nombre oficial (Georef). Siembran la tabla <c>ProvinciasOficiales</c>, que la
    /// descarga mantiene al día, y son el respaldo cuando no hay base a mano. Las equivalencias reconocen lo que ya estaba
    /// guardado con otro nombre («CABA», «Tierra del Fuego»).
    /// </summary>
    public static class ProvinciasArgentinas
    {
        public const string CodigoCaba = "02";
        public const string CodigoBuenosAires = "06";
        public const string CodigoTierraDelFuego = "94";

        public sealed record Provincia(string Codigo, string Nombre);

        public static readonly IReadOnlyList<Provincia> Oficiales =
        [
            new(CodigoBuenosAires, "Buenos Aires"),
            new("10", "Catamarca"),
            new("22", "Chaco"),
            new("26", "Chubut"),
            new(CodigoCaba, "Ciudad Autónoma de Buenos Aires"),
            new("14", "Córdoba"),
            new("18", "Corrientes"),
            new("30", "Entre Ríos"),
            new("34", "Formosa"),
            new("38", "Jujuy"),
            new("42", "La Pampa"),
            new("46", "La Rioja"),
            new("50", "Mendoza"),
            new("54", "Misiones"),
            new("58", "Neuquén"),
            new("62", "Río Negro"),
            new("66", "Salta"),
            new("70", "San Juan"),
            new("74", "San Luis"),
            new("78", "Santa Cruz"),
            new("82", "Santa Fe"),
            new("86", "Santiago del Estero"),
            new(CodigoTierraDelFuego, "Tierra del Fuego, Antártida e Islas del Atlántico Sur"),
            new("90", "Tucumán"),
        ];

        /// <summary>Otros nombres con que se escribe una provincia, ya pasados por <see cref="NombresGeograficos.Comparable"/>.</summary>
        public static readonly IReadOnlyDictionary<string, string> Equivalencias = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CABA"] = CodigoCaba,
            ["C A B A"] = CodigoCaba,
            ["CAPITAL FEDERAL"] = CodigoCaba,
            ["CAP FED"] = CodigoCaba,
            ["CIUDAD DE BUENOS AIRES"] = CodigoCaba,
            ["BS AS"] = CodigoBuenosAires,
            ["PROVINCIA DE BUENOS AIRES"] = CodigoBuenosAires,
            ["PCIA DE BUENOS AIRES"] = CodigoBuenosAires,
            ["TIERRA DEL FUEGO"] = CodigoTierraDelFuego,
        };
    }
}
