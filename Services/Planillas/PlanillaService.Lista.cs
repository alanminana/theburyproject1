using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-002, la planilla de los precios de una lista: cambiar precios, agregar productos que no la tienen y quitarlos.
    /// <list type="bullet">
    /// <item>Se baja la lista (los productos con precio en ella y, si se pide, los activos que no lo tienen), se escribe en «Precio
    /// nuevo» y en «Quitar de la lista» (SI/NO), y se sube. Cada fila va firmada con la lista, el producto y su precio de hoy.</item>
    /// <item>La vista previa (lote <see cref="TipoImportacionLote.PreciosLista"/>) no cambia nada. Al confirmarla se arma un lote
    /// de precios Simulado (<see cref="Interfaces.IPrecioService.CrearLoteDesdePlanillaAsync"/>, Q-12) que sigue su circuito:
    /// aprobar, aplicar y revertir, con sus permisos. Las demás listas no cambian.</item>
    /// <item>D1: quitar un producto cierra su precio en la lista; la venta cobra su precio base.</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        private const string PropositoFirmaLista = "TheBuryProject.Planillas.PreciosLista.v1";

        public const string EncabezadoQuitar = "Quitar de la lista";
        private const string ListaSiNo = "SI o NO";

        /// <summary>Las columnas de la planilla de una lista, en orden. Solo «Precio nuevo» y «Quitar de la lista» se cambian.</summary>
        public static readonly IReadOnlyList<string> EncabezadosLista =
        [
            "Id", "Código", "Nombre", "Precio actual en la lista", EncabezadoPrecioNuevo, EncabezadoQuitar, PerfilPlanilla.EncabezadoControl,
        ];

        /// <summary>Las columnas de la planilla de una lista, con su ayuda (las usan la planilla y su diccionario).</summary>
        public static readonly IReadOnlyList<ColumnaPlanilla> ColumnasLista =
        [
            new("Id", TipoColumnaPlanilla.Entero, Ayuda: "De referencia: no la cambies."),
            new("Código", Ayuda: "De referencia: no la cambies."),
            new("Nombre", Ayuda: "De referencia: no la cambies."),
            new("Precio actual en la lista", TipoColumnaPlanilla.Numero,
                Ayuda: "El precio de hoy en la lista. Vacía: el producto no tiene precio en esta lista y se vende al precio base."),
            new(EncabezadoPrecioNuevo, TipoColumnaPlanilla.Numero, Editable: true,
                Ayuda: "El precio nuevo en la lista, con IVA. En un producto sin precio en la lista, lo agrega. Vacía: no cambia."),
            new(EncabezadoQuitar, Editable: true, Lista: ListaSiNo,
                Ayuda: "SI: el producto sale de la lista y se vende al precio base (dejá vacío «Precio nuevo»). NO: queda como está."),
            new(PerfilPlanilla.EncabezadoControl, TipoColumnaPlanilla.Control),
        ];

        private const int ColumnaListaPrecioNuevo = 4;
        private const int ColumnaListaQuitar = 5;

        private readonly IDataProtector _firmaLista;

        /// <summary>La lista, si existe y está activa.</summary>
        public Task<ListaPrecio?> BuscarListaAsync(int listaId, CancellationToken ct = default) =>
            _db.ListasPrecios.AsNoTracking().FirstOrDefaultAsync(l => l.Id == listaId && !l.IsDeleted && l.Activa, ct);

        /// <summary>Cuántos productos trae la planilla de la lista.</summary>
        public Task<int> ContarListaAsync(int listaId, bool incluirSinPrecio, CancellationToken ct = default) =>
            ProductosDeLista(listaId, incluirSinPrecio).CountAsync(ct);

        /// <summary>Los productos con precio vigente en la lista y, con <paramref name="incluirSinPrecio"/>, los activos que no lo tienen.</summary>
        private IQueryable<Producto> ProductosDeLista(int listaId, bool incluirSinPrecio) =>
            _db.Productos.AsNoTracking().Where(p => !p.IsDeleted
                && ((incluirSinPrecio && p.Activo)
                    || _db.ProductosPrecios.Any(pp => pp.ProductoId == p.Id && pp.ListaId == listaId && pp.EsVigente && !pp.IsDeleted)));

        // ---- Planilla para descargar --------------------------------------------------------------------------------------

        /// <summary>La planilla de la lista, ordenada por código.</summary>
        public async Task<ContenidoPlanilla> ArmarListaAsync(ListaPrecio lista, bool incluirSinPrecio, CancellationToken ct = default)
        {
            var productos = await ProductosDeLista(lista.Id, incluirSinPrecio).OrderBy(p => p.Codigo).Take(MaximoFilas).ToListAsync(ct);
            var vigentes = await VigentesDeListaAsync(lista.Id, productos.Select(p => p.Id).ToList(), ct);
            var filas = productos.Select(p =>
            {
                var precio = vigentes.GetValueOrDefault(p.Id);
                return (IReadOnlyList<string>)
                [
                    p.Id.ToString(CultureInfo.InvariantCulture), p.Codigo, p.Nombre,
                    precio != null ? PlantillaCorreccion.Importe(precio.Precio) : string.Empty,
                    string.Empty, PlantillaCorreccion.SiNo(false),
                    _firmaLista.Protect($"{lista.Id}|{p.Id}|{Convert.ToBase64String(HuellaLista(precio))}"),
                ];
            }).ToList();

            var listas = new Dictionary<string, IReadOnlyList<ValorLista>>(StringComparer.Ordinal)
            {
                [ListaSiNo] = [new ValorLista(PlantillaCorreccion.SiNo(true)), new ValorLista(PlantillaCorreccion.SiNo(false))],
            };
            return new ContenidoPlanilla($"Precios de la lista {lista.Nombre}", ColumnasLista, filas, PasosLista, listas, Proteger: true);
        }

        private static readonly IReadOnlyList<string> PasosLista =
        [
            $"1. En la hoja «Datos», escribí solo en «{EncabezadoPrecioNuevo}» y «{EncabezadoQuitar}» (título amarillo). Las demás columnas son de referencia.",
            "2. Una celda vacía no cambia nada. Podés borrar las filas de los productos que no vas a cambiar.",
            $"3. Para agregar a la lista un producto que no tiene precio en ella, escribí su «{EncabezadoPrecioNuevo}» (al descargar la planilla podés pedir que traiga esos productos).",
            $"4. Para quitar un producto de la lista, escribí SI en «{EncabezadoQuitar}» y dejá vacío su precio nuevo: desde ahí se vende al precio base.",
            "5. Los importes van con 2 decimales como máximo: si tienen más, esa fila no se aplica (no se redondea). No agregues, quites ni muevas columnas, y no cambies el Id.",
            "6. Subila en la pantalla de la lista. Después de revisarla se arma un lote de precios, que alguien con permiso aprueba y aplica. Las demás listas no cambian.",
        ];

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla de una lista y arma la vista previa sin cambiar ningún precio. La lista sale de las firmas de las filas.
        /// Devuelve el Id del lote y la lista, o el motivo por el que no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, int? ListaId, string? Error)> PrepararListaAsync(
            string? nombreArchivo, Stream contenido, string? usuario, CancellationToken ct = default)
        {
            if ((await ReferenciaMonetaria.LeerAsync(_db, ct)).Dolarizado)
                return (null, null, PrecioService.MensajePlanillaDolarizada);

            var (hoja, bytes, error) = await LeerPlanillaAsync(contenido, EncabezadosLista, ct);
            if (hoja == null)
                return (null, null, error);

            var filas = hoja.Filas.Skip(1).Select(f => LeerFilaFirmada(f, EncabezadosLista, _firmaLista, columnasFirma: 3)).ToList();
            var listasDeLasFilas = filas.Where(f => f.Firma.Length == 2).Select(f => f.Firma[0]).Distinct().ToList();
            if (listasDeLasFilas.Count == 0)
                return (null, null, $"Ninguna fila tiene la columna «{PerfilPlanilla.EncabezadoControl}» de la planilla de una lista: descargala de nuevo.");
            if (listasDeLasFilas.Count > 1)
                return (null, null, "La planilla mezcla filas de varias listas de precios: descargala de nuevo desde la lista que vas a cambiar.");
            var listaId = listasDeLasFilas[0];
            var lista = await BuscarListaAsync(listaId, ct);
            if (lista == null)
                return (null, null, "La lista de precios de la planilla ya no existe o no está activa.");
            MarcarRepetidos(filas);

            var ids = filas.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var productos = await CargarPreciosAsync(ids, ct);
            var vigentes = await VigentesDeListaAsync(listaId, ids, ct);
            var cambios = new Dictionary<FilaLeida, CambioListaPlanilla>();
            foreach (var fila in filas)
            {
                if (fila.Id is not { } id || fila.Errores.Count > 0)
                    continue;
                if (!productos.TryGetValue(id, out var p))
                {
                    fila.Accion = AccionImportacionItem.NoEncontrado;
                    fila.Errores.Add("El producto ya no existe o fue dado de baja.");
                    continue;
                }
                fila.Nombre = Recortar($"{p.Codigo} {p.Nombre}", 200);
                var v = vigentes.GetValueOrDefault(id);
                var cambioDespues = !HuellaLista(v).AsSpan().SequenceEqual(fila.Version);

                var quitar = false;
                var celdaQuitar = fila.Celdas[ColumnaListaQuitar].Trim();
                if (celdaQuitar.Length > 0)
                {
                    if (PlantillaCorreccion.LeerSiNo(celdaQuitar) is { } siNo)
                        quitar = siNo;
                    else
                        fila.Errores.Add($"{EncabezadoQuitar}: escribí SI o NO.");
                }
                var celdaPrecio = fila.Celdas[ColumnaListaPrecioNuevo].Trim();
                var precio = LeerImporteDeCelda(fila, EncabezadoPrecioNuevo, celdaPrecio, esPrecio: true);

                CambioListaPlanilla? cambio = null;
                if (quitar)
                {
                    if (celdaPrecio.Length > 0)
                        fila.Errores.Add($"Si lo quitás de la lista, dejá vacío «{EncabezadoPrecioNuevo}».");
                    else if (v == null)
                        fila.Avisos.Add("No tiene precio en la lista: no hay nada que quitar.");
                    else if (p.PrecioVenta <= 0)
                        fila.Errores.Add("No tiene precio de venta base: si lo quitás de la lista se quedaría sin precio. Cargale antes un precio base.");
                    else
                    {
                        cambio = new CambioListaPlanilla(p.Id, p.Codigo, MovimientoListaPlanilla.Quitar, v.Precio, v.Costo, null);
                        fila.Cambios.Add(new CambioCampo("Quitar", "Precio en la lista", PlantillaCorreccion.Importe(v.Precio),
                            $"se quita: se vende al precio base ({PlantillaCorreccion.Importe(p.PrecioVenta)})"));
                    }
                }
                else if (precio is { } nuevo && (v == null || nuevo != v.Precio))
                {
                    cambio = v == null
                        ? new CambioListaPlanilla(p.Id, p.Codigo, MovimientoListaPlanilla.Agregar, null, null, nuevo)
                        : new CambioListaPlanilla(p.Id, p.Codigo, MovimientoListaPlanilla.Cambiar, v.Precio, v.Costo, nuevo);
                    fila.Cambios.Add(new CambioCampo("Precio", "Precio en la lista",
                        v == null ? string.Empty : PlantillaCorreccion.Importe(v.Precio), PlantillaCorreccion.Importe(nuevo)));
                    if (v == null)
                        fila.Avisos.Add($"Se agrega a la lista (hasta ahora se vende al precio base, {PlantillaCorreccion.Importe(p.PrecioVenta)}).");
                }

                if (cambioDespues && (fila.Cambios.Count > 0 || fila.Errores.Count > 0))
                {
                    fila.Cambios.Clear();
                    fila.Errores.Clear();
                    fila.Avisos.Clear();
                    fila.Accion = AccionImportacionItem.ConflictoVersion;
                    fila.Errores.Add("El precio en la lista cambió después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.");
                    continue;
                }
                if (cambio != null && fila.Errores.Count == 0)
                    cambios[fila] = cambio;
            }

            var items = filas.Select(f =>
            {
                var accion = Accion(f);
                return Item(f, accion, JsonSerializer.Serialize(new DetalleListaPlanilla(f.Nombre ?? string.Empty,
                    accion == AccionImportacionItem.Modificar ? f.Cambios : [], listaId,
                    accion == AccionImportacionItem.Modificar ? cambios[f] : null), Json));
            }).ToList();
            var lote = await GuardarVistaPreviaAsync(TipoImportacionLote.PreciosLista, nombreArchivo, bytes, usuario, items, ct);
            return (lote.Id, listaId, null);
        }

        // ---- Armar el lote y descartar ------------------------------------------------------------------------------------

        /// <summary>
        /// Arma el lote de precios con la vista previa: todo junto o nada (una fila con error o conflicto frena la planilla entera)
        /// y una sola vez. Devuelve el Id del lote de precios o el motivo por el que no se armó.
        /// </summary>
        public async Task<(int? BatchId, string? Error)> ConfirmarListaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.PreciosLista, loteId, usuario, ct);
            if (lote == null)
                return (null, "No se encontró la vista previa.");
            if (lote.Estado != EstadoImportacionLote.Simulado)
                return (null, PrecioService.MensajePlanillaYaUsada);

            var items = await ItemsAsync(loteId, ct);
            var conProblemas = items.Count(i => i.Accion is AccionImportacionItem.Error or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado);
            if (conProblemas > 0)
                return (null, (conProblemas == 1 ? "Una fila tiene errores" : $"{conProblemas:N0} filas tienen errores")
                              + ". La planilla va toda junta o nada: corregilas en la planilla y subila de nuevo.");
            var detalles = items.Where(i => i.Accion == AccionImportacionItem.Modificar).Select(DetalleLista).ToList();
            var cambios = detalles.Select(d => d.Cambio).OfType<CambioListaPlanilla>().ToList();
            if (cambios.Count == 0)
                return (null, "La planilla no trae nada para cambiar.");
            var listas = detalles.Select(d => d.ListaId).OfType<int>().Distinct().ToList();
            var lista = listas.Count == 1 ? await BuscarListaAsync(listas[0], ct) : null;
            if (lista == null)
                return (null, "La lista de precios de la planilla ya no existe o no está activa.");

            PriceChangeBatch batch;
            try
            {
                batch = await Precios.CrearLoteDesdePlanillaAsync(loteId, lista.Id, $"Planilla de la lista {lista.Nombre} (#{loteId})", cambios);
            }
            catch (InvalidOperationException ex)
            {
                return (null, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla de la lista {LoteId} no pudo armar su lote de precios", loteId);
                return (null, "No se pudo armar el lote de precios y no se cambió nada. Intentá de nuevo en unos minutos.");
            }

            await _auditoria.RegistrarEventoAsync("precios", "importar", nameof(ListaPrecio),
                $"Armó el lote de precios {batch.Id} con la planilla {loteId} de la lista {lista.Id}: {cambios.Count} precio(s), "
                + $"{cambios.Count(c => c.Movimiento == MovimientoListaPlanilla.Agregar)} agregado(s), "
                + $"{cambios.Count(c => c.Movimiento == MovimientoListaPlanilla.Quitar)} quitado(s).");
            return (batch.Id, null);
        }

        /// <summary>Descarta una vista previa de una lista sin armar el lote. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarListaAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            DescartarAsync(TipoImportacionLote.PreciosLista, loteId, usuario, ct);

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>La vista previa de una lista con sus filas y, si ya se armó, su lote de precios; si es de este usuario.</summary>
        public async Task<LoteListaViewModel?> ObtenerListaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.PreciosLista, loteId, usuario, ct);
            if (lote == null)
                return null;
            var items = await ItemsAsync(loteId, ct);
            var detalles = items.Select(i => (Item: i, Detalle: DetalleLista(i))).ToList();
            var listaId = detalles.Select(d => d.Detalle.ListaId).OfType<int>().FirstOrDefault();
            var clave = $"\"importacionLoteId\":{loteId},";
            var aplicados = detalles.Where(d => d.Item.Accion == AccionImportacionItem.Modificar).Select(d => d.Detalle.Cambio).OfType<CambioListaPlanilla>().ToList();
            return new LoteListaViewModel
            {
                Lote = lote,
                Filas = detalles.Select(d => new FilaCorreccionVista(d.Item.Fila ?? 0, d.Item.EntidadId, d.Detalle.Nombre, d.Item.Accion,
                    d.Item.Aplicado, d.Detalle.Cambios, [], [], d.Item.Mensaje)).ToList(),
                Lista = listaId == 0 ? null : await _db.ListasPrecios.AsNoTracking().FirstOrDefaultAsync(l => l.Id == listaId, ct),
                BatchId = lote.Estado == EstadoImportacionLote.Aplicado
                    ? await _db.PriceChangeBatches.AsNoTracking()
                        .Where(b => b.BatchPadreId == null && b.AlcanceJson.Contains(clave))
                        .OrderBy(b => b.Id)
                        .Select(b => (int?)b.Id)
                        .FirstOrDefaultAsync(ct)
                    : null,
                Agregados = aplicados.Count(c => c.Movimiento == MovimientoListaPlanilla.Agregar),
                Quitados = aplicados.Count(c => c.Movimiento == MovimientoListaPlanilla.Quitar),
                Dolarizado = (await ReferenciaMonetaria.LeerAsync(_db, ct)).Dolarizado,
            };
        }

        // ---- Auxiliares ---------------------------------------------------------------------------------------------------

        /// <summary>El precio vigente de cada producto en la lista (el más reciente, si hubiera más de uno).</summary>
        private async Task<Dictionary<int, ProductoPrecioLista>> VigentesDeListaAsync(int listaId, IReadOnlyList<int> ids, CancellationToken ct)
        {
            var todos = new Dictionary<int, ProductoPrecioLista>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var grupo in (await _db.ProductosPrecios.AsNoTracking()
                             .Where(p => p.ListaId == listaId && p.EsVigente && !p.IsDeleted && tanda.Contains(p.ProductoId))
                             .ToListAsync(ct))
                         .GroupBy(p => p.ProductoId))
                    todos[grupo.Key] = grupo.OrderByDescending(p => p.VigenciaDesde).First();
            return todos;
        }

        /// <summary>Huella del precio vigente en la lista (o de que no tiene): la fila vale mientras nadie lo cambie.</summary>
        private static byte[] HuellaLista(ProductoPrecioLista? precio) =>
            SHA256.HashData(Encoding.UTF8.GetBytes(precio == null
                ? "-"
                : string.Join('\u001F', precio.Id.ToString(CultureInfo.InvariantCulture), ImporteFirmado(precio.Precio), ImporteFirmado(precio.Costo))));

        private static DetalleListaPlanilla DetalleLista(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleListaPlanilla>(item.CambiosJson, Json))
            ?? new DetalleListaPlanilla(string.Empty, [], null, null);
    }
}
