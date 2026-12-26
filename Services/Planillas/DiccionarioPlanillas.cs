using System.Globalization;
using System.Text;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-005: el diccionario de columnas de las planillas que se suben (<c>docs/planillas/diccionario-columnas.md</c>), generado
    /// desde las mismas definiciones que arman cada planilla: «Cambiar datos» (<see cref="PlanillaService.Columnas"/>), precios
    /// (<see cref="PlanillaService.ColumnasPrecios"/>), lista (<see cref="PlanillaService.ColumnasLista"/>) y altas
    /// (<see cref="AltasPlanilla"/>). Una prueba de sincronía compara el documento con <see cref="Generar"/>: cambiar una columna
    /// sin regenerarlo la hace fallar.
    /// </summary>
    public static class DiccionarioPlanillas
    {
        public const string Ruta = "docs/planillas/diccionario-columnas.md";
        public const string VariableRegenerar = "BURY_DICCIONARIO_OUT";

        public static string Generar()
        {
            var md = new StringBuilder();
            md.Append("# Diccionario de columnas de las planillas\n\n");
            md.Append("> Generado desde las definiciones de columnas del código (`Services/Planillas`): no se edita a mano. Para regenerarlo,\n");
            md.Append($"> desde la raíz del repositorio: `{VariableRegenerar}=\"$PWD/{Ruta}\" dotnet test TheBuryProyect.Tests --filter DiccionarioPlanillasTests`.\n");
            md.Append("> La prueba `DiccionarioPlanillasTests` falla si este documento y el código difieren.\n\n");
            md.Append("Lo común a todas: Excel (`.xlsx`, hoja «Datos») o CSV separado por punto y coma, con la misma lectura; hasta ");
            md.Append($"{PlanillaService.MaximoFilas.ToString("N0", CultureInfo.GetCultureInfo("es-AR"))} filas y {PerfilPlanilla.Datos.MaximoEnTexto}; la primera fila es el encabezado y no se agregan, ");
            md.Append("quitan ni mueven columnas. Los importes van con coma decimal y 2 decimales como máximo (no se redondea); las fechas, ");
            md.Append("día/mes/año. En Excel, las hojas «Instrucciones» y «Listas válidas» salen de estas mismas definiciones.\n\n");
            md.Append("En «Obligatoria»: *Referencia* es una columna que trae el ERP y no se cambia; *No (vacía: no cambia)* es una columna que ");
            md.Append("se puede cambiar y, vacía, deja el dato como está; *Sí, tal como se bajó* es la firma de la fila.\n");

            md.Append("\n## Cambiar datos\n\nPlanillas de cada maestro › «Cambiar datos con una planilla»: se baja con los registros filtrados y solo modifica esos registros.\n");
            foreach (var entidad in PerfilPlanilla.Datos.Entidades)
            {
                var plantilla = PlantillaCorreccion.De(entidad);
                var porEncabezado = PerfilPlanilla.Datos.Campos(entidad).ToDictionary(c => c.Encabezado);
                Seccion(md, CalidadDatosUi.Plural(entidad), PlanillaService.Columnas(PerfilPlanilla.Datos, entidad).Select(c => Fila(
                    c,
                    porEncabezado.TryGetValue(c.Encabezado, out var campo) ? Formato(campo.Tipo) : Formato(c.Tipo),
                    c.Lista == null ? string.Empty : Valores(c.Lista, plantilla.ValoresLista(c.Lista, new ContextoCorreccion())))));
            }

            md.Append("\n## Cambiar precios de productos\n\nPlanillas de productos › «Cambiar precios»: el costo con IVA y el precio de venta base, todo junto o nada.\n");
            Seccion(md, null, PlanillaService.ColumnasPrecios.Select(c => Fila(c, Formato(c.Tipo), string.Empty)));

            md.Append("\n## Precios de una lista\n\nListas de precios › la planilla de una lista: el precio de cada producto en esa lista, todo junto o nada.\n");
            var siNo = PlantillaCorreccion.De(EntidadMaestra.Producto);
            Seccion(md, null, PlanillaService.ColumnasLista.Select(c => Fila(
                c, Formato(c.Tipo), c.Lista == null ? string.Empty : Valores(c.Lista, siNo.ValoresLista(c.Lista, new ContextoCorreccion())))));

            md.Append("\n## Cargar el stock contado\n\nPlanillas de productos › «Cargar el stock»: el stock contado de los productos activos. ");
            md.Append("El producto queda con lo contado y la diferencia se registra como un ajuste de stock, fila por fila.\n");
            Seccion(md, null, PlanillaService.ColumnasStock.Select(c => Fila(c, Formato(c.Tipo), string.Empty)));

            md.Append("\n## Dar de alta\n\nPlanillas de cada maestro › «Dar de alta con una planilla»: se baja vacía, un registro nuevo por fila, todo junto o nada. ");
            md.Append("Un código, CUIT o documento que ya existe es un conflicto en su fila (la planilla no modifica lo que ya existe). ");
            md.Append($"La planilla de las filas para corregir trae al final «{AltasPlanilla.EncabezadoCorregir}», que al subirla no se lee.\n");
            foreach (var entidad in AltasPlanilla.Entidades)
            {
                var plantilla = PlantillaCorreccion.De(EntidadMaestra.Producto);
                Seccion(md, CalidadDatosUi.Plural(entidad), AltasPlanilla.Columnas(entidad).Select(c => new[]
                {
                    c.Encabezado,
                    c.Obligatoria ? "Sí" : "No",
                    c.Formato,
                    c.Lista == null ? string.Empty : ValoresAlta(c.Lista, plantilla),
                    c.Notas,
                }));
            }
            return md.ToString();
        }

        private static void Seccion(StringBuilder md, string? titulo, IEnumerable<string[]> filas)
        {
            if (titulo != null)
                md.Append($"\n### {titulo}\n");
            md.Append("\n| Columna | Obligatoria | Formato | Valores válidos | Notas |\n|---|---|---|---|---|\n");
            foreach (var fila in filas)
                md.Append("| ").Append(string.Join(" | ", fila.Select(Celda))).Append(" |\n");
        }

        private static string[] Fila(ColumnaPlanilla c, string formato, string valores) =>
        [
            c.Encabezado,
            c.Tipo == TipoColumnaPlanilla.Control ? "Sí, tal como se bajó" : c.Editable ? "No (vacía: no cambia)" : "Referencia",
            formato,
            valores,
            c.Tipo == TipoColumnaPlanilla.Control
                ? "La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta."
                : c.Ayuda ?? string.Empty,
        ];

        private static string Formato(TipoColumnaPlanilla tipo) => tipo switch
        {
            TipoColumnaPlanilla.Entero => "Número entero",
            TipoColumnaPlanilla.Numero => "Número con coma decimal",
            TipoColumnaPlanilla.Fecha => "Fecha día/mes/año",
            TipoColumnaPlanilla.Control => "Firma del ERP",
            _ => "Texto",
        };

        private static string Formato(TipoCampoCorreccion tipo) => tipo switch
        {
            TipoCampoCorreccion.Email => "Email",
            TipoCampoCorreccion.Numero => "Números (teléfono, CUIT, código postal o de barras)",
            TipoCampoCorreccion.Importe => "Importe con coma decimal, hasta 2 decimales",
            TipoCampoCorreccion.Opcion => "Un valor de la lista",
            TipoCampoCorreccion.Cantidad => "Número con coma decimal",
            TipoCampoCorreccion.Fecha => "Fecha día/mes/año",
            _ => "Texto",
        };

        /// <summary>Los valores de una lista fija; si la lista sale de los datos del ERP (categorías, marcas…), dónde verla.</summary>
        private static string Valores(string lista, IReadOnlyList<ValorLista> valores) => valores.Count > 0
            ? string.Join(", ", valores.Select(v => v.Valor))
            : $"Los de la hoja «{EscritorPlanilla.HojaListas}», columna «{lista}» (salen del ERP al bajar la planilla)";

        private static string ValoresAlta(string lista, PlantillaCorreccion plantilla) => lista switch
        {
            AltasPlanilla.ListaTiposDocumento => string.Join(", ", TiposDocumentoIdentidad.Todos.Select(t => t.Codigo)),
            AltasPlanilla.ListaAlicuotas => Valores(lista, []),
            _ => Valores(lista, plantilla.ValoresLista(lista, new ContextoCorreccion())),
        };

        private static string Celda(string texto) =>
            texto.Replace("\r", string.Empty).Replace("\n", " ").Replace("|", "\\|").Trim();
    }
}
