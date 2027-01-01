using System.Globalization;
using System.Text.RegularExpressions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Helpers;

/// <summary>
/// Textos de la configuración de documentos: los momentos, las condiciones y los datos se nombran como los diría una persona, nunca con
/// su código interno. Solo presentación: qué se genera lo decide DocumentoService y qué se acepta, DocumentoConfiguracionService.
/// </summary>
public static class DocumentosConfigUi
{
    private static readonly CultureInfo Ar = CultureInfo.GetCultureInfo("es-AR");

    // ------------------------------------------------------------------ Momentos

    /// <summary>El momento en que se genera, para seguir a «Cuando»: «se registra un pago».</summary>
    public static string Momento(string? evento) => evento switch
    {
        EventosDocumentales.ContratoCreditoSolicitado => "se prepara el contrato de una venta a crédito personal",
        EventosDocumentales.VentaConfirmada => "se confirma una venta",
        EventosDocumentales.PagoRegistrado => "se registra un pago",
        EventosDocumentales.PresupuestoGenerado => "se pide el presupuesto de una cotización",
        EventosDocumentales.PresupuestoVentaGenerado => "se pide el presupuesto de una venta a crédito",
        EventosDocumentales.EntregaRealizada => "se marca un envío como entregado",
        _ => $"ocurre «{EventosDocumentales.Obtener(evento)?.Nombre ?? evento}»"
    };

    /// <summary>Lo que no se puede hacer mientras un documento obligatorio de ese momento no se pueda generar.</summary>
    private static string PasoBloqueado(string? evento) => evento switch
    {
        EventosDocumentales.ContratoCreditoSolicitado => "no se va a poder preparar el contrato de las ventas a crédito personal",
        EventosDocumentales.VentaConfirmada => "no se van a poder confirmar ventas",
        EventosDocumentales.PagoRegistrado => "no se van a poder registrar pagos",
        EventosDocumentales.PresupuestoGenerado or EventosDocumentales.PresupuestoVentaGenerado => "no se va a poder generar el presupuesto",
        EventosDocumentales.EntregaRealizada => "no se van a poder marcar envíos como entregados",
        _ => "ese paso no se va a poder completar"
    };

    public static string Genera(ReglaDocumento regla)
        => regla.PaqueteDocumental?.Nombre ?? regla.PlantillaDocumento?.Nombre ?? "ningún documento";

    /// <summary>Momentos en que sale un documento según las reglas activas: «Cuando se registra un pago».</summary>
    public static string CuandoSale(bool plantillaActiva, IEnumerable<ReglaDocumento> reglas)
    {
        var momentos = reglas.Where(r => r.Activa).Select(r => Momento(r.EventoCodigo)).Distinct().ToList();
        return momentos.Count == 0 ? "Ninguna regla activa la usa"
            : !plantillaActiva ? "No se genera mientras esté inactiva"
            : "Cuando " + Unir(momentos, "o cuando");
    }

    public static IEnumerable<ReglaDocumento> ReglasDePlantilla(int plantillaId, IEnumerable<ReglaDocumento> reglas, IEnumerable<PaqueteDocumental> paquetes)
    {
        var enPaquetes = paquetes.Where(p => p.Items.Any(i => i.PlantillaDocumentoId == plantillaId)).Select(p => p.Id).ToHashSet();
        return reglas.Where(r => r.PlantillaDocumentoId == plantillaId || (r.PaqueteDocumentalId is int q && enPaquetes.Contains(q)));
    }

    // ------------------------------------------------------------------ Consecuencias de desactivar

    private const string LoEmitidoNoCambia = " Los documentos ya emitidos no cambian.";

    /// <summary>Qué pasa si se desactiva una plantilla, un paquete o un tipo que usan esas reglas (<c>DocumentoService.PlanificarAsync</c>).</summary>
    public static string AlDesactivar(string nombre, IEnumerable<ReglaDocumento> reglas)
    {
        var activas = reglas.Where(r => r.Activa).ToList();
        if (activas.Count == 0)
            return "Hoy ninguna regla activa lo usa: no cambia lo que se genera." + LoEmitidoNoCambia;

        var frases = new List<string>();
        foreach (var grupo in activas.Where(r => r.Obligatoria).GroupBy(r => r.EventoCodigo))
        {
            var casos = grupo.All(r => string.IsNullOrWhiteSpace(r.CondicionJson)) ? "" : $" en los casos de la regla «{grupo.First().Nombre}»";
            frases.Add($"«{nombre}» es obligatorio cuando {Momento(grupo.Key)}: hasta que lo vuelvas a activar, {PasoBloqueado(grupo.Key)}{casos}.");
        }

        var opcionales = activas.Where(r => !r.Obligatoria).Select(r => Momento(r.EventoCodigo)).Distinct().ToList();
        if (opcionales.Count > 0)
            frases.Add($"Deja de generarse «{nombre}» cuando {Unir(opcionales, "y cuando")}.");

        return string.Join(" ", frases) + LoEmitidoNoCambia;
    }

