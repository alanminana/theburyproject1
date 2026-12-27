using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-001, la planilla de precios de productos: el costo con IVA y el precio de venta base de muchos productos de una vez.
    /// <list type="bullet">
    /// <item>Se baja lo filtrado en el listado, con el costo y el precio de hoy, y se escribe solo en «Costo nuevo» y «Precio
    /// nuevo» (vacía = sin cambio). Cada fila va firmada con los importes que tenía al bajarla.</item>
    /// <item>Al subirla se arma la vista previa (lote <see cref="TipoImportacionLote.Precios"/>): cada importe se valida como en el
    /// formulario del producto y uno con más de 2 decimales es un error en esa celda (Q-11.1: no se redondea).</item>
    /// <item>«Aplicar» va todo junto o nada, una sola vez, con <see cref="IPrecioService.AplicarPreciosPorPlanillaAsync"/>: un
    /// evento de precios (alcance «planilla») con su historial de costo y precio. «Deshacer» los vuelve atrás (Q-11.2).</item>
    /// <item>D5: con la dolarización activa no se ofrece (los precios se cambian en dólares) y el servidor la rechaza.</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        private const string PropositoFirmaPrecios = "TheBuryProject.Planillas.Precios.v1";

        public const string EncabezadoCostoNuevo = "Costo nuevo";
        public const string EncabezadoPrecioNuevo = "Precio nuevo";

        /// <summary>Las columnas de la planilla de precios, en orden. Solo «Costo nuevo» y «Precio nuevo» se cambian.</summary>
        public static readonly IReadOnlyList<string> EncabezadosPrecios =
        [
            "Id", "Código", "Nombre", "Costo actual", "Precio actual", "Margen (%)", EncabezadoCostoNuevo, EncabezadoPrecioNuevo,
            PerfilPlanilla.EncabezadoControl,
        ];

        private const int ColumnaCostoNuevo = 6;
        private const int ColumnaPrecioNuevo = 7;

        private readonly IDataProtector _firmaPrecios;

        // ---- Planilla para descargar --------------------------------------------------------------------------------------

        /// <summary>La planilla de precios de los productos pedidos, en ese orden. Un Id que ya no existe se omite.</summary>
        public async Task<ContenidoPlanilla> ArmarPreciosAsync(IReadOnlyList<int> ids, CancellationToken ct = default)
        {
            var actuales = await CargarPreciosAsync(ids, ct);
            var filas = new List<IReadOnlyList<string>>(ids.Count);
            foreach (var id in ids)
            {
                if (!actuales.TryGetValue(id, out var p))
                    continue;
                filas.Add(
                [
                    id.ToString(CultureInfo.InvariantCulture), p.Codigo, p.Nombre,
                    PlantillaCorreccion.Importe(CompraConIva(p)), PlantillaCorreccion.Importe(p.PrecioVenta),
                    p.PrecioCompra > 0 ? PlantillaCorreccion.Importe(Math.Round((p.PrecioVenta - p.PrecioCompra) / p.PrecioCompra * 100m, 2)) : string.Empty,
                    string.Empty, string.Empty,
                    FirmarPrecios(p),
                ]);
            }

            return new ContenidoPlanilla("Cambiar precios de productos", ColumnasPrecios, filas, PasosPrecios,
                new Dictionary<string, IReadOnlyList<ValorLista>>(), Proteger: true);
        }

        /// <summary>Las columnas de la planilla de precios, con su ayuda (las usan la planilla y su diccionario).</summary>
        public static readonly IReadOnlyList<ColumnaPlanilla> ColumnasPrecios =
        [
            new("Id", TipoColumnaPlanilla.Entero, Ayuda: "De referencia: no la cambies."),
            new("Código", Ayuda: "De referencia: no la cambies."),
            new("Nombre", Ayuda: "De referencia: no la cambies."),
            new("Costo actual", TipoColumnaPlanilla.Numero,
                Ayuda: "El costo con IVA de hoy: lo que se le paga al proveedor, sin envío, percepciones ni otros costos."),
            new("Precio actual", TipoColumnaPlanilla.Numero, Ayuda: "El precio de venta base de hoy (con IVA)."),
            new("Margen (%)", TipoColumnaPlanilla.Numero,
                Ayuda: "De referencia: el margen de hoy sobre el costo real (costo con IVA más envío, percepciones y otros costos)."),
            new(EncabezadoCostoNuevo, TipoColumnaPlanilla.Numero, Editable: true,
                Ayuda: "El costo con IVA nuevo. El envío, las percepciones y los otros costos del producto se le suman solos. Vacía: el costo no cambia."),
            new(EncabezadoPrecioNuevo, TipoColumnaPlanilla.Numero, Editable: true,
                Ayuda: "El precio de venta base nuevo, con IVA, mayor que cero. Vacía: el precio no cambia."),
            new(PerfilPlanilla.EncabezadoControl, TipoColumnaPlanilla.Control),
        ];

        private static readonly IReadOnlyList<string> PasosPrecios =
        [
            $"1. En la hoja «Datos», escribí solo en «{EncabezadoCostoNuevo}» y «{EncabezadoPrecioNuevo}» (título amarillo). Las demás columnas son de referencia.",
            "2. Una celda vacía no cambia nada. Podés borrar las filas de los productos que no vas a cambiar.",
            "3. El costo es el costo con IVA (lo que se le paga al proveedor): el envío, las percepciones y los otros costos del producto se le suman solos.",
            "4. Los importes van con 2 decimales como máximo. Si tienen más (por ejemplo, el resultado de una fórmula), esa fila no se aplica: no se redondea.",
            "5. No agregues, quites ni muevas columnas, y no cambies el Id.",
            $"6. Guardá el archivo (Excel o CSV) y subilo desde {PlanillasUi.DondeSeImporta(EntidadMaestra.Producto, "Importar precios")}. "
            + "Vas a ver qué cambia en cada producto: se aplica todo junto o nada, y se puede deshacer.",
        ];

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla de precios y arma la vista previa sin cambiar ningún producto (lote <see cref="EstadoImportacionLote.Simulado"/>).
        /// Devuelve el Id del lote o el motivo por el que no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararPreciosAsync(
            string? nombreArchivo, Stream contenido, string? usuario, CancellationToken ct = default)
        {
            if ((await ReferenciaMonetaria.LeerAsync(_db, ct)).Dolarizado)
                return (null, PrecioService.MensajePlanillaDolarizada);

            var (hoja, bytes, error) = await LeerPlanillaAsync(contenido, EncabezadosPrecios, ct);
            if (hoja == null)
                return (null, error);

            var filas = hoja.Filas.Skip(1).Select(f => LeerFilaFirmada(f, EncabezadosPrecios, _firmaPrecios, columnasFirma: 2)).ToList();
            MarcarRepetidos(filas);

            var ids = filas.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var actuales = await CargarPreciosAsync(ids, ct);
            var detalles = new Dictionary<FilaLeida, CambioPrecioPlanilla>();
            foreach (var fila in filas)
            {
                if (fila.Id is not { } id || fila.Errores.Count > 0)
                    continue;
                if (!actuales.TryGetValue(id, out var p))
                {
                    fila.Accion = AccionImportacionItem.NoEncontrado;
                    fila.Errores.Add("El producto ya no existe o fue dado de baja.");
                    continue;
                }
                fila.Nombre = Recortar($"{p.Codigo} {p.Nombre}", 200);
                var cambioDespues = !HuellaPrecios(p).AsSpan().SequenceEqual(fila.Version);

                var compraActual = CompraConIva(p);
                var gastos = PrecioService.GastosDeCompra(p);
                var compra = LeerImporteDeCelda(fila, EncabezadoCostoNuevo, fila.Celdas[ColumnaCostoNuevo], esPrecio: false);
                if (compra is { } c && PrecioService.ProblemaDeCostoRealPlanilla(c, gastos) is { } problemaCosto)
                {
                    fila.Errores.Add($"{EncabezadoCostoNuevo}: {problemaCosto}");
                    compra = null;
                }
                var precio = LeerImporteDeCelda(fila, EncabezadoPrecioNuevo, fila.Celdas[ColumnaPrecioNuevo], esPrecio: true);
                if (compra == compraActual)
                    compra = null;
                if (precio == p.PrecioVenta)
                    precio = null;

                if (compra != null)
                    fila.Cambios.Add(new CambioCampo("Costo", "Costo con IVA", PlantillaCorreccion.Importe(compraActual), PlantillaCorreccion.Importe(compra.Value)));
                if (precio != null)
                    fila.Cambios.Add(new CambioCampo("PrecioVenta", "Precio de venta", PlantillaCorreccion.Importe(p.PrecioVenta), PlantillaCorreccion.Importe(precio.Value)));

                if (cambioDespues && (fila.Cambios.Count > 0 || fila.Errores.Count > 0))
                {
                    fila.Cambios.Clear();
                    fila.Errores.Clear();
                    fila.Avisos.Clear();
                    fila.Accion = AccionImportacionItem.ConflictoVersion;
                    fila.Errores.Add("El costo o el precio cambió después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.");
                    continue;
                }
                if (fila.Errores.Count > 0 || fila.Cambios.Count == 0)
                    continue;

                // El margen de referencia, para revisar el cambio antes de aplicarlo (no es una columna que se cambie).
                var costoReal = compra is { } nuevaCompra ? nuevaCompra + gastos : p.PrecioCompra;
                var precioFinal = precio ?? p.PrecioVenta;
                if (costoReal > 0)
                    fila.Cambios.Add(new CambioCampo("Margen", "Margen (%)",
                        p.PrecioCompra > 0 ? PlantillaCorreccion.Cantidad(Math.Round((p.PrecioVenta - p.PrecioCompra) / p.PrecioCompra * 100m, 2)) : string.Empty,
                        PlantillaCorreccion.Cantidad(Math.Round((precioFinal - costoReal) / costoReal * 100m, 2))));
                if (precioFinal < costoReal)
                    fila.Avisos.Add("El precio de venta queda por debajo del costo.");
                detalles[fila] = new CambioPrecioPlanilla(p.Id, p.Codigo, p.PrecioCompra, gastos, p.PrecioVenta, compra, precio);
            }

            var items = filas.Select(f =>
            {
                var accion = Accion(f);
                return Item(f, accion, JsonSerializer.Serialize(new DetallePrecioPlanilla(f.Nombre ?? string.Empty,
                    accion == AccionImportacionItem.Modificar ? f.Cambios : [],
                    accion == AccionImportacionItem.Modificar ? detalles[f] : null), Json));
            }).ToList();
            var lote = await GuardarVistaPreviaAsync(TipoImportacionLote.Precios, nombreArchivo, bytes, usuario, items, ct);
            return (lote.Id, null);
        }

        // ---- Aplicar, deshacer y descartar --------------------------------------------------------------------------------

        /// <summary>
        /// Aplica la vista previa: todo junto o nada (una fila con error o conflicto frena la planilla entera) y una sola vez.
        /// Devuelve el resultado o el motivo por el que no se cambió nada.
        /// </summary>
        public async Task<(ResultadoAplicacionPrecios? Resultado, string? Error)> AplicarPreciosAsync(
            int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Precios, loteId, usuario, ct);
            if (lote == null)
                return (null, "No se encontró la vista previa.");
            if (lote.Estado != EstadoImportacionLote.Simulado)
                return (null, PrecioService.MensajePlanillaYaUsada);

            var items = await ItemsAsync(loteId, ct);
            var conProblemas = items.Count(i => i.Accion is AccionImportacionItem.Error or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado);
            if (conProblemas > 0)
                return (null, (conProblemas == 1 ? "Una fila tiene errores" : $"{conProblemas:N0} filas tienen errores")
                              + ". La planilla se aplica toda junta o nada: corregilas en la planilla y subila de nuevo.");
            var cambios = items.Where(i => i.Accion == AccionImportacionItem.Modificar)
                .Select(i => DetallePrecios(i).Cambio)
                .OfType<CambioPrecioPlanilla>()
                .ToList();
            if (cambios.Count == 0)
                return (null, "La planilla no trae nada para cambiar.");

            ResultadoAplicacionPrecios resultado;
            try
            {
                resultado = await Precios.AplicarPreciosPorPlanillaAsync(loteId, cambios);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla de precios {LoteId} no se pudo aplicar", loteId);
                return (null, "No se pudo aplicar la planilla y no se cambió nada. Intentá de nuevo en unos minutos.");
            }
            if (!resultado.Exitoso)
                return (null, resultado.Mensaje);

            await _auditoria.RegistrarEventoAsync("precios", "importar", nameof(EntidadMaestra.Producto),
                $"Aplicó la planilla de precios {loteId}: {resultado.ProductosActualizados} producto(s), evento de precios {resultado.CambioPrecioEventoId}.");
            return (resultado, null);
        }

        /// <summary>Deshace una planilla de precios aplicada (precio y costo). Solo quien la subió.</summary>
        public async Task<(bool Exitoso, string Mensaje)> DeshacerPreciosAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Precios, loteId, usuario, ct);
            if (lote == null)
                return (false, "No se encontró la planilla.");
            if (lote.Estado != EstadoImportacionLote.Aplicado)
                return (false, "Esta planilla no se aplicó: no hay nada para deshacer.");

            (bool Exitoso, string Mensaje) resultado;
            try
            {
                resultado = await Precios.DeshacerPreciosPorPlanillaAsync(loteId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla de precios {LoteId} no se pudo deshacer", loteId);
                return (false, "No se pudo deshacer la planilla y no se cambió nada. Intentá de nuevo en unos minutos.");
            }
            if (resultado.Exitoso)
                await _auditoria.RegistrarEventoAsync("precios", "importar", nameof(EntidadMaestra.Producto),
                    $"Deshizo la planilla de precios {loteId}.");
            return resultado;
        }

        /// <summary>Descarta una vista previa de precios sin aplicar. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarPreciosAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            DescartarAsync(TipoImportacionLote.Precios, loteId, usuario, ct);

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>La planilla de precios con sus filas y, si se aplicó, su evento de precios; si es de este usuario.</summary>
        public async Task<LotePreciosViewModel?> ObtenerPreciosAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Precios, loteId, usuario, ct);
            if (lote == null)
                return null;
            var items = await ItemsAsync(loteId, ct);
            var filtros = PrecioService.FiltrosPlanilla(loteId);
            var evento = await _db.CambioPrecioEventos.AsNoTracking()
                .Where(e => !e.IsDeleted && e.Alcance == PrecioService.AlcancePlanilla && e.FiltrosJson == filtros)
                .OrderBy(e => e.Id)
                .Select(e => new { e.Id, e.RevertidoEn, e.RevertidoPor })
                .FirstOrDefaultAsync(ct);
            return new LotePreciosViewModel
            {
                Lote = lote,
                Filas = items.Select(i =>
                {
                    var d = DetallePrecios(i);
                    return new FilaCorreccionVista(i.Fila ?? 0, i.EntidadId, d.Nombre, i.Accion, i.Aplicado, d.Cambios, [], [], i.Mensaje);
                }).ToList(),
                EventoId = evento?.Id,
                DeshechaEn = evento?.RevertidoEn,
                DeshechaPor = evento?.RevertidoPor,
                Dolarizado = (await ReferenciaMonetaria.LeerAsync(_db, ct)).Dolarizado,
            };
        }

        /// <summary>D5: con la dolarización activa las planillas de precios en pesos no se ofrecen.</summary>
        public async Task<bool> DolarizadoAsync(CancellationToken ct = default) =>
            (await ReferenciaMonetaria.LeerAsync(_db, ct)).Dolarizado;

        /// <summary>Últimas planillas de precios del usuario.</summary>
        public Task<IReadOnlyList<ImportacionLote>> UltimasPreciosAsync(string? usuario, int cantidad, CancellationToken ct = default) =>
            UltimasAsync(TipoImportacionLote.Precios, EntidadMaestra.Producto, usuario, cantidad, ct);

        // ---- Auxiliares de las planillas de precios -----------------------------------------------------------------------

        private IPrecioService Precios => _servicios.GetRequiredService<IPrecioService>();

        private async Task<Dictionary<int, Producto>> CargarPreciosAsync(IReadOnlyList<int> ids, CancellationToken ct)
        {
            var todos = new Dictionary<int, Producto>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var p in await _db.Productos.AsNoTracking().Where(p => tanda.Contains(p.Id) && !p.IsDeleted).ToListAsync(ct))
                    todos[p.Id] = p;
            return todos;
        }

        /// <summary>Compra con IVA = costo real menos los gastos (nunca negativa, como la muestra el formulario).</summary>
        private static decimal CompraConIva(Producto p) => Math.Max(0m, p.PrecioCompra - PrecioService.GastosDeCompra(p));

        private string FirmarPrecios(Producto p) =>
            _firmaPrecios.Protect($"{p.Id}|{Convert.ToBase64String(HuellaPrecios(p))}");

        /// <summary>Huella del costo real, los gastos y el precio: la fila vale mientras nadie los cambie.</summary>
        private static byte[] HuellaPrecios(Producto p) =>
            SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001F',
                ImporteFirmado(p.PrecioCompra), ImporteFirmado(PrecioService.GastosDeCompra(p)), ImporteFirmado(p.PrecioVenta))));

        private static string ImporteFirmado(decimal valor) => valor.ToString("0.00########", CultureInfo.InvariantCulture);

        /// <summary>
        /// Un importe de la planilla: vacío no cambia nada; con un problema (no es un importe, más de 2 decimales, fuera del rango
        /// del formulario) lo anota como error de esa celda.
        /// </summary>
        private static decimal? LeerImporteDeCelda(FilaLeida fila, string encabezado, string celda, bool esPrecio)
        {
            var texto = celda.Trim();
            if (texto.Length == 0)
                return null;
            var error = PlantillaCorreccion.LeerImporte(texto, out var valor) ?? PrecioService.ProblemaDeImportePlanilla(valor, esPrecio);
            if (error != null)
            {
                fila.Errores.Add($"{encabezado}: {error}");
                return null;
            }
            return valor;
        }

        private static DetallePrecioPlanilla DetallePrecios(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetallePrecioPlanilla>(item.CambiosJson, Json))
            ?? new DetallePrecioPlanilla(string.Empty, [], null);

        // ---- Comunes a las planillas de precios y de listas ----------------------------------------------------------------

        private Task<List<ImportacionLoteItem>> ItemsAsync(int loteId, CancellationToken ct) =>
            _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId)
                .OrderBy(i => i.Fila)
                .ToListAsync(ct);

        /// <summary>Lee el archivo y controla el encabezado y la cantidad de filas, con los mismos límites que «Cambiar datos».</summary>
        private static async Task<(HojaLeida? Hoja, byte[] Bytes, string? Error)> LeerPlanillaAsync(
            Stream contenido, IReadOnlyList<string> esperado, CancellationToken ct)
        {
            var bytes = await LeerHastaAsync(contenido, PerfilPlanilla.MaximoBytesDatos, ct);
            if (bytes == null)
                return (null, [], $"El archivo pasa de {PerfilPlanilla.Datos.MaximoEnTexto}. Descargá una planilla más chica (filtrá antes) y volvé a subirla.");

            var (hoja, errorLectura) = await LectorPlanilla.LeerAsync(bytes, MaximoFilas, ct);
            if (hoja == null)
                return (null, bytes, errorLectura);

            var encabezado = hoja.Filas[0].Celdas.Select(c => c.Trim()).ToList();
            if (!encabezado.SequenceEqual(esperado, StringComparer.Ordinal))
            {
                var otra = esperado == EncabezadosPrecios && encabezado.SequenceEqual(EncabezadosLista, StringComparer.Ordinal)
                    ? "Esta planilla es la de una lista de precios: subila desde Listas de precios › Precios de la lista › Planilla."
                    : esperado == EncabezadosLista && encabezado.SequenceEqual(EncabezadosPrecios, StringComparer.Ordinal)
                        ? $"Esta planilla es la de precios de productos: subila desde {PlanillasUi.DondeSeImporta(EntidadMaestra.Producto, "Importar precios")}."
                        : null;
                return (null, bytes, otra
                    ?? "Las columnas no coinciden con la planilla descargada. Descargala de nuevo y no agregues, quites ni muevas columnas "
                       + "(guardala como libro de Excel o como CSV separado por punto y coma).");
            }

            var datos = hoja.Filas.Count - 1;
            if (datos == 0)
                return (null, bytes, "La planilla no tiene filas.");
            if (datos > MaximoFilas)
                return (null, bytes, $"La planilla tiene {datos:N0} filas; el máximo es {MaximoFilas:N0}. Filtrá antes de descargarla.");
            return (hoja, bytes, null);
        }

        /// <summary>
        /// Una fila de una planilla de precios: celdas dentro del largo, sin columnas de más, la firma intacta y el Id de la firma.
        /// <paramref name="columnasFirma"/>: cuántas partes trae la firma (la última es siempre la huella; la anteúltima, el Id).
        /// </summary>
        private static FilaLeida LeerFilaFirmada(
            FilaPlanilla renglon, IReadOnlyList<string> encabezados, IDataProtector firma, int columnasFirma)
        {
            var (numero, celdas, columnas) = (renglon.Numero, renglon.Celdas, encabezados.Count);
            if (celdas.Any(c => c.Length > MaximoLargoCelda))
            {
                var larga = new FilaLeida { Numero = numero, Celdas = celdas };
                larga.Errores.Add($"La fila tiene una celda de más de {MaximoLargoCelda:N0} caracteres.");
                return larga;
            }
            var fila = new FilaLeida
            {
                Numero = numero,
                Celdas = celdas.Length < columnas ? [.. celdas, .. new string[columnas - celdas.Length].Select(_ => string.Empty)] : celdas,
            };
            var referencia = string.Join(" ", new[] { fila.Celdas[1], fila.Celdas[2] }.Select(c => c.Trim()).Where(c => c.Length > 0));
            fila.Nombre = referencia.Length > 0 ? Recortar(referencia, 200) : null;
            if (celdas.Length > columnas)
            {
                fila.Errores.Add("La fila tiene más columnas que el encabezado.");
                return fila;
            }

            var partes = LeerFirmaPrecios(firma, fila.Celdas[^1].Trim(), columnasFirma);
            if (partes == null)
            {
                fila.Errores.Add($"La columna «{PerfilPlanilla.EncabezadoControl}» falta o fue modificada: descargá la planilla de nuevo.");
                return fila;
            }
            var id = partes.Value.Numeros[^1];
            if (fila.Celdas[0].Trim() != id.ToString(CultureInfo.InvariantCulture))
            {
                fila.Errores.Add($"El Id no coincide con la columna «{PerfilPlanilla.EncabezadoControl}»: no cambies el Id.");
                return fila;
            }
            fila.Id = id;
            fila.Version = partes.Value.Huella;
            fila.Firma = partes.Value.Numeros;
            return fila;
        }

        private static (int[] Numeros, byte[] Huella)? LeerFirmaPrecios(IDataProtector firma, string texto, int columnasFirma)
        {
            if (texto.Length == 0)
                return null;
            try
            {
                var partes = firma.Unprotect(texto).Split('|');
                if (partes.Length != columnasFirma)
                    return null;
                var numeros = new int[columnasFirma - 1];
                for (var i = 0; i < numeros.Length; i++)
                    if (!int.TryParse(partes[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out numeros[i]))
                        return null;
                return (numeros, Convert.FromBase64String(partes[^1]));
            }
            catch (CryptographicException)
            {
            }
            catch (FormatException)
            {
            }
            return null;
        }

        /// <summary>Un producto una sola vez: dos filas del mismo producto no se aplican (no se sabe cuál vale).</summary>
        private static void MarcarRepetidos(IReadOnlyList<FilaLeida> filas)
        {
            foreach (var grupo in filas.Where(f => f.Id != null).GroupBy(f => f.Id!.Value).Where(g => g.Count() > 1))
            {
                var numeros = string.Join(", ", grupo.Select(f => f.Numero));
                foreach (var f in grupo)
                    f.Errores.Add($"El producto está más de una vez en la planilla (filas {numeros}).");
            }
        }

        private static AccionImportacionItem Accion(FilaLeida fila) =>
            fila.Errores.Count > 0
                ? fila.Accion ?? AccionImportacionItem.Error
                : fila.Cambios.Count > 0 ? AccionImportacionItem.Modificar : AccionImportacionItem.SinCambios;

        private static ImportacionLoteItem Item(FilaLeida fila, AccionImportacionItem accion, string cambiosJson) => new()
        {
            Fila = fila.Numero,
            EntidadTipo = EntidadMaestra.Producto,
            EntidadId = fila.Id,
            Accion = accion,
            Mensaje = Mensaje(fila.Errores.Concat(fila.Avisos)),
            CambiosJson = cambiosJson,
            VersionEsperada = fila.Version.Length > 0 ? fila.Version : null,
        };

        private async Task<ImportacionLote> GuardarVistaPreviaAsync(
            TipoImportacionLote tipo, string? nombreArchivo, byte[] bytes, string? usuario, List<ImportacionLoteItem> items,
            CancellationToken ct)
        {
            var ahora = DateTime.UtcNow;
            var lote = new ImportacionLote
            {
                Tipo = tipo,
                Estado = EstadoImportacionLote.Simulado,
                Entidad = EntidadMaestra.Producto,
                ArchivoNombre = Recortar(Path.GetFileName(nombreArchivo ?? string.Empty), 260),
                ArchivoHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                Usuario = usuario,
                Inicio = ahora,
                Fin = ahora,
                TotalFilas = items.Count,
                Modificados = items.Count(i => i.Accion == AccionImportacionItem.Modificar),
                SinCambios = items.Count(i => i.Accion == AccionImportacionItem.SinCambios),
                Conflictos = items.Count(i => i.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado),
                Errores = items.Count(i => i.Accion == AccionImportacionItem.Error),
                Items = items,
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de planilla {LoteId} ({Tipo}): {Filas} filas, {Modificar} a modificar, {Errores} con error, {Conflictos} con conflicto",
                lote.Id, tipo, lote.TotalFilas, lote.Modificados, lote.Errores, lote.Conflictos);
            var (modulo, planilla) = tipo switch
            {
                TipoImportacionLote.Precios => ("precios", "precios de productos"),
                TipoImportacionLote.StockInicial => (ModuloStock, "stock contado"),
                _ => ("precios", "precios de una lista"),
            };
            await _auditoria.RegistrarEventoAsync(modulo, "importar", nameof(EntidadMaestra.Producto),
                $"Subió la planilla {lote.Id} ({planilla}): "
                + $"{lote.TotalFilas} filas, {lote.Modificados} para cambiar, {lote.Errores + lote.Conflictos} con errores.");
            return lote;
        }
    }
}
