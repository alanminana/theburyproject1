using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// La planilla de stock contado (stock inicial): el stock que se contó de muchos productos de una vez, por ejemplo el primer día,
    /// después de importar los maestros (la importación deja el stock en 0 y sin stock no se vende).
    /// <list type="bullet">
    /// <item>Se bajan los productos activos de lo filtrado con su stock de hoy y se escribe solo en «Stock contado» (vacía = sin
    /// cambio): una cantidad entera, 0 o más. Cada fila va firmada con el stock que tenía al bajarla.</item>
    /// <item>El ajuste es absoluto: el producto queda con lo contado y el movimiento registra la diferencia. La vista previa la
    /// calcula contra el stock de ese momento; si cambió desde que se bajó la planilla, la fila es un conflicto.</item>
    /// <item>«Aplicar» va fila por fila y una sola vez, con el ajuste de stock de siempre
    /// (<see cref="IMovimientoStockService.RegistrarAjusteAsync"/>) y un RequestId fijo por planilla y producto: un reintento no
    /// duplica. Una fila cuyo stock cambió desde la vista previa no se carga y se informa.</item>
    /// <item>«Deshacer» vuelve el stock de antes con otro ajuste, solo en los productos que no tuvieron movimientos después de la
    /// planilla; los demás se informan, para corregirlos a mano.</item>
    /// <item>En el CSV también se puede agregar una fila con solo el «Código» y el «Stock contado»: el producto se busca por su
    /// código y un código que no existe es un error de esa fila.</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        private const string PropositoFirmaStock = "TheBuryProject.Planillas.Stock.v1";

        public const string EncabezadoStockContado = "Stock contado";

        /// <summary>El mismo máximo que el ajuste de stock de su pantalla.</summary>
        public const int MaximoStockContado = 999_999;

        private const int ColumnaCodigoStock = 1;
        private const int ColumnaStockContado = 4;

        private readonly IDataProtector _firmaStock;

        /// <summary>Las columnas de la planilla de stock, en orden. Solo «Stock contado» se completa.</summary>
        public static readonly IReadOnlyList<ColumnaPlanilla> ColumnasStock =
        [
            new("Id", TipoColumnaPlanilla.Entero, Ayuda: "De referencia: no la cambies."),
            new("Código", Ayuda: "De referencia. En el CSV podés agregar una fila al final con solo el código y el stock contado: el "
                                 + "producto se busca por su código."),
            new("Producto", Ayuda: "De referencia: no la cambies."),
            new("Stock actual", TipoColumnaPlanilla.Entero, Ayuda: "De referencia: el stock que tenía el producto al descargar la planilla."),
            new(EncabezadoStockContado, TipoColumnaPlanilla.Entero, Editable: true,
                Ayuda: "Las unidades que contaste: un número entero, 0 o más. El producto queda con ese stock y se registra la diferencia "
                       + "como un ajuste de stock. Vacía: el stock no cambia."),
            new(PerfilPlanilla.EncabezadoControl, TipoColumnaPlanilla.Control),
        ];

        public static readonly IReadOnlyList<string> EncabezadosStock = ColumnasStock.Select(c => c.Encabezado).ToList();

        private static readonly IReadOnlyList<string> PasosStock =
        [
            $"1. En la hoja «Datos», escribí en «{EncabezadoStockContado}» (título amarillo) cuántas unidades contaste de cada producto. Las demás columnas son de referencia.",
            "2. Una celda vacía no cambia nada: dejá vacíos los productos que no contaste. Si no hay ninguno, escribí 0.",
            "3. Va un número entero, sin puntos ni comas (por ejemplo 1500). No se aceptan negativos ni decimales.",
            "4. El producto queda con el stock que contaste: el sistema registra la diferencia con el stock actual como un ajuste de stock.",
            "5. No agregues, quites ni muevas columnas, y no cambies el Id. Podés borrar las filas de los productos que no contaste.",
            $"6. Guardá el archivo (Excel o CSV) y subilo desde {PlanillasUi.DondeSeImporta(EntidadMaestra.Producto, "Importar stock contado")}. "
            + "Antes de cargar nada vas a ver la diferencia de cada producto.",
            "7. Si el stock de un producto cambia después de descargar la planilla (por una venta o una compra), esa fila no se carga: descargala de nuevo.",
        ];

        // ---- Planilla para descargar --------------------------------------------------------------------------------------

        /// <summary>La planilla de stock de los productos pedidos, en ese orden. Un Id que ya no existe o está inactivo se omite.</summary>
        public async Task<ContenidoPlanilla> ArmarStockAsync(IReadOnlyList<int> ids, CancellationToken ct = default)
        {
            var actuales = await CargarStockAsync(ids, ct);
            var filas = new List<IReadOnlyList<string>>(ids.Count);
            foreach (var id in ids)
            {
                if (!actuales.TryGetValue(id, out var p))
                    continue;
                filas.Add(
                [
                    id.ToString(CultureInfo.InvariantCulture), p.Codigo, p.Nombre, PlantillaCorreccion.Cantidad(p.StockActual), string.Empty,
                    _firmaStock.Protect($"{p.Id}|{Convert.ToBase64String(HuellaStock(p.StockActual))}"),
                ]);
            }

            return new ContenidoPlanilla("Cargar el stock contado", ColumnasStock, filas, PasosStock,
                new Dictionary<string, IReadOnlyList<ValorLista>>(), Proteger: true);
        }

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla de stock y arma la vista previa sin cambiar ningún stock (lote <see cref="EstadoImportacionLote.Simulado"/>).
        /// Devuelve el Id del lote o el motivo por el que no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararStockAsync(
            string? nombreArchivo, Stream contenido, string? usuario, CancellationToken ct = default)
        {
            var (hoja, bytes, error) = await LeerPlanillaAsync(contenido, EncabezadosStock, ct);
            if (hoja == null)
                return (null, error);

            var porCodigo = new HashSet<FilaLeida>();
            var filas = hoja.Filas.Skip(1).Select(renglon =>
            {
                var (fila, agregada) = LeerFilaStock(renglon);
                if (agregada)
                    porCodigo.Add(fila);
                return fila;
            }).ToList();
            await BuscarPorCodigoAsync(porCodigo.Where(f => f.Errores.Count == 0).ToList(), ct);
            MarcarRepetidos(filas);

            var ids = filas.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var actuales = await CargarStockAsync(ids, ct);
            var detalles = new Dictionary<FilaLeida, CambioStockPlanilla>();
            foreach (var fila in filas)
            {
                if (fila.Id is not { } id || fila.Errores.Count > 0)
                    continue;
                if (!actuales.TryGetValue(id, out var p))
                {
                    fila.Accion = AccionImportacionItem.NoEncontrado;
                    fila.Errores.Add("El producto ya no existe, fue dado de baja o se desactivó.");
                    continue;
                }
                fila.Nombre = Recortar($"{p.Codigo} {p.Nombre}", 200);

                var celda = fila.Celdas[ColumnaStockContado].Trim();
                if (celda.Length == 0)
                    continue;
                if (LeerStockContado(celda, out var contado) is { } problema)
                {
                    fila.Errores.Add($"{EncabezadoStockContado}: {problema}");
                    continue;
                }
                if (contado == p.StockActual)
                    continue;
                // Solo las filas de la planilla descargada traen el stock que se vio: una fila agregada por código se compara
                // con el de ahora.
                if (fila.Version.Length > 0 && !HuellaStock(p.StockActual).AsSpan().SequenceEqual(fila.Version))
                {
                    fila.Accion = AccionImportacionItem.ConflictoVersion;
                    fila.Errores.Add($"El stock cambió después de descargar la planilla (ahora es {PlantillaCorreccion.Cantidad(p.StockActual)}): "
                                     + "descargala de nuevo y volvé a cargar lo que contaste.");
                    continue;
                }

                fila.Cambios.Add(new CambioCampo("Stock", "Stock", PlantillaCorreccion.Cantidad(p.StockActual),
                    $"{contado.ToString("N0", EsAr)} ({Diferencia(contado - p.StockActual)})"));
                if (p.RequiereNumeroSerie)
                    fila.Avisos.Add("Pide número de serie: este stock queda sin números de serie cargados.");
                detalles[fila] = new CambioStockPlanilla(p.Id, p.Codigo, p.StockActual, contado, p.RequiereNumeroSerie);
            }

            var items = filas.Select(f =>
            {
                var accion = Accion(f);
                var cambia = accion == AccionImportacionItem.Modificar;
                return Item(f, accion, JsonSerializer.Serialize(
                    new DetalleStockPlanilla(f.Nombre ?? string.Empty, cambia ? f.Cambios : [], cambia ? detalles[f] : null), Json));
            }).ToList();
            var lote = await GuardarVistaPreviaAsync(TipoImportacionLote.StockInicial, nombreArchivo, bytes, usuario, items, ct);
            return (lote.Id, null);
        }

        /// <summary>
        /// Una fila de la planilla de stock: la de la planilla descargada (firmada) o una agregada en el CSV, sin Id ni firma, con el
        /// código del producto (<c>Agregada</c>; el producto se busca después por su código).
        /// </summary>
        private (FilaLeida Fila, bool Agregada) LeerFilaStock(FilaPlanilla renglon)
        {
            var celdas = renglon.Celdas;
            var columnas = EncabezadosStock.Count;
            string Celda(int i) => i < celdas.Length ? celdas[i].Trim() : string.Empty;
            if (Celda(0).Length > 0 || Celda(columnas - 1).Length > 0 || celdas.Length > columnas || celdas.Any(c => c.Length > MaximoLargoCelda))
                return (LeerFilaFirmada(renglon, EncabezadosStock, _firmaStock, columnasFirma: 2), false);

            var fila = new FilaLeida
            {
                Numero = renglon.Numero,
                Celdas = celdas.Length < columnas ? [.. celdas, .. new string[columnas - celdas.Length].Select(_ => string.Empty)] : celdas,
            };
            var codigo = Celda(ColumnaCodigoStock);
            fila.Nombre = codigo.Length > 0 ? Recortar(codigo, 200) : null;
            if (codigo.Length == 0)
                fila.Errores.Add("Falta el «Código» del producto: sin él no se sabe de qué producto es la fila.");
            return (fila, true);
        }

        /// <summary>Las filas agregadas por código: el producto activo con ese código, o un error en la fila si no hay ninguno.</summary>
        private async Task BuscarPorCodigoAsync(IReadOnlyList<FilaLeida> filas, CancellationToken ct)
        {
            if (filas.Count == 0)
                return;
            var codigos = filas.Select(f => f.Celdas[ColumnaCodigoStock].Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var productos = new Dictionary<string, (int Id, bool Activo)>(StringComparer.OrdinalIgnoreCase);
            foreach (var tanda in codigos.Chunk(LoteCarga))
                foreach (var p in await _db.Productos.AsNoTracking()
                             .Where(p => tanda.Contains(p.Codigo) && !p.IsDeleted)
                             .Select(p => new { p.Id, p.Codigo, p.Activo })
                             .ToListAsync(ct))
                    productos[p.Codigo] = (p.Id, p.Activo);

            foreach (var fila in filas)
            {
                var codigo = fila.Celdas[ColumnaCodigoStock].Trim();
                if (!productos.TryGetValue(codigo, out var producto))
                    fila.Errores.Add($"No hay ningún producto con el código «{Recortar(codigo, 60)}».");
                else if (!producto.Activo)
                    fila.Errores.Add($"El producto con el código «{Recortar(codigo, 60)}» está desactivado: activalo antes de cargarle stock.");
                else
                    fila.Id = producto.Id;
            }
        }

        /// <summary>
        /// Lo contado: un entero de 0 a <see cref="MaximoStockContado"/> (las ventas descuentan unidades enteras). Devuelve el problema o
        /// null.
        /// </summary>
        public static string? LeerStockContado(string texto, out int valor)
        {
            valor = 0;
            if (DecimalParsingHelper.EsMontoAmbiguo(texto))
                return $"«{texto}» se puede leer de dos maneras: escribí la cantidad sin puntos ni comas (por ejemplo 1500).";
            if (!DecimalParsingHelper.TryParseFlexibleDecimal(texto, out var numero, NumberStyles.Any, allowMixedSeparators: true, emptyAsZero: false))
                return $"«{Recortar(texto, 60)}» no es una cantidad: escribí un número entero, por ejemplo 12.";
            if (numero < 0)
                return "No puede ser negativo: si no hay ninguno, escribí 0.";
            if (numero != decimal.Truncate(numero))
                return $"Tiene decimales ({PlantillaCorreccion.Cantidad(numero)}): escribí una cantidad entera.";
            if (numero > MaximoStockContado)
                return $"Es demasiado grande: el máximo es {MaximoStockContado.ToString("N0", EsAr)}.";
            valor = (int)numero;
            return null;
        }

        // ---- Aplicar, deshacer y descartar --------------------------------------------------------------------------------

        /// <summary>
        /// Aplica la vista previa: una sola vez (el lote pasa de Simulado a En curso de forma atómica) y solo quien la preparó. Cada fila
        /// vuelve a comparar el stock con el de la vista previa y se carga con el ajuste de stock; una fila que no se puede cargar no
        /// frena a las demás. Devuelve el lote y, si no se aplicó nada o se cortó, el motivo.
        /// </summary>
        public async Task<(ImportacionLote? Lote, string? Error)> AplicarStockAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            if (await BuscarLoteAsync(TipoImportacionLote.StockInicial, loteId, usuario, ct) == null)
                return (null, "No se encontró la vista previa.");
            if (await TomarLoteAsync(loteId, EstadoImportacionLote.Simulado, ct) == 0)
                return (null, PrecioService.MensajePlanillaYaUsada);

            // Tomado el lote, se termina aunque se cierre la pestaña: un corte a mitad dejaría el lote «aplicándose» para siempre.
            var sinCorte = CancellationToken.None;
            var estado = EstadoImportacionLote.Aplicado;
            try
            {
                var filas = await _db.ImportacionLoteItems.AsNoTracking()
                    .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar)
                    .OrderBy(i => i.Fila)
                    .ToListAsync(sinCorte);
                foreach (var item in filas)
                {
                    var (accion, mensaje) = await AplicarFilaStockAsync(loteId, item, usuario, sinCorte);
                    _db.ChangeTracker.Clear();
                    await _db.ImportacionLoteItems
                        .Where(i => i.Id == item.Id)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(i => i.Accion, accion)
                            .SetProperty(i => i.Aplicado, accion == AccionImportacionItem.Modificar)
                            .SetProperty(i => i.Mensaje, mensaje ?? item.Mensaje), sinCorte);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla de stock {LoteId} se interrumpió", loteId);
                _db.ChangeTracker.Clear();
                estado = EstadoImportacionLote.Fallido;
                // Lo que no se llegó a cargar cuenta como error y lo dice: volver a subir la planilla carga lo que falta (lo ya
                // cargado queda sin cambios).
                await _db.ImportacionLoteItems
                    .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar && !i.Aplicado)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(i => i.Accion, AccionImportacionItem.Error)
                        .SetProperty(i => i.Mensaje, "La planilla se cortó antes de terminar: esta fila no se cargó. Volvé a subirla para cargar lo que falta."),
                        sinCorte);
            }

            var cerrado = await CerrarLoteAsync(loteId, estado, sinCorte);
            await _auditoria.RegistrarEventoAsync(ModuloStock, "importar", nameof(EntidadMaestra.Producto),
                $"Aplicó la planilla de stock {loteId} ({(estado == EstadoImportacionLote.Aplicado ? "completa" : "interrumpida")}): "
                + $"{cerrado.Modificados} producto(s) con el stock contado, {cerrado.Conflictos} con conflicto, {cerrado.Errores} con error.");
            var lote = await _db.ImportacionLotes.AsNoTracking().FirstAsync(l => l.Id == loteId, sinCorte);
            return estado == EstadoImportacionLote.Aplicado
                ? (lote, null)
                : (lote, "La planilla se cortó antes de terminar. Abajo están las filas que no se cargaron: subila de nuevo para cargarlas.");
        }

        private async Task<(AccionImportacionItem Accion, string? Mensaje)> AplicarFilaStockAsync(
            int loteId, ImportacionLoteItem item, string? usuario, CancellationToken ct)
        {
            // Lo primero, antes de leer el producto: una conversión de moneda no se intercala entre el control del stock y el
            // ajuste (el del ajuste, anidado, no hace nada). Es por fila, para no frenar una conversión durante toda la planilla.
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_db, ct);
            _db.ChangeTracker.Clear();
            if (item.EntidadId is not { } id || DetalleStock(item).Cambio is not { } cambio)
                return (AccionImportacionItem.SinCambios, null);

            var requestId = RequestIdStock(loteId, id, deshacer: false);
            if (await _db.MovimientosStock.IgnoreQueryFilters().AnyAsync(m => m.RequestId == requestId, ct))
                return (AccionImportacionItem.Modificar, null);

            // Se lee con seguimiento a propósito: el ajuste toma esta misma instancia y, al guardar, la RowVersion del producto
            // rechaza cualquier cambio posterior a este control.
            var producto = await _db.Productos.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
            if (producto is not { Activo: true })
                return (AccionImportacionItem.NoEncontrado, "El producto ya no existe, fue dado de baja o se desactivó: no se cargó.");
            if (producto.StockActual == cambio.StockContado)
                return (AccionImportacionItem.SinCambios, "Ya tenía el stock contado: no hizo falta cargarlo.");
            if (producto.StockActual != cambio.StockAnterior)
                return (AccionImportacionItem.ConflictoVersion, StockCambiado(cambio.StockAnterior, producto.StockActual));

            try
            {
                await Movimientos.RegistrarAjusteAsync(id, TipoMovimiento.Ajuste, cambio.StockContado, ReferenciaStock(loteId),
                    MotivoStock(loteId), usuario, ordenCompraId: null, requestId);
                return (AccionImportacionItem.Modificar, null);
            }
            catch (InvalidOperationException ex)
            {
                _db.ChangeTracker.Clear();
                var ahora = await _db.Productos.AsNoTracking().Where(p => p.Id == id).Select(p => (decimal?)p.StockActual).FirstOrDefaultAsync(ct);
                return ahora is { } stock && stock != cambio.StockAnterior
                    ? (AccionImportacionItem.ConflictoVersion, StockCambiado(cambio.StockAnterior, stock))
                    : (AccionImportacionItem.Error, Recortar(ex.Message, LargoMensaje));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "La fila {Fila} de la planilla de stock {LoteId} no se pudo guardar", item.Fila, loteId);
                return (AccionImportacionItem.Error, "No se pudo cargar el stock de este producto. Probá de nuevo desde Movimientos de stock.");
            }
        }

        private static string StockCambiado(decimal antes, decimal ahora) =>
            $"El stock cambió después de subir la planilla (era {PlantillaCorreccion.Cantidad(antes)}, ahora es "
            + $"{PlantillaCorreccion.Cantidad(ahora)}): no se cargó. Subí la planilla de nuevo para ver la diferencia de hoy.";

        /// <summary>
        /// Deshace una planilla de stock aplicada: cada producto vuelve al stock de antes con otro ajuste, solo si no tuvo movimientos
        /// después de la planilla y sigue con el stock que ella le dejó. Los demás no se tocan y quedan listados (para corregirlos a
        /// mano). Solo quien la subió y una sola vez; un corte a mitad deja la planilla aplicada y reintentar no duplica.
        /// </summary>
        public async Task<(bool Exitoso, string Mensaje)> DeshacerStockAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.StockInicial, loteId, usuario, ct);
            if (lote == null)
                return (false, "No se encontró la planilla.");
            if (lote.Estado == EstadoImportacionLote.Deshecho)
                return (false, "Esta planilla ya se deshizo.");
            if (lote.Estado != EstadoImportacionLote.Aplicado)
                return (false, "Esta planilla no se aplicó: no hay nada para deshacer.");
            if (await TomarLoteAsync(loteId, EstadoImportacionLote.Aplicado, ct) == 0)
                return (false, "Esta planilla ya se deshizo o se está deshaciendo.");

            var sinCorte = CancellationToken.None;
            var deshechos = 0;
            var bloqueos = new List<BloqueoDeshacer>();
            var cortada = false;
            try
            {
                foreach (var item in (await ItemsAsync(loteId, sinCorte)).Where(i => i.Aplicado && i.EntidadId != null))
                {
                    var motivo = await DeshacerFilaStockAsync(loteId, item.EntidadId!.Value, usuario, sinCorte);
                    _db.ChangeTracker.Clear();
                    if (motivo == null)
                        deshechos++;
                    else
                        bloqueos.Add(new BloqueoDeshacer(item.Fila ?? 0, motivo));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla de stock {LoteId} no se pudo deshacer", loteId);
                _db.ChangeTracker.Clear();
                cortada = true;
            }

            // Cortada, queda aplicada para reintentar: lo ya deshecho se reconoce por su RequestId y no se repite.
            var deshecha = !cortada && deshechos > 0;
            var ahora = DateTime.UtcNow;
            var ordenados = bloqueos.OrderBy(b => b.Fila).ToList();
            var resumen = JsonSerializer.Serialize(
                new ResumenDeshacer(ahora, deshecha ? ahora : null, ordenados.Count, ordenados.Take(MaximoBloqueosGuardados).ToList()), Json);
            await _db.ImportacionLotes
                .Where(l => l.Id == loteId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Estado, deshecha ? EstadoImportacionLote.Deshecho : EstadoImportacionLote.Aplicado)
                    .SetProperty(l => l.Resumen, resumen), sinCorte);
            await _auditoria.RegistrarEventoAsync(ModuloStock, "importar", nameof(EntidadMaestra.Producto),
                $"Deshacer la planilla de stock {loteId}: {deshechos} producto(s) volvieron al stock anterior, {bloqueos.Count} no"
                + (cortada ? " (se cortó antes de terminar)." : "."));

            var productos = CalidadDatosUi.Cantidad(EntidadMaestra.Producto, deshechos);
            if (cortada)
                return (false, $"Se cortó antes de terminar: {productos} {(deshechos == 1 ? "volvió" : "volvieron")} al stock anterior. "
                               + "Intentá de nuevo en unos minutos: lo ya deshecho no se repite.");
            if (!deshecha)
                return (false, bloqueos.Count switch
                {
                    0 => "No había nada para deshacer: la planilla no cargó el stock de ningún producto.",
                    1 => "No se deshizo nada: el producto de la planilla tuvo otro movimiento o cambió después. Abajo está por qué; "
                         + "si hace falta, corregilo a mano desde Movimientos de stock.",
                    _ => $"No se deshizo nada: los {bloqueos.Count:N0} productos de la planilla tuvieron otro movimiento o cambiaron después. "
                         + "Abajo está por qué; si hace falta, corregilos a mano desde Movimientos de stock.",
                });
            var omitidos = bloqueos.Count == 1 ? "1 producto no se deshizo" : $"{bloqueos.Count:N0} productos no se deshicieron";
            return (true, $"Se deshizo la planilla: {productos} {(deshechos == 1 ? "volvió" : "volvieron")} al stock anterior."
                          + (bloqueos.Count > 0 ? $" {omitidos}: abajo está por qué." : string.Empty));
        }

        /// <summary>Vuelve un producto al stock de antes de la planilla. Devuelve por qué no se pudo, o null si se deshizo.</summary>
        private async Task<string?> DeshacerFilaStockAsync(int loteId, int productoId, string? usuario, CancellationToken ct)
        {
            // Como al aplicar: el bloqueo de precios antes de cualquier lectura.
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_db, ct);
            _db.ChangeTracker.Clear();
            var requestId = RequestIdStock(loteId, productoId, deshacer: true);
            if (await _db.MovimientosStock.IgnoreQueryFilters().AnyAsync(m => m.RequestId == requestId, ct))
                return null;

            var cargaId = RequestIdStock(loteId, productoId, deshacer: false);
            var carga = await _db.MovimientosStock.AsNoTracking().FirstOrDefaultAsync(m => m.RequestId == cargaId, ct);
            if (carga == null)
                return "No se encontró el ajuste que hizo la planilla: si hace falta, corregí el stock a mano.";
            if (await _db.MovimientosStock.AnyAsync(m => m.ProductoId == productoId && m.Id > carga.Id, ct))
                return "Tuvo movimientos después de la planilla (una venta, una compra u otro ajuste): no se deshizo.";

            // Con seguimiento, como al aplicar: la RowVersion rechaza un cambio posterior a este control.
            var producto = await _db.Productos.FirstOrDefaultAsync(p => p.Id == productoId && !p.IsDeleted, ct);
            if (producto == null)
                return "El producto se dio de baja: no se deshizo.";
            if (producto.StockActual != carga.StockNuevo)
                return $"El stock cambió después de la planilla (ahora es {PlantillaCorreccion.Cantidad(producto.StockActual)}): no se deshizo.";
            try
            {
                await Movimientos.RegistrarAjusteAsync(productoId, TipoMovimiento.Ajuste, carga.StockAnterior, ReferenciaStock(loteId),
                    MotivoDeshacerStock(loteId), usuario, ordenCompraId: null, requestId);
                return null;
            }
            catch (InvalidOperationException ex)
            {
                return Recortar($"No se deshizo: {ex.Message}", 300);
            }
        }

        /// <summary>Descarta una vista previa de stock sin aplicar. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarStockAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            DescartarAsync(TipoImportacionLote.StockInicial, loteId, usuario, ct);

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>La planilla de stock con sus filas y lo que suma y resta, si es de este usuario.</summary>
        public async Task<LoteStockViewModel?> ObtenerStockAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.StockInicial, loteId, usuario, ct);
            if (lote == null)
                return null;
            var items = await ItemsAsync(loteId, ct);
            var previa = lote.Estado is EstadoImportacionLote.Simulado or EstadoImportacionLote.Descartado;
            var cargan = items.Where(i => i.Accion == AccionImportacionItem.Modificar && (previa || i.Aplicado))
                .Select(i => DetalleStock(i).Cambio)
                .OfType<CambioStockPlanilla>()
                .ToList();
            return new LoteStockViewModel
            {
                Lote = lote,
                Filas = items.Select(i =>
                {
                    var d = DetalleStock(i);
                    return new FilaCorreccionVista(i.Fila ?? 0, i.EntidadId, d.Nombre, i.Accion, i.Aplicado, d.Cambios, [], [], i.Mensaje);
                }).ToList(),
                Suben = cargan.Sum(c => Math.Max(0m, c.StockContado - c.StockAnterior)),
                Bajan = cargan.Sum(c => Math.Max(0m, c.StockAnterior - c.StockContado)),
                ConNumeroSerie = cargan.Count(c => c.RequiereNumeroSerie),
                Deshacer = ResumenDeshacerDe(lote),
            };
        }

        /// <summary>Últimas planillas de stock del usuario.</summary>
        public Task<IReadOnlyList<ImportacionLote>> UltimasStockAsync(string? usuario, int cantidad, CancellationToken ct = default) =>
            UltimasAsync(TipoImportacionLote.StockInicial, EntidadMaestra.Producto, usuario, cantidad, ct);

        // ---- Auxiliares de la planilla de stock ---------------------------------------------------------------------------

        /// <summary>El módulo de permisos y de auditoría: el del ajuste de stock (Movimientos de stock).</summary>
        private const string ModuloStock = "movimientos";

        private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

        private IMovimientoStockService Movimientos => _servicios.GetRequiredService<IMovimientoStockService>();

        /// <summary>El motivo del ajuste que carga una fila (se ve en Movimientos de stock y en el kardex).</summary>
        public static string MotivoStock(int loteId) => $"Stock inicial por planilla, lote {loteId}";

        /// <summary>El motivo del ajuste que la deshace.</summary>
        public static string MotivoDeshacerStock(int loteId) => $"Deshacer el stock inicial por planilla, lote {loteId}";

        public static string ReferenciaStock(int loteId) => $"Planilla de stock, lote {loteId}";

        /// <summary>
        /// El RequestId del ajuste de un producto en una planilla (uno para cargar y otro para deshacer): fijo, así el ajuste de stock
        /// reconoce un reintento y no lo duplica.
        /// </summary>
        public static Guid RequestIdStock(int loteId, int productoId, bool deshacer)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{PropositoFirmaStock}|{(deshacer ? "deshacer" : "cargar")}|{loteId.ToString(CultureInfo.InvariantCulture)}|{productoId.ToString(CultureInfo.InvariantCulture)}"));
            return new Guid(hash.AsSpan(0, 16));
        }

        private sealed record ProductoStock(int Id, string Codigo, string Nombre, decimal StockActual, bool RequiereNumeroSerie);

        /// <summary>Los productos activos pedidos, con lo que usa la planilla.</summary>
        private async Task<Dictionary<int, ProductoStock>> CargarStockAsync(IReadOnlyList<int> ids, CancellationToken ct)
        {
            var todos = new Dictionary<int, ProductoStock>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var p in await _db.Productos.AsNoTracking()
                             .Where(p => tanda.Contains(p.Id) && !p.IsDeleted && p.Activo)
                             .Select(p => new ProductoStock(p.Id, p.Codigo, p.Nombre, p.StockActual, p.RequiereNumeroSerie))
                             .ToListAsync(ct))
                    todos[p.Id] = p;
            return todos;
        }

        /// <summary>Huella del stock: la fila vale mientras nadie lo cambie.</summary>
        private static byte[] HuellaStock(decimal stock) => SHA256.HashData(Encoding.UTF8.GetBytes(ImporteFirmado(stock)));

        private static string Diferencia(decimal diferencia) =>
            diferencia > 0 ? $"{PlantillaCorreccion.Cantidad(diferencia)} más" : $"{PlantillaCorreccion.Cantidad(-diferencia)} menos";

        private static DetalleStockPlanilla DetalleStock(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleStockPlanilla>(item.CambiosJson, Json))
            ?? new DetalleStockPlanilla(string.Empty, [], null);
    }
}