    /// <summary>Qué pasa si esa regla deja de aplicarse, según queden o no otras reglas activas para el mismo momento.</summary>
    public static string AlQuitarRegla(ReglaDocumento regla, IEnumerable<ReglaDocumento> reglas)
    {
        if (!regla.Activa)
            return "La regla ya está inactiva: no cambia lo que se genera." + LoEmitidoNoCambia;

        var texto = $"Cuando {Momento(regla.EventoCodigo)}, esta regla ya no genera «{Genera(regla)}».";
        if (!reglas.Any(r => r.Id != regla.Id && r.Activa && r.EventoCodigo == regla.EventoCodigo))
        {
            // Sin reglas para el momento: el contrato en pesos cae en el formato anterior (ContratoVentaCreditoService) y el presupuesto no sale.
            texto += regla.EventoCodigo switch
            {
                EventosDocumentales.ContratoCreditoSolicitado =>
                    " El contrato y el pagaré en pesos salen con el formato anterior; los de créditos en dólares no lo tienen y no se van a poder preparar.",
                EventosDocumentales.PresupuestoGenerado or EventosDocumentales.PresupuestoVentaGenerado => " No se va a poder generar el presupuesto.",
                _ => " No queda ninguna otra regla activa para ese momento."
            };
        }

        return texto + LoEmitidoNoCambia;
    }

    // ------------------------------------------------------------------ Datos (variables)

    /// <summary>Nombre de un dato: «Nombre completo del cliente». Un código anterior o desconocido se muestra como está escrito.</summary>
    public static string NombreDato(string ruta)
    {
        if (CatalogoDocumento.AliasesLegados.TryGetValue(ruta, out var actual))
            ruta = actual;
        if (CatalogoDocumento.Buscar(ruta) is { } campo)
            return NombreDato(campo);
        return CatalogoDocumento.BuscarColeccion(ruta)?.Etiqueta ?? ruta;
    }

    public static string NombreDato(CampoDocumento campo)
    {
        // Después de la raya hay una aclaración técnica del catálogo.
        var etiqueta = campo.Etiqueta.Split(" — ")[0];
        var (raices, sufijo) = campo.Ruta.Split('.')[0] switch
        {
            "empresa" => (new[] { "empresa", "interés" }, "de la empresa"),
            "cliente" => (new[] { "cliente" }, "del cliente"),
            "operacion" => (new[] { "operación" }, "de la operación"),
            "venta" => (new[] { "venta" }, "de la venta"),
            "credito" => (new[] { "crédito", "dólares", "financia", "cuotas", "cotización" }, "del crédito"),
            "fiador" => (new[] { "fiador" }, "del fiador"),
            "pago" => (new[] { "pago", "cobr", "importe", "aplicado", "recargo", "dólares", "ajuste" }, "del pago"),
            "cotizacion" => (new[] { "cotización" }, "de la cotización"),
            "entrega" => (new[] { "entrega" }, "de la entrega"),
            _ => (Array.Empty<string>(), "")
        };
        if (sufijo.Length == 0 || campo.Tipo == TipoCampoDocumento.Booleano || raices.Any(r => etiqueta.Contains(r, StringComparison.OrdinalIgnoreCase)))
            return etiqueta;

        var parentesis = etiqueta.IndexOf(" (", StringComparison.Ordinal);
        return parentesis < 0 ? $"{etiqueta} {sufijo}" : $"{etiqueta[..parentesis]} {sufijo}{etiqueta[parentesis..]}";
    }

    /// <summary>Datos separados por coma, por su nombre: «Documento del cliente, Número de cuota».</summary>
    public static IReadOnlyList<string> NombresDatos(string? lista)
        => (lista ?? "").Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(NombreDato).ToList();

