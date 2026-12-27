using System.Globalization;
using System.Text;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-005: el diccionario de columnas de las planillas que se suben (<c>docs/planillas/diccionario-columnas.md</c>), generado
    /// desde las mismas definiciones que arman cada planilla: «Subir planilla» (<see cref="PlanillaUnica"/>, Q-43), precios
    /// (<see cref="PlanillaService.ColumnasPrecios"/>), lista (<see cref="PlanillaService.ColumnasLista"/>) y stock
    /// (<see cref="PlanillaService.ColumnasStock"/>). Las planillas «Cambiar datos» y «Dar de alta» de antes ya no se suben: no
    /// están. Una prueba de sincronía compara el documento con <see cref="Generar"/>: cambiar una columna sin regenerarlo la hace
    /// fallar.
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
            md.Append($"{PlanillaService.MaximoFilas.ToString("N0", CultureInfo.GetCultureInfo("es-AR"))} filas y {PerfilPlanilla.Unica.MaximoEnTexto}; la primera fila es el encabezado y no se agregan, ");
            md.Append("quitan ni mueven columnas. Los importes van con coma decimal y 2 decimales como máximo (no se redondea); las fechas, ");
            md.Append("día/mes/año. En Excel, las hojas «Instrucciones» y «Listas válidas» salen de estas mismas definiciones.\n");

            md.Append("\n## Importar planilla (crear o cambiar)\n\n");
            md.Append("«Importar / Exportar» de cada listado › «Importar planilla»: una sola planilla que **crea lo que no existe y cambia lo que ya existe**. ");
            md.Append("Se baja con lo filtrado («Exportar», para cambiar; también se pueden sumar filas nuevas) o vacía (para cargar registros nuevos). ");
            md.Append("Antes de aplicarla se ve qué pasa con cada fila, y se aplica toda junta o nada.\n\n");
            md.Append("Cada fila se identifica así, en este orden:\n\n");
            md.Append($"1. Con «Id» y su «{PerfilPlanilla.EncabezadoControl}» tal como se bajaron: cambia ese registro.\n");
            md.Append("2. Sin Id, si el código (productos, categorías y marcas), el tipo y número de documento (clientes) o el CUIT real ");
            md.Append("(proveedores) ya está en el ERP: cambia ese registro.\n");
            md.Append($"3. Si no, crea un registro nuevo. El CUIT provisional ({ValoresProvisionales.CuitProveedor}) nunca identifica: esa fila siempre crea un proveedor.\n\n");
            md.Append("En «Qué hace»: *Identifica* es la clave del registro (con Id no se cambia, salvo el CUIT del proveedor); *Se cambia* se lee al ");
            md.Append("crear y al cambiar (en un registro que ya existe, vacía no cambia el dato); *Solo al crear* se lee solo en una fila nueva: en un ");
            md.Append("registro que ya existe no cambia nada y, si trae otro valor, la fila avisa; *Activo o Inactivo* es el estado (al crear, vacía ");
            md.Append("es Activo; al cambiar, vacía no cambia); *Firma* es la firma de la fila.\n\n");
            md.Append("En «Obligatoria al crear»: *Sí* quiere decir que sin ella la fila nueva no se crea; *No (provisional)*, que vacía se completa ");
            md.Append("con el valor provisional, la fila lo avisa y Calidad de datos lo marca para completarlo.\n\n");
            md.Append($"La planilla de las filas con error trae al final «{AltasPlanilla.EncabezadoCorregir}», que al subirla no se lee. Las planillas ");
            md.Append($"«Cambiar datos» y «Dar de alta» de antes ya no se suben: «{PlanillaService.MensajePlanillaDeAntes}»\n");
            foreach (var entidad in PlanillaUnica.Entidades)
            {
                var columnas = PlanillaUnica.Columnas(entidad);
                var planilla = PlanillaUnica.ColumnasPlanilla(entidad);
                SeccionUnica(md, CalidadDatosUi.Plural(entidad), columnas.Select((c, i) => new[]
                {
                    c.Encabezado,
                    QueHace(c),
                    ObligatoriaAlCrear(entidad, c),
                    FormatoUnica(c, planilla[i]),
                    ValoresUnica(entidad, c),
                    c.Papel == PapelColumnaUnica.Control ? NotaControl : planilla[i].Ayuda ?? string.Empty,
                }));
            }

            md.Append($"\n## Cambiar precios de productos\n\n{PlanillasUi.DondeSeImporta(EntidadMaestra.Producto, "Importar precios")}: el costo con IVA y el precio de venta base, todo junto o nada.\n\n");
            md.Append("En «Obligatoria»: *Referencia* es una columna que trae el ERP y no se cambia; *No (vacía: no cambia)* es una columna que ");
            md.Append("se puede cambiar y, vacía, deja el dato como está; *Sí, tal como se bajó* es la firma de la fila. Lo mismo en la planilla ");
            md.Append("de una lista y en la del stock.\n");
            Seccion(md, null, PlanillaService.ColumnasPrecios.Select(c => Fila(c, Formato(c.Tipo), string.Empty)));

            md.Append("\n## Precios de una lista\n\nListas de precios › la planilla de una lista: el precio de cada producto en esa lista, todo junto o nada.\n");
            var siNo = PlantillaCorreccion.De(EntidadMaestra.Producto);
            Seccion(md, null, PlanillaService.ColumnasLista.Select(c => Fila(
                c, Formato(c.Tipo), c.Lista == null ? string.Empty : Valores(c.Lista, siNo.ValoresLista(c.Lista, new ContextoCorreccion())))));

            md.Append($"\n## Cargar el stock contado\n\n{PlanillasUi.DondeSeImporta(EntidadMaestra.Producto, "Importar stock contado")}: el stock contado de los productos activos. ");
            md.Append("El producto queda con lo contado y la diferencia se registra como un ajuste de stock, fila por fila.\n");
            Seccion(md, null, PlanillaService.ColumnasStock.Select(c => Fila(c, Formato(c.Tipo), string.Empty)));
            return md.ToString();
        }

        private const string NotaControl = "La firma de la fila: identifica el registro y lo que valía al bajarla. En Excel está oculta.";

        private static void Seccion(StringBuilder md, string? titulo, IEnumerable<string[]> filas)
        {
            if (titulo != null)
                md.Append($"\n### {titulo}\n");
            md.Append("\n| Columna | Obligatoria | Formato | Valores válidos | Notas |\n|---|---|---|---|---|\n");
            Filas(md, filas);
        }

        private static void SeccionUnica(StringBuilder md, string titulo, IEnumerable<string[]> filas)
        {
            md.Append($"\n### {titulo}\n");
            md.Append("\n| Columna | Qué hace | Obligatoria al crear | Formato | Valores válidos | Notas |\n|---|---|---|---|---|---|\n");
            Filas(md, filas);
        }

        private static void Filas(StringBuilder md, IEnumerable<string[]> filas)
        {
            foreach (var fila in filas)
                md.Append("| ").Append(string.Join(" | ", fila.Select(Celda))).Append(" |\n");
        }

        private static string[] Fila(ColumnaPlanilla c, string formato, string valores) =>
        [
            c.Encabezado,
            c.Tipo == TipoColumnaPlanilla.Control ? "Sí, tal como se bajó" : c.Editable ? "No (vacía: no cambia)" : "Referencia",
            formato,
            valores,
            c.Tipo == TipoColumnaPlanilla.Control ? NotaControl : c.Ayuda ?? string.Empty,
        ];

        /// <summary>El papel de la columna en la planilla única, dicho para quien la completa.</summary>
        private static string QueHace(ColumnaUnica c) => c.Papel switch
        {
            PapelColumnaUnica.Id => "Identifica (con su firma)",
            PapelColumnaUnica.Clave => c.Modifica ? "Identifica (con Id, se corrige)" : "Identifica",
            PapelColumnaUnica.Editable => "Se cambia",
            PapelColumnaUnica.SoloAlta => "Solo al crear",
            PapelColumnaUnica.Estado => "Activo o Inactivo",
            _ => "Firma",
        };

        private static string ObligatoriaAlCrear(EntidadMaestra entidad, ColumnaUnica c) => c.Papel switch
        {
            PapelColumnaUnica.Id => "No: vacía en una fila nueva",
            PapelColumnaUnica.Control => "No: vacía en una fila nueva (en una que cambia, tal como se bajó)",
            _ when c.ObligatoriaAlCrear => "Sí",
            _ when c.Alta is { Obligatoria: true } && AltasPlanilla.SeCompletaConProvisional(entidad, c.Clave) => "No (provisional)",
            _ => "No",
        };

        private static string FormatoUnica(ColumnaUnica c, ColumnaPlanilla columna) => c.Papel switch
        {
            PapelColumnaUnica.Id => Formato(TipoColumnaPlanilla.Entero),
            PapelColumnaUnica.Control => Formato(TipoColumnaPlanilla.Control),
            _ when c.Campo != null => Formato(c.Campo.Tipo),
            _ when c.Lista != null => Formato(TipoCampoCorreccion.Opcion),
            _ => Formato(columna.Tipo),
        };

        /// <summary>
        /// Los valores de la hoja «Listas válidas» de la planilla única. La condición frente al IVA suma «Pendiente de determinar», que
        /// se acepta al crear (la de Calidad de datos no la tiene).
        /// </summary>
        private static string ValoresUnica(EntidadMaestra entidad, ColumnaUnica c)
        {
            if (c.Lista is not { } lista)
                return string.Empty;
            if (lista == AltasPlanilla.ListaTiposDocumento)
                return string.Join(", ", TiposDocumentoIdentidad.Todos.Select(t => t.Codigo));
            if (lista == AltasPlanilla.ListaAlicuotas)
                return Valores(lista, []);
            var valores = PlantillaCorreccion.De(entidad).ValoresLista(lista, new ContextoCorreccion());
            if (lista == PlantillaCorreccion.ListaCondicionIva)
                valores = [.. valores, new ValorLista(CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar))];
            return Valores(lista, valores);
        }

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

        private static string Celda(string texto) =>
            texto.Replace("\r", string.Empty).Replace("\n", " ").Replace("|", "\\|").Trim();
    }
}