    public static string Valor(CampoDocumento? campo, string valor) => campo?.Tipo switch
    {
        TipoCampoDocumento.Numero when decimal.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) => n.ToString("#,##0.##", Ar),
        TipoCampoDocumento.Fecha when DateTime.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) => f.ToString("dd/MM/yyyy", Ar),
        _ when campo?.Ruta == "venta.tipoPago" && Enum.TryParse<TipoPago>(valor, ignoreCase: true, out var tipo) => VentaEstadoUi.FormaDePago(tipo),
        _ => valor
    };

    // ------------------------------------------------------------------ Condiciones

    /// <summary>Las condiciones de una regla en una frase, para seguir a «Solo si»; null si se aplica siempre.</summary>
    public static string? Condicion(string? json)
    {
        var lectura = CondicionDocumentoParser.Parsear(json);
        if (!lectura.EsValida)
            return "se cumplen condiciones que hoy no se pueden leer: revisá la regla";
        var frase = lectura.Condicion is null ? "" : Frase(lectura.Condicion, anidada: false);
        return frase.Length == 0 ? null : frase;
    }

    private static string Frase(CondicionDocumento c, bool anidada)
    {
        if (c.EsGrupo)
        {
            var partes = c.Hijos.Select(h => Frase(h, anidada: true)).Where(p => p.Length > 0).ToList();
            var texto = string.Join(c.Grupo == OperadoresDocumento.GrupoCualquiera ? " o " : " y ", partes);
            return anidada && partes.Count > 1 ? $"({texto})" : texto;
        }

        var campo = CatalogoDocumento.Buscar(c.Campo);
        var nombre = Minuscula(NombreDato(c.Campo ?? ""));
        if (campo?.Tipo == TipoCampoDocumento.Booleano && c.Operador != OperadoresDocumento.Existe)
        {
            // El nombre ya es una frase: «requiere fiador» / «no requiere fiador», «el crédito es en dólares» / «el crédito no es en dólares».
            var si = c.Operador == OperadoresDocumento.Verdadero;
            if (!Verbo.IsMatch(nombre))
                return $"{nombre}: {(si ? "sí" : "no")}";
            return si ? nombre : Verbo.Replace(nombre, "no $0", 1);
        }

        return $"{Articulo(nombre)}{nombre} {TextoOperador(c.Operador)} {Unir(c.Valores.Select(v => Valor(campo, v)).ToList(), "o")}".TrimEnd();
    }

    private static readonly Regex Verbo = new(@"\b(tiene|requiere|es|está|incluye)\b", RegexOptions.Compiled);

    private static string Articulo(string nombre)
    {
        var palabra = nombre.Split(' ')[0];
        return palabra switch
        {
            "" => "",
            "días" or "dólares" or "gastos" => "los ",
            "condiciones" => "las ",
            "aplicado" => "lo ",
            "sucursal" => "la ",
            "día" => "el ",
            _ => palabra.EndsWith('a') || palabra.EndsWith("dad", StringComparison.Ordinal) || palabra.EndsWith("ción", StringComparison.Ordinal) ? "la " : "el "
        };
    }

    /// <summary>Operador entre el dato y el valor: «es mayor que». El editor de reglas usa los mismos textos (documentos-config.js).</summary>
    private static string TextoOperador(string? operador) => operador switch
    {
        OperadoresDocumento.Igual => "es",
        OperadoresDocumento.Distinto => "no es",
        OperadoresDocumento.Mayor => "es mayor que",
        OperadoresDocumento.MayorIgual => "es mayor o igual que",
        OperadoresDocumento.Menor => "es menor que",
        OperadoresDocumento.MenorIgual => "es menor o igual que",
        OperadoresDocumento.Contiene => "contiene",
        OperadoresDocumento.En => "es alguno de estos:",
        OperadoresDocumento.NoEn => "no es ninguno de estos:",
        OperadoresDocumento.Existe => "está cargado",
        _ => operador ?? ""
    };

    // ------------------------------------------------------------------ Firmas, numeración y categorías

    /// <summary>«Vendedor, comprador y fiador»; null si no hay firmantes cargados.</summary>
    public static string? Firmantes(string? lista)
    {
        var roles = (lista ?? "").Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        return roles.Count == 0 ? null : Mayuscula(Unir(roles, "y"));
    }

    public static string Categoria(CategoriaDocumento categoria) => categoria == CategoriaDocumento.Logistico ? "Entregas" : categoria.ToString();

    // ------------------------------------------------------------------ Errores del servidor junto a su campo

    // Mensaje de DocumentoConfiguracionService (por cómo empieza) → campo del formulario. Un mensaje que no está acá se muestra arriba.
    private static readonly (string Inicio, string Campo, string? Texto)[] Errores =
    [
        ("El nombre comercial", nameof(EmpresaInput.NombreComercial), null),
        ("El nombre", nameof(EmpresaInput.Nombre), null),
        ("El código debe", nameof(TipoDocumentoInput.Codigo), null),
        ("Ya existe ", nameof(TipoDocumentoInput.Codigo), null),
        ("La descripción", nameof(TipoDocumentoInput.Descripcion), null),
        ("El prefijo", nameof(TipoDocumentoInput.Prefijo), null),
        ("El tipo de documento no existe", nameof(PlantillaDocumentoInput.TipoDocumentoId), "Elegí un tipo de documento."),
        ("Los firmantes", nameof(PlantillaDocumentoInput.FirmantesRequeridos), null),
        ("Las variables requeridas", nameof(PlantillaDocumentoInput.VariablesRequeridas), null),
        ("La variable requerida", nameof(PlantillaDocumentoInput.VariablesRequeridas), null),
        ("El comentario de versión", nameof(PlantillaDocumentoInput.ComentarioVersion), null),
        ("Las copias", nameof(PlantillaDocumentoInput.Copias), null),
        ("La vigencia hasta", nameof(PlantillaDocumentoInput.VigenteHasta), "La fecha «hasta» no puede ser anterior a la fecha «desde»."),
        ("El contenido", nameof(PlantillaDocumentoInput.Contenido), null),
        ("La sección", nameof(PlantillaDocumentoInput.Contenido), null),
        ("Sección", nameof(PlantillaDocumentoInput.Contenido), null),
        ("Cierre de sección", nameof(PlantillaDocumentoInput.Contenido), null),
        ("Variable desconocida", nameof(PlantillaDocumentoInput.Contenido), null),
        ("Formato desconocido", nameof(PlantillaDocumentoInput.Contenido), null),
        ("El evento", nameof(ReglaDocumentoInput.EventoCodigo), null),
        ("La prioridad", nameof(ReglaDocumentoInput.Prioridad), null),
        ("El grupo de exclusión", nameof(ReglaDocumentoInput.GrupoExclusion), null),
        ("Indique una plantilla", nameof(ReglaDocumentoInput.PlantillaDocumentoId), "Elegí qué documento se genera."),
        ("La plantilla indicada", nameof(ReglaDocumentoInput.PlantillaDocumentoId), null),
        ("El paquete indicado", nameof(ReglaDocumentoInput.PlantillaDocumentoId), null),
        ("Condiciones inválidas", nameof(ReglaDocumentoInput.CondicionJson), null),
        ("El campo", nameof(ReglaDocumentoInput.CondicionJson), null),
        ("El paquete debe incluir", nameof(PaqueteDocumentalInput.PlantillaIds), "Elegí al menos un documento."),
        ("Alguna de las plantillas", nameof(PaqueteDocumentalInput.PlantillaIds), null),
        ("El documento del titular", nameof(EmpresaInput.Dni), null),
        ("El tipo de documento «", nameof(EmpresaInput.TipoDocumento), null),
        ("El CUIT", nameof(EmpresaInput.Cuit), null),
        ("El domicilio completo", nameof(EmpresaInput.DomicilioCompleto), null),
        ("El domicilio", nameof(EmpresaInput.Domicilio), null),
        ("La ciudad", nameof(EmpresaInput.Ciudad), null),
        ("La jurisdicción", nameof(EmpresaInput.Jurisdiccion), null),
        ("La condición fiscal", nameof(EmpresaInput.CondicionFiscalClientePorDefecto), null),
        ("El modo de vencimiento", nameof(EmpresaInput.PagareVencimientoModo), null),
        ("Indique los días", nameof(EmpresaInput.PagareVencimientoDias), "Ingresá los días: tiene que ser un número mayor a cero."),
        ("Los días de vencimiento", nameof(EmpresaInput.PagareVencimientoDias), null)
    ];

    /// <summary>Campo del formulario al que se refiere un rechazo del servicio y el texto a mostrar; campo vacío si es general.</summary>
    public static (string Campo, string Texto) Rechazo(string mensaje)
    {
        var error = Errores.FirstOrDefault(e => mensaje.StartsWith(e.Inicio, StringComparison.Ordinal));
        return (error.Campo ?? string.Empty, error.Texto ?? mensaje);
    }

    // ------------------------------------------------------------------ Frases

    /// <summary>B-3: una frase por prefijo repetido: «FAC: «Factura» y «Factura B».»</summary>
    public static IReadOnlyList<string> PrefijosRepetidos(IEnumerable<TipoDocumento> tipos)
        => DocumentoConfiguracionService.PrefijosRepetidos(tipos)
            .Select(r => $"{r.Prefijo}: {Unir(r.Tipos.Select(n => $"«{n}»").ToList(), "y")}.")
            .ToList();

    public static string Unir(IReadOnlyList<string> partes, string union)
        => partes.Count < 2 ? partes.FirstOrDefault() ?? "" : $"{string.Join(", ", partes.Take(partes.Count - 1))} {union} {partes[^1]}";

    public static string Mayuscula(string texto) => texto.Length == 0 ? texto : char.ToUpper(texto[0], Ar) + texto[1..];

    /// <summary>Baja la inicial salvo en siglas («CUIT del cliente»).</summary>
    public static string Minuscula(string texto)
        => texto.Length < 2 || char.IsUpper(texto[1]) ? texto : char.ToLower(texto[0], Ar) + texto[1..];
}
